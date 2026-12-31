namespace CloudriseReborn;

/// <summary>
/// Friends and ignored players of a character. The messages are read from the client's modules/social and addons/MsgBox.
/// The client knows friends of one side only ("is_mutual" false). Here that is an open request: it ends as a friendship or is taken away.
/// `playing` finds the connection that plays a character, also while a map is loading.
/// Nothing is kept in memory but who is ignored, everything else comes from the database each time.
/// </summary>
sealed class Friends(IStorage store, Func<long, Connection?> playing)
{
    public const int About = 665, Change = 657, FriendList = 370, Added = 313, Removed = 541, IgnoredList = 387, IgnoredAdded = 109, IgnoredRemoved = 328, Found = 434,
        Error = 270, Box = 656, BoxGone = 569;
    const int Most = 200; // of each kind, the client's own limit
    const int MostWaiting = 50, MostFound = 20; // our own rules
    const int BoxTime = 1_200_000; // the longest the client itself uses. The request stays open after that

    // Texts the client has in its own language, from its table "errors"
    public const long IgnoredByTarget = 6470811968699413083;
    const long Myself = -7530857148045573211, Unknown = 3269929951126051813, AlreadyFriend = -2535452324771773159, NoFriend = -5609258526165782669, FriendsFull = -7867868057988383741,
        AlreadyAsked = -3608030731303636118, TooManyAsk = 76768738400039393, AlreadyIgnored = -5022690620041485192, NotIgnored = -9013608145805813273, IgnoredFull = 8783356935692675592,
        TooOften = 7910471324988166748;

    public sealed class State
    {
        /// <summary>Read by other threads, so it is replaced and never changed.</summary>
        public volatile IReadOnlySet<long> Ignored = new HashSet<long>();
        // The rest belongs to the lock of Friends
        public bool IsOpen, Announced, Told; // Told: the client has its lists and heard of every change since
        public readonly Dictionary<long, long> Boxes = []; // open requests on the screen: who asks, number of the box
    }

    readonly Lock _lock = new(); // may be held while asking the database or for a connection, never the other way round
    long _lastBox = 3_000_000; // apart from the boxes of groups, trades and rock-paper-scissors

    static long PidOf(Connection c) => c.Selected?["pid"] is long p ? p : 0;
    static void Say(Connection c, long error) => _ = c.Send(CancellationToken.None, Error, error);

    /// <summary>A client that is loading a map gets nothing. It gets the whole lists again when it arrives.</summary>
    static void Tell(Connection? c, int msg, params object?[] a)
    {
        if (c is null) return;
        if (c.InWorld) _ = c.Send(CancellationToken.None, msg, a); else c.Friends.Told = false;
    }

    static string? Between(List<Contact> all, long from, long to) => all.Find(c => c.Pid == from && c.Other == to)?.Relation;

    // ---- the player comes and goes

    /// <summary>Before the others can reach the player.</summary>
    public void Open(Connection c)
    {
        lock (_lock)
        {
            if (c.Friends.IsOpen) return;
            c.Friends.IsOpen = true;
            c.Friends.Told = false;
            Remember(c, store.Contacts(PidOf(c)));
        }
    }

    /// <summary>The player has arrived on a map. The first time it gets its lists and its friends hear that it is there.</summary>
    public void Entered(Connection c)
    {
        lock (_lock)
        {
            if (!c.Friends.IsOpen) return;
            long pid = PidOf(c);
            var all = store.Contacts(pid);
            if (!c.Friends.Told)
            {
                c.Friends.Told = true;
                SendLists(c, all);
            }
            foreach (var o in Watching(all, pid))
            {
                Tell(o, Change, pid, "lv", LevelOf(c));
                Tell(o, Change, pid, "scene_tid", (long)c.Place.Map);
                if (!c.Friends.Announced) Tell(o, Change, pid, "is_online", true);
            }
            c.Friends.Announced = true;
        }
    }

