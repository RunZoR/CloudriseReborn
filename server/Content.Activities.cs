using System.Globalization;
using System.Text.RegularExpressions;

namespace CloudriseReborn;

using Table = Dictionary<object, object?>;

/// <summary>The daily and weekly activities of the client's window for practice, those the server has something for.</summary>
static partial class Content
{
    const string BountyQuest = "赤羽金令", MoneyWord = "金币";

    static void WriteActivities(Source from) => Write("activities.json", ActivityContent(from), true);

    /// <summary>
    /// Levels, resets and rewards come from the table daily_practice, whose reward is a text. The quests of an activity were sent by the original server:
    /// those of the bounties are told apart by their number of targets and their level, the others by their name.
    /// </summary>
    static Activities.Activity[] ActivityContent(Source from)
    {
        var t = from.Tables;
        var items = new Dictionary<string, int>();
        foreach (var (id, item) in t["items"].Where(i => i.Key is long && i.Value is Table).Select(i => ((int)(long)i.Key, (Table)i.Value!)).OrderBy(i => i.Item1))
            foreach (string name in item.Values.OfType<string>().Where(v => v.StartsWith("L(\"", StringComparison.Ordinal)).Select(Unwrapped)) items.TryAdd(name, id);

        Activities.Quest? QuestOf(int id, Activities.Goal[] goals) => Sub(t["quest_name"], (long)id) is { } q
            ? new(id, Str(q, "name"), Str(q, "description"), Int(Sub(t["quest_level"], (long)id), "LimitLvMin"), goals) : null;
        var bosses = Load<WorldBosses.File>("bosses.json").Bounties;
        var bounties = new List<Activities.Quest>();
        foreach (var q in t["quest_name"].Values.OfType<Table>().Where(q => Unwrapped(Str(q, "name")).StartsWith(BountyQuest, StringComparison.Ordinal)).OrderBy(q => Int(q, "ID")))
        {
            int id = Int(q, "ID");
            if (Sub(t["quest_target"], (long)id) is not { } target) continue;
            var goals = new List<Activities.Goal>();
            for (int i = 1; i <= 4; i++)
                if (Ints(Sub(target, "TargetMonsterIDs" + i)).FirstOrDefault() is > 0 and var tid) goals.Add(new(Int(target, "TargetMonsterTraceScene" + i) >> 4, tid));
            // Only where a player can travel to, and whose enemies stand there. Those that were switched off have level 999.
            if (goals.Count > 0 && goals.All(g => from.StationOf(g.Map) is not null && bosses.Any(b => b.Map == g.Map && b.Tid == g.Tid)) && QuestOf(id, [.. goals]) is { } bounty && bounty.Level <= Levels.Last) bounties.Add(bounty);
        }

        var all = new List<Activities.Activity>();
        void Add(string key, string kind, int scheme, IEnumerable<Activities.Quest?> quests, long pays = 0, params Activities.Gift[] gives)
        {
            if (Sub(t["daily_practice"], key) is not { } a) return;
            long money = pays;
            List<Activities.Gift> gifts = [.. gives];
            if (kind != Activities.Described) foreach (Match m in Regex.Matches(Unwrapped(Str(a, "reward_total_des")), @"([^\s*（]+)\*([\d.]+)"))
            {
                double number = double.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture);
                if (m.Groups[1].Value == MoneyWord) money = (long)Math.Round(number * 1000);
                else if (items.TryGetValue(m.Groups[1].Value, out int item)) gifts.Add(new(item, (int)number));
                else Program.Log($"Activity {key}: {m.Groups[1].Value} is unknown");
            }
            int max = Int(a, "LimitMaxLv");
            all.Add(new(scheme, key, kind, Int(a, "LimitMinLv"), max == 0 ? Levels.Last : max, Int(a, "dwRefreshType"), money, [.. gifts], [.. quests.OfType<Activities.Quest>()]));
        }
        const int Grown = 74; // from here on the activities have their usual form, before that the one for the journey (历程)
        Add("dungeon_daily", Activities.Dungeon, 101, [QuestOf(6653, [])]);
        Add("dungeon_daily_licheng", Activities.Dungeon, 444, [QuestOf(6654, [])]);
        Add("qingdeng_week", Activities.Spirit, 546, [QuestOf(5888, [])]);
        Add("qingdeng_licheng", Activities.Spirit, 545, [QuestOf(5889, [])]);
        Add("biography", Activities.Biography, 254, [QuestOf(4700, [])]);
        Add("biography_licheng", Activities.Biography, 446, [QuestOf(4700, [])]);
        Add("chiyujinling", Activities.Bounty, 187, bounties.Where(q => q.Goals.Length > 1 && q.Level >= Grown));
        Add("chiyujinling_licheng", Activities.Bounty, 453, bounties.Where(q => q.Goals.Length > 1 && q.Level < Grown));
        Add("chiyujinling_week", Activities.Bounty, 274, bounties.Where(q => q.Goals.Length == 1 && q.Level >= Grown));
        // The client names no reward for the events of the open world, this one is our own estimate
        Add("buyun_aq", Activities.Event, 445, [QuestOf(6691, [])], 6000, new Activities.Gift(HeroicEvents.Token, 30));
        Add("buyun_aq_licheng", Activities.Event, 544, [QuestOf(6691, [])], 6000, new Activities.Gift(HeroicEvents.Token, 30));
        // The window takes the text of these from the first quest they had. In the arena of Chang'an every class has one of its own, all with the same text.
        foreach (var (key, quest) in new[] { ("arena", 1574), ("battle", 1573), ("bigbrother_daily", 3293), ("bigbrother_weekly", 3476), ("treasure_seekers", 4859),
            ("heartstring_daily", 4858), ("socialmasterquest", 4905), ("console_card", 4921), ("console_card_daily", 4924), ("favorite", 4938) })
            if (Int(Sub(t["daily_practice"], key), "dwQuestTotal") is > 0 and var pool) Add(key, Activities.Described, pool, [QuestOf(quest, [])]);
        return [.. all];
    }
}
