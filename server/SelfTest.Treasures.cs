using System.Net;
using System.Net.Sockets;

namespace CloudriseReborn;

/// <summary>Treasure maps: buying them, surveying, digging, reset, discard, what the finds sell for, and what is kept.</summary>
static partial class SelfTest
{
    static async Task<bool> TreasurePart()
    {
        var dir = Path.Combine(Path.GetTempPath(), "cloudrise-selftest-" + Guid.NewGuid().ToString("N"));
        using var stop = new CancellationTokenSource(TimeSpan.FromSeconds(90));
        try
        {
            Directory.CreateDirectory(dir);
            TreasureRules();
            await TreasureHunt(dir, new Accounts(dir), stop.Token);
            Console.WriteLine("Teil Schatzkarten bestanden");
            return true;
        }
        catch (Exception e) { Console.WriteLine("Teil Schatzkarten FEHLGESCHLAGEN: " + e); return false; }
        finally { stop.Cancel(); if (Directory.Exists(dir)) try { Directory.Delete(dir, true); } catch (IOException) { } }
    }

    static void TreasureRules()
    {
        foreach (int map in Treasures.Maps) Program.Log($"Treasure map {map}: {Treasures.PlacesOn(map).Length} places");
        Expect(Treasures.Maps.Count == 15 && Treasures.Maps.All(m => Treasures.PlacesOn(m).Length >= 8), "Treasure: every map has places to dig");
        var off = Treasures.Maps.SelectMany(m => Treasures.PlacesOn(m).Select(p => (Map: m, P: p, Off: Floor.At(m, p[0], p[1], p[2]) - p[2]))).Where(p => Math.Abs(p.Off) > 150).ToArray();
        Expect(off.Length == 0, "Treasure: all places are on the ground" + string.Concat(off.Take(5).Select(o => $", map {o.Map} at {o.P[0]:0}, {o.P[1]:0} off {o.Off:0}")));
        var sellers = Treasures.Merchants.Select(m => (m.Map, m.Npc, At: Shops.On(m.Map).FirstOrDefault(s => s.Shop == Treasures.Shop).Npc)).ToArray();
        foreach (var s in sellers) Program.Log($"Academy on map {s.Map}: {s.Npc} at {s.At?.X:0}, {s.At?.Y:0}, {s.At?.Z:0} ({s.At?.From})");
        Expect(sellers.All(s => s.At?.Tid == s.Npc) && sellers[0].At is { From: "scene" or "guide" } known && Math.Abs(known.X + 8536) < 150 && Math.Abs(known.Y - 8276) < 150, "Treasure: the academy has a merchant on every map, the one of map 14 at the original place");
        Expect(Treasures.LevelOf(0) == 1 && Treasures.LevelOf(1000) == 2 && Treasures.LevelOf(long.MaxValue) == 12 && Treasures.SurveyTime(1, 0) == 5000 && Treasures.SurveyTime(3, 0) == 7000 && Treasures.SurveyTime(1, 1000) == 4750
            && Treasures.ResetsOf(0) == 5 && Treasures.ResetsOf(26000) == 6 && Treasures.LimitOf(3, 0) == 5 && Treasures.LimitOf(3, 45000) == 6 && Treasures.LimitOf(2, 0) == 0, "Compass: twelve levels as the client lists them");

        // What the client pays for finds, and that nothing can be sold for more than it costs
        Expect(Treasures.SaleOf(16777764) == new Treasures.Sale(Treasures.Coin, 5, 49, 2) && Treasures.SaleOf(16777805) == new Treasures.Sale(Treasures.Coin, 20, 49, 4) && Treasures.SaleOf(16777462) is null, "Treasure: fragments sell for coins and reputation");
        var all = new[] { 1, 2, 3, 11, 21, 22, 23, 24, 25, 26, 33, 35, 37, 38, 42, 43, 47, 48, 51, 57, 60, 61, 504, 505, 506, 540, 1316, 1317, 1318, 1319 };
        var gain = all.SelectMany(s => Shops.GoodsOf(s).Select(g => (Shop: s, Item: g, Sale: Treasures.SaleOf(g)))).Where(x => x.Sale is not null).ToArray();
        Expect(gain.Length == 0, "Treasure: no merchant sells what another one exchanges" + string.Concat(gain.Take(8).Select(x => $", {x.Item} in {x.Shop} for {x.Sale}")));

        var bag = Bag.From(null, 1);
        bag.Pay(100_000);
        Expect(Treasures.Buy(bag, 16784211, 5, 14) is null && bag.Maps().Length == 5 && bag.Maps().All(m => m.Scene == 14 && !m.Open) && bag.Maps().Select(m => m.Uid).Distinct().Count() == 5, "Treasure: maps of the place they are bought on");
        long money = bag.Money;
        Expect(Treasures.Buy(bag, 16784211, 1, 14) is not null && Treasures.Buy(bag, 16784211, 1, 2) is not null && bag.Money == money && bag.Maps().Length == 5, "Treasure: not more than the client allows, and none where there is no treasure");
        Expect(Treasures.Buy(bag, 16777463, 1, 14) is not null, "Treasure: a better map needs its token");
        bag.Give(16778038, 1); bag.Give(Treasures.Coin, 20);
        Expect(Treasures.Buy(bag, 16777463, 1, 14) is null && bag.Count(16778038) == 0 && bag.Count(Treasures.Coin) == 0, "Treasure: token and coins pay for it");
        while (Treasures.Buy(bag, 16781200, 1, 14) is null) ;
        Expect(bag.Maps().Count(m => m.Scene is 3 or 4 or 14) is 16 or 17, "Treasure: the cities are full after sixteen");
        var one = bag.Maps()[0] with { Open = true, Marked = true, Bonus = Treasures.Bonus.Quality };
        bag.PutMap(one);
        bag.CountMapReset(700); bag.CompassExperience += 1200;
        var kept = Bag.From(bag.Save(), 1);
        Expect(kept.Maps().SequenceEqual(bag.Maps()) && kept.Maps()[0] == one && kept.MapResets(700) == 1 && kept.MapResets(701) == 0 && kept.CompassExperience == 1200, "Treasure: maps, resets and the compass are saved");

        foreach (var m in Treasures.Maps.SelectMany(scene => Enumerable.Range(0, 30).Select(i => new Treasures.Map(i + 1, scene, 0, i))))
            if (Treasures.Picture(m, 0.03) is var (x, y, ratio) && (ratio is < 0.125 or > 2 || Math.Max(Math.Abs(x - m.Place[0]), Math.Abs(y - m.Place[1])) > Treasures.SideOf(ratio) / 2 || Treasures.Picture(m, 0.03) != (x, y, ratio)))
                Expect(false, "Treasure: the place lies within the square the map shows, and that stays the same");
        var random = new Random(1);
        for (int kind = 0; kind < Treasures.Kinds.Length; kind++)
        {
            var finds = Enumerable.Range(0, 2000).Select(i => Treasures.Open(new(1, 14, kind, 0), 0, random)).ToArray();
            Expect(finds.All(f => f.Count > 0 && f.All(i => Items.Of(i.Item) is not null)) , $"Treasure: map {kind} always holds something the server knows");
            Program.Log($"Treasure map {kind}: {finds.SelectMany(f => f).Sum(f => (Treasures.SaleOf(f.Item)?.Count ?? 0) * f.Count) / 2000.0:0.0} coins on average");
        }
    }

