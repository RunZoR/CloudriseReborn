namespace CloudriseReborn;

/// <summary>A group of players. It belongs to the characters, so nobody falls out by changing the map or losing the connection.</summary>
sealed class Team(int id)
{
    public const int Most = 40; // the client looks through 40 places, eight rows of five

    public sealed class Member(long pid, int index)
    {
        public readonly long Pid = pid;
        int _index = index;
        Connection? _conn;
        /// <summary>Place in the group window, from 1.</summary>
        public int Index { get => _index; set { _index = value; if (_conn is not null) _conn.Squad = Squad; } }
        /// <summary>Null while the player is not in the world.</summary>
        public Connection? Conn { get => _conn; set { _conn = value; if (value is not null) value.Squad = Squad; } }
        /// <summary>Which five of a raid the player belongs to, from 1 (GetSquadID in modules/team of the client).</summary>
        public int Squad => (_index - 1) / 5 + 1;
        public long? Role;        // damage, healing ... as the player has chosen it
        public LuaTable About = new(); // everything the client wants to know, also when the player is gone
    }

    /// <summary>Somebody who wants to join. Applied: through the listing, then with a card for the client's list and perhaps a chosen role.</summary>
    public sealed record Asker(long Until, LuaTable Card, long? Role = null)
    {
        public bool Applied => Card["is_recruit"] is true;
    }

    /// <summary>The group looks for members. Tag: for what, see <see cref="Recruitment"/>. Open: whoever wants to can join. Gear: the least item level, 0 for none. Since: server time in milliseconds.</summary>
    public sealed record Advert(int Tag, int Size, string Text, long Filters, bool Open, int Gear, long Since)
    {
        public LuaTable Into(LuaTable t) => t.Set("tag", (long)Tag).Set("max_num", (long)Size).Set("desc", Text).Set("tag_check", Filters).Set("auto_team", Open).Set("equip_limit", (long)Gear).Set("timestamp", Since);
    }

    public readonly int Id = id;
    public long Leader;
    public readonly List<Member> Members = [];
    public readonly Dictionary<long, Asker> Askers = [];
    public Advert? Listing;
    public readonly SortedDictionary<int, LuaTable> Marks = [];
    /// <summary>How loot is shared, see <see cref="LootRules"/>.</summary>
    public readonly Dictionary<string, object> Settings = new() { ["disp"] = 2L, ["drop_type"] = 1L, ["roll"] = 2L, ["is_locked"] = false, ["ban_ob"] = false };
    public long EmptySince;
    /// <summary>What the leader is told about the kind of the group: 1 is one of the group finder. Only then the client shows the button that looks for new members.</summary>
    public long Kind;

    public Member? Find(long pid) => Members.Find(m => m.Pid == pid);
    public bool Full => Members.Count >= Most;
    public int Free() { int i = 1; while (Members.Exists(m => m.Index == i)) i++; return i; }

    /// <summary>The table the client keeps as its group (messages 572 and 580). The leader also gets who wants to join.</summary>
    public LuaTable Detail(bool leading = false)
    {
        var members = new LuaTable();
        foreach (var m in Members) members.Set(m.Pid, m.About);
        var marks = new LuaTable();
        foreach (var (i, mark) in Marks) marks.Set(i, mark);
        var t = new LuaTable().Set("team_id", Id).Set("leader_id", Leader).Set("type", leading ? Kind : 0L).Set("members", members).Set("slots", Slots())
            .Set("targets", marks).Set("custom", new LuaTable());
        foreach (var (k, v) in Settings) t.Set(k, v);
        if (leading) t.Set("askers", new LuaTable([.. Askers.Values.Select(a => (object?)a.Card)]));
        return Listing?.Into(t) ?? t;
    }

    public LuaTable Slots()
    {
        var t = new LuaTable();
        foreach (var m in Members.OrderBy(m => m.Index)) t.Set(m.Index, m.Pid);
        return t;
    }
}

