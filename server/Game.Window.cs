using System.Collections.Concurrent;
namespace CloudriseReborn;

/// <summary>
/// The window of the game master beside the game: what it shows and what its buttons do. The page itself is in the folder shopadmin (master.*), <see cref="ShopAdmin"/> serves it
/// to this computer only. Who can open it could change the files of the server as well, so nobody is asked for a role here.
/// </summary>
sealed partial class Game
{
    /// <summary>What a button wants: for whom (numbers of characters), and what else it needs to know.</summary>
    internal sealed record Wish
    {
        public string Do { get; init; } = "";
        public long Me { get; init; } // the character the window speaks for
        public long[] Who { get; init; } = [];
        public int Id { get; init; }
        public int Mode { get; init; }
        public int Count { get; init; } = 1;
        public double Value { get; init; }
        public bool On { get; init; }
        public bool Strong { get; init; }
        public string Text { get; init; } = "";
        public string Name { get; init; } = "";
        public long Target { get; init; }
        public Dictionary<long, int> Ways { get; init; } = [];
    }

    /// <summary>The character of an administrator who is in the game, the chosen one if there are several.</summary>
    Connection? Master(long wished)
    {
        var all = Playing().Where(MayCommand).ToArray();
        return all.FirstOrDefault(o => Pid(o.Selected!) == wished) ?? all.FirstOrDefault();
    }

    static bool CanLeave(Connection c) => c.Place.Copy is not null || Secluded.Is(c.Place.Map);

