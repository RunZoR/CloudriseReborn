using System.Globalization;
using System.Text.Json;

namespace CloudriseReborn;

using Table = Dictionary<object, object?>;

/// <summary>The events of the open world, see <see cref="HeroicEvents"/>.</summary>
static partial class Content
{
    /// <summary>One event: its number in the client, how it is played, the part of the map it is on if its text names none (0: the text does, -1: where its figures live, below that: where the enemy of that number lives), and what to do there.</summary>
    sealed record Plan(int Id, int Kind, int Area, params (int Num, int[] Tids)[] Goals);

    const int Hunt = HeroicEvents.Hunt, Elite = HeroicEvents.Elite, Chief = HeroicEvents.Chief, Gather = HeroicEvents.Gather;

    /// <summary>
    /// The client knows number, name, text, map and condition of an event, and has the figures made for it. Which figures belong to which event is told by their names, how many are
    /// needed is our own estimate. Left out is what needs something the server does not have, what has no figure one could see, and the events of map 32, whose floor nobody can read.
    /// </summary>
    static readonly Plan[] EventPlans =
    [
        new(231, Hunt, 0, (8, [6045])), new(232, Hunt, 0, (8, [6046])), new(233, Elite, 0, (2, [6048])), new(234, Hunt, 0, (8, [6043])), new(235, Chief, 0, (1, [530])),
        new(236, Hunt, 393807, (8, [6042])), new(237, Hunt, 0, (8, [6062])), new(238, Hunt, 0, (8, [6063])), new(240, Hunt, 0, (8, [802])), new(241, Hunt, 0, (8, [838])),
        new(242, Hunt, 0, (8, [826])), new(243, Hunt, 0, (8, [814, 819])), new(245, Elite, 393807, (3, [1451])), new(264, Hunt, 0, (8, [3018, 3019])), new(265, Hunt, 0, (8, [3020])),
        new(266, Elite, 0, (2, [3022])), new(270, Hunt, 393217, (8, [3023])),
        new(271, Hunt, 0, (8, [3061, 3099])), new(272, Hunt, 0, (8, [3093, 3094, 3095, 3096])), new(273, Hunt, 0, (8, [3092, 3108])), new(274, Elite, 0, (2, [3097, 3100])), new(275, Elite, 0, (1, [3105])),
        new(277, Hunt, 0, (8, [1463, 3120])), new(278, Chief, 0, (1, [3134])), new(279, Hunt, 0, (8, [1470])),
        new(508, Hunt, -1627, (8, [1627, 1636])), new(509, Hunt, -1708, (8, [1708])), new(510, Hunt, -1704, (8, [1704])), new(511, Hunt, -1725, (8, [1725, 43])), new(512, Hunt, -1627, (8, [1654])),
        new(513, Hunt, -1705, (8, [1705])), new(514, Chief, -1627, (1, [23842]), (4, [1618])), new(516, Gather, -1627, (6, [23833])),
        new(348, Hunt, 983043, (8, [40347])), new(354, Hunt, 0, (8, [40454])), new(358, Elite, -1, (1, [40482]), (5, [40483])),
        new(520, Hunt, -1, (8, [2340])), new(521, Hunt, 0, (8, [2347, 2352, 2354])), new(522, Hunt, 0, (8, [2372, 2373])), new(523, Hunt, 0, (8, [2362, 2363, 2374])), new(524, Chief, 0, (1, [23813])),
        new(526, Hunt, 1245192, (8, [23815])), new(527, Chief, 1245192, (1, [23816])),
        new(249, Gather, 0, (5, [807])), new(250, Gather, 0, (6, [737])), new(251, Hunt, 0, (8, [1105, 1106, 1107])), new(254, Chief, 0, (1, [19036])), new(255, Hunt, 0, (8, [1085, 1086, 1087])),
        new(257, Chief, 0, (1, [19040])), new(258, Hunt, 0, (8, [1108, 1109])), new(260, Hunt, 0, (8, [1101, 1102, 1103, 1104])),
        new(223, Hunt, 0, (8, [14061])), new(224, Elite, -1, (1, [6526]), (5, [14062])), new(225, Hunt, 165543941, (8, [6531, 6532])), new(227, Hunt, 165543945, (8, [14065, 14066])),
        new(228, Hunt, 0, (6, [6563, 6564, 6565, 6567, 6568]), (1, [6566])), new(229, Hunt, 0, (8, [6572, 6573, 6574])), new(230, Hunt, 0, (8, [6580])),
    ];

