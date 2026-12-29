using System.Text.Json;

namespace CloudriseReborn;

/// <summary>
/// What the client knows about homes: levels, prices, furniture, recipes (see <see cref="Content"/>). The islands of the home map were read from its map file,
/// all twenty are the same model turned differently, so one place on an island is a place on every island. What stands where is our own choice.
/// </summary>
static class HomeRules
{
    public const int Map = 4001, Islands = 20, Kinds = 12, Soils = 4;
    public const int Water = 100, MostWater = 500, WaterCells = 1024; // the pond is laid cell by cell, each takes one piece of object 100
    public const int Note = 16779074; // the notes that most recipes cost
    public const int Store = 1, Farm = 2, Vein = 3, FirstWorkshop = 4, Facilities = 7;
    public const long GrowTime = 82_800_000, WaterRest = 300_000; // milliseconds, both from the client
    public const int WaterCounts = 5, WaterRewards = 10;           // how often watering helps a plant, and the helper on one day

    /// <summary>What the step to this level costs and needs. Plans: how many prefabs of each of the four sizes can be kept.</summary>
    public sealed record Level(int[] Cost, int[] Limit, int[] Plans, int NeedLevel, int NeedCount, int NeedPoints, int NeedRecipes);
    public sealed record Facility(int[] Cost, int[] Limit, int NeedHome);
    public sealed record Land(int[] Cost, int Objects, int Render);
    /// <summary>Kind: 1 grows on the farm, 2 in the vein.</summary>
    public sealed record Seed(int[] Yield, int[] Ratios, int Kind, int Unlock);
    public sealed record Essence(int Item, double Faster, double More);
    public sealed record PlanLimit(int Objects, int Render);
    public sealed record Object(int Most, int Render, int Points, bool Scalable, double Smallest, double Largest, double Scale, bool White, bool Prefab, string Script, int Buff, int Item);
    /// <summary>Items and Materials: pairs of number and count. Need: levels of the four workshops.</summary>
    public sealed record Recipe(int Object, int Count, int Money, int[] Resources, int[][] Items, int[][] Materials, int Activity, int[] Need, int Chant);
    public sealed record Lesson(int Money, int[][] Items, int Home, int Kind, int[] Recipes, int Item);
    /// <summary>Something to click. Island 0 is the middle of the home map, or another map.</summary>
    public sealed record Stand(int Map, int Island, int Tid, float[] Place, Dictionary<string, JsonElement> Template);
    public sealed record TaskInfo(int Target, Crafting.Need[] Rewards);
    public sealed record File(SortedDictionary<int, Level> Levels, SortedDictionary<int, SortedDictionary<int, Facility>> Facilities, SortedDictionary<int, Land> Lands, SortedDictionary<int, Seed> Seeds,
        SortedDictionary<int, Essence> Essences, SortedDictionary<int, PlanLimit> Plans, SortedDictionary<int, Object> Objects, SortedDictionary<int, Recipe> Recipes, SortedDictionary<int, Lesson> Lessons,
        SortedDictionary<int, int> Seats, Stand[] Stands, SortedDictionary<int, TaskInfo> Tasks);

    static readonly Lazy<File> Loaded = new(() => Content.Load<File>("homes.json"));
    public static File Data => Loaded.Value;

    // ---- islands

    // Where one arrives on each island, and the direction the island is turned to.
    static readonly (double X, double Y, double Z, double Face)[] Arrivals =
    [
        (-10122, 30872, 96608, -119), (33943, 33141, 96608, 61), (41086, 1603, 94608, -159), (15677, -26677, 92608, -119), (-20933, -32777, 92608, 11),
        (-39289, 2524, 94608, -179), (-44285, 38654, 101608, 91), (-27833, 62385, 111608, -39), (17479, 58209, 102608, 1), (41904, 66587, 111608, -89),
        (61208, 44545, 101608, 121), (66919, 12092, 109608, -69), (74798, -16360, 106608, 86), (48837, -31039, 99608, -39), (38373, -59097, 104608, 131),
        (3714, -52830, 96608, -179), (-29304, -64618, 104608, -89), (-60436, -41962, 99608, -309), (-70278, -9348, 106608, -29), (-71309, 51591, 109608, -94),
    ];

