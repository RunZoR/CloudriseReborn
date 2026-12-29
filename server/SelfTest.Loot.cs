using System.Net;
using System.Net.Sockets;

namespace CloudriseReborn;

/// <summary>What enemies leave. The steps that play a fight are in SelfTest.Teams.cs, those with bosses here.</summary>
static partial class SelfTest
{
    static void Looting(string dir)
    {
        var rules = Loot.Load(dir);
        Expect(File.Exists(Path.Combine(dir, Loot.FileName)) && Loot.Load(dir) is { Listed.Chance: 30, Common.Chance: 10, Enemies.Count: 0 } && rules.Listed.Min == 1,
            "loot.json wird beim ersten Start angelegt und gelesen");
        static bool Refused(string text) { try { Loot.Parse(text); return false; } catch (InvalidDataException) { return true; } }
        Expect(Refused("{\"listed\":{\"chance\":101}}") && Refused("{\"comon\":{}}") && Refused("{\"common\":{\"chance\":5,\"min\":3,\"max\":2}}")
            && Refused("{\"enemies\":{\"1\":[null]}}") && Refused("not json"), "Fehler in loot.json werden gemeldet");

        const int Map = 1009, Boss = 1390, Nobody = 615;
        var listed = Items.LootOf(Map, Boss);
        var (easy, hard) = (Items.LootOf(Map, Boss, 4), Items.LootOf(Map, Boss, 7));
        Expect(listed.SequenceEqual(easy) && Items.LootOf(Map, Boss, 1).SequenceEqual(easy) && hard.Length > 0 && !hard.SequenceEqual(easy)
            && Items.LootOf(Map, Boss, 99).SequenceEqual(hard), "jede Schwierigkeit hat ihre Liste, ohne Schwierigkeit gilt die leichteste");
        var sure = new Loot { Listed = new() { Chance = 100 }, Common = new() { Chance = 100, Min = 2, Max = 2 } };
        static bool All(int tid) => true;
        Expect(listed.Length > 1 && sure.Roll(Map, Boss, 50, All, 1) is [var one] && listed.Contains(one.Tid) && one.Count == 1, "ein Gegner mit Liste des Clients gibt eines davon");
        Expect(sure.Roll(Map, Boss, 50, _ => false, 1).Count == 0 && sure.Roll(Map, Boss, 50, All, 0).Count == 0, "nichts Unbrauchbares, nichts bei Rate 0");
        Expect(sure.Roll(Map, Nobody, 30, All, 1) is [var food] && food.Count == 2 && Items.UseOf(food.Tid) is { Heal: > 0 } && Items.Of(food.Tid)!.Level <= 30,
            "andere Gegner geben Heiltränke passend zur Stufe");
        Expect(new Loot { Listed = new(), Common = new() }.Roll(Map, Nobody, 30, All, 1).Count == 0, "ohne Regel fällt nichts");
        const int Potion = 17077317;
        var own = new Loot { Listed = new() { Chance = 100 }, Enemies = new() { [Boss] = [new() { Item = Potion, Chance = 100, Min = 2, Max = 3 }, new() { Item = Potion, Chance = 0 }] } };
        Expect(own.Roll(Map, Boss, 50, All, 1) is [var mine] && mine.Tid == Potion && mine.Count is 2 or 3, "eine eigene Liste ersetzt die Regeln");

        BossLists();

        var bag = Bag.From(null, 1);
        int stack = Items.Of(Potion)!.Stack;
        Expect(bag.Loot(Potion, 1) == true, "Beute liegt in der Tasche");
        Expect(bag.Loot(Potion, stack * 30) == false && bag.Waiting == 1, "was keinen Platz hat, wartet");
        for (int i = 1; i < Bag.MostWaiting; i++) bag.Loot(Potion, stack);
        Expect(bag.Waiting == Bag.MostWaiting && bag.Loot(Potion, 1) is null && bag.Waiting == Bag.MostWaiting, "die Warteschlange hat eine Grenze");
        var bound = Bag.From(null, 1);
        Expect(bound.Loot(Potion, 1) == true && bound.Loot(Potion, 1, true) == true && bound.Offerable(1) is { Count: 1 } && bound.Offerable(2) is null && bound.Count(Potion) == 2, "gebundene Beute liegt neben freier und lässt sich nicht handeln");
        var saved = bound.Loot(Potion, stack * 30, true) == false ? Bag.From(new LuaTable().Set("waiting", bound.Save()["waiting"]), 1) : null;
        Expect(saved is { Waiting: 1 } && saved.Loot(Potion, 1) is not null && saved.At(Bag.Pack, 1) is { Tid: Potion } && saved.Offerable(1) is null, "auch die, die gespeichert auf Platz gewartet hat");

        var drops = new Drops();
        Drops.Drop Open(long leader, long until = 100) => new()
        {
            Uid = drops.NextUid(), Tid = Potion, Count = 1, Looters = [1, 2, 3], Usable = [1, 2], Leader = leader, Until = until,
        };
        var roll = Open(0);
        drops.Add(roll);
        Expect(drops.Answer(4, roll.Uid, Drops.Pass) is null && drops.Answer(3, roll.Uid, Drops.Need) is null && drops.Answer(1, roll.Uid, 5) is null
            && drops.Assign(1, roll.Uid, 2) is null, "wer nicht darf, zählt nicht");
        Expect(drops.Answer(3, roll.Uid, Drops.Greed) is { Done: false } && drops.Answer(3, roll.Uid, Drops.Pass) is null
            && drops.Answer(1, roll.Uid, Drops.Pass) is { Done: false } && drops.Answer(2, roll.Uid, Drops.Need) is { Done: true, Points: >= 1 and <= 100 }
            && drops.Count == 0 && drops.Answer(2, roll.Uid, Drops.Need) is null, "jeder antwortet einmal, dann ist der Fund weg");
        Expect(Drops.Winner(roll, new HashSet<long> { 1, 2, 3 }) == 2 && Drops.Winner(roll, new HashSet<long> { 1, 3 }) == 3
            && Drops.Winner(roll, new HashSet<long> { 1 }) == 0, "Bedarf vor Gier, wer passt oder fehlt, bekommt nichts");
        var silent = Open(0);
        drops.Add(silent);
        Expect(drops.Due(99).Count == 0 && drops.Due(100) is [var late] && late == silent && drops.Count == 0
            && Drops.Winner(silent, new HashSet<long> { 2, 3 }) == 2, "antwortet niemand, bekommt ihn einer, der ihn benutzen kann");
        var held = Open(1);
        drops.Add(held);
        Expect(drops.Assign(2, held.Uid, 2) is null && drops.Assign(1, held.Uid, 9) is null && drops.Assign(1, held.Uid, 3) == held
            && drops.Assign(1, held.Uid, 2) is null && Drops.Winner(held, new HashSet<long> { 1, 2, 3 }) == 3, "der Anführer gibt ihn einmal");
    }

