namespace CloudriseReborn;

using Table = Dictionary<object, object?>;
using LootLists = SortedDictionary<(int Map, int Npc), SortedDictionary<int, SortedSet<int>>>;

/// <summary>Which items an enemy, a boss or a reward chest can hold.</summary>
static partial class Content
{
    /// <summary>What the client's table of sources lists for each enemy of a map: "1009*4:npc_id={1390,2677}" is map, difficulty and enemies. Only items there are.</summary>
    internal static LootLists LootLines(Table sources, Table items)
    {
        var listed = new LootLists();
        foreach (var s in sources.Values.OfType<Table>())
            if (Int(s, "ID") is var tid && Sub(items, (long)tid) is not null)
                foreach (System.Text.RegularExpressions.Match m in System.Text.RegularExpressions.Regex.Matches(Str(s, "scene_source"), @"(\d+)\*(\d+):npc_id=\{([\d,]+)\}"))
                    foreach (int npc in m.Groups[3].Value.Split(',').Select(x => int.TryParse(x, out int n) ? n : 0).Where(n => n != 0))
                    {
                        var key = (int.Parse(m.Groups[1].Value), npc);
                        if (!listed.TryGetValue(key, out var difficulties)) listed[key] = difficulties = [];
                        int difficulty = int.Parse(m.Groups[2].Value);
                        if (!difficulties.TryGetValue(difficulty, out var list)) difficulties[difficulty] = list = [];
                        list.Add(tid);
                    }
        return listed;
    }
}
