namespace CloudriseReborn;

using Table = Dictionary<object, object?>;

/// <summary>
/// The ordinary enemies of the dungeons. No table says where they stood. But the client numbers its characters dungeon by dungeon, so the hostile ones
/// right next to a boss belong to it, and many carry the dungeon's name as a title. That is a conclusion of ours, and where the groups stand is our own choice.
/// </summary>
static partial class Content
{
    const int Hostile = 15, Neighbours = 15; // new_npcs: prop_npc_org of enemies; how far the numbers may be apart
    // Numbers in between that are no fighters: things, parts of a boss's fight and what the developers tested with.
    static readonly string[] ThingModels = ["nil", "stone", "light", "gear", "column", "lantern", "ball", "furniture", "adorable"];
    static readonly string[] OddNames = ["测试", "表演", "占坑", "分身", "召唤", "之眼", "幻影", "回血", "触手", "飞车", "比武", "濒死", "毫无防备", "_", "【", "("];

    /// <summary>The ordinary enemies of every dungeon, the closest numbers first.</summary>
    static Dictionary<int, int[]> OrdinaryContent(Source from)
    {
        var npcs = from.Tables["new_npcs"];
        var bosses = from.Tables["catalog_boss_list"].Values.OfType<Table>().Where(r => r.GetValueOrDefault("isBoss") is not true)
            .SelectMany(r => Ints(Sub(r, "npcID")).Where(n => n > 0).Select(n => (Tid: n, Map: Int(r, "sceneID")))).Distinct().ToLookup(b => b.Tid, b => b.Map);
        var names = from.Tables["dungeons"].Values.OfType<Table>().GroupBy(d => Str(d, "name")).ToDictionary(g => g.Key, g => g.Select(d => Int(d, "ID")).ToHashSet());
        var found = new Dictionary<int, List<(int Tid, int Off)>>();
        foreach (var n in npcs.Values.OfType<Table>())
        {
            int tid = Int(n, "ID");
            string model = Str(n, "prop_base_model_id"), name = Str(n, "prop_base_name"), title = Str(n, "prop_npc_title");
            name = name.StartsWith("L(\"") ? name[3..^2] : name;
            if (Int(n, "prop_npc_org") != Hostile || bosses.Contains(tid) || Str(n, "prop_npc_intensity") is not ("普通" or "杂兵" or "精英" or "大精英") || Int(n, "prop_npc_rank") < 1
                || Int(n, "prop_npc_type") != 0 || Int(n, "prop_npc_progress") != 0 || Int(n, "prop_npc_selectable") != 1 || Int(n, "prop_npc_hover") != 1 || Int(n, "prop_base_out_of_combat") != 0
                || name == "" || model == "" || ThingModels.Any(model.StartsWith) || model.Contains("building") || OddNames.Any(name.Contains)) continue;
            int off = Enumerable.Range(1, Neighbours).FirstOrDefault(i => bosses.Contains(tid - i) || bosses.Contains(tid + i));
            if (off == 0) continue;
            foreach (int map in bosses[tid - off].Concat(bosses[tid + off]).Distinct())
                if (!names.TryGetValue(title, out var other) || other.Contains(map))
                    (found.TryGetValue(map, out var list) ? list : found[map] = []).Add((tid, off));
        }
        var all = found.ToDictionary(f => f.Key, f => f.Value.OrderBy(k => k.Off).ThenBy(k => k.Tid).Select(k => k.Tid).ToArray());
        // In Yemo City the numbers next to the bosses belong to others, pirates and terracotta warriors
        foreach (var (map, route) in Routes) all[map] = [.. route.Kinds.SelectMany(k => k).Distinct().Where(k => Sub(npcs, (long)k) is not null)];
        return all;
    }

    /// <summary>
    /// Where groups of enemies can stand around the place players arrive at: up to six, each with five spots, all within a walk of 80 meters.
    /// The ones players come to first are the first.
    /// </summary>
    static float[][][] PackContent(Ground? ground, float[] arrive, IReadOnlyCollection<float[]> keepOff)
    {
        const double Nearest = 1200, Farthest = 8000, OffBosses = 1800, Apart = 1800, Within = 450;
        const int Most = 6, Members = 5;
        static double Way(float[] a, float[] b) => Math.Sqrt((a[0] - b[0]) * (a[0] - b[0]) + (a[1] - b[1]) * (a[1] - b[1]) + (a[2] - b[2]) * (a[2] - b[2]));
        var walk = ground?.Around(arrive, Farthest) ?? [];
        var packs = new List<float[][]>();
        foreach (var (middle, far) in walk)
        {
            if (packs.Count == Most) break;
            if (far < Nearest || Way(middle, arrive) < Nearest || keepOff.Any(k => Way(k, middle) < OffBosses) || packs.Any(p => Way(p[0], middle) < Apart)) continue;
            var spots = new List<float[]> { middle };
            foreach (var (spot, _) in walk.Where(w => Way(w.At, middle) < Within).OrderBy(w => Way(w.At, middle)))
                if (spots.Count < Members && spots.All(s => Way(s, spot) >= 150)) spots.Add(spot);
            // Everybody looks where the players come from.
            if (spots.Count >= 3) packs.Add([.. spots.Select(s => new[] { s[0], s[1], s[2], (float)((Math.Atan2(arrive[1] - s[1], arrive[0] - s[0]) * 180 / Math.PI + 360) % 360) })]);
        }
        return [.. packs];
    }
}
