using System.Text.Json;

namespace CloudriseReborn;

using Table = Dictionary<object, object?>;

/// <summary>Fishing: where there is water, what bites, and places for the gleaming spots that can be reached from the shore.</summary>
static partial class Content
{
    static void WriteFishing(Source from)
    {
        var clock = System.Diagnostics.Stopwatch.StartNew();
        var waters = new SortedDictionary<int, Fishing.Water>();
        // Unpacking the heights takes the time, so some maps at once, and only where somebody can get to. Each part is let go again before the next one.
        var maps = from.Stations.Values.Select(s => s.Map).Where(m => m > 0 && !Dungeons(m)).Distinct().Order()
            .Select(m => (Map: m, Near: (from.GroundOf(m)?.Spots ?? []).Select(p => (float[])[p.X, p.Y, p.Z]).Concat(from.Homes.GetValueOrDefault(m, [])).Concat(from.Stations.Values.Where(s => s.Map == m).Select(s => (float[])[(float)s.X, (float)s.Y, (float)s.Z])).ToArray())).ToArray();
        Parallel.ForEach(maps, new ParallelOptions { MaxDegreeOfParallelism = Math.Clamp(Environment.ProcessorCount / 2, 1, 4) }, m =>
        {
            if (Optional($"The water of map {m.Map}", null, () => from.HeightsOf(m.Map) is { } heights ? Fishing.Water.From(heights.Water(Fishing.Water.Square, m.Near)) : null) is { Runs: > 0 } water) lock (waters) waters[m.Map] = water;
        });
        File.WriteAllBytes(Path.Combine(_dir, Fishing.Water.File), Fishing.Water.Write(waters.Select(w => (w.Key, w.Value))));
        var content = FishingContent(from, waters);
        Write("fishing.json", content, true);
        Program.Log($"Fishing: water on {waters.Count} maps, {content.Kinds.Count} kinds of spots, {content.Spots.Values.Sum(s => s.Length)} of them on maps {string.Join(", ", content.Spots.Select(s => $"{s.Key} ({s.Value.Length})"))}, {clock.ElapsedMilliseconds} ms");

        bool Dungeons(int map) => from.Tables["scene"].GetValueOrDefault((long)map) is not Table scene || Int(scene, "is_basic_scene") != 1 && Sub(scene, "array") is { } sizes && sizes.Values.OfType<string>().Any(s => s.Contains('-'));
    }

