using System.Text.Json;
using Table = System.Collections.Generic.Dictionary<object, object?>;
using LootLists = System.Collections.Generic.SortedDictionary<(int Map, int Npc), System.Collections.Generic.SortedDictionary<int, System.Collections.Generic.SortedSet<int>>>;

namespace CloudriseReborn;

/// <summary>Which reward chest belongs to which boss of a dungeon.</summary>
static partial class Content
{
    // The drop column is indexed like difficulty. A single ID can cover several modes.
    static Dungeons.Chest[] ChestContent(Source from, Table[] rows, List<Dungeons.Stop> stops, Func<long, Dictionary<string, JsonElement>> template)
    {
        static IEnumerable<(int Mode, int Source)> Sources(Table row)
        {
            var drops = Ints(Sub(row, "drop"));
            if (drops.Length == 0) yield break;
            foreach (var (index, mode) in Ints(Sub(row, "difficulty")).Index())
                yield return (mode, drops[Math.Min(index, drops.Length - 1)]);
        }
        Dungeons.Chest[] Boxes(IEnumerable<(int Mode, int Source)> links) =>
            [.. links.Where(l => l.Source > 0 && Sub(from.Tables["new_npcs"], (long)l.Source) is not null)
                .GroupBy(l => l.Source).Select(g => new Dungeons.Chest(g.Key, [.. g.Select(l => l.Mode).Distinct()], template(g.Key)))];
        for (int i = 0; i < stops.Count; i++)
        {
            var ids = stops[i].Bosses.Select(b => b.Tid).ToHashSet();
            var links = rows.Where(r => Ints(Sub(r, "npcID")).Any(ids.Contains)).SelectMany(Sources).ToArray();
            stops[i] = stops[i] with { Direct = links.Select(l => l.Source).FirstOrDefault(ids.Contains),
                Chests = Boxes(links.Where(l => !ids.Contains(l.Source))) };
        }
        return Boxes(rows.Where(r => r.GetValueOrDefault("isBoss") is true).SelectMany(Sources));
    }
}
