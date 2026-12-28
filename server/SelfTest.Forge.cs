using System.Buffers.Binary;
using System.Net;
using System.Net.Sockets;

namespace CloudriseReborn;

/// <summary>Strengthening, enchanting, wear and repair. With a server of its own.</summary>
static partial class SelfTest
{
    static async Task<bool> Smithy()
    {
        var dir = Path.Combine(Path.GetTempPath(), "cloudrise-selftest-" + Guid.NewGuid().ToString("N"));
        using var stop = new CancellationTokenSource(TimeSpan.FromSeconds(60));
        try
        {
            Directory.CreateDirectory(dir);
            ForgeRules();
            ForgeDatabase(Path.Combine(dir, "schmiede-datenbank"));
            var accounts = new Accounts(dir);
            var game = new Game(dir, accounts);
            var listener = new TcpListener(IPAddress.Loopback, 0);
            var serve = Program.Serve(listener, game, stop.Token);
            await Forging((IPEndPoint)listener.LocalEndpoint, accounts, dir, stop.Token);
            Expect(!serve.IsCompleted, "Schmiede: der Server läuft nach allem noch");
            stop.Cancel();
            await serve;
            await game.Closed(TimeSpan.FromSeconds(3));
            Console.WriteLine("Teil Schmiede bestanden");
            return true;
        }
        catch (Exception e) { Console.WriteLine("Teil Schmiede FEHLGESCHLAGEN: " + e); return false; }
        finally { stop.Cancel(); if (Directory.Exists(dir)) try { Directory.Delete(dir, true); } catch (IOException) { } }
    }

    static Config.GearRules Gear { set => Config.Now = Config.Now with { Gear = value }; }

    /// <summary>A character with a weapon that can be strengthened in slot 1 of the bag, and everything for it.</summary>
    static (Bag Bag, int Weapon, int Charm) Equipped()
    {
        var bag = Bag.From(null, 1);
        bag.SetLevel(100);
        bag.GiveKit();
        int weapon = bag.At(2, 1)!.Value.Tid;
        return (bag, weapon, Enumerable.Range(2, 23).Select(s => bag.At(2, s)?.Tid ?? 0).First(t => Forge.EnchantOf(t) is not null));
    }
    static int SlotOf(Bag bag, int tid) => Enumerable.Range(1, 32).First(s => bag.At(2, s)?.Tid == tid);

