namespace CloudriseReborn;

/// <summary>The merchants for Dew coins and the currencies of the world bosses.</summary>
static partial class SelfTest
{
    static async Task CoinTrading(Peer c)
    {
        async Task<object?[]> Get(long id) { while (true) if (await c.Next() is var p && c.LastType == 0 && Pickle.Unpack(p) is var m && Equals(m[0], id)) return m; }
        async Task<List<object?[]>> Do(params object?[] m)
        {
            await c.Send(0xFF, Pickle.Pack(m));
            await c.Send(World.ClientTimeSync, new byte[13]);
            var said = new List<object?[]>();
            while (true)
            {
                var f = await c.Next();
                if (c.LastType == World.TimeSync) return said;
                if (c.LastType == 0) said.Add(Pickle.Unpack(f));
            }
        }
        const int Map = 14;
        var all = Shops.On(Map).Where(m => Shops.CurrencyOf(m.Shop) is not (0 or Shops.Attendance or Shops.Writ or Treasures.Coin)).ToDictionary(m => m.Shop, m => m.Npc);
        Expect(all.Keys.Order().SequenceEqual([11, 37, 51, 506, 540]) && all[51] is { Tid: 2836, X: 187, Y: 6928 } && all[37] is { Tid: 7589, X: 187, Y: 9209 }, "Münzhändler: alle fünf stehen dort, wo der Client sie nennt");
        Expect(all.Keys.All(s => Shops.GoodsOf(s) is { Length: > 0 } goods && goods.All(g => Items.Of(g) is not null && Shops.CoinPrice(g, Shops.CurrencyOf(s)) > 0)), "Münzhändler: jeder hat Waren mit Preis");
        Expect(all.Values.All(n => Math.Abs(Floor.At(Map, n.X, n.Y, n.Z) - n.Z) < 30), "Münzhändler: sie stehen auf dem Boden");
        // The ordinary merchants stand where the guide of the client says. Only the two it leaves out join the guild manager, each with room of his own.
        var plain = Shops.On(Map).Where(m => Shops.CurrencyOf(m.Shop) == 0 && Shops.FactionOf(m.Shop) == 0).Select(m => m.Npc).ToArray();
        var guild = plain.Single(n => n.Tid == 2019);
        foreach (var n in plain) Program.Log($"Merchant {n.Tid} at {n.X:0}, {n.Y:0}, {n.Z:0} ({n.From}), {Math.Sqrt(Math.Pow(n.X - guild.X, 2) + Math.Pow(n.Y - guild.Y, 2)):0} from the guild manager, floor {Floor.At(Map, n.X, n.Y, n.Z):0}");
        Expect(plain.Length >= 10 && plain.All(n => Math.Abs(Floor.At(Map, n.X, n.Y, n.Z) - n.Z) < 30) && plain.Where(n => n.From == "guide").Select(n => n.Tid).Order().SequenceEqual([2019, 2036, 2039, 2040, 2041, 2044, 2047, 2048])
            && plain.Single(n => n.Tid == 2044) is { X: -10682, Y: -10689 }, "Merchants: eight of map 14 stand at their original place");
        Expect(plain.Where(n => n.From == "hand").ToArray() is { Length: 2 } others && others.All(n => Math.Pow(n.X - guild.X, 2) + Math.Pow(n.Y - guild.Y, 2) < 600 * 600 && Math.Abs(n.Z - guild.Z) < 100), "Merchants: the two without a known place stand next to the guild manager");
        Expect(plain.Concat(all.Values).ToArray() is var together && together.All(a => together.All(b => a == b || Math.Pow(a.X - b.X, 2) + Math.Pow(a.Y - b.Y, 2) > 250 * 250)), "Merchants: none of them stands in another");
        Expect(Shops.On(2).All(m => m.Npc.From != "hand"), "Merchants: other maps keep theirs around the travel point");
        Expect(Shops.On(2).Single(m => m.Npc.Tid == 3507).Npc is { From: "guide", X: -4795, Y: 2669 } && Shops.On(13).Single(m => m.Npc.Tid == 4566).Npc is { From: "guide", X: -10150, Y: 18686 }, "Merchants: known places count on every map");
        Expect(Mall.All[616].Tab != 3 && Shops.CoinPrice(16793099, Shops.DewCoin) > Shops.CoinPrice(16792832, Shops.DewCoin), "Münzhändler: Waffen kosten mehr als Kleidung");

        // In memory: everything or nothing
        var bag = Bag.From(null, 1);
        bag.Give(Shops.DewCoin, 100);
        bag.Pay(5000);
        int scroll = Shops.GoodsOf(51).First(t => Crafting.ScrollOf(t) != 0);
        Expect(!bag.Buy(scroll, 1, Shops.DewCoin, 101) && !bag.Buy(scroll, 1, Shops.Token, 1) && !bag.Buy(scroll, 1, Shops.DewCoin, 0) && bag.Count(Shops.DewCoin) == 100 && bag.Count(scroll) == 0, "Münzhändler: zu wenig Münzen kaufen nichts");
        Expect(bag.Buy(scroll, 1, Shops.DewCoin, 60) && bag.Count(Shops.DewCoin) == 40 && bag.Count(scroll) == 1 && bag.Money == 5000, "Münzhändler: Münzen statt Geld");
        Expect(!bag.Buy(scroll, 999, Shops.DewCoin, 1) && bag.Count(Shops.DewCoin) == 40, "Münzhändler: ohne Platz bleiben die Münzen");

        var was = Config.Now.Merchants;
        try
        {
            Rule(r => r with { Merchants = new() { Enabled = false } });
            Expect(!Shops.On(Map).Any(m => all.ContainsKey(m.Shop)) && !Shops.Sells(Map, 2836) && Shops.Sells(Map, 2036), "Münzhändler: abschaltbar");
            Rule(r => r with { Merchants = new() { Prices = 2 } });
            Expect(Shops.CoinPrice(scroll, Shops.DewCoin) == 120, "Münzhändler: Preise einstellbar");
        }
        finally { Rule(r => r with { Merchants = was }); }

        // Over the connection
        var npc = all[51];
        await c.Send(0xFF, Pickle.Pack(115, 0, $"!npc {npc.Tid}")); await Get(772); await c.Send(3, new byte[21]); await Get(546);
        var open = (await Do(11, npc.Uid)).Single(m => Equals(m[0], 606L));
        var goods = ((LuaTable)((LuaTable)open[1]!)["goods"]!).Array.Cast<LuaTable>().ToArray();
        LuaTable Row(int tid) => goods.Single(g => Equals(g["tid"], (long)tid));
        const int Robe = 16792833, Clothes = 617;
        int price = Shops.CoinPrice(Robe, Shops.DewCoin);
        Expect(Equals(open[3], 51L) && goods.All(g => Equals(g["price"], 0L) && Equals(g["currency1_tid"], (long)Shops.DewCoin) && g["currency1_count"] is long and > 0) && Equals(Row(Robe)["currency1_count"], (long)price), "Münzhändler: der Laden zeigt Preise in Taumünzen");
        Task<List<object?[]>> Buy(int tid, int count = 1, int shop = 51, long? uid = null) => Do(29, uid ?? npc.Uid, shop, Row(tid)["id"], count, -1, new LuaTable().Set("price", 0).Set("tid1", Shops.DewCoin).Set("count1", 0));
        static bool Changed(List<object?[]> said) => said.Any(m => Equals(m[0], 12L));
        Expect(!Changed(await Buy(Robe)), "Münzhändler: ohne Münzen gibt es nichts");
        await Do(115, 0, $"!item {Shops.DewCoin} {price * 2}");
        Expect(!Changed(await Buy(Robe, 2)) && !Changed(await Buy(Robe, 1, 37)) && !Changed(await Buy(Robe, 1, 37, all[37].Uid)), "Münzhändler: Kleidung nur einmal, und nur beim Händler vor einem");
        var news = (await Buy(Robe)).Where(m => Equals(m[0], 12L)).SelectMany(m => ((LuaTable)m[1]!).Array).OfType<LuaTable>().ToArray();
        var bought = news.Single(n => n["crt"] is LuaTable t && Equals(t["tid"], (long)Robe));
        Expect(news.Any(n => Equals(n["add"], (long)-price)), "Münzhändler: gekauft und mit Münzen bezahlt");
        var made = (LuaTable)bought["crt"]!;
        var worn = await Do(502, made["uid"], bought["loc"], bought["slot"]);
        Expect(worn.Any(m => Equals(m[1], (long)Clothes)) && Changed(worn), "Münzhändler: benutzte Kleidung kommt in die Garderobe");
        Expect(!Changed(await Buy(Robe)), "Münzhändler: was man hat, kauft man nicht noch einmal");

        // The shop for the days of attendance
        var (clerk, _) = Shops.On(Map).Single(m => m.Shop == 60);
        Expect(clerk is { Tid: 2075, X: -7850, Y: -6821 } && Shops.GoodsOf(60).Length == 3 && Shops.GoodsOf(60).Contains(SignIn.Bell) && Shops.GoodsOf(60).All(g => Shops.CoinPrice(g, Shops.Attendance) is > 0 and < 100), "Merchants: the shop for attendance stands at its original place");

        await ArenaTrading(c, Do, Get);

        // The merchants of the factions: at their original places, for reputation and money
        var friends = Enumerable.Range(1, 3100).SelectMany(map => Shops.On(map).Where(m => Shops.FactionOf(m.Shop) != 0 && Shops.CurrencyOf(m.Shop) == 0).Select(m => (Map: map, m.Npc, m.Shop))).ToArray();
        foreach (var f in friends) Program.Log($"Merchant {f.Npc.Tid} on map {f.Map} at {f.Npc.X:0}, {f.Npc.Y:0}, {f.Npc.Z:0} ({f.Npc.From}), shop {f.Shop}, faction {Shops.FactionOf(f.Shop)}, goods {string.Join(" ", Shops.GoodsOf(f.Shop))}, floor {Floor.At(f.Map, f.Npc.X, f.Npc.Y, f.Npc.Z):0}");
        Expect(friends.Length == 16 && friends.Select(f => Shops.FactionOf(f.Shop)).Distinct().Count() == 16 && friends.All(f => f.Npc.From == "guide" && Shops.GoodsOf(f.Shop).Length > 0 && Reputations.Factions.ContainsKey(Shops.FactionOf(f.Shop))), "Merchants: sixteen factions sell something where the client says");
        Expect(friends.All(f => Math.Abs(Floor.At(f.Map, f.Npc.X, f.Npc.Y, f.Npc.Z) - f.Npc.Z) < 100), "Merchants: all of them stand on the ground");
        Expect(friends.All(f => Shops.GoodsOf(f.Shop).All(g => !Shops.ReputationScrolls.Contains(g))), "Merchants: what they sell the food merchants do not");
        await Do(115, 0, "!level 73");
        var (_, mayor, city) = friends.Single(f => Shops.FactionOf(f.Shop) == 52);
        var listed = (LuaTable)(await Do(141, 52, new LuaTable())).Single(m => Equals(m[0], 550L) && Equals(m[1], 52L))[2]!;
        Expect(listed.Array.Count == Shops.GoodsOf(city).Length && ((LuaTable)(await Do(141, 999, 0)).Single(m => Equals(m[0], 550L))[2]!).Array.Count == 0, "Merchants: the window of reputation shows the goods of a faction");
        await c.Send(0xFF, Pickle.Pack(115, 0, $"!npc {mayor.Tid}")); await Get(772); await c.Send(3, new byte[21]); await Get(546);
        goods = [.. ((LuaTable)((LuaTable)(await Do(11, mayor.Uid)).Single(m => Equals(m[0], 606L))[1]!)["goods"]!).Array.Cast<LuaTable>()];
        Expect(goods.All(g => g["price"] is long and > 0 && g["currency1_tid"] is null && g["rep_restriction"] is LuaTable { Array: [LuaTable one] } && one[52L] is long and > 3), "Merchants: they ask for reputation and money");
        int coat = Shops.GoodsOf(city).First(g => Items.UseOf(g)?.Exterior > 0 && Items.For(g, 1));
        await Do(115, 0, "!money 100000");
        Expect(!Changed(await Buy(coat, 1, city, mayor.Uid)), "Merchants: nothing without reputation");
        await Do(115, 0, "!reputation 52 1399");
        Expect(!Changed(await Buy(coat, 1, city, mayor.Uid)), "Merchants: a point below the level is not enough");
        await Do(115, 0, "!reputation 52 1");
        Expect(Changed(await Buy(coat, 1, city, mayor.Uid)) && !Changed(await Buy(coat, 1, city, mayor.Uid)), "Merchants: with the level it is sold, once");

        // The crystals of the hard dungeons, at the groceries of a server that wants it so
        Expect(!Shops.Exchanges.Keys.Any(Shops.GoodsOf(Shops.SupplyShop).Contains), "Exchange: as in the original no merchant takes the crystals");
        Gear = new() { SellSupplies = true };
        var grocer = Shops.On(Map).First(m => m.Shop == Shops.SupplyShop).Npc;
        await c.Send(0xFF, Pickle.Pack(115, 0, $"!npc {grocer.Tid}")); await Get(772); await c.Send(3, new byte[21]); await Get(546);
        goods = [.. ((LuaTable)((LuaTable)(await Do(11, grocer.Uid)).Single(m => Equals(m[0], 606L))[1]!)["goods"]!).Array.Cast<LuaTable>()];
        foreach (var (box, crystal) in Shops.Exchanges)
        {
            Expect(Equals(Row(box)["price"], 0L) && Equals(Row(box)["currency1_tid"], (long)crystal) && Equals(Row(box)["currency1_count"], 1L), $"Exchange: the groceries take crystal {crystal}");
            Expect(!Changed(await Buy(box, 1, Shops.SupplyShop, grocer.Uid)), "Exchange: nothing without a crystal");
            await Do(115, 0, $"!item {crystal} 1");
            Expect(!Changed(await Buy(box, 2, Shops.SupplyShop, grocer.Uid)) && Changed(await Buy(box, 1, Shops.SupplyShop, grocer.Uid)) && !Changed(await Buy(box, 1, Shops.SupplyShop, grocer.Uid)), "Exchange: one crystal is one box");
        }
        Expect(goods.Any(g => g["price"] is long and > 0 && g["currency1_tid"] is null), "Exchange: everything else still costs money");
        Gear = new();
    }

