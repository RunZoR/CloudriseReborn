namespace CloudriseReborn;

/// <summary>
/// The group finder of the dungeons. Players sign up alone or as a whole group, name the roles they can take, wait for enough others,
/// and everybody has to accept before the group is put together. The messages are read from the client's modules/queue/queue and addons/SceneQueue.
/// It only decides who plays with whom: `found` then builds the group and lets it in. Nothing is saved, the lists end with the server.
/// </summary>
sealed class Finder(Func<long, IReadOnlyList<Connection>> mates, Func<long, int> sizeOf, Func<long, bool> leads, Func<Connection, int, bool> levelOk, Action<Finder.Found> found)
{
    // To the client
    const int Began = 540, Ended = 2, Matched = 514, MatchOver = 125, State = 781, AskRoles = 507, Operated = 22, Busy = 766;
    // From the client
    public const int Join = 528, Cancel = 348, Answer = 430, Ask = 471, Roles = 227;
    const int Refuse = 2, Accept = 3;

    /// <summary>The client gives everybody 15 seconds to choose the roles. This is a little more, and how long a leader waits before asking the group again.</summary>
    const int RolePatience = 20_000, AskAgain = 5_000;

    /// <summary>Size of a group and milliseconds to wait for answers, only for the self-test.</summary>
    internal static (int Players, int Patience)? Test { get => OwnTest.Now; set => OwnTest.Now = value; }
    static readonly Setting<(int Players, int Patience)?> OwnTest = new(null);

    [Flags] public enum Role { None = 0, Tank = 1, Healer = 2, Damage = 4 }

    /// <summary>A complete group: the leader first.</summary>
    public sealed record Found(int Map, int Difficulty, Connection[] Players, bool ByChance = false);

    sealed class Party(Dungeons.Queue queue, Connection[] players, long team)
    {
        public readonly Dungeons.Queue Queue = queue;
        public readonly Connection[] Players = players; // the leader first
        public readonly long Team = team;
        public readonly Dictionary<long, Role> Roles = [];
        public long Until;                              // for the choice of the roles, 0 afterwards
        public long Since;                              // server time in milliseconds, for the clock of the client
        public Match? Match;
        public bool Ready => Until == 0 && Match is null && Players.All(c => c.InWorld && c.Place.Copy is null);
    }

    sealed class Match(int id, Dungeons.Queue goal, Party[] parties, long until)
    {
        public readonly int Id = id;
        public readonly int Map = goal.Maps[Random.Shared.Next(goal.Maps.Length)]; // nobody is told before all have accepted
        public readonly int Difficulty = goal.Difficulty;
        public readonly Party[] Parties = parties;
        public readonly long Until = until;
        public readonly HashSet<long> Accepted = [];
        public Dictionary<long, Role> Places = [];
        public IEnumerable<Connection> Players => Parties.SelectMany(p => p.Players);
        /// <summary>Everybody with the number of the search they know.</summary>
        public IEnumerable<(Connection C, int Search)> Told => Parties.SelectMany(p => p.Players.Select(c => (c, p.Queue.Id)));
        public int Size => Parties.Sum(p => p.Players.Length);
    }

    readonly Lock _lock = new(); // may be held while asking the groups, never the other way round
    readonly List<Party> _parties = []; // in the order of signing up
    readonly Dictionary<long, long> _asked = [];
    int _lastMatch;

    static long Now => Environment.TickCount64;
    static long Clock => DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
    static long PidOf(Connection c) => c.Selected?["pid"] is long p ? p : 0;
    static string NameOf(Connection c) => c.Selected?["prop_base_name"] as string ?? "";
    static void Tell(Connection c, int msg, params object?[] a) { if (c.InWorld) _ = c.Send(CancellationToken.None, msg, a); }
    static void Say(Connection c, string text) { if (c is { InWorld: true, Selected: { } me }) _ = c.Send(CancellationToken.None, World.ChatMessage, 0L, World.PlayerLink(me), "Server: " + text, null); }

