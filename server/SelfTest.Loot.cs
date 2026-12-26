namespace CloudriseReborn;

/// <summary>What enemies leave. The steps that play a fight are in SelfTest.Teams.cs.</summary>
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

        var bag = Bag.From(null, 1);
        int stack = Items.Of(Potion)!.Stack;
        Expect(bag.Loot(Potion, 1) == true, "Beute liegt in der Tasche");
        Expect(bag.Loot(Potion, stack * 30) == false && bag.Waiting == 1, "was keinen Platz hat, wartet");
        for (int i = 1; i < Bag.MostWaiting; i++) bag.Loot(Potion, stack);
        Expect(bag.Waiting == Bag.MostWaiting && bag.Loot(Potion, 1) is null && bag.Waiting == Bag.MostWaiting, "die Warteschlange hat eine Grenze");
    }
}