    static void ForgeRules()
    {
        Expect(Forge.Count > 2000 && Forge.Charms.Count > 600, "Schmiede: Preise und Verzauberungen aus dem Client geladen");
        int can = Equips.All.Count(k => Forge.NextOf(k, 0) is not null);
        Program.Log($"{can} von {Equips.All.Count} Ausrüstungsteilen lassen sich verstärken");
        Expect(can > 18000 && Equips.All.Where(k => k >> 24 == 7 && Equips.Of(k)!.Class != 17).All(k => Forge.MostOf(k) == 0), "Schmiede: Waffen und Rüstung ja, Schmuck nein");
        Expect(Forge.NextOf(Weapon, 0) is null && Forge.NextOf(0, 0) is null && Forge.NextOf(-1, 5) is null, "Schmiede: ohne Preis im Client geht nichts");
        Expect(Forge.BonusOf("prop_num_add_vit", 1) == 0.015 && Forge.BonusOf("prop_num_add_vit", 8) == 0.12 && Forge.BonusOf("prop_num_add_vit", 0) == 0 && Forge.BonusOf("unsinn", 3) == 0, "Schmiede: Zuwachs je Stufe wie im Client");

        var (bag, weapon, charm) = Equipped();
        var first = Forge.NextOf(weapon, 0)!;
        int most = Forge.MostOf(weapon);
        long money = bag.Money;
        int material = bag.Count(first.Material);
        Expect(bag.Strengthen(2, 1) == true && bag.Money == money - first.Money && bag.Count(first.Material) == material - first.Count && bag.UpgradeAt(2, 1) == new Upgrade(1) && bag.Offerable(1) is null, "Schmiede: verstärkt, bezahlt und gebunden");
        Gear = new() { StrengthenChance = 0 };
        var second = Forge.NextOf(weapon, 1)!;
        (money, material) = (bag.Money, bag.Count(second.Material));
        Expect(bag.Strengthen(2, 1) == false && bag.Money == money - second.Money && bag.Count(second.Material) == material - second.Count && bag.UpgradeAt(2, 1)!.Strength == 1, "Schmiede: misslungen, Stein und Silber sind weg, das Stück bleibt");
        Gear = new();
        bag.Pay(1_000_000);
        bag.Give(first.Material, 5000);
        foreach (var n in Enumerable.Range(1, most)) if (Forge.NextOf(weapon, n) is { } p) bag.Give(p.Material, p.Count);
        while (bag.UpgradeAt(2, SlotOf(bag, weapon))!.Strength < most) if (bag.Strengthen(2, SlotOf(bag, weapon)) is null) break;
        money = bag.Money;
        Expect(bag.UpgradeAt(2, 1)!.Strength == most && bag.Strengthen(2, 1) is null && bag.Money == money, $"Schmiede: nach Stufe {most} ist Schluss und kostet nichts");

        (bag, weapon, charm) = Equipped();
        bag.Pay(-bag.Money);
        material = bag.Count(first.Material);
        Expect(bag.Strengthen(2, 1) is null && bag.Count(first.Material) == material && bag.UpgradeAt(2, 1) == Upgrade.None, "Schmiede: ohne Silber bleibt alles, wie es war");
        bag.Pay(1_000_000);
        bag.Remove(first.Material, material - first.Count + 1);
        Expect(bag.Strengthen(2, 1) is null && bag.Money == 1_000_000 && bag.Count(first.Material) == first.Count - 1, "Schmiede: mit zu wenig Material auch");
        Expect(bag.Strengthen(2, 30) is null && bag.Strengthen(3, 1) is null && bag.Strengthen(2, -1) is null && bag.Strengthen(2, SlotOf(bag, charm)) is null, "Schmiede: nur Ausrüstung aus Tasche und Sets");
        bag.Give(first.Material, 50);
        bag.Held = [bag.Offerable(1)!.Uid];
        Expect(bag.Strengthen(2, 1) is null && !bag.Enchant(2, 1, 2, SlotOf(bag, charm)), "Schmiede: nichts aus einem laufenden Handel");
        bag.Held = [];

        // Worn: the values rise, wear counts, a broken piece gives nothing
        Expect(bag.Move(2, 1, 9, 11), "Schmiede: neue Waffe angelegt");
        var chest = Bag.From(null, 1);
        int jewel = Equips.All.First(t => !Forge.Wears(t) && Items.Of(t) is not null);
        chest.Give(jewel, 1);
        Expect(bag.RecordAt(9, 11)!["equip_prop"] is LuaTable sword && Convert.ToInt64(sword["durability"]) == Forge.Whole && chest.RecordAt(2, SlotOf(chest, jewel))!["equip_prop"] is LuaTable ring && ring["durability"] is null, "Schmiede: was nicht abnutzt, hat keine Haltbarkeit");
        var plain = bag.Stats();
        bag.Strengthen(9, 11);
        var strong = bag.Stats();
        Expect(strong.Attack > plain.Attack, "Schmiede: verstärkt macht stärker");
        int at = SlotOf(bag, charm);
        Expect(!bag.Enchant(9, 11, 2, 30) && !bag.Enchant(9, 11, 9, 11) && !bag.Enchant(9, 1, 2, at) && bag.Enchant(9, 11, 2, at) && bag.At(2, at) is null && bag.UpgradeAt(9, 11) == new Upgrade(1, 0, charm), "Schmiede: verzaubert, die Verzauberung ist verbraucht");
        var record = (LuaTable)((LuaTable)bag.RecordAt(9, 11)!["equip_prop"]!)["enchant_prop"]!;
        var e = Forge.EnchantOf(charm)!;
        Expect(Equals(record["enchant_id"], e.Id) && Equals(record["material_id"], charm) && record.Array[0] is LuaTable { Array: [string prop, double amount] } && prop == e.Prop && amount == e.Amount, "Schmiede: die Verzauberung steht im Gegenstand wie im Client");
        Expect(Forge.Charms.Keys.Any(k => !Forge.Fits(k, weapon, 1, 100)) && !Forge.Fits(charm, weapon, 1, 0) && !Forge.Fits(first.Material, weapon, 1, 100), "Schmiede: nicht jede Verzauberung passt");
        bag.WearOut(60);
        Expect(bag.UpgradeAt(9, 11)!.Wear == 60_000 && bag.Stats().Attack > plain.Attack, "Schmiede: abgenutzt, aber noch gut");
        var armour = Combat.StartEquips(1).Keys.Where(s => s != 11).ToArray();
        bag.WearOut(60);
        Expect(bag.UpgradeAt(9, 11)!.Broken && bag.Stats().Attack < plain.Attack && armour.All(s => bag.UpgradeAt(9, s) is not { } u || u.Broken == Forge.Wears(bag.At(9, s)!.Value.Tid)), "Schmiede: ganz abgenutzt gibt nichts mehr");
        var again = Bag.From((LuaTable)Pickle.Unpack(Pickle.Pack(bag.Save()))[0]!, 1);
        Expect(again.UpgradeAt(9, 11) == new Upgrade(1, 100_000, charm) && Pickle.Dump(again.RecordAt(9, 11)) == Pickle.Dump(bag.RecordAt(9, 11)), "Schmiede: alles gespeichert");
        long price = Enumerable.Range(1, 22).Sum(s => bag.At(9, s) is { } i ? Forge.RepairPrice(i.Tid, bag.UpgradeAt(9, s)!.Wear, 1) : 0);
        bag.Pay(price - 1 - bag.Money);
        Expect(price > 0 && !bag.Repair(1, null) && bag.Money == price - 1 && bag.UpgradeAt(9, 11)!.Broken, "Schmiede: mit zu wenig Silber wird nichts repariert");
        bag.Pay(1);
        Expect(bag.Repair(1, null) && bag.Money == 0 && Enumerable.Range(1, 22).All(s => bag.UpgradeAt(9, s) is not { Wear: > 0 }) && !bag.Repair(1, null), "Schmiede: alles repariert, kein zweites Mal bezahlt");
        bag.TakeOff(11, 2, null);
        int slot = SlotOf(bag, weapon);
        bag.Sell(((long)bag.RecordAt(2, slot)!["uid"]!), slot);
        Expect(bag.BuyBack(1, null) && bag.UpgradeAt(2, SlotOf(bag, weapon)) == new Upgrade(1, 0, charm), "Schmiede: beim Zurückkaufen unverändert");
    }

