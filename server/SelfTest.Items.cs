namespace CloudriseReborn;

/// <summary>Bag, equipment, levels, shops and the bank.</summary>
static partial class SelfTest
{
    /// <summary>Items: bag, equipment, stacks, using and throwing away.</summary>
    static async Task Carrying(Peer c)
    {
        async Task<object?[]> Get(long id) { while (true) if (await c.Next() is var p && c.LastType == 0 && Pickle.Unpack(p) is var m && Equals(m[0], id)) return m; }
        async Task<LuaTable> Change() => (LuaTable)((LuaTable)(await Get(12))[1]!).Array[0]!;
        Task Ask(params object?[] m) => c.Send(0xFF, Pickle.Pack(m));
        static bool Moved(object?[] m, params long[] to) => m[1..5].Cast<long>().SequenceEqual(to);
        Expect(Items.Count > 40000 && Items.QuestsWithRewards > 400, "Gegenstände und Belohnungen geladen");
        await Ask(115, 0, "!karte 3"); await Get(772); await c.Send(3, new byte[21]);
        var all = (LuaTable)(await Get(399))[1]!;
        var worn = ((LuaTable)all[9L]!).Hash;
        Expect(worn.Any(w => w.Key is 11L) && Equals(all["cur_loc"], 9L), "Startausrüstung liegt in der Ausrüstung");
        long weapon = (long)((LuaTable)worn.First(w => w.Key is 11L).Value!)["uid"]!;
        int free = 1; while (((LuaTable)all["pack"]!).Hash.Any(p => p.Key is long s && s == free) || ((LuaTable)all["pack"]!).Array.ElementAtOrDefault(free - 1) is not null) free++;
        await Get(546);
        await Ask(395, 11, 2, null, false);
        Expect(Moved(await Get(611), 9, 11, 2, free), "Waffe abgelegt");
        Expect((await c.Next()).Length > 8 && c.LastType == 10, "Aussehen ohne Waffe");
        await Ask(434, 2, free, 2, false); // a weapon is no chest piece
        Expect(Equals((await Change())["ins"], 9L), "Waffe passt nicht auf den Brustplatz");
        await Ask(258, weapon, 2, free, 9, 11);
        Expect(Moved(await Get(611), 2, free, 9, 11), "Waffe wieder angelegt");
        await c.Next();
        await Ask(127, 10);
        Expect(Equals((await Get(35))[1], 10L) && (await c.Next()).Length > 0 && c.LastType == 10, "zweites Ausrüstungsset");
        await Ask(127, 9);
        Expect(Equals((await Get(35))[1], 9L), "zurück zum ersten Set");
        // The tick beside a worn piece. The client sends what it was before the click.
        await Ask(Bag.ShareSet, 11, 10, false); await Ask(127, 10);
        Expect(Moved(await Get(611), 9, 11, 10, 11) && Equals((await Get(35))[1], 10L), "ein Häkchen nimmt die Waffe ins zweite Set mit");
        await Ask(127, 9);
        Expect(Moved(await Get(611), 10, 11, 9, 11) && Equals((await Get(35))[1], 9L), "und wieder zurück");
        await Ask(Bag.ShareSet, 11, 10, true); await Ask(127, 10);
        object?[] then; do then = await c.Next() is var p && c.LastType == 0 ? Pickle.Unpack(p) : []; while (then is not [611L or 35L, ..]);
        Expect(then[0] is 35L, "ohne Häkchen bleibt sie liegen");
        await Ask(127, 9);
        Expect(Equals((await Get(35))[1], 9L), "das erste Set liegt wieder an");
        const int Potion = 17077317; // heals, stacks
        int stack = Items.Of(Potion)!.Stack;
        await Ask(115, 0, $"!item {Potion} {stack + 2}");
        var first = await Change(); var second = await Change();
        var a = (LuaTable)first["crt"]!; var b = (LuaTable)second["crt"]!;
        long at = (long)first["slot"]!, bt = (long)second["slot"]!;
        Expect(Equals(a["count"], (long)stack) && Equals(b["count"], 2L), "Stapel geteilt nach Größe");
        await Ask(222, a["uid"], 2, at, 3, null);
        var split = await Get(446);
        Expect(Equals(split[5], 3L), "Stapel aufgeteilt");
        await Ask(258, b["uid"], 2, bt, 2, at);
        Expect(Equals((await Get(752))[5], 2L), "Stapel zusammengelegt");
        await Ask(502, a["uid"], 2, at);
        Expect(await Change() is var used && Equals(used["ins"], 1L) && Equals(used["add"], -1L), "Trank benutzt");
        await Ask(140, split[6], 2, split[4]);
        Expect(Equals((await Change())["ins"], 2L), "Rest weggeworfen");
        await Ask(140, a["uid"], 2, bt); // wrong place: ignored
        await c.Send(2, new byte[13]);
        while (true) if ((await c.Next()).Length == 12 && c.LastType == 2) break;
        // Experience, in memory: from the first level to the last one, kept over saving
        var young = Bag.From(null, 1);
        double weak = young.Stats().Health;
        young.Gain(Levels.Need(Levels.First) + 5);
        Expect(young.Level == Levels.First + 1 && young.Exp == 5 && young.LevelChanged && young.Stats().Health > weak, "Stufe aufgestiegen");
        young = Bag.From((LuaTable)Pickle.Unpack(Pickle.Pack(young.Save()))[0]!, 1);
        Expect(young.Level == Levels.First + 1 && young.Exp == 5, "Stufe gespeichert");
        Expect(Levels.OfQuest(Levels.Last, Levels.First) < Levels.Need(Levels.First), "eine hohe Quest überspringt keine Stufe");
        var old = Bag.From(new LuaTable().Set("money", 1L), 1);
        old.CatchUp([35, 35]);
        long once = old.Exp;
        old.CatchUp([35, 35]); // the next map
        Expect(once > 0 && old.Exp == once && old.Level == Levels.First, "alte Quests zählen nur einmal");
        young.Gain(long.MaxValue / 2);
        Expect(young.Level == Levels.Last && young.Exp == 0, "letzte Stufe");
        // The values of equipment, in memory: the same after saving, and better equipment makes stronger
        var (basic, _) = Equips.Draw(83886282);
        Expect(basic.Length > 0 && basic.All(v => v.Amount > 0) && basic.All(v => Equals(v, Equips.Value.From(Pickle.Unpack(Pickle.Pack(v.Save()))[0]))), "Ausrüstung hat Werte");
        var listed = Equips.All.Where(k => Equips.Of(k)!.Level <= 315).ToArray(); // the client's tables end there
        int with = listed.Count(k => Equips.Draw(k) is var (some, more) && some.Length + more.Length > 0);
        Program.Log($"{with} von {listed.Length} Ausrüstungsteilen bis Stufe 315 bekommen Werte");
        Expect(with > listed.Length * 0.97, "fast jede Ausrüstung bekommt Werte");
        // Two weapons of level 180: one for attack, one for health
        var better = new Stats(1, Levels.First, [(11, 83888111, Equips.Draw(83888111).Basic), (18, 83888112, Equips.Draw(83888112).Basic)]);
        Expect(better.Attack > Stats.Bare.Attack && better.Health > Stats.Bare.Health, "bessere Ausrüstung macht stärker");
        // A quest with items, in memory: the bag keeps everything over saving and never loses what does not fit
        var bag = Bag.From(null, 1);
        for (int i = 0; i < 30; i++) bag.Give(83886282, 1);
        bag = Bag.From((LuaTable)Pickle.Unpack(Pickle.Pack(bag.Save()))[0]!, 1);
        Expect(bag.At(2, 24) is not null && bag.At(2, 25) is null, "volle Tasche");
        for (int s = 1; s <= 6; s++) bag.Discard(2, s);
        Expect(bag.At(2, 6) is not null && bag.News().Length == 12, "Wartendes kommt nach, wenn Platz ist");
    }