/// <summary>
/// All groups of the server. The messages are read from the client's modules/team/team and modules/msgbox/msgbox.
/// `online` finds a player in the world, `lifeOf` says how healthy a player is (0 to 1), `moved` is called when a player has got another group (0 for none).
/// Groups are not saved: they end with the server.
/// </summary>
sealed partial class Teams(Func<long, Connection?> online, Func<long, double> lifeOf, Action<long, long> moved)
{
    const int Created = 572, Refused = 559, Dissolved = 759, Kicked = 288, Exited = 739, Sync = 241, Detail = 580, Joined = 183, Asked = 557,
        LeaderChanged = 702, AskerGone = 424, ReadyAsk = 93, ReadyAnswer = 189, Marked = 25, Position = 747, Box = 656, BoxGone = 569, AddonNews = 113, Bell = 601;
    const int Patience = 60_000, KeepEmpty = 600_000, MostBoxes = 5;
    const double ShareRange = 8000, ShareBonus = 0.1; // 80 meters, and 10 % more for every companion: our own rule

    sealed record Invitation(int Id, long From, Connection To, long Until);

    readonly Lock _lock = new(); // may be held while asking the fight or the list of players, never the other way round
    readonly Dictionary<long, Team> _of = [];
    readonly List<Invitation> _invitations = [];
    int _lastTeam, _lastBox;

    static long Now => Environment.TickCount64;
    static long PidOf(Connection c) => c.Selected?["pid"] is long p ? p : 0;
    static string NameOf(LuaTable? actor) => actor?["prop_base_name"] as string ?? "";

    // A player who is loading a map gets nothing. It is told everything when it arrives.
    static void Tell(Connection? c, int msg, params object?[] a) { if (c is { InWorld: true }) _ = c.Send(CancellationToken.None, msg, a); }
    static void TellAll(Team t, int msg, params object?[] a) { foreach (var m in t.Members) Tell(m.Conn, msg, a); }

    public long IdOf(long pid) { lock (_lock) return _of.GetValueOrDefault(pid)?.Id ?? 0; }

    public const long NeedFirst = 2, LeaderAssigns = 3;

    /// <summary>How a group wants its finds shared: which way (0 if everybody for themselves), from which quality on, and who sits where.</summary>
    public sealed record Sharing(long Team, long Way, long Grade, long Leader, Dictionary<long, int> Places);

    /// <summary>Null for somebody without a group.</summary>
    public Sharing? LootRules(long pid)
    {
        lock (_lock)
        {
            if (_of.GetValueOrDefault(pid) is not { } t) return null;
            long Number(string key) => t.Settings[key] is long n ? n : 0;
            return new(t.Id, Number("drop_type") == 2 ? Number("disp") : 0, Number("roll"), t.Leader, t.Members.ToDictionary(m => m.Pid, m => m.Index));
        }
    }

    /// <summary>The classes of everybody in the group who is in the game. None without a group.</summary>
    public HashSet<int> Classes(long pid) { lock (_lock) return [.. (_of.GetValueOrDefault(pid)?.Members ?? []).Select(m => m.Conn?.Items?.Vocation).OfType<int>()]; }
    /// <summary>Everybody in a group, also those who are not in the world. Empty if it is gone.</summary>
    public long[] People(long team) { lock (_lock) return [.. (_of.Values.FirstOrDefault(t => t.Id == team)?.Members ?? []).Select(m => m.Pid)]; }
    public bool Leads(long pid) { lock (_lock) return _of.GetValueOrDefault(pid)?.Leader == pid; }

    /// <summary>How many are in the group, also those who are not in the world. 0 without a group.</summary>
    public int SizeOf(long pid) { lock (_lock) return _of.GetValueOrDefault(pid)?.Members.Count ?? 0; }

    /// <summary>The members who are in the world, for the chat.</summary>
    public List<Connection> Mates(long pid) { lock (_lock) return [.. (_of.GetValueOrDefault(pid)?.Members ?? []).Select(m => m.Conn).OfType<Connection>().Where(c => c.InWorld)]; }

    /// <summary>Who gets something for a defeated enemy, and how much of it. Companions nearby count as if they had helped.</summary>
    public Dictionary<long, double> Share(IEnumerable<long> by)
    {
        var result = new Dictionary<long, double>();
        lock (_lock)
            foreach (long pid in by)
            {
                if (_of.GetValueOrDefault(pid) is not { } t || t.Find(pid)?.Conn is not { InWorld: true } c) { result[pid] = 1; continue; }
                var near = t.Members.Where(m => m.Conn is { InWorld: true } o && o.Place.Scene == c.Place.Scene
                    && Math.Pow(o.Place.X - c.Place.X, 2) + Math.Pow(o.Place.Y - c.Place.Y, 2) <= ShareRange * ShareRange).ToList();
                double part = (1 + ShareBonus * (near.Count - 1)) / near.Count;
                foreach (var m in near) result[m.Pid] = Math.Max(part, result.GetValueOrDefault(m.Pid));
            }
        return result;
    }