    /// <summary>Everything that changes, the page asks once a second.</summary>
    internal object Overview(long wished)
    {
        var me = Master(wished);
        object Player(Connection o)
        {
            long pid = Pid(o.Selected!);
            return new
            {
                pid, name = NameOf(o), admin = o.Admin, vocation = o.Items?.Vocation ?? 0, level = ShownLevel(o), map = o.Place.Map, mapName = Travel.TitleOf(o.Place.Map), copy = o.Place.Copy?.Uid ?? 0, away = CanLeave(o), mode = o.Place.Copy?.Difficulty ?? 0, there = o.InWorld,
                life = Math.Round(_fight.LifeOf(pid), 3), fallen = _fight.DeathOf(pid) is not null, team = o.Team, leads = _teams.Leads(pid), kept = _fight.KeptOf(pid), warnings = WantsWarnings(o), way = WayOf(o), gear = o.Items?.GearLevel ?? 0, refused = o.Watch.Refused, rule = o.Watch.Said,
            };
        }
        object? Fight()
        {
            if (me?.Place.Copy is not { } copy || !Dungeons.All.TryGetValue(copy.Book, out var dungeon)) return null;
            var alive = _fight.On(copy.Uid).Where(e => e is { Npc.Boss: true, CalledBy: 0 }).ToArray();
            return new
            {
                map = copy.Book, mode = copy.Difficulty, look = Arenas.Look, looks = Arenas.Looks.Length, lookNumber = Array.IndexOf(Arenas.Looks, Arenas.Look) + 1,
                bosses = dungeon.Stops.SelectMany(s => s.Bosses).Concat(dungeon.Finale(copy.Difficulty)?.Bosses ?? []).Where(b => b.Difficulties.Contains(copy.Difficulty)).Select(b =>
                {
                    var e = alive.FirstOrDefault(a => a.Npc.Tid == b.Tid);
                    var plan = Choreography.Of(b.Tid, copy.Difficulty);
                    int stop = Array.FindIndex(dungeon.Stops, s => s.Bosses.Contains(b));
                    return new
                    {
                        tid = b.Tid, stop, opens = OwnPortals.Of(copy.Book, stop)?.Opens is not null, begins = OwnPortals.Of(copy.Book, stop)?.Begins is not null, uid = e?.Npc.Uid ?? 0, size = e?.Npc.Scale ?? 1, times = BossHealth.Of(b.Tid), arena = e is null ? 0 : Math.Round(Arenas.ShapeOf(copy.Book, b.Tid)?.Size / 100 ?? _fight.ArenaOf(e.Npc.Uid)), shape = Arenas.ShapeOf(copy.Book, b.Tid) is { } own ? own.IsBox ? "box" : "round" : "", marks = e is null ? 0 : _marks.GetValueOrDefault(e.Npc.Uid)?.Length ?? 0, name = plan?.Name ?? "", life = e is null ? 0 : Math.Round(Math.Max(0, e.Hp / e.MaxHp), 4), most = e is null ? 0 : Math.Round(e.MaxHp), hidden = e is null && (IsToCome(copy, b) || dungeon.Hidden?.Bosses.Contains(b) == true && !copy.HasSeen("finale-started")),
                        phase = e?.Run?.Phase.Name ?? "", phases = plan?.Phases.Select(p => p.Name) ?? [],
                    };
                }),
            };
        }
        // The names come from their own file, a buff without one is only known to the programs.
        object[] Wears(long who) => [.. _fight.Wears(who).DistinctBy(b => b.Tid).Select(b => (object)new { id = b.Tid, name = BuffNames.Of(b.Tid)?.Names ?? [], harms = BuffNames.Of(b.Tid)?.Harms ?? false, stacks = b.Stacks, left = (b.Left + 999) / 1000 })];
        object? Aim() => me is not null && NpcOf(me, me.Target) is { } npc ? new { uid = npc.Uid, tid = npc.Tid, name = npc.Text("prop_base_name"), size = npc.Scale } : null;
        long chosen = me?.Target ?? 0;
        var trials = Trials.All();
        var results = Trials.Results();
        var trial = me is null ? null : trials.FirstOrDefault(t => t.Title == me.Trial);
        return new
        {
            me = me is null ? 0 : Pid(me.Selected!), language = me?.Language ?? "", players = SignedIn().Where(o => o.Selected is not null).Select(Player), fight = Fight(), aim = Aim(), own = OwnOverview(me),
            buffs = new { mine = me is null ? [] : Wears(Pid(me.Selected!)), target = chosen == 0 || me is not null && chosen == Pid(me.Selected!) ? null : Wears(chosen) },
            rules = new { damage = Config.Now.Enemies.Damage, health = Config.Now.Bosses.Health, trust = Config.Now.TrustPlayers, walk = Config.Now.WalkToTravelPoints, limits = Config.Now.Dungeons.LootLimits, fit = Config.Now.Dungeons.FitEquipment, queue = Config.Now.Dungeons.FinderPlayers },
            trials = trials.Select((t, i) => new { number = i + 1, title = t.Title, pair = t.Together, answer = results.GetValueOrDefault(t.Title)?.Answer ?? "", note = results.GetValueOrDefault(t.Title)?.Note ?? "" }),
            trial = trial is null ? null : new { number = Array.IndexOf(trials, trial) + 1, title = trial.Title, words = trial.Words, question = trial.Question },
        };
    }

    /// <summary>What stays as it is: dungeons, places, levels of equipment.</summary>
    internal static object Lists() => new
    {
        dungeons = Dungeons.All.Select(d => new
        {
            id = d.Key, name = Travel.TitleOf(d.Key), raid = d.Value.Raid, door = d.Value.Door is not null, modes = d.Value.Modes.Select(m => new { id = m.Key, level = m.Value.Level - Levels.First + 1, gear = Dungeons.GearFor(d.Key, m.Key), min = m.Value.Min, most = m.Value.Most, name = m.Value.Name }),
            bosses = d.Value.Stops.SelectMany(s => s.Bosses).Select(b => b.Difficulties.Select(m => Choreography.Of(b.Tid, m)?.Name).FirstOrDefault(n => n is not null)).OfType<string>().Distinct(),
        }),
        places = Travel.Stations.Where(s => s.Value.Shown && !Travel.IsPlayground(s.Value.Map)).Select(s => new { id = s.Key, map = s.Value.Map, name = Travel.SpotOf(s.Key), mapName = Travel.TitleOf(s.Value.Map) }),
        bosses = WorldBosses.All.Select(b => new { number = b.Number, map = b.Map, mapName = Travel.TitleOf(b.Map), level = WorldBosses.LevelOf(b) - Levels.First + 1 }),
        tiers = Outfits.Tiers,
        ways = Enumerable.Range(0, 10).Select(v => Enumerable.Range(0, Outfits.WaysOf(v)).Select(w => Combat.RoleOf(v, w) switch { Combat.Tank => "tank", Combat.Healer => "healer", _ => v == 2 ? w == 0 ? "ranged" : "melee" : "damage" })),
    };

