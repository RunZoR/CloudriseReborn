namespace CloudriseReborn;

using Table = Dictionary<object, object?>;

/// <summary>
/// The ways through the dungeons. The client does not say where one arrived nor where the enemies stood, but it has three hints: the waypoint net, on which steep
/// slopes keep apart what was not connected on foot, the paths of the patrols (table path_infos), and the cutscenes, which show who stood where.
/// </summary>
static partial class Content
{
    /// <summary>Set by hand for one dungeon: where one arrives, which bosses are reached on foot, and which enemies stand before each of them.</summary>
    sealed record Route(float[] Start, Dictionary<int, float[]> Enters, int[] OnFoot, int[][] Kinds);

    static readonly Dictionary<int, Route> Routes = new()
    {
        // Yemo City. The way begins where the client's own trigger lets the spider down (maps/d55/client_triggers.tab, a little before it is our guess) and runs along
        // both patrols to Wu Yeyu. No way on foot leads on from there: cutscene cg_d55_03 shows the player arriving in front of the palace, that is where the portal
        // leads. From the palace on everything is connected. Its enemies are the soldiers of Hezhao (5712 to 5717), after Mengdu the changed ones (5718 to 5720).
        [1028] = new([-13500, 10900, 6420, 45], new() { [1] = [23855, 2924, 8518, 225] }, [2],
            [[5714, 5713, 5715, 5712, 5716, 5717], [5713, 5715, 5712, 5714, 5717, 5716], [5718, 5719, 5718, 5720]]),
    };

    const double Steepest = 0.8, LongestLeg = 70000;

    /// <summary>First places of the patrols on a map.</summary>
    static float[][] PatrolsOf(Source from, int map) => [.. (Sub(from.Tables["path_infos"], (long)map)?.Values.OfType<Table>() ?? [])
        .Select(p => Sub(p, "tPosList")?.Values.OfType<Table>().FirstOrDefault()).OfType<Table>()
        .Select(p => new[] { (float)Num(p, "fX"), (float)Num(p, "fY"), (float)Num(p, "fZ") })];

    /// <summary>A group of three at the beginning of each patrol, side by side and looking along its way.</summary>
    static float[][][] WatchOf(Source from, int map)
    {
        var all = new List<float[][]>();
        foreach (var path in Sub(from.Tables["path_infos"], (long)map)?.Values.OfType<Table>() ?? [])
        {
            var way = (Sub(path, "tPosList")?.OrderBy(p => p.Key is long n ? n : 0).Select(p => p.Value).OfType<Table>() ?? []).Select(p => new[] { (float)Num(p, "fX"), (float)Num(p, "fY"), (float)Num(p, "fZ") }).ToArray();
            if (way.Length < 2 || Far(way[0], way[1]) < 1 || all.Any(g => Far(g[0], way[0]) < 1200)) continue;
            float face = Toward(way[0], way[1]);
            double side = (face + 90) * Math.PI / 180;
            all.Add([.. new[] { 0, 220, -220 }.Select(d => new[] { way[0][0] + (float)(d * Math.Cos(side)), way[0][1] + (float)(d * Math.Sin(side)), way[0][2], face })]);
        }
        return [.. all];
    }

    static double Far(float[] a, float[] b) => Math.Sqrt((a[0] - b[0]) * (a[0] - b[0]) + (a[1] - b[1]) * (a[1] - b[1]) + (a[2] - b[2]) * (a[2] - b[2]));
    static float Toward(float[] from, float[] to) => (float)((Math.Atan2(to[1] - from[1], to[0] - from[0]) * 180 / Math.PI + 360) % 360);

