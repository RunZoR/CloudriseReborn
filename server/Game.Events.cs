namespace CloudriseReborn;

/// <summary>
/// The events of the open world (<see cref="HeroicEvents"/>). A few are open on every map somebody is on. The figures come with the first player at the place, whoever is there takes part
/// without asking, everything counts for all, and everybody who did something gets the reward once a day. Each player hears of it in its own turn (WatchEvents): what the client was told is
/// compared with what is. So joining late, leaving, coming back and a cutscene in between need nothing of their own.
/// </summary>
sealed partial class Game
{
    const int EventsAll = 108, EventLocked = 10, EventOpen = 308, EventEnter = 621, EventLeave = 513, EventDone = 699, EventTimeout = 194, EventProgress = 346, EventTrace = 453, EventKnown = 676;
    /// <summary>How far somebody can follow an enemy out of the circle and still take part.</summary>
    const double EventSlack = 1000;
    const int PickTime = 2500;
    const long OwedFor = 10 * 60_000;

    internal enum EventEnd { None, Done, Over }

    /// <summary>An event that is open. Everything in it belongs to the lock of <see cref="_events"/>.</summary>
    internal sealed class EventRun(HeroicEvents.Event of, long ends)
    {
        public readonly HeroicEvents.Event Of = of;
        public readonly long Ends = ends; // as the client counts, in milliseconds
        public readonly int[] Done = new int[of.Goals.Length];
        public readonly HashSet<long> Inside = [], Helpers = [];
        public readonly Dictionary<long, (int Goal, Quests.Npc Npc)> Figures = []; // those that stand there, enemies and things
        public bool Begun; // somebody was there
        public int Counted, Moved; // grow with each step, and with each figure that comes or goes
        public EventEnd End;
        public double Times => 1 + Config.Now.Events.PerPlayer * Math.Max(0, Inside.Count - 1);
    }

    sealed class EventBoard
    {
        public readonly List<EventRun> Open = [];
        public readonly List<int> Recent = [];
        public long Next; // when another one may open, in ticks
    }

    /// <summary>What a client knows: the events by their number, and the things it was shown.</summary>
    public sealed class EventsTold
    {
        internal readonly Dictionary<int, (EventRun Run, int Status, int Counted, int Moved)> Events = [];
        internal readonly HashSet<long> Things = [];
    }

    readonly Dictionary<int, EventBoard> _events = []; // by map. Nothing of the fight or the world is called while holding this lock
    readonly Dictionary<long, EventRun> _ofFigure = [];
    readonly Dictionary<long, List<(HeroicEvents.Event Of, long Until)>> _owed = []; // rewards somebody has earned and not got yet, by player

    async Task RunEvents(CancellationToken stop)
    {
        using var clock = new PeriodicTimer(TimeSpan.FromSeconds(1));
        try
        {
            while (await clock.WaitForNextTickAsync(stop))
                try { TurnEvents(); }
                catch (Exception e) when (e is not OutOfMemoryException) { Program.Log("Events: " + e); }
        }
        catch (OperationCanceledException) { }
    }

