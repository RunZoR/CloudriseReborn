using System.Collections.Concurrent;

namespace CloudriseReborn;

/// <summary>A copy of a dungeon of somebody's own: its plan, whether somebody builds there or plays, and how far the players are.</summary>
sealed class Site(OwnDungeons.Plan plan, bool building)
{
    public OwnDungeons.Plan Plan = plan;
    public readonly bool Building = building;
    public readonly Lock Gate = new();
    /// <summary>The part that is being played. One more than there are once everything is done.</summary>
    public int Part = 1;
    public bool Over => !Building && Part > Plan.Parts;
    /// <summary>Everything stands. Before that nobody can be there to see something come.</summary>
    public bool Filled;
    /// <summary>What stands for a piece: enemies, a portal or a chest.</summary>
    public readonly ConcurrentDictionary<int, long[]> Stands = [];
    /// <summary>The portals, and while somebody builds the chests as well.</summary>
    public readonly ConcurrentDictionary<long, (Quests.Npc Npc, int Piece)> Shown = [];
    /// <summary>The switches somebody has pulled.</summary>
    public readonly ConcurrentDictionary<int, byte> Pulled = [];
    /// <summary>Who has read the words of which piece.</summary>
    public readonly ConcurrentDictionary<(long Pid, int Piece), byte> Read = [];
    /// <summary>The end of a wall somebody has begun.</summary>
    public readonly ConcurrentDictionary<long, float[]> Ends = [];
}

/// <summary>
/// Dungeons of somebody's own (<see cref="OwnDungeons"/>), from the window of the game master. Whoever builds stands on a copy of the map where nothing fights, and every button puts something
/// where he stands. Whoever plays gets another copy: when all enemies of a part have fallen and its switches are pulled its walls open, its portal and its chests appear, and the next part begins.
/// </summary>
sealed partial class Game
{
    const int OwnMode = 1;           // of a copy like this. How hard its enemies are says each of them
    const double WordsReach = 1500;  // so close somebody reads the words of a piece
    const int Rests = 2000;          // at each end of its way a group stands so long

    static float[] SpotOf(Connection c) => [(float)c.Place.X, (float)c.Place.Y, (float)c.Place.Z, (float)c.Place.Face];
    static Place On(Instance copy, float[] at) => new(copy.Map, at[0], at[1], at[2], at[3]) { Copy = copy };

    // ---- opening one ----

    Instance? OpenSite(string owner, OwnDungeons.Plan plan, bool building)
    {
        var copy = _instances.Open(owner, new(plan.Map, plan.Enter[0], plan.Enter[1], plan.Enter[2], plan.Enter[3]), OwnMode, Config.Now.Dungeons.MostCopies, i =>
        {
            foreach (var piece in plan.Pieces) SetUp(i, piece);
            Program.Log($"Copy {i.Uid} of map {i.Map}, own dungeon \"{plan.Name}\"{(building ? ", to build" : "")}, for {i.Owner}");
        }, new(plan, building));
        if (copy is null) return null;
        copy.Site!.Filled = true;
        Proceed(copy, null); // a part without enemies is over at once
        return copy;
    }

    /// <summary>Everybody into a dungeon of somebody's own. To build there is one copy for all, to play one for each group.</summary>
    async Task<string> EnterSite(Connection[] who, string name, bool building, bool fresh, CancellationToken stop)
    {
        if (OwnDungeons.Of(name) is not { } plan) return "There is no dungeon with this name";
        if (who.Length == 0) return "Nobody is on a map right now";
        if (!building && !_teams.Gather(who)) return "Somebody has just left";
        string owner = OwnerOf(who[0]);
        var old = (building ? _instances.Sites(plan.Name) : _instances.Sites(plan.Name, owner)).FirstOrDefault(i => i.Site!.Building == building);
        if (old is not null && fresh) { CloseCopy(old); old = null; }
        if ((old ?? OpenSite(owner, plan, building)) is not { } copy) return "Too many dungeons are open right now, please try again later";
        foreach (var c in who.Where(c => c.Place.Copy != copy)) c.Guest = copy;
        await Bring(who, BackTo(copy), stop);
        return "";
    }