    /// <summary>The player has reached another level.</summary>
    public void Grown(Connection c)
    {
        lock (_lock)
        {
            if (!c.Friends.Announced) return; // they hear it when the player arrives
            long pid = PidOf(c);
            foreach (var o in Watching(store.Contacts(pid), pid)) Tell(o, Change, pid, "lv", LevelOf(c));
        }
    }

    public void PortraitChanged(Connection c, long value)
    {
        lock (_lock)
        {
            if (!c.Friends.Announced) return;
            long pid = PidOf(c);
            foreach (var o in Watching(store.Contacts(pid), pid)) Tell(o, Change, pid, "portrait", value);
        }
    }

    public void Left(Connection c)
    {
        lock (_lock)
        {
            if (!c.Friends.IsOpen) return;
            c.Friends.IsOpen = c.Friends.Told = c.Friends.Announced = false;
            c.Friends.Ignored = new HashSet<long>();
            c.Friends.Boxes.Clear();
            long pid = PidOf(c);
            foreach (var o in Watching(store.Contacts(pid), pid)) Tell(o, Change, pid, "is_online", false);
        }
    }

    /// <summary>The character is deleted, these were its contacts.</summary>
    public void Forget(long pid, List<Contact> contacts)
    {
        lock (_lock)
            foreach (var k in contacts)
                if (k.Other == pid) Vanished(k.Pid, pid, k.Relation);
                else if (k.Relation == Contact.Requested) CloseBox(playing(k.Other), pid);
    }

    // ---- what the client asks for

    /// <summary>Asks somebody to become a friend, or says yes to somebody who has asked.</summary>
    public void Ask(Connection c, long other)
    {
        lock (_lock)
        {
            long pid = PidOf(c);
            // The client closes the box right after its "yes", which must not count as a refusal if that did not work.
            bool answered = c.Friends.Boxes.Remove(other, out long box);
            if (answered) Tell(c, BoxGone, box);
            if (other == pid) { Say(c, Myself); return; }
            if (!store.People([other]).TryGetValue(other, out var person)) { Say(c, Unknown); return; }
            var mine = store.Contacts(pid);
            string? here = Between(mine, pid, other), there = Between(mine, other, pid);
            if (here == Contact.Friend) { Say(c, AlreadyFriend); return; }
            if (here == Contact.Ignored) { Say(c, AlreadyIgnored); return; }
            if (there == Contact.Ignored) { Say(c, IgnoredByTarget); return; }
            // An own request has its place in the list already.
            if (here is null && mine.Count(k => k.Pid == pid && k.Relation != Contact.Ignored) >= Most) { Say(c, FriendsFull); return; }
            var target = playing(other);
            if (there is Contact.Requested or Contact.Friend) // a row of one side only comes from a change by hand
            {
                using (store.Together())
                {
                    store.SaveContact(pid, other, Contact.Friend);
                    store.SaveContact(other, pid, Contact.Friend);
                }
                foreach (var one in new[] { c, target }) one?.Happened.Enqueue(Achievements.Friend);
                CloseBox(target, pid);
                Introduce(c, person, true);
                if (target is not null) Introduce(target, Self(c), true);
                return;
            }
            if (here == Contact.Requested) { Say(c, AlreadyAsked); return; }
            if (store.Contacts(other).Count(k => k.Other == other && k.Relation == Contact.Requested) >= MostWaiting) { Say(c, TooManyAsk); return; }
            store.SaveContact(pid, other, Contact.Requested);
            Introduce(c, person, false);
            if (target is not null) ShowBoxes(target, [Self(c)]);
        }
    }

    /// <summary>The client is done with a box. If the request is still open, the answer was no.</summary>
    public void Read(Connection c, long box)
    {
        lock (_lock)
        {
            if (c.Friends.Boxes.FirstOrDefault(b => b.Value == box) is not { Value: > 0 } open) return; // a box of a group or a trade
            c.Friends.Boxes.Remove(open.Key);
            long pid = PidOf(c);
            if (Between(store.Contacts(pid), open.Key, pid) != Contact.Requested) return;
            store.SaveContact(open.Key, pid, null);
            Tell(playing(open.Key), Removed, pid);
        }
    }

