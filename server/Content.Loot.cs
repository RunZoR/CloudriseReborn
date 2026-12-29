namespace CloudriseReborn;

using Table = Dictionary<object, object?>;
using LootLists = SortedDictionary<(int Map, int Npc), SortedDictionary<int, SortedSet<int>>>;

/// <summary>Whose loot the lists of the dungeons are.</summary>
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

    /// <summary>
    /// The items name what drops them as map, difficulty and number. In most dungeons that number is no enemy but the reward chest of one boss on one difficulty, and
    /// the client's book of bosses says which of them belong to whom. Its page about a dungeon as a whole names what there is at the end, kept here under number 0.
    /// The most difficult form of some large bosses has a map of its own without any list. It gets what the items name for that boss and difficulty elsewhere.
    /// </summary>
    /// <returns>The lists by map and enemy, and the bosses that share a page: they fight together.</returns>
    internal static (LootLists Lists, SortedDictionary<int, List<int[]>> Together) BossLoot(Table book, LootLists listed)
    {
        var lists = new LootLists();
        var together = new SortedDictionary<int, List<int[]>>();
        var borrowed = new HashSet<(int, int)>(); // numbers that are chests and no enemies
        foreach (var page in book.Values.OfType<Table>().OrderBy(r => Int(r, "ID")))
        {
            int map = Int(page, "sceneID");
            int[] bosses = page.GetValueOrDefault("isBoss") is true ? [0] : [.. Ints(Sub(page, "npcID")).Where(n => n != 0).Distinct()];
            int[] numbers = [.. Ints(Sub(page, "drop")).Where(n => n != 0).Distinct()];
            var mine = new SortedDictionary<int, SortedSet<int>>();
            foreach (int number in numbers)
                foreach (var (difficulty, items) in listed.GetValueOrDefault((map, number)) ?? []) mine[difficulty] = items;
            if (mine.Count == 0)
                foreach (int difficulty in Ints(Sub(page, "difficulty")))
                    if (listed.Where(l => numbers.Contains(l.Key.Npc)).Select(l => l.Value.GetValueOrDefault(difficulty)).FirstOrDefault(l => l is not null) is { } elsewhere) mine[difficulty] = elsewhere;
            foreach (int number in numbers.Except(bosses)) borrowed.Add((map, number));
            if (bosses.Length > 1 && !(together.GetValueOrDefault(map) ?? []).Any(g => g.Intersect(bosses).Any())) (together.TryGetValue(map, out var groups) ? groups : together[map] = []).Add(bosses);
            if (mine.Count == 0) continue;
            foreach (int boss in bosses)
            {
                if (!lists.TryGetValue((map, boss), out var known)) lists[(map, boss)] = known = [];
                foreach (var (difficulty, items) in mine) known.TryAdd(difficulty, items); // some bosses have a page for each difficulty
            }
        }
        foreach (var (who, own) in listed)
            if (!borrowed.Contains(who)) lists.TryAdd(who, own);
        return (lists, together);
    }
}