    /// <summary>The Writ of the Continents Trader: four shops at one person, the first for money, the others for writs.</summary>
    static async Task ArenaTrading(Peer c, Func<object?[], Task<List<object?[]>>> Do, Func<long, Task<object?[]>> Get)
    {
        Task<List<object?[]>> Ask(params object?[] m) => Do(m);
        static bool Changed(List<object?[]> said) => said.Any(m => Equals(m[0], 12L));
        static LuaTable[] Goods(List<object?[]> said, int shop) => said.Single(m => Equals(m[0], 606L)) is var open && Equals(open[3], (long)shop) ? [.. ((LuaTable)((LuaTable)open[1]!)["goods"]!).Array.Cast<LuaTable>()] : [];
        var trader = Shops.On(14).Single(m => m.Npc.Tid == 2073).Npc;
        Expect(trader is { X: 3315, Y: 9039, From: "guide" } && Math.Abs(Floor.At(14, trader.X, trader.Y, trader.Z) - trader.Z) < 100, "Writs: the trader stands at the original place");
        int[] levels = [235, 240, 245, 255];
        var gear = ArenaShops.All.ToDictionary(s => s, s => Shops.GoodsOf(s).Where(g => Equips.Of(g) is not null).ToArray());
        Program.Log($"Writs: {string.Join(", ", gear.Select(g => $"shop {g.Key} has {g.Value.Length} pieces of {Shops.GoodsOf(g.Key).Length} goods"))}");
        Expect(gear.Values.SelectMany(g => g).All(g => Equips.Of(g) is { Pvp: true } k && levels.Contains(k.Level) && Equips.Draw(g).Basic.Length > 0) && gear[1316].Length == 78 && gear[1317].Length == 181 && gear[1318].Length == 172 && gear[1319].Length == 24, "Writs: all pieces of version 2.1 are there and have values");
        for (int v = 0; v < 10; v++)
            if (gear[1316].Where(g => Items.For(g, v)).Select(g => Items.Of(g)!.Slots).Distinct().Count() is var slots and < 10) throw new Exception($"Writs: class {v} finds only {slots} kinds of slots for money");
        Expect(true, "Writs: every class can be equipped for money");
        Expect(!Changed(await Ask(29, trader.Uid, 1316, 1, 1, -1, new LuaTable())), "Writs: nothing from afar");
        await c.Send(0xFF, Pickle.Pack(115, 0, $"!npc {trader.Tid}")); await Get(772); await c.Send(3, new byte[21]); await Get(546);
        Expect((await Ask(11, trader.Uid)).Single(m => Equals(m[0], (long)SharedBank.Choice)) is [_, string, LuaTable, LuaTable { Array.Count: 4 }, "npc", long who, ..] && who == trader.Uid, "Writs: the trader asks which shop it shall be");
        Expect((await Ask(SharedBank.Chosen, "npc", 1300, null, null)).All(m => !Equals(m[0], 606L)), "Writs: an unknown answer opens nothing");
        await Ask(11, trader.Uid);
        Expect(Goods(await Ask(11, trader.Uid), 1316).Length > 0 && Goods(await Ask(11, trader.Uid), 1317).Length > 0, "Writs: further clicks open one shop after the other");
        int piece = gear[1317].First(g => g >> 24 == 6), cheap = gear[1316].First(g => g >> 24 == 6);
        await Ask(SharedBank.Chosen, "npc", 1, null, null); // the question is over
        await Ask(11, trader.Uid);
        var rows = Goods(await Ask(SharedBank.Chosen, "npc", 1317, null, null), 1317);
        var row = rows.Single(g => Equals(g["tid"], (long)piece));
        Expect(rows.Length == Shops.GoodsOf(1317).Length && Equals(row["price"], 0L) && Equals(row["currency1_tid"], (long)Shops.Writ) && Equals(row["currency1_count"], (long)Shops.CoinPrice(piece, Shops.Writ)), "Writs: the answer opens the shop with its prices");
        Task<List<object?[]>> Buy(int shop, int tid, int count = 1) => Ask(29, trader.Uid, shop, (long)Array.IndexOf(Shops.GoodsOf(shop), tid) + 1, count, -1, new LuaTable());
        Expect(!Changed(await Buy(1317, piece)) && !Changed(await Buy(11, piece)), "Writs: nothing without them, and nothing from other shops");
        for (int left = Shops.CoinPrice(piece, Shops.Writ); left > 0; left -= 1000) await Ask(115, 0, $"!item {Shops.Writ} {Math.Min(left, 1000)}");
        Expect(Changed(await Buy(1317, piece)) && !Changed(await Buy(1317, piece)), "Writs: one piece for its price");
        await Ask(115, 0, "!money 100000");
        Expect(Changed(await Buy(1316, cheap)), "Writs: the first shop takes money");
    }