    /// <summary>A click on the entrance of such a dungeon somewhere in the world: into the copy of the group, or a new one. False if it is none.</summary>
    async Task<bool> OwnDoorTalk(Connection c, long uid, CancellationToken stop)
    {
        if (OwnDungeons.Behind(uid) is not { } plan) return false;
        string owner = OwnerOf(c);
        var copy = _instances.Sites(plan.Name, owner).FirstOrDefault(i => !i.Site!.Building);
        if (copy is { Site.Over: true } && Inside(copy).Length == 0) { CloseCopy(copy); copy = null; } // the last run is over
        if ((copy ?? OpenSite(owner, plan, false)) is not { } open) await Tell(c, "Too many dungeons are open right now, please try again later", stop);
        else await GoTo(c, BackTo(open), stop);
        return true;
    }

    /// <summary>The entrance of a dungeon stands here from now on, or nowhere. Everybody on the map sees it at once.</summary>
    string PlaceDoor(Connection me, string name, bool stands)
    {
        if (OwnDungeons.Of(name) is not { } plan) return "There is no dungeon with this name";
        if (stands && (me.Place.Copy is not null || me.Place.Map == HomeRules.Map || Secluded.Is(me.Place.Map) || Travel.IsPlayground(me.Place.Map))) return "The entrance has to stand in the open world";
        if (OwnDungeons.DoorOf(plan) is { } old) foreach (var o in SignedIn().Where(o => o.InWorld && o.Place.Map == plan.Door!.Map && o.Hide(old.Uid))) o.Post(World.SyncLeave, World.Leave([old.Uid]));
        if (OwnDungeons.Put(plan with { Door = stands ? new(me.Place.Map, SpotOf(me)) : null }) is not { } now) return "This place cannot be used";
        if (OwnDungeons.DoorOf(now) is { } door) foreach (var o in SignedIn().Where(o => o.InWorld && o.Place.Copy is null && o.Place.Map == me.Place.Map)) Present(o, door);
        foreach (var copy in _instances.Sites(plan.Name)) copy.Site!.Plan = copy.Site.Plan with { Door = now.Door };
        return stands ? $"The entrance to {plan.Name} stands here, for everybody" : $"{plan.Name} has no entrance any more";
    }

    /// <summary>One piece takes its place on a copy. What belongs to a later part waits, or is not there yet.</summary>
    void SetUp(Instance copy, OwnDungeons.Piece piece)
    {
        var site = copy.Site!;
        if (piece.Later && !site.Building && piece.Part > site.Part) return; // they come with their part
        var added = new List<long>();
        void Fighter(Quests.Npc npc, float[]? home)
        {
            var e = _fight.Add(piece.Health > 0 ? npc with { Size = npc.Size * piece.Health } : npc, copy.Map, copy.Uid);
            if (home is not null) e.Off = (piece.At[0] - home[0], piece.At[1] - home[1], piece.At[2] - home[2]);
            e.Airy = Waits(site, piece.Part);
            added.Add(npc.Uid);
            foreach (var o in Watching(copy)) Present(o, e);
        }
        switch (piece.Kind)
        {
            case OwnDungeons.Boss when Dungeons.BossOf(piece.From, piece.Mode, piece.Tid) is { } boss: Fighter(Dungeons.Guest(piece.From, piece.Mode, boss, piece.At), boss.Place); break;
            case OwnDungeons.Pack:
                var round = piece.To is { } end ? new Dungeons.Round(false, [piece.At, end], [Rests, Rests]) : null;
                long band = Interlocked.Increment(ref _lastChest);
                foreach (var spot in SpotsOf(copy.Map, piece))
                    if (Dungeons.Common(piece.From, piece.Mode, piece.Tid, spot) is { } npc) Fighter(round is null ? npc : npc with { Walks = new(round, band, spot[0] - piece.At[0], spot[1] - piece.At[1]) }, null);
                break;
            case OwnDungeons.Wall when site.Building || piece.Part >= site.Part: _fight.Raise(copy.Uid, piece.Id, On(copy, piece.At), On(copy, piece.To!), !site.Building); break;
            case OwnDungeons.Portal when site.Building || piece.Part < site.Part: PutPortal(copy, piece.At, piece.Id, piece.Part >= site.Plan.Parts); break;
            case OwnDungeons.Switch: Show(copy, Dungeons.SwitchAt(Interlocked.Increment(ref _lastChest), piece.At), piece.Id); break;
            case OwnDungeons.Chest when site.Building && Dungeons.ChestOf(piece.From, piece.Mode, piece.Tid) is { } box: Show(copy, new(box.Tid, Interlocked.Increment(ref _lastChest), piece.At[0], piece.At[1], piece.At[2], piece.At[3], box.Template), piece.Id); break;
        }
        if (added.Count > 0) site.Stands[piece.Id] = [.. added];
    }

