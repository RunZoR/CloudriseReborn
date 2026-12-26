using System.Buffers.Binary;
using System.Net;
using System.Net.Sockets;

namespace CloudriseReborn;

/// <summary>Two groups in the same dungeon at the same time, and every way out of it. With a server of its own.</summary>
static partial class SelfTest
{
    static async Task<bool> DungeonPart()
    {
        var dir = Path.Combine(Path.GetTempPath(), "cloudrise-selftest-" + Guid.NewGuid().ToString("N"));
        using var stop = new CancellationTokenSource(TimeSpan.FromSeconds(90));
        try
        {
            Directory.CreateDirectory(dir);
            Copies();
            var accounts = new Accounts(dir);
            await Exploring(dir, accounts, stop.Token);
            Console.WriteLine("Teil Dungeons bestanden");
            return true;
        }
        catch (Exception e) { Console.WriteLine("Teil Dungeons FEHLGESCHLAGEN: " + e); return false; }
        finally { stop.Cancel(); if (Directory.Exists(dir)) try { Directory.Delete(dir, true); } catch (IOException) { } }
    }

    static void Copies()
    {
        var all = new Instances();
        int filled = 0;
        var entry = new Place(7, 1, 2, 3, 4);
        var a = all.Open("group:1", entry, 1, 2, _ => filled++)!;
        var b = all.Open("house:9", entry, 0, 2, _ => filled++)!;
        Expect(a != b && a.Uid != b.Uid && a.Uid > Instances.FirstUid && filled == 2, "Kopien: jeder Besitzer bekommt eine eigene");
        Expect(all.Open("group:1", entry, 1, 2, _ => filled++) == a && filled == 2 && all.Open("group:2", entry, 1, 2, _ => filled++) is null, "Kopien: dieselbe beim zweiten Mal, und nie mehr als erlaubt");
        Expect(entry.Scene == 7 && (entry with { Copy = a }).Scene == a.Uid && (entry with { Copy = a }).Save().Array.Count == 5, "Kopien: ein Ort weiß, auf welcher er liegt, gespeichert wird das nicht");
        Expect(all.Sweep(new HashSet<int> { a.Uid }, 0).Single() == b && b.Closed && all.Count == 1 && all.Find(7, "house:9") is null && all.Sweep(new HashSet<int>(), 60_000).Count == 0, "Kopien: nur leere verschwinden, nach ihrer Zeit");

        Expect(Dungeons.All.Count > 20 && Dungeons.All.All(d => d.Value.Modes.Count > 0 && d.Value.Modes.Keys.All(m => Dungeons.Enemies(d.Key, m).Any())), $"{Dungeons.All.Count} Dungeons, jede Schwierigkeit hat Gegner");
        Expect(Dungeons.All.Where(d => d.Value.Door is not null).All(d => Quests.On(d.Value.Door!.Map).Count(n => Dungeons.Behind(n.Uid) == d.Key) == 1)
            && Dungeons.All.Keys.All(m => Quests.On(m).Any(n => Dungeons.IsExit(m, n.Uid)) && Enumerable.Range(0, Dungeons.All[m].Stops.Length).All(i => Quests.On(m).Any(n => Dungeons.StopOf(m, n.Uid) == i))),
            "Dungeons: Eingänge, Portale und Ausgänge stehen auf ihren Karten");
        Expect(Dungeons.Portals.Select(p => p.Npc.Uid).Distinct().Count() == Dungeons.Portals.Count(), "Dungeons: jedes Portal hat eine eigene Nummer");
    }

