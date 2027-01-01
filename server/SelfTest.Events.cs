using System.Buffers.Binary;
using System.Net;
using System.Net.Sockets;

namespace CloudriseReborn;

/// <summary>The events of the open world: taking part together, joining late, leaving and coming back, the reward once a day, the end of time, and who may not.</summary>
static partial class SelfTest
{
    static async Task<bool> EventPart()
    {
        var dir = Path.Combine(Path.GetTempPath(), "cloudrise-selftest-" + Guid.NewGuid().ToString("N"));
        using var stop = new CancellationTokenSource(TimeSpan.FromMinutes(4));
        try
        {
            Directory.CreateDirectory(dir);
            EventRules();
            await HeroicDay(dir, new Accounts(dir), stop.Token);
            Console.WriteLine("Teil Ereignisse bestanden");
            return true;
        }
        catch (Exception e) { Console.WriteLine("Teil Ereignisse FEHLGESCHLAGEN: " + e); return false; }
        finally { stop.Cancel(); if (Directory.Exists(dir)) try { Directory.Delete(dir, true); } catch (IOException) { } }
    }

    static void EventRules()
    {
        var all = HeroicEvents.All;
        Expect(all.Count >= 50 && all.GroupBy(e => e.Map).Count() >= 6 && all.Select(e => e.Id).Distinct().Count() == all.Count, $"Events: {all.Count} on {all.GroupBy(e => e.Map).Count()} maps");
        foreach (var e in all)
        {
            var wrong = new List<string>();
            if (e.Name.Length < 5 || e.Description.Length < 5 || e.Level is < Levels.First or >= Levels.Last) wrong.Add("text or level");
            if (e.Goals.Length is 0 or > 4 || e.Goals.Any(g => g.Num < 1 || g.Tids.Length == 0)) wrong.Add("goals");
            if (e.Spots.Length < Math.Min(HeroicEvents.Most, e.Goals.Sum(g => g.Num)) && e.Map != 13) wrong.Add("too little room");
            if (e.Spots.Any(s => Math.Abs(Floor.At(e.Map, s[0], s[1], s[2]) - s[2]) > 150)) wrong.Add("not on the ground");
            if (e.Spots.Any(s => !HeroicEvents.Covers(e, new(e.Map, s[0], s[1], s[2], 0)))) wrong.Add("a figure outside of the circle");
            if (Travel.Command($"!map {e.Map}", 0) is null) wrong.Add("no way to this map");
            if (e.Pre.Any(q => !Quests.All.ContainsKey(q))) wrong.Add("an unknown quest before it");
            if (HeroicEvents.ExperienceOf(e, e.Level) <= 0 || HeroicEvents.MoneyOf(e) <= 0) wrong.Add("no reward");
            for (int i = 0; i < e.Goals.Length; i++) if (HeroicEvents.Appear(e, i, e.Spots[0]) is not { Event: true } npc || npc.Called.Length == 0 || !HeroicEvents.IsFigure(npc.Uid)) wrong.Add("no figure");
            if (wrong.Count > 0) Expect(false, $"Event {e.Id} on map {e.Map}: {string.Join(", ", wrong)}");
        }
        Expect(true, "Events: text, goals, places, quests and rewards of all fit");
        var bits = (long)HeroicEvents.Finished(id => id is 249 or 251).Array[3]!;
        Expect(bits == (1L << (249 - 193) | 1L << (251 - 193)), "Events: the finished ones as the client counts them");
        var some = all.First(e => e.Pre.Length > 0);
        var fresh = Quests.State.From(null, 0);
        Expect(!HeroicEvents.IsOpen(some, fresh) && HeroicEvents.IsOpen(all.First(e => e.Pre.Length == 0), fresh), "Events: the quests before them count");
        Expect(HeroicEvents.IsFor(some, some.Level - Config.Now.Events.LevelsBelow) && !HeroicEvents.IsFor(some, some.Level - Config.Now.Events.LevelsBelow - 1), "Events: not for far lower levels");
        var bag = Bag.From(null, 1);
        bag.Claim(2521, Bag.EventPlace, 251, 800);
        bag = Bag.From(bag.Save(), 1);
        Expect(bag.Claimed(2521, Bag.EventPlace, 251, 800) && !bag.Claimed(2521, Bag.EventPlace, 251, 801) && bag.Claimed(2521, Bag.EventPlace, 251, 1), "Events: the reward of a day is saved, the next day there is a new one");
    }