    /// <summary>One in the middle, the others around him, where there is ground.</summary>
    static IEnumerable<float[]> SpotsOf(int map, OwnDungeons.Piece piece)
    {
        const double Apart = 230;
        for (int i = 0; i < piece.Count; i++)
        {
            double turn = (piece.At[3] + (i == 0 ? 0 : 360.0 * (i - 1) / (piece.Count - 1))) * Math.PI / 180, far = i == 0 ? 0 : Apart, x = piece.At[0] + Math.Cos(turn) * far, y = piece.At[1] + Math.Sin(turn) * far;
            double z = i == 0 ? piece.At[2] : Floor.At(map, x, y, piece.At[2]);
            yield return Math.Abs(z - piece.At[2]) > 200 ? piece.At : [(float)x, (float)y, (float)z, piece.At[3]];
        }
    }

    /// <summary>Enemies of a later part wait as long as a wall or a portal is between.</summary>
    static bool Waits(Site site, int part) => site.Building || Enumerable.Range(site.Part, Math.Max(0, part - site.Part)).Any(site.Plan.Closes);

    void PutPortal(Instance copy, float[] at, int piece, bool leadsOut) => Show(copy, Dungeons.PortalAt(Interlocked.Increment(ref _lastChest), at, leadsOut), piece);

    void Show(Instance copy, Quests.Npc npc, int piece)
    {
        copy.Site!.Shown[npc.Uid] = (npc, piece);
        foreach (var o in Watching(copy)) Present(o, npc);
    }

    IEnumerable<Connection> Watching(Instance copy) => copy.Site is { Filled: true } ? OnScene(copy.Uid).Where(o => o.InWorld) : [];

    /// <summary>For whoever arrives. Enemies and chests come like everywhere, the walls a moment later.</summary>
    void PresentSite(Connection c)
    {
        if (c.Place.Copy?.Site is { } site) foreach (var (npc, _) in site.Shown.Values) Present(c, npc);
    }

    // ---- playing ----

    /// <summary>An enemy of such a dungeon has fallen. Helpers a boss has called do not count.</summary>
    void SiteFallen(Instance copy, Enemy enemy) { if (enemy.CalledBy == 0) Proceed(copy, enemy.Home); }

    bool StandsIn(Instance copy, int part)
    {
        var here = _fight.On(copy.Uid).Select(e => e.Npc.Uid).ToHashSet();
        var site = copy.Site!;
        return site.Plan.Pieces.Any(p => p.Part == part && (p.Kind == OwnDungeons.Switch ? !site.Pulled.ContainsKey(p.Id) : site.Stands.TryGetValue(p.Id, out var uids) && uids.Any(here.Contains)));
    }

    /// <summary>Whether a part is over, and what comes then. Last: where the last enemy or switch stood.</summary>
    void Proceed(Instance copy, Quests.Npc? last)
    {
        if (copy.Site is not { Building: false } site) return;
        lock (site.Gate)
        {
            if (site.Over) return;
            int before = site.Part;
            while (!site.Over && !StandsIn(copy, site.Part))
            {
                int part = site.Part++;
                foreach (var piece in site.Plan.Pieces.Where(p => p.Part == part))
                    switch (piece.Kind)
                    {
                        case OwnDungeons.Wall: _fight.Lower(copy.Uid, piece.Id); break;
                        case OwnDungeons.Portal: PutPortal(copy, piece.At, piece.Id, site.Over); break;
                        case OwnDungeons.Chest: PutOwnChest(copy, piece); break;
                    }
                foreach (var piece in site.Plan.Pieces.Where(p => p.Later && p.Part == site.Part)) SetUp(copy, piece);
            }
            if (site.Part == before) return;
            foreach (var piece in site.Plan.Pieces) if (piece.Part >= before && !Waits(site, piece.Part) && site.Stands.TryGetValue(piece.Id, out var uids)) _fight.Hold(uids, false);
            if (site.Over)
            {
                if (!site.Plan.Pieces.Any(p => p.Part == site.Plan.Parts && p.Kind == OwnDungeons.Portal))
                    PutPortal(copy, last is null ? site.Plan.Enter : [(float)last.X, (float)last.Y, (float)last.Z, (float)last.Face], 0, true);
                if (last is not null) TellCopy(copy, $"{site.Plan.Name}: everything is done. The portal that leads out has opened");
            }
            else if (last is not null) TellCopy(copy, $"Part {site.Part} of {site.Plan.Parts} begins");
        }
    }

