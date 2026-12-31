namespace CloudriseReborn;

/// <summary>What equipment gives: as much as in the original, something else for each way of fighting, and only up to a level where a dungeon says so.</summary>
static partial class SelfTest
{
    /// <summary>Somebody who survives a few blows. Without equipment a new character does not.</summary>
    static readonly Stats Sturdy = new(0, Levels.Last, [(11, 0, [new("prop_num_add_vit", 300, 1, "", "", "", 0, 0)])]);

    static void Attributes()
    {
        static Stats Dressed(int vocation, int way, int tier, int most = 0, int level = Levels.Last) => new(vocation, level,
            Outfits.Of(vocation, way, tier).Select(p => (p.Key, p.Value, Equips.Draw(p.Value) is var d ? d.Basic.Concat(d.Random) : [])), way: way, most: most);
        static Stats With(int vocation, int way, params Equips.Value[] values) => new(vocation, 73, [(11, 0, values)], way: way);
        static Equips.Value Of(string prop, double amount) => new(prop, amount, 1, "", "", "", 0, 0);

        // The table of the client says how strong companions with equipment of a level are. Players of the original were as strong.
        var measured = new[] { 105, 120, 180, 210, 240, 270 }.Select(tier => (Tier: tier, Is: Dressed(1, 0, tier), Table: Combat.Fighter(tier))).ToArray();
        Expect(measured.All(m => Math.Abs(m.Is.Attack / m.Table[0] - 1) < 0.15), "Werte: Angriff wie in der Tabelle des Spiels, " + string.Join(", ", measured.Select(m => $"{m.Tier}: {m.Is.Attack:0}/{m.Table[0]:0}")));
        Expect(measured.Where(m => m.Tier >= 180).All(m => Math.Abs(m.Is.Health / m.Table[1] - 1) < 0.2), "Werte: Leben ebenso, " + string.Join(", ", measured.Select(m => $"{m.Tier}: {m.Is.Health:0}/{m.Table[1]:0}")));
        Expect(measured.All(m => Math.Abs(m.Is.Health / Stats.Fitting(Levels.Last, m.Tier) - 1) < 0.05), "Werte: die Dungeons rechnen mit demselben Leben");

        const int Fighter = 0, Tank = 1; // the two ways of fighting of class 1
        Stats bare = With(1, Fighter), thick = With(1, Tank);
        Expect(Combat.WayOf(1, Fighter) is { Main: "prop_num_add_agi", Kind: 1 } && Combat.WayOf(1, Tank) is { Main: "prop_num_add_str", Kind: 3 } && Combat.WayOf(3, 1).Kind == 4, "Werte: jede Kampfart hat ihr eigenes Hauptattribut");
        var both = Of("prop_num_multi_11", 100); // critical hits for those who deal damage, health for tanks
        Expect(With(1, Fighter, both) is var sharp && sharp.Critical > bare.Critical && sharp.Health == bare.Health && With(1, Tank, both) is var tough && tough.Critical == thick.Critical && tough.Health - thick.Health > 800 * 1.3,
            "Werte: derselbe Wert hilft jeder Kampfart anders");
        Expect(With(1, Fighter, Of("prop_num_enchant_main", 10)).Attack > bare.Attack && With(1, Fighter, Of("prop_num_add_main_2", 10)).Attack == With(1, Fighter, Of("prop_num_add_agi", 10)).Attack
            && With(1, Fighter, Of("prop_num_add_str", 10)).Attack == bare.Attack, "Werte: das Hauptattribut zählt, auch aus Schriften");
        Expect(With(3, 1, Of("prop_num_add_heal_value", 100)) is var healer && healer.Healing - With(3, 1).Healing is > 450 and < 700 && healer.Attack == With(3, 1).Attack, "Werte: Heilung zählt nur für die Heilung");
        Expect(With(1, Fighter, Of("prop_num_add_vit", 10)).Health - bare.Health == 200, "Werte: ein Punkt Ausdauer ist 20 Leben");

        // Only up to a level
        Stats low = Dressed(1, 0, 50), high = Dressed(1, 0, 285), cut = Dressed(1, 0, 285, 50);
        Expect(high.Health > 5 * low.Health && Math.Abs(cut.Health / low.Health - 1) < 0.05 && Math.Abs(cut.Attack / low.Attack - 1) < 0.15 && Dressed(1, 0, 50, 285).Health is var same && Math.Abs(same / low.Health - 1) < 0.05
            && cut.Shown(331) == 50 && cut.Shown(296) == 285, $"Werte: Ausrüstung zählt höchstens so viel, wie dort gilt ({high.Health:0} auf {cut.Health:0}, {low.Health:0})");
        var story = Dungeons.All.First(d => d.Value.Modes.Any(m => m.Value.Name == Dungeons.Story) && d.Value.Modes.Any(m => m.Value.Name == Dungeons.Hard));
        int easy = story.Value.Modes.First(m => m.Value.Name == Dungeons.Story).Key, hard = story.Value.Modes.First(m => m.Value.Name == Dungeons.Hard).Key;
        bool free = Dungeons.MostGear(story.Key, hard) == 0 && Dungeons.MostGear(story.Key, easy) > 0 && Dungeons.MostGear(3, 0) == 0;
        bool fitted = Config.Now.Dungeons.FitEquipment;
        Rule(r => r with { Dungeons = r.Dungeons with { FitEquipment = true } });
        Expect(free && Dungeons.MostGear(story.Key, hard) == Dungeons.GearFor(story.Key, hard) && Dungeons.GearFor(story.Key, hard) > Dungeons.GearFor(story.Key, easy),
            $"Werte: in Story zählt sie immer nur bis {Dungeons.GearFor(story.Key, easy)}, sonst nach der Einstellung ({Dungeons.GearFor(story.Key, hard)})");
        Rule(r => r with { Dungeons = r.Dungeons with { FitEquipment = fitted } });
    }
}
