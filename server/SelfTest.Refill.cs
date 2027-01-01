using System.Buffers.Binary;
using System.Net;
using System.Net.Sockets;

namespace CloudriseReborn;

/// <summary>Somebody leaves a group in a running dungeon: what becomes of the others, and who takes the free place.</summary>
static partial class SelfTest
{
    static async Task<bool> RefillPart()
    {
        var dir = Path.Combine(Path.GetTempPath(), "cloudrise-selftest-" + Guid.NewGuid().ToString("N"));
        using var stop = new CancellationTokenSource(TimeSpan.FromMinutes(5));
        try
        {
            Directory.CreateDirectory(dir);
            Expect(Dungeons.Searches.Where(q => q.Refills).ToArray() is { Length: > 20 } some && some.All(q => !q.Mixed && !Dungeons.IsRaid(q.Map) && Dungeons.QueueFor(q.Map, q.Difficulty) == q)
                && Dungeons.Searches.Where(q => !q.Refills).All(q => q.Mixed || Dungeons.IsRaid(q.Map)), "Refill: the client has it for every small dungeon with a search, not for raids and not for the search by chance");
            await Refilling(dir, new Accounts(dir), stop.Token);
            Console.WriteLine("Teil Nachrücken bestanden");
            return true;
        }
        catch (Exception e) { Console.WriteLine("Teil Nachrücken FEHLGESCHLAGEN: " + e); return false; }
        finally { stop.Cancel(); if (Directory.Exists(dir)) try { Directory.Delete(dir, true); } catch (IOException) { } }
    }