    void PutOwnChest(Instance copy, OwnDungeons.Piece piece)
    {
        if (Dungeons.ChestOf(piece.From, piece.Mode, piece.Tid) is not { } box) return;
        var npc = new Quests.Npc(box.Tid, Interlocked.Increment(ref _lastChest), piece.At[0], piece.At[1], piece.At[2], piece.At[3], box.Template, Dungeons.All[piece.From].Modes[piece.Mode].Level) { Mode = piece.Mode };
        var chest = _chests[npc.Uid] = new(npc, copy, null, new(Inside(copy).Select(o => KeyValuePair.Create(Pid(o.Selected!), 1.0)))) { Of = (piece.From, piece.Mode) };
        foreach (var o in OnScene(copy.Uid)) PresentChest(o, chest);
    }

    /// <summary>A click on something that belongs to such a dungeon. False if it does not.</summary>
    async Task<bool> SiteTalk(Connection c, long uid, CancellationToken stop)
    {
        if (c.Place.Copy is not { Site: { } site } copy || !site.Shown.TryGetValue(uid, out var it)) return false;
        if (!Allowed(c, IsNear(c.Place, it.Npc), "portal too far away")) return true;
        var piece = site.Plan.Pieces.FirstOrDefault(p => p.Id == it.Piece);
        if (piece is { Kind: OwnDungeons.Switch }) await PullOwn(c, copy, piece, it.Npc, stop);
        else if (piece is { Kind: OwnDungeons.Chest }) await Tell(c, $"This chest opens when part {piece.Part} is over", stop);
        else if (piece is null || piece.Part >= site.Plan.Parts) await LeaveDungeon(c, stop);
        else if (site.Plan.StartOf(piece.Part + 1) is { } start) await GoTo(c, On(copy, start), stop);
        else await Tell(c, $"This portal leads nowhere yet. Part {piece.Part + 1} needs a place where it begins", stop);
        return true;
    }

    async Task PullOwn(Connection c, Instance copy, OwnDungeons.Piece piece, Quests.Npc lever, CancellationToken stop)
    {
        var site = copy.Site!;
        if (site.Building) { await Tell(c, $"Part {piece.Part} is not over before somebody pulls this switch", stop); return; }
        if (site.Pulled.ContainsKey(piece.Id)) { await Tell(c, "Somebody has pulled this switch already", stop); return; }
        if (piece.Part > site.Part) { await Tell(c, "This switch does not move yet", stop); return; }
        await Cast(c, PullTime, "Pulling the switch", () =>
        {
            if (c.Place.Copy != copy || !Allowed(c, IsNear(c.Place, lever), "switch too far away") || !site.Pulled.TryAdd(piece.Id, 0)) return Task.FromResult(false);
            int left = site.Plan.Pieces.Count(p => p.Kind == OwnDungeons.Switch && p.Part == piece.Part && !site.Pulled.ContainsKey(p.Id));
            TellCopy(copy, left == 0 ? "The switch gives way" : $"The switch gives way. {left} more to pull");
            Proceed(copy, lever);
            return Task.FromResult(true);
        }, stop);
    }

    /// <summary>Where one comes back to: the beginning of the part that is being played, or of the last one before that has a beginning.</summary>
    static Place SiteStart(Instance copy)
    {
        var site = copy.Site!;
        for (int part = Math.Min(site.Part, site.Plan.Parts); part > 1; part--) if (site.Plan.StartOf(part) is { } at) return On(copy, at);
        return On(copy, site.Plan.Enter);
    }

    /// <summary>Once a second: the words of a place for whoever comes close for the first time.</summary>
    void ReadWords(Connection c, Instance copy)
    {
        if (copy.Site is not { } site || c.Selected is null) return;
        foreach (var piece in site.Plan.Pieces)
            if (piece is { Kind: OwnDungeons.Words, Text.Length: > 0 } && (site.Building || piece.Part <= site.Part) && Math.Abs(piece.At[2] - c.Place.Z) < 800
                && Math.Sqrt(Math.Pow(piece.At[0] - c.Place.X, 2) + Math.Pow(piece.At[1] - c.Place.Y, 2)) < WordsReach && site.Read.TryAdd((Pid(c.Selected), piece.Id), 0))
            {
                c.Post(World.ScriptFrame, Pickle.Pack(World.Warning(WordsColor, piece.Text)));
                _ = Tell(c, piece.Text, CancellationToken.None);
            }
    }
    const string WordsColor = "yellow";