    static Fishing.File FishingContent(Source from, IReadOnlyDictionary<int, Fishing.Water> waters)
    {
        // The figures and their groups of lists, from the script of the original server's lists: group * 100 + 1 and + 2.
        (int First, int Count, int Group)[] figures = [(8279, 9, 1), (13041, 3, 10), (14268, 4, 13), (17041, 4, 17)];
        var t = from.Tables;
        var lists = new Dictionary<int, int[]>();
        foreach (var (key, value) in t.GetValueOrDefault("fishdropinfo") ?? [])
            if (value is Table row) lists[Convert.ToInt32(key)] = [.. row.OrderBy(e => Convert.ToInt32(e.Key)).Select(e => Thing(e.Value as string)).Where(i => i != 0 && Sub(t["items"], (long)i) is not null)];
        // Where a fish lives stands at the item: "1=3,4,6#0=14,3" with 1 for the spots with the blue light, 2 for the golden ones, 0 for open water.
        static string Named(Table? row, long key) => Str(row, key) is { Length: > 0 } text ? text : Str(row, key.ToString());
        int[] Lives(int tid, params int[] ways)
        {
            var row = Sub(Sub(t["items"], (long)tid), "extra_values");
            var maps = new List<int>();
            foreach (var part in Named(row, 3).Split('#'))
                if (part.Split('=') is [var way, var names] && int.TryParse(way, out int kind) && ways.Contains(kind)) maps.AddRange(names.Split(',').Select(n => int.TryParse(n, out int map) ? map : 0).Where(m => m != 0));
            return [.. maps.Distinct()];
        }
        var kinds = new SortedDictionary<int, Fishing.Kind>();
        foreach (var (first, count, group) in figures)
            for (int i = 0; i < count; i++)
                if (Sub(t["new_npcs"], (long)(first + i)) is { } look && lists.GetValueOrDefault((group + i) * 100 + 2) is { Length: > 0 } second)
                {
                    int special = second.FirstOrDefault(f => Lives(f, 1, 2, 3).Length > 0);
                    kinds[first + i] = new(lists.GetValueOrDefault((group + i) * 100 + 1, []), special == 0 ? second : [special, .. second.Where(f => f != special)],
                        NpcFields.Where(look.ContainsKey).ToDictionary(f => f, f => JsonSerializer.SerializeToElement(look[f])), Lives(special, 1, 2, 3));
                }
        // The other lists of the rare bait belong to all spots: 2 to those with the blue light, 3 to the golden ones.
        int[] golden = [8286, 8287, 13043, 14271];
        foreach (var (tid, kind) in kinds.ToArray()) kinds[tid] = kind with { Second = [.. kind.Second.Concat(lists.GetValueOrDefault(golden.Contains(tid) ? 3 : 2, [])).Distinct()] };

        var spots = new SortedDictionary<int, Fishing.Spot[]>();
        foreach (var (map, water) in waters)
        {
            int[] here = [.. kinds.Where(k => k.Value.Maps.Contains(map)).Select(k => k.Key)];
            if (here.Length == 0) continue;
            if (PlacesInWater(from, map, water, Math.Clamp(here.Length * 3, 10, 20)) is { Length: > 0 } places) spots[map] = [.. places.Select((p, i) => new Fishing.Spot(here[i % here.Length], p[0], p[1], p[2]))];
        }
        int[] all = [.. lists.Values.SelectMany(l => l).Distinct().Order()];
        var local = waters.Keys.ToDictionary(m => m, m => all.Where(f => Lives(f, 0).Contains(m)).ToArray()).Where(l => l.Value.Length > 0).ToDictionary();
        return new(lists, new(kinds), new(spots), local,
            all.Select(i => (i, Icon: Named(Sub(Sub(t["items"], (long)i), "extra_values"), 1))).Where(i => i.Icon != "").ToDictionary(i => i.i, i => i.Icon), all.ToDictionary(i => i, i => Int(Sub(t["items"], (long)i), "quality")));
    }

    /// <summary>
    /// Where the spots lay is not in the client, only the original server knew it. These lie as far in front of a place on the shore as the program throws the float, with
    /// water all around, and far from each other. The shore is where one can walk to from a travel point.
    /// </summary>
    static float[][] PlacesInWater(Source from, int map, Fishing.Water water, int most)
    {
        const double Farthest = 90000, Throw = 700, Apart = 2500, Room = 200, Below = 600, Above = 50;
        var reached = from.Stations.Values.Where(s => s.Map == map).Select(s => from.GroundOf(map)?.Around([(float)s.X, (float)s.Y, (float)s.Z], Farthest) ?? []).MaxBy(r => r.Count) ?? [];
        var chance = new Random(map); // the same places in every export
        var chosen = new List<float[]>();
        foreach (var (at, _) in reached.OrderBy(_ => chance.Next()))
        {
            if (chosen.Count >= most) break;
            if (chosen.Any(o => Math.Pow(o[0] - at[0], 2) + Math.Pow(o[1] - at[1], 2) < Apart * Apart) || water.At(at[0], at[1], at[2], Above) is not null) continue;
            double turn = chance.NextDouble() * Math.PI * 2;
            for (int i = 0; i < 8; i++)
            {
                double x = at[0] + Throw * Math.Cos(turn + i * Math.PI / 4), y = at[1] + Throw * Math.Sin(turn + i * Math.PI / 4);
                if (water.At(x, y, at[2] - Below / 2, Below / 2 + Above) is not { } z || !Enumerable.Range(0, 8).All(k => water.At(x + Room * Math.Cos(k * Math.PI / 4), y + Room * Math.Sin(k * Math.PI / 4), z, 10) is not null)) continue;
                chosen.Add([(float)x, (float)y, (float)z]);
                break;
            }
        }
        return [.. chosen];
    }
}