    /// <summary>How many make a group: what the client says, or the smaller number of the settings.</summary>
    static int Needed(Dungeons.Queue q) => Test?.Players ?? (Config.Now.Dungeons.FinderPlayers is > 0 and var own ? Math.Min(own, q.Players) : q.Players);

    Party? Of(Connection c) => _parties.Find(p => p.Players.Contains(c));

    static Role RolesOf(object?[] a, int first) =>
        (a.ElementAtOrDefault(first) is true ? Role.Tank : 0) | (a.ElementAtOrDefault(first + 1) is true ? Role.Damage : 0) | (a.ElementAtOrDefault(first + 2) is true ? Role.Healer : 0);

    /// <summary>One of the messages above. False if the values are not what the client sends.</summary>
    public bool Handle(Connection c, int msg, object?[] a)
    {
        if (a.FirstOrDefault() is not long id) return false;
        lock (_lock)
            switch (msg)
            {
                // queue, alone or with the group, fill up running groups (there is no such thing here), then the roles: tank, damage, healing
                case Join when a.ElementAtOrDefault(1) is bool alone: SignUp(c, id, alone, RolesOf(a, 3)); return true;
                case Roles: Choose(c, id, a.ElementAtOrDefault(4) is true ? Role.None : RolesOf(a, 1)); return true;
                case Cancel: if (Of(c) is { } mine && mine.Queue.Id == id) Withdraw(mine, c); return true;
                case Answer when a.ElementAtOrDefault(1) is long match && a.ElementAtOrDefault(2) is long yes and (Refuse or Accept): Reply(c, id, match, yes == Accept); return true;
                case Ask: Report(c, id); return true;
                default: return false;
            }
    }

    /// <summary>The player has left the world.</summary>
    public void Left(Connection c)
    {
        lock (_lock)
        {
            if (Of(c) is { } p) Withdraw(p, c);
            _asked.Remove(PidOf(c));
        }
    }

    /// <summary>Once a second: ends what nobody answered, and puts groups together.</summary>
    public void Tick()
    {
        lock (_lock)
        {
            foreach (var p in _parties.ToArray())
                if (!_parties.Contains(p)) continue; // went with another one
                else if (p.Players.Any(c => c.Selected is null || c.Team != p.Team) || p.Team != 0 && sizeOf(PidOf(p.Players[0])) != p.Players.Length) Drop(p, "The group has changed. You are no longer waiting for a dungeon");
                else if (p.Until != 0 && p.Until < Now) Drop(p, "Not everybody in the group has chosen a role");
            foreach (var m in _parties.Select(p => p.Match).OfType<Match>().Distinct().Where(m => m.Until < Now).ToArray())
                Undo(m, [.. m.Parties.Where(p => p.Players.Any(c => !m.Accepted.Contains(PidOf(c))))]);
            // Those who go anywhere also fill up the groups for a certain dungeon.
            foreach (var goal in _parties.Where(p => p.Ready).Select(p => p.Queue).Distinct().OrderBy(q => q.Mixed).ToArray())
                while (Pick([.. _parties.Where(p => p.Ready && p.Queue.Suits(goal))], Needed(goal)) is { } chosen) Propose(goal, chosen);
        }
    }

    // ---- inside the lock

