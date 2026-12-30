using System.Buffers.Binary;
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

        var guaranteed = new Loot { Gear = new() { Chance = 100 }, Extra = new() { Chance = 0 } };
        foreach (var (map, dungeon) in Dungeons.All)
            foreach (var (mode, info) in dungeon.Modes)
            {
                var encounters = dungeon.Finale(mode) is { } hidden ? dungeon.Stops.Append(hidden) : dungeon.Stops;
                foreach (var encounter in encounters.Where(s => s.Bosses.Any(b => b.Difficulties.Contains(mode))))
                {
                    int source = Dungeons.ChestAt(encounter.Chests, mode, map)?.Tid ?? encounter.Direct;
                    var pool = Items.ExactLoot(map, source, mode);
                    var personal = guaranteed.Personal(map, mode, source, 1, 1);
                    Expect(source > 0 && (info.Gear == 0 || personal.Count > 0) && personal.All(item => (pool.Contains(item.Tid) || item.Tid == info.Token) && Items.For(item.Tid, 1))
                        && (!info.Practice || personal.Count == 0) && (info.Token == 0 || personal.Any(x => x.Tid == info.Token)),
                        $"Dungeon {map}/{mode}: personal source {source}");
                }
            }
        Expect(guaranteed.Personal(1028, 3, 10000273, 1, 1) is [(67116965, 1)] &&
            guaranteed.Personal(1028, 3, 10000268, 1, 1).Count(x => x.Tid == 16786956) == 1 &&
            guaranteed.Personal(1041, 3, 10000327, 1, 1).Any(x => x.Tid == 16789552), "Hard completion gear and crystals stay in their chest");
        Expect(Dungeons.All[1028].Finale(2) is null && Dungeons.All[1028].Finale(3) is { } finale && finale.Bosses.Single().Tid == 5666
            && Dungeons.ChestAt(finale.Chests, 3)?.Tid == 10000275 && Items.UseOf(16778427)?.Pool is { Length: > 0 } boxPool
            && boxPool.All(Items.ExactLoot(1010, 10000181, 1).Contains), "Yemo hidden boss and boss-specific equipment box");
        foreach (int size in new[] { 1, 5, 10, 20 })
        {
            var results = Enumerable.Range(0, size).Select(index => guaranteed.Personal(1010, 1, 197, index % 10, 1)).ToArray();
            Expect(results.All(draw => draw.Count(entry => Items.IsEquip(entry.Tid)) == 1 && draw.Count == 2),
                $"Personal gear does not depend on group size {size}");
        }
        var thursday = new DateTime(2026, 12, 31, 6, 0, 0);
        Expect(new[] { 1, 2, 3 }.All(refresh => {
            var morning = refresh == 3 ? thursday.AddDays(3) : thursday;
            return Loot.Period(refresh, morning.AddSeconds(-1)) < Loot.Period(refresh, morning)
                && Loot.Period(refresh, morning) == Loot.Period(refresh, morning.AddHours(23));
        }), "Personal resets at six, daily or on Thursday or Sunday");
        var saved = Bag.From(null, 1);
        saved.Claim(1028, 3, 10000273, 54);
        var loaded = Bag.From(saved.Save(), 1);
        Expect(loaded.Claimed(1028, 3, 10000273, 54) && !loaded.Claimed(1028, 3, 10000273, 55)
            && !loaded.Claimed(1028, 2, 10000273, 54) && !loaded.Claimed(1028, 3, 10000274, 54), "Claims survive loading and distinguish mode, source and period");
        var often = Enumerable.Range(0, 400).Select(_ => Equips.Piece(60, 1, 73)).ToArray();
        Expect(often.All(k => Equips.Of(k)!.Level == 60 && Goods.QualityOf(k) == 5) && often.Select(k => Items.Of(k)!.Slots).Distinct().Count() > 10, "Ausrüstung: die beste Qualität der Stufe, für alle Plätze");
        Expect(Equips.Piece(60, 1, Levels.First) is not 0 and var early && Items.Of(early)!.Level <= Levels.First && Equips.Of(early)!.Level < 60 && Equips.Piece(0, 1, 73) == 0, "Ausrüstung: niemand bekommt etwas, das er noch nicht tragen kann");
        Expect(Loot.Parse(Loot.Example).Gear.Chance == 50 && Refused("{\"gear\":{\"max\":21}}")
            && Refused("{\"extra\":{\"chance\":101}}") && guaranteed.Personal(1010, 1, 197, 1, 0).Count == 0,
            "Personal chances respect configuration and rate zero");
        // What a box holds: something for the way of fighting comes first, then something new, then anything
        bool Even(int id) => id % 2 == 0;
        static int First(IEnumerable<int> from, Func<int, bool> fits) => from.FirstOrDefault(fits);
        Expect(Loot.Choose(f => First([1, 2, 3, 4], f), id => id < 3, Even) == 4 && Loot.Choose(f => First([1, 2, 3], f), id => id < 3, Even) == 2 && Loot.Choose(f => First([1, 3], f), id => id < 3, Even) == 3
            && Loot.Choose(f => First([1], f), id => id < 3, Even) == 1 && Loot.Choose(f => First([1, 2], f), null, null) == 1 && Loot.Choose(_ => 0, null, Even) == 0, "Boxes: what suits the way of fighting comes first, then what is new");
        int told = 0;
        for (int v = 0; v < 10; v++)
            for (int way = 0; way < 2 && Combat.HasMastery(v, 2); way++)
            {
                const int Box = 16778134; // item level 75
                int level = Items.UseOf(Box)!.Gear;
                if (!Equips.Worth(level).Any(i => Items.For(i, v) && !Equips.Suits(i, v, way)) || !Equips.Worth(level).Any(i => Items.For(i, v) && Equips.Suits(i, v, way))) continue;
                told++;
                for (int i = 0; i < 20; i++)
                {
                    var chest = Bag.From(new LuaTable().Set("level", (long)Levels.Last), v);
                    chest.Give(Box, 1);
                    var before = Equips.All.Where(chest.Owns).ToHashSet();
                    if (!Enumerable.Range(1, 24).Any(slot => chest.UseItem(Bag.Pack, slot, way) is not null)) Expect(false, $"Boxes: class {v} can open one");
                    int found = Equips.All.First(k => chest.Owns(k) && !before.Contains(k));
                    if (!Equips.Suits(found, v, way)) Expect(false, $"Boxes: {found} is not for way {way} of class {v}");
                }
            }
        Expect(true, $"Boxes: opened for {told} ways of fighting, always something that suits");
        foreach (var (box, worth) in new[] { (16786952, 15), (16786954, 35), (16786955, 50), (16786956, 60), (16778134, 75), (16778427, 75) })
        {
            var opener = Bag.From(null, 1);
            opener.Give(box, 1);
            int[] Of() => [.. Enumerable.Range(0, 200).Select(s => opener.At(Bag.Pack, s)?.Tid ?? 0)];
            Expect(Items.UseOf(box)?.Gear == worth && opener.UseItem(Bag.Pack, Array.IndexOf(Of(), box)) == 0 && opener.Count(box) == 0
                && Of().Count(t => Equips.Of(t)?.Level == worth && Items.For(t, 1)) == 1, $"Kiste {box} gibt ein Ausrüstungsteil der Stufe {worth}");
        }

        var bag = Bag.From(null, 1);
        int stack = Items.Of(Potion)!.Stack;
        Expect(bag.Loot(Potion, 1) == true, "Beute liegt in der Tasche");
        Expect(bag.Loot(Potion, stack * 30) == false && bag.Waiting == 1, "was keinen Platz hat, wartet");
        for (int i = 1; i < Bag.MostWaiting; i++) bag.Loot(Potion, stack);
        Expect(bag.Waiting == Bag.MostWaiting && bag.Loot(Potion, 1) is null && bag.Waiting == Bag.MostWaiting, "die Warteschlange hat eine Grenze");
        var bound = Bag.From(null, 1);
        Expect(bound.Loot(Potion, 1) == true && bound.Loot(Potion, 1, true) == true && bound.Offerable(1) is { Count: 1 } && bound.Offerable(2) is null && bound.Count(Potion) == 2, "gebundene Beute liegt neben freier und lässt sich nicht handeln");
        var later = bound.Loot(Potion, stack * 30, true) == false ? Bag.From(new LuaTable().Set("waiting", bound.Save()["waiting"]), 1, new LuaTable().Set("bound", bound.Rest()["bound"])) : null;
        Expect(later is { Waiting: 1 } && later.Loot(Potion, 1) is not null && later.At(Bag.Pack, 1) is { Tid: Potion } && later.Offerable(1) is null, "auch die, die gespeichert auf Platz gewartet hat");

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
        // Whose the lists are
        static Dictionary<object, object?> T(params (object, object?)[] all) => all.ToDictionary(x => x.Item1, x => x.Item2);
        var read = Content.LootLines(T((1L, T(("ID", 31L), ("scene_source", "1009*4:npc_id={1390,2677}#11009*5:npc_id={7}"))), (2L, T(("ID", 32L), ("scene_source", "1009*4:npc_id={1390}")))), T((31L, T(("tid", 31L)))));
        Expect(read.Count == 3 && read[(1009, 1390)][4].SequenceEqual([31]) && read[(1009, 2677)][4].Count == 1 && read[(11009, 7)][5].Count == 1, "Beute: Karte, Schwierigkeit und Gegner aus der Zeile des Clients, ohne Gegenstände, die es nicht gibt");

        // The game's own ones: every boss has its own list or that of a chest, at every difficulty with equipment
        var without = Dungeons.All.SelectMany(d => d.Value.Stops.Concat(d.Value.Hidden is { } hidden ? [hidden] : []).SelectMany(s => s.Bosses[0].Difficulties.Where(m => d.Value.Modes[m].Gear > 0)
            .Where(m => Items.ExactLoot(d.Key, Dungeons.ChestAt(s.Chests, m, d.Key)?.Tid ?? s.Direct, m).Length == 0).Select(m => $"{d.Key} {s.Bosses[0].Tid} {m}"))).ToArray();
        Expect(without.Length == 0, $"Beute: jeder Boss in jedem Dungeon hat auf jeder Schwierigkeit eine Liste ({string.Join(", ", without)})");
        Expect(Loot.Parse("{\"bosses\":{\"equipment\":2,\"stones\":0,\"other\":5}}").Gear.Chance == 50 && Loot.Parse("{\"boss\":{\"chance\":100}}").Progress.GatherMinutes == 0, "Beute: eine loot.json von früher geht noch");
    }

    /// <summary>A whole dungeon: every boss leaves a chest, three who take turns leave one, and at the end the dungeon and its secret boss do as well.</summary>
    static async Task Spoiled(string dir, Accounts accounts, CancellationToken all)
    {
        const int Cave = 1028, Hard = 3;
        var before = Loot.Now;
        Loot.Now = new() { Listed = new(), Common = new(), Gear = new() { Chance = 100 }, Extra = new(), Progress = new() { EnemyShare = 0 } };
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
            // Everything the server has said so far. Whoever sees a cutscene skips it.
            var shown = new List<LuaTable>(); // the finds on the screen (170)
            var came = new HashSet<long>();
            async Task Calm()
            {
                await p.Send(World.ClientTimeSync, new byte[13]);
                while (true)
                {
                    var f = await p.Next();
                    if (p.LastType == World.TimeSync) return;
                    if (p.LastType == World.SyncEnter) came.Add(BinaryPrimitives.ReadInt64LittleEndian(f));
                    if (p.LastType == 0 && Pickle.Unpack(f) is [170L, LuaTable finds]) shown.Add(finds);
                    if (p.LastType == 0 && Pickle.Unpack(f) is [289L, ..]) await Say(303, true);
                }
            }
            Task Step(double x, double y, double z) => Say(97, new LuaTable().Set("x", x).Set("y", y).Set("z", z));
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
            Game.OpenTime = 0;
            var boxes = new List<int>(); // the chests that came and were opened, in this order
            Enemy? Standing(int tid) => game.FightForTest.On(scene).FirstOrDefault(e => e.Npc.Tid == tid);
            // What comes for somebody who has fallen: his chests, once their cutscene is over
            async Task<bool> After(int tid, int chests)
            {
                for (int i = 0; i < 100 && Standing(tid) is null; i++) { await Calm(); await Task.Delay(100, all); } // some only come when the one before has fallen
                if (Standing(tid) is not { } boss) return false;
                var (x, y, z) = (boss.Npc.X, boss.Npc.Y, boss.Npc.Z);
                game.FightForTest.Slay(boss.Npc.Uid, pid);
                for (int i = 0, opened = 0; i < 150 && opened < chests; i++)
                {
                    if (game.ChestsForTest(scene).MinBy(c => c.Uid) is not { } chest) { await Step(x, y, z); await Calm(); await Task.Delay(100, all); continue; }
                    await Step(chest.X, chest.Y, chest.Z);
                    await Say(11, chest.Uid);
                    await Calm();
                    await Task.Delay(100, all);
                    if (game.ChestsForTest(scene).Any(c => c.Uid == chest.Uid)) continue;
                    boxes.Add(chest.Tid);
                    opened++;
                }
                return true;
            }
            bool walked = true;
            foreach (var (tid, chests) in new[] { (5663, 1), (5665, 1), (7790, 0), (7791, 0), (7792, 2) }) walked &= await After(tid, chests);
            Expect(walked && boxes.SequenceEqual([10000273, 10000274, 10000279, 10000268]), $"Beute: jeder Boss lässt eine Kiste da, drei nacheinander eine, wenn der letzte fällt, und mit 100 Prozent kommt die für den Dungeon ({string.Join(' ', boxes)})");
            // The white door that leads out (80), and those who mourn there, wait for the secret boss as well
            long door = Dungeons.GateNumber(Cave, 2);
            var last = Quests.On(Cave).Where(n => n.Tid is 80 or 5761 && Dungeons.StopOf(Cave, n.Uid) != 0 && !Dungeons.IsExit(Cave, n.Uid)).ToArray();
            Expect(last.Length == 2 && last.Any(n => n.Uid == door && n.Tid == 80) && !last.Any(n => came.Contains(n.Uid)), "Dungeon: das Portal hinaus und wer nach dem letzten Kampf kommt fehlen, solange noch jemand zu besiegen ist");
            Expect(await After(5666, 1) && boxes[^1] == 10000275 && Standing(5666) is null, $"Beute: danach kommt der geheime Boss, einmal, und hat seine eigene ({string.Join(' ', boxes)})");
            var bag = game.BagForTest(pid)!;
            long today = Loot.Period(Dungeons.All[Cave].Modes[Hard].Refresh, DateTime.Now);
            Expect(boxes.Distinct().Count() == 5 && boxes.All(b => bag.Claimed(Cave, Hard, b, today)), "Beute: jede zählt einmal");
            Expect(shown.Count > 0 && shown.All(s => s["npc_id"] is long from && boxes.Contains((int)from) && s["team"] is LuaTable && s["solo"] is LuaTable { Array.Count: > 0 } solo
                && solo.Array.All(i => i is LuaTable t && t["tid"] is long item && Items.Of((int)item) is not null && t["num"] is > 0L)), $"Beute: was in einer Kiste war, erscheint auf dem Bildschirm (170, {shown.Count} mal)");
            var way = last.First(n => n.Uid == door);
            for (int i = 0; i < 40 && !came.Contains(door); i++) { await Calm(); await Task.Delay(100, all); }
            await Step(way.X, way.Y, way.Z);
            await Say(11, door);
            Expect(last.All(n => came.Contains(n.Uid)) && ((LuaTable)(await Get(772))[2]!)["scene_tid"] is not 1028L, "Dungeon: danach stehen sie da, und ein Klick auf das Portal führt hinaus");
            await p.Send(World.ClientEnter, new byte[21]);
            await Calm();

            // Raid bosses have whole pieces, those of the dungeons only boxes.
            var raid = Dungeons.All.Where(d => d.Value.Raid).SelectMany(d => d.Value.Modes.Where(m => m.Value.Gear > 0).Select(m => (Map: d.Key, Mode: m.Key, Stop: d.Value.Stops[0])))
                .First(r => r.Stop is { Direct: > 0, Bosses.Length: 1 } && Loot.Now.GearOf(r.Map, r.Mode, r.Stop.Direct, 3) is var piece && Items.IsEquip(piece));
            await Calm(); // the server reads the same bag while the character arrives
            foreach (int slot in Enumerable.Range(1, 24)) if (bag.At(Bag.Pack, slot) is { } old) bag.Remove(old.Tid, old.Count);
            await Say(115, 0, $"!dungeon {raid.Map} {raid.Mode}");
            scene = (int)(long)((LuaTable)(await Get(772))[2]!)["scene_uid"]!;
            await p.Send(World.ClientEnter, new byte[21]);
            await Calm();
            boxes.Clear();
            await After(raid.Stop.Bosses[0].Tid, 0);
            int[] Slots() => [.. Enumerable.Range(1, 24).Where(slot => bag.At(Bag.Pack, slot) is not null)];
            bool Gear(int slot) => Items.IsEquip(bag.At(Bag.Pack, slot)!.Value.Tid);
            var at = raid.Stop.Bosses[0].Place;
            for (int i = 0; i < 50 && !Slots().Any(Gear); i++) { await Step(at[0], at[1], at[2]); await Calm(); await Task.Delay(100, all); }
            Expect(game.ChestsForTest(scene).Length == 0, "Beute: große Dungeons haben keine Kisten, da liegt sie gleich in der Tasche");
            Expect(Slots() is { Length: > 0 } slots && slots.Any(Gear) && slots.All(slot => Gear(slot) == bag.Offerable(slot) is null), $"Beute: Ausrüstung eines Raidbosses ist gebunden ({Slots().Count(Gear)} Stück), Steine nicht");
        }
        finally { stop.Cancel(); Loot.Now = before; }
    }
}