    /// <summary>A database from before, then letters, auctions and trade with an upgraded weapon.</summary>
    static void ForgeDatabase(string dir)
    {
        Directory.CreateDirectory(dir);
        using (var c = Database.Open(Path.Combine(dir, Database.FileName))) Database.Upgrade(c, dir, Database.Steps[..9]);
        Outside(dir, $"INSERT INTO characters (id, account, slot, name, class, level, money, saved_at) VALUES (1, 'a', 1, 'Anna', 1, 5, 700, '2026-01-01 00:00:00'); INSERT INTO character_items (character_id, place, slot, item_id) VALUES (1, 2, 3, {Weapon});"
            + $"INSERT INTO letters (id, recipient_id, sender_name, title) VALUES (4, 1, 'King', 'Alt'); INSERT INTO letter_items (letter_id, slot, item_id) VALUES (4, 1, {Weapon}); INSERT INTO auctions (id, seller_id, seller_name, item_id, start_price) VALUES (8, 1, 'Anna', {Weapon}, 70)");
        Gear = new() { BindOnUpgrade = false };
        var (bag, weapon, charm) = Equipped();
        bag.Strengthen(2, 1);
        bag.Enchant(2, 1, 2, SlotOf(bag, charm));
        bag.Move(2, 1, 9, 11);
        bag.WearOut(25);
        bag.TakeOff(11, 2, 1);
        Gear = new();
        var state = new Upgrade(1, 25_000, charm);
        string wanted = Pickle.Dump(bag.RecordAt(2, 1));
        Expect(bag.UpgradeAt(2, 1) == state && bag.Offerable(1) is not null, "Schmiede: ohne Bindung bleibt das Stück handelbar");

        var other = Bag.From(null, 2);
        Expect(Bag.Trade(bag, [bag.Offerable(1)!], 0, other, [], 0) && Pickle.Dump(other.RecordAt(2, 1)) == wanted && Bag.Trade(other, [other.Offerable(1)!], 0, bag, [], 0), "Schmiede: beim Handel bleibt alles am Stück");
        var parcel = bag.Send([bag.Offerable(1)!], 0)!.Single();
        var now = DateTime.UtcNow;
        using (var db = new Database(dir))
        {
            var mine = Bag.From((LuaTable)db.Load("a").Single()[IStorage.ItemKey]!, 1);
            Expect(mine.At(2, 3)?.Tid == Weapon && mine.UpgradeAt(2, 3) == Upgrade.None && mine.Money == 700 && db.Letter(4)!.Items[1].Tid == Weapon && db.Lot(8)!.Item.Tid == Weapon, "Schmiede: ältere Datenbank erweitert, alles noch da");
            db.SaveLetter(new(5, 1, 0, "Bert", false, "Neu", "", 0, 0, false, false, now, now.AddDays(30), new Dictionary<int, Bag.Parcel> { [1] = parcel }));
            db.SaveLot(new(9, 1, "Anna", parcel, 100, 0, 0, 0, "", 0, false, now, now.AddHours(24)));
            mine.Receive(parcel);
            db.Save(1, IStorage.ItemKey, mine.Save());
        }
        using (var db = new Database(dir))
        {
            var mine = Bag.From((LuaTable)db.Load("a").Single()[IStorage.ItemKey]!, 1);
            Expect(Pickle.Dump(mine.RecordAt(2, 1)) == wanted && mine.UpgradeAt(2, 1) == state, "Schmiede: nach einem Neustart in der Tasche gleich");
            Expect(Pickle.Dump(db.Letter(5)!.Items[1].Shown()) == wanted && Pickle.Dump(db.Lot(9)!.Item.Shown()) == wanted, "Schmiede: im Brief und im Auktionshaus auch");
            var last = Bag.From(null, 1);
            Expect(last.Receive(db.Lot(9)!.Item) && Pickle.Dump(last.RecordAt(2, 1)) == wanted, "Schmiede: und nach dem Auspacken");
            Outside(dir, "UPDATE character_items SET strength_level = 2, wear = 0, enchant_item = 77 WHERE item_id = " + weapon);
            Expect(Bag.From((LuaTable)db.Load("a").Single()[IStorage.ItemKey]!, 1).UpgradeAt(2, 1) == new Upgrade(2), "Schmiede: von Hand geändert gilt, eine unbekannte Verzauberung nicht");
        }
    }