    void SignUp(Connection c, long id, bool alone, Role roles)
    {
        long pid = PidOf(c);
        if (Dungeons.QueueOf(id) is not { } queue) { Say(c, "There is no group search for this dungeon"); return; }
        if (Of(c) is not null) { Tell(c, Busy, pid); return; }
        Connection[] players = [c];
        if (alone)
        {
            if (c.Team != 0) { Say(c, "You are in a group. Only its leader can search, for the whole group"); return; }
            if (roles == Role.None) { Say(c, "Please choose at least one role"); return; }
        }
        else
        {
            if (!leads(pid)) { Say(c, "Only the leader of a group can search for the whole group"); return; }
            players = [c, .. mates(pid).Where(m => m != c)];
            if (players.Length != sizeOf(pid)) { Say(c, "Everybody in your group has to be in the game"); return; }
            if (players.Length > Needed(queue)) { Say(c, $"This search is for {Needed(queue)} players, your group is larger"); return; }
            if (players.FirstOrDefault(m => Of(m) is not null) is { } busy) { Tell(c, Busy, PidOf(busy)); return; }
            if (_asked.GetValueOrDefault(pid) > Now) { Say(c, "Please wait a moment before you ask your group again"); return; }
        }
        if (players.FirstOrDefault(m => m.Place.Copy is not null) is { } inside) { Say(c, $"{NameOf(inside)} is in a dungeon"); return; }
        if (players.FirstOrDefault(m => !levelOk(m, queue.Level)) is { } low) { Say(c, $"This dungeon needs level {queue.Level - Levels.First + 1}, {NameOf(low)} has not reached it"); return; }

        var party = new Party(queue, players, c.Team);
        _parties.Add(party);
        if (alone) { party.Roles[pid] = roles; Begin(party); return; }
        party.Until = Now + (Test?.Patience ?? RolePatience);
        _asked[pid] = Now + (Test is null ? AskAgain : 0);
        foreach (var m in players) Tell(m, AskRoles, id, pid);
    }

    /// <summary>A member of a group says which roles it can take. No role means no.</summary>
    void Choose(Connection c, long id, Role roles)
    {
        if (Of(c) is not { } p || p.Queue.Id != id || p.Until == 0) return;
        if (roles == Role.None) { Drop(p, $"{NameOf(c)} does not want to search now"); return; }
        p.Roles[PidOf(c)] = roles;
        if (p.Roles.Count < p.Players.Length) return;
        p.Until = 0;
        Begin(p);
    }

    static void Begin(Party p)
    {
        if (p.Since == 0) p.Since = Clock;
        foreach (var c in p.Players) Tell(c, Began, p.Queue.Id);
    }

    void Withdraw(Party p, Connection by)
    {
        if (p.Match is { } m) Decline(m, by);
        else Drop(p, p.Players.Length > 1 ? $"{NameOf(by)} has ended the search" : null);
    }

    void Drop(Party p, string? why)
    {
        if (p.Match is { } m) { Undo(m, [p]); return; }
        _parties.Remove(p);
        foreach (var c in p.Players)
        {
            Tell(c, Ended, p.Queue.Id, 0L, 0L);
            if (why is not null) Say(c, why);
        }
    }

    /// <summary>Parties that make exactly one group, those who have waited longest first. Null if there is no such choice.</summary>
    static Party[]? Pick(Party[] waiting, int size)
    {
        var ways = new Party[]?[size + 1];
        ways[0] = [];
        foreach (var p in waiting)
            for (int sum = size - p.Players.Length; sum >= 0; sum--)
                if (ways[sum] is { } way && ways[sum + p.Players.Length] is null)
                {
                    ways[sum + p.Players.Length] = [.. way, p];
                    if (ways[size] is { } full) return full;
                }
        return null;
    }

    void Propose(Dungeons.Queue goal, Party[] parties)
    {
        int patience = Test?.Patience ?? goal.Patience;
        var m = new Match(++_lastMatch, goal, parties, Now + patience);
        m.Places = Seats(parties);
        var members = new LuaTable();
        int i = 0;
        foreach (var c in m.Players)
        {
            var role = m.Places[PidOf(c)];
            members.Set(PidOf(c), new LuaTable().Set("idx", ++i).Set("portrait", c.Selected!["prop_sys_portrait"] as long? ?? 0L).Set("voc", c.Selected["prop_base_vocation"] as long? ?? 0L)
                .Set("extra", new LuaTable().Set("bIsTank", role == Role.Tank).Set("bIsHealer", role == Role.Healer).Set("bIsDamager", role == Role.Damage)).Set("name", NameOf(c)));
        }
        foreach (var p in parties) p.Match = m;
        foreach (var (c, search) in m.Told) Tell(c, Matched, search, m.Id, About(m, c, search), patience, new LuaTable().Set("team1", members));
    }

