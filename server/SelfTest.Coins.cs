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
        var all = Shops.On(Map).Where(m => Shops.CurrencyOf(m.Shop) != 0).ToDictionary(m => m.Shop, m => m.Npc);
        Expect(all.Keys.Order().SequenceEqual([11, 37, 51, 506, 540]) && all[51] is { Tid: 2836, X: 187, Y: 6928 } && all[37] is { Tid: 7589, X: 187, Y: 9209 }, "Münzhändler: alle fünf stehen dort, wo der Client sie nennt");
        Expect(all.Keys.All(s => Shops.GoodsOf(s) is { Length: > 0 } goods && goods.All(g => Items.Of(g) is not null && Shops.CoinPrice(g, Shops.CurrencyOf(s)) > 0)), "Münzhändler: jeder hat Waren mit Preis");
        Expect(all.Values.All(n => Math.Abs(Floor.At(Map, n.X, n.Y, n.Z) - n.Z) < 30), "Münzhändler: sie stehen auf dem Boden");
        Expect(Mall.All[616].Tab != 3 && Shops.CoinPrice(16793099, Shops.DewCoin) > Shops.CoinPrice(16792832, Shops.DewCoin), "Münzhändler: Waffen kosten mehr als Kleidung");

        // In memory: everything or nothing
        var bag = Bag.From(null, 1);
        bag.Give(Shops.DewCoin, 100);
        bag.Pay(5000);
        int scroll = Shops.GoodsOf(51).First(t => Crafting.ScrollOf(t) != 0);
        Expect(!bag.Buy(scroll, 1, Shops.DewCoin, 101) && !bag.Buy(scroll, 1, Shops.Token, 1) && !bag.Buy(scroll, 1, Shops.DewCoin, 0) && bag.Count(Shops.DewCoin) == 100 && bag.Count(scroll) == 0, "Münzhändler: zu wenig Münzen kaufen nichts");
        Expect(bag.Buy(scroll, 1, Shops.DewCoin, 60) && bag.Count(Shops.DewCoin) == 40 && bag.Count(scroll) == 1 && bag.Money == 5000, "Münzhändler: Münzen statt Geld");
        Expect(!bag.Buy(scroll, 999, Shops.DewCoin, 1) && bag.Count(Shops.DewCoin) == 40, "Münzhändler: ohne Platz bleiben die Münzen");

        var was = Config.Now;
        try
        {
            Config.Now = was with { Merchants = new() { Enabled = false } };
            Expect(!Shops.On(Map).Any(m => all.ContainsKey(m.Shop)) && !Shops.Sells(Map, 2836) && Shops.Sells(Map, 2036), "Münzhändler: abschaltbar");
            Config.Now = was with { Merchants = new() { Prices = 2 } };
            Expect(Shops.CoinPrice(scroll, Shops.DewCoin) == 120, "Münzhändler: Preise einstellbar");
        }
        finally { Config.Now = was; }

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
    }

}