    /// <summary>Items by a part of their name, for the search of the window.</summary>
    internal static object FindItems(string text)
    {
        var (best, all) = Goods.Find(text, 40);
        return new
        {
            all, items = best.Select(id => new
            {
                id, name = Goods.NamesOf(id), quality = Goods.QualityOf(id), gear = Equips.Of(id)?.Level ?? 0, vocations = Items.Of(id)?.Vocations ?? 0, level = (Items.Of(id)?.Level ?? 0) - Levels.First + 1,
            }),
        };
    }

    /// <summary>Buffs by a part of their name or by their number, for the search of the window.</summary>
    internal static object FindBuffs(string text)
    {
        var (best, all) = BuffNames.Find(text, 40);
        return new { all, buffs = best.Select(id => (Id: id, It: BuffNames.Of(id)!, Kind: BuffNames.KindOf(id))).Select(b => new { id = b.Id, name = b.It.Names, says = b.It.Says, harms = b.It.Harms, time = (b.Kind?.Time ?? 0) / 1000.0, stacks = b.Kind?.Stacks ?? 1 }) };
    }

    /// <summary>An NPC or enemy on the map of this player, null if it is none.</summary>
    Quests.Npc? NpcOf(Connection c, long uid) => uid == 0 ? null : _fight.On(c.Place.Scene).FirstOrDefault(e => e.Npc.Uid == uid)?.Npc ?? Quests.On(c.Place.Map).FirstOrDefault(n => n.Uid == uid);

    /// <summary>All of a kind are as large as somebody says from now on, and everybody sees them grow or shrink.</summary>
    string Resize(Connection me, long uid, double size)
    {
        if (NpcOf(me, uid) is not { Tid: not 0 and var tid } npc) return "Choose a boss or an NPC as your target first";
        Sizes.Set(tid, size);
        foreach (var c in SignedIn().Where(c => c.InWorld))
            foreach (long one in _fight.On(c.Place.Scene).Select(e => e.Npc).Concat(Quests.On(c.Place.Map)).Where(n => n.Tid == tid).Select(n => n.Uid).Distinct())
                c.Post(World.SyncUpdate, World.Sized(one, size));
        Program.Log(FormattableString.Invariant($"Size of NPC {tid} ({npc.Text("prop_base_name")}): {size}"));
        return "";
    }

    /// <summary>A boss has so many times its usual health from now on, wherever it stands.</summary>
    string Toughen(Connection me, long uid, double times)
    {
        if (_fight.On(me.Place.Scene).FirstOrDefault(e => e.Npc.Uid == uid) is not { Npc: { Boss: true, Tid: not 0 and var tid } npc }) return "Choose a boss as your target first";
        BossHealth.Set(tid, times);
        _fight.Toughen(tid, times);
        Program.Log(FormattableString.Invariant($"Health of boss {tid} ({npc.Text("prop_base_name")}): {times} times the usual"));
        return "";
    }

    readonly ConcurrentDictionary<long, (double X, double Y)[]> _marks = []; // by the boss: the corners of his place somebody has marked so far