    static LuaTable About(Match m, Connection c, int search) => new LuaTable().Set("queue_id", search)
        .Set("match_info", m.Places[PidOf(c)] switch { Role.Tank => "T", Role.Healer => "N", _ => "DPS" });

    /// <summary>One tank and one healer if anybody offers, the others do damage if they can. Our own rule, the client does not say how many it takes.</summary>
    static Dictionary<long, Role> Seats(Party[] parties)
    {
        var offers = parties.SelectMany(p => p.Players.Select(c => (Pid: PidOf(c), Roles: p.Roles[PidOf(c)]))).ToList();
        var seats = new Dictionary<long, Role>();
        foreach (var role in new[] { Role.Tank, Role.Healer })
            // Whoever offers nothing else first
            if (offers.Where(o => !seats.ContainsKey(o.Pid) && o.Roles.HasFlag(role)).OrderBy(o => int.PopCount((int)o.Roles)).Select(o => o.Pid).FirstOrDefault() is > 0 and var pid) seats[pid] = role;
        foreach (var (pid, roles) in offers)
            if (!seats.ContainsKey(pid)) seats[pid] = roles.HasFlag(Role.Damage) ? Role.Damage : roles.HasFlag(Role.Healer) ? Role.Healer : Role.Tank;
        return seats;
    }

    void Reply(Connection c, long id, long match, bool yes)
    {
        if (Of(c) is not { Match: { } m } p || p.Queue.Id != id || m.Id != match) return;
        if (!yes) { Decline(m, c); return; }
        if (!m.Accepted.Add(PidOf(c))) return;
        foreach (var (o, search) in m.Told) Tell(o, Operated, search, PidOf(c), Accept, m.Accepted.Count, m.Size);
        if (m.Accepted.Count < m.Size) return;
        foreach (var done in m.Parties) _parties.Remove(done);
        foreach (var (o, search) in m.Told) Tell(o, State, search, 0L, false); // the sign at the small map would stay for ever, the client asks only while its window is open
        // The largest group brings the leader
        found(new(m.Map, m.Difficulty, [.. m.Parties.OrderByDescending(x => x.Players.Length).SelectMany(x => x.Players)], m.Parties.All(x => x.Queue.Mixed)));
    }

    void Decline(Match m, Connection by)
    {
        foreach (var (o, search) in m.Told) Tell(o, Operated, search, PidOf(by), Refuse, m.Accepted.Count, m.Size);
        Undo(m, [.. m.Parties.Where(p => p.Players.Contains(by))]);
    }

    /// <summary>The group does not come about. Those who are to blame are out, the others wait on where they were.</summary>
    void Undo(Match m, Party[] guilty)
    {
        foreach (var p in m.Parties)
        {
            p.Match = null;
            foreach (var c in p.Players) Tell(c, MatchOver, p.Queue.Id, 0L, 0L);
            if (guilty.Contains(p)) Drop(p, "The group was not accepted in time or by everybody. The search has ended");
            else Begin(p);
        }
    }

    /// <summary>The client asks every 15 seconds while it shows a queue. Without an answer it would show an old one forever.</summary>
    void Report(Connection c, long id)
    {
        if (Of(c) is not { Until: 0 } p || p.Queue.Id != id) { Tell(c, State, id, 0L, false); return; }
        var about = p.Match is { } m
            ? About(m, c, p.Queue.Id).Set("state", m.Accepted.Contains(PidOf(c)) ? 3L : 1L).Set("timeout", Clock + Math.Max(0, m.Until - Now))
            : new LuaTable().Set("state", 0L);
        Tell(c, State, id, 0L, true, 0L, about, p.Since, p.Match?.Id, p.Match?.Accepted.Count, p.Match?.Size);
    }
}