    /// <summary>A merchant: goods, buying, selling, buying back.</summary>
    static async Task Trading(Peer c)
    {
        async Task<object?[]> Get(long id) { while (true) if (await c.Next() is var p && c.LastType == 0 && Pickle.Unpack(p) is var m && Equals(m[0], id)) return m; }
        async Task<LuaTable> Change() => (LuaTable)((LuaTable)(await Get(12))[1]!).Array[0]!;
        Task Ask(params object?[] m) => c.Send(0xFF, Pickle.Pack(m));
        Expect(Travel.Maps.Where(m => m.Value.Station != 0).All(m => Shops.On(m.Key).Where(s => Shops.CurrencyOf(s.Shop) == 0 && Shops.FactionOf(s.Shop) == 0).Select(s => s.Shop).ToArray() is { Length: >= 10 and <= 14 } there && there.Distinct().Count() == 10), "vier Händler, ein Lager, ein Bote, ein Auktionator, ein Gildenverwalter, eine Gildenbank und ein Schmied auf jeder Karte mit Reisepunkt");
        var (npc, _) = Shops.On(3).First(m => m.Shop == 3);
        await Ask(115, 0, $"!npc {npc.Tid}"); await Get(772); await c.Send(3, new byte[21]); await Get(546);
        await Ask(219, 3);
        Expect(((LuaTable)(await Get(53))[2]!).Array.Count == 12, "Händler auf der Karte, mit dem für Ruf und dem der Akademie");
        var (keeper, _) = Shops.On(3).First(m => m.Shop == Shops.Bank);
        await Ask(11, keeper.Uid);
        Expect(await Get(SharedBank.Choice) is [_, string, LuaTable, LuaTable { Array: [LuaTable own, LuaTable] }, "npc", long who, ..] && who == keeper.Uid && Equals(own["data"], SharedBank.Own), "der Lagerverwalter fragt nach dem Lager");
        await Ask(SharedBank.Chosen, "npc", SharedBank.Own, null, null);
        Expect(Equals((await Get(1))[1], keeper.Uid), "Lager öffnet sich");
        await Ask(361, 3); await Get(82);
        await Ask(11, npc.Uid);
        var open = await Get(606);
        var info = (LuaTable)open[1]!;
        var goods = ((LuaTable)info["goods"]!).Array.Cast<LuaTable>().ToArray();
        Expect(goods.Length > 5 && Equals(open[2], npc.Uid) && Equals(open[3], 3L), "Laden öffnet sich");
        var cheap = goods.Where(g => Items.Of((int)(long)g["tid"]!) is { Sell: > 0, Stack: > 1 }).MinBy(g => (long)g["price"]!)!;
        await Ask(29, npc.Uid, 3, cheap["id"], 2, -1, null);
        var got = await Change();
        await c.Next(); Expect(c.LastType == 10, "gekauft und bezahlt");
        // It may have joined a stack that was there
        await Ask(29, npc.Uid, 3, cheap["id"], 999, -1, null); // too expensive: ignored
        await Ask(29, npc.Uid, 3, 1000, 1, -1, null);
        var bag = Bag.From(null, 1);
        bag.Pay(1000); bag.Give(83886282, 1);
        bool Has(int slot) => bag.At(2, slot) is not null;
        long uid = (long)((LuaTable)bag.News().Select(n => n[1]).OfType<LuaTable>().Select(t => ((LuaTable)t.Array[0]!)["crt"]).First()!)["uid"]!;
        int price = Items.Of(83886282)!.Sell;
        Expect(!bag.Sell(uid, 2) && bag.Sell(uid, 1) && !Has(1) && bag.Money == 1000 + price && bag.Sold().Array.Count == 1 && !bag.Sell(uid, 1), "Verkauf");
        Expect(bag.BuyBack(1, null) && Has(1) && bag.Is(2, 1, uid) && bag.Money == 1000 && !bag.BuyBack(1, null), "Rückkauf");
        Expect(!bag.Buy(83886282, 24, 0) && bag.Buy(83886282, 23, 0) && !bag.Buy(83886282, 1, 0) && !bag.Buy(17077317, 1, 100000), "Kauf nur mit Platz und Geld");
        // The bank: only at a warehouse, and with an extension it has more room
        var saver = Bag.From(null, 1);
        saver.Give(83886282, 1);
        int box = Items.Extension;
        saver.Give(box, 1);
        Expect(!saver.Move(2, 1, 3, -1) && saver.At(2, 1) is not null, "Lager nur beim Lagerverwalter");
        saver.AtBank = true;
        Expect(saver.Move(2, 1, 3, -1) && saver.At(3, 1) is not null && saver.At(2, 1) is null, "eingelagert");
        saver.News();
        int more = Items.Of(box)!.Capacity;
        Expect(saver.Move(2, 2, 5, 1) && saver.News().Any(n => Equals(n[0], 646) && Equals(n[1], 16 + more)) && saver.Move(3, 1, 3, 16 + more), "Lager erweitert");
        Expect(!saver.Move(5, 1, 2, 5) && saver.At(5, 1) is not null, "Erweiterung bleibt, solange sie gebraucht wird");
        saver = Bag.From((LuaTable)Pickle.Unpack(Pickle.Pack(saver.Save()))[0]!, 1);
        saver.AtBank = true;
        Expect(saver.Move(3, 16 + more, 2, -1) && saver.At(2, 1) is not null, "Lager gespeichert und wieder abgeholt");
        Expect(goods.All(g => (long)g["price"]! >= Items.Of((int)(long)g["tid"]!)!.Sell), "kein Gewinn durch Weiterverkauf");
    }
}
