namespace CloudriseReborn;

/// <summary>Reputation with the factions. Runs with the biographies, which give some.</summary>
static partial class SelfTest
{
    static void ReputationRules()
    {
        Expect(Reputations.Levels.Count == 12 && Reputations.Factions[26] is { Start: 51000, Vocations: 0, Open: true } && Reputations.Levels[3].Shown == 1, "Reputation: factions and levels come from the client");
        for (int vocation = 0; vocation < 10; vocation++)
            Expect(Reputations.Factions.Values.Count(f => f.Vocations != 0 && f.IsFor(vocation)) == 1, $"Reputation: class {vocation} has one faction of its own");
        Expect(Reputations.Rules.All(r => r.Grades.Length > 0 && Dungeons.All.Values.Any(d => (r.Raid is null || r.Raid == d.Raid) && (r.Names.Length == 0 || r.Names.Any(d.Name.Contains)))), "Reputation: every rule finds a dungeon");
        Expect(Dungeons.All.All(d => d.Value.Modes.Values.Any(m => m.Grade > 0)), "Reputation: every dungeon has a difficulty with a name");

        // 1028 belongs to faction 52. All small dungeons count for 26 up to a level, and for the class.
        var heroic = Reputations.OfBoss(1028, 3, 1).ToDictionary(g => g.Faction);
        Expect(heroic.Count == 3 && heroic[52] is (_, 30, 0) && heroic[26] is (_, 30, 8) && heroic[32] is (_, 30, 9), "Reputation: the bosses of a hard dungeon count for the place, the alliance and the class");
        Expect(!Reputations.OfBoss(1028, 1, 1).Any() && !Reputations.OfBoss(1028, 99, 1).Any() && !Reputations.OfBoss(5, 1, 1).Any(), "Reputation: story runs give none");
        Expect(Reputations.OfBoss(1050, 5, 0).Any(g => g is (63, 40, 0)) && Reputations.OfBoss(1049, 2, 0).Any(g => g is (63, 20, 5)), "Reputation: raids give more, and easier runs stop at a level");

        var s = new Reputations.State(1);
        Expect(s.LevelOf(26) == 3 && s.Add(26, 599) == 599 && s.LevelOf(26) == 3 && s.Add(26, 1) == 1 && s.LevelOf(26) == 4 && s.Meets(new(26, 4)) && !s.Meets(new(26, 5)), "Reputation: 600 points are the first level");
        Expect(s.Add(26, 10, 4) == 0 && s.Add(26, 10, 5) == 10 && s.Add(26, -5000) == -610 && s.Add(26, 1_000_000) == 62800 - 51000 && s.Add(26, 1) == 0 && s.Add(999, 5) == 0, "Reputation: it stops at the level of the source, at the start and at the top");

        // Every class gets the points of the main story, also from before there was any reputation, and only once
        for (int vocation = 0; vocation < 10; vocation++)
        {
            var story = new Quests.State(vocation);
            story.Done.UnionWith(Quests.All.Where(q => (q.Value.Vocations & 1 << vocation) != 0).Select(q => q.Key));
            int paid = story.Standing.Settle(story).Count;
            Expect(paid >= 12 && story.Standing.Settle(story).Count == 0 && Quests.State.From(story.Save(), vocation) is var again && again.Standing.Settle(again).Count == 0 && again.Standing.PointsOf(48) == story.Standing.PointsOf(48),
                $"Reputation: class {vocation} gets {paid} rewards of the story once");
        }

        var (id, recipe) = Crafting.Recipes.First(r => r.Value is { Reputation.Length: > 0, Trainers.Length: > 0 });
        var bag = Bag.From(null, 1);
        bag.SetLevel(Levels.Last);
        bag.Pay(recipe.StudyMoney);
        foreach (var n in recipe.StudyItems) bag.Give(n.Id, n.Count);
        var (craft, standing) = (new Crafting.State(), new Reputations.State(1));
        foreach (int first in recipe.After) craft.Learned[first] = (0, 0);
        Expect(!craft.Study(id, bag) && !craft.Study(id, bag, standing), $"Reputation: recipe {id} asks for some");
        standing.Add(recipe.Reputation[0].Faction, Reputations.Levels[recipe.Reputation[0].Level - 1].Points - standing.PointsOf(recipe.Reputation[0].Faction));
        Expect(craft.Study(id, bag, standing), "Reputation: with enough the recipe can be learned");
    }

    static async Task Reputed(Peer a, Connection c, Func<Peer, object?[], Task<List<object?[]>>> ask)
    {
        static object?[][] News(List<object?[]> said) => [.. said.Where(m => Equals(m[0], (long)Reputations.Changed))];
        var given = News(await ask(a, [115, 0, "!reputation 26 600"]));
        Expect(given is [[_, LuaTable t, 600L]] && t["orgid"] is 26L && Equals(t["repute_val"], (long)c.Quests!.Standing.PointsOf(26)), "Reputation: the client hears of new points");
        Expect(News(await ask(a, [115, 0, "!reputation 999 5"])).Length == 0, "Reputation: unknown factions are refused");

        async Task<object?[][]> Beat(long pid)
        {
            c.Beaten.Enqueue((pid, 1028, 3, Dungeons.All[1028].Stops[0].Bosses[0].Tid));
            return News(await ask(a, [97, new LuaTable().Set("x", c.Place.X).Set("y", c.Place.Y).Set("z", c.Place.Z)]));
        }
        long pid = (long)c.Selected!["pid"]!;
        Expect((await Beat(pid + 1)).Length == 0, "Reputation: the boss of another character does not count");
        Expect((await Beat(pid)).Length == 3, "Reputation: a boss of a dungeon counts for three factions");
        Expect((await Beat(pid)).Length == 0, "Reputation: the same boss counts once until the reset");
    }
}
