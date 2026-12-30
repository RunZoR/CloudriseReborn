using Table = System.Collections.Generic.Dictionary<object, object?>;

namespace CloudriseReborn;

static partial class Content
{
    /// <summary>The titles of the client and what gives them. Those of achievements that need more than one quest wait for the achievements.</summary>
    static void WriteTitles(Source from)
    {
        var t = from.Tables;
        var all = new SortedDictionary<int, Titles.Title>();
        foreach (var row in t["title"].Values.OfType<Table>())
            if (Str(row, "name") is { Length: > 0 } name && Int(row, "location") is >= 1 and <= Titles.Places and var place)
                all[Int(row, "ID")] = new(name, place, Math.Max(0, (long)Num(row, "exist_time")), Int(row, "gender_restriction"), Ints(Sub(row, "camp")));
        var items = new SortedDictionary<int, int>();
        foreach (var i in t["items"].Values.OfType<Table>())
            if (TitleOf(t, i) is not 0 and var title) items[Int(i, "tid")] = title;
        var quests = new SortedDictionary<int, int>();
        foreach (var a in t["achieve_list"].Values.OfType<Table>())
            if (Int(a, "finish_quest_tid") is > 0 and var quest && all.ContainsKey(Int(a, "reward_title"))) quests[quest] = Int(a, "reward_title");
        Program.Log($"{all.Count} titles, {items.Count} items and {quests.Count} quests give one");
        Write("titles.json", new Titles.File(all, items, quests), true);
    }

    /// <summary>The title an item gives, 0 if there is none or the client has no name for it.</summary>
    static int TitleOf(Dictionary<string, Table> t, Table item) =>
        int.TryParse(Str(Sub(item, "effects"), "Effect_title"), out int title) && Sub(t["title"], (long)title) is { } row && Str(row, "name") != "" ? title : 0;
}
