using System.Collections.Concurrent;

namespace CloudriseReborn;

/// <summary>
/// The battle companions, see <see cref="Allies"/>. Whoever enters one of ten dungeons alone or as the leader of a group chooses up to two in the window of the client (addons/FightNpc), which
/// sends their numbers along with the entry (addons/EntranceToDungeonsNew). They belong to the copy and to the player who brought them, only fill places no player needs, and go when that
/// player leaves or the copy is reset. With one of them the smallest size of a group does not count. They are no players: no loot, no rolls, no progress of their own. How they fight is in Fight.Allies.cs.
/// </summary>
sealed partial class Game
{
    const string AllyValues = "\0\0player.Fightnpc.", AlliesChanged = "NpcFightCvChange";
    const int HelpUpTime = 4000; // OnNpcBeforeInteract in combat/assistnpc/common

    /// <summary>Who came along into a copy. Ids: those who are there at the moment. Absent: since when the player they belong to is not there.</summary>
    sealed class Company(long owner, Allies.Kind[] kinds)
    {
        public readonly long Owner = owner;
        public Allies.Kind[] Kinds = kinds;
        public long[] Ids = [];
        public long Absent;
        public bool Lost; // the connection, and not back on the copy since: whoever signs in again stands at the entrance first
    }
    readonly ConcurrentDictionary<int, Company> _companies = []; // by the number of the copy
    readonly Lock _companyLock = new(); // comes before the locks of the fight and the world

    /// <summary>How many have room in a dungeon, only for the self-test. Otherwise it is what the client names.</summary>
    public static int? MostInside { get => OwnMostInside.Now; set => OwnMostInside.Now = value; }
    static readonly Setting<int?> OwnMostInside = new(null);

    internal int CompaniesForTest => _companies.Count;
    internal long[] MatesForTest(long pid) => [.. _teams.Mates(pid).Select(o => Pid(o.Selected!))];

    static bool HasAllies(Connection c) => Config.Now.Dungeons.Companions is { On: true } set && (c.Items?.Level ?? 0) - Levels.First + 1 >= set.FromLevel;

    /// <summary>The window of the client only opens for somebody who has one of them. It reads that from the values of the character.</summary>
    Task SendAllies(Connection c, CancellationToken stop)
    {
        var (values, events) = (new LuaTable(), new LuaTable());
        if (HasAllies(c) && _fight.HasAllies)
            foreach (int group in Config.Now.Dungeons.Companions.Groups.Where(g => Allies.All.Kinds.Any(k => k.Group == g)).Distinct())
            {
                values.Set($"{AllyValues}bActive_{group}", true).Set($"{AllyValues}npcLevel_{group}", (long)Config.Now.Dungeons.Companions.Level);
                events.Set($"{AlliesChanged}|{AllyValues}bActive_{group}", true);
            }
        return values.Hash.Count == 0 ? Task.CompletedTask : c.Send(stop, CustomValues, Pid(c.Selected!), values, false, events);
    }

    /// <summary>Whom the player wants to take along: nobody is an empty list. Null if that is not possible, the client would not have offered it.</summary>
    Allies.Kind[]? Chosen(Connection c, int map, int difficulty, object? asked, out string why)
    {
        why = "";
        if (asked is null or LuaTable { Array.Count: 0, Hash.Count: 0 }) return [];
        var wanted = asked is LuaTable { Hash.Count: 0 } list && list.Array.All(v => v is long) ? list.Array.Select(v => Allies.Of((long)v!)).ToArray() : [null];
        var set = Config.Now.Dungeons.Companions;
        var mates = _teams.Mates(Pid(c.Selected!));
        if (!set.On || !_fight.HasAllies) why = "This server has no companions for dungeons";
        else if (!HasAllies(c)) why = $"Companions join you from level {set.FromLevel} on";
        else if (!Allies.Maps.Contains(map)) why = "Companions do not enter this dungeon";
        else if (c.Team != 0 && !_teams.Leads(Pid(c.Selected!))) why = "Only the leader of the group chooses companions";
        else if (wanted.Length > Allies.Most || wanted.Any(k => k is null || !set.Groups.Contains(k.Group)) || wanted.DistinctBy(k => k!.Group).Count() != wanted.Length) why = "These companions cannot come along";
        else if (Dungeons.All.TryGetValue(map, out var dungeon) && dungeon.Modes.TryGetValue(difficulty, out var mode) && Math.Max(1, mates.Count) + wanted.Length > (MostInside ?? mode.Most)) why = "Your group has no room for so many companions";
        else return wanted!;
        c.Log("Companions refused: " + why);
        return null;
    }

    /// <summary>They belong to this copy from now on and come as soon as the player is there. A new choice takes the place of the last one, but not while somebody fights.</summary>
    void Hire(Connection c, Instance copy, Allies.Kind[] kinds)
    {
        if (_fight.IsBattle(copy.Uid)) return;
        lock (_companyLock)
        {
            SendAlliesOff(copy.Uid);
            if (!copy.Closed) _companies[copy.Uid] = new(Pid(c.Selected!), kinds);
        }
        c.Log($"Companions for copy {copy.Uid}: {string.Join(", ", kinds.Select(k => k.Tid))}");
    }