    /// <summary>Ends a friendship for both, or takes an own request back.</summary>
    public void Remove(Connection c, long other)
    {
        lock (_lock)
        {
            long pid = PidOf(c);
            var all = store.Contacts(pid);
            if (Between(all, pid, other) is not (Contact.Friend or Contact.Requested)) { Say(c, NoFriend); return; }
            Part(c, other, all);
        }
    }

    public void Ignore(Connection c, long other)
    {
        lock (_lock)
        {
            long pid = PidOf(c);
            if (other == pid) { Say(c, Myself); return; }
            if (!store.People([other]).TryGetValue(other, out var person)) { Say(c, Unknown); return; }
            var all = store.Contacts(pid);
            if (Between(all, pid, other) == Contact.Ignored) { Say(c, AlreadyIgnored); return; }
            if (all.Count(k => k.Pid == pid && k.Relation == Contact.Ignored) >= Most) { Say(c, IgnoredFull); return; }
            using (store.Together())
            {
                Part(c, other, all);
                store.SaveContact(pid, other, Contact.Ignored);
            }
            Remember(c, store.Contacts(pid));
            Tell(c, IgnoredAdded, other, Entry(person));
        }
    }

    public void StopIgnoring(Connection c, long other)
    {
        lock (_lock)
        {
            long pid = PidOf(c);
            if (Between(store.Contacts(pid), pid, other) != Contact.Ignored) { Say(c, NotIgnored); return; }
            store.SaveContact(pid, other, null);
            Remember(c, store.Contacts(pid));
            Tell(c, IgnoredRemoved, other);
        }
    }

    /// <summary>The search in the friends window. Kind 1 looks for a warband, which does not exist here.</summary>
    public void Search(Connection c, string name, long kind)
    {
        if (name.IndexOf('@') is >= 0 and var server) name = name[..server]; // name@server
        name = name.Trim();
        var found = new LuaTable();
        if (kind != 1 && name.Length is >= 2 and <= 40)
        {
            long pid = PidOf(c);
            lock (_lock)
                foreach (var p in store.Search(name, MostFound))
                    if (p.Pid != pid) found.Array.Add(Pinfo(p, false, playing(p.Pid) is { } o && !o.Ignores(pid) ? o : null));
        }
        Tell(c, Found, kind == 1 ? 1L : 0L, found);
    }

    public void TooFast(Connection c) => Say(c, TooOften);

    // ---- inside the lock

    static long LevelOf(Connection c) => c.Items?.Level ?? Levels.First;

    static Person Self(Connection c) => new(PidOf(c), c.Selected?["prop_base_name"] as string ?? "", c.Selected?["prop_base_vocation"] as long? ?? 0, LevelOf(c), c.Selected?["prop_sys_portrait"] as long? ?? 0, DateTime.UtcNow);

    static void Remember(Connection c, List<Contact> all)
    {
        long pid = PidOf(c);
        c.Friends.Ignored = all.Where(k => k.Pid == pid && k.Relation == Contact.Ignored).Select(k => k.Other).ToHashSet();
    }

    /// <summary>The friends who are in the game. Who only asked learns nothing.</summary>
    IEnumerable<Connection> Watching(List<Contact> all, long pid)
    {
        foreach (var k in all)
            if (k.Other == pid && k.Relation == Contact.Friend && playing(k.Pid) is { } o) yield return o;
    }

    /// <summary>What the client keeps about a player. Without social_rank_list its script stops with an error. Times in milliseconds.</summary>
    static LuaTable Pinfo(Person p, bool friend, Connection? o)
    {
        var t = new LuaTable().Set("pid", p.Pid).Set("name", p.Name).Set("lv", o is null ? p.Level : LevelOf(o)).Set("vocation", p.Vocation).Set("portrait", p.Portrait).Set("gid", 1L)
            .Set("is_online", o is not null).Set("mood", "").Set("guild_name", "").Set("social_rank_list", new LuaTable());
        if (friend && o is not null) t.Set("scene_tid", (long)o.Place.Map); // where somebody is, only friends may know
        return t.Set("offline_time", friend && o is null ? new DateTimeOffset(p.Seen).ToUnixTimeMilliseconds() : 0L); // the client compares it with 0
    }