    /// <summary>Once a second: opens and ends events, and sees to it that there is enough to do.</summary>
    void TurnEvents()
    {
        var rules = Config.Now.Events;
        Dictionary<int, Connection[]> there;
        lock (_world) there = _online.Values.Where(c => c.InWorld && c.Place.Copy is null).GroupBy(c => c.Place.Map).ToDictionary(g => g.Key, g => g.ToArray());
        List<(Quests.Npc Npc, int Map, double Times)> come = [];
        List<(long Uid, double Times)> grow = [];
        List<long> go = [];
        lock (_events)
        {
            long now = Environment.TickCount64, clock = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
            foreach (var board in _events.Values)
                foreach (var run in board.Open.ToArray())
                    if (!rules.Enabled || clock >= run.Ends) go.AddRange(Close(board, run, EventEnd.Over));
            foreach (var (pid, list) in _owed.ToArray())
                if (list.RemoveAll(o => now > o.Until) > 0 && list.Count == 0) _owed.Remove(pid);
            if (rules.Enabled)
            {
                foreach (var (map, players) in there)
                {
                    if (!HeroicEvents.On(map).Any()) continue;
                    var board = _events.TryGetValue(map, out var known) ? known : _events[map] = new();
                    while (board.Open.Count < rules.Open && now >= board.Next && Choose(board, map, players) is { } next) Open(board, next);
                }
                foreach (var (map, board) in _events)
                    foreach (var run in board.Open)
                        if (run.Begun)
                        {
                            foreach (var (uid, figure) in run.Figures) if (run.Of.Kind != HeroicEvents.Gather) grow.Add((uid, run.Times));
                            foreach (var npc in Missing(run)) if (run.Of.Kind != HeroicEvents.Gather) come.Add((npc, map, run.Times));
                        }
            }
        }
        foreach (long uid in go) _fight.Withdraw(uid);
        foreach (var (uid, times) in grow) _fight.Toughen(uid, times);
        foreach (var (npc, map, times) in come)
        {
            _fight.Arise(npc, map, times);
            lock (_events) if (_ofFigure.ContainsKey(npc.Uid)) continue;
            _fight.Withdraw(npc.Uid); // the event ended in between
        }
    }

    static EventRun Open(EventBoard board, HeroicEvents.Event next)
    {
        var run = new EventRun(next, DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() + (long)(Config.Now.Events.Minutes * 60_000));
        board.Open.Add(run);
        Program.Log($"Event {next.Id} opens on map {next.Map}");
        return run;
    }

    /// <summary>One that does not touch those that are open, if possible one somebody there can take part in and that was not there a moment ago.</summary>
    static HeroicEvents.Event? Choose(EventBoard board, int map, Connection[] players)
    {
        var free = HeroicEvents.On(map).Where(e => board.Open.All(o => o.Of != e && Apart(o.Of, e))).ToArray();
        bool Anybody(HeroicEvents.Event e) => players.Any(c => c.Items is { } bag && c.Quests is { } quests && HeroicEvents.IsFor(e, bag.Level) && HeroicEvents.IsOpen(e, quests));
        return free.OrderByDescending(Anybody).ThenBy(e => board.Recent.LastIndexOf(e.Id)).ThenBy(_ => Random.Shared.Next()).FirstOrDefault();
    }

    static bool Apart(HeroicEvents.Event a, HeroicEvents.Event b) =>
        Math.Pow(a.Place[0] - b.Place[0], 2) + Math.Pow(a.Place[1] - b.Place[1], 2) > 4 * HeroicEvents.Reach * HeroicEvents.Reach || Math.Abs(a.Place[2] - b.Place[2]) > 2 * HeroicEvents.Height;

    /// <summary>The figures that should stand there and do not. They belong to the event from now on.</summary>
    List<Quests.Npc> Missing(EventRun run)
    {
        List<Quests.Npc> come = [];
        int room = HeroicEvents.Most - run.Figures.Count;
        foreach (var (i, goal) in run.Of.Goals.Index())
            for (int lack = goal.Num - run.Done[i] - run.Figures.Values.Count(f => f.Goal == i); lack > 0 && room > 0; lack--, room--)
            {
                // The strong one stands in the middle, the others anywhere with room around them
                var free = run.Of.Spots.Where(s => run.Figures.Values.All(f => Math.Pow(f.Npc.X - s[0], 2) + Math.Pow(f.Npc.Y - s[1], 2) > 100 * 100)).ToArray();
                if (free.Length == 0) return come;
                var npc = HeroicEvents.Appear(run.Of, i, i == 0 && run.Of.Kind is HeroicEvents.Elite or HeroicEvents.Chief ? free[0] : free[Random.Shared.Next(free.Length)]);
                run.Figures[npc.Uid] = (i, npc);
                _ofFigure[npc.Uid] = run;
                run.Moved++;
                come.Add(npc);
            }
        return come;
    }