    // ---- building ----

    /// <summary>What the page needs to show about these dungeons.</summary>
    static object OwnOverview(Connection? me) => new
    {
        plans = OwnDungeons.All.Select(p => new { name = p.Name, map = p.Map, mapName = Travel.TitleOf(p.Map), pieces = p.Pieces.Length, parts = p.Parts, door = p.Door is { } d ? Travel.TitleOf(d.Map) : null }),
        here = me?.Place.Copy is not { Site: { } site } ? null : new
        {
            name = site.Plan.Name, building = site.Building, part = site.Part, parts = site.Plan.Parts, begun = site.Ends.ContainsKey(Pid(me.Selected!)),
            pieces = site.Plan.Pieces.OrderBy(p => p.Part).ThenBy(p => p.Id).Select(p => new { id = p.Id, kind = p.Kind, part = p.Part, tid = p.Tid, from = p.From, mode = p.Mode, count = p.Count, health = p.Health, later = p.Later, walks = p.Kind == OwnDungeons.Pack && p.To is not null, text = p.Text ?? "", name = p.Tid != 0 ? OwnDungeons.NamesOf(p.Tid) : null }),
        },
    };

    /// <summary>Whom one can put into a dungeon: every boss and every ordinary enemy of the dungeons, and whose loot a chest can have.</summary>
    internal static object OwnChoices() => new
    {
        bosses = Dungeons.All.SelectMany(d => d.Value.Stops.Append(d.Value.Hidden).OfType<Dungeons.Stop>().SelectMany(s => s.Bosses).DistinctBy(b => b.Tid).Select(b => new
        {
            tid = b.Tid, map = d.Key, name = OwnDungeons.NamesOf(b.Tid), modes = b.Difficulties.Where(d.Value.Modes.ContainsKey), chests = b.Difficulties.Where(m => d.Value.Modes.ContainsKey(m) && Dungeons.ChestOf(d.Key, m, b.Tid) is not null),
        })),
        enemies = Dungeons.All.SelectMany(d => Dungeons.CommonOf(d.Key).Select(k => k.TryGetValue("tid", out var tid) ? tid.GetInt32() : 0).Where(tid => tid != 0).Select(tid => new { tid, map = d.Key, name = OwnDungeons.NamesOf(tid), modes = d.Value.Modes.Keys })),
    };