    static LuaTable Friend(long pid, bool mutual) => new LuaTable().Set("pid", pid).Set("is_mutual", mutual).Set("group_id", 0L).Set("value", 0L).Set("lv", 0L).Set("memo", "");
    static LuaTable Entry(Person p) => new LuaTable().Set("pid", p.Pid).Set("name", p.Name).Set("vocation", p.Vocation).Set("portrait", p.Portrait).Set("gid", 1L);

    void SendLists(Connection c, List<Contact> all)
    {
        long pid = PidOf(c);
        var people = store.People(all.Select(k => k.Pid == pid ? k.Other : k.Pid));
        LuaTable infos = new(), friends = new(), ignored = new();
        foreach (var k in all)
        {
            if (k.Pid != pid || !people.TryGetValue(k.Other, out var p)) continue;
            if (k.Relation == Contact.Ignored) { ignored.Set(p.Pid, Entry(p)); continue; }
            infos.Set(p.Pid, Pinfo(p, k.Relation == Contact.Friend, k.Relation == Contact.Friend ? playing(p.Pid) : null));
            friends.Set(p.Pid, Friend(p.Pid, k.Relation == Contact.Friend));
        }
        Tell(c, About, infos); // first, the lists look the names up there
        Tell(c, FriendList, friends, new LuaTable()); // the second one: groups of friends, there are none
        Tell(c, IgnoredList, ignored, (long)Most);
        ShowBoxes(c, all.Where(k => k.Other == pid && k.Relation == Contact.Requested && people.ContainsKey(k.Pid)).Select(k => people[k.Pid]));
    }

    /// <summary>Puts somebody into the list of friends on the screen.</summary>
    void Introduce(Connection to, Person who, bool mutual)
    {
        Tell(to, About, new LuaTable().Set(who.Pid, Pinfo(who, mutual, mutual ? playing(who.Pid) : null)));
        Tell(to, Added, Friend(who.Pid, mutual));
    }

    void ShowBoxes(Connection to, IEnumerable<Person> askers)
    {
        var boxes = new LuaTable();
        foreach (var p in askers)
        {
            if (!to.Friends.Boxes.TryGetValue(p.Pid, out long box)) to.Friends.Boxes[p.Pid] = box = ++_lastBox;
            boxes.Array.Add(new LuaTable().Set("msg_id", box).Set("tag", "friend").Set("timeout", (long)BoxTime).Set("func", true).Set("pinfo", Teams.Card(p.Pid, p.Name, p.Level, p.Vocation, p.Portrait)));
        }
        if (boxes.Array.Count > 0) Tell(to, Box, boxes);
    }

    static void CloseBox(Connection? c, long asker) { if (c is not null && c.Friends.Boxes.Remove(asker, out long box)) Tell(c, BoxGone, box); }

    /// <summary>Nothing is left of a friendship or a request, in either direction. Who ignores whom stays.</summary>
    void Part(Connection c, long other, List<Contact> all)
    {
        long pid = PidOf(c);
        var target = playing(other);
        using (store.Together())
        {
            if (Between(all, pid, other) is Contact.Friend or Contact.Requested) { store.SaveContact(pid, other, null); Tell(c, Removed, other); }
            if (Between(all, other, pid) is Contact.Friend or Contact.Requested) { store.SaveContact(other, pid, null); Tell(target, Removed, pid); }
        }
        CloseBox(c, other);
        CloseBox(target, pid);
    }

    void Vanished(long owner, long gone, string relation)
    {
        if (playing(owner) is not { } o) return;
        if (relation == Contact.Ignored) { o.Friends.Ignored = o.Friends.Ignored.Where(p => p != gone).ToHashSet(); Tell(o, IgnoredRemoved, gone); }
        else Tell(o, Removed, gone);
    }
}