    /// <summary>A client that keeps everything it is told.</summary>
    sealed class Guest(Peer peer, TcpClient tcp, long pid)
    {
        public Peer P => peer;
        public TcpClient Tcp => tcp;
        public long Pid => pid;
        public readonly List<object?[]> Said = [];
        public readonly List<(int Type, long Id)> Seen = [];
        public double[] At = [0, 0, 0];

        public Task Say(params object?[] m) => peer.Send(0xFF, Pickle.Pack(m));
        /// <summary>Everything up to the answer to a time request.</summary>
        public async Task Hear()
        {
            await peer.Send(World.ClientTimeSync, new byte[13]);
            while (true)
            {
                var f = await peer.Next();
                if (peer.LastType == World.TimeSync) return;
                if (peer.LastType == 0) Said.Add(Pickle.Unpack(f)); else if (f.Length >= 8) Seen.Add((peer.LastType, BitConverter.ToInt64(f)));
            }
        }
        public async Task Arrives()
        {
            while (true)
                if (await peer.Next() is var f && peer.LastType == 0 && Pickle.Unpack(f) is [772L, ..] m)
                {
                    Said.Clear();
                    Seen.Clear();
                    At = [.. ((LuaTable)m[3]!).Array.Take(3).Select(Convert.ToDouble)];
                    await peer.Send(World.ClientEnter, new byte[21]);
                    await Hear();
                    return;
                }
        }
        public async Task Stands()
        {
            await Say(97, new LuaTable().Set("x", At[0]).Set("y", At[1]).Set("z", At[2]));
            await Hear();
        }
        /// <summary>At a speed somebody can run.</summary>
        public async Task Walks(double x, double y, double z)
        {
            while (Math.Sqrt(Math.Pow(x - At[0], 2) + Math.Pow(y - At[1], 2)) is > 1 and var left)
            {
                double part = Math.Min(1, 60 / left);
                At = [At[0] + (x - At[0]) * part, At[1] + (y - At[1]) * part, At[2] + (z - At[2]) * part];
                await Stands();
                await Task.Delay(100);
            }
        }
        /// <summary>It stands there and listens until something has happened.</summary>
        public async Task<bool> Until(Func<bool> there, int ms = 20_000)
        {
            for (long end = Environment.TickCount64 + ms; !there() && Environment.TickCount64 < end; await Task.Delay(50)) await Stands();
            return there();
        }
        public IEnumerable<object?[]> Of(long id) => Said.Where(m => Equals(m[0], id));
        public bool Heard(long id, int what) => Of(id).Any(m => Equals(m[1], (long)what));
        /// <summary>How far an event is, as this client knows it.</summary>
        public long[]? Steps(int id)
        {
            LuaTable? last = null;
            foreach (var m in Said)
                if (m is [108L, LuaTable list, ..]) last = list.Array.OfType<LuaTable>().FirstOrDefault(r => Equals(r["ID"], (long)id));
                else if (m is [308L or 346L, LuaTable r, ..] && Equals(r["ID"], (long)id)) last = r;
            return last?["progress"] is LuaTable { Hash: [var kind, ..] } ? [.. ((LuaTable)kind.Value!).Array.Select(Convert.ToInt64)] : null;
        }
        /// <summary>Where its figures stand, as the client was last told.</summary>
        public (long Uid, double[] At)[] Figures(int id) => Said.LastOrDefault(m => m is [621L or 453L, long which, LuaTable] && which == id) is { } last
            ? [.. ((LuaTable)((LuaTable)last[2]!)["points"]!).Array.OfType<LuaTable>().Select(p => ((long)p["uid"]!, new[] { Convert.ToDouble(p["fX"]), Convert.ToDouble(p["fY"]), Convert.ToDouble(p["fZ"]) }))] : [];
    }