    // ---- the player comes and goes

    /// <summary>The player has arrived on a map, also after a change of the map.</summary>
    public void Entered(Connection c)
    {
        lock (_lock)
        {
            long pid = PidOf(c);
            if (_of.GetValueOrDefault(pid) is not { } t) return;
            var me = t.Find(pid)!;
            me.Conn = c;
            Refresh(t, me);
            if (t.Find(t.Leader)?.Conn is null) Promote(t, pid);
            bool told = t.Leader == pid && ShowKind(t);
            if (!told) Tell(c, Detail, t.Detail(t.Leader == pid));
        }
    }

    public void PortraitChanged(Connection c)
    {
        lock (_lock)
        {
            long pid = PidOf(c);
            if (_of.GetValueOrDefault(pid) is { } team && team.Find(pid) is { } member) Refresh(team, member);
        }
    }

    /// <summary>The player has left the world. It stays in its group.</summary>
    public void Left(Connection c)
    {
        lock (_lock)
        {
            foreach (var i in _invitations.Where(i => i.To == c).ToList()) Refuse(i);
            long pid = PidOf(c);
            foreach (var t in _of.Values.Distinct().Where(t => t.Askers.ContainsKey(pid)).ToList()) DropAsker(t, pid);
            if (_of.GetValueOrDefault(pid) is not { } own || own.Find(pid) is not { } me || me.Conn != c) return;
            me.Conn = null;
            Refresh(own, me);
            if (own.Members.Find(m => m.Conn is not null) is { } next) { if (own.Leader == pid) Promote(own, next.Pid); }
            else own.EmptySince = Now;
        }
    }

    /// <summary>The character does not exist any more.</summary>
    public void Forget(long pid) { lock (_lock) Remove(pid, null); }

    /// <summary>Once a second: tells the others what has changed, and ends what nobody has answered.</summary>
    public void Tick()
    {
        lock (_lock)
        {
            foreach (var i in _invitations.Where(i => i.Until < Now).ToList()) Refuse(i);
            foreach (var t in _of.Values.Distinct().ToList())
            {
                foreach (var (pid, asker) in t.Askers.Where(a => a.Value.Until < Now).ToList()) if (asker.Applied) TurnDown(t, pid); else DropAsker(t, pid);
                if (t.Listing is { } l && Expired(l)) { Unlist(t); if (t.Members.Count == 0) continue; }
                foreach (var m in t.Members) Refresh(t, m);
                ShowKind(t);
                if (t.Members.TrueForAll(m => m.Conn is null) && Now - t.EmptySince > KeepEmpty) Dissolve(t);
            }
        }
    }

    // ---- what the client asks for

    /// <summary>
    /// "Group" in the menu of another player. Depending on who has a group already this is an invitation or the wish to join.
    /// </summary>
    public void Ask(Connection c, Connection? target)
    {
        lock (_lock)
        {
            long pid = PidOf(c);
            if (target?.Selected is not { } other || target == c || !target.InWorld) return;
            long whom = PidOf(target);
            var mine = _of.GetValueOrDefault(pid);
            if (target.Ignores(pid)) { Tell(c, Refused, mine?.Id, whom, NameOf(other)); return; }
            if (_of.GetValueOrDefault(whom) is { } theirs)
            {
                if (theirs.Find(theirs.Leader)?.Conn?.Ignores(pid) == true || mine is not null || theirs.Full || theirs.Settings["is_locked"] is true || theirs.Find(theirs.Leader)?.Conn is null) { Tell(c, Refused, theirs.Id, whom, NameOf(other)); return; }
                bool again = theirs.Askers.ContainsKey(pid);
                if (again && theirs.Askers[pid].Applied) return; // it is in the list of the leader already
                theirs.Askers[pid] = new(Now + Patience, Card(c).Set("is_asker", true));
                if (!again) Tell(theirs.Find(theirs.Leader)!.Conn, Asked, theirs.Id, theirs.Askers[pid].Card);
                return;
            }
            if (_invitations.Exists(i => i.From == pid && i.To == target)) return; // still open
            if (mine is { Full: true } || _invitations.Count(i => i.To == target) >= MostBoxes) { Tell(c, Refused, mine?.Id, whom, NameOf(other)); return; }
            var box = new Invitation(++_lastBox, pid, target, Now + Patience);
            _invitations.Add(box);
            // Without "func" the client would show the box but never send the answer.
            Tell(target, Box, new LuaTable(new LuaTable().Set("msg_id", box.Id).Set("tag", "team").Set("timeout", Patience).Set("func", true).Set("pinfo", Card(c))));
        }
    }