    static void BossLists()
    {
        // Whose the lists are, from a small book of bosses
        static Dictionary<object, object?> T(params (object, object?)[] all) => all.ToDictionary(x => x.Item1, x => x.Item2);
        static Dictionary<object, object?> L(params long[] all) => all.Select((n, i) => ((object)(long)(i + 1), (object?)n)).ToDictionary(x => x.Item1, x => x.Item2);
        static Dictionary<object, object?> Page(long id, long map, bool whole, long[] npcs, long[] difficulties, long[] drops) =>
            T(("ID", id), ("sceneID", map), ("isBoss", whole), ("npcID", L(npcs)), ("difficulty", L(difficulties)), ("drop", L(drops)));
        var listed = new SortedDictionary<(int Map, int Npc), SortedDictionary<int, SortedSet<int>>>
        {
            [(1, 9001)] = new() { [1] = [11] }, [(1, 9002)] = new() { [2] = [12] }, [(1, 9003)] = new() { [3] = [13], [7] = [17] }, [(1, 9000)] = new() { [1] = [10], [2] = [20] },
            [(1, 77)] = new() { [1] = [70] }, [(2, 50)] = new() { [1] = [51], [4] = [54] },
        };
        var (lists, together) = Content.BossLoot(T((1L, Page(1, 1, true, [0], [1, 2, 3, 7], [9000, 9000])), (2L, Page(2, 1, false, [5, 6], [1, 2, 3, 7], [9001, 9002, 9003])),
            (3L, Page(3, 2, false, [50], [1], [50])), (4L, Page(4, 3, false, [50], [4], [50])), (5L, Page(5, 1, false, [77], [1], [0]))), listed);
        string Of(int map, int npc) => lists.TryGetValue((map, npc), out var of) ? string.Join(' ', of.Select(d => $"{d.Key}:{string.Join(',', d.Value)}")) : "";
        Expect(Of(1, 5) == "1:11 2:12 3:13 7:17" && Of(1, 6) == Of(1, 5) && Of(1, 0) == "1:10 2:20" && Of(2, 50) == "1:51 4:54" && Of(3, 50) == "4:54" && Of(1, 77) == "1:70" && lists.Count == 6
            && together.Count == 1 && together[1] is [[5, 6]], $"Beute: das Buch der Bosse sagt, wem welche Liste gehört ({string.Join(" | ", lists.Keys.Select(k => k + " " + Of(k.Map, k.Npc)))})");

        // And whose the chests are: by the same book, those of the harder half from the other half, and only what is a chest
        static Dungeons.Stop Bosses(params int[] tids) => new([0, 0, 0, 0], [0, 0, 0, 0], [.. tids.Select(t => new Dungeons.Boss(t, [0, 0, 0, 0], [1], []))]);
        var stops = new List<Dungeons.Stop> { Bosses(77), Bosses(5, 6, 8) };
        var pages = T((1L, Page(1, 1, true, [0], [1, 2], [9000, 9000])), (2L, Page(2, 1, false, [5, 6], [1, 2, 3, 7], [9001, 9002, 9003])), (3L, Page(3, 1, false, [77], [1], [77])), (4L, Page(4, 1, false, [8], [4], [9004])),
            (5L, Page(5, 2, false, [5], [1], [9009])));
        listed[(3, 9004)] = new() { [4] = [44] };
        var whole = Content.ChestContent(pages, listed, 1, stops, n => n >= 9000, _ => []);
        Expect(whole is [{ Tid: 9000, Difficulties: [1, 2], Of: [] }] && stops[0].Chests.Length == 0 && string.Join(" ", stops[1].Chests.Select(c => $"{c.Tid}:{string.Join(',', c.Difficulties)}/{string.Join(',', c.Of)}")) == "9001:1/5,6 9002:2/5,6 9003:3,7/5,6 9004:4/8",
            $"Kisten: das Buch der Bosse sagt, wem welche gehört ({string.Join(" ", stops[1].Chests.Select(c => $"{c.Tid}:{string.Join(',', c.Difficulties)}/{string.Join(',', c.Of)}"))})");
        var read = Content.LootLines(T((1L, T(("ID", 31L), ("scene_source", "1009*4:npc_id={1390,2677}#11009*5:npc_id={7}"))), (2L, T(("ID", 32L), ("scene_source", "1009*4:npc_id={1390}")))), T((31L, T(("tid", 31L)))));
        Expect(read.Count == 3 && read[(1009, 1390)][4].SequenceEqual([31]) && read[(1009, 2677)][4].Count == 1 && read[(11009, 7)][5].Count == 1, "Beute: Karte, Schwierigkeit und Gegner aus der Zeile des Clients, ohne Gegenstände, die es nicht gibt");

        // The game's own ones
        var without = Dungeons.All.SelectMany(d => d.Value.Stops.SelectMany(s => s.Bosses).SelectMany(b => b.Difficulties.Where(m => Items.LootOf(d.Key, b.Tid, m).Length == 0).Select(m => $"{d.Key} {b.Tid} {m}"))).ToArray();
        Expect(without.Length == 0, $"Beute: jeder Boss in jedem Dungeon hat auf jeder Schwierigkeit eine Liste ({string.Join(", ", without)})");
        var gear = Dungeons.All.Values.Where(d => d.Raid).Select(d => d.Modes.Keys.Max()).ToArray();
        Expect(Dungeons.All.Where(d => d.Value.Raid).All(d => d.Value.Stops.SelectMany(s => s.Bosses).Any(b => Items.LootOf(d.Key, b.Tid, 0).Length > 0)) && gear.Length > 10, $"Beute: {gear.Length} große Dungeons");

        const int Map = 1009, Boss = 1390, Hard = 5, Small = 1042, End = 0;
        static bool Bard(int tid) => Items.For(tid, 3);
        var rule = new Loot { Bosses = new() { Equipment = 1, Stones = 4, Other = 100 } };
        bool Fair()
        {
            var (each, shared) = rule.OfBoss(Map, Boss, Hard, 10, Bard, 1)!.Value;
            int[] pieces = [.. shared.Select(f => f.Tid).Where(Items.IsEquip)];
            return each is [var stone] && Forge.IsStone(stone.Tid) && stone.Count == 4 && pieces.Length == 2 && pieces.Distinct().Count() == 2 && pieces.All(Bard) && shared.Count == 3 && shared.All(f => f.Count == 1)
                && shared.All(f => Items.LootOf(Map, Boss, Hard).Contains(f.Tid));
        }
        Expect(Enumerable.Range(0, 50).All(_ => Fair()), "Beute: ein Boss für zehn gibt zwei verschiedene Teile, jedem Steine und eine Zugabe");
        Expect(rule.OfBoss(Map, Boss, Hard, 10, Bard, 0) is { Each.Count: 0, Shared.Count: 0 } && rule.OfBoss(Map, Boss, Hard, 10, _ => true, 2) is { Each: [(_, 8)] } twice && twice.Shared.Count(f => Items.IsEquip(f.Tid)) == 4
            && rule.OfBoss(Map, Boss, Hard, 10, _ => false, 1) is { Each.Count: 1, Shared.Count: 0 }, "Beute: die Rate des Servers zählt für die Mengen, und niemand bekommt, was keiner braucht");
        // The easiest difficulty lists nothing but other things. Then there is always one of them, or its chest would be empty most of the time.
        var usual = new Loot();
        Expect(Enumerable.Range(0, 50).All(_ => usual.OfBoss(1028, 5663, 1, 1, Bard, 1) is { Each.Count: 0, Shared: [(_, 1)] }) && usual.OfBoss(1028, 5663, 1, 1, Bard, 0) is { Shared.Count: 0 }, "Beute: auch die Kiste der leichtesten Schwierigkeit ist nicht leer");
        Expect(rule.OfBoss(Small, End, 3, 5, Bard, 1) is { } last && last.Shared.Count(f => Items.IsEquip(f.Tid)) == 1 && rule.OfBoss(Map, End, Hard, 10, Bard, 1) is null, "Beute: am Ende gibt ein schwerer Dungeon ein Teil, große geben nur bei ihren Bossen");
        Expect(new Loot { Enemies = new() { [Boss] = [] } }.OfBoss(Map, Boss, Hard, 10, Bard, 1) is null, "Beute: eine eigene Liste geht auch bei Bossen vor");
        static bool Refused(string text) { try { Loot.Parse(text); return false; } catch (InvalidDataException) { return true; } }
        Expect(Loot.Parse("{\"bosses\":{\"equipment\":2,\"stones\":0,\"other\":5}}").Bosses is { Equipment: 2, Stones: 0, Other: 5 } && Loot.Parse("{}").Bosses is { Equipment: 1, Stones: 3, Other: 30 }
            && Refused("{\"bosses\":{\"equipment\":21}}") && Refused("{\"bosses\":{\"other\":101}}") && Refused("{\"bosses\":null}")
            && Loot.Parse("{\"boss\":{\"chance\":100}}").Bosses.Stones == 3 && Refused("{\"boss\":{\"chance\":101}}"), "Beute: die Regel für Bosse steht in loot.json, ohne Eintrag gilt die übliche");
    }