    /// <summary>
    /// Somebody who remembers the place of a fight walks it off and marks where he stands: its middle and then its edge, or both corners of one side and then the side opposite.
    /// </summary>
    string Mark(Connection me, long uid, string what)
    {
        if (_fight.On(me.Place.Scene).FirstOrDefault(e => e.Npc.Uid == uid) is not { Npc: { Boss: true, Tid: not 0 and var tid } npc } boss || me.Place.Copy is null) return "Choose a boss of a dungeon as your target first";
        var (x, y, map) = (me.Place.X, me.Place.Y, me.Place.Map);
        var now = Arenas.ShapeOf(map, tid);
        Arenas.Shape? next;
        switch (what)
        {
            case "middle": next = new(x, y, now is { IsBox: false } ? now.Far : Math.Clamp(_fight.ArenaOf(uid), 10, 55) * 100); break;
            case "edge":
                var (mx, my) = now is { IsBox: false } ? (now.X, now.Y) : (boss.Home.X, boss.Home.Y);
                next = new(mx, my, Math.Sqrt((x - mx) * (x - mx) + (y - my) * (y - my)));
                break;
            case "corner":
                _marks[uid] = _marks.GetValueOrDefault(uid) is [var first] ? [first, (x, y)] : [(x, y)];
                return _marks[uid].Length == 1 ? "First corner. Now the other corner of the same side" : "Both corners. Now anywhere on the side opposite";
            case "across" when _marks.GetValueOrDefault(uid) is [var one, var two]: next = Arenas.Shape.Box(one, two, (x, y)); break;
            case "across": return "Both corners of one side come first";
            case "square": next = Arenas.Square(map, boss.Home.X, boss.Home.Y, boss.Home.Z, boss.Home.Face, now?.Size ?? Math.Clamp(_fight.ArenaOf(uid), 10, 55) * 100); break;
            case "measured": next = null; break;
            default: return "This cannot be done";
        }
        if (next is { Fits: false }) return "That is too small or too large for the place of a fight";
        _marks.TryRemove(uid, out _);
        Arenas.Set(map, tid, next);
        Program.Log(FormattableString.Invariant($"Place of boss {tid} ({npc.Text("prop_base_name")}) on map {map}: {(next is null ? "as measured" : next.IsBox ? $"box around {next.X:0} {next.Y:0}, {next.Along / 50:0.#} x {next.Across / 50:0.#} m, turned by {next.Turn:0}" : $"circle around {next.X:0} {next.Y:0}, {next.Far / 100:0.#} m")}"));
        return "";
    }

    /// <summary>The next or an earlier look of the walls. Everybody sees it where a boss fights right now.</summary>
    static string ChooseLook(int by)
    {
        int count = Arenas.Looks.Length, next = ((Array.IndexOf(Arenas.Looks, Arenas.Look) + by) % count + count) % count;
        Arenas.SetLook(Arenas.Looks[next]);
        Program.Log($"Walls around a fight look like number {next + 1} of {count}: {(Arenas.Look == "" ? "nothing" : Arenas.Look)}");
        return "";
    }

    /// <summary>The place of a boss fight reaches so many metres from the boss from now on.</summary>
    string Enclose(Connection me, long uid, double metres)
    {
        if (_fight.On(me.Place.Scene).FirstOrDefault(e => e.Npc.Uid == uid) is not { Npc: { Boss: true, Tid: not 0 and var tid } npc }) return "Choose a boss as your target first";
        // One that has been walked off keeps its middle, and a square stays one
        if (Arenas.ShapeOf(me.Place.Map, tid) is { } shape) Arenas.Set(me.Place.Map, tid, shape.Sized(metres * 100));
        Arenas.Set(tid, metres);
        _fight.SetArena(tid, metres);
        Program.Log(FormattableString.Invariant($"Place of boss {tid} ({npc.Text("prop_base_name")}): {metres} metres around him"));
        return "";
    }

    /// <summary>Does what a button wants. Returns what there is to say about it, in the words of the server.</summary>
    internal async Task<string[]> Obey(Wish o, CancellationToken stop)
    {
        var said = new List<string>();
        if (Master(o.Me) is not { } me) return ["No administrator is in the game right now"];
        var who = Playing(o.Who).OrderBy(c => c == me ? 0 : 1).ToArray();
        said.AddRange(SignedIn().Where(c => c.Selected is not null && !c.InWorld && o.Who.Contains(Pid(c.Selected))).Select(c => $"{NameOf(c)} is still loading a map, please try again"));

        async Task Line(string line)
        {
            // The answers go to the chat as well. A command may take its time, but nobody waits longer than this for it.
            var heard = me.Heard = new();
            try { await Command(me, line, stop).WaitAsync(TimeSpan.FromSeconds(10), stop); }
            catch (TimeoutException) { heard.Enqueue("This takes longer, the answer comes into the chat"); }
            me.Heard = null;
            said.AddRange(heard);
        }
        async Task Travelling(Place to, bool guests = false)
        {
            foreach (var c in who.Where(c => c.Place.Copy is null || c.Place.Copy != to.Copy)) c.Guest = guests ? to.Copy : null;
            await Bring(who, to, stop);
        }

        string[] alone = ["dungeon", "again", "boss", "phase", "slay", "strength", "health", "trust", "walk", "limits", "fit", "say", "line", "test", "dummy", "size", "times", "arena", "wall", "look", "portal", "queue", "own"];
        if (who.Length == 0 && !alone.Contains(o.Do) && !(o.Do == "buff" && o.Strong)) return ["Nobody is chosen who is on a map right now"];
        switch (o.Do)
        {
            case "ready": await ForEach(who, stop, async c => said.Add(await Prepare(c, o.Id, WayFor(c), o.Strong, stop))); break;
            case "gear": await ForEach(who, stop, async c => said.Add(await Dress(c, o.Id, WayFor(c), o.Strong, stop))); break;
            case "level" when o.Id is >= 1 and <= Levels.Last - Levels.First + 1: await ForEach(who, stop, c => Lift(c, o.Id, stop)); break;
            case "supplies": await ForEach(who, stop, c => Supply(c, stop)); break;
            case "fly": await ForEach(who, stop, c => AllowFlying(c, o.On, stop)); break;
            case "heal": await ForEach(who, stop, c => { Heal(c); return Task.CompletedTask; }); break;
            case "safe": foreach (var c in who) _fight.Keep(Pid(c.Selected!), o.On); break;
            case "warnings": await ForEach(who, stop, c => { Keep(c, Warnings, o.On); return Task.CompletedTask; }); break;
            case "item" when Items.Of(o.Id) is not null: await ForEach(who, stop, async c => { c.Items!.Give(o.Id, Math.Clamp(o.Count, 1, MostGiven)); await ItemNews(c, stop); }); break;
            case "money": await ForEach(who, stop, async c => { c.Items!.Pay(Math.Clamp((long)o.Value, 0, MostMoney)); await ItemNews(c, stop); }); break;
            case "group": if (!_teams.Gather(who)) said.Add("Somebody has just left"); break;
            case "dungeon": said.Add(await Together(who.Length == 0 ? [me] : who, o.Id, o.Mode, o.On, stop)); break;
            case "again": said.Add(await Again(me, stop)); break;
            case "leave": await ForEach(who, stop, async c => { Heal(c); if (CanLeave(c)) await LeaveDungeon(c, stop); }); break;
            case "boss":
                if (me.Place.Copy is not { } copy || _fight.On(copy.Uid).FirstOrDefault(e => e.Npc.Uid == o.Target) is not { } boss) { said.Add("This boss is not here any more"); break; }
                if (who.Length == 0) who = [me];
                await Travelling(Visiting(me.Place, boss.Npc), guests: true);
                break;
            case "phase": said.Add(_fight.Skip(me.Place.Scene, o.Text) ?? "No boss with a file is fighting here"); break;
            case "slay": said.Add(_fight.Slay(Pid(me.Selected!))); break;
            case "bring": who = [.. who.Where(c => c != me)]; await Travelling(me.Place, guests: true); break;
            case "visit" when Playing([o.Target]) is [var host]: who = [me]; if (host != me) await Travelling(host.Place, guests: true); break;
            case "place" when Travel.Stations.TryGetValue(o.Id, out var station): await Travelling(station.Place); break;
            case "map" when Travel.Command($"!map {o.Id}", me.Place.Map) is { } map: await Travelling(map); break;
            case "door" when Dungeons.All.GetValueOrDefault(o.Id)?.Door is { } door: await Travelling(new(door.Map, door.Place[0] + 150, door.Place[1], door.Place[2] + 20, 180)); break;
            case "worldboss" when WorldBosses.All.FirstOrDefault(b => b.Number == o.Id) is { } wild: await Travelling(new(wild.Map, wild.Place[0] + 600, wild.Place[1], wild.Place[2] + 50, 180)); break;
            case "strength" when o.Value is >= 0 and <= 10: Config.Now = Config.Now with { Enemies = Config.Now.Enemies with { Damage = o.Value } }; break;
            case "health" when o.Value is > 0 and <= 100: Config.Now = Config.Now with { Bosses = Config.Now.Bosses with { Health = o.Value } }; break;
            case "size" when Sizes.Fits(o.Value): said.Add(Resize(me, o.Target != 0 ? o.Target : me.Target, Math.Round(o.Value, 2))); break;
            case "wall": said.Add(Mark(me, o.Target != 0 ? o.Target : me.Target, o.Text)); break;
            case "look": said.Add(ChooseLook((int)Math.Clamp(o.Value, -1000, 1000))); break;
            case "arena" when Arenas.Fits(o.Value): said.Add(Enclose(me, o.Target != 0 ? o.Target : me.Target, Math.Round(o.Value))); break;
            case "portal": said.Add(PlacePortal(me, o.Text, o.Id)); break;
            case "own": said.Add(await BuildWish(me, o, who, stop)); break;
            case "times" when BossHealth.Fits(o.Value): said.Add(Toughen(me, o.Target != 0 ? o.Target : me.Target, Math.Round(o.Value, 2))); break;
            case "buff" when BuffNames.KindOf(o.Id) is not null: // for the chosen players, or for whatever the administrator has as his target
                long aim = o.Target != 0 ? o.Target : me.Target;
                if (o.Strong && aim == 0) { said.Add("Choose a boss or an NPC as your target first"); break; }
                foreach (long one in o.Strong ? [aim] : who.Select(c => Pid(c.Selected!)).ToArray())
                    if (!o.On) _fight.Strip(one, o.Id);
                    else if (!_fight.Endow(one, o.Id, o.Count, (int)Math.Clamp(o.Value, 0, LongestBuff) * 1000)) said.Add("Something keeps this buff away");
                break;
            case "trust": Config.Now = Config.Now with { TrustPlayers = o.On }; break;
            case "walk": Config.Now = Config.Now with { WalkToTravelPoints = o.On }; break;
            case "queue" when o.Value is >= 0 and <= 20: Config.Now = Config.Now with { Dungeons = Config.Now.Dungeons with { FinderPlayers = (int)o.Value } }; break;
            case "limits": Config.Now = Config.Now with { Dungeons = Config.Now.Dungeons with { LootLimits = o.On } }; break;
            case "fit":
                Config.Now = Config.Now with { Dungeons = Config.Now.Dungeons with { FitEquipment = o.On } };
                await ForEach([.. SignedIn().Where(c => c is { InWorld: true, Items: { } bag } && bag.Most != MostGear(c))], stop, c => { c.Items!.Most = MostGear(c); ShowOutfit(c, c.Items); return Task.CompletedTask; });
                break;
            case "kick": foreach (var c in who.Where(c => c != me)) c.Dismiss("by the game master", Connection.TakenOut); break;
            case "say" when o.Text.Trim().Length > 0: await Line("!announce " + o.Text.Trim()); break;
            case "line" when o.Text.TrimStart().StartsWith('!'): await Line(o.Text.Trim()); break;
            case "dummy": await Line(o.On ? "!dummy" : "!dummy off"); break;
            case "test" when o.Text.TrimStart('!') is var words && Trials.IsOwn(words): await Line("!" + words); break;
            default: said.Add("This cannot be done"); break;
        }
        me.Log($"Game master: {o.Do}{(o.Id != 0 ? $" {o.Id}" : "")}{(o.Mode != 0 ? $" {o.Mode}" : "")} for {string.Join(", ", who.Select(NameOf))}");
        return [.. said.Where(s => s.Length > 0)];

        int? WayFor(Connection c) => o.Ways.TryGetValue(Pid(c.Selected!), out int way) ? way : null;
    }
}
