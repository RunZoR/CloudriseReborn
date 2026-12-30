namespace CloudriseReborn;

/// <summary>What enemies outside of dungeons leave: packages, equipment, bounties and the gifts of the world bosses.</summary>
static partial class SelfTest
{
    static void FieldLooting()
    {
        const int Food = 16845237, Food2 = 16845248, Herbs2 = 16845269, Ice = 16777551;
        static bool All(int tid) => true;
        static bool Refused(string text) { try { Loot.Parse(text); return false; } catch (InvalidDataException) { return true; } }
        Expect(Items.PackagesOf(17, 60, 1) is [Food] && Items.PackagesOf(26, 80, 3).SequenceEqual([Food2, Herbs2]) && Items.PackagesOf(2, 60, 2) is [Food]
            && Items.PackagesOf(17, 60, 0).Length == 0 && Items.PackagesOf(17, 36, 1).Length == 0, "Pakete nach Karte, Stufe und Rang aus dem Client");
        Expect(Items.SpecialsOf(2526, 1).Contains(Ice) && Items.SpecialsOf(17, 1).Length == 0 && Items.MostOf(Food) == 20, "Besonderheiten einer Karte, ohne reine Questgegenstände, und die Obergrenze");
        foreach (int box in new[] { Food, Food2, Herbs2, 16779274 })
        {
            var opener = Bag.From(null, 1);
            opener.Give(box, 1);
            int at = Enumerable.Range(0, 200).First(s => opener.At(Bag.Pack, s)?.Tid == box);
            var inside = Items.UseOf(box)?.Any ?? [];
            Expect(inside.Length > 2 && inside.All(i => Items.Of(i) is not null) && opener.UseItem(Bag.Pack, at) == 0 && opener.Count(box) == 0 && inside.Sum(opener.Count) == 1, $"Paket {box} gibt eines von {inside.Length}");
        }

        var enemies = Quests.Enemies.SelectMany(m => m.Value.Select(n => (Map: m.Key, Npc: n))).ToArray();
        var sure = new Loot { Field = new() { Packages = new() { Ordinary = 100, Elite = 100, Boss = 100 }, Gear = new() { Ordinary = 100, Elite = 100, Boss = 100 }, WorldRare = 100, WorldGear = 100 } };
        foreach (int rank in new[] { 0, 1, 2 }) Expect(enemies.Count(e => e.Npc.Rank == rank) > 50, $"Gegner vom Rang {rank} stehen in der Welt");
        foreach (var (map, npc) in enemies.Where(e => e.Npc.Kind > 0))
        {
            var finds = sure.FieldRoll(map, npc, 1, npc.Level, All, 1);
            bool piece = finds.Any(f => Items.IsEquip(f.Tid));
            if (!finds.Any(f => Items.UseOf(f.Tid)?.Any is not null) || piece == (npc.Rank == 2)) Expect(false, $"Gegner {npc.Tid} auf {map} hat nicht die erwartete Beute");
        }
        Expect(true, "jeder Gegner mit Rang hat Pakete, Bosse geben ihre Ausrüstung persönlich");
        foreach (int level in new[] { 37, 49, 61, 73, 109 })
            for (int vocation = 0; vocation <= 9; vocation++)
                for (int quality = 2; quality <= 3; quality++)
                {
                    int id = Equips.FieldPiece(vocation, level, 109, quality, 50);
                    if (id == 0 || Equips.Of(id)!.Level > Equips.FieldLevel(level, 50) || Items.Of(id)!.Level > level || Goods.QualityOf(id) is not (2 or 3) || !Items.For(id, vocation))
                        Expect(false, $"Ausrüstung für Klasse {vocation}, Stufe {level}, Farbe {quality}: {id}");
                }
        Expect(Equips.FieldLevel(37, 50) == 10 && Equips.FieldLevel(73, 50) == 50 && Equips.FieldLevel(109, 50) == 50, "grüne und blaue Ausrüstung für jede Klasse, tragbar und unter der aus Dungeons");

        var wolf = enemies.First(e => e.Npc.Tid == 4792);
        Expect(new Loot { Enemies = new() { [4792] = [] } }.FieldRoll(wolf.Map, wolf.Npc, 1, 60, All, 1).Count == 0 && sure.FieldRoll(wolf.Map, wolf.Npc, 1, 60, All, 0).Count == 0
            && new Loot { Field = Loot.FieldRules.Off }.FieldRoll(wolf.Map, wolf.Npc, 1, 60, All, 1).Count == 0, "eigene Listen, Rate 0 und abgeschaltete Regeln geben nichts dazu");
        Expect(WorldBosses.Bounties.Count > 80 && WorldBosses.Bounties.All(b => b.Kind is >= 0 and <= 2 && b.Gifts.Length > 0 && b.Gifts.All(g => Items.Of(g.Item) is not null && g.Count > 0)) && WorldBosses.BountyOf(3, 4792) is null, "Kopfgelder aus dem Client");
        Expect(Loot.BountyShare(0, true, 9) == 2 && Loot.BountyShare(0, false, 4) == 1.5 && Loot.BountyShare(0, false, 5) == 1 && Loot.BountyShare(0, false, 10) == 0.75 && Loot.BountyShare(0, false, 13) == 0 && Loot.BountyShare(0, false, 99) == 0
            && Loot.BountyShare(2, false, 0) == 1.5 && Loot.BountyShare(2, false, 1) == 1 && Math.Abs(Loot.BountyShare(1, false, 12) - 0.8) < 1e-9 && Loot.BountyShare(2, false, 2) == 0.5 && Loot.BountyShare(2, false, 3) == 0, "Kopfgelder werden im Lauf der Woche weniger");
        foreach (var b in WorldBosses.Bounties)
            if (Quests.Enemies.GetValueOrDefault(b.Map)?.Count(n => n.Tid == b.Tid && Math.Abs(n.X - b.Place[0]) < 1 && Math.Abs(n.Y - b.Place[1]) < 1 && Math.Abs(n.Z - b.Place[2]) <= 100 && n.Level == b.Level) != 1)
                Expect(false, $"Bounty {b.Tid} does not stand on map {b.Map} where the client marks it");
        Expect(WorldBosses.Bounties.Select(b => b.Name).Distinct().Count() == WorldBosses.Bounties.Count && WorldBosses.SealLevel(0) == 1 && WorldBosses.SealLevel(2999) == 1 && WorldBosses.SealLevel(3000) == 2
            && WorldBosses.SealLevel(WorldBosses.MostExperience) == 10, "Bounties: names are unique, the seal has ten levels");
        // The same boss on two days counts twice, a new week begins at nothing, and all of it is saved
        var hunter = Bag.From(null, 1);
        for (int n = 0; n < 20; n++) hunter.CountBounty(0, 700);
        hunter.CountBounty(1, 700);
        hunter.SealExperience = long.MaxValue;
        hunter = Bag.From(hunter.Save(), 1);
        Expect(hunter.BountiesOf(0, 700) == Loot.MostBounties(0) && hunter.BountiesOf(1, 700) == 1 && hunter.BountiesOf(2, 700) == 0 && hunter.BountiesOf(0, 707) == 0 && hunter.SealExperience == WorldBosses.MostExperience, "Bounties: counted for the week");
        hunter.CountBounty(0, 707);
        Expect(hunter.BountiesOf(0, 707) == 1, "Bounties: a new week begins with the first");
        var saturday = new DateTime(2027, 1, 2, 12, 0, 0);
        Expect(Loot.BountyPeriod(0, saturday) > Loot.BountyPeriod(1, saturday) && Loot.BountyPeriod(1, saturday) > Loot.BountyPeriod(2, saturday)
            && Loot.BountyPeriod(1, saturday.AddDays(1)) == Loot.BountyPeriod(2, saturday.AddDays(1)), "Kopfgelder: täglich, donnerstags und sonntags, sonntags");
        foreach (var boss in WorldBosses.All)
        {
            var (usual, lucky) = (new Loot { Field = Loot.FieldRules.Off }.WorldGifts(boss, 1, 109, 1), sure.WorldGifts(boss, 1, 109, 1));
            Expect(usual.Count == boss.Gifts.Count(g => Items.For(g.Item, 1)) && usual.All(g => Items.UseOf(g.Tid)?.Mount is null or 0) && lucky.Any(g => Items.IsEquip(g.Tid)) && boss.Money > 0, $"Weltboss {boss.Tid}: das Reittier ist ein seltener Fund");
        }
        var saved = Bag.From(null, 1);
        saved.Claim(2, 0, 4792, 50); saved.Claim(2, -1, 4792, 50); saved.Claim(6, 0, 4898, 40);
        saved = Bag.From(saved.Save(), 1);
        Expect(saved.Claimed(2, -1, 4792, 1) && saved.ClaimsSince(45, (_, mode, _) => mode == 0) == 1 && saved.ClaimsSince(40, (_, mode, _) => mode == 0) == 2, "Ansprüche werden gespeichert und gezählt");
        Expect(Loot.Parse(Loot.Example).Field == new Loot().Field && Loot.Parse("{\"listed\":{\"chance\":30}}").Field == new Loot().Field
            && Refused("{\"field\":{\"specials\":101}}") && Refused("{\"field\":{\"gear\":{\"boss\":-1}}}") && Refused("{\"field\":{\"worthBoss\":1000}}") && Refused("{\"field\":{\"packages\":null}}"), "Regeln in loot.json, auch mit einer älteren Datei");
    }
}