    static async Task HeroicDay(string dir, Accounts accounts, CancellationToken all)
    {
        Rule(c => c with { Events = new() { Open = 1, Health = 0.01, PerPlayer = 1, PauseSeconds = 3600 } });
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(all);
        var game = new Game(dir, accounts);
        var listener = new TcpListener(IPAddress.Loopback, 0);
        var serve = Program.Serve(listener, game, stop.Token);
        _ = game.RunWorld(stop.Token);
        var at = (IPEndPoint)listener.LocalEndpoint;

        async Task<Guest> Join(string name, bool admin = false, long pid = 0)
        {
            if (pid == 0) accounts.SetPassword(name, "ein gutes Wort", admin);
            var (p, tcp, _) = await Enter(at, accounts.Issue(accounts.Find(name)!, IPAddress.Loopback), name, all);
            p.WithActivities = p.WithThings = true;
            if (pid == 0)
            {
                await p.Send(0xFF, Pickle.Pack(304, new LuaTable().Set("prop_base_name", name).Set("prop_base_vocation", 2).Set("prop_base_skeleton", 1)));
                while (pid == 0) if (await p.Next() is var f && p.LastType == 0 && Pickle.Unpack(f) is [628L, LuaTable made, ..]) pid = (long)made["pid"]!;
            }
            var guest = new Guest(p, tcp, pid);
            await guest.Say(10, pid);
            await guest.Arrives();
            return guest;
        }
        var cast = new byte[233];
        BinaryPrimitives.WriteInt32LittleEndian(cast.AsSpan(165), 1032011);
        // One figure after the other until so many are counted
        async Task Hunt(Guest g, int id, long until)
        {
            for (long end = Environment.TickCount64 + 40_000; (g.Steps(id)?[0] ?? 0) < until && !g.Heard(699, id) && Environment.TickCount64 < end;)
            {
                var left = g.Figures(id).Where(f => !g.Seen.Any(s => s.Type == World.SyncLeave && s.Id == f.Uid)).ToArray();
                // The one that stands most alone: the blow hits all around
                if (left.OrderByDescending(f => left.Where(o => o.Uid != f.Uid).Select(o => Math.Pow(o.At[0] - f.At[0], 2) + Math.Pow(o.At[1] - f.At[1], 2)).DefaultIfEmpty(0).Min()).FirstOrDefault() is not { At: { } there }) { await g.Stands(); await Task.Delay(50, all); continue; }
                g.At = [there[0] - 150, there[1], there[2]];
                await g.Stands();
                await g.P.Send(8, new byte[27]);
                await g.P.Send(9, cast);
                await Task.Delay(300, all);
                await g.Hear();
            }
        }
        long Tokens(Guest g) => Ask(dir, $"SELECT coalesce(sum(count), 0) FROM character_items WHERE character_id = {g.Pid} AND item_id = {HeroicEvents.Token}");

        const long Begins = 519, Ends = 544; // the bar for gathering
        const int Hunting = 251, Picking = 250, Shut = 231;
        var (hunt, pick, shut) = (HeroicEvents.Of(Hunting)!, HeroicEvents.Of(Picking)!, HeroicEvents.Of(Shut)!);
        Expect(hunt.Map == pick.Map && hunt.Pre.Length == 0 && shut.Pre.Length > 0, "Events: those of this test are as it needs them");
        hunt.Goals[0] = hunt.Goals[0] with { Num = 30 }; // one blow fells several, and there has to be enough left for every step
        var a = await Join("Jagdherrin", true);
        var b = await Join("Mitstreiter");
        foreach (string who in new[] { "Jagdherrin", "Mitstreiter" }) await a.Say(115, 0, $"!level 73 {who}");
        await a.Hear();

        // The first one begins, the second joins later and everything counts for both
        await a.Say(115, 0, $"!event {Hunting}");
        await a.Arrives();
        Expect(a.Steps(Hunting) is [0] && a.Of(73).Any(m => ((LuaTable)m[1]!).Array.Contains((long)pick.Goals[0].Tids[0])), "Events: the map has them on arrival, and what can be clicked");
        Expect(await a.Until(() => a.Figures(Hunting).Length == HeroicEvents.Most), $"Events: whoever comes to the place takes part, and {HeroicEvents.Most} enemies appear");
        Expect(a.Figures(Hunting).All(f => a.Seen.Any(s => s.Type == World.SyncEnter && s.Id == f.Uid)), "Events: the client sees the enemies the list names");
        await Hunt(a, Hunting, 1);
        Expect(a.Steps(Hunting) is [>= 1], "Events: each defeat counts");
        await a.Say(115, 0, "!summon Mitstreiter");
        await b.Arrives();
        Expect(b.Steps(Hunting) is [>= 1] && await b.Until(() => b.Heard(621, Hunting)), "Events: whoever joins later sees how far it is");
        Expect(await Comes(() => game.FightForTest.On(hunt.Map).Where(e => e.Npc.Event && !e.Dead).All(e => e.Times == 2)), "Events: the enemies have more health for two");
        long before = b.Steps(Hunting)![0];
        for (int i = 0; i < 8 && !game.HelpersForTest(hunt.Map).Contains(b.Pid); i++) await Hunt(b, Hunting, b.Steps(Hunting)![0] + 1); // the blows of the first one go on for a moment
        Expect(game.HelpersForTest(hunt.Map).Contains(b.Pid), "Events: the second one has done something");
        for (int i = 0; i < 200 && a.Steps(Hunting)![0] != b.Steps(Hunting)![0]; i++) { await a.Stands(); await b.Stands(); await Task.Delay(50, all); } // both have to listen
        Expect(b.Steps(Hunting)![0] >= before + 1 && a.Steps(Hunting)![0] == b.Steps(Hunting)![0], "Events: a defeat of one counts for both");

        // Out of the circle and back
        var outside = (X: hunt.Place[0] - HeroicEvents.Reach - 1200, Y: (double)hunt.Place[1], Z: (double)hunt.Place[2]);
        b.Said.RemoveAll(m => m[0] is 621L);
        await b.Walks(outside.X, outside.Y, outside.Z);
        Expect(await b.Until(() => b.Heard(513, Hunting)), "Events: whoever leaves the circle hears of it");
        long then = a.Steps(Hunting)![0];
        await Hunt(a, Hunting, then + 1);
        Expect(await b.Until(() => b.Steps(Hunting)![0] > then) && !b.Heard(621, Hunting), "Events: it goes on without the one outside");
        await b.Walks(hunt.Place[0], hunt.Place[1], hunt.Place[2]);
        Expect(await b.Until(() => b.Heard(621, Hunting)), "Events: and takes part again after coming back");

        // The second one leaves the game. The first one ends it, and both have their reward
        await Closes(game, b.Tcp);
        Expect(Tokens(a) == 0 && Tokens(b) == 0, "Events: no reward before the end");
        await Hunt(a, Hunting, hunt.Goals[0].Num);
        Expect(await a.Until(() => a.Heard(699, Hunting)) && a.Steps(Hunting)![0] == hunt.Goals[0].Num, "Events: done after the last one");
        int gives = HeroicEvents.TokensOf(hunt);
        Expect(await a.Until(() => a.Heard(676, Hunting)) && await Comes(() => Tokens(a) == gives), $"Events: {gives} tokens for the first");
        b = await Join("Mitstreiter", pid: b.Pid);
        Expect(await b.Until(() => b.Heard(676, Hunting)) && await Comes(() => Tokens(b) == gives), "Events: who was cut off gets what it has earned after coming back");
        for (int i = 0; i < 10; i++) { await a.Stands(); await b.Stands(); await Task.Delay(100, all); }
        Expect(Tokens(a) == gives && Tokens(b) == gives && a.Of(676).Count() == 1 && b.Of(676).Count() == 1, "Events: the reward comes once");
        long daily = Activities.All.Single(x => x.Kind == Activities.Event && x.IsFor(Levels.Last)).Quests[0].Id;
        Expect(a.Said.Any(m => m is [100L, LuaTable t] && Equals(t["ID"], daily)), "Events: they count for the activity of the day");

        // The same event once more on the same day: it can be done and gives nothing
        await a.Say(115, 0, $"!event {Hunting}");
        await a.Arrives();
        Expect(a.Said.Any(m => m is [108L, _, LuaTable bits, ..] && ((long)bits.Array[3]! >> (Hunting - 193) & 1) == 1), "Events: the map marks those that were done before");
        await Hunt(a, Hunting, hunt.Goals[0].Num);
        Expect(await a.Until(() => a.Said.Any(m => m is [378L, _, _, string s, ..] && s.Contains("already had the reward"))) && Tokens(a) == gives, "Events: no second reward on the same day");

        // Things to gather: seen and taken only by those who take part, each of them once
        await a.Say(115, 0, $"!event {Picking}");
        await a.Arrives();
        Expect(await a.Until(() => a.Figures(Picking).Length == pick.Goals[0].Num), "Events: the things lie there");
        var (thing, place) = a.Figures(Picking)[0];
        Expect(a.Seen.Any(s => s.Type == World.SyncEnter && s.Id == thing), "Events: the client sees the things");
        await a.Say(115, 0, "!summon Mitstreiter");
        await b.Arrives();
        Expect(await b.Until(() => b.Seen.Any(s => s.Type == World.SyncEnter && s.Id == thing)), "Events: the second one sees them too");
        var far = b.Figures(Picking).MaxBy(f => Math.Pow(f.At[0] - b.At[0], 2) + Math.Pow(f.At[1] - b.At[1], 2));
        await b.Say(11, far.Uid);
        await b.Hear();
        Expect(!b.Of(Begins).Any() && b.Steps(Picking) is [0], "Events: nobody gathers from afar");
        await b.Walks(place[0] - 100, place[1], place[2]);
        a.At = [place[0] + 100, place[1], place[2]];
        await a.Stands();
        await a.Say(11, thing);
        await b.Say(11, thing);
        Expect(await b.Until(() => b.Seen.Any(s => s.Type == World.SyncLeave && s.Id == thing)) && await a.Until(() => a.Seen.Any(s => s.Type == World.SyncLeave && s.Id == thing)), "Events: what was gathered is gone for both");
        Expect(await a.Until(() => a.Of(Ends).Any()) && await b.Until(() => b.Of(Ends).Any()) && a.Of(Ends).Concat(b.Of(Ends)).Count(m => m[1] is true) == 1
            && a.Steps(Picking) is [1] && b.Steps(Picking) is [1], "Events: two at the same thing count once");
        await b.Say(11, thing);
        await b.Hear();
        Expect(b.Steps(Picking) is [1] && b.Of(Begins).Count() == 1, "Events: a thing that is gone cannot be taken again");

        // The end by hand, as at the end of its time
        game.PlayerForTest(b.Pid)!.Watching = ("a scene", Environment.TickCount64 + 60_000);
        await a.Say(115, 0, "!event end");
        Expect(await a.Until(() => a.Heard(194, Picking)), "Events: the end by hand");
        for (int i = 0; i < 20; i++) { await b.Stands(); await Task.Delay(50, all); }
        bool quiet = !b.Heard(194, Picking);
        game.PlayerForTest(b.Pid)!.Watching = null;
        Expect(quiet && await b.Until(() => b.Heard(194, Picking)), "Events: whoever watches a cutscene hears of it afterwards");
        Expect(await b.Until(() => b.Figures(Picking).All(f => b.Seen.Any(s => s.Type == World.SyncLeave && s.Id == f.Uid))) && Tokens(b) == gives, "Events: the things are gone, and there is no reward for half of it");

        // Somebody too weak does not hear of it, and its blows do not count
        await a.Say(115, 0, "!level 1 Mitstreiter");
        await a.Say(115, 0, $"!event {Hunting}");
        await a.Arrives();
        await a.Say(115, 0, "!summon Mitstreiter");
        await b.Arrives();
        Expect(await a.Until(() => a.Figures(Hunting).Length > 0), "Events: open again");
        for (int i = 0; i < 20; i++) { await b.Stands(); await Task.Delay(50, all); }
        Expect(b.Steps(Hunting) is null && !b.Heard(621, Hunting), "Events: far too low a level does not hear of it");
        // Its own blow fells an enemy, which counts for nobody, and another one comes
        var prey = a.Figures(Hunting)[0];
        await b.Walks(prey.At[0] - 150, prey.At[1], prey.At[2]);
        for (int i = 0; i < 60 && !b.Seen.Any(s => s.Type == World.SyncLeave && s.Id == prey.Uid); i++)
        {
            await b.Stands();
            await b.P.Send(8, new byte[27]);
            await b.P.Send(9, cast);
            await Task.Delay(300, all);
        }
        Expect(b.Seen.Any(s => s.Type == World.SyncLeave && s.Id == prey.Uid) && await a.Until(() => a.Figures(Hunting) is { Length: HeroicEvents.Most } now && now.All(f => f.Uid != prey.Uid)) && a.Steps(Hunting) is [0],
            "Events: what it defeats does not count, and another enemy comes");

        // Without the quest before it: on the map, but locked
        await a.Say(115, 0, "!event end");
        await a.Say(115, 0, $"!event {Shut}");
        await a.Arrives();
        for (int i = 0; i < 20; i++) { await a.Stands(); await Task.Delay(100, all); }
        var locked = a.Said.OfType<object?[]>().Where(m => m is [108L, LuaTable list, ..]).SelectMany(m => ((LuaTable)m[1]!).Array.OfType<LuaTable>()).FirstOrDefault(r => Equals(r["ID"], (long)Shut));
        Expect(locked is not null && Equals(locked["status"], 5L) && ((LuaTable)((LuaTable)locked["limit"]!)["LimitPreMainIDs"]!).Array.Contains((long)shut.Pre[0]) && !a.Heard(621, Shut) && a.Figures(Shut).Length == 0,
            "Events: locked without the quest before it, with its name for the client");

        // Nobody does anything: it ends by itself, and its enemies leave
        Rule(c => c with { Events = c.Events with { Minutes = 0.1, PauseSeconds = 0 } });
        await a.Say(115, 0, "!event end");
        await a.Say(115, 0, $"!event {Hunting}");
        await a.Arrives();
        await a.Until(() => a.Figures(Hunting).Length > 0 || a.Heard(194, Hunting));
        var standing = a.Figures(Hunting);
        Expect(standing.Length > 0 && await a.Until(() => a.Heard(194, Hunting)) && await a.Until(() => standing.All(f => a.Seen.Any(s => s.Type == World.SyncLeave && s.Id == f.Uid))), "Events: at the end of the time enemies and event are gone");
        Expect(await a.Until(() => a.Of(308).Any()) && a.Of(308).All(m => !Equals(((LuaTable)m[1]!)["ID"], (long)Hunting)), "Events: another one opens, not the same again");

        // Switched off nothing is left
        Rule(c => c with { Events = c.Events with { Enabled = false } });
        int last = (int)(long)((LuaTable)a.Of(308).Last()[1]!)["ID"]!;
        Expect(await a.Until(() => a.Heard(194, last)), "Events: switched off they end");
        await a.Say(115, 0, $"!map {shut.Map}");
        await a.Arrives();
        for (int i = 0; i < 15; i++) { await a.Stands(); await Task.Delay(100, all); }
        Expect(!a.Of(108).Any() && !a.Of(308).Any(), "Events: switched off the client hears nothing of them");
        stop.Cancel();
        a.Tcp.Dispose();
        b.Tcp.Dispose();
        await serve;
        await game.Closed(TimeSpan.FromSeconds(3));
    }
}