    static async Task Forging(IPEndPoint server, Accounts accounts, string dir, CancellationToken stop)
    {
        accounts.SetPassword("Schmied", "ein gutes Wort", true);
        var (p, tcp, _) = await Enter(server, accounts.Issue(accounts.Find("Schmied")!, IPAddress.Loopback), "Schmied", stop);
        using var closing = tcp;
        async Task<object?[]> Get(long id) { while (true) if (await p.Next() is var f && p.LastType == 0 && Pickle.Unpack(f) is var m && Equals(m[0], id)) return m; }
        async Task<List<object?[]>> Until()
        {
            var all = new List<object?[]>();
            await p.Send(2, new byte[13]);
            while (true)
            {
                var f = await p.Next();
                if (p.LastType == World.TimeSync) return all;
                if (p.LastType == 0) all.Add(Pickle.Unpack(f));
            }
        }
        async Task<List<object?[]>> Do(params object?[] m) { await p.Send(0xFF, Pickle.Pack(m)); return await Until(); }
        Task<List<object?[]>> Type(string line) => Do(115, 0, line);
        static bool Has(List<object?[]> all, long id) => all.Any(m => Equals(m[0], id));
        static LuaTable? Prop(List<object?[]> all) => all.LastOrDefault(m => Equals(m[0], (long)Forge.Update)) is [_, _, LuaTable t] ? (LuaTable)((LuaTable)t.Array[0]!).Array[1]! : null;
        async Task<bool> Saved(string sql, long wanted) { for (int i = 0; i < 200; i++) { if (Ask(dir, sql) == wanted) return true; await Task.Delay(50, stop); } Program.Log($"{sql}: {Ask(dir, sql)}"); return false; }
        async Task Go(string command) { await p.Send(0xFF, Pickle.Pack(115, 0, command)); await Get(772); await p.Send(3, new byte[21]); await Until(); }

        await Do(Forge.Strengthen, 2, 1); // outside the world
        await p.Send(0xFF, Pickle.Pack(304, new LuaTable().Set("prop_base_name", "Schmied").Set("prop_base_vocation", 1).Set("prop_base_skeleton", 1)));
        long pid = (long)((LuaTable)(await Get(628))[1]!)["pid"]!;
        await p.Send(0xFF, Pickle.Pack(10, pid));
        await Get(772);
        await p.Send(3, new byte[21]);
        await Until();
        await Type("!level 60");
        var kit = (await Type("!kit")).Where(m => m is [12L, LuaTable]).Select(m => (LuaTable)((LuaTable)m[1]!).Array[0]!).Where(t => t["crt"] is LuaTable).ToArray();
        var (weapon, charm) = (kit[0], kit[^1]);
        int tid = (int)(long)((LuaTable)weapon["crt"]!)["tid"]!;
        var price = Forge.NextOf(tid, 0)!;
        string Money = $"SELECT money FROM characters WHERE id = {pid}", Strength = $"SELECT strength_level FROM character_items WHERE character_id = {pid} AND item_id = {tid}";
        var smith = Shops.On(3).First(m => m.Shop == Shops.Smith).Npc;
        await Go($"!npc {smith.Tid}");
        Expect((await Do(11, smith.Uid)).Any(m => m is [(long)Forge.Open, long who] && who == smith.Uid), "Schmiede: der Schmied öffnet das Fenster zum Verstärken (515)");
        Expect(Shops.AtSmith(Travel.Command($"!npc {smith.Tid}", 3)!) && !Shops.AtSmith(new(3, smith.X + 5000, smith.Y, smith.Z, 0)), "Schmiede: verstärkt wird nur bei ihm");
        var done = await Do(Forge.Strengthen, 2, weapon["slot"]);
        Expect(Has(done, Forge.Strengthened) && !Has(done, Forge.NotStrengthened) && Prop(done) is { } one && one["strengthen_level"] is 1L
            && ((LuaTable)((LuaTable)one["basic_prop"]!).Array[0]!).Array is [string, double amount, double bonus, ..] && Math.Abs(bonus - amount * 0.015) < 1e-6, "Schmiede: Verstärken kommt an (618, 146), mit dem Zuwachs");
        Expect(done.FindIndex(m => Equals(m[0], (long)Forge.Update)) < done.FindIndex(m => Equals(m[0], (long)Forge.Strengthened)), "Schmiede: erst der Gegenstand, dann das Ergebnis");
        Expect(await Saved(Strength, 1), "Schmiede: gespeichert");
        foreach (var bad in new object?[][] { [Forge.Strengthen], [Forge.Strengthen, "x", null], [Forge.Strengthen, 2, 20], [Forge.Strengthen, 3, 1], [Forge.Strengthen, long.MaxValue, long.MinValue], [Forge.Strengthen, 2, charm["slot"]] })
            Expect(await Do(bad) is var no && Has(no, Forge.NotStrengthened) && !Has(no, Forge.Strengthened), "Schmiede: ungültige Anfrage abgelehnt (401)");
        foreach (var bad in new object?[][] { [Forge.Enchanting], [Forge.Enchanting, 2, weapon["slot"], 2, 20], [Forge.Enchanting, 9, 1, 2, charm["slot"]], [Forge.Enchanting, 2, charm["slot"], 2, charm["slot"]], [Forge.Repair], [Forge.Repair, 1, 1, 0], [Forge.Repair, null, "x", 2, 9, 11] })
            Expect(Prop(await Do(bad)) is null, "Schmiede: ungültige Anfrage ändert nichts");
        await Do(434, 2, weapon["slot"], 11);
        done = await Do(Forge.Enchanting, 1, 11, 2, charm["slot"]); // 1 stands for what is worn
        Expect(Prop(done)?["enchant_prop"] is LuaTable && done.Any(m => m is [12L, LuaTable { Array: [LuaTable gone] }] && Equals(gone["ins"], 2L) && Equals(gone["slot"], charm["slot"])), "Schmiede: Verzaubern kommt an");

        // Wear and repair at a merchant
        done = await Type("!wear 40");
        Expect(done.Any(m => m is [(long)Forge.Durability, 11L, 60000L]), "Schmiede: Abnutzung kommt an (38)");
        await Do(Forge.Repair, 1, 1, 0);
        Expect(await Saved($"SELECT wear FROM character_items WHERE character_id = {pid} AND item_id = {tid}", 40000), "Schmiede: repariert wird nur beim Händler");
        var (npc, shop) = Shops.On(3).First(m => m.Shop > 0);
        await Go($"!npc {npc.Tid}");
        await p.Send(0xFF, Pickle.Pack(11, npc.Uid));
        Expect(((LuaTable)(await Get(606))[1]!)["repair_coef"] is 1L or 1.0, "Schmiede: der Händler repariert");
        await Until();
        await Type("!money 1000000");
        Expect(await Saved($"SELECT money >= 1000000 FROM characters WHERE id = {pid}", 1), "Schmiede: Silber ist da");
        long rich = Ask(dir, Money);
        done = await Do(Forge.Repair, npc.Uid, shop, 2, 9, 11);
        Expect(done.Any(m => m is [(long)Forge.Durability, 11L, 100000L]) && await Saved(Money, rich - Forge.RepairPrice(tid, 40000, 1)), "Schmiede: ein Stück repariert, Preis wie im Client");
        done = await Do(Forge.Repair, npc.Uid, shop, 1);
        Expect(done.Count(m => Equals(m[0], (long)Forge.Durability)) > 0 && await Saved($"SELECT sum(wear) FROM character_items WHERE character_id = {pid}", 0), "Schmiede: alles andere auf einmal");
        long rest = Ask(dir, Money);
        await Do(Forge.Repair, npc.Uid, shop, 0);
        Expect(Ask(dir, Money) == rest, "Schmiede: nichts zu reparieren kostet nichts");

        // Defeated by an enemy
        await Go("!npc " + npc.Tid);
        await Type("!level 1");
        var at = npc;
        Task Stand(double x) => p.Send(0xFF, Pickle.Pack(97, new LuaTable().Set("x", x).Set("y", (double)at.Y).Set("z", (double)at.Z)));
        await Stand(at.X);
        await Do(395, 11, 2, null, false); // without the weapon it takes longer
        int strongest = Quests.Enemies.Values.SelectMany(e => e).MaxBy(e => e.Level)!.Tid;
        for (int i = 0; i < 12; i++) await Type("!enemy " + strongest);
        await Stand(at.X - 700);
        var cast = new byte[233];
        BinaryPrimitives.WriteInt32LittleEndian(cast.AsSpan(165), 1032011);
        var falling = Get(Forge.Durability);
        for (int i = 0; i < 300 && !falling.IsCompleted; i++) { if (i % 50 == 0) await p.Send(9, cast); await Task.Delay(100, stop); }
        Expect(falling.IsCompletedSuccessfully && (await falling)[2] is 95000L, "Schmiede: eine Niederlage kostet 5 % Haltbarkeit");
        Expect(await Saved($"SELECT max(wear) FROM character_items WHERE character_id = {pid} AND place = 9", 5000), "Schmiede: auch das ist gespeichert");
    }
}