    /// <summary>The answer to an invitation.</summary>
    public void Answer(Connection c, long box, bool yes)
    {
        lock (_lock)
        {
            if (_invitations.Find(i => i.Id == box && i.To == c) is not { } i) return;
            if (!yes || _of.ContainsKey(PidOf(c)) || online(i.From) is not { InWorld: true } host || _of.GetValueOrDefault(i.From) is { Full: true }) { Refuse(i); return; }
            Close(i);
            if (_of.GetValueOrDefault(i.From) is { } t) { Add(t, c); return; }
            t = new(++_lastTeam) { Leader = i.From };
            Seat(t, host);
            Seat(t, c);
            foreach (var m in t.Members) Tell(m.Conn, Created, t.Detail());
            Grew?.Invoke(c, [host]);
        }
    }

    /// <summary>The leader answers somebody who wants to join.</summary>
    public void AnswerAsker(Connection c, long pid, bool yes)
    {
        lock (_lock)
        {
            if (Led(c) is not { } t || !t.Askers.TryGetValue(pid, out var asker)) return;
            DropAsker(t, pid);
            if (online(pid) is not { InWorld: true } o) return;
            if (yes && (asker.Applied ? HasRoom(t) : !t.Full) && !_of.ContainsKey(pid)) Add(t, o, asker.Role);
            else Tell(o, Refused, t.Id, PidOf(c), NameOf(c.Selected));
        }
    }

    /// <summary>
    /// Puts players into one group, the first one leads it. Groups they had before end, unless it is the same one already.
    /// False if somebody has gone.
    /// </summary>
    public bool Gather(Connection[] players)
    {
        lock (_lock)
        {
            if (players.Length == 0 || players.Any(c => !c.InWorld || online(PidOf(c)) != c)) return false;
            if (players.Length == 1) return true;
            var old = players.Select(c => _of.GetValueOrDefault(PidOf(c))).Distinct().ToArray();
            if (old is [{ } same] && same.Members.Count == players.Length) return true;
            foreach (var t in old) if (t is not null) Dissolve(t);
            var made = new Team(++_lastTeam) { Leader = PidOf(players[0]) };
            foreach (var c in players) Seat(made, c);
            foreach (var m in made.Members) Tell(m.Conn, Created, made.Detail());
            return true;
        }
    }

    /// <summary>
    /// The finder fills up a running group. Whoever searched together has had a group of its own, which ends. False if somebody or the group has gone, or there is no room for all.
    /// </summary>
    public bool Join(long team, Connection[] players, int most)
    {
        lock (_lock)
        {
            if (_of.Values.FirstOrDefault(t => t.Id == team) is not { } t || t.Members.Count + players.Length > Math.Min(most, Team.Most) || players.Any(c => !c.InWorld || online(PidOf(c)) != c)) return false;
            var old = players.Select(c => _of.GetValueOrDefault(PidOf(c))).OfType<Team>().Distinct().ToArray();
            if (old.Contains(t)) return false;
            foreach (var before in old) Dissolve(before);
            foreach (var c in players) Add(t, c);
            return true;
        }
    }

    public void Exit(Connection c) { lock (_lock) Remove(PidOf(c), null); }
    public void Kick(Connection c, long pid) { lock (_lock) if (Led(c) is { } t && pid != t.Leader && t.Find(pid) is not null) Remove(pid, PidOf(c)); }
    public void Dissolve(Connection c) { lock (_lock) if (Led(c) is { } t) Dissolve(t); }
    public void ChangeLeader(Connection c, long pid) { lock (_lock) if (Led(c) is { } t && pid != t.Leader && t.Find(pid)?.Conn is not null) Promote(t, pid); }

    /// <summary>Puts a member on another place. Whoever is there takes the old one.</summary>
    public void Swap(Connection c, long pid, long place)
    {
        lock (_lock)
        {
            if (Led(c) is not { } t || t.Find(pid) is not { } m || place is < 1 or > Team.Most || place == m.Index) return;
            if (t.Members.Find(o => o.Index == place) is { } there) Seat(there, m.Index);
            Seat(m, (int)place);
            TellAll(t, Sync, t.Id, "slots", t.Slots());
        }
        static void Seat(Team.Member m, int index) { m.Index = index; Put(m.About, "index", (long)index); }
    }

