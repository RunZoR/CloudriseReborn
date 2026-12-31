namespace CloudriseReborn;

using Table = Dictionary<object, object?>;

static partial class Content
{
    static void WriteFriendship(Dictionary<string, Table> t, SortedDictionary<int, Quests.Quest> quests)
    {
        static int Item(string key) => key.Split(';')[0].Split('_') is [var g, var n] && int.TryParse(g, out int group) && int.TryParse(n, out int number) ? group << 24 | number : 0;
        var levels = t["npcfav_lv"].Values.OfType<Table>().OrderBy(x => Int(x, "favor_lv")).Select(x => Int(x, "favor_val")).ToArray();
        var gifts = new SortedDictionary<int, int>();
        foreach (var item in t["items"].Values.OfType<Table>())
            if (int.TryParse(Str(Sub(item, "effects"), "Effect_fav_value"), out int points) && points > 0) gifts[Int(item, "tid")] = points;
        var masters = new SortedDictionary<int, Friendship.Master>();
        foreach (var row in t["npcfav_templ"].Values.OfType<Table>())
        {
            int id = Int(row, "npc_id");
            var rewards = Sub(t["npclvup_reward"], (long)id)!.Values.OfType<Table>().OrderBy(x => Int(x, "Npc_Level"))
                .Select(x => new Friendship.Reward(Int(x, "Npc_Level"), Int(x, "img"), Item(Str(x, "item")))).ToArray();
            masters[id] = new([.. Sub(row, "favorite_item")!.Values.OfType<string>().Select(Item).Where(gifts.ContainsKey).Order()], rewards);
        }
        var stories = OpenBiographies(t);
        var needs = new SortedDictionary<int, Friendship.Need[]>();
        foreach (var (id, b) in stories)
        {
            var pairs = Ints(Sub(b, "LimitFavoriteIDs")).Zip(Ints(Sub(b, "LimitFavoriteLevels")), (npc, level) => new Friendship.Need(npc, level)).ToArray();
            if (pairs.Length > 0) needs[id] = pairs;
        }
        // The reward table names its source without a numeric key. Alternative quests with the same name count only once.
        var byQuest = quests.ToLookup(x => Unwrapped(x.Value.Name), x => x.Key);
        var byStory = stories.ToLookup(x => Unwrapped(Str(x.Value, "Title")), x => x.Key);
        var gains = new List<Friendship.Gain>();
        foreach (var r in t["favor_reward"].Values.OfType<Table>())
        {
            string kind = Unwrapped(Str(r, "source1")), name = Unwrapped(Str(r, "source2"));
            if (kind is not ("任务" or "列传") || name.Length == 0) continue;
            int[] ids = [.. (kind == "任务" ? byQuest : byStory)[name]];
            if (ids.Length > 0) gains.Add(new(Int(r, "reward_id"), Int(r, "npc_id"), Int(r, "favor_val"), kind == "列传", ids));
        }
        Write("friendship.json", new Friendship.Book(levels, masters, gifts, [.. gains.OrderBy(x => x.Id)], needs), true);
        Program.Log($"Friendship: {masters.Count} masters, {gifts.Count} gifts, {gains.Count} story rewards, {needs.Count} biography requirements");
    }
}