    /// <summary>The player has arrived on a copy and sees who came along. Those of his own come to him.</summary>
    void BringAllies(Connection c)
    {
        if (c.Place.Copy is not { } copy) return;
        long pid = Pid(c.Selected!);
        long[] ids;
        lock (_companyLock)
        {
            if (!_companies.TryGetValue(copy.Uid, out var all)) return;
            if (all.Owner == pid)
            {
                (all.Absent, all.Lost) = (0, false);
                MakeRoom(copy, all);
                if (all.Ids.Length == 0) all.Ids = [.. all.Kinds.Select((k, i) => _fight.Join(k, pid, i, LevelOf(copy), Config.Now.Dungeons.Companions.Strength, c.Place).Id)];
                else _fight.Rally(pid);
            }
            ids = all.Ids;
        }
        foreach (var o in OnScene(copy.Uid)) ShowAllies(o, ids, o == c);
    }

    /// <summary>The client counts their levels like those of equipment. What a dungeon is made for is enough, otherwise they would defeat the older ones alone.</summary>
    static int LevelOf(Instance copy) => (Config.Now.Dungeons.Companions.Fit ? Dungeons.GearFor(copy.Book, copy.Difficulty) : Dungeons.MostGear(copy.Book, copy.Difficulty)) is > 0 and var most ? Math.Min(most, Config.Now.Dungeons.Companions.Level) : Config.Now.Dungeons.Companions.Level;

    void ShowAllies(Connection to, long[] ids, bool anew)
    {
        if (to.Selected is not { } actor) return;
        foreach (long id in ids)
        {
            if (_fight.AllyOf(id) is not { } a || Combat.Create(a.Kind.Tid, a.At) is not { } npc) continue;
            lock (_world)
            {
                if (!to.InWorld || to.Place.Scene != a.At.Scene || to.Sees(id) && !anew) continue;
                long team = _online.GetValueOrDefault(a.Owner)?.Team ?? to.Team;
                to.Show(id);
                to.Post(World.SyncEnter, World.EnterAlly(id, npc, a.Kind.Name, a.At, team, a.Level, a.Stats.Health));
                to.Post(World.SyncEnterFinish, World.EnterFinish(id));
            }
            _fight.Show(Pid(actor), id); // takes _world itself
        }
    }

    /// <summary>They only fill places. With every player who comes one of them has to go.</summary>
    void MakeRoom(Instance copy, Company all)
    {
        if (!Dungeons.All.TryGetValue(copy.Book, out var dungeon) || !dungeon.Modes.TryGetValue(copy.Difficulty, out var mode)) return;
        int room = Math.Max(0, (MostInside ?? mode.Most) - Inside(copy).Length);
        if (all.Kinds.Length <= room) return;
        foreach (long id in all.Ids.Skip(room)) SendAllyOff(id);
        (all.Kinds, all.Ids) = (all.Kinds[..room], [.. all.Ids.Take(room)]);
        Program.Log($"Companions on copy {copy.Uid}: {room} left, players need the places");
    }

    /// <summary>Once a second. They wait for somebody who has lost the connection, as long as others are there to fight on with them, and do not stay without the player who chose to leave.</summary>
    void WatchAllies()
    {
        if (_companies.IsEmpty) return;
        var there = SignedIn().Where(o => o.Selected is not null).ToDictionary(o => Pid(o.Selected!), o => o.Place.Copy);
        foreach (var (uid, all) in _companies)
            lock (_companyLock)
            {
                if (_companies.GetValueOrDefault(uid) != all) continue;
                if (_instances.ByUid(uid) is not { Closed: false } copy) { SendAlliesOff(uid); continue; }
                bool online = there.TryGetValue(all.Owner, out var at);
                if (online && at == copy) { (all.Absent, all.Lost) = (0, false); MakeRoom(copy, all); continue; }
                long now = Environment.TickCount64;
                if (all.Absent == 0) all.Absent = now;
                all.Lost |= !online;
                // On the way in the player is still on the map before
                if (!all.Lost && (all.Ids.Length > 0 || now - all.Absent > 60_000)) SendAlliesOff(uid);
                else if (all.Lost && all.Ids.Length > 0 && (!there.ContainsValue(copy) || now - all.Absent >= (LeaveAfter ?? Config.Now.Dungeons.LeaveSeconds) * 1000L))
                {
                    foreach (long id in all.Ids) SendAllyOff(id);
                    all.Ids = []; // they come again with the player
                }
            }
    }

    void SendAlliesOff(int scene)
    {
        lock (_companyLock) if (_companies.TryRemove(scene, out var all)) foreach (long id in all.Ids) SendAllyOff(id);
    }

    void SendAllyOff(long id)
    {
        lock (_world) foreach (var o in _online.Values) if (o.Hide(id)) o.Post(World.SyncLeave, World.Leave([id]));
        _fight.Part(id);
    }

    /// <summary>A click on a companion who lies there: after four seconds it is up again, if nobody fights. False if it is none.</summary>
    async Task<bool> AllyTalk(Connection c, long uid, CancellationToken stop)
    {
        if (uid <= Fight.FirstAlly) return false;
        bool May() => _fight.AllyOf(uid) is { } a && a.At.Scene == c.Place.Scene && _fight.CanHelpUp(uid) && Math.Pow(a.At.X - c.Place.X, 2) + Math.Pow(a.At.Y - c.Place.Y, 2) < 600 * 600 && Math.Abs(a.At.Z - c.Place.Z) < 400;
        if (!May()) return true;
        await Cast(c, HelpUpTime, "Helping up", () => Task.FromResult(May() && _fight.Rise(uid)), stop);
        return true;
    }

    /// <summary>A companion takes the hand of a healer who raises it at once. False if it is none.</summary>
    bool AllyRises(long id)
    {
        if (_fight.AllyOf(id) is null) return false;
        _ = Task.Run(async () => { await Task.Delay(OfferAfter); _fight.Rise(id); });
        return true;
    }
}