    static void WriteEvents(Source from) => Write("events.json", EventContent(from), true);

    /// <summary>
    /// Name, text, map and condition come from the client's table areaquest. It has no places: the text of most events names a part of the map, the others get one in <see cref="EventPlans"/>.
    /// Several on the same part stand apart from each other. All places and how far an event reaches are our own estimate.
    /// </summary>
    static HeroicEvents.File EventContent(Source from)
    {
        var t = from.Tables;
        using var quests = JsonDocument.Parse(Bytes("quests.json")!);
        var enemies = quests.RootElement.GetProperty("enemies");
        JsonElement? EnemyOf(int map, int tid) => enemies.TryGetProperty(map.ToString(CultureInfo.InvariantCulture), out var here) && here.TryGetProperty(tid.ToString(CultureInfo.InvariantCulture), out var e) ? e : null;
        // The level most enemies of the map have, those of the bounties are far above
        int Usual(int map) => enemies.TryGetProperty(map.ToString(CultureInfo.InvariantCulture), out var here)
            ? here.EnumerateObject().Select(e => e.Value.GetProperty("level").GetInt32()).GroupBy(l => l).OrderBy(g => g.Key == Levels.Last).ThenByDescending(g => g.Count()).Select(g => g.Key).FirstOrDefault(Levels.First) : Levels.First;
        float[]? Middle(int area) => Sub(t["areas"], (long)area) is { } a && Str(a, "centerPoint").Split('#') is [var x, var y, ..]
            && float.TryParse(x, CultureInfo.InvariantCulture, out float ax) && float.TryParse(y, CultureInfo.InvariantCulture, out float ay) ? from.GroundOf(Int(a, "map_id"))?.At(ax, ay) : null;
        static double Way(float[] a, float[] b) => Math.Sqrt((a[0] - b[0]) * (a[0] - b[0]) + (a[1] - b[1]) * (a[1] - b[1]));

        var all = new List<HeroicEvents.Event>();
        var figures = new SortedDictionary<int, HeroicEvents.Figure>();
        foreach (var plan in EventPlans)
        {
            if (Sub(t["areaquest"], (long)plan.Id) is not { } row || Str(row, "Name") == "") { Program.Log($"Event {plan.Id} is not in this client"); continue; }
            int map = Int(row, "SceneID") >> 4;
            if (plan.Goals.SelectMany(g => g.Tids).FirstOrDefault(tid => Sub(t["new_npcs"], (long)tid) is null) is not 0 and var missing) { Program.Log($"Event {plan.Id}: figure {missing} is unknown"); continue; }
            int first = plan.Goals[0].Tids[0];
            var start = from.StationOf(map);
            var lives = EnemyOf(map, plan.Area < -1 ? -plan.Area : first) is { } e ? e.GetProperty("place").EnumerateArray().Select(v => v.GetSingle()).ToArray() : null;
            var hint = plan.Area > 0 ? Middle(plan.Area) : plan.Area == 0 ? NamedArea(t, map, Str(row, "Description"), from.GroundOf) : null;
            hint ??= lives;
            var ground = from.GroundOf(map);
            if (ground is null && lives is not null && Plaza(map, lives) is { Length: > 0 } plaza)
            {
                Add(plan, row, map, [plaza.Average(s => s[0]), plaza.Average(s => s[1]), plaza[0][2]], plaza, LevelOf(map, first));
                continue;
            }
            if (ground is null || hint is null) { Program.Log($"No place for event {plan.Id} on map {map}"); continue; }

            // A part of the map can be far larger than an event. Those that share one lie beside each other, as far as there is room.
            var taken = all.Where(o => o.Map == map).Select(o => o.Place).ToArray();
            int needed = Math.Min(HeroicEvents.Most, plan.Goals.Sum(g => g.Num)) + 2;
            float[]? place = null;
            float[][] spots = [];
            foreach (double apart in new[] { 2.2 * HeroicEvents.Reach, 1.2 * HeroicEvents.Reach, 0 })
            {
                foreach (var at in ground.Around(hint, 9000).Select(s => s.At).Where((_, i) => i % 7 == 0))
                {
                    if (taken.Any(o => Way(o, at) < apart) || start is not null && (Way(start, at) < HeroicEvents.Reach + 500 || ground.Joins(start, at) == false)) continue;
                    if ((spots = Spread(ground, at)).Length < needed) continue;
                    place = at;
                    break;
                }
                if (place is not null) break;
            }
            if (place is null) { Program.Log($"No room for event {plan.Id} on map {map}"); continue; }
            Add(plan, row, map, place, spots, LevelOf(map, first));
        }
        Program.Log($"{all.Count} of {EventPlans.Length} events on {all.Select(e => e.Map).Distinct().Count()} maps");
        return new([.. all], figures);

        int LevelOf(int map, int tid) => EnemyOf(map, tid)?.GetProperty("level").GetInt32() is { } known and not Levels.Last ? known : Usual(map);

        void Add(Plan plan, Table row, int map, float[] place, float[][] spots, int level)
        {
            from.Lives(map, place); // the floor around it is exported
            foreach (int tid in plan.Goals.SelectMany(g => g.Tids))
                if (!figures.ContainsKey(tid) && Sub(t["new_npcs"], (long)tid) is { } npc)
                    figures[tid] = new(Int(npc, "prop_npc_rank"), LookOf(npc).ToDictionary(f => f.Key, f => JsonSerializer.SerializeToElement(f.Value)));
            all.Add(new(plan.Id, map, Str(row, "Name"), Str(row, "Description"), Ints(Sub(row, "LimitPreMainIDs")), Int(row, "LimitPreMainOp") == 1, plan.Kind, level, place, spots,
                [.. plan.Goals.Select(g => new HeroicEvents.Goal(g.Num, g.Tids))]));
        }

        // The floor of map 13 cannot be read. Enemies the client puts on the same height near each other stand on a flat place, and so does whoever stands between them.
        float[][] Plaza(int map, float[] at)
        {
            if (!enemies.TryGetProperty(map.ToString(CultureInfo.InvariantCulture), out var here)) return [];
            var homes = here.EnumerateObject().Select(e => e.Value.GetProperty("place").EnumerateArray().Select(v => v.GetSingle()).ToArray()).Where(p => Way(p, at) < 0.8 * HeroicEvents.Reach && Math.Abs(p[2] - at[2]) < 20).ToArray();
            var free = homes.SelectMany(a => homes.Where(b => b != a).SelectMany(b => new[] { 0.5f, 0.25f }.Select(f => (float[])[a[0] + (b[0] - a[0]) * f, a[1] + (b[1] - a[1]) * f, Math.Max(a[2], b[2])])));
            var spots = new List<float[]>();
            foreach (var p in homes.Concat(free)) if (spots.All(o => Way(o, p) >= 200)) spots.Add([p[0], p[1], p[2]]);
            return [.. spots.Take(24)];
        }

        // Where its figures stand: within the circle, on the same floor and not on top of each other
        static float[][] Spread(Ground ground, float[] at)
        {
            var spots = new List<float[]>();
            foreach (var (s, _) in ground.Around(at, 1.5 * HeroicEvents.Reach))
                if (Way(s, at) < 0.8 * HeroicEvents.Reach && Math.Abs(s[2] - at[2]) < 500 && spots.All(o => Way(o, s) >= 350)) spots.Add(s);
            return [.. spots.Take(24)];
        }
    }
}