    /// <summary>A whole dungeon: every boss leaves something, three who fight together once, and at the end the dungeon as well.</summary>
    static async Task Spoiled(string dir, Accounts accounts, CancellationToken all)
    {
        const int Cave = 1028, Hard = 3;
        var before = Loot.Now;
        Loot.Now = new() { Listed = new(), Common = new(), Bosses = new() { Equipment = 1, Stones = 4, Other = 0 } };
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(all);
        try
        {
            Directory.CreateDirectory(dir);
            var game = new Game(dir, accounts);
            var listener = new TcpListener(IPAddress.Loopback, 0);
            var serve = Program.Serve(listener, game, stop.Token);
            accounts.SetPassword("Beute", "ein gutes Wort", true);
            var (p, tcp, _) = await Enter((IPEndPoint)listener.LocalEndpoint, accounts.Issue(accounts.Find("Beute")!, IPAddress.Loopback), "Beute", all);
            using var closing = tcp;
            Task Say(params object?[] m) => p.Send(0xFF, Pickle.Pack(m));
            async Task<object?[]> Get(long id) { while (true) if (await p.Next() is var f && p.LastType == 0 && Pickle.Unpack(f) is var m && Equals(m[0], id)) return m; }
            async Task Calm() { await p.Send(World.ClientTimeSync, new byte[13]); do await p.Next(); while (p.LastType != World.TimeSync); }
            await Say(304, new LuaTable().Set("prop_base_name", "Beute").Set("prop_base_vocation", 3).Set("prop_base_skeleton", 1));
            long pid = (long)((LuaTable)(await Get(628))[1]!)["pid"]!;
            await Say(10, pid);
            await Get(772);
            await p.Send(World.ClientEnter, new byte[21]);
            await Say(115, 0, "!level 73");
            await Say(115, 0, $"!dungeon {Cave} {Hard}");
            int scene = (int)(long)((LuaTable)(await Get(772))[2]!)["scene_uid"]!;
            await p.Send(World.ClientEnter, new byte[21]);
            await Calm();
            int stone = Items.LootOf(Cave, 0, Hard).Single(Forge.IsStone);
            var stand = Dungeons.Arrival(Cave, 0);
            Game.OpenTime = 0;
            var boxes = new List<int>(); // the chests that came, in this order
            // What is in the bag after somebody has fallen and what came for it is open. The bag takes it with the next step of the player.
            async Task<int> After(int tid)
            {
                Enemy? Standing() => game.FightForTest.On(scene).FirstOrDefault(e => e.Npc.Tid == tid);
                for (int i = 0; i < 80 && Standing() is null; i++) await Task.Delay(100, all); // some only come when the one before has fallen
                if (Standing() is not { } boss) return -1;
                game.FightForTest.Slay(boss.Npc.Uid, pid);
                Task Step(double x, double y, double z) => Say(97, new LuaTable().Set("x", x).Set("y", y).Set("z", z));
                await Step(stand.X, stand.Y, stand.Z);
                foreach (var chest in game.ChestsForTest(scene).OrderBy(c => c.Uid))
                {
                    boxes.Add(chest.Tid);
                    await Step(chest.X, chest.Y, chest.Z);
                    await Say(11, chest.Uid);
                    for (int i = 0; i < 60 && game.ChestsForTest(scene).Any(c => c.Uid == chest.Uid); i++) await Task.Delay(50, all);
                    await Step(chest.X, chest.Y, chest.Z);
                }
                await Calm();
                return game.BagForTest(pid)!.Count(stone);
            }
            var counts = new List<int>();
            foreach (int tid in new[] { 5663, 5665, 7790, 7791, 7792 }) counts.Add(await After(tid));
            Expect(counts.SequenceEqual([4, 8, 8, 8, 12]) && boxes.SequenceEqual([10000273, 10000274, 10000279]), $"Beute: jeder Boss lässt eine Kiste mit Steinen da, drei zusammen eine, wenn der letzte fällt ({string.Join(' ', counts)}, {string.Join(' ', boxes)})");
            for (int i = 0; i < 80 && game.FightForTest.On(scene).All(e => e.Npc.Tid != 5666); i++) await Task.Delay(100, all);
            await Task.Delay(300, all);
            int hidden = game.FightForTest.On(scene).Count(e => e.Npc.Tid == 5666), most = await After(5666);
            Expect(hidden == 1 && most == 20 && boxes.TakeLast(2).SequenceEqual([10000275, 10000268]), $"Beute: der versteckte Boss kommt noch, einmal, und erst danach gibt auch der Dungeon etwas ({hidden}, {most}, {string.Join(' ', boxes)})");
            // Raid bosses have whole pieces, those of the dungeons only boxes.
            var raid = Dungeons.All.Where(d => d.Value.Modes.TryGetValue(1, out var mode) && mode.Min >= 10).SelectMany(d => Dungeons.Enemies(d.Key, 1, 0, 0).Where(n => n.Boss).Select(n => (Map: d.Key, n.Tid)))
                .First(b => Items.Together(b.Map, b.Tid).Length == 1 && Items.LootOf(b.Map, b.Tid, 1).Any(i => Items.IsEquip(i) && Items.For(i, 3)));
            await Say(115, 0, "!leave");
            await Get(772);
            await p.Send(World.ClientEnter, new byte[21]);
            await Say(115, 0, $"!dungeon {raid.Map} 1");
            scene = (int)(long)((LuaTable)(await Get(772))[2]!)["scene_uid"]!;
            await p.Send(World.ClientEnter, new byte[21]);
            await Calm();
            stand = Dungeons.Arrival(raid.Map, 0);
            boxes.Clear();
            await After(raid.Tid);
            Expect(boxes.Count == 0, "Beute: große Dungeons haben keine Kisten, da liegt sie gleich in der Tasche");
            var bag = game.BagForTest(pid)!;
            int[] slots = [.. Enumerable.Range(1, 24).Where(slot => bag.At(Bag.Pack, slot) is not null)];
            bool Gear(int slot) => Items.IsEquip(bag.At(Bag.Pack, slot)!.Value.Tid);
            Expect(slots.Any(Gear) && slots.Any(slot => !Gear(slot)) && slots.All(slot => Gear(slot) == bag.Offerable(slot) is null), $"Beute: Ausrüstung eines Raidbosses ist gebunden ({slots.Count(Gear)} Stück), Steine nicht");
        }
        finally { stop.Cancel(); Loot.Now = before; }
    }
}