    static async Task Refilling(string dir, Accounts accounts, CancellationToken all)
    {
        const int Map = 1042, Difficulty = 2;
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(all);
        var game = new Game(dir, accounts);
        var listener = new TcpListener(IPAddress.Loopback, 0);
        var serve = Program.Serve(listener, game, stop.Token);
        _ = game.RunWorld(stop.Token);
        var at = (IPEndPoint)listener.LocalEndpoint;
        long search = Dungeons.QueueFor(Map, Difficulty)!.Id;
        var stops = Dungeons.StopsOf(Map, Difficulty);
        var fight = game.FightForTest;
        Game.CastScale = 0.1;
        Game.LeaveAfter = 1;
        Finder.Test = (4, 60_000);
        Finder.KeepsFor = 600_000;

        static Task Say(Peer p, params object?[] m) => p.Send(0xFF, Pickle.Pack(m));
        static async Task<object?[]> Get(Peer p, long id, Func<object?[], bool>? which = null) { while (true) if (await p.Next() is var f && p.LastType == 0 && Pickle.Unpack(f) is var m && Equals(m[0], id) && which?.Invoke(m) != false) return m; }
        static async Task<(List<object?[]> Said, List<(int Type, long Id)> Frames)> Until(Peer p)
        {
            var said = new List<object?[]>();
            var frames = new List<(int, long)>();
            await p.Send(World.ClientTimeSync, new byte[13]);
            while (true)
            {
                var f = await p.Next();
                if (p.LastType == World.TimeSync) return (said, frames);
                if (p.LastType == 0) said.Add(Pickle.Unpack(f));
                else if (f.Length >= 8) frames.Add((p.LastType, BinaryPrimitives.ReadInt64LittleEndian(f)));
            }
        }
        static async Task<List<object?[]>> Do(Peer p, params object?[] m) { await Say(p, m); return (await Until(p)).Said; }
        static bool Hears(List<object?[]> said, string part) => said.Any(m => m is [378L, _, _, string s, ..] && s.Contains(part, StringComparison.Ordinal));
        static async Task<(long Copy, long Map, LuaTable At, List<object?[]> Said, List<(int Type, long Id)> Frames)> Arrive(Peer p)
        {
            var m = await Get(p, 772);
            await p.Send(World.ClientEnter, new byte[21]);
            var (said, frames) = await Until(p);
            return ((long)((LuaTable)m[2]!)["scene_uid"]!, (long)((LuaTable)m[2]!)["scene_tid"]!, (LuaTable)m[3]!, said, frames);
        }
        async Task<(Peer P, TcpClient Tcp, long Pid)> Join(string name, bool admin = false, long pid = 0)
        {
            accounts.SetPassword(name, "ein gutes Wort", admin);
            var (p, tcp, _) = await Enter(at, accounts.Issue(accounts.Find(name)!, IPAddress.Loopback), name, all);
            if (pid == 0)
            {
                await Say(p, 304, new LuaTable().Set("prop_base_name", name).Set("prop_base_vocation", 1).Set("prop_base_skeleton", 1));
                pid = (long)((LuaTable)(await Get(p, 628))[1]!)["pid"]!;
            }
            await Say(p, 10, pid);
            return (p, tcp, pid);
        }
        static object?[] Button(string function, params object?[] values) => [467, "scripts/system_modules/system_utilities/dungeon_enter.lua", function, .. values];
        static LuaTable Spot(float[] s, double aside = 0) => new LuaTable().Set("x", (double)s[0] + aside).Set("y", (double)s[1]).Set("z", (double)s[2]);
        static bool IsAt(LuaTable here, Place there) => Math.Abs(Convert.ToDouble(here.Array[0]) - there.X) < 1 && Math.Abs(Convert.ToDouble(here.Array[1]) - there.Y) < 1;
        static long[] Boxes(List<(int Type, long Id)> frames) => [.. frames.Where(f => f.Type == World.SyncEnter && f.Id is > 4_500_000 and < 5_000_000).Select(f => f.Id)];
        // Alone into the queue. Drop-in is the tick of the client's entrance window, then tank, damage, healing
        async Task Queue(Peer p, bool dropIn, bool tank, bool damage, bool healer) { await Say(p, 528, search, true, dropIn, tank, damage, healer); await Get(p, 540); }
        async Task Accept(Peer p) { var offer = await Get(p, 514); await Say(p, 430, search, offer[2], 3); }
        static object? Kind(object?[] detail) => ((LuaTable)detail[1]!)["type"];

        var (a, tcpA, pidA) = await Join("Erste", true);
        var (b, tcpB, pidB) = await Join("Zweiter");
        var (c, tcpC, pidC) = await Join("Dritte");
        var (d, tcpD, pidD) = await Join("Vierter");
        var (e, tcpE, pidE) = await Join("Letzte");
        var (f, tcpF, pidF) = await Join("Sechster");
        using var closingA = tcpA; using var closingB = tcpB; using var closingD = tcpD; using var closingE = tcpE; using var closingF = tcpF;
        foreach (var p in new[] { a, b, c, d, e, f }) await Arrive(p);
        foreach (var name in new[] { "Erste", "Zweiter", "Dritte", "Vierter", "Letzte", "Sechster" }) await Do(a, 115, 0, $"!level 73 {name}");
        // All of them wait in front of the entrance, so that they come back there
        await Say(a, 115, 0, $"!dungeon {Map}");
        long outside = (await Arrive(a)).Map;
        foreach (var (p, name) in new[] { (b, "Zweiter"), (c, "Dritte"), (d, "Vierter"), (e, "Letzte"), (f, "Sechster") }) { await Say(a, 115, 0, $"!summon {name}"); await Arrive(p); }
        object?[] Go() => Button("PlayerEnterDungens", Map, Difficulty, Quests.On(Dungeons.All[Map].Door!.Map).First(n => Dungeons.Behind(n.Uid) == Map).Uid);

        // A full group of the finder
        Expect(Hears(await Do(a, Button("ReplenishPlayer")), "only be looked for in a dungeon"), "Refill: not outside of a dungeon");
        await Queue(a, true, true, false, false);
        await Queue(b, true, false, false, true);
        await Queue(c, true, false, true, false);
        await Queue(d, true, false, true, false);
        foreach (var p in new[] { a, b, c, d }) await Accept(p);
        var inside = new[] { await Arrive(a), await Arrive(b), await Arrive(c), await Arrive(d) };
        int copy = (int)inside[0].Copy;
        Expect(inside.All(i => i.Copy == copy && i.Map == Map), "Refill: four found players in one copy");
        // The dungeon opens with a scene. Nobody sees a chest while it plays, so all of them end it first.
        foreach (var (p, i) in new[] { a, b, c, d }.Select((p, i) => (p, i)))
        {
            if (!inside[i].Said.Any(m => m[0] is (long)World.CutsceneStart)) await Get(p, World.CutsceneStart);
            await Say(p, World.CutsceneEnded, true);
        }
        Expect(Hears(await Do(a, Button("ReplenishPlayer")), "group is complete") && Hears(await Do(c, Button("ReplenishPlayer")), "Only the leader"), "Refill: refused while nobody is missing, and for everybody but the leader");

        // The first boss falls to these four, the healer takes the reward and goes
        fight.Finish(copy, x => x.Npc.Tid == stops[0].Bosses[0].Tid, pidA, pidB, pidC, pidD);
        long box = Boxes((await Until(b)).Frames).Single();
        long Claims(long pid) => Ask(dir, $"SELECT count(*) FROM character_dungeon_loot WHERE character_id = {pid} AND map = {Map} AND difficulty = {Difficulty}");
        // False if the chest says that its reward has been taken before
        async Task<bool> Open(Peer p, long pid, Quests.Npc chest)
        {
            var go = game.GoForTest(game.PlayerForTest(pid)!, game.PlaceForTest(pid)! with { X = chest.X, Y = chest.Y, Z = chest.Z }, all); // too far to walk in one step
            await Arrive(p);
            await go;
            await Say(p, 11, chest.Uid);
            bool given = true;
            while (true)
            {
                var heard = await p.Next();
                if (p.LastType != 0) continue;
                var m = Pickle.Unpack(heard);
                given &= !Hears([m], "already claimed");
                if (m[0] is 544L) return given;
            }
        }
        bool taken = await Open(b, pidB, game.ChestsForTest(copy).Single(n => n.Uid == box));
        long claimed = Claims(pidB);
        Expect(taken, "Refill: the healer has opened the chest");
        await Say(b, 131);
        Expect(Kind(await Get(a, 580)) is 1L, "Refill: the leader's client hears that this is a group of the finder, so its button appears");
        Expect((await Until(c)).Said.All(m => m[0] is not 580L || Kind(m) is 0L), "Refill: the others keep an ordinary group");
        Expect((await Arrive(b)).Map == outside, "Refill: who has left the group is brought out");

        // Who may take the place
        await Queue(e, false, false, true, true); // does not want to join a group that has begun
        await Queue(f, true, false, true, false); // does not heal
        Expect(Hears(await Do(a, Button("ReplenishPlayer")), "Looking for new members") && Hears(await Do(a, Button("ReplenishPlayer")), "already running"), "Refill: the search runs, once");
        await Task.Delay(2500, all); // the finder looks once a second
        Expect((await Until(e)).Said.Concat((await Until(f)).Said).All(m => m[0] is not 514L), "Refill: nobody who did not want to, and nobody for the place of the healer who does not heal");
        await Say(e, 348, search);
        await Get(e, 2);

        // Nobody is called while a boss fights
        fight.Finish(copy, x => stops[1..^1].Any(s => s.Bosses.Any(b => b.Tid == x.Npc.Tid)), pidA, pidC, pidD);
        var second = stops[^1].Bosses[0];
        foreach (long pid in new[] { pidA, pidB, pidC, pidD, pidE, pidF }) fight.Keep(pid, true); // the bosses strike back
        await Say(a, 97, Spot(second.Place, 200));
        await Until(a);
        void Strike() => fight.EngageForTest(copy, second.Tid, pidA);
        Strike();
        await Queue(e, true, false, true, true);
        for (int i = 0; i < 25; i++) { Strike(); await Task.Delay(100, all); }
        Expect((await Until(e)).Said.All(m => m[0] is not 514L), "Refill: nobody is called while a boss fights");
        fight.LetGoForTest(copy);
        var call = await Get(e, 514);
        Expect(((LuaTable)call[3]!)["match_info"] is "N" && ((LuaTable)((LuaTable)call[5]!)["team1"]!).Hash.Count == 1, "Refill: then the one who heals is asked, for that role");
        Expect((await Until(f)).Said.All(m => m[0] is not 514L), "Refill: and nobody else");
        await Say(e, 430, search, call[2], 3);
        var late = await Arrive(e);
        Expect(late.Copy == copy, "Refill: into the same copy");
        Expect(game.PlayerForTest(pidE)!.Team == game.PlayerForTest(pidA)!.Team && Kind(await Get(a, 580)) is 0L, "Refill: in the same group, which is complete and an ordinary one again");
        Expect(Boxes(late.Frames).Length == 0 && (await Until(a)).Said.All(m => m[0] is not 514L), "Refill: no chest of the boss that fell before");

        // What falls from now on is for the new one too
        fight.Finish(copy, x => x.Npc.Tid == second.Tid, pidA, pidC, pidD, pidE);
        // The scene after the boss that fell before may just begin for the new one too. It sees the chest once that is over.
        var heard = late.Said;
        long[] boxes = [];
        for (int i = 0; i < 200 && boxes.Length == 0; i++)
        {
            if (i > 0) await Task.Delay(100, all);
            if (heard.Any(m => m[0] is (long)World.CutsceneStart)) await Say(e, World.CutsceneEnded, true);
            (heard, var frames) = await Until(e);
            boxes = Boxes(frames);
        }
        Expect(boxes.Length == 1 && Claims(pidE) == 0, "Refill: the last boss leaves a chest for the new one");

        // Who has left begins again alone: what was taken is not given twice
        await Say(a, 115, 0, "!leave"); await Arrive(a);
        await Say(a, 115, 0, "!summon Zweiter"); await Arrive(b);
        Rule(x => x with { Dungeons = x.Dungeons with { FullGroups = false } });
        await Say(b, Go());
        var alone = await Arrive(b);
        Expect(alone.Copy != copy, "Refill: who has left gets a copy of its own");
        fight.Finish((int)alone.Copy, x => x.Npc.Tid == stops[0].Bosses[0].Tid, pidB);
        var again = game.ChestsForTest((int)alone.Copy);
        Expect(again.Length == 1 && !await Open(b, pidB, again[0]) && Claims(pidB) == claimed, "Refill: and no second reward for the boss it was paid for");

        // A lost connection: back through the entrance, or by the same search again
        await Say(a, Go());
        Expect((await Arrive(a)).Copy == copy, "Refill: the leader comes back through the entrance");
        await Until(a);
        await Closes(game, tcpC);
        Expect(!(await Until(a)).Said.Any(m => m[0] is 580L && Kind(m) is 1L), "Refill: a lost connection is no free place");
        Expect(Hears(await Do(a, Button("ReplenishPlayer")), "group is complete"), "Refill: and nobody is looked for");
        (c, tcpC, _) = await Join("Dritte", pid: pidC);
        using var closingC = tcpC;
        Expect((await Arrive(c)).Map == outside, "Refill: after a lost connection one stands outside");
        await Say(c, 528, search, true, true, false, true, false);
        Expect((await Arrive(c)).Copy == copy, "Refill: the same search leads back to the own group");
        await Say(c, 115, 0, "!leave"); await Arrive(c);
        await Say(c, Go());
        Expect((await Arrive(c)).Copy == copy, "Refill: so does the entrance");

        // Put out by the leader. Only ordinary enemies are missing by now, and whoever takes this place has beaten no boss
        await Until(a);
        await Say(a, 420, pidE);
        await Get(a, 580, m => Kind(m) is 1L);
        Expect((await Arrive(e)).Map == outside, "Refill: who was put out is brought out");
        await Say(a, Button("ReplenishPlayer"));
        await Task.Delay(2500, all); // f still waits and does not heal
        Expect((await Until(f)).Said.All(m => m[0] is not 514L), "Refill: the place of the healer is kept for a while");
        Finder.KeepsFor = 0;
        await Accept(f);
        Expect((await Arrive(f)).Copy == copy, "Refill: then it goes to anybody");
        fight.Finish(copy, x => !x.Npc.Boss, pidA, pidC, pidD);
        Expect(game.ChestsForTest(copy).Length > 0 && Boxes((await Until(f)).Frames).Length == 0 && !await Comes(() => game.PlayerForTest(pidF)!.Cleared is not null, 300), "Refill: whoever did nothing gets nothing at the end");
        fight.Finish(copy, x => x.Npc.Boss, pidA, pidC, pidD); // the secret one
        await Until(a);
        await Say(f, 131);
        await Get(a, 739);
        Expect(Hears(await Do(a, Button("ReplenishPlayer")), "nothing left to do"), "Refill: not for a dungeon that is done");

        // Nobody is left but one: the dungeon goes along, and somebody who is invited comes into it
        await Say(c, 131);
        await Say(d, 131);
        await Get(a, 759);
        foreach (var p in new[] { c, d, f }) Expect((await Arrive(p)).Map == outside, "Refill: who leaves the group goes");
        Expect(!(await Until(a)).Said.Any(m => m[0] is 772L) && game.PlaceForTest(pidA)!.Scene == copy, "Refill: the last one of a group keeps the dungeon");
        Rule(x => x with { Dungeons = x.Dungeons with { FullGroups = true } }); // two are too few to begin, not to go on
        await Say(a, 195, pidD);
        var asks = (LuaTable)((LuaTable)(await Get(d, 656))[1]!).Array[0]!;
        await Say(d, 24, asks["msg_id"], 0);
        await Get(a, 572);
        await Say(d, Go());
        Expect((await Arrive(d)).Copy == copy, "Refill: somebody who is invited comes into it");
        Expect((await Until(a)).Said.All(m => m[0] is not 378L || m[3] is not string s || !s.Contains("another group")), "Refill: and nobody is warned");

        // Whoever accepts when a fight has just begun does not land in it. Usually one comes in beside the last boss that fell, which can be the place of the next one.
        // Then it is the start, and where the first boss fights right there the new one waits for the end
        async Task Amid(int map, bool atStart, Peer leaving, Peer coming, long comer)
        {
            foreach (var p in new[] { a, d }) { await Say(p, 115, 0, "!leave"); await Arrive(p); }
            await Say(a, 9);
            await Get(d, 759);
            search = Dungeons.QueueFor(map, Difficulty)!.Id;
            foreach (var p in new[] { a, d, leaving }) await Queue(p, true, false, true, false);
            foreach (var p in new[] { a, d, leaving }) await Accept(p);
            copy = (int)(await Arrive(a)).Copy;
            await Arrive(d); await Arrive(leaving);
            var order = Dungeons.StopsOf(map, Difficulty);
            var boss = atStart ? order[0].Bosses[0] : order[^1].Bosses[0];
            if (!atStart) fight.Finish(copy, x => order[..^1].Any(s => s.Bosses.Any(b => b.Tid == x.Npc.Tid)), pidA, pidD);
            await Say(a, 97, Spot(boss.Place, 200));
            await Say(leaving, 131);
            await Arrive(leaving);
            await Get(a, 580, m => Kind(m) is 1L);
            await Say(a, Button("ReplenishPlayer"));
            await Queue(coming, true, false, true, false);
            var chance = await Get(coming, 514);
            fight.EngageForTest(copy, boss.Tid, pidA);
            var usual = Dungeons.Return(map, Difficulty, t => atStart || t == boss.Tid) with { Copy = game.PlaceForTest(pidA)!.Copy };
            Expect(fight.IsInBattle(usual), $"Refill: on map {map} one usually comes in where a boss fights now");
            await Say(coming, 430, search, chance[2], 3);
            if (atStart)
            {
                await Get(coming, 378, m => m[3] is string s && s.Contains("A boss fights at the entrance", StringComparison.Ordinal));
                fight.EngageForTest(copy, boss.Tid, pidA);
                await Task.Delay(1200, all);
                Expect((await Until(coming)).Said.All(m => m[0] is not 772L) && game.PlayerForTest(comer)!.Team == game.PlayerForTest(pidA)!.Team, "Refill: the new one waits outside, as a member already");
                fight.LetGoForTest(copy);
                Expect((await Arrive(coming)).Copy == copy, "Refill: and comes in after the fight");
                return;
            }
            var came = await Arrive(coming);
            Expect(fight.IsBattle(copy) && came.Copy == copy && IsAt(came.At, Dungeons.Arrival(map, 0)) && !fight.IsInBattle(game.PlaceForTest(comer)!), "Refill: the new one comes in at the start and not into the fight");
        }
        Finder.Test = (3, 60_000);
        await Amid(2525, true, c, e, pidE);
        await Say(e, 115, 0, "!leave"); await Arrive(e);
        await Say(e, 131); await Get(e, 739);
        await Amid(1064, false, c, f, pidF);

        stop.Cancel();
        await serve;
        await game.Closed(TimeSpan.FromSeconds(3));
    }
}