    /// <summary>A place given in steps ahead, to the left and up from where one arrives on an island.</summary>
    public static Place OnIsland(int island, double ahead = 0, double left = 0, double up = 0)
    {
        var (x, y, z, face) = Arrivals[island - 1];
        double a = face * Math.PI / 180;
        return new(Map, x + ahead * Math.Cos(a) - left * Math.Sin(a), y + ahead * Math.Sin(a) + left * Math.Cos(a), z + up, (face + 360) % 360);
    }

    // The middle of the building ground lies this far ahead. The client takes away furniture more than 12000 from it.
    static readonly Place[] Middles = [.. Enumerable.Range(1, Islands).Select(i => OnIsland(i, 4171, -262))];
    public const double Enter = 10_000, Leave = 12_000, Reach = 12_000;

    // The tile grid is 32 by 32 squares of 250 units. Keep the lower workshops outside the rescue area.
    public static bool BelowPlot(Place at, int island) => InPlot(at, island) && at.Z < Middles[island - 1].Z - 400;
    public static bool OnPlot(Place at, int island) => InPlot(at, island) && at.Z >= Middles[island - 1].Z - 400;

    static bool InPlot(Place at, int island)
    {
        if (at.Map != Map || island is < 1 or > Islands) return false;
        var mid = Middles[island - 1];
        double angle = mid.Face * Math.PI / 180, x = at.X - mid.X, y = at.Y - mid.Y;
        return Math.Abs(x * Math.Cos(angle) + y * Math.Sin(angle)) < 4000 &&
            Math.Abs(y * Math.Cos(angle) - x * Math.Sin(angle)) < 4000;
    }

    /// <summary>The island a place is on. One stays on the island one is on (`now`) a little longer. 0 for none.</summary>
    public static int IslandAt(Place at, int now)
    {
        double Far(int island) => Math.Sqrt(Math.Pow(at.X - Middles[island - 1].X, 2) + Math.Pow(at.Y - Middles[island - 1].Y, 2));
        if (now is >= 1 and <= Islands && Far(now) < Leave) return now;
        int close = Enumerable.Range(1, Islands).MinBy(Far);
        return Far(close) < Enter ? close : 0;
    }

    /// <summary>
    /// What stands on every island: NPC, ahead, left, up, turned. Bench, storehouse, first field and stone workshop stand as in scenes of quests that play on two of the islands.
    /// The others are our own choice, on walkable ground.
    /// </summary>
    public static readonly (int Tid, double X, double Y, double Z, double Turn)[] Spots =
    [
        (Board, -300, 900, 80, 0), (Bench, -3914, 470, -498, 160), (Storehouse, -4552, 5678, -197, 270),
        // Island 1 measurements relative to arrival: island travel (-8719, 33955, 96055), Cloudrise (-9263, 33594, 96070).
        (Portal, -3376.640, -267.577, -553, 29),
        (WorldPortal, -2797.166, -568.353, -538, 90),
        (Carpenter, -2400, 1800, -550, 0), (Smith, -2400, 600, -540, 0), (Tailor, -3600, 1200, -540, 0), (Stone, -5175, 1665, -524, 38),
        (Soil, -2523, 5572, -205, 0), (Soil, -2523, 6372, -205, 0), (Lode, -1800, 7800, 100, 0), (Lode, -2400, 7800, 110, 0),
    ];

    public const int Board = 11384, Bench = 11385, Storehouse = 11386, Soil = 11387, Lode = 11388, Carpenter = 11389, Smith = 11390, Tailor = 11391, Stone = 11392,
        Administrator = 11402, Portal = 11403, WorldPortal = 11545;