    /// <summary>Every class can go from the first equipment to the best one of the dungeons without a gift, in every slot and with what each step needs.</summary>
    static void GearPath()
    {
        const int Classes = 10;
        static HashSet<int> SlotsOf(IEnumerable<int> pieces, int vocation, int tier, int level) =>
            [.. pieces.Where(i => Items.For(i, vocation) && Equips.Of(i) is { Pvp: false } k && k.Level == tier && Items.Of(i)!.Level <= level).Select(i => Items.Of(i)!.Slots)];
        var tiers = Dungeons.All.SelectMany(d => d.Value.Modes.Where(m => m.Value.Gear > 0).Select(m => (Map: d.Key, Mode: m.Key, m.Value.Gear, m.Value.Level))).GroupBy(m => m.Gear).OrderBy(g => g.Key).ToArray();
        var boxes = Shops.Exchanges.ToDictionary(e => e.Value, e => e.Key);
        foreach (var tier in tiers)
        {
            for (int v = 0; v < Classes; v++)
            {
                var slots = new HashSet<int>();
                foreach (var m in tier)
                {
                    var pool = Dungeons.All[m.Map].Rewards.Select(r => r.Tid).Concat(Items.SourcesOf(m.Map)).Distinct().SelectMany(s => Items.ExactLoot(m.Map, s, m.Mode)).Distinct().ToArray();
                    slots.UnionWith(SlotsOf(pool, v, m.Gear, m.Level));
                    // A box has any piece of its level, or one of a list
                    foreach (var use in pool.Select(i => Items.UseOf(boxes.GetValueOrDefault(i, i))).Where(u => u?.Gear == m.Gear))
                        slots.UnionWith(SlotsOf(use!.Pool ?? Equips.Worth(m.Gear), v, m.Gear, m.Level));
                }
                if (slots.Count < 13) throw new Exception($"Gear path: class {v} finds only {slots.Count} of 13 slots of item level {tier.Key}");
            }
        }
        Expect(tiers.Length >= 17 && tiers[0].Key == 15 && tiers[^1].Key == 270, $"Gear path: ten classes find all 13 slots at each of {tiers.Length} item levels from {tiers[0].Key} to {tiers[^1].Key}");
        // Exchanged and opened for real
        foreach (var (box, crystal) in Shops.Exchanges)
            for (int v = 0; v < Classes; v++)
            {
                var bag = Bag.From(new LuaTable().Set("level", (long)Levels.Last), v);
                bag.Give(crystal, 1);
                if (bag.Level != Levels.Last || !bag.Buy(box, 1, crystal, 1) || bag.Count(crystal) != 0 || !Enumerable.Range(1, 24).Any(slot => bag.UseItem(Bag.Pack, slot) is not null) || bag.Count(box) != 0
                    || !Equips.Worth(Items.UseOf(box)!.Gear).Any(i => Items.For(i, v) && bag.Count(i) == 1)) throw new Exception($"Gear path: crystal {crystal} has nothing for class {v}");
            }
        Expect(true, "Gear path: a crystal of the hard dungeons is worth a piece for every class");
    }

}