    /// <summary>
    /// Fills in where one arrives and who stands on the way to each boss. A dungeon without a usable net keeps what it has: the arrival close to the
    /// first boss and groups around it.
    /// </summary>
    static (List<Dungeons.Stop> Stops, float[] Start) RouteContent(Source from, int map, List<Dungeons.Stop> stops, bool crowded)
    {
        var ground = from.GroundOf(map);
        var hand = Routes.GetValueOrDefault(map);
        var bosses = stops.Select(s => s.Bosses[0].Place).ToArray();
        var ways = bosses.Select(b => ground?.WaysFrom(b, Steepest)).ToArray();
        var patrols = PatrolsOf(from, map);

        // Some raids keep their ground to themselves. Where their patrols begin somebody stood for sure, so there is a group at each of them.
        if (ground is null)
        {
            if (crowded)
                foreach (var here in WatchOf(from, map).GroupBy(p => Enumerable.Range(0, bosses.Length).MinBy(i => Far(bosses[i], p[0]))))
                    if (here.Where(p => bosses.All(b => Far(b, p[0]) >= 1800)).ToArray() is { Length: > 0 } packs)
                        stops[here.Key] = stops[here.Key] with { Packs = packs, Known = packs.Length, Way = 1 };
            return ([.. stops.Select((s, i) => s with { Enter = s.Arrive })], stops[0].Arrive);
        }

        float[] start = hand?.Start ?? StartOf(ground, ways[0], ways.Length > 1 ? ways[1] : null, patrols) ?? stops[0].Arrive;
        var taken = new List<float[]>(bosses) { start };
        foreach (var s in stops) taken.AddRange([s.Arrive, s.Gate]);
        if (hand is not null) taken.AddRange(hand.Enters.Values);

        for (int i = 0; i < stops.Count; i++)
        {
            bool walk = hand?.OnFoot.Contains(i) == true;
            float[] enter = i == 0 ? start : hand?.Enters.GetValueOrDefault(i) ?? stops[i].Arrive;
            stops[i] = stops[i] with { Enter = enter, OnFoot = walk };
            if (!crowded) continue;
            // On foot from the boss before, also where a portal offers a short cut
            var origin = i == 0 || hand?.Enters.ContainsKey(i) == true ? enter : bosses[i - 1];
            var path = ways[i]?.From(origin);
            if (ground is not null && path is { Length: > 1 } && ways[i]!.Farness(origin) is > 2500 and <= LongestLeg and var length)
            {
                // Patrols that belong to this leg: they stand on it, or a little off it
                var sure = patrols.Where(p => path.Min(n => Far(n, p)) < 2500 && taken.All(t => Far(t, p) >= 1800)).ToArray();
                var known = new List<float[][]>();
                foreach (var p in sure)
                    if (known.All(k => Far(k[0], p) >= 1200) && PackAt(ground, p, path) is { } pack) { known.Add(pack); taken.Add(pack[0]); }
                var others = new List<float[][]>();
                double since = 0;
                for (int n = 1; n < path.Length; n++)
                    if ((since += Far(path[n - 1], path[n])) >= 1700 && taken.All(t => Far(t, path[n]) >= 1800) && PackAt(ground, path[n], path) is { } pack)
                    {
                        others.Add(pack);
                        taken.Add(pack[0]);
                        since = 0;
                    }
                if (known.Count + others.Count > 0) { stops[i] = stops[i] with { Packs = [.. known, .. others], Known = known.Count, Way = length }; continue; }
            }
            stops[i] = stops[i] with { Packs = PackContent(ground, enter, taken) };
            taken.AddRange(stops[i].Packs.Select(p => p[0]));
        }
        return (stops, start);
    }

    /// <summary>
    /// Where one arrives: a little beyond the patrol that is farthest from the first boss on the side away from the second one. Without such a patrol
    /// up to 80 meters away from the first boss, on that side as well. Our own rule, the original place is not in the client.
    /// </summary>
    static float[]? StartOf(Ground? ground, Ground.Ways? first, Ground.Ways? second, float[][] patrols)
    {
        if (ground is null || first is null) return null;
        double between = second?.Farness(first.Origin) ?? double.PositiveInfinity;
        bool Before(float[] at, double far) => far < double.PositiveInfinity && (second is null || double.IsInfinity(between) || second.Farness(at) >= between + 0.4 * far);
        var patrol = patrols.Select(p => (At: p, Far: first.Farness(p))).Where(p => p.Far is > 2500 and < 40000 && Before(p.At, p.Far)).OrderByDescending(p => p.Far).FirstOrDefault();
        double least = patrol.At is null ? 3000 : patrol.Far + 2000, most = patrol.At is null ? 8000 : patrol.Far + 4500;
        float[]? best = null;
        double farthest = 0;
        foreach (var (at, far) in first.All())
        {
            if (far < least || far > most || far <= farthest || !Before(at, far) || ground.Around(at, 850).Count(n => Math.Abs(n.At[2] - at[2]) < 200) < 5) continue;
            // Beyond the patrol, not somewhere else in the same distance
            if (patrol.At is not null && first.From(at)!.Min(n => Far(n, patrol.At)) > 1000) continue;
            (best, farthest) = (at, far);
        }
        if (best is null) return null;
        var path = first.From(best)!;
        return [best[0], best[1], best[2], Toward(best, path[Math.Min(3, path.Length - 1)])];
    }

    /// <summary>Up to five spots around a place on the way, all looking to where the players come from. Null if there is no room for three.</summary>
    static float[][]? PackAt(Ground ground, float[] middle, float[][] path)
    {
        const int Members = 5;
        int nearest = Enumerable.Range(0, path.Length).MinBy(n => Far(path[n], middle));
        var from = path[Math.Max(0, nearest - 4)];
        var spots = new List<float[]> { middle };
        foreach (var spot in ground.Room(middle, 850).Where(n => Math.Abs(n[2] - middle[2]) < 200 && Far(n, middle) < 500).OrderBy(n => Far(n, middle)))
            if (spots.Count < Members && spots.All(s => Far(s, spot) >= 200)) spots.Add(spot);
        return spots.Count < 3 ? null : [.. spots.Select(s => new[] { s[0], s[1], s[2], Toward(s, Far(s, from) < 100 ? path[0] : from) })];
    }
}