    public void Set(Connection c, string setting, object value)
    {
        lock (_lock)
        {
            if (Led(c) is not { } t || t.Settings[setting].Equals(value)) return;
            t.Settings[setting] = value;
            TellAll(t, Sync, t.Id, setting, value);
        }
    }

    public void SetRole(Connection c, long role)
    {
        lock (_lock)
            if (_of.GetValueOrDefault(PidOf(c)) is { } t && t.Find(PidOf(c)) is { } m) { m.Role = role; Refresh(t, m); }
    }

    /// <summary>
    /// The player fights in the other way now. The symbol in the group goes by what somebody has chosen to be there, then by this. Whoever had chosen something had done
    /// so for the way of before.
    /// </summary>
    public void WayChanged(Connection c)
    {
        lock (_lock)
        {
            if (_of.GetValueOrDefault(PidOf(c)) is not { } t || t.Find(PidOf(c)) is not { } m) return;
            if (m.Role is not null) m.Role = WayOf(c);
            Refresh(t, m);
        }
    }
    static long WayOf(Connection c) => Combat.MasteryOf(c.Selected?[IStorage.PreferenceKey] as LuaTable);

    /// <summary>The leader asks whether all are ready.</summary>
    public void AskReady(Connection c) { lock (_lock) if (Led(c) is { } t) TellAll(t, ReadyAsk, t.Id, NameOf(c.Selected)); }

    /// <summary>A member is ready (the client sends nothing then, and takes the question mark away) or "No", or the leader's "StartBattle", which starts a countdown.</summary>
    public void SayReady(Connection c, string? answer)
    {
        lock (_lock)
            if (_of.GetValueOrDefault(PidOf(c)) is { } t && (answer is null or "No" || answer == "StartBattle" && t.Leader == PidOf(c))) TellAll(t, ReadyAnswer, t.Id, PidOf(c), answer);
    }

    /// <summary>What an addon tells those of the others, for example the warnings of the fight monitor. Who sent it ignores it.</summary>
    public void Relay(Connection c, string addon, LuaTable what)
    {
        lock (_lock) if (_of.GetValueOrDefault(PidOf(c)) is { } t) TellAll(t, AddonNews, t.Id, PidOf(c), addon, what);
    }

    /// <summary>A click on the map shows everybody in the group a bell at that place for five seconds. The scale is that of the client, only its own window reads it.</summary>
    public void Ring(Connection c, LuaTable at)
    {
        if (at["mapID"] is not long map || at["subMapID"] is not (null or long) || Lua.Number(at["sceneX"]) is not { } x || Lua.Number(at["sceneY"]) is not { } y || !double.IsFinite(Lua.Real(x)) || !double.IsFinite(Lua.Real(y))) return;
        var place = new LuaTable().Set("mapID", map).Set("subMapID", at["subMapID"] ?? 0L).Set("sceneX", x).Set("sceneY", y);
        lock (_lock) if (_of.GetValueOrDefault(PidOf(c)) is { } t) TellAll(t, Bell, place);
    }

    /// <summary>A sign over an actor or on the ground, null takes it away.</summary>
    public void Mark(Connection c, long place, LuaTable? wish)
    {
        lock (_lock)
        {
            if (Led(c) is not { } t || place is < 1 or > 41) return;
            LuaTable? mark = null;
            if (wish is not null)
            {
                // Only what the client itself reads. Without the numbers its scripts would stop with an error.
                mark = new LuaTable().Set("szType", wish["szType"] is "pos" ? "pos" : "actor").Set("bIsPlayer", wish["bIsPlayer"] is true).Set("qwMapUID", wish["qwMapUID"] is long map ? map : c.Place.Scene);
                foreach (var key in (string[])["qwTargetUID", "fX", "fY", "fZ", "fYaw", "dwMapTID", "dwSubMap"])
                    if (wish[key] is long || wish[key] is double d && double.IsFinite(d)) mark.Set(key, wish[key]);
                if (mark["szType"] is "actor" && mark["qwTargetUID"] is not long) return;
            }
            if (mark is null) { if (!t.Marks.Remove((int)place)) return; } else t.Marks[(int)place] = mark;
            TellAll(t, Marked, t.Id, place, mark);
        }
    }