    static async Task Exploring(string dir, Accounts accounts, CancellationToken all)
    {
        const int Cave = 1028;
        Game.LeaveAfter = 3;
        var door = Dungeons.All[Cave].Door!;
        long doorUid = Quests.On(door.Map).First(n => Dungeons.Behind(n.Uid) == Cave).Uid;
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(all);
        var game = new Game(dir, accounts);
        var listener = new TcpListener(IPAddress.Loopback, 0);
        var serve = Program.Serve(listener, game, stop.Token);
        _ = game.RunWorld(stop.Token);
        var at = (IPEndPoint)listener.LocalEndpoint;

        static Task Say(Peer p, params object?[] m) => p.Send(0xFF, Pickle.Pack(m));
        static async Task<object?[]> Get(Peer p, long id) { while (true) if (await p.Next() is var f && p.LastType == 0 && Pickle.Unpack(f) is var m && Equals(m[0], id)) return m; }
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
        async Task<(List<object?[]> Said, List<(int Type, long Id)> Frames)> Do(Peer p, params object?[] m) { await Say(p, m); return await Until(p); }
        static bool Hears(List<object?[]> said, string part) => said.Any(m => m[0] is 378L && m[3] is string s && s.Contains(part, StringComparison.Ordinal));
        static bool Loads(List<object?[]> said) => said.Any(m => m[0] is 772L);
        // The map is loaded: its number, the number of the copy and what the player meets there
        async Task<(long Copy, long Map, long Difficulty, long Kind, LuaTable At, List<object?[]> Said, List<(int Type, long Id)> Frames)> Arrive(Peer p)
        {
            var m = await Get(p, 772);
            await p.Send(World.ClientEnter, new byte[21]);
            var (said, frames) = await Until(p);
            var t = (LuaTable)m[2]!;
            return ((long)t["scene_uid"]!, (long)t["scene_tid"]!, (long)t["scene_lv"]!, (long)t["scene_type"]!, (LuaTable)m[3]!, said, frames);
        }
        async Task<(Peer P, TcpClient Tcp, long Pid)> Join(string name, IPEndPoint to, bool admin = false, long pid = 0)
        {
            accounts.SetPassword(name, "ein gutes Wort", admin);
            var (p, tcp, _) = await Enter(to, accounts.Issue(accounts.Find(name)!, IPAddress.Loopback), name, all);
            if (pid == 0)
            {
                await Say(p, 304, new LuaTable().Set("prop_base_name", name).Set("prop_base_vocation", 1).Set("prop_base_skeleton", 1));
                pid = (long)((LuaTable)(await Get(p, 628))[1]!)["pid"]!;
            }
            await Say(p, 10, pid);
            return (p, tcp, pid);
        }
        static object?[] Button(string function, params object?[] values) => [467, "scripts/system_modules/system_utilities/dungeon_enter.lua", function, .. values];
        object?[] Go(long difficulty) => Button("PlayerEnterDungens", Cave, difficulty, doorUid);
        async Task Team(Peer x, Peer y, long whom)
        {
            await Say(x, 195, whom);
            var box = (LuaTable)((LuaTable)(await Get(y, 656))[1]!).Array[0]!;
            await Say(y, 24, box["msg_id"], 0);
            await Get(x, 572);
            await Get(y, 572);
        }
        async Task<bool> SavedOutside(long pid)
        {
            for (int i = 0; i < 60; i++) { if (Ask(dir, $"SELECT map FROM characters WHERE id = {pid}") == door.Map) return true; await Task.Delay(50, all); }
            return false;
        }
        static HashSet<long> Enemies(List<(int Type, long Id)> frames) => [.. frames.Where(f => f.Type == World.SyncEnter && f.Id > 6_000_000).Select(f => f.Id)];

        var (a, tcpA, pidA) = await Join("Erste", at, true);
        var (b, tcpB, pidB) = await Join("Zweiter", at);
        var (c, tcpC, pidC) = await Join("Dritte", at);
        var (d, tcpD, pidD) = await Join("Vierter", at);
        using var closingA = tcpA; using var closingB = tcpB; using var closingC = tcpC; using var closingD = tcpD;
        foreach (var p in new[] { a, b, c, d }) await Arrive(p);

        // To the entrance
        await Say(a, 115, 0, $"!dungeon {Cave}");
        Expect((await Arrive(a)).Map == door.Map, "Dungeon: Befehl führt zum Eingang");
        foreach (var (p, name) in new[] { (b, "Zweiter"), (c, "Dritte"), (d, "Vierter") }) { await Say(a, 115, 0, $"!summon {name}"); await Arrive(p); }
        Expect((await Do(c, 11, doorUid)).Said.Any(m => m is [714L, "EntranceToDungeonsNew", "CrashDungeonsDoor", (long)Cave, long opened] && opened == doorUid), "Dungeon: der Eingang öffnet das Fenster des Clients");
        var refused = await Do(c, Go(1));
        Expect(!Loads(refused.Said) && Hears(refused.Said, "needs level 13"), "Dungeon: Stufe zu niedrig");
        foreach (var name in new[] { "Erste", "Zweiter", "Dritte", "Vierter" }) await Do(a, 115, 0, $"!level 40 {name}");
        refused = await Do(c, Go(2));
        Expect(!Loads(refused.Said) && Hears(refused.Said, "at least 5"), "Dungeon: Gruppe zu klein für die höhere Schwierigkeit");
        foreach (object?[] bad in (object?[][])[Go(4), Go(-1), Button("PlayerEnterDungens"), Button("PlayerEnterDungens", "x", 1, doorUid), Button("PlayerEnterDungens", 1002, 1, doorUid), Button("PlayerEnterDungens", Cave, 1, 1),
            Button("PlayerEnterDungens", 1L << 40, 1, doorUid), Button("PlayerResetDungens"), Button("PlayerResetDungens", "x"), Button("PlayerResetDungens", -1)]) await Say(c, bad);
        Expect(!Loads((await Until(c)).Said), "Dungeon: falsche Angaben bewirken nichts");

        // Two groups at the same time
        await Team(a, b, pidB);
        await Team(c, d, pidD);
        await Task.WhenAll(Say(a, Go(1)), Say(b, Go(1)), Say(c, Go(1)), Say(d, Go(1)));
        var ia = await Arrive(a); var ib = await Arrive(b); var ic = await Arrive(c); var id = await Arrive(d);
        Expect(ia is { Map: Cave, Difficulty: 1, Kind: 1 } && ia.Copy == ib.Copy && ic.Copy == id.Copy && ia.Copy != ic.Copy && ia.Copy > Instances.FirstUid, "Dungeon: jede Gruppe hat ihre eigene Kopie der Karte");
        bool Meets((long, long, long, long, LuaTable, List<object?[]>, List<(int Type, long Id)> Frames) i, long pid) => i.Frames.Contains((World.SyncEnter, pid));
        var later = await Until(a); var laterC = await Until(c);
        Expect((Meets(ib, pidA) || later.Frames.Contains((World.SyncEnter, pidB))) && !Meets(ia, pidC) && !Meets(ia, pidD) && !Meets(ib, pidC) && !Meets(ib, pidD) && !Meets(ic, pidA) && !Meets(ic, pidB) && !Meets(id, pidA) && !Meets(id, pidB)
            && !later.Frames.Any(f => f.Id == pidC || f.Id == pidD) && !laterC.Frames.Any(f => f.Id == pidA || f.Id == pidB), "Dungeon: man sieht die eigene Gruppe und nicht die andere");
        var mine = Enemies(ia.Frames); var theirs = Enemies(ic.Frames);
        Expect(mine.Count >= 5 && mine.SetEquals(Enemies(ib.Frames)) && theirs.Count == mine.Count && !theirs.Overlaps(mine), $"Dungeon: jede Kopie hat ihre eigenen {mine.Count} Gegner");
        Task Step(Peer p, LuaTable from, double x) => Say(p, 97, new LuaTable().Set("x", Convert.ToDouble(from.Array[0]) + x).Set("y", from.Array[1]).Set("z", from.Array[2]));
        for (int i = 1; i < 6; i++) { await Step(c, ic.At, i * 20); await Task.Delay(110, all); }
        await Say(c, 115, 0, "hier drüben");
        await Say(c, 115, 4, "ganze Karte");
        await Say(c, 115, 3, "im Dungeon");
        var heardD = await Until(d); await Until(c); heardD.Said.AddRange((await Until(d)).Said);
        later = await Until(a);
        Expect(new[] { "hier drüben", "ganze Karte", "im Dungeon" }.All(t => Hears(heardD.Said, t) && !Hears(later.Said, t)) && later.Frames.All(f => f.Id != pidC), "Dungeon: Bewegung und Chat bleiben in der eigenen Kopie");

        // The first boss, for one group only
        long gate = Quests.On(Cave).First(n => Dungeons.StopOf(Cave, n.Uid) == 0).Uid;
        var shut = await Do(a, 11, gate);
        Expect(!Loads(shut.Said) && Hears(shut.Said, "The portal opens"), "Dungeon: das Portal ist zu, solange der Boss lebt");
        await Say(a, 115, 0, "!level 73");
        var boss = Dungeons.All[Cave].Stops[0].Bosses[0].Place;
        var cast = new byte[233];
        BinaryPrimitives.WriteInt32LittleEndian(cast.AsSpan(165), 1032011);
        bool open = false;
        for (int i = 0; i < 80 && !open; i++)
        {
            await Say(a, 97, new LuaTable().Set("x", (double)boss[0] - 150).Set("y", (double)boss[1]).Set("z", (double)boss[2]));
            var turn = new byte[27];
            await a.Send(8, turn); // looks along x
            await a.Send(9, cast);
            await Task.Delay(120, all);
            if (i % 5 != 4) continue;
            await Say(a, 11, gate);
            open = Loads((await Until(a)).Said);
        }
        Expect(open, "Dungeon: nach dem Sieg führt das Portal weiter");
        await a.Send(World.ClientEnter, new byte[21]);
        var left = Enemies((await Until(a)).Frames);
        Expect(left.Count == mine.Count - 1 && left.IsSubsetOf(mine), "Dungeon: der besiegte Boss bleibt weg");
        await Say(d, 115, 0, "!leave");
        Expect((await Arrive(d)) is var outD && outD.Map == door.Map && outD.Copy == door.Map && outD.Kind == 0, "Dungeon: !leave führt vor den Eingang");
        Expect(Hears((await Do(d, 115, 0, "!leave")).Said, "not in a dungeon"), "Dungeon: !leave draußen bewirkt nichts");
        await Say(d, Go(1));
        id = await Arrive(d);
        Expect(id.Copy == ic.Copy && Enemies(id.Frames).SetEquals(theirs), "Dungeon: in der anderen Gruppe lebt der Boss noch, zurück geht es in dieselbe Kopie");

        // Falling
        await Say(c, 352);
        await Get(c, 714);
        await Say(c, 467, "scripts/common/player.lua", "OnPlayerClickReviveButton", new LuaTable().Set("nReviveType", 3));
        var risen = await Arrive(c);
        Expect(risen.Copy == ic.Copy && Equals(risen.At.Array[0], ic.At.Array[0]), "Dungeon: nach dem Tod am Anfang derselben Kopie");
        await Say(c, 352);
        await Get(c, 714);
        await Say(c, 467, "scripts/common/player.lua", "OnPlayerClickReviveButton", new LuaTable().Set("nReviveType", 5));
        Expect((await Arrive(c)).Copy == door.Map, "Dungeon: nach dem Tod hinaus");
        await Say(c, 352);
        await Get(c, 714);
        await Say(c, 467, "scripts/common/player.lua", "OnPlayerClickReviveButton", new LuaTable().Set("nReviveType", 5));
        Expect(!Loads((await Until(c)).Said), "Dungeon: draußen gibt es diesen Knopf nicht");
        await Say(c, 467, "scripts/common/player.lua", "OnPlayerClickReviveButton", new LuaTable().Set("nReviveType", 1));

        // Reset
        Expect(Hears((await Do(d, Button("PlayerResetDungens", Cave, "x"))).Said, "Only the leader"), "Dungeon: nur die Leitung setzt zurück");
        Expect(Hears((await Do(c, Button("PlayerResetDungens", Cave, "x"))).Said, "has to leave"), "Dungeon: nicht zurücksetzen, solange jemand darin ist");
        await Say(d, 262, Travel.Maps[2].Station);
        Expect((await Arrive(d)).Map == 2, "Dungeon: auch die Reisepunkte der Karte führen hinaus");
        Expect(Hears((await Do(c, Button("PlayerResetDungens", Cave, "x"))).Said, "has been reset"), "Dungeon: zurückgesetzt");
        await Say(a, 115, 0, "!summon Dritte"); // an administrator may bring somebody in
        Expect((await Arrive(c)).Copy == ia.Copy && (await Until(a)).Frames.Contains((World.SyncEnter, pidC)), "Dungeon: ein Verwalter holt jemanden in seine Kopie");
        await Task.Delay(1500, all);
        Expect(!Hears((await Until(c)).Said, "another group"), "Dungeon: wer geholt wurde, darf bleiben");
        await Say(c, 115, 0, "!leave");
        await Arrive(c);
        await Do(a, 115, 0, "!where Dritte");

        // Logging out, a lost connection, leaving the group
        await b.Send(World.ClientLeave, []);
        await Get(b, 330);
        Expect(await SavedOutside(pidB), "Dungeon: beim Abmelden wird der Platz vor dem Eingang gespeichert");
        await Say(b, 10, pidB);
        Expect((await Arrive(b)).Copy == door.Map, "Dungeon: nach dem Anmelden draußen");
        await Say(b, Go(1));
        Expect((await Arrive(b)).Copy == ia.Copy, "Dungeon: und wieder hinein zur Gruppe");
        tcpB.Close();
        await Task.Delay(300, all);
        Expect(await SavedOutside(pidB), "Dungeon: verlorene Verbindung, gespeichert ist der Platz draußen");
        (b, tcpB, _) = await Join("Zweiter", at, pid: pidB);
        using var closingAgain = tcpB;
        Expect((await Arrive(b)).Copy == door.Map, "Dungeon: nach verlorener Verbindung draußen");
        await Say(b, Go(1));
        Expect((await Arrive(b)).Copy == ia.Copy, "Dungeon: die Kopie der Gruppe steht noch");
        await Say(b, 131); // leaves the group, which ends with it
        var warned = await Get(b, 378);
        Expect(warned[3] is string w && w.Contains("another group"), "Dungeon: wer die Gruppe verlässt, wird gewarnt");
        Expect((await Arrive(b)).Copy == door.Map && (await Arrive(a)).Copy == door.Map, "Dungeon: und dann hinausgebracht, bei aufgelöster Gruppe alle");

        // Alone first, then with somebody else: the copy goes along
        await Say(b, Go(1));
        var alone = await Arrive(b);
        Expect(alone.Copy != ia.Copy && Enemies(alone.Frames).Count == mine.Count, "Dungeon: ohne Gruppe eine eigene Kopie");
        await Team(a, b, pidB);
        await Say(a, Go(1));
        Expect((await Arrive(a)).Copy == alone.Copy, "Dungeon: wer allein begonnen hat, bekommt seine Gruppe dazu");

        // The server ends while they are inside
        stop.Cancel();
        await serve;
        await game.Closed(TimeSpan.FromSeconds(3));
        Expect(Ask(dir, $"SELECT map FROM characters WHERE id = {pidA}") == door.Map && Ask(dir, $"SELECT map FROM characters WHERE id = {pidB}") == door.Map, "Dungeon: Ende des Servers, alle stehen draußen");
        using var again = CancellationTokenSource.CreateLinkedTokenSource(all);
        var second = new Game(dir, accounts);
        listener = new(IPAddress.Loopback, 0);
        serve = Program.Serve(listener, second, again.Token);
        var (e, tcpE, _) = await Join("Zweiter", (IPEndPoint)listener.LocalEndpoint, pid: pidB);
        using (tcpE) Expect((await Arrive(e)).Copy == door.Map, "Dungeon: nach dem Neustart steht niemand fest");
        again.Cancel();
        await serve;
        await second.Closed(TimeSpan.FromSeconds(3));
    }
}
