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
        using var stop = new CancellationTokenSource();
        try
        {
            Directory.CreateDirectory(dir);
            Copies();
            BossRules();
            var threat = ThreatRules();
            await ChoreographyRules();
            await Encounters();
            await threat;
            var accounts = new Accounts(dir);
            stop.CancelAfter(TimeSpan.FromMinutes(5)); // only what goes over the network can hang
            await Exploring(dir, accounts, stop.Token);
            await Spoiled(Path.Combine(dir, "loot"), accounts, stop.Token);
            await Hidden(Path.Combine(dir, "story"), accounts, stop.Token);
            await Learning(Path.Combine(dir, "learning"), accounts, stop.Token);
            await Gates(Path.Combine(dir, "gates"), accounts, stop.Token);
            await OwnDungeon(Path.Combine(dir, "own"), accounts, stop.Token);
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

        Expect(Dungeons.All.Count > 20 && Dungeons.All.All(d => d.Value.Modes.Count > 0 && d.Value.Modes.Keys.All(m => Dungeons.Enemies(d.Key, m, 0, 0).Any())), $"{Dungeons.All.Count} Dungeons, jede Schwierigkeit hat Gegner");
        var crowded = Dungeons.All.Where(d => d.Value.Stops.Any(s => s.Packs.Length > 0)).ToArray();
        Expect(crowded.Length > 15 && crowded.All(d => d.Value.Ordinary.Length > 0) && Dungeons.All.All(d => d.Value.Modes.All(m =>
        {
            int alone = Dungeons.Enemies(d.Key, m.Key, 0, 5).Count();
            var some = Dungeons.Enemies(d.Key, m.Key, 2, 3).ToArray();
            int stops = d.Value.Stops.Where(s => s.Bosses.Any(b => b.Difficulties.Contains(m.Key))).Sum(s => s.Groups(2).Sum(p => Math.Min(3, p.Length))) + Barriers.Guards(d.Key, m.Key).Length * 3;
            return some.Length == alone + stops && some.TakeLast(stops).All(e => e.Level == m.Value.Level) && some.Select(e => e.Uid).Distinct().Count() == some.Length;
        })), $"Dungeons: gewöhnliche Gegner in {crowded.Length}, so viele wie eingestellt und auf der Stufe der Schwierigkeit");
        var hard = Dungeons.Enemies(crowded[0].Key, crowded[0].Value.Modes.Keys.Last(), 1, 1).ToArray();
        Expect(hard.Any(n => n.Boss) && hard.Any(n => !n.Boss) && hard.All(n => World.EnterNpc(n, 1)[9] == crowded[0].Value.Modes.Keys.Last()) && World.EnterNpc(Quests.On(5)[0])[9] == 0, "Dungeons: der Client erfährt die Schwierigkeit jedes Gegners, in der Welt ist sie 0");
        static bool Within(byte[] frame, Action<Props> what) { var p = new Props(); what(p); return frame.AsSpan().IndexOf(p.ToArray()) >= 0; }
        var palace = Dungeons.Enemies(1028, 3, 1, 1).ToArray();
        var (rider, guard) = (palace.First(n => n.Tid == 5663), palace.First(n => !n.Boss && n.MadeFor > 0));
        bool Tells(Quests.Npc n, Action<Props> what) => World.Plate(n, 5000, 1).Any(f => Within(f, what));
        Expect(new[] { rider, guard }.All(n => Tells(n, p => p.Add(86, 1)) && Tells(n, p => p.Add(317, 50)) && Tells(n, p => { p.Add(304, 5000); p.Add(300, 1.0); }) && Tells(n, p => p.Add(9, n.Level)))
            && Tells(rider, p => p.Add(World.PushProof, true)) && !Tells(guard, p => p.Add(World.PushProof, true)) && Tells(rider, p => p.Add(44, 3)) && !Tells(guard, p => p.Add(44, 3))
            && !Within(World.EnterNpc(rider, 1), p => p.Add(World.PushProof, true)) && !Within(World.EnterNpc(rider, 1), p => p.Add(317, 50)) && Within(World.EnterNpc(rider, 1), p => p.Add(47, new LText(rider.Text("prop_npc_post_title"))))
            && Dungeons.Enemies(1034, 5, 0, 0).First(n => n.Boss) is { Bars: 6, MadeFor: 195 }, "Dungeons: über einem Boss stehen Ausrüstungsstufe, Beiname und Lebensbalken wie auf Aufnahmen des Originals");
        Expect(Dungeons.All.Values.All(d => d.Stops.All(s => s.Packs.All(p => p.Length is >= 3 and <= 5 && p.All(spot => d.Stops.All(o => Way(spot, o.Arrive) > 700 && Way(spot, o.Enter) > 700 && o.Bosses.All(b => Way(spot, b.Place) > 1000)))))),
            "Dungeons: kein gewöhnlicher Gegner steht am Ankunftsort oder beim Boss");
        static double Way(float[] a, float[] b) => Math.Sqrt((a[0] - b[0]) * (a[0] - b[0]) + (a[1] - b[1]) * (a[1] - b[1]) + (a[2] - b[2]) * (a[2] - b[2]));
        Expect(Dungeons.All.Where(d => d.Value.Door is not null).All(d => Quests.On(d.Value.Door!.Map).Count(n => Dungeons.Behind(n.Uid) == d.Key) == 1)
            && Dungeons.All.Keys.All(m => Quests.On(m).Any(n => Dungeons.IsExit(m, n.Uid)) && Dungeons.All[m].Stops is var stops && Enumerable.Range(0, stops.Length).All(i => Quests.On(m).Any(n => Dungeons.StopOf(m, n.Uid) == i) != (i + 1 < stops.Length && stops[i + 1].OnFoot))),
            "Dungeons: Eingänge, Portale und Ausgänge stehen auf ihren Karten");
        // Four raids with two maps each, their portals side by side where the client's travel points and quests say
        foreach (var (normal, other, map) in new[] { (1008, 1007, 2521), (1013, 1017, 6), (1014, 1016, 2526), (1026, 1029, 7) })
        {
            var (one, two) = (Dungeons.All[normal].Door, Dungeons.All[other].Door);
            Expect(one is not null && two is not null && one.Map == map && two.Map == map && Way(one.Place, two.Place) is > 250 and < 900 && one.Template["tid"].GetInt32() != two.Template["tid"].GetInt32()
                && new[] { one, two }.All(d => Math.Abs(Floor.At(map, d.Place[0], d.Place[1], d.Place[2]) - d.Place[2]) < 150), $"Dungeons: raid {normal} and {other} have portals on map {map} ({string.Join(", ", new[] { one, two }.Select(d => d is null ? "none" : $"{d.Place[2]:0} on {Floor.At(map, d.Place[0], d.Place[1], d.Place[2]):0}"))})");
        }
        var doors = Dungeons.All.Where(d => d.Value.Door is not null).Select(d => (Id: d.Key, Door: d.Value.Door!)).ToArray();
        Expect(doors.All(d => d.Door.Template["prop_base_model_id"].GetString()!.StartsWith("portal_", StringComparison.Ordinal)), "Dungeons: every entrance has the portal the client made for it");
        Console.WriteLine("     doors over the ground: " + string.Join(", ", doors.Select(d => $"{d.Id} {d.Door.Place[2] - Floor.At(d.Door.Map, d.Door.Place[0], d.Door.Place[1], d.Door.Place[2]):0}")));
        Expect(Dungeons.All.Where(d => d.Value.Door is null).Select(d => d.Key).SequenceEqual([1064]), "Dungeons: only one entrance is still unknown");
        // Yemo City: a walk to every boss, soldiers of Hezhao on the first two and the changed ones on the last
        var yemo = Dungeons.All[1028].Stops;
        int[][] who = [.. yemo.Select(s => s.Ordinary.Select(k => k["tid"].GetInt32()).ToArray())];
        Expect(yemo.Length == 3 && yemo.All(s => s.Way > 15000 && Way(s.Enter, s.Bosses[0].Place) > 10000 || s.OnFoot && s.Way > 15000) && yemo[2].OnFoot && !yemo[1].OnFoot && yemo[0].Known >= 1
            && who[0].Concat(who[1]).All(t => t is >= 5712 and <= 5717) && who[2].All(t => t is >= 5718 and <= 5720) && yemo.All(s => s.Groups(3).Count() >= 4 && s.Groups(6).Count() >= s.Groups(3).Count()),
            "Yemo: zu jedem Boss führt ein Weg mit eigenen Gegnern");
        // The chests: one for each boss and difficulty, those who fight together share one
        static int Box(int map, int stop, int mode) => Dungeons.ChestAt(Dungeons.All[map].Stops[stop].Chests, mode, map)?.Tid ?? 0;
        Expect(Enumerable.Range(0, 3).Select(i => Box(1001, i, 1)).SequenceEqual([10000167, 10000168, 10000169]) && Dungeons.ChestAt(Dungeons.All[1001].Rewards, 1, 1001)?.Tid == 10000170
            && Box(1028, 0, 3) == 10000273 && Box(1010, 0, 2) == 10000185 && Box(1028, 2, 2) == 10000278 && Box(1001, 2, 3) == 10000178
            && Dungeons.All[1001].Finale(1) is null && Dungeons.All[1001].Finale(3) is { Bosses: [{ Tid: 9010 }] } last && Dungeons.ChestAt(last.Chests, 3, 1001)?.Tid == 10000179, "Kisten: jede gehört ihrem Boss, auch die des geheimen");
        Expect(Dungeons.All.Values.All(d => d.Stops.All(s => Way(s.ChestAt, s.RewardAt) > 100) && (d.Hidden is null || Way(d.Hidden.ChestAt, d.Stops[^1].ChestAt) > 100))
            && Dungeons.All.Values.Count(d => d.Stops.Any(s => s.Chests.Length > 0)) > 10, "Kisten: keine steht in einer anderen");
        Expect(Dungeons.Return(1028, 1, _ => true) is var begin && begin.X == yemo[0].Enter[0] && Dungeons.Return(1028, 1, t => t != yemo[0].Bosses[0].Tid).X == yemo[0].Arrive[0], "Yemo: zurück geht es an den Anfang, später zum letzten besiegten Boss");
        var there = new Instance(1, 1028, 1, "group:1", entry);
        bool Shown(string zone) => Game.ZonesOf(there)![zone] is true;
        bool first = Shown("bai") && !Shown("hei") && Shown("binglong") && !Shown("binglong01") && there.See("cg_d55_02") && !there.See("cg_d55_02");
        bool second = !Shown("bai") && Shown("hei") && Shown("diban") && Shown("binglong") && there.See("cg_d55_04");
        Expect(first && second && !Shown("binglong") && Shown("binglong01") && !Shown("texiao") && Game.ZonesOf(a) is null, "Yemo: erst wechseln die Banner, am Ende liegt der Drache am Boden");
        Expect(Game.Scenes.Count > 20 && Game.Scenes.All(d => d.Value.All(s => s.Film.Length > 0 && s.Stop < Dungeons.All[d.Key].Stops.Length && (s.Near is null || s.Near.Length >= 3) && (!s.Secret || Dungeons.All[d.Key].Hidden is not null))
            && d.Value.Where(s => s.Near is null).GroupBy(s => s.Stop).All(g => g.Count() == 1)), $"Dungeons: {Game.Scenes.Values.Sum(s => s.Length)} Zwischensequenzen in {Game.Scenes.Count} Dungeons haben einen Moment");
        Expect(Dungeons.All.Count(d => Way(d.Value.Stops[0].Enter, d.Value.Stops[0].Bosses[0].Place) > 3000) > 10, "Dungeons: man beginnt nicht vor dem Boss");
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
        a.WithPlates = true;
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

        bool Out(List<(int Type, long Id)> frames) => frames.Any(f => f.Type == World.SyncEnter && Dungeons.LeadsOut(Cave, f.Id, 1));
        Expect(Enemies(ia.Frames) is { Count: > 0 } facing && facing.All(u => ia.Frames.SkipWhile(f => f != (World.SyncEnter, u)).Count(f => f == (World.SyncUpdate, u)) >= 2), "Dungeon: sobald ein Gegner da ist, kommt erst die Zahl über ihm und dann noch einmal sein Leben");
        Expect(!Out(ia.Frames) && !Out(ic.Frames) && !ia.Frames.Any(f => f.Type == World.SyncEnter && Dungeons.StopOf(Cave, f.Id) >= 0), "Dungeon: solange der Boss davor lebt, fehlen die Portale, auch die hinaus");
        Expect(!Loads((await Do(c, 11, Quests.On(Cave).First(n => Dungeons.IsExit(Cave, n.Uid)).Uid)).Said), "Dungeon: ein Ausgang, der noch nicht da ist, führt nicht hinaus");

        // The first boss, for one group only
        static bool Zones(Peer p, bool free) => p.Parts is { } z && Equals(z["bai"], !free) && Equals(z["hei"], free);
        Expect(Zones(a, false) && Zones(c, false), "Yemo: beim Betreten hängen die Banner von Hezhao");
        long gate = Quests.On(Cave).First(n => Dungeons.StopOf(Cave, n.Uid) == 0).Uid;
        var shut = await Do(a, 11, gate);
        Expect(!Loads(shut.Said) && Hears(shut.Said, "The portal opens"), "Dungeon: das Portal ist zu, solange der Boss lebt");
        await Say(a, 115, 0, "!level 73");
        var boss = Dungeons.All[Cave].Stops[0].Bosses[0].Place;
        Expect(Hears((await Do(a, 115, 0, "!boss")).Said, "1: "), "Dungeon: !boss nennt, wer darin steht");
        await Say(a, 115, 0, "!boss 1");
        Expect(Loads((await Until(a)).Said), "Dungeon: und führt zu einem davon");
        await a.Send(World.ClientEnter, new byte[21]);
        await Until(a);
        // Coming near lets the boss ride in. For the group in the other copy nothing happens
        async Task<List<object?[]>> Stand(Peer p, float[] where, Func<List<object?[]>, bool> done)
        {
            var said = new List<object?[]>();
            for (int i = 0; i < 80 && !done(said); i++)
            {
                await Say(p, 97, new LuaTable().Set("x", (double)where[0]).Set("y", (double)where[1]).Set("z", (double)where[2]));
                await Task.Delay(100, all);
                said.AddRange((await Until(p)).Said);
            }
            return said;
        }
        static bool Plays(List<object?[]> said, string scene) => said.Any(m => m is [289L, string name, ..] && name == scene);
        Expect(Plays(await Stand(a, Dungeons.All[Cave].Stops[0].Arrive, s => Plays(s, "cg_d55_01")), "cg_d55_01") && !Plays((await Until(c)).Said, "cg_d55_01"), "Yemo: vor dem ersten Boss läuft die Zwischensequenz, nur in dieser Kopie");
        a.Parts = null;
        Expect(!(await Do(a, 303, true)).Said.Any(m => m is [289L, ..]) && Zones(a, false), "Yemo: übersprungen, danach steht die Karte wie zuvor");
        await Say(a, 115, 0, "!summon Zweiter");
        await Arrive(b);
        var cast = new byte[233];
        BinaryPrimitives.WriteInt32LittleEndian(cast.AsSpan(165), 1032011);
        static long[] Boxes(List<(int Type, long Id)> frames) => [.. frames.Where(f => f.Type == World.SyncEnter && f.Id is > 4_500_000 and < 5_000_000).Select(f => f.Id)];
        bool playing = false;
        for (int i = 0; i < 120 && !playing; i++)
        {
            await Say(a, 97, new LuaTable().Set("x", (double)boss[0] - 150).Set("y", (double)boss[1]).Set("z", (double)boss[2]));
            await a.Send(8, new byte[27]);
            await a.Send(9, cast);
            await Task.Delay(120, all);
            var step = await Until(a);
            if (Boxes(step.Frames).Length > 0) throw new Exception("Chest visible before scene 02 ended");
            playing = Plays(step.Said, "cg_d55_02_male");
        }
        Expect(playing && !Loads((await Do(a, 11, gate)).Said), "Yemo: scene 02 follows the defeat before the chest and passage");
        var chests = Boxes((await Do(a, 303, true)).Frames);
        var other = await Until(b);
        Expect(chests.Length == 1 && Zones(a, true) && Zones(c, false) && Boxes(other.Frames).Length == 0
            && Plays(other.Said, "cg_d55_02_male") && !(await Until(c)).Frames.Any(f => f.Id == chests[0]), "Yemo: only the player who skipped sees the chest");
        long Has() => Ask(dir, $"SELECT count(*) FROM character_dungeon_loot WHERE character_id IN ({pidA}, {pidB}) AND map = {Cave} AND difficulty = 1 AND source = 10000265");
        await Say(c, 11, chests[0]);
        Expect(!(await Until(a)).Frames.Contains((World.SyncLeave, chests[0])) && Has() == 0, "Kiste: von einer anderen Kopie aus geht sie nicht auf");
        // He wakes up in front of the palace, the chest beside him, and there the next cutscene begins
        var spot = Game.ChestPlace(Cave, Dungeons.All[Cave].Stops[0]);
        var bed = Dungeons.All[Cave].Stops[1].Enter;
        Expect(Math.Abs(spot[0] - bed[0]) < 600 && Math.Abs(spot[1] - bed[1]) < 600, "Yemo: die Kiste steht, wo man aufwacht");
        Expect(Plays(await Stand(a, bed, s => Plays(s, "cg_d55_03_male")), "cg_d55_03_male"), "Yemo: vor dem Palast die dritte");
        await Do(a, 303, true);
        double scale = Game.CastScale;
        Game.CastScale = 1;
        async Task Walk(double aside) => await Say(a, 97, new LuaTable().Set("x", (double)spot[0] + aside).Set("y", (double)spot[1]).Set("z", (double)spot[2]));
        var told = new List<object?[]>();
        static object?[]? Bar(List<object?[]> said, long id) => said.FirstOrDefault(m => m is [long n, ..] && n == id);
        await Walk(0);
        await Say(a, 11, chests[0]);
        for (int i = 0; i < 30 && Bar(told, 544) is null; i++)
        {
            await Task.Delay(100, all);
            if (i == 2) await Walk(400);
            told.AddRange((await Until(a)).Said);
        }
        Expect(Bar(told, 519) is [_, 0L, 0L, 2000L, ..] && Bar(told, 544) is [_, false, 0L, 0L, false] && Has() == 0 && Bar((await Until(b)).Said, 519) is null,
            "Kiste: wer weggeht, bricht ab, der Balken schließt sich, und die anderen sehen keinen");
        Game.CastScale = 0.1;
        bool gone = false, given = false;
        told.Clear();
        for (int i = 0; i < 40 && !(gone && given); i++)
        {
            await Say(a, 97, new LuaTable().Set("x", (double)spot[0]).Set("y", (double)spot[1]).Set("z", (double)spot[2]));
            if (i == 0) { await Say(a, 11, chests[0]); await Say(a, 11, chests[0]); }
            await Task.Delay(100, all);
            foreach (var p in new[] { a, b })
            {
                var now = await Until(p);
                gone |= now.Frames.Any(f => f.Type == World.SyncLeave);
                if (p == a) told.AddRange(now.Said);
            }
            await Say(b, 97, new LuaTable().Set("x", (double)spot[0]).Set("y", (double)spot[1]).Set("z", (double)spot[2]));
            given = Has() == 1;
        }
        Game.CastScale = scale;
        Expect(Bar(told, 519) is [_, 0L, 0L, 200L, ..] && Bar(told, 544) is [_, true, 0L, 0L, false], "Kiste: danach schließt sich der Balken als fertig");
        Expect(gone && given && Has() == 1, "Yemo: a double click gives only one personal claim");
        Expect(Bar(told, 170) is [_, LuaTable finds] && finds["solo"] is LuaTable { Array: [LuaTable find, ..] } && find["tid"] is 16789719L && find["num"] is 1L && told.Count(m => m is [170L, ..]) == 1, "Kiste: was darin war, erscheint einmal auf dem Bildschirm");
        var skipped = (await Do(b, 303, true)).Frames;
        Expect(Boxes(skipped).SequenceEqual(chests) && skipped.Concat(other.Frames).Any(f => f == (World.SyncEnter, gate)), "Yemo: the second player still gets the chest, and the portal");
        await Stand(b, bed, s => Plays(s, "cg_d55_03_male"));
        await Do(b, 303, true);
        await Say(b, 97, new LuaTable().Set("x", (double)spot[0]).Set("y", (double)spot[1]).Set("z", (double)spot[2]));
        await Say(b, 11, chests[0]);
        for (int i = 0; i < 40 && Has() != 2; i++) await Task.Delay(100, all);
        Expect(Has() == 2 && Ask(dir, $"SELECT count(*) FROM character_items WHERE character_id IN ({pidA},{pidB}) AND item_id = 16789719") == 2,
            "Yemo: both participants received their own reward");
        // The portal where Wu Yeyu stood stays, for whoever comes later
        var portal = Quests.On(Cave).First(n => n.Uid == gate);
        await Say(a, 97, new LuaTable().Set("x", (double)portal.X).Set("y", (double)portal.Y).Set("z", (double)portal.Z));
        await Say(a, 11, gate);
        var left = Enemies((await Arrive(a)).Frames);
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
        Expect(Hears((await Do(a, 115, 0, "!revive Dritte")).Said, "back on their feet") && await Get(c, 714) is [_, "RevivePanel", "Close"] && !Loads((await Until(c)).Said), "Dungeon: ein Verwalter belebt jemanden am Ort wieder, auch aus einer anderen Kopie");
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
        await Closes(game, tcpB);
        Expect(await SavedOutside(pidB), "Dungeon: verlorene Verbindung, gespeichert ist der Platz draußen");
        (b, tcpB, _) = await Join("Zweiter", at, pid: pidB);
        using var closingAgain = tcpB;
        Expect((await Arrive(b)).Copy == door.Map, "Dungeon: nach verlorener Verbindung draußen");
        await Say(b, Go(1));
        Expect((await Arrive(b)).Copy == ia.Copy, "Dungeon: die Kopie der Gruppe steht noch");
        await Say(b, 131); // leaves the group, which ends with it
        var warned = await Get(b, 378);
        Expect(warned[3] is string w && w.Contains("another group"), "Dungeon: wer die Gruppe verlässt, wird gewarnt");
        Expect((await Arrive(b)).Copy == door.Map, "Dungeon: und dann hinausgebracht");
        await Task.Delay(4500, all); // longer than a stranger has
        Expect((await Until(a)).Said is var kept && !Loads(kept) && !Hears(kept, "another group") && game.PlaceForTest(pidA)!.Scene == ia.Copy, "Dungeon: the last one of a group keeps what it has begun");
        await Say(a, 115, 0, "!leave");
        Expect((await Arrive(a)).Copy == door.Map && Hears((await Do(a, Button("PlayerResetDungens", Cave, "x"))).Said, "has been reset"), "Dungeon: and may reset it like somebody who came alone");

        // Alone first, then with somebody else: the copy goes along
        await Say(b, Go(1));
        var alone = await Arrive(b);
        Expect(alone.Copy != ia.Copy && Enemies(alone.Frames).Count == mine.Count, "Dungeon: ohne Gruppe eine eigene Kopie");
        await Team(a, b, pidB);
        await Say(a, Go(1));
        Expect((await Arrive(a)).Copy == alone.Copy, "Dungeon: wer allein begonnen hat, bekommt seine Gruppe dazu");

        // The group finder: a group of two and two players on their own
        const int Search = 191; // for difficulty 2
        foreach (var p in new[] { a, b }) { await Say(p, 115, 0, "!leave"); await Arrive(p); }
        await Say(c, 131);
        await Until(c);
        foreach (var name in new[] { "Zweiter", "Dritte", "Vierter" }) await Do(a, 115, 0, $"!level 20 {name}");
        Expect(Dungeons.Searches.Count > 30 && Dungeons.QueueOf(Search) is { Map: Cave, Difficulty: 2, Players: 10, Patience: 30_000 }, $"Gruppensuche: {Dungeons.Searches.Count} Schlangen aus dem Client");
        Finder.Test = (4, 20_000);
        try
        {
            foreach (object?[] bad in (object?[][])[[528], [528, "x", true], [528, 1L << 50, true, false, true], [348, Search], [430, Search, 1, 3], [430, Search], [227, Search, true, true, true], [227, -1], [471, "x"]]) await Say(c, bad);
            Expect((await Until(c)).Said.All(m => m[0] is not (507L or 514L or 540L)), "Gruppensuche: falsche Angaben bewirken nichts");
            Expect(Hears((await Do(c, 528, Search, true, false, false, true, false)).Said, "needs level 37"), "Gruppensuche: Stufe zu niedrig");
            foreach (var name in new[] { "Zweiter", "Dritte", "Vierter" }) await Do(a, 115, 0, $"!level 40 {name}");
            Expect(Hears((await Do(b, 528, Search, true, false, false, true, false)).Said, "Only its leader") && Hears((await Do(b, 528, Search, false, false)).Said, "Only the leader") && Hears((await Do(c, 528, Search, true, false)).Said, "at least one role"),
                "Gruppensuche: für die Gruppe sucht nur die Leitung, allein braucht man eine Rolle");

            await Say(a, 528, Search, false, false);
            Expect((await Get(a, 507))[1] is (long)Search && (await Get(b, 507))[1] is (long)Search, "Gruppensuche: die Gruppe wird nach ihren Rollen gefragt");
            await Say(b, 227, Search, false, false, false, true);
            await Get(b, 2);
            Expect(Hears((await Do(a, 471, Search)).Said, "does not want"), "Gruppensuche: sagt einer nein, sucht die Gruppe nicht");
            await Say(a, 528, Search, false, false);
            await Get(b, 507);
            await Say(a, 227, Search, true, true, false);
            await Say(b, 227, Search, false, true, true);
            await Get(a, 540); await Get(b, 540);
            await Say(c, 528, Search, true, false, false, true, false);
            await Get(c, 540);
            Expect((await Do(c, 528, Search, true, false, false, true, false)).Said.Any(m => m is [766L, long who] && who == pidC), "Gruppensuche: niemand steht zweimal an");
            var state = (await Do(c, 471, Search)).Said.First(m => m[0] is 781L);
            Expect(state is [_, (long)Search, _, true, _, LuaTable waiting, > 0L, ..] && waiting["state"] is 0L, "Gruppensuche: der Client erfährt, dass er wartet");
            await Task.Delay(1500, all);
            Expect((await Until(c)).Said.All(m => m[0] is not 514L), "Gruppensuche: drei sind noch keine Gruppe");
            await Say(d, 528, Search, true, false, false, true, true);

            var offers = new Dictionary<Peer, object?[]>();
            async Task Offered() { foreach (var p in new[] { a, b, c, d }) offers[p] = await Get(p, 514); }
            Task Reply(Peer p, long answer) => Say(p, 430, Search, offers[p][2], answer);
            await Offered();
            var members = (LuaTable)((LuaTable)offers[c][5]!)["team1"]!;
            Expect(members.Hash.Count == 4 && offers.Values.All(o => Equals(o[2], offers[a][2]) && ((LuaTable)o[3]!)["queue_id"] is (long)Search && o[4] is 20_000L)
                && ((LuaTable)offers[a][3]!)["match_info"] is "T" && offers.Values.Count(o => ((LuaTable)o[3]!)["match_info"] is "N") == 1 && ((LuaTable)offers[c][3]!)["match_info"] is "DPS", "Gruppensuche: vier gefunden, jeder mit seiner Rolle");
            await Reply(a, 3);
            Expect((await Get(d, 22)) is [_, (long)Search, long yes, 3L, 1L, 4L] && yes == pidA, "Gruppensuche: alle sehen, wer angenommen hat");
            await Reply(c, 2);
            Expect((await Get(a, 22)) is [_, _, _, 3L, ..] && (await Get(a, 22)) is [_, _, long no, 2L, ..] && no == pidC, "Gruppensuche: und wer abgelehnt hat");
            await Get(c, 2);
            foreach (var p in new[] { a, b, d }) { await Get(p, 125); await Get(p, 540); }
            Expect((await Do(c, 471, Search)).Said.Any(m => m is [781L, _, _, false, ..]) && (await Do(a, 471, Search)).Said.Any(m => m is [781L, _, _, true, ..]), "Gruppensuche: wer ablehnt, ist heraus, die anderen warten weiter");

            // Nobody answers
            Finder.Test = (4, 1500);
            await Say(c, 528, Search, true, false, false, true, false);
            await Offered();
            await Reply(a, 3);
            await Reply(b, 3);
            foreach (var p in new[] { c, d }) { await Get(p, 125); await Get(p, 2); }
            foreach (var p in new[] { a, b }) { await Get(p, 125); await Get(p, 540); }
            Finder.Test = (4, 20_000);

            foreach (var p in new[] { c, d }) await Say(p, 528, Search, true, false, false, true, false);
            await Offered();
            foreach (var p in new[] { d, c, b, a }) await Reply(p, 3);
            foreach (var p in new[] { a, b, c, d }) Expect((await Get(p, 781)) is [_, (long)Search, _, false, ..], "Gruppensuche: haben alle angenommen, verschwindet das Zeichen an der kleinen Karte");
            var group = (LuaTable)(await Get(d, 572))[1]!;
            var found = new[] { await Arrive(a), await Arrive(b), await Arrive(c), await Arrive(d) };
            Expect(group["leader_id"] is long first && first == pidA && ((LuaTable)group["members"]!).Hash.Count == 4 && found.All(f => f is { Map: Cave, Difficulty: 2 } && f.Copy == found[0].Copy), "Gruppensuche: alle nehmen an, eine Gruppe und eine Kopie für alle");
            await Say(c, 115, 0, "!leave");
            await Arrive(c);
            await Say(c, 262, Travel.Maps[door.Map].Station);
            await Arrive(c);
            await Say(a, 115, 0, $"!dungeon {Cave}");
            Expect((await Arrive(a)).Map == door.Map, "Gruppensuche: hinaus zum Eingang");
            await Say(a, 115, 0, "!summon Dritte");
            await Arrive(c);
            await Say(c, Go(2));
            Expect((await Arrive(c)).Copy == found[0].Copy, "Gruppensuche: zurück in die begonnene Kopie, auch zu viert");

            // Somebody leaves the group while it is waiting
            foreach (var p in new[] { b, c, d }) { await Say(p, 115, 0, "!leave"); await Arrive(p); }
            Finder.Test = (5, 20_000);
            await Say(a, 528, Search, false, false);
            foreach (var p in new[] { a, b, c, d }) { await Get(p, 507); await Say(p, 227, Search, false, true, false); }
            foreach (var p in new[] { a, b, c, d }) await Get(p, 540);
            await Say(d, 131);
            foreach (var p in new[] { a, b, c, d }) await Get(p, 2);
            Expect((await Do(a, 471, Search)).Said.Any(m => m is [781L, _, _, false, ..]), "Gruppensuche: ändert sich die Gruppe, endet die Suche");

            // The dungeon of the day: one of several by chance, and those who wait for one of them only are filled up
            if (Dungeons.Searches.FirstOrDefault(q => q.Mixed) is { } any)
            {
                foreach (var p in new[] { a, b, c, d }) await Say(p, 131);
                foreach (var name in new[] { "", " Zweiter", " Dritte", " Vierter" }) await Do(a, 115, 0, "!level 73" + name);
                foreach (var p in new[] { a, b, c, d }) await Until(p);
                var one = Dungeons.Searches.First(q => !q.Mixed && any.Suits(q) && q.Map == any.Maps[^1]);
                Expect(!one.Suits(any) && Dungeons.Searches.Count(any.Suits) == any.Maps.Length + 1, $"Dungeon des Tages: Suche {any.Id} führt in {string.Join(" oder ", any.Maps)}");
                async Task Together(params (Peer P, int Search)[] who)
                {
                    foreach (var (p, search) in who) { await Say(p, 528, search, true, false, true, true, true); Expect((await Get(p, 540))[1] is long told && told == search, "Dungeon des Tages: angemeldet"); }
                    var asked = new List<object?[]>();
                    foreach (var (p, search) in who) asked.Add(await Get(p, 514));
                    Expect(asked.Zip(who).All(x => Equals(x.First[1], (long)x.Second.Search) && ((LuaTable)x.First[3]!)["queue_id"] is long told && told == x.Second.Search), "Dungeon des Tages: jeder hört von seiner eigenen Suche");
                    foreach (var ((p, search), offer) in who.Zip(asked)) await Say(p, 430, search, offer[2], 3);
                    foreach (var (p, search) in who) Expect((await Get(p, 781)) is [_, long told, _, false, ..] && told == search, "Dungeon des Tages: angenommen");
                }
                Finder.Test = (2, 20_000);
                await Together((a, any.Id), (b, any.Id));
                var (first1, second1) = (await Arrive(a), await Arrive(b));
                Expect(any.Maps.Contains((int)first1.Map) && first1.Difficulty == any.Difficulty && first1.Copy == second1.Copy, "Dungeon des Tages: beide im selben, der Zufall wählt");
                foreach (var p in new[] { a, b }) { await Say(p, 115, 0, "!leave"); await Arrive(p); }
                await Together((c, any.Id), (d, one.Id));
                var (third, fourth) = (await Arrive(c), await Arrive(d));
                Expect(third.Map == one.Map && third.Copy == fourth.Copy, "Dungeon des Tages: wer überall hingeht, füllt eine bestimmte Suche auf");
                foreach (var p in new[] { c, d }) { await Say(p, 115, 0, "!leave"); await Arrive(p); }
                foreach (var p in new[] { a, b, c, d }) await Say(p, 131);
                await Team(a, b, pidB);
            }
            foreach (var p in new[] { a, b }) { await Say(p, Go(2)); await Arrive(p); }
        }
        finally { Finder.Test = null; }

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

        // A boss of the open world, it leaves something for everybody who fought it
        var (hero, tcpHero, pidHero) = await Join("Erste", (IPEndPoint)listener.LocalEndpoint, true, pidA);
        using var closingHero = tcpHero;
        await Arrive(hero);
        var (big, gift) = WorldBosses.All.Select(w => (w, WorldBosses.GiftsOf(7_000_000 + w.Number).FirstOrDefault(g => Items.For(g.Item, 1)))).First(w => w.Item2 is not null);
        await Say(hero, 115, 0, $"!level {WorldBosses.LevelOf(big) - Levels.First + 1}"); // it should live long enough to strike back
        hero.WithBounties = true;
        await Say(hero, 115, 0, $"!boss {big.Number}");
        var met = await Arrive(hero);
        Expect(met.Said.Any(m => m is [744L, _, LuaTable v, false, _] && v["\0\0SchemeInfo.28.bInDuration"] is true) && !met.Said.Any(m => m[0] is 490L), "World boss: the activity runs, nobody is on the way back");
        hero.WithLight = true; // the countdown is told with the same message
        var after = new List<object?[]>();
        Expect(met.Map == big.Map && met.Frames.Contains((World.SyncEnter, 7_000_000L + big.Number)), "Boss: der Befehl führt zu ihm, und er steht da");
        await Do(hero, 115, 0, "!boss");
        bool got = false, struck = false;
        for (int i = 0; i < 100 && !(got && struck); i++)
        {
            await Say(hero, 97, new LuaTable().Set("x", (double)big.Place[0] - 150).Set("y", (double)big.Place[1]).Set("z", (double)big.Place[2]));
            await hero.Send(8, new byte[27]);
            if (i == 0 || struck) await hero.Send(9, cast);
            if (struck && i % 10 == 9) await Say(hero, 115, 0, "!slay"); // alone it would take minutes
            await Task.Delay(120, all);
            var round = (await Until(hero)).Said;
            after.AddRange(round);
            struck |= round.Any(m => m is [348L, long from, long to, ..] && from == 7_000_000L + big.Number && to == pidHero);
            got = got || i % 5 == 4 && Ask(dir, $"SELECT count(*) FROM character_items WHERE character_id = {pidHero} AND item_id = {gift!.Item}") > 0;
        }
        Expect(struck, "Boss: er schlägt zurück");
        Expect(got, "Boss: nach dem Sieg liegt die Belohnung in der Tasche");
        Expect(Ask(dir, $"SELECT count(*) FROM character_dungeon_loot WHERE character_id = {pidHero} AND map = {big.Map} AND difficulty = 2 AND source = {big.Tid}") == 1
            && Ask(dir, $"SELECT money FROM characters WHERE id = {pidHero}") >= big.Money && big.Money > 0, "Boss: Geld und Anspruch der Woche sind gespeichert");

        string back = $"WorldBossReviveInfo.{big.Number}.";
        bool Counts(IEnumerable<object?[]> said) => said.Any(m => m is [490L, long scene, LuaTable v] && scene == big.Map && v[back + "dwReviveTimeStamp"] is long due
            && due - DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() is > 1_000_000 and <= 1_200_000 && v[back + "szDisplayText"] is string { Length: > 0 } && Equals(v[back + "fX"], (double)big.Place[0]));
        Expect(Counts(after), "World boss: the map counts down to its return");
        await Say(hero, 115, 0, $"!boss {big.Number}");
        Expect(Counts((await Arrive(hero)).Said), "World boss: who arrives later sees the countdown as well");
        hero.WithBounties = hero.WithLight = false;

        // A boss with a bounty, on its map since the quests ask for it. Twice the coins for the first time
        const int Wanted = 4792, Coins = 33554449;
        var wolf = Quests.Enemies[2].First(n => n.Tid == Wanted);
        await Say(hero, 115, 0, "!level 73");
        await Say(hero, 115, 0, "!gear 285");
        hero.WithBounties = true;
        await Say(hero, 115, 0, "!map 2");
        var hunt = await Arrive(hero);
        Expect(hunt.Map == 2, "Kopfgeld: Reise zum Boss");
        // The map of the client reads the bounties from values of the character, written "\0\0" and a name
        static List<object?[]> Values(List<object?[]> said) => [.. said.Where(m => m is [744L, _, LuaTable v, ..] && v.Hash.Any(kv => kv.Key is string s && s.StartsWith("\0\0ChiyuSystem", StringComparison.Ordinal)))];
        var target = WorldBosses.BountyOf(2, Wanted)!;
        string times = "\0\0ChiyuSystem.nKillTimes." + target.Name, paidOut = "\0\0ChiyuSystem.bWeeklyCD." + target.Name, lastHunted = "\0\0ChiyuSystem.szLastBossEnvName";
        Expect(Values(hunt.Said) is [[_, var whose, LuaTable all91, false, LuaTable redraw]] && Equals(whose, pidHero) && WorldBosses.Bounties.All(b => all91["\0\0ChiyuSystem.nKillTimes." + b.Name] is 0L && all91["\0\0ChiyuSystem.bWeeklyCD." + b.Name] is false)
            && all91["\0\0ChiyuSystem.nWeeklyTypeCount.0"] is 0L && redraw.Array.Count == 0, "Bounties: the client hears on arrival that none is done");
        var heard = new List<object?[]>();
        bool paid = false;
        for (int i = 0; i < 150 && !paid; i++)
        {
            await Say(hero, 97, new LuaTable().Set("x", (double)wolf.X - 150).Set("y", (double)wolf.Y).Set("z", (double)wolf.Z));
            await hero.Send(8, new byte[27]);
            await hero.Send(9, cast);
            await Task.Delay(120, all);
            heard.AddRange((await Until(hero)).Said);
            paid = i % 5 == 4 && Ask(dir, $"SELECT count(*) FROM character_items WHERE character_id = {pidHero} AND item_id = {Coins}") > 0;
        }
        Expect(paid && Ask(dir, $"SELECT sum(count) FROM character_items WHERE character_id = {pidHero} AND item_id = {Coins}") == 2 * WorldBosses.BountyOf(2, Wanted)!.Gifts.Single().Count
            && Ask(dir, $"SELECT count(*) FROM character_dungeon_loot WHERE character_id = {pidHero} AND map = 2 AND source = {Wanted}") == 3, "Kopfgeld: beim ersten Mal doppelt, mit allen Ansprüchen gespeichert");
        Expect(Values(heard) is [[_, _, LuaTable done, false, LuaTable named], ..] && done[times] is 1L && done[paidOut] is true && Equals(done[lastHunted], target.Name) && done["\0\0ChiyuSystem.nWeeklyTypeCount.0"] is 0L && named["ChiyuBossCVEvent|" + lastHunted] is true
            && heard.Any(m => m[0] is 558L && m[1] is (long)WorldBosses.Seal && Equals(m[3], 2L * target.Experience)), "Bounties: the client hears of the victory, and the seal grows");
        Expect((await Do(hero, 85, WorldBosses.Seal)).Said.Any(m => m[0] is 378L), "Bounties: using the seal tells where the bosses are");

        // The guide to the Nuowu ruins leads to the portals of the raid
        long nuowu = Quests.On(6).Single(n => Dungeons.LedBy(n.Uid) is not null).Uid;
        await Say(hero, 115, 0, "!map 6");
        await Arrive(hero);
        var tutor = Quests.On(6).Single(n => n.Uid == nuowu);
        await Say(hero, 97, new LuaTable().Set("x", (double)tutor.X + 100).Set("y", (double)tutor.Y).Set("z", (double)tutor.Z));
        await Say(hero, 11, nuowu);
        Expect((await Arrive(hero)).Map == 7, "Dungeon: the guide leads into the zone in front of the raid");
        var raid = Quests.On(7).Single(n => Dungeons.Behind(n.Uid) == 1026);
        await Say(hero, 97, new LuaTable().Set("x", (double)raid.X + 100).Set("y", (double)raid.Y).Set("z", (double)raid.Z));
        await Say(hero, 11, raid.Uid);
        Expect((await Until(hero)).Said.Any(m => m is [714L, "EntranceToDungeonsNew", "CrashDungeonsDoor", 1026L, long gate] && gate == raid.Uid), "Dungeon: the portal of the raid opens its window");

        // A dungeon with a single boss: with him the way out appears, also for who comes in later
        const int Small = 1007;
        await Say(hero, 115, 0, $"!dungeon {Small} {Dungeons.All[Small].Modes.Keys.First()}");
        var inside2 = await Arrive(hero);
        bool Leads((int Type, long Id) f) => f.Type == World.SyncEnter && Dungeons.LeadsOut(Small, f.Id, Dungeons.All[Small].Modes.Keys.First());
        Expect(inside2.Map == Small && !inside2.Frames.Any(Leads), "Dungeon: vor dem letzten Sieg kein Portal hinaus");
        await Say(hero, 115, 0, "!level 73");
        var last = Dungeons.All[Small].Stops[^1].Bosses[0].Place;
        var ways = new HashSet<long>();
        for (int i = 0; i < 80 && ways.Count < 2; i++)
        {
            await Say(hero, 97, new LuaTable().Set("x", (double)last[0] - 150).Set("y", (double)last[1]).Set("z", (double)last[2]));
            await hero.Send(8, new byte[27]);
            await hero.Send(9, cast);
            if (i % 10 == 9) await Say(hero, 115, 0, "!slay");
            await Task.Delay(120, all);
            ways.UnionWith((await Until(hero)).Frames.Where(Leads).Select(f => f.Id));
        }
        Expect(ways.Count == 2, "Dungeon: nach dem letzten Sieg stehen beide Portale hinaus da");
        await Say(hero, 11, ways.Max());
        await Say(hero, 11, ways.Min());
        Expect((await Arrive(hero)).Copy < Instances.FirstUid, "Dungeon: und eines führt hinaus");
        again.Cancel();
        await serve;
        await second.Closed(TimeSpan.FromSeconds(3));
    }
}