    /// <summary>The client has cleared its group and wants to hear about it again.</summary>
    public void Again(Connection c) { lock (_lock) Tell(c, Detail, _of.GetValueOrDefault(PidOf(c)) is { } t ? t.Detail(t.Leader == PidOf(c)) : null); }

    /// <summary>Where a member is, asked every 3 seconds while the map is open.</summary>
    public void Where(Connection c, long pid)
    {
        lock (_lock)
            if (_of.GetValueOrDefault(PidOf(c))?.Find(pid)?.Conn is { InWorld: true } o && o.Place.Scene == c.Place.Scene)
                Tell(c, Position, pid, o.Place.X, o.Place.Y, o.Place.Z, o.Place.Face);
    }

    // ---- inside the lock

    Team? Led(Connection c) => _of.GetValueOrDefault(PidOf(c)) is { } t && t.Leader == PidOf(c) ? t : null;

    void Close(Invitation i) { _invitations.Remove(i); Tell(i.To, BoxGone, i.Id); }

    void Refuse(Invitation i)
    {
        Close(i);
        if (online(i.From) is { } host) Tell(host, Refused, null, PidOf(i.To), NameOf(i.To.Selected));
    }

    void DropAsker(Team t, long pid) { if (t.Askers.Remove(pid)) Tell(t.Find(t.Leader)?.Conn, AskerGone, t.Id, pid); }

    void Seat(Team t, Connection c, long? role = null)
    {
        long pid = PidOf(c);
        var m = new Team.Member(pid, t.Free()) { Conn = c, Role = role };
        t.Members.Add(m);
        _of[pid] = t;
        Refresh(t, m, false);
        c.Team = t.Id;
        moved(pid, t.Id);
        foreach (var other in _of.Values.Distinct().Where(o => o.Askers.ContainsKey(pid)).ToList()) DropAsker(other, pid);
        foreach (var i in _invitations.Where(i => i.To == c).ToList()) Refuse(i);
    }

    /// <summary>Somebody has come into a group: who, and who was there before.</summary>
    public event Action<Connection, Connection[]>? Grew;

    /// <summary>Everybody else has left, so the group is about to end: who remains, and the group it was. Called with the lock held.</summary>
    public event Action<long, long>? Alone;

    /// <summary>Whether this leader may look for somebody to take a free place in a running dungeon, with so many in the group. May ask the fight and the list of players.</summary>
    internal Func<Connection, int, bool> Refills { get; set; } = (_, _) => false;

    /// <summary>
    /// The leader's client shows its button for new members only in a group of the finder, but then it no longer lets him put anybody out. So it is told only while there is a place to fill
    /// and nobody has lost the connection. The others always see an ordinary group. True if the leader has just been told everything.
    /// </summary>
    bool ShowKind(Team t)
    {
        if (t.Find(t.Leader)?.Conn is not { InWorld: true } c) return false;
        long kind = t.Members.TrueForAll(m => m.Conn is not null) && Refills(c, t.Members.Count) ? 1 : 0;
        if (kind == t.Kind) return false;
        t.Kind = kind;
        Tell(c, Detail, t.Detail(true));
        return true;
    }

    void Add(Team t, Connection c, long? role = null)
    {
        var before = t.Members.ToList();
        Seat(t, c, role);
        foreach (var m in before) Tell(m.Conn, Joined, t.Id, t.Members[^1].About);
        Tell(c, Detail, t.Detail()); // not 572, only this one shows the marks
        ShowKind(t);
        Grew?.Invoke(c, [.. before.Select(m => m.Conn).OfType<Connection>()]);
    }

    void Promote(Team t, long pid)
    {
        if (t.Kind != 0) { t.Kind = 0; Tell(t.Find(t.Leader)?.Conn, Detail, t.Detail()); } // the button goes along with the lead
        t.Leader = pid;
        TellAll(t, LeaderChanged, t.Id, pid);
        foreach (var a in t.Askers.Values) Tell(t.Find(pid)?.Conn, Asked, t.Id, a.Card); // now this one decides
    }

