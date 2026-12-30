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
        using var stop = new CancellationTokenSource(TimeSpan.FromMinutes(5));
        try
        {
            Directory.CreateDirectory(dir);
            ForgeRules();
            GemRules();
            ApartRules();
            Sources();
            GemDatabase(Path.Combine(dir, "gem-database"));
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

    /// <summary>A character at the highest level with a piece that has sockets (slot 1 of the bag) and the best gem for each of them, in order from slot 2.</summary>
    static (Bag Bag, int Piece, int[] Gems) Socketed()
    {
        var bag = Bag.From(null, 1);
        bag.SetLevel(Levels.Last);
        foreach (int s in Enumerable.Range(1, 32)) if (bag.At(2, s) is { } i) bag.Remove(i.Tid, i.Count);
        // Two sockets that take different gems, so that a gem in the wrong one can be tried
        int piece = Gems.Pieces.Where(p => Gems.SocketsOf(p) is { Length: 2 } m && m[0] != m[1] && Items.For(p, 1) && Items.Of(p)!.Sell > 0 && !Equips.Of(p)!.Pvp).OrderByDescending(p => Equips.Of(p)!.Level)
            .First(p => Usable(p, 0).Any(g => !Gems.Fits(g, p, 1)) && Usable(p, 1).Any());
        int[] gems = [Usable(piece, 0).First(g => !Gems.Fits(g, piece, 1)), Usable(piece, 1).First()];
        bag.Give(piece, 1);
        foreach (int gem in gems) bag.Give(gem, 1);
        return (bag, piece, gems);

        IEnumerable<int> Usable(int p, int socket) => Gems.All.Order().Where(g => Gems.Fits(g, p, socket) && Gems.ValuesOf(g, p, 1, Levels.Last).Any(v => Equips.Stats(v.Prop)));
    }
    static Dictionary<int, (int, int)> Into(params (int Socket, int Slot)[] gems) => gems.ToDictionary(g => g.Socket, g => (2, g.Slot));

    /// <summary>Taking equipment apart: what comes back, and that nothing gets lost or doubled.</summary>
    static void ApartRules()
    {
        Program.Log($"{Pets.FoodCount} kinds of food for the companion, {Pets.PartCount} pieces for the button of the bag, {Equips.All.Count(Pets.ComesApart)} of {Equips.All.Count} pieces come apart");
        Expect(Pets.FoodCount > 10000 && Pets.PartCount > 1000 && Pets.Level == 60 && Pets.MostEnergy == 8000, "Dismantling: food, pieces and the limit come from the client");
        Expect(Pets.EnergyIn(null) == 0 && Pets.EnergyIn(PlayerPreferences.With(null, Pets.Key, Pets.WithEnergy(null, 99999))) == 8000 && Pets.EnergyIn(PlayerPreferences.With(null, Pets.Key, Pets.WithEnergy(null, -5))) == 0, "Dismantling: energy stays within its limits");
        Expect(Gems.All.All(g => Gems.Of(g)!.Value is var o && (o.Level <= 3 ? Gems.Recovered(g) == g : Gems.Of(Gems.Recovered(g)) is { } less && less.Id == o.Id && less.Level == o.Level - 1)) && Gems.Recovered(0) == 0, "Dismantling: gems above level 3 come back one level lower");

        var (bag, weapon, _) = Equipped();
        var before = Forge.NextOf(weapon, 0)!;
        int had = bag.Count(before.Material), slot = SlotOf(bag, weapon);
        Expect(bag.Strengthen(2, slot) == true && bag.Strengthen(2, slot) == true && bag.Count(before.Material) < had && Pets.ComesApart(weapon), "Dismantling: a strengthened weapon to take apart");
        long uid = (long)bag.RecordAt(2, slot)!["uid"]!;
        int hand = Enumerable.Range(1, 32).First(s => bag.Move(2, slot, bag.Worn, s));
        Expect(bag.Spare(uid) is null && bag.TakeApart(uid) is null && bag.At(bag.Worn, hand) is not null, "Dismantling: nothing that is worn");
        bag.Move(bag.Worn, hand, 2, slot);
        bag.Held = [uid];
        Expect(bag.TakeApart(uid) is null, "Dismantling: nothing out of a running trade");
        bag.Held = [];
        bool bound = bag.Offerable(slot) is null;
        Expect(bag.TakeApart(uid) is { Count: > 0 } back && back.Values.Sum() == before.Count + Forge.NextOf(weapon, 1)!.Count && bag.Count(before.Material) == had && !bag.Owns(weapon), "Dismantling: the material of both levels is back, the weapon gone");
        Expect(bag.TakeApart(uid) is null && bag.Count(before.Material) == had && bag.TakeApart(0) is null && bag.TakeApart(long.MinValue) is null, "Dismantling: a second time gives nothing");
        Expect(!bound || bag.Offerable(Enumerable.Range(1, 32).First(s => bag.At(2, s)?.Tid == before.Material)) is null, "Dismantling: from a bound piece comes bound material");

        // A full bag: two gems need two slots, and only that of the piece itself is free
        var (full, piece, gems) = Socketed();
        int where = SlotOf(full, piece);
        Expect(full.Insert(2, where, Into((0, SlotOf(full, gems[0])), (1, SlotOf(full, gems[1])))), "Dismantling: a piece with gems");
        long other = (long)full.RecordAt(2, where)!["uid"]!;
        int[] expected = [.. gems.Select(Gems.Recovered).Distinct()];
        while (full.HasRoom) full.Give(Weapon, 1);
        var refused = Pickle.Dump(full.Save());
        Expect(expected.Length == 2 && full.TakeApart(other) is null && Pickle.Dump(full.Save()) == refused, "Dismantling: without room for everything nothing happens");
        full.Discard(2, Enumerable.Range(1, 32).First(s => full.At(2, s)?.Tid == Weapon));
        Expect(full.TakeApart(other) is { Count: 2 } && expected.All(g => full.Count(g) == 1) && !full.Owns(piece) && full.Waiting == 0, "Dismantling: with one more free slot both gems are back");
    }

    static void GemRules()
    {
        Expect(Gems.All.Count > 100 && Gems.Pieces.Count > 12000, "Gems: gems and sockets loaded from the client");
        // A few of the highest levels are above what the client allows for any piece
        int never = Gems.All.Count(g => Gems.Of(g)!.Value.Level <= 5 && !Gems.Pieces.Any(p => Enumerable.Range(0, Gems.SocketsOf(p).Length).Any(n => Gems.Fits(g, p, n))));
        Expect(never == 0, $"Gems: each gem up to level 5 fits somewhere ({never} do not)");
        Expect(Gems.Pieces.Where(p => Gems.MostOf(p) > 0).Take(200).All(p => Gems.All.All(g => !Gems.Fits(g, p, 0) || Gems.Of(g)!.Value.Level <= Gems.MostOf(p))), "Gems: not above the highest level of a piece");
        Expect(Gems.Parse("x,-5,99999999999,1") is [0, 0, 0, 0] && Gems.Text([0, 0]) == "" && Gems.Of(0) is null && !Gems.Fits(0, 0, 0) && !Gems.Fits(Gems.All.First(), Weapon, -1), "Gems: nonsense is no gem");

        var (bag, piece, gems) = Socketed();
        int[] at = [SlotOf(bag, piece), SlotOf(bag, gems[0]), SlotOf(bag, gems[1])];
        LuaTable Shown(Bag b, int place, int slot) => (LuaTable)((LuaTable)b.RecordAt(place, slot)!["equip_prop"]!)["socket_prop"]!;
        Expect(Shown(bag, 2, at[0]).Array is [LuaTable first, LuaTable second] && Equals(first["sock_mask"], Gems.SocketsOf(piece)[0]) && second["gem_id"] is null, "Gems: empty sockets are shown");
        bool Same() => bag.UpgradeAt(2, at[0]) == Upgrade.None && bag.Count(gems[0]) >= 1 && bag.Count(gems[1]) >= 1 && bag.Offerable(at[0]) is not null;
        Expect(!bag.Insert(2, at[0], Into((1, at[1]))) && !bag.Insert(2, at[0], Into((0, at[1]), (1, 30))) && !bag.Insert(2, at[0], Into((2, at[1]))) && !bag.Insert(2, at[0], Into((-1, at[1])))
            && !bag.Insert(2, at[0], Into()) && !bag.Insert(2, at[0], Into((0, at[0]))) && !bag.Insert(2, at[1], Into((0, at[1]))) && !bag.Insert(2, 30, Into((0, at[1])))
            && !bag.Insert(2, at[0], new Dictionary<int, (int, int)> { [0] = (9, 11) }) && Same(), "Gems: all or nothing, only what fits");
        foreach (int held in at[..2])
        {
            bag.Held = [bag.Offerable(held)!.Uid];
            bool refused = !bag.Insert(2, at[0], Into((0, at[1])));
            bag.Held = [];
            Expect(refused && Same(), "Gems: nothing out of a running trade");
        }
        bag.Held = [];
        Expect(bag.Insert(2, at[0], Into((0, at[1]), (1, at[2]))) && bag.Count(gems[0]) == 0 && bag.Count(gems[1]) == 0 && bag.UpgradeAt(2, at[0]) == new Upgrade(Gems: $"{gems[0]},{gems[1]}") && bag.Offerable(at[0]) is null, "Gems: both inserted at once, used up and bound");
        Expect(Shown(bag, 2, at[0]).Array[1] is LuaTable inside && Equals(inside["item_id"], gems[1]) && Equals(inside["gem_id"], Gems.Of(gems[1])!.Value.Id) && Equals(inside["gem_lv"], Gems.Of(gems[1])!.Value.Level), "Gems: the client sees them");

        // One gem does not fill two sockets, a new one replaces the old one
        int twin = Gems.Pieces.First(p => Gems.SocketsOf(p) is { Length: 2 } m && m[0] == m[1] && Gems.All.Any(g => Gems.Fits(g, p, 0)));
        int gem = Gems.All.First(g => Gems.Fits(g, twin, 0)), other = Gems.All.First(g => g != gem && Gems.Fits(g, twin, 0));
        var chest = Bag.From(null, 1);
        chest.Give(twin, 1);
        chest.Give(gem, 1);
        int where = SlotOf(chest, twin), stone = SlotOf(chest, gem);
        Expect(!chest.Insert(2, where, Into((0, stone), (1, stone))) && chest.Count(gem) == 1, "Gems: one gem is not enough for two sockets");
        chest.Give(gem, 1);
        chest.Give(other, 1);
        Expect(chest.Insert(2, where, Into((1, SlotOf(chest, gem)))) && chest.UpgradeAt(2, where)!.Gems == $"0,{gem}" && chest.Insert(2, where, Into((1, SlotOf(chest, other))))
            && chest.UpgradeAt(2, where)!.Gems == $"0,{other}" && chest.Count(gem) == 1 && chest.Count(other) == 0, "Gems: a new gem replaces the old one, the rest of a stack stays");

        // Worn they give their values, in a duel not those against monsters
        var values = gems.SelectMany(g => Gems.ValuesOf(g, piece, 1, Levels.Last)).ToArray();
        Expect(values.Length > 0 && Gems.All.Where(g => Gems.Of(g) is { } o && o.Gem.Levels[o.Level - 1].LastLevel < Levels.Last).ToArray() is { Length: > 0 } early && early.All(g => Gems.Pieces.Take(500).All(p => !Gems.ValuesOf(g, p, 1, Levels.Last).Any())), "Gems: values only at the right level");
        var bare = new Stats(1, 100, []);
        var (strong, main) = (new Stats(1, 100, [(1, piece, [new(Stats.PveAttack, 50, 1, "", "", "", 0, 0)])]), new Stats(1, 100, [(1, piece, [new("prop_num_add_vit", 5, 1, "", "", "", 0, 0)])]));
        Expect(strong.Attack - bare.Attack is >= 250 and < 300 && strong.AttackOnPlayers == bare.Attack && main.Health == bare.Health + 100, $"Gems: attack against monsters does not count in a duel ({strong.Attack} {bare.Attack} {strong.AttackOnPlayers}, {main.Health} {bare.Health})");
        int wearAt = Enumerable.Range(1, 32).First(s => bag.Move(2, at[0], 9, s));
        var with = bag.Stats();
        var again = Bag.From((LuaTable)Pickle.Unpack(Pickle.Pack(bag.Save()))[0]!, 1);
        Expect(Pickle.Dump(again.RecordAt(9, wearAt)) == Pickle.Dump(bag.RecordAt(9, wearAt)) && again.UpgradeAt(9, wearAt)!.Gems == $"{gems[0]},{gems[1]}", "Gems: saved with the piece");
        var empty = Bag.From(null, 1);
        empty.SetLevel(Levels.Last);
        empty.Give(piece, 1);
        empty.Move(2, SlotOf(empty, piece), 9, wearAt);
        var without = empty.Stats();
        Expect(with.Attack > without.Attack || with.Health > without.Health || with.Critical > without.Critical || with.Power > without.Power || with.Reduction > without.Reduction, "Gems: the character gets stronger");
        Expect(Bag.From(null, 1) is var low && low.GiveGems() is var none && Bag.From(null, 1) is var high && Raised(high).GiveGems() is { Length: > 0 }, "Gems: !gems gives something at the highest level");
        static Bag Raised(Bag b) { b.SetLevel(Levels.Last); return b; }
    }

    /// <summary>Where the stones for strengthening and the gems come from.</summary>
    static void Sources()
    {
        var stones = Equips.All.SelectMany(t => Enumerable.Range(0, Math.Max(0, Forge.MostOf(t))).Select(n => Forge.NextOf(t, n)?.Material ?? 0)).Where(m => m != 0).ToHashSet();
        var made = Crafting.Recipes.Where(r => r.Value.Trainers.Length > 0).SelectMany(r => r.Value.Products).Select(n => n.Id).ToHashSet();
        var dropped = Items.AllLoot.ToHashSet();
        var given = Items.AllRewards.ToHashSet();
        Program.Log($"{stones.Count} stones: {stones.Count(made.Contains)} from recipes, {stones.Count(dropped.Contains)} from enemies, {stones.Count(given.Contains)} from quests, {stones.Count(Shops.Supplies.Contains)} at the grocer. Without a source: {string.Join(", ", stones.Where(s => !made.Contains(s) && !dropped.Contains(s) && !given.Contains(s) && !Shops.Supplies.Contains(s)))}");
        Expect(stones.All(s => made.Contains(s) || dropped.Contains(s) || given.Contains(s) || Shops.Supplies.Contains(s)), "Sources: each stone for strengthening can be had somewhere");
        Expect(Equips.All.Where(t => Forge.NextOf(t, 0) is not null).GroupBy(t => (t >> 24, Equips.Of(t)!.Pvp)).All(g => Shops.Supplies.Contains(Forge.NextOf(g.MinBy(t => Equips.Of(t)!.Level), 0)!.Material)), "Sources: the first stone of each kind is sold");
        Expect(!Shops.Supplies.Any(Shops.GoodsOf(Shops.SupplyShop).Contains) && Shops.GoodsOf(Shops.SupplyShop).Length > 0, "Sources: no merchant sells them unless the owner wants it");
        Gear = new() { SellSupplies = true };
        Expect(Shops.Supplies.All(t => Items.PriceOf(t) > 0) && Shops.GoodsOf(Shops.SupplyShop).Distinct().Count() == Shops.GoodsOf(Shops.SupplyShop).Length && Shops.Supplies.All(Shops.GoodsOf(Shops.SupplyShop).Contains), "Sources: sold for the price of the client");
        // The boxes with gems from dungeons: one gem of the list each, and a higher one fits a piece without any crafting
        var boxes = dropped.Where(i => Items.UseOf(i) is { Any: { Length: > 0 } any } && any.All(g => Gems.Of(g) is not null)).ToArray();
        foreach (int box in boxes)
        {
            var opened = Bag.From(null, 1);
            opened.SetLevel(Levels.Last);
            var inside = Items.UseOf(box)!.Any!;
            int before = inside.Sum(opened.Count);
            opened.Give(box, 1);
            Expect(opened.UseItem(2, SlotOf(opened, box)) is not null && opened.Count(box) == 0 && inside.Sum(opened.Count) == before + 1, $"Sources: box {box} gives one gem");
            Expect(inside.Select(g => Gems.Of(g)!.Value.Level).Distinct().Count() == 1 && inside.Select(g => Gems.Of(g)!.Value.Id).Distinct().Count() == inside.Length, $"Sources: box {box} holds different gems of one level");
        }
        var levels = boxes.SelectMany(b => Items.UseOf(b)!.Any!).Select(g => Gems.Of(g)!.Value).Select(g => (g.Id, g.Level)).ToHashSet();
        Expect(new[] { 1, 3, 4 }.All(n => levels.Contains((1, n))) && new[] { 1, 2, 4, 5, 6 }.All(n => levels.Contains((101, n))), "Sources: dungeons give gems of both stages up to the sixth level");
        var (found, target, _) = Socketed();
        int high = boxes.SelectMany(b => Items.UseOf(b)!.Any!).Where(g => Gems.Fits(g, target, 0)).MaxBy(g => Gems.Of(g)!.Value.Level);
        found.Give(high, 1);
        Expect(Gems.Of(high)!.Value.Level > 1 && found.Insert(2, SlotOf(found, target), Into((0, SlotOf(found, high)))) && found.UpgradeAt(2, SlotOf(found, target))!.Gems.StartsWith($"{high}"), "Sources: a higher gem from a box goes into a socket");
        // What is still missing. The client hides the recipes of these levels in this version.
        var gemsHad = made.Concat(dropped).Concat(given).Concat(Shops.Supplies).Concat(boxes.SelectMany(b => Items.UseOf(b)!.Any!)).ToHashSet();
        Program.Log("Gems without a source: " + string.Join(", ", Gems.All.Where(g => !gemsHad.Contains(g)).Select(g => Gems.Of(g)!.Value).GroupBy(g => g.Id).OrderBy(g => g.Key).Select(g => $"{g.Key}: {string.Join("/", g.Select(x => x.Level).Order())}")));
        Gear = new();
    }

    /// <summary>A piece with gems on every way out of the bag and back.</summary>
    static void GemDatabase(string dir)
    {
        Directory.CreateDirectory(dir);
        using (var c = Database.Open(Path.Combine(dir, Database.FileName))) Database.Upgrade(c, dir, Database.Steps[..^1]);
        Outside(dir, $"INSERT INTO characters (id, account, slot, name, class, level, money, saved_at) VALUES (1, 'a', 1, 'Anna', 1, 5, 700, '2026-01-01 00:00:00'); INSERT INTO character_items (character_id, place, slot, item_id, basic_values, random_values, strength_level) VALUES (1, 2, 3, {Weapon}, '[]', '[]', 2);"
            + "INSERT INTO guilds (id, name) VALUES (7, 'Gilde'); INSERT INTO guild_ranks (guild_id, rank, name, position) VALUES (7, 1, 'Rang', 10); INSERT INTO guild_members (guild_id, character_id, rank) VALUES (7, 1, 1)");
        Gear = new() { BindOnUpgrade = false };
        var (bag, piece, gems) = Socketed();
        Expect(bag.Insert(2, 1, Into((0, SlotOf(bag, gems[0])), (1, SlotOf(bag, gems[1])))), "Gems: inserted");
        Gear = new();
        string wanted = Pickle.Dump(bag.RecordAt(2, 1));
        var other = Bag.From(null, 2);
        Expect(Bag.Trade(bag, [bag.Offerable(1)!], 0, other, [], 0) && other.At(2, 1)?.Tid == piece && Pickle.Dump(other.RecordAt(2, 1)) == wanted && Bag.Trade(other, [other.Offerable(1)!], 0, bag, [], 0), "Gems: stay in the piece in a trade");
        Expect(bag.Sell((long)bag.RecordAt(2, 1)!["uid"]!, 1) && bag.BuyBack(1, 1) && Pickle.Dump(bag.RecordAt(2, 1)) == wanted, "Gems: stay when it is bought back");
        var parcel = bag.Send([bag.Offerable(1)!], 0)!.Single();
        var now = DateTime.UtcNow;
        using (var db = new Database(dir))
        {
            var mine = Bag.From((LuaTable)db.Load("a").Single()[IStorage.ItemKey]!, 1);
            Expect(mine.At(2, 3)?.Tid == Weapon && mine.UpgradeAt(2, 3) == new Upgrade(2), "Gems: older database extended, everything is still there");
            db.SaveLetter(new(5, 1, 0, "Bert", false, "Neu", "", 0, 0, false, false, now, now.AddDays(30), new Dictionary<int, Bag.Parcel> { [1] = parcel }));
            db.SaveLot(new(9, 1, "Anna", parcel, 100, 0, 0, 0, "", 0, false, now, now.AddHours(24)));
            db.SaveGuildBank(7, new() { [(1, 1)] = parcel });
            mine.Receive(parcel);
            db.Save(1, IStorage.ItemKey, mine.Save());
        }
        using (var db = new Database(dir))
        {
            var mine = Bag.From((LuaTable)db.Load("a").Single()[IStorage.ItemKey]!, 1);
            Expect(Pickle.Dump(mine.RecordAt(2, 1)) == wanted, "Gems: the same in the bag after a restart");
            Expect(Pickle.Dump(db.Letter(5)!.Items[1].Shown()) == wanted && Pickle.Dump(db.Lot(9)!.Item.Shown()) == wanted && Pickle.Dump(db.GuildBank(7)[(1, 1)].Shown()) == wanted, "Gems: and in a letter, the auction house and the guild bank");
            Outside(dir, $"UPDATE character_items SET gems = '5,{gems[1]},x' WHERE item_id = {piece}");
            Expect(Bag.From((LuaTable)db.Load("a").Single()[IStorage.ItemKey]!, 1).UpgradeAt(2, 1)!.Gems == $"0,{gems[1]},0", "Gems: changed by hand counts, an unknown gem does not");
        }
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

        // Gems: put in with the message of the client, which names more about each gem than we need
        await Type("!level 73");
        var got = (await Type("!gems")).Where(m => m is [12L, LuaTable]).Select(m => (LuaTable)((LuaTable)m[1]!).Array[0]!).Where(t => t["crt"] is LuaTable).ToArray();
        object? Tid(LuaTable t) => ((LuaTable)t["crt"]!)["tid"];
        // Whoever wears something with sockets gets gems for that and no new piece
        var fresh = got.FirstOrDefault(t => Gems.SocketsOf((int)(long)Tid(t)!).Length > 0);
        var (place, slot, piece) = fresh is null ? (1, 11L, tid) : (2, fresh["slot"], (int)(long)Tid(fresh)!);
        bool Goes(LuaTable t, int n) => Gems.Fits((int)(long)Tid(t)!, piece, n);
        var gem = got.First(t => Gems.Of((int)(long)Tid(t)!) is not null && Enumerable.Range(0, 8).Any(n => Goes(t, n)));
        int socket = Enumerable.Range(0, 8).First(n => Goes(gem, n)) + 1;
        LuaTable Gem(object? slot) => new LuaTable().Set("loc", 2).Set("slot", slot).Set("uid", 1).Set("idx", socket).Set("gem_id", 1).Set("gem_lv", 99);
        foreach (var bad in new object?[][] { [Gems.Insert], [Gems.Insert, place, slot, null], [Gems.Insert, place, slot, new LuaTable()], [Gems.Insert, place, slot, new LuaTable().Set(socket, "x")], [Gems.Insert, place, slot, new LuaTable().Set("a", Gem(gem["slot"]))],
            [Gems.Insert, place, slot, new LuaTable().Set(9, Gem(gem["slot"]))], [Gems.Insert, place, slot, new LuaTable().Set(socket, Gem(long.MaxValue))], [Gems.Insert, 2, gem["slot"], new LuaTable().Set(socket, Gem(gem["slot"]))], [Gems.InsertSenior], [Gems.InsertSenior, place, slot, socket, 1] })
            Expect(await Do(bad) is var no && !Has(no, Gems.Inserted) && !no.Any(m => m is [(long)Forge.Update, ..] && Prop([m])?["socket_prop"] is LuaTable s && s.Array.Any(x => ((LuaTable)x!)["gem_id"] is not null)), "Gems: invalid request changes nothing");
        done = await Do(Gems.Insert, place, slot, new LuaTable().Set(socket, Gem(gem["slot"])));
        Expect(Has(done, Gems.Inserted) && Prop(done)?["socket_prop"] is LuaTable sockets && ((LuaTable)sockets.Array[socket - 1]!)["item_id"] is long set && Equals(set, Tid(gem)), "Gems: inserting arrives (618, 351)");
        Expect(await Saved($"SELECT count(*) FROM character_items WHERE character_id = {pid} AND item_id = {piece} AND gems LIKE '%{Tid(gem)}%'", 1), "Gems: saved");

        // Dismantling: the button of the bag and the window of the companion send the same message
        string Pieces = $"SELECT count(*) FROM character_items WHERE character_id = {pid} AND item_id = {tid}";
        long had = Ask(dir, Pieces);
        var spare = (await Type($"!item {tid}")).Where(m => m is [12L, LuaTable]).Select(m => (LuaTable)((LuaTable)m[1]!).Array[0]!).First(t => t["crt"] is LuaTable);
        string Energy = $"SELECT count(*) FROM characters WHERE id = {pid} AND instr(preferences, CAST('energy' AS BLOB)) > 0";
        int gain = Pets.EnergyOf((int)(long)Tid(spare)!);
        Expect(await Saved(Pieces, had + 1), "Dismantling: a second weapon in the bag");
        object? Uid(LuaTable t) => ((LuaTable)t["crt"]!)["uid"];
        foreach (var bad in new object?[][] { [Pets.FeedGear], [Pets.FeedGear, "x"], [Pets.FeedGear, Uid(weapon), false], [Pets.FeedGear, Uid(gem), false], [Pets.FeedGear, long.MinValue, true], [Pets.Feed], [Pets.Feed, Tid(spare), 1, true], [Pets.Feed, Tid(gem), 0, true], [Pets.Feed, Tid(gem), -1, true], [Pets.Feed, Tid(gem), 100_000, true], [Pets.Feed, long.MaxValue, 1, true] })
            Expect(await Do(bad) is var no && !Has(no, Pets.Fed) && !Has(no, 12), "Dismantling: invalid request changes nothing");
        done = await Do(Pets.FeedGear, Uid(spare), false);
        Expect(done.Any(m => m is [(long)Pets.Fed, Pets.Done]) && done.Any(m => m is [12L, LuaTable { Array: [LuaTable gone] }] && Equals(gone["ins"], 2L) && Equals(gone["slot"], spare["slot"])), "Dismantling: the piece disappears and the client hears of it (421)");
        Expect(await Saved(Pieces, had) && (gain == 0 || await Saved(Energy, 1)), "Dismantling: piece and energy are saved");
        Expect(!Has(await Do(Pets.FeedGear, Uid(spare), false), Pets.Fed), "Dismantling: a repeated request finds nothing");
        const int Meal = 1 << 24 | 1796; // ordinary herb
        string Meals = $"SELECT coalesce(sum(count), 0) FROM character_items WHERE character_id = {pid} AND item_id = {Meal}";
        await Type($"!item {Meal} 5");
        Expect(Pets.EnergyOf(Meal) > 0 && await Saved(Meals, 5) && Has(await Do(Pets.Feed, Meal, 2, false), Pets.Fed) && await Saved(Meals, 3) && !Has(await Do(Pets.Feed, Meal, 4, false), Pets.Fed) && await Saved(Meals, 3), "Dismantling: the companion eats ordinary food, never more than there is");
        await Type("!level 60");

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