    /// <summary>The event is over. Returns the enemies that have to go.</summary>
    long[] Close(EventBoard board, EventRun run, EventEnd how)
    {
        run.End = how;
        board.Open.Remove(run);
        board.Recent.Remove(run.Of.Id);
        board.Recent.Add(run.Of.Id);
        board.Next = Environment.TickCount64 + (long)(Config.Now.Events.PauseSeconds * 1000);
        long[] left = [.. run.Figures.Keys];
        foreach (long uid in left) _ofFigure.Remove(uid);
        run.Figures.Clear();
        if (how == EventEnd.Done)
            foreach (long pid in run.Helpers) (_owed.TryGetValue(pid, out var list) ? list : _owed[pid] = []).Add((run.Of, Environment.TickCount64 + OwedFor));
        Program.Log($"Event {run.Of.Id} on map {run.Of.Map} {(how == EventEnd.Done ? $"done by {string.Join(", ", run.Helpers)}" : "is over")}");
        return run.Of.Kind == HeroicEvents.Gather ? [] : left;
    }

    /// <summary>One step for everybody: a figure is defeated or found by these players. False if none of them takes part, then another one comes.</summary>
    bool CountEvent(long uid, IEnumerable<long> by)
    {
        long[] go = [];
        lock (_events)
        {
            if (!_ofFigure.TryGetValue(uid, out var run) || run.End != EventEnd.None) return false;
            long[] helpers = [.. by.Where(run.Inside.Contains)];
            if (helpers.Length == 0 && run.Of.Kind == HeroicEvents.Gather) return false; // a thing stays where it is
            _ofFigure.Remove(uid);
            run.Figures.Remove(uid, out var figure);
            run.Moved++;
            if (helpers.Length == 0) return false;
            run.Helpers.UnionWith(helpers);
            run.Done[figure.Goal] = Math.Min(run.Done[figure.Goal] + 1, run.Of.Goals[figure.Goal].Num);
            run.Counted++;
            if (run.Of.Goals.Index().All(g => run.Done[g.Index] >= g.Item.Num)) go = Close(_events[run.Of.Map], run, EventEnd.Done);
        }
        foreach (long other in go) _fight.Withdraw(other);
        return true;
    }

    static LuaTable EventRecord(EventRun run, int status, int level) => HeroicEvents.Record(run.Of, status, run.Ends, run.Done, level);

    /// <summary>On arrival the client forgets all of them, so it gets the whole list. Everything else follows with the first steps.</summary>
    async Task ArriveAtEvents(Connection c, CancellationToken stop)
    {
        c.Events = null;
        int map = c.Place.Map;
        if (!Config.Now.Events.Enabled || c.Place.Copy is not null || c.Items is not { } bag || c.Quests is not { } quests || !HeroicEvents.On(map).Any()) return;
        var told = c.Events = new();
        var records = new LuaTable();
        lock (_events)
            foreach (var run in _events.GetValueOrDefault(map)?.Open ?? [])
                if (HeroicEvents.IsFor(run.Of, bag.Level))
                {
                    int status = HeroicEvents.IsOpen(run.Of, quests) ? HeroicEvents.Open : HeroicEvents.Locked;
                    records.Array.Add(EventRecord(run, status, bag.Level));
                    told.Events[run.Of.Id] = (run, status, run.Counted, run.Moved);
                }
        await c.Send(stop, EventsAll, records, HeroicEvents.Finished(id => bag.Claimed(HeroicEvents.Of(id)!.Map, Bag.EventPlace, id, 1)));
        if (HeroicEvents.ThingsOn(map).Select(t => (object?)(long)t).ToArray() is { Length: > 0 } things) await c.Send(stop, Quests.QuestThings, new LuaTable(things));
    }

    /// <summary>The player is gone from the map: it takes part no more, but what it has done counts.</summary>
    void LeaveEvents(Connection c)
    {
        c.Events = null;
        if (c.Selected is not { } actor) return;
        long pid = Pid(actor);
        lock (_events) foreach (var board in _events.Values) foreach (var run in board.Open) run.Inside.Remove(pid);
    }