    /// <summary>Takes a member out, `by` is the leader who wanted it or null if it goes by itself.</summary>
    void Remove(long pid, long? by)
    {
        if (_of.GetValueOrDefault(pid) is not { } t || t.Find(pid) is not { } m) return;
        // The new leader first: the client looks the leader up among the members.
        if (t.Leader == pid && (t.Members.Find(o => o != m && o.Conn is not null) ?? t.Members.Find(o => o != m)) is { } next) Promote(t, next.Pid);
        if (by is { } leader) TellAll(t, Kicked, t.Id, pid, leader); else TellAll(t, Exited, t.Id, pid);
        t.Members.Remove(m);
        Loose(m);
        if (t.Members.Count == 1 && t.Listing is null) { long last = t.Members[0].Pid; Alone?.Invoke(last, t.Id); Dissolve(t); } // one alone may go on looking for others
        else if (t.Members.Count == 0) Dissolve(t);
        else ShowKind(t);
    }

    void Dissolve(Team t, bool silent = false)
    {
        t.Listing = null;
        foreach (long pid in t.Askers.Where(a => a.Value.Applied).Select(a => a.Key).ToList()) TurnDown(t, pid);
        TellAll(t, Dissolved, t.Id, silent);
        foreach (var m in t.Members) Loose(m);
        t.Members.Clear();
        t.Askers.Clear();
    }

    void Loose(Team.Member m)
    {
        _of.Remove(m.Pid);
        if (m.Conn is { } c) c.Team = 0;
        moved(m.Pid, 0);
    }

    /// <summary>Who somebody is, by position: id, name, level, class, portrait, levels for PvE and PvP, two unknown, server.</summary>
    public static LuaTable Card(Connection c)
    {
        var a = c.Selected!;
        return Card(PidOf(c), NameOf(a), c.Items?.Level ?? Levels.First, a["prop_base_vocation"] as long? ?? 0L, a["prop_sys_portrait"] as long? ?? 0L);
    }
    public static LuaTable Card(long pid, string name, long level, long vocation, long portrait) => new(pid, name, level, vocation, portrait, 1L, 1L, 0L, 0L, 1L);

    static void Put(LuaTable t, string key, object? value) { t.Hash.RemoveAll(kv => Equals(kv.Key, key)); t.Set(key, value); }

    /// <summary>Brings what is known about a member up to date and tells the others what is new.</summary>
    void Refresh(Team t, Team.Member m, bool tell = true)
    {
        var now = new List<(string Key, object? Value)> { ("pid", m.Pid), ("index", (long)m.Index), ("sid", m.Conn is null ? 0L : 1L) };
        if (m.Role is { } role) now.Add(("team_mastery", role));
        LuaTable? pos = null;
        if (m.Conn is { Selected: { } a } c && PidOf(c) == m.Pid)
        {
            double life = Math.Clamp(lifeOf(m.Pid), 0, 1), most = c.Stats.Health;
            var card = Card(c).Array;
            now.AddRange([("name", card[1]), ("lv", card[2]), ("voc", card[3]), ("portrait", card[4]), ("pve_lv", card[5]), ("pvp_lv", card[6]), ("group_id", card[9]),
                ("skill_mastery", WayOf(c)), ("guild_id", 0L), ("dead", life <= 0 ? 1L : 0L), ("hp", Math.Ceiling(life * most)), ("hp_max", most),
                ("mp", (long)(c.Resources?.Qi ?? 100)), ("mp_max", (long)(c.Resources?.MaxQi ?? 100))]);
            if ((m.About["scene"] as LuaTable)?.Array[0] is not long scene || scene != c.Place.Scene) now.Add(("scene", new LuaTable((long)c.Place.Scene, (long)c.Place.Map, (long)(c.Place.Copy?.Difficulty ?? 1))));
            pos = new(c.Place.X, c.Place.Y, c.Place.Z, c.Place.Face);
        }
        var news = new LuaTable().Set("pid", m.Pid);
        foreach (var (key, value) in now)
        {
            if (Equals(m.About[key], value)) continue;
            Put(m.About, key, value);
            news.Set(key, value);
        }
        if (pos is not null) Put(m.About, "pos", pos); // on the map the client asks for it itself
        if (!tell || news.Hash.Count < 2) return;
        if (news["scene"] is not null) news = m.About; // those who saw it until now have an old state
        // Whoever is on the same map sees health and qi by itself.
        bool visible = news.Hash.TrueForAll(kv => kv.Key is "pid" or "hp" or "hp_max" or "mp" or "dead");
        foreach (var o in t.Members)
            if (o != m && !(visible && o.Conn is not null && o.Conn.Place.Scene == m.Conn?.Place.Scene)) Tell(o.Conn, Sync, t.Id, "mem", news);
    }
}
