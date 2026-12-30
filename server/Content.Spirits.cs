using System.Globalization;
using System.Text.Json;

namespace CloudriseReborn;

using Table = Dictionary<object, object?>;

static partial class Content
{
    static void WriteSpirits(Source from) => Write("spirits.json", SpiritContent(from), true);

    /// <summary>
    /// The spirits the lantern shows. Kind, levels and rewards come from the client's table jambu_bosses. It has no places: many of its hints name an area,
    /// for the others the beginnings of the patrols and the named areas of the map are taken. All of these are our own estimate.
    /// </summary>
    static Spirits.File SpiritContent(Source from)
    {
        const double Apart = 2000;
        var t = from.Tables;
        var all = new List<Spirits.Spirit>();
        int hinted = 0;
        static bool Free(List<float[]> taken, float[] at) => taken.All(o => Math.Sqrt((o[0] - at[0]) * (o[0] - at[0]) + (o[1] - at[1]) * (o[1] - at[1])) >= Apart);
        foreach (var (map, body) in Spirits.Realms.OrderBy(r => r.Key))
        {
            if (Sub(t["jambu_bosses"], (long)map) is not { } table) { Program.Log($"No spirits for map {map}"); continue; }
            var ground = from.GroundOf(map);
            var start = from.StationOf(body);
            var taken = new List<float[]>();
            if (start is not null) taken.Add(start);
            bool Reached(float[] at) => start is null || ground?.Joins(start, at) != false;
            IEnumerable<float[]> AreasOf(int m) => from.Tables["areas"].Values.OfType<Table>().Where(a => Int(a, "map_id") == m).OrderBy(a => Int(a, "id"))
                .Select(a => Str(a, "centerPoint").Split('#')).Where(c => c.Length >= 2)
                .Select(c => float.TryParse(c[0], CultureInfo.InvariantCulture, out float x) && float.TryParse(c[1], CultureInfo.InvariantCulture, out float y) && (x != 0 || y != 0) ? ground?.At(x, y) : null).OfType<float[]>();
            var spare = new Queue<float[]>(PatrolsOf(from, map).Select(p => ground?.At(p[0], p[1]) is { } floor && Math.Abs(floor[2] - p[2]) < 200 ? floor : null).OfType<float[]>()
                .Concat(AreasOf(map)).Concat(AreasOf(body)).Where(Reached)
                // Without the net of the map: where enemies stand on the open one
                .Concat(ground is null && from.Homes.TryGetValue(body, out var homes) ? homes.ToArray() : []));
            var bosses = table.Values.OfType<Table>().Where(b => Sub(t["new_npcs"], (long)Int(b, "dwBossTID")) is not null).OrderBy(b => Int(b, "dwBossTID")).ToArray();
            // Those with a hint choose first
            var hints = bosses.ToDictionary(b => Int(b, "dwBossTID"), b => NamedArea(t, map, Str(b, "szBossTip"), from.GroundOf) ?? NamedArea(t, body, Str(b, "szBossTip"), from.GroundOf));
            foreach (var b in bosses.OrderBy(b => hints[Int(b, "dwBossTID")] is null))
            {
                int tid = Int(b, "dwBossTID");
                float[]? at = null;
                bool named = false;
                if (hints[tid] is { } hint && Reached(hint))
                    // Several can haunt the same area
                    at = Free(taken, hint) ? hint : Enumerable.Range(0, 24).Select(i => ground?.Near(hint, 2300 + i / 8 * 900, i % 8 * Math.PI / 4)).FirstOrDefault(p => p is not null && Free(taken, p) && Reached(p));
                named = at is not null;
                while (at is null && spare.TryDequeue(out var next)) if (Free(taken, next)) at = next;
                // No place left: somewhere on the way through the map
                if (at is null && start is not null) at = ground?.Around(start, 60000).Select(s => s.At).FirstOrDefault(p => Free(taken, p));
                if (at is null) { Program.Log($"No place for spirit {tid} on map {map}"); continue; }
                // The middle of an area can lie on a slope or in a wall. The next spot of the net is one somebody can stand on.
                if (ground is not null && ground.Spots.MinBy(n => (n.X - at[0]) * (n.X - at[0]) + (n.Y - at[1]) * (n.Y - at[1])) is var open) at = [open.X, open.Y, open.Z];
                if (named) hinted++;
                taken.Add(at);
                from.Lives(body, at); // both have the same floor, see WriteFloor
                Spirits.Gift[][] Items(string field) => [.. Steps(b, field).Select(s => ((s as Table)?.Values.OfType<Table>() ?? [])
                    .Select(i => new Spirits.Gift(Int(i, "nItemType") << 24 | Int(i, "dwItemPID"), Int(i, "nItemNum"))).ToArray())];
                int[] Numbers(string field) => [.. Steps(b, field).Select(v => v is null ? 0 : Convert.ToInt32(v, CultureInfo.InvariantCulture))];
                var npc = Sub(t["new_npcs"], (long)tid)!;
                float face = start is null ? 0 : (float)((Math.Atan2(start[1] - at[1], start[0] - at[0]) * 180 / Math.PI + 360) % 360);
                all.Add(new(map, tid, Int(b, "nBossType"), [at[0], at[1], at[2], face], named ? "hint" : "guess", Numbers("tBossLevel"), Numbers("tDifficultRateLevel"), Int(b, "nDifficultRateMax"),
                    new(Int(b, "nCoreRewardTimes"), Items("tCoreRewardItems"), Numbers("tCoreRewardJambuExp"), Numbers("tCoreRewardRepuExp"), Numbers("tCoreRewardRoleExp")),
                    new(Int(b, "nRepeatRewardTimes"), Items("tRepeatRewardItems"), Numbers("tRepeatRewardJambuExp"), Numbers("tRepeatRewardRepuExp"), Numbers("tRepeatRewardRoleExp")),
                    NpcFields.Where(npc.ContainsKey).ToDictionary(f => f, f => JsonSerializer.SerializeToElement(npc[f]))));
            }
        }
        Program.Log($"{all.Count} spirits on {all.Select(s => s.Map).Distinct().Count()} maps, {hinted} of them where a hint of the client names an area");
        return new([.. all], [.. (Sub(Sub(t["collection"], (long)Spirits.Lantern), "hierarchy") ?? []).OrderBy(l => Convert.ToInt32(l.Key)).Select(l => Int((Table)l.Value!, "exp_demand"))]);

        static IEnumerable<object?> Steps(Table b, string field) => (Sub(b, field) ?? []).OrderBy(s => Convert.ToInt32(s.Key, CultureInfo.InvariantCulture)).Select(s => s.Value);
    }
}