    /// <summary>What stands next to travel points: number of the point, NPC, ahead, to the left. 202 is the administrator on the home map (his place is from a scene), 203 its middle, 204 the way there on map 14.</summary>
    public const int Cloudrise = 204;
    public static readonly (int Station, int Tid, double Ahead, double Left)[] Gates = [(202, Administrator, 252, 8), (203, Portal, 500, -300), (203, WorldPortal, 500, 300), (Cloudrise, Administrator, 400, 300)];
    public static readonly Place CloudrisePortal = new(14, -32294, 6900, 39680, 307);

    const long FirstUid = 7_000_000;
    public static IEnumerable<(int Map, Quests.Npc Npc)> Npcs => Data.Stands.Select((s, i) => (s.Map, new Quests.Npc(s.Tid, FirstUid + i, s.Place[0], s.Place[1], s.Place[2], s.Place[3], s.Template, From: s.Map == Map && s.Tid is Administrator or Bench or Storehouse or Stone ? "scene" : "guess")));
    /// <summary>What was clicked, null if it is none of ours. Turn: which one of the same kind on the island, from 1.</summary>
    public static (Stand Stand, int Turn)? Of(long uid)
    {
        if (uid < FirstUid || uid - FirstUid >= Data.Stands.Length) return null;
        int at = (int)(uid - FirstUid);
        var s = Data.Stands[at];
        return (s, Data.Stands.Take(at + 1).Count(o => o.Map == s.Map && o.Island == s.Island && o.Tid == s.Tid));
    }

    // ---- planets

    /// <summary>The planets the client offers: 4 galaxies in the first three universes and 1 in the fourth, groups 3 to 20 with 50 planets each.</summary>
    public const int FirstPlanet = 101, UniverseSize = 50_000, GalaxySize = 1000, GroupSize = 50;
    public static bool IsPlanet(long planet)
    {
        if (planet < 1) return false;
        long universe = (planet - 1) / UniverseSize + 1, galaxy = (planet - 1) % UniverseSize / GalaxySize + 1, inside = (planet - 1) % GalaxySize;
        return universe <= 4 && galaxy <= (universe == 4 ? 1 : 4) && inside >= FirstPlanet - 1;
    }

    // ---- sums

    public static int LastLevel => Data.Levels.Keys.Max();
    public static double GrowthNeeded(Home h, int seed, int essence) =>
        GrowTime * (1 - (Data.Essences.GetValueOrDefault(essence)?.Faster ?? 0)) * (1 - (h.Facility((seed - 1) / 3 + FirstWorkshop) - 1) * 0.025);

    /// <summary>What there is to harvest now, in all twelve kinds. The client counts the same way.</summary>
    public static int[] Harvest(Home h, Home.Soil soil, long now)
    {
        if (!Data.Seeds.TryGetValue(soil.Seed, out var seed)) return new int[Kinds];
        double share = Ratio(h, seed) * (1 + (Data.Essences.GetValueOrDefault(soil.Essence)?.More ?? 0));
        double need = GrowthNeeded(h, soil.Seed, soil.Essence);
        share *= Math.Clamp((now - soil.Planted) / need, 0, 1);
        share *= 1 + 0.02 * Math.Min(soil.Watered, WaterCounts);
        return [.. seed.Yield.Select(n => (int)Math.Floor(n * share + 1e-6))];
    }

    public static double Ratio(Home h, Seed seed) => seed.Ratios[Math.Clamp(h.Facility(seed.Kind == 1 ? Farm : Vein), 1, seed.Ratios.Length) - 1];

    public static int[] Limits(Home h)
    {
        var sum = (int[])Data.Levels[h.Level].Limit.Clone();
        foreach (var (id, levels) in Data.Facilities)
            if (levels.TryGetValue(h.Facility(id), out var f)) for (int i = 0; i < Kinds; i++) sum[i] += f.Limit[i];
        return sum;
    }

    /// <summary>The four soils: 1 and 2 on the farm, 3 and 4 in the vein.</summary>
    public static int KindOf(int soil) => (soil - 1) / 2 + 1;
}
