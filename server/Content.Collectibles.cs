using System.Text.Json;
using Table = System.Collections.Generic.Dictionary<object, object?>;

namespace CloudriseReborn;

/// <summary>The collections of the client, which items hold them, and where the hidden ones lie that the biographies ask for.</summary>
static partial class Content
{
    /// <summary>
    /// Where players found them, in metres as the map of the client shows them (wiki.biligame.com/gjqtwiki, the page of each collection). The client only names the
    /// place in words (LimitDesc of the biographies, notes of the books), and both agree. The height is that of the closest ground one can walk to.
    /// </summary>
    static readonly (int Id, int Map, int X, int Y)[] HiddenThings =
    [
        (27, 14, -30, 115), (142, 2, 53, 23), (143, 3004, -62, -140), (144, 3005, 590, -236), (292, 3001, -18, 16), (355, 17, -166, -319),
        (503, 13, 14, 324), (505, 13, -66, 68), (726, 22, -93, -435), (728, 22, -153, -358), (1023, 3000, 137, 12), (1248, 14, 150, 82),
    ];
    /// <summary>A box the client's compass points at, for those without a figure of their own name.</summary>
    const int HiddenBox = 2520;
    /// <summary>The last step of the quests about the assassins, and the token they give (影煞追魂令).</summary>
    const int AssassinToken = 1348, AssassinQuest = 3629;

    /// <summary>The collection an item is about, 0 if this server does not have it: "134", "134#2" for a level, "219#100" for experience.</summary>
    static (int Id, int Level, int Experience) CollectionOf(Dictionary<string, Table> t, Table? effects)
    {
        static int[] Parts(string s) => [.. s.Split('#').Select(x => int.TryParse(x, out int n) ? n : 0)];
        bool Known(int id) => Sub(t["collection"], (long)id) is { } x && IsCollectible(x) && !Collectibles.IsApart(id);
        if (Parts(Str(effects, "Effect_collection")) is [> 0 and var plain, ..] && Known(plain)) return (plain, 0, 0);
        if (Parts(Str(effects, "Effect_collection_levelup")) is [> 0 and var raised, > 1 and var level] && Known(raised)) return (raised, level, 0);
        if (Parts(Str(effects, "Effect_collection_add_exp")) is [> 0 and var fed, > 0 and var experience] && Known(fed)) return (fed, 0, experience);
        return default;
    }

    /// <summary>Those the window shows. The ones from version 3000 on were never opened here.</summary>
    static bool IsCollectible(Table x) => x.GetValueOrDefault("ui_show") is true && Int(x, "version_num") < Unreleased && Sub(x, "hierarchy") is { Count: > 0 }
        && (Int(x, "klass") is Collectibles.Curio or Collectibles.Toy or Collectibles.Book or Collectibles.Tool || Int(x, "ID") == Collectibles.Brush);

    static void WriteCollections(Source from)
    {
        var t = from.Tables;
        var all = new SortedDictionary<int, Collectibles.Entry>();
        foreach (var x in t["collection"].Values.OfType<Table>().Where(IsCollectible))
        {
            int id = Int(x, "ID");
            if (Collectibles.IsApart(id)) continue;
            var levels = Sub(x, "hierarchy")!.Where(l => l.Key is long && l.Value is Table).OrderBy(l => (long)l.Key).Select(l => (Table)l.Value!).ToArray();
            all[id] = new(Unwrapped(Str(levels[0], "name")), Int(x, "klass"), [.. levels.Select(l => Int(l, "exp_demand"))], Int(x, "vocation_restriction"), x.GetValueOrDefault("share") is true, x.GetValueOrDefault("auto_level_up") is true);
        }

        var figures = t["new_npcs"].Values.OfType<Table>().Where(n => Int(n, "prop_npc_right_interactable") == 1).ToLookup(n => Unwrapped(Str(n, "prop_base_name")), n => Int(n, "ID"));
        var hidden = new SortedDictionary<int, Collectibles.Find>();
        foreach (var (id, map, mx, my) in HiddenThings)
        {
            if (!all.TryGetValue(id, out var entry)) { Program.Log($"Collection {id} is not in the client"); continue; }
            double x = mx * 100, y = my * 100;
            double Away(float[] p) => Math.Sqrt((p[0] - x) * (p[0] - x) + (p[1] - y) * (p[1] - y));
            var stations = from.Stations.Values.Where(s => s.Map == map).Select(s => (float[])[(float)s.X, (float)s.Y, (float)s.Z]).ToArray();
            var ground = stations.SelectMany(s => from.GroundOf(map)?.Around(s, 200_000).Select(r => r.At) ?? []).ToArray();
            // Without the net of the map: where an enemy stands or somebody arrives
            if (ground.Length == 0) ground = [.. from.Homes.GetValueOrDefault(map, []), .. stations];
            if (ground.MinBy(Away) is not { } at) { Program.Log($"Collection {id}: no ground on map {map}"); continue; }
            int tid = figures[entry.Name].Order().FirstOrDefault(HiddenBox);
            var figure = Sub(t["new_npcs"], (long)tid) ?? [];
            hidden[id] = new(map, [at[0], at[1], at[2]], tid, NpcFields.Where(figure.ContainsKey).ToDictionary(f => f, f => JsonSerializer.SerializeToElement(figure[f])));
            Program.Log($"Collection {id} on map {map}: {Away(at) / 100:0} m from where players found it");
        }

        var taught = new SortedDictionary<int, int[]>
        {
            // One for each class, named after the mirror
            [Collectibles.Mirror] = [.. t["quest_name"].Values.OfType<Table>().Where(q => Unwrapped(Str(q, "name")).StartsWith("遥夜悬梦鉴·")).Select(q => Int(q, "ID")).Order()],
            [AssassinToken] = [AssassinQuest],
        };
        Write("collections.json", new Collectibles.File(all, hidden, taught), true);
        Program.Log($"{all.Count} collections, {all.Values.Count(e => e.Shared)} of them for the whole account, {hidden.Count} hidden in the world");
    }
}
