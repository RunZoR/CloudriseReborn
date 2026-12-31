namespace CloudriseReborn;

using Table = Dictionary<object, object?>;

static partial class SelfTest
{
    /// <summary>The dungeon book names skills of a boss, of his helpers and of the ordinary enemies: who gets which, from small tables of our own.</summary>
    static void BookOfADungeon()
    {
        static Table Row(params (object Key, object? Value)[] fields) => fields.ToDictionary(f => f.Key, f => f.Value);
        static Table Numbers(params long[] all) => all.Index().ToDictionary(n => (object)(long)(n.Index + 1), n => (object?)n.Item);
        static Table Npc(string name, long org = 15) => Row(("prop_base_name", $"L(\"{name}\")"), ("prop_npc_org", org));
        static Table Entry(string name, string text, params long[] modes) => Row(("name", $"L(\"{name}\")"), ("desc", $"L(\"{text}\")"), ("difficulty", Numbers(modes)));
        static Table Skill(long id, string name) => Row(("ID", id), ("name", $"L(\"{name}\")"), ("animation", "move"), ("launch_time", 1000L), ("ie_id", Numbers(id)));
        static Table Effect(double ratio, long shape = 2, long kind = 1) => Row(("effect_type", kind), ("IFF", 1L), ("ratio1", ratio), ("range_type", shape), ("range_param1", 400L));
        var t = new Dictionary<string, Table>
        {
            ["npcs"] = Row((100L, Row(("category", "秘境\\甲"))), (101L, Row(("category", "秘境\\甲\\小怪"))), (102L, Row(("category", "野外\\乙"))), (103L, Row(("category", "秘境\\甲"))), (104L, Row(("category", "秘境\\甲"))), (105L, Row(("category", "秘境\\甲")))),
            ["new_npcs"] = Row((100L, Npc("王")), (101L, Npc("蛛")), (102L, Npc("蛛")), (103L, Npc("蛛", 12)), (104L, Npc("后")), (105L, Npc("兽", 16))),
            ["catalog_boss_list"] = Row((1L, Row(("ID", 1L), ("npcID", Numbers(100, 104)), ("skills", Numbers(1, 2, 3, 4, 5, 6, 7))))),
            ["catalog_skill_list"] = Row((1L, Entry("王：重劈", "对当前目标", 2, 3)), (2L, Entry("蛛：利爪", "蛛对当前目标释放的普通攻击。", 2)), (3L, Entry("蛛：毒爆", "蛛死亡时爆炸。", 3)), (4L, Entry("喷毒·蛛", "对随机目标", 2)), (5L, Entry("怒吼", "对所有目标", 2)), (6L, Entry("尖啸·后", "", 3)), (7L, Entry("兽：飞石", "兽对当前目标释放的普攻。", 2))),
            ["skill"] = Row((9001L, Skill(9001, "王：重劈")), (9002L, Skill(9002, "利爪")), (9003L, Skill(9003, "毒爆")), (9004L, Skill(9004, "喷毒")), (9005L, Skill(9005, "怒吼")), (9007L, Skill(9007, "飞石")), (9006L, Skill(9006, "尖啸·后")), (99002L, Skill(99002, "利爪"))),
            ["instant_effect"] = Row((9001L, Effect(3)), (9002L, Effect(2, 1)), (9003L, Effect(1)), (9004L, Effect(5)), (9005L, Effect(1)), (9007L, Effect(1, 1, 3)), (9006L, Effect(1)), (99002L, Effect(1))),
        };
        var usual = new SortedDictionary<int, Combat.Attack[]> { [101] = [new(7, "basic", 0, 900, 250, 1), new(8, "heavy", 0, 900, 250, 2)], [102] = [new(7, "basic", 0, 900, 250, 1)], [103] = [new(7, "basic", 0, 900, 250, 1)] };
        var partings = Content.AddBosses(t, usual, (_, _) => true);
        Expect(usual[101] is [{ Skill: 9002, Kind: "basic", Strength: 0.5, Reach: 300, Modes: null }, { Skill: 9004, Whom: 1, Strength: 0.4, Rest: 16000, Modes: [2] }, { Skill: 8 }], "Book: a helper has its usual attack and its other skill from the book, and keeps one that fits its body");
        Expect(usual[105] is [{ Skill: 9007, Kind: "basic", Reach: 1200 }], "Book: a throw reaches far, also as the usual attack");
        Expect(partings is { Count: 1 } && partings[101] is [{ Skill: 9003, Modes: [3] }] && usual[101].All(a => a.Skill != 9003), "Book: what it does when it falls is no attack");
        Expect(usual[102] is [{ Skill: 7 }] && usual[103] is [{ Skill: 7 }], "Book: neither one of the same name elsewhere nor a friend gets anything");
        Expect(usual[100].Select(a => a.Skill).Order().SequenceEqual([9001, 9005]) && usual[104].Select(a => a.Skill).Order().SequenceEqual([9005, 9006]), "Book: two bosses in one entry, the name before or behind the skill says whose it is");
    }
}
