using System.Text.Json;
using Table = System.Collections.Generic.Dictionary<object, object?>;
using LootLists = System.Collections.Generic.SortedDictionary<(int Map, int Npc), System.Collections.Generic.SortedDictionary<int, System.Collections.Generic.SortedSet<int>>>;

namespace CloudriseReborn;

/// <summary>Which reward chest belongs to which boss of a dungeon.</summary>
static partial class Content
{
    const string ChestFolder = "PQ奖励箱子"; // the client's folder of the chests

    /// <summary>
    /// The numbers the client's book of bosses names for the loot of a boss are chests in most dungeons, one for each difficulty, and its page about a dungeon as a
    /// whole names the chest at the end, see <see cref="BossLoot"/>. The large dungeons have none, there the numbers are the bosses themselves.
    /// Gives the stops their chests and returns those for the whole dungeon.
    /// </summary>
    internal static Dungeons.Chest[] ChestContent(Table book, LootLists listed, int map, List<Dungeons.Stop> stops, Func<int, bool> isChest, Func<long, Dictionary<string, JsonElement>> template)
    {
        var rewards = new List<Dungeons.Chest>();
        foreach (var page in book.Values.OfType<Table>().Where(p => Int(p, "sceneID") == map).OrderBy(p => Int(p, "ID")))
        {
            bool whole = page.GetValueOrDefault("isBoss") is true;
            int[] of = whole ? [] : [.. Ints(Sub(page, "npcID")).Where(n => n != 0).Distinct()];
            var chests = Ints(Sub(page, "drop")).Distinct().Where(isChest).Select(n => new Dungeons.Chest(n, Open(n), template(n)) { Of = of }).Where(c => c.Difficulties.Length > 0).ToArray();
            if (whole) rewards.AddRange(chests);
            else if (chests.Length > 0 && stops.FindIndex(s => s.Bosses.Any(b => of.Contains(b.Tid))) is >= 0 and var i) stops[i] = stops[i] with { Chests = [.. stops[i].Chests, .. chests] };
        }
        return [.. rewards];

        // The harder half of some dungeons has a map of its own, the client lists the loot with the other half.
        int[] Open(int number) => [.. (listed.GetValueOrDefault((map, number)) ?? listed.Where(l => l.Key.Npc == number).Select(l => l.Value).FirstOrDefault() ?? []).Keys];
    }

    static bool IsChest(Source from, int tid) => Str(Sub(from.Tables["npcs"], (long)tid), "category").Contains(ChestFolder) && Sub(from.Tables["new_npcs"], (long)tid) is not null;
}