    /// <summary>What a button of the page for these dungeons wants. Text is what to do, Name the dungeon or the words, Value the part, Target the dungeon an enemy is from.</summary>
    async Task<string> BuildWish(Connection me, Wish o, Connection[] who, CancellationToken stop)
    {
        switch (o.Text)
        {
            case "new":
            {
                string name = OwnDungeons.Clean(o.Name);
                if (name.Length == 0) return "The dungeon needs a name";
                if (OwnDungeons.Of(name) is not null) return "There is a dungeon with this name already";
                int map = o.Id > 0 ? o.Id : me.Place.Map;
                if (map == HomeRules.Map || Travel.IsPlayground(map) || Secluded.Is(map)) return "No dungeon can be built on this map";
                var enter = map == me.Place.Map ? SpotOf(me) : Dungeons.All.ContainsKey(map) ? Flat(Dungeons.Arrival(map, 0)) : Travel.Command($"!map {map}", me.Place.Map) is { } there ? Flat(there) : null;
                if (enter is null) return "Nobody can travel to this map";
                bool filled = o.On && Dungeons.All.TryGetValue(map, out var d) && d.Modes.ContainsKey(o.Mode);
                if (filled) enter = Flat(Dungeons.Arrival(map, 0));
                if (OwnDungeons.Put(new(name, map, enter, filled ? [.. Original(map, o.Mode)] : [])) is null) return "This dungeon cannot be saved";
                return await EnterSite([me], name, true, false, stop);
            }
            case "build": return await EnterSite([me], o.Name, true, false, stop);
            case "play": return await EnterSite(who.Length == 0 ? [me] : who, o.Name, false, o.On, stop);
            case "door": return PlaceDoor(me, o.Name, o.On);
            case "remove":
                foreach (var copy in _instances.Sites(o.Name)) { foreach (var c in Inside(copy)) await With(c, stop, () => c.InWorld ? LeaveDungeon(c, stop) : Task.CompletedTask); CloseCopy(copy); }
                PlaceDoor(me, o.Name, false);
                return OwnDungeons.Remove(o.Name) ? $"{OwnDungeons.Clean(o.Name)} is gone. Its file stays in data/dungeons with the ending .removed" : "There is no dungeon with this name";
        }
        if (me.Place.Copy is not { Site: { Building: true } site } here) return "Open a dungeon to build first";
        int part = Math.Clamp((int)o.Value, 1, OwnDungeons.MostParts);
        float[] at = SpotOf(me);
        OwnDungeons.Piece? added = null;
        switch (o.Text)
        {
            case "boss" when Dungeons.BossOf((int)o.Target, o.Mode, o.Id) is not null: added = new(OwnDungeons.Boss, part, at) { Tid = o.Id, From = (int)o.Target, Mode = o.Mode }; break;
            case "pack" when Dungeons.IsCommon((int)o.Target, o.Mode, o.Id): added = new(OwnDungeons.Pack, part, at) { Tid = o.Id, From = (int)o.Target, Mode = o.Mode, Count = Math.Clamp(o.Count, 1, OwnDungeons.MostOfPack) }; break;
            case "chest" when Dungeons.ChestOf((int)o.Target, o.Mode, o.Id) is not null: added = new(OwnDungeons.Chest, part, at) { Tid = o.Id, From = (int)o.Target, Mode = o.Mode }; break;
            case "chest": return "This boss has no chest";
            case "wall" when site.Ends.TryRemove(Pid(me.Selected!), out var end):
                if (Math.Abs(end[0] - at[0]) + Math.Abs(end[1] - at[1]) < 100) return "Both ends are at the same place. Go to the other end first";
                added = new(OwnDungeons.Wall, part, end) { To = at };
                break;
            case "wall": site.Ends[Pid(me.Selected!)] = at; return "One end of the wall is here. Go to the other end and press the button again";
            case "portal": added = new(OwnDungeons.Portal, part, at); break;
            case "switch" when Barriers.Lever is not null: added = new(OwnDungeons.Switch, part, at); break;
            case "start" when part == 1: return Change(here, site.Plan with { Enter = at }) ? "The players arrive here" : "This place cannot be used";
            case "start":
                foreach (var old in site.Plan.Pieces.Where(p => p.Kind == OwnDungeons.Start && p.Part == part).ToArray()) Change(here, site.Plan with { Pieces = [.. site.Plan.Pieces.Where(p => p != old)] });
                added = new(OwnDungeons.Start, part, at);
                break;
            case "words" when o.Name.Trim().Length > 0: added = new(OwnDungeons.Words, part, at) { Text = o.Name.Trim() }; break;
            case "words": return "Write down first what the players shall read";
        }
        if (added is not null)
        {
            if (site.Plan.Pieces.Length >= OwnDungeons.MostPieces) return $"A dungeon has room for {OwnDungeons.MostPieces} pieces";
            added = added with { Id = site.Plan.Pieces.Select(p => p.Id).DefaultIfEmpty().Max() + 1 };
            return Change(here, site.Plan with { Pieces = [.. site.Plan.Pieces, added] }) ? "" : "This cannot be put here";
        }
        if (site.Plan.Pieces.FirstOrDefault(p => p.Id == o.Id) is not { } piece) return "This cannot be done";
        OwnDungeons.Plan Now(OwnDungeons.Piece? now) => site.Plan with { Pieces = [.. site.Plan.Pieces.Select(p => p == piece ? now : p).OfType<OwnDungeons.Piece>()] };
        switch (o.Text)
        {
            case "take": return Change(here, Now(null)) ? "" : "This cannot be done";
            case "move": return Change(here, Now(piece with { At = at, To = piece.To is { } to ? [to[0] + at[0] - piece.At[0], to[1] + at[1] - piece.At[1], to[2] + at[2] - piece.At[2], to[3]] : null })) ? "" : "This cannot be put here";
            case "part": return Change(here, Now(piece with { Part = part })) ? "" : "This cannot be done";
            case "health" when o.Value is > 0 and <= 100: return Change(here, Now(piece with { Health = Math.Abs(o.Value - 1) < 0.001 ? 0 : o.Value })) ? "" : "This cannot be done";
            case "later" when piece.Kind is OwnDungeons.Boss or OwnDungeons.Pack: return Change(here, Now(piece with { Later = o.On })) ? "" : "This cannot be done";
            case "walk" when piece.Kind == OwnDungeons.Pack: return Change(here, Now(piece with { To = at })) ? "" : "This cannot be put here";
            case "stand" when piece.Kind == OwnDungeons.Pack: return Change(here, Now(piece with { To = null })) ? "" : "This cannot be done";
            case "go": await Bring([me], On(here, piece.At), stop); return "";
            default: return "This cannot be done";
        }
    }