    static async Task TreasureHunt(string dir, Accounts accounts, CancellationToken all)
    {
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(all);
        var game = new Game(dir, accounts);
        var listener = new TcpListener(IPAddress.Loopback, 0);
        var serve = Program.Serve(listener, game, stop.Token);
        _ = game.RunWorld(stop.Token);
        var at = (IPEndPoint)listener.LocalEndpoint;
        const string Script = "scripts/system_modules/archaeology/mysterious_treasure_map_event.lua";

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
                if (p.LastType == 0) said.Add(Pickle.Unpack(f)); else if (f.Length >= 8) frames.Add((p.LastType, BitConverter.ToInt64(f)));
            }
        }
        static async Task<(List<object?[]> Said, List<(int Type, long Id)> Frames)> Do(Peer p, params object?[] m) { await Say(p, m); return await Until(p); }
        // Everything until the cast bar closes. Null if none was shown.
        async Task<(bool Done, List<object?[]> Said, List<(int Type, long Id)> Frames)?> Work(Peer p, params object?[] m)
        {
            var (said, frames) = await Do(p, m);
            if (!said.Any(x => x[0] is 519L)) return null;
            for (int i = 0; i < 100 && !said.Any(x => x[0] is 544L); i++) { await Task.Delay(30, all); var (more, moved) = await Until(p); said.AddRange(more); frames.AddRange(moved); }
            return (said.Any(x => x is [544L, true, ..]), said, frames);
        }
        static async Task<(List<object?[]> Said, List<(int Type, long Id)> Frames)> Arrive(Peer p) { await Get(p, 772); await p.Send(World.ClientEnter, new byte[21]); return await Until(p); }
        static bool Hears(List<object?[]> said, string part) => said.Any(m => m[0] is 378L && m[3] is string s && s.Contains(part, StringComparison.Ordinal));
        static LuaTable? Values(List<object?[]> said) => said.LastOrDefault(m => m is [744L, _, LuaTable v, ..] && v["\0\0TreasureMapSystem.nResetNum"] is not null)?[2] as LuaTable;
        static long[] Listed(LuaTable? v, int scene) => [.. ((v?["\0\0TreasureMapItemList." + scene] as LuaTable)?.Array ?? []).Cast<long>()];
        async Task<(Peer P, TcpClient Tcp, long Pid)> Join(string name, bool admin, long pid = 0)
        {
            accounts.SetPassword(name, "ein gutes Wort", admin);
            var (p, tcp, _) = await Enter(at, accounts.Issue(accounts.Find(name)!, IPAddress.Loopback), name, all);
            p.WithBounties = p.WithMall = true;
            if (pid == 0)
            {
                await Say(p, 304, new LuaTable().Set("prop_base_name", name).Set("prop_base_vocation", 1).Set("prop_base_skeleton", 1));
                pid = (long)((LuaTable)(await Get(p, 628))[1]!)["pid"]!;
            }
            await Say(p, 10, pid);
            return (p, tcp, pid);
        }

        double scale = Game.CastScale;
        Game.CastScale = 0.02;
        try
        {
            var (guide, tcpGuide, _) = await Join("Lotsin", true);
            using var closing = tcpGuide;
            await Arrive(guide);
            var (a, tcp, pid) = await Join("Schatzsucher", false);
            var first = await Arrive(a);
            Expect(Values(first.Said) is { } none && Treasures.Maps.All(m => Listed(none, m).Length == 0) && first.Said.Any(m => m is [587L, LuaTable list, ..] && list.Array.Any(x => x is LuaTable t && t.Array is [long id, ..] && id == Treasures.Compass)), "Treasure: no maps at first, but the compass");
            // The administrator goes ahead and calls the other one
            async Task<(List<object?[]> Said, List<(int Type, long Id)> Frames)> Lead(double x, double y, double z)
            {
                await Say(guide, 97, new LuaTable().Set("x", x).Set("y", y).Set("z", z));
                await Do(guide, 115, 0, "!summon Schatzsucher");
                return await Arrive(a);
            }

            var npc = Shops.On(14).Single(m => m.Shop == Treasures.Shop).Npc;
            await Say(guide, 115, 0, $"!npc {npc.Tid}");
            await Arrive(guide);
            await Do(guide, 115, 0, "!money 100000 Schatzsucher");
            await Lead(npc.X, npc.Y, npc.Z);
            var goods = ((LuaTable)((LuaTable)(await Do(a, 11, npc.Uid)).Said.Single(m => m[0] is 606L)[1]!)["goods"]!).Array.Cast<LuaTable>().ToArray();
            LuaTable Row(int tid) => goods.Single(g => Equals(g["tid"], (long)tid));
            var better = Row(16777464);
            Expect(goods.Length == 7 && Row(16784211)["price"] is long and > 0 && Row(16784211)["currency1_tid"] is null && Equals(better["currency1_tid"], 16778039L) && Equals(better["currency2_tid"], (long)Treasures.Coin) && Equals(better["currency2_count"], 40L)
                && Equals(Row(16778098)["currency1_tid"], 16778100L), "Treasure: green maps for money, better ones for tokens and coins, boxes for links");
            Task<(List<object?[]> Said, List<(int Type, long Id)> Frames)> Buy(int tid, int count) => Do(a, 29, npc.Uid, Treasures.Shop, Row(tid)["id"], count, -1, new LuaTable());
            var bought = (await Buy(16784211, 3)).Said;
            long[] mine = Listed(Values(bought), 14);
            string Info(long uid, string what) => $"\0\0TreasureMapItemInfo.{uid}.{what}";
            Expect(mine.Length == 3 && bought.Any(m => m is [744L, _, _, _, LuaTable e, ..] && e["AddTreasureMapItemCVEvent|\0\0TreasureMapItemList.14"] is true) && Values(bought)![Info(mine[0], "bUnseal")] is false
                && Values(bought)![Info(mine[0], "szItemTID")] is "1_6995" && Values(bought)![Info(mine[0], "fFakeX")] is null, "Treasure: three new maps, where they lead is not told yet");
            Expect(Hears((await Buy(16784211, 3)).Said, "cannot have more"), "Treasure: the limit of the place counts");

            // Surveying needs a Dragonstar
            var away = Treasures.PlacesOn(14)[0];
            await Lead(away[0], away[1], away[2]);
            var far = (await Do(a, 85, Treasures.Compass)).Said;
            Expect(Hears(far, "at a Dragonstar") && Values(far) is null, "Compass: no survey away from a Dragonstar");
            await Say(guide, 115, 0, "!map 14");
            await Arrive(guide);
            await Do(guide, 115, 0, "!summon Schatzsucher");
            await Arrive(a);
            var surveyed = await Work(a, 85, Treasures.Compass);
            var open = surveyed is null ? null : Values(surveyed.Value.Said);
            Expect(open is not null && mine.All(u => open[Info(u, "bUnseal")] is true && open[Info(u, "fFakeX")] is double) && mine.All(u => surveyed!.Value.Frames.Contains((World.SyncEnter, 8_000_000 + u))), "Compass: all maps of the place are surveyed, their chests are there");
            Expect(!(await Until(guide)).Frames.Any(f => f.Id > 8_000_000 && f.Id < 8_900_001), "Treasure: nobody else sees the chests");
            Expect(Values((await Do(a, 467, Script, "MarkTreasureMap", 14, mine[0])).Said)![Info(mine[0], "bMarkedOnMap")] is true, "Treasure: marked on the map");

            // Digging: not from afar, once, then the map is gone
            Treasures.Map Saved(long uid) => Treasures.Map.From((int)uid, 14, Ask(dir, $"SELECT period FROM character_dungeon_loot WHERE character_id = {pid} AND difficulty = -70 AND source = {uid}"));
            for (int i = 0; i < 60 && !Saved(mine[0]).Marked; i++) await Task.Delay(50, all);
            var spot = Saved(mine[0]).Place;
            long chest = 8_000_000 + mine[0];
            await Lead(spot[0] + 800, spot[1], spot[2]);
            Expect(await Work(a, 11, chest) is null, "Treasure: too far away to dig");
            var there = await Lead(spot[0], spot[1], spot[2]);
            Expect(there.Frames.Count(f => f.Type == World.SyncEnter && mine.Contains(f.Id - 8_000_000)) == 3, "Treasure: the chests are there again after a journey");
            var dug = await Work(a, 11, chest);
            Expect(dug is { Done: true } && Listed(Values(dug.Value.Said), 14).SequenceEqual(mine[1..]) && dug.Value.Said.Any(m => m[0] is 12L) && dug.Value.Said.Any(m => m is [558L, long compass, 1L, 20L] && compass == Treasures.Compass), "Treasure: dug up, the map is gone, the compass has learned");
            Expect(await Work(a, 11, chest) is null, "Treasure: nothing the second time");

            // The merchant takes the finds
            var found = dug!.Value.Said.Where(m => m[0] is 12L).SelectMany(m => ((LuaTable)m[1]!).Array).OfType<LuaTable>().Where(n => n["crt"] is LuaTable).ToArray();
            var piece = found.First(n => Treasures.SaleOf((int)(long)((LuaTable)n["crt"]!)["tid"]!) is { Faction: Treasures.Faction });
            await Lead(npc.X, npc.Y, npc.Z);
            var sold = (await Do(a, 158, npc.Uid, Treasures.Shop, ((LuaTable)piece["crt"]!)["uid"], piece["slot"])).Said;
            Expect(sold.Where(m => m[0] is 12L).SelectMany(m => ((LuaTable)m[1]!).Array).OfType<LuaTable>().Any(n => n["crt"] is LuaTable t && Equals(t["tid"], (long)Treasures.Coin)) && sold.Any(m => Equals(m[0], (long)Reputations.Changed)), "Treasure: a fragment sells for coins and reputation");

            // Another place for a map, five times a day
            int before = Saved(mine[1]).Spot;
            for (int i = 1; i <= 5; i++) Expect(Equals(Values((await Do(a, 467, Script, "ResetTreasureMap", 14, mine[1])).Said)!["\0\0TreasureMapSystem.nResetNum"], (long)i), $"Treasure: reset {i}");
            Expect(Hears((await Do(a, 467, Script, "ResetTreasureMap", 14, mine[1])).Said, "more maps today"), "Treasure: no sixth reset");
            Expect(Listed(Values((await Do(a, 467, Script, "DiscardTreasureMap", 14, mine[2])).Said), 14).SequenceEqual([mine[1]]), "Treasure: discarded");
            Expect(Values((await Do(a, 467, Script, "DiscardTreasureMap", 14, mine[2])).Said) is null, "Treasure: gone maps cannot be used any more");

            // A box for five maps of the place
            await Do(guide, 115, 0, "!item 16778098 1 Schatzsucher");
            var box = (await Until(a)).Said.Where(m => m[0] is 12L).SelectMany(m => ((LuaTable)m[1]!).Array).OfType<LuaTable>().Single(n => n["crt"] is LuaTable);
            Task<(List<object?[]> Said, List<(int Type, long Id)> Frames)> Unpack() => Do(a, 502, ((LuaTable)box["crt"]!)["uid"], box["loc"], box["slot"]);
            Expect(Hears((await Unpack()).Said, "no room for 5"), "Treasure: the box stays closed without room");
            await Do(a, 467, Script, "DiscardTreasureMap", 14, mine[1]);
            var five = Listed(Values((await Unpack()).Said), 14);
            Expect(five.Length == 5 && !five.Intersect(mine).Any(), "Treasure: a box gives five maps");

            // After a new login
            await Say(guide, 115, 0, "!map 14");
            await Arrive(guide);
            await Do(guide, 115, 0, "!summon Schatzsucher");
            await Arrive(a);
            Expect(await Work(a, 85, Treasures.Compass) is { Done: true }, "Compass: the five are surveyed as well");
            Expect(await Work(a, 85, Treasures.Compass) is null, "Compass: with nothing left to survey it is only switched on and off");
            // A set for treasure hunters: the sixth piece shows the place on the map more exactly, without one it is as before
            await Do(guide, 115, 0, "!level 40 Schatzsucher");
            object? Ratio(List<object?[]> said) => Values(said)?[Info(five[0], "fMapRatio")];
            var suit = PiecesOf(Suites.Data.Sets.First(s => s.Value.Any(b => b.Gives.ContainsKey("prop_num_rat_treasure_accurate"))).Key, 1);
            var ratios = new List<object?>();
            (long Uid, object? Slot) sixth = default;
            foreach (var (tid, slot) in suit)
            {
                await Do(guide, 115, 0, $"!item {tid} 1 Schatzsucher");
                var made = (await Until(a)).Said.Where(m => m[0] is 12L).SelectMany(m => ((LuaTable)m[1]!).Array).OfType<LuaTable>().Last(n => n["crt"] is LuaTable t && Equals(t["tid"], (long)tid));
                sixth = ((long)((LuaTable)made["crt"]!)["uid"]!, made["slot"]);
                ratios.Add(Ratio((await Do(a, 258, sixth.Uid, Bag.Pack, sixth.Slot, Bag.FirstSet, slot)).Said));
            }
            var off = Ratio((await Do(a, 258, sixth.Uid, Bag.FirstSet, suit[^1].Slot, Bag.Pack, sixth.Slot)).Said);
            Expect(suit.Length == 6 && ratios[..5].All(r => r is null) && ratios[5] is double or long && off is double or long && !Equals(ratios[5], off), $"Treasure: a set shows the place more exactly ({ratios[5]}, without {off})");
            tcp.Close();
            await Task.Delay(300, all);
            var (again, tcpAgain, _) = await Join("Schatzsucher", false, pid);
            using var closingAgain = tcpAgain;
            var back = await Arrive(again);
            Expect(Listed(Values(back.Said), 14).SequenceEqual(five) && Values(back.Said)![Info(five[0], "bUnseal")] is true && back.Frames.Count(f => f.Type == World.SyncEnter && five.Contains(f.Id - 8_000_000)) == 5
                && !back.Frames.Any(f => f.Id == chest) && Equals(Values(back.Said)!["\0\0TreasureMapSystem.nResetNum"], 5L), "Treasure: after a new login the maps are kept, the dug one is gone");
        }
        finally { Game.CastScale = scale; }
        stop.Cancel();
        await serve;
        await game.Closed(TimeSpan.FromSeconds(3));
    }
}