    /// <summary>Twice a second while the player is there: whether it takes part, what has changed since, and what it has earned. Runs under the character gate.</summary>
    async Task WatchEvents(Connection c, CancellationToken stop)
    {
        if (c.Watching is not null || c.Telling is not null || c.Lifting is not null || !Holds(c)) return; // a cutscene: afterwards
        await PayEvents(c, stop);
        if (c.Events is not { } told || c.Items is not { } bag || c.Quests is not { } quests) return;
        long pid = Pid(c.Selected!);
        bool lives = _fight.DeathOf(pid) is null;
        List<object?[]> news = [];
        Dictionary<long, Quests.Npc> things = [];
        lock (_events)
        {
            var open = _events.GetValueOrDefault(c.Place.Map)?.Open ?? [];
            foreach (var (id, was) in told.Events.ToArray())
            {
                if (was.Run.End == EventEnd.None) continue;
                if (was.Run.End == EventEnd.Done && was.Status != HeroicEvents.Locked && was.Counted != was.Run.Counted) news.Add([(long)EventProgress, Step(was.Run, was.Status)]);
                news.Add([(long)(was.Run.End == EventEnd.Done ? EventDone : EventTimeout), id]);
                told.Events.Remove(id);
            }
            foreach (var run in open)
            {
                int id = run.Of.Id;
                bool mine = HeroicEvents.IsFor(run.Of, bag.Level), may = mine && HeroicEvents.IsOpen(run.Of, quests);
                if (may && lives && HeroicEvents.Covers(run.Of, c.Place, run.Inside.Contains(pid) ? EventSlack : 0)) { run.Inside.Add(pid); run.Begun = true; }
                else run.Inside.Remove(pid);
                if (run.Inside.Contains(pid) && run.Of.Kind == HeroicEvents.Gather)
                    foreach (var (uid, figure) in run.Figures) things[uid] = figure.Npc;
                if (!mine) continue; // nobody loses a level, so it was never told
                int status = !may ? HeroicEvents.Locked : run.Inside.Contains(pid) ? HeroicEvents.Active : HeroicEvents.Open;
                bool known = told.Events.TryGetValue(id, out var was);
                if (!known || was.Status == HeroicEvents.Locked && status != HeroicEvents.Locked)
                {
                    news.Add(status == HeroicEvents.Locked ? [(long)EventLocked, EventRecord(run, status, bag.Level)] : [(long)EventOpen, EventRecord(run, HeroicEvents.Open, bag.Level)]);
                    was = (run, status == HeroicEvents.Locked ? status : HeroicEvents.Open, run.Counted, run.Moved);
                }
                if (status != was.Status) news.Add(status == HeroicEvents.Active ? [(long)EventEnter, id, TraceOf(run)] : [(long)EventLeave, id]);
                else if (status == HeroicEvents.Active && run.Moved != was.Moved) news.Add([(long)EventTrace, id, TraceOf(run)]);
                if (status != HeroicEvents.Locked && run.Counted != was.Counted) news.Add([(long)EventProgress, Step(run, status)]);
                told.Events[id] = (run, status, run.Counted, run.Moved);
            }
        }
        foreach (var m in news) await c.Send(stop, (int)(long)m[0]!, m[1..]);
        foreach (var npc in things.Values) if (told.Things.Add(npc.Uid)) Present(c, npc);
        foreach (long uid in told.Things.Where(t => !things.ContainsKey(t)).ToArray())
        {
            told.Things.Remove(uid);
            if (c.Hide(uid)) c.Post(World.SyncLeave, World.Leave([uid]));
        }

        static LuaTable Step(EventRun run, int status) => new LuaTable().Set("ID", run.Of.Id).Set("status", status).Set("progress", HeroicEvents.Progress(run.Of, run.Done));
        static LuaTable TraceOf(EventRun run) => HeroicEvents.Trace(run.Of, run.Figures.Values.Select(f => (f.Npc.Uid, f.Npc.Tid, (double)f.Npc.X, (double)f.Npc.Y, (double)f.Npc.Z)));
    }