    static float[] Flat(Place p) => [(float)p.X, (float)p.Y, (float)p.Z, (float)p.Face];

    /// <summary>The plan is another one from now on. On the copy where somebody builds only what is different comes and goes.</summary>
    bool Change(Instance copy, OwnDungeons.Plan plan)
    {
        var site = copy.Site!;
        lock (site.Gate)
        {
            if (OwnDungeons.Put(plan) is not { } now) return false;
            var before = site.Plan;
            site.Plan = now;
            bool shifted = before.Parts != now.Parts; // the portal of the last part leads out and looks different
            foreach (var old in before.Pieces.Where(p => !now.Pieces.Contains(p) || shifted && p.Kind == OwnDungeons.Portal))
            {
                if (site.Stands.TryRemove(old.Id, out var uids)) _fight.TakeOff(uids);
                if (old.Kind == OwnDungeons.Wall) _fight.Lower(copy.Uid, old.Id);
                foreach (var (uid, it) in site.Shown.Where(s => s.Value.Piece == old.Id).ToArray())
                {
                    site.Shown.TryRemove(uid, out _);
                    foreach (var o in OnScene(copy.Uid)) if (o.Hide(uid)) o.Post(World.SyncLeave, World.Leave([uid]));
                }
                foreach (var key in site.Read.Keys.Where(k => k.Piece == old.Id)) site.Read.TryRemove(key, out _);
            }
            foreach (var piece in now.Pieces.Where(p => !before.Pieces.Contains(p) || shifted && p.Kind == OwnDungeons.Portal)) SetUp(copy, piece);
            return now.Pieces.Length == plan.Pieces.Length;
        }
    }

    /// <summary>The bosses, groups, portals and chests of a dungeon as they stand on this server, to change something about it.</summary>
    static IEnumerable<OwnDungeons.Piece> Original(int map, int difficulty)
    {
        var rules = Config.Now.Dungeons;
        var stops = Dungeons.StopsOf(map, difficulty).Take(OwnDungeons.MostParts).ToArray();
        int id = 0, kind = 0;
        foreach (var (i, stop) in stops.Index())
        {
            int part = i + 1, index = Array.IndexOf(Dungeons.All[map].Stops, stop);
            var bosses = stop.Bosses.Where(b => b.Difficulties.Contains(difficulty)).ToArray();
            if (part > 1) yield return new(OwnDungeons.Start, part, Flat(Dungeons.Arrival(map, index))) { Id = ++id };
            foreach (var b in bosses) yield return new(OwnDungeons.Boss, part, b.Place) { Id = ++id, Tid = b.Tid, From = map, Mode = difficulty };
            var kinds = Dungeons.CommonOf(map).Select(k => k.TryGetValue("tid", out var tid) ? tid.GetInt32() : 0).Where(tid => tid != 0).ToArray();
            if (kinds.Length > 0)
                foreach (var pack in stop.Groups(rules.Groups))
                    yield return new(OwnDungeons.Pack, part, pack[0]) { Id = ++id, Tid = kinds[kind++ % kinds.Length], From = map, Mode = difficulty, Count = Math.Clamp(Math.Min(rules.GroupSize, pack.Length), 1, OwnDungeons.MostOfPack) };
            if (part < stops.Length && Dungeons.ByPortal(map, index) && Dungeons.GateOf(map, index) is { } gate) yield return new(OwnDungeons.Portal, part, [(float)gate.X, (float)gate.Y, (float)gate.Z, (float)gate.Face]) { Id = ++id };
            if (Dungeons.ChestOf(map, difficulty, bosses[0].Tid) is not null && ChestPlace(map, stop) is { Length: 4 } spot) yield return new(OwnDungeons.Chest, part, spot) { Id = ++id, Tid = bosses[0].Tid, From = map, Mode = difficulty };
        }
    }
}
