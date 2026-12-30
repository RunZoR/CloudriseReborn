using System.Text.Json;

namespace CloudriseReborn;

using Table = Dictionary<object, object?>;

/// <summary>Treasure maps: what can be found, what it sells for, the compass, and places to dig that can be reached on foot.</summary>
static partial class Content
{
    static void WriteTreasures(Source from) => Write("treasures.json", TreasureContent(from), true);

    static Treasures.File TreasureContent(Source from)
    {
        const int Spots = 40;
        const double FromStation = 4000, Apart = 2500, Farthest = 90000;
        var t = from.Tables;

        // The client says at each item what a merchant gives for it: "sell_items" and "sell_reputation".
        var sales = new SortedDictionary<int, Treasures.Sale>();
        SortedDictionary<int, int[]> fragments = [], hoards = [], pictures = [];
        foreach (var g in t["items"].Values.OfType<Table>().Where(i => Sub(i, "sell_items")?.Values.OfType<Table>().Any() == true && !Str(i, "name").Contains("占坑")).GroupBy(i => (Kind: Unwrapped(Str(i, "name")).Split('·')[0], Quality: Int(i, "quality"))))
        {
            foreach (var i in g)
            {
                var coin = Sub(i, "sell_items")!.Values.OfType<Table>().First();
                var repute = Sub(i, "sell_reputation")?.Values.OfType<Table>().FirstOrDefault();
                if (Int(coin, "count") > 0 && Sub(t["items"], (long)Int(coin, "tid")) is not null) sales[Int(i, "tid")] = new(Int(coin, "tid"), Int(coin, "count"), Int(repute, "repu"), Int(repute, "count"));
            }
            int[] own = [.. g.Select(i => Int(i, "tid")).Where(i => sales.GetValueOrDefault(i)?.Item == Treasures.Coin).Order()];
            if (own.Length > 0 && (g.Key.Kind switch { "碎片" => fragments, "宝藏" => hoards, "图鉴" => pictures, _ => null }) is { } list) list[g.Key.Quality] = own;
        }

        var levels = (Sub(Sub(t["collection"], (long)Treasures.Compass), "hierarchy") ?? []).OrderBy(l => Convert.ToInt32(l.Key)).Select(l =>
        {
            var row = (Table)l.Value!;
            double Of(string what) => row.Values.OfType<Table>().Where(p => Str(p, "mp") == "prop_num_rat_treasure_" + what).Sum(p => Num(p, "pv"));
            return new Treasures.Level(Int(row, "exp_demand"), Of("unseal_time_reduce"), Of("accurate"), Of("extra"), (int)Of("reset_num"), (int)Of("buy_limit_extra"));
        }).ToArray();

        // Where the chests were is not in the client. Spots of the net of ways that can be reached on foot from a travel point, spread over the map.
        var places = new SortedDictionary<int, float[][]>();
        foreach (int map in Treasures.Maps)
        {
            var stations = from.Stations.Values.Where(s => s.Map == map).Select(s => (float[])[(float)s.X, (float)s.Y, (float)s.Z]).ToArray();
            var reached = stations.Select(s => from.GroundOf(map)?.Around(s, Farthest) ?? []).MaxBy(r => r.Count) ?? [];
            // Without the net of the map: beside the enemies, or where they stand if the heights cannot be read either
            if (reached.Count == 0)
            {
                var homes = from.Homes.GetValueOrDefault(map, []);
                var heights = from.HeightsOf(map);
                Program.Log($"Treasure on map {map}: no net of ways, {homes.Count} places of enemies, heights {(heights is null ? "missing" : "there")}");
                reached = [.. homes.SelectMany(h => heights is not null && Beside(heights, h, 400).ToArray() is { Length: > 0 } near ? near : [h]).Select(p => (p, 0.0))];
            }
            var chosen = new List<float[]>();
            var chance = new Random(map); // the same places in every export
            foreach (var (at, _) in reached.OrderBy(_ => chance.Next()))
            {
                static double Away(float[] a, float[] b) => Math.Sqrt(Math.Pow(a[0] - b[0], 2) + Math.Pow(a[1] - b[1], 2));
                if (chosen.Count >= Spots) break;
                if (stations.All(s => Away(s, at) >= FromStation / (stations.Length > 12 ? 2 : 1)) && chosen.All(o => Away(o, at) >= Apart)) chosen.Add(at);
            }
            Program.Log($"Treasure on map {map}: {chosen.Count} places of {reached.Count} spots");
            if (chosen.Count > 0) places[map] = [.. chosen];
        }
        var box = Sub(t["new_npcs"], (long)Treasures.ChestTid) ?? [];
        Program.Log($"Treasures: {fragments.Values.Sum(f => f.Length)} fragments, {hoards.Values.Sum(f => f.Length)} hoards, {pictures.Values.Sum(f => f.Length)} pictures, {sales.Count} items merchants exchange");
        return new(levels, new(fragments), new(hoards), new(pictures), new(places), NpcFields.Where(box.ContainsKey).ToDictionary(f => f, f => JsonSerializer.SerializeToElement(box[f])), new(sales));
    }

    /// <summary>Spots around a place on the same floor, for maps without a net of ways.</summary>
    static IEnumerable<float[]> Beside(HeightMap heights, float[] at, double far) => Enumerable.Range(0, 8).Select(i => (X: at[0] + far * Math.Cos(i * Math.PI / 4), Y: at[1] + far * Math.Sin(i * Math.PI / 4)))
        .Select(p => heights.Floor(p.X, p.Y, at[2], 100) is { } z ? new[] { (float)p.X, (float)p.Y, z } : null).OfType<float[]>();

    /// <summary>The merchants of the academy. Those without a known place stand by the travel point, with room to everybody the guide places there.</summary>
    static IEnumerable<(int Map, int Npc, float[] Place)> AcademyMerchants(Source from)
    {
        var known = GuidePlaces(from.Tables);
        foreach (var (map, npc) in Treasures.Merchants)
        {
            if (known.TryGetValue((map, npc), out var original)) { yield return (map, npc, original); continue; }
            if (from.StationOf(map) is not { } station) { Program.Log($"No place for the academy on map {map}"); continue; }
            var taken = known.Where(k => k.Key.Map == map).Select(k => k.Value).Concat(PlaceMerchants(from.Tables, map, Str(Sub(from.Tables["scene"], (long)map), "name"), station, from.GroundOf(map)).Select(m => m.Place)).ToArray();
            var free = from.GroundOf(map) is { } ground ? Enumerable.Range(0, 48).Select(i => ground.Near(station, 700 + i / 12 * 250, (15 + i % 12 * 30) * Math.PI / 180))
                : from.HeightsOf(map) is { } heights ? new[] { 700, 500, 950 }.SelectMany(far => Beside(heights, station, far)) : [];
            var spot = free
                .FirstOrDefault(p => p is not null && Math.Abs(p[2] - station[2]) < 200 && taken.All(o => Math.Pow(o[0] - p[0], 2) + Math.Pow(o[1] - p[1], 2) > 260 * 260)) ?? [station[0] + 500, station[1], station[2]];
            yield return (map, npc, [spot[0], spot[1], spot[2], (float)((Math.Atan2(station[1] - spot[1], station[0] - spot[0]) * 180 / Math.PI + 360) % 360)]);
        }
    }
}