    async Task PayEvents(Connection c, CancellationToken stop)
    {
        if (c.Items is not { } bag) return;
        List<(HeroicEvents.Event Of, long Until)>? earned;
        lock (_events) if (!_owed.Remove(Pid(c.Selected!), out earned)) return;
        foreach (var (e, _) in earned)
        {
            long today = Loot.Period(1, DateTime.Now);
            if (bag.Claimed(e.Map, Bag.EventPlace, e.Id, today)) { await Tell(c, "You have already had the reward of this Heroic Event today.", stop); continue; }
            bag.Claim(e.Map, Bag.EventPlace, e.Id, today);
            bag.Gain((long)Math.Ceiling(HeroicEvents.ExperienceOf(e, bag.Level) * Config.Now.Rates.Experience));
            bag.Pay(HeroicEvents.MoneyOf(e));
            int tokens = HeroicEvents.TokensOf(e);
            if (Config.Now.Rates.Drops > 0 && tokens > 0 && Fitting(bag, HeroicEvents.Token, tokens) is > 0 and var fits) bag.Give(HeroicEvents.Token, fits);
            Store(c, ItemKey, bag.Save());
            c.Log($"Reward of event {e.Id}");
            if (c.Events is not null) await c.Send(stop, EventKnown, e.Id, true);
            await CountActivity(c, Activities.Event, e.Id, stop);
            if (bag.Waiting > 0) await Tell(c, "Your bag is full. The loot waits until there is room.", stop);
        }
        await ItemNews(c, stop);
    }

    /// <summary>The player clicks something that belongs to an event. False if it is nothing of that kind.</summary>
    async Task<bool> EventTalk(Connection c, long uid, CancellationToken stop)
    {
        if (!HeroicEvents.IsFigure(uid)) return false;
        long pid = Pid(c.Selected!);
        Quests.Npc? Thing()
        {
            lock (_events) return _ofFigure.TryGetValue(uid, out var run) && run.Of.Kind == HeroicEvents.Gather && run.Of.Map == c.Place.Map && run.Inside.Contains(pid) ? run.Figures[uid].Npc : null;
        }
        bool Close(Quests.Npc thing) => c.Place.Copy is null && Math.Pow(thing.X - c.Place.X, 2) + Math.Pow(thing.Y - c.Place.Y, 2) < DigReach * DigReach && Math.Abs(thing.Z - c.Place.Z) < 300;
        if (Thing() is not { } thing || !Allowed(c, Close(thing), "thing of an event too far away")) return true;
        await Cast(c, PickTime, "Gathering", () =>
        {
            // Somebody else may have been faster
            return Task.FromResult(Holds(c) && Thing() is { } still && Allowed(c, Close(still), "thing of an event too far away") && CountEvent(uid, [pid]));
        }, stop);
        return true;
    }

    internal long[] HelpersForTest(int map) { lock (_events) return [.. _events.GetValueOrDefault(map)?.Open.SelectMany(r => r.Helpers) ?? []]; }

    // ---- for administrators

    string EventsNow(int map)
    {
        lock (_events)
            return _events.GetValueOrDefault(map)?.Open is { Count: > 0 } open
                ? "Open here: " + string.Join(", ", open.Select(r => $"{r.Of.Id} ({string.Join("+", r.Of.Goals.Select((g, i) => $"{r.Done[i]}/{g.Num}"))}, {Math.Max(0, (r.Ends - DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()) / 60_000)} min)"))
                : "No event is open here.";
    }

    /// <summary>Opens an event now. Those it would touch end, and the oldest one if there are enough.</summary>
    void OpenEvent(HeroicEvents.Event e)
    {
        List<long> go = [];
        lock (_events)
        {
            var board = _events.TryGetValue(e.Map, out var known) ? known : _events[e.Map] = new();
            if (board.Open.Any(r => r.Of == e)) return;
            foreach (var run in board.Open.Where(r => !Apart(r.Of, e)).ToArray()) go.AddRange(Close(board, run, EventEnd.Over));
            if (board.Open.Count >= Config.Now.Events.Open) go.AddRange(Close(board, board.Open[0], EventEnd.Over));
            Open(board, e);
        }
        foreach (long uid in go) _fight.Withdraw(uid);
    }

    void EndEvents(int map)
    {
        List<long> go = [];
        lock (_events) if (_events.GetValueOrDefault(map) is { } board) foreach (var run in board.Open.ToArray()) go.AddRange(Close(board, run, EventEnd.Over));
        foreach (long uid in go) _fight.Withdraw(uid);
    }
}
