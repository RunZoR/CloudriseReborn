using System.Text.Json;

namespace CloudriseReborn;

/// <summary>
/// The spirit realm of the Underworld Lantern (阎浮灯). Ten open maps have a second one with the same floor where spirits stand, the client marks them there.
/// Levels, difficulties and rewards come from its table jambu_bosses, places and strength are our own estimate, see docs/03-Systems/Spirits.md.
/// </summary>
static class Spirits
{
    public sealed record Gift(int Item, int Count);
    /// <summary>What a defeat gives. The lists go by how many times there was one before, the last entry counts from there on.</summary>
    public sealed record Reward(int Times, Gift[][] Items, int[] Lantern, int[] Reputation, int[] Experience);
    /// <summary>Kind: 0 for one player or a group, 2 for a raid, 4 is the same one on every map. Levels and Rates go by the difficulty: a number up to MostRate picks the first
    /// rate it does not exceed. From: "hint" if the client names the area, otherwise "guess".</summary>
    public sealed record Spirit(int Map, int Tid, int Kind, float[] Place, string From, int[] Levels, int[] Rates, int MostRate, Reward Core, Reward Again, Dictionary<string, JsonElement> Template);
    public sealed record File(Spirit[] Spirits, int[] LanternLevels);

    /// <summary>Spirit map to the open map with the same floor.</summary>
    public static readonly Dictionary<int, int> Realms = new()
    {
        [2520] = 25, [2536] = 2526, [2537] = 17, [2538] = 16, [2539] = 6, [2540] = 15, [2541] = 2521, [2542] = 19, [2543] = 13, [2546] = 21,
    };
    static readonly Dictionary<int, int> Behind = Realms.ToDictionary(r => r.Value, r => r.Key);
    /// <summary>The spirit realm of an open map, 0 if it has none.</summary>
    public static int RealmOf(int map) => Behind.GetValueOrDefault(map);
    /// <summary>The open map of a spirit realm, 0 for any other map.</summary>
    public static int BodyOf(int realm) => Realms.GetValueOrDefault(realm);

    /// <summary>The lantern, a "collection" of the client. Quest "In the Well" 5 ends with the one who hands it out, the next one asks to use it.</summary>
    public const int Lantern = 1038, Lesson = 1715, Faction = 30;

    static readonly Lazy<File> Data = new(() => Content.Load<File>("spirits.json"));
    public static IReadOnlyList<Spirit> All => Data.Value.Spirits;
    static readonly Lazy<Dictionary<(int, int), Spirit>> Known = new(() => All.ToDictionary(s => (s.Map, s.Tid)));
    public static int LanternLevel(long experience) => Math.Max(1, Data.Value.LanternLevels.Count(e => e <= experience));
    public static long MostExperience => Data.Value.LanternLevels[^1];

    const long FirstUid = 7_500_000;
    static bool IsSpirit(long uid) => uid > FirstUid && uid <= FirstUid + All.Count;
    /// <summary>Quests can have the same kind on these maps, so the number of the one that stands there decides.</summary>
    public static Spirit? Of(long uid) => IsSpirit(uid) ? All[(int)(uid - FirstUid - 1)] : null;

    /// <summary>The way it returns after this long, from a note of players: a quarter of an hour.</summary>
    public const int ReturnMinutes = 15;

    public static IEnumerable<(int Map, Quests.Npc Npc)> Standing => All.Select((s, i) => (s.Map, Appear(s, FirstUid + 1 + i, Roll(s, Random.Shared.Next(1, Math.Max(1, s.MostRate) + 1)))));

    /// <summary>The one that comes back is as strong as chance decides again.</summary>
    public static Quests.Npc Renew(Quests.Npc npc) => Of(npc.Uid) is { } s ? Appear(s, npc.Uid, Roll(s, Random.Shared.Next(1, Math.Max(1, s.MostRate) + 1))) : npc;

    internal static int Roll(Spirit s, int number)
    {
        for (int i = 0; i < s.Rates.Length; i++) if (number <= s.Rates[i]) return i + 1;
        return 1;
    }

    internal static Quests.Npc Appear(Spirit s, long uid, int difficulty) => new(s.Tid, uid, s.Place[0], s.Place[1], s.Place[2], s.Place[3], s.Template,
        s.Levels.Length == 0 ? Levels.First : s.Levels[Math.Min(difficulty, s.Levels.Length) - 1], s.From)
    {
        Mode = difficulty, Spirit = true, Boss = s.Kind == 2, ReturnMinutes = ReturnMinutes, Size = HealthOf(s.Kind, difficulty), Power = 1 + 0.25 * (difficulty - 1),
    };

    // Our own rule: alone, for a group and for a full one, a raid as strong as a world boss or stronger.
    static double HealthOf(int kind, int difficulty) => kind == 2 ? (30 + 10 * difficulty) * Config.Now.Bosses.Health
        : difficulty switch { 1 => Config.Now.Enemies.Elite, 2 => Config.Now.Enemies.Boss, _ => 2 * Config.Now.Enemies.Boss };

    /// <summary>
    /// The full reward or the small one, the way the client reckons (addons/MapBase/MapQingDengBoss): in full as often in a week as the lantern has levels, up to three,
    /// but not more often than the difficulty of this one. Null if both are used up. The step is the entry of the lists.
    /// </summary>
    public static (Reward Reward, bool Core)? RewardOf(Spirit s, int difficulty, int lantern, int full, int again) =>
        s.Kind != 4 && full < Math.Clamp(lantern, 1, 3) && full < difficulty && full < s.Core.Times ? (s.Core, true) : again < s.Again.Times ? (s.Again, false) : null;

    public static T? Step<T>(T[] list, int before) => list.Length == 0 ? default : list[Math.Min(before, list.Length - 1)];

    /// <summary>The mission of the half week: so many spirits, for those from this level on. What it gives is a text of the client (daily_practice, qingdeng_week).</summary>
    public const int Wanted = 3, MissionLevel = 63;
    public static readonly Gift[] MissionGifts = [new(Shops.SandalNote, 185), new(Shops.Token, 70), new(33554491, 45)]; // the client also names two 秘文残片·动态, which do nothing here
    public const long MissionMoney = 12_540; // 12.54 gold, a thousand silver each
    public static long HalfWeek(DateTime now) => Math.Max(Loot.Period(2, now), Loot.Period(3, now));
}
