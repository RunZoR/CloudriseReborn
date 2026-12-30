using System.Text.Json;

namespace CloudriseReborn;

/// <summary>
/// Treasure maps of the Natural History Academy (藏宝图). The client counts them as values of the character, not as items. A map is surveyed with the compass at a
/// Dragonstar, then a chest is buried within the square it shows. Limits, compass and what the finds sell for come from the client. Prices, contents,
/// chances and places are our own estimate, see docs/03-Systems/Treasure-Maps.md.
/// </summary>
static class Treasures
{
    /// <summary>What a level of the compass changes: the share of the time saved, of accuracy and of extra finds, and how many more resets a day and maps of one place there are.</summary>
    public sealed record Level(int Experience, double Time, double Accuracy, double Extra, int Resets, int Limit);
    /// <summary>What the merchants pay for a find in place of money: another item and reputation.</summary>
    public sealed record Sale(int Item, int Count, int Faction = 0, int Points = 0);
    /// <summary>Fragments, Hoards and Pictures go by quality. Places by map: x, y, z.</summary>
    public sealed record File(Level[] Compass, Dictionary<int, int[]> Fragments, Dictionary<int, int[]> Hoards, Dictionary<int, int[]> Pictures,
        Dictionary<int, float[][]> Places, Dictionary<string, JsonElement> Chest, Dictionary<int, Sale> Sales);

    static readonly Lazy<File> Data = new(() => Content.Load<File>("treasures.json"));

    /// <summary>Where a map leads: to the one it is bought on, to one of the three cities, or anywhere.</summary>
    public enum Leads { Here, City, Anywhere }
    /// <summary>A kind of map in the shop. Quality as the client colours it: 2 green, 3 blue, 4 purple, 5 red. Token: what a better one takes besides coins.</summary>
    public sealed record Kind(int Item, int Quality, Leads To, int Token, int Coins);

    const int BlueToken = 16778038, PurpleToken = 16778039, RedToken = 16778040, SmallLink = 16778100, LargeLink = 16778101;
    // The order is saved with every map: only append.
    public static readonly Kind[] Kinds =
    [
        new(16784211, 2, Leads.Here, 0, 0), new(16781200, 2, Leads.City, 0, 0),
        new(16777463, 3, Leads.Anywhere, BlueToken, 20), new(16777464, 4, Leads.Anywhere, PurpleToken, 40), new(16777465, 5, Leads.Anywhere, RedToken, 80),
    ];
    /// <summary>A box of maps for the current map, how many are in it, and what the merchant takes for it.</summary>
    public static readonly IReadOnlyDictionary<int, (int Maps, int Price)> Boxes = new Dictionary<int, (int, int)> { [16778098] = (5, SmallLink), [16778099] = (10, LargeLink) };

    public const int Shop = 36, Coin = 33554441, Faction = 49;
    /// <summary>The compass, a "collection" of the client. The buff lets its compass on the screen point at what is near.</summary>
    public const int Compass = 1508, Sensing = 454, ChestTid = 5964;
    /// <summary>How the client knows what the compass points at: 2 is the chest of a map.</summary>
    public const string Mark = "compass#2";
    public static readonly int[] Goods = [.. Kinds.Select(k => k.Item), .. Boxes.Keys];
    static readonly int[] Cities = [14, 3, 4];

    /// <summary>How many maps of one place somebody can have, from the script share/const_base of the client.</summary>
    static readonly Dictionary<int, int> Most = new()
    {
        [3] = 5, [4] = 6, [6] = 10, [13] = 6, [14] = 5, [15] = 9, [16] = 12, [17] = 7, [19] = 5, [22] = 6, [23] = 5, [25] = 5, [2521] = 5, [2526] = 5, [4001] = 7,
    };
    public const int MostOfAll = 50, ResetsPerDay = 5;
    public static IReadOnlyCollection<int> Maps => Most.Keys;
    /// <summary>The academy has fifteen merchants and there are fifteen maps with treasure. Only the one of map 14 has a known place, that the others go one to each map in this order is our reading.</summary>
    public static readonly (int Map, int Npc)[] Merchants = [(14, 2837), .. Most.Keys.Where(m => m != 14).Zip([8240, 8241, 15881, 15882, 15883, 15884, 15885, 15886, 15887, 15888, 15889, 15890, 15891, 15892])];

    public static float[][] PlacesOn(int map) => Data.Value.Places.GetValueOrDefault(map, []);
    public static Sale? SaleOf(int tid) => Data.Value.Sales.GetValueOrDefault(tid);
    public static IReadOnlyDictionary<int, Sale> Sales => Data.Value.Sales;
    public static int LevelOf(long experience) => Math.Max(1, Data.Value.Compass.Count(l => l.Experience <= experience));
    public static Level Skill(long experience) => Data.Value.Compass[LevelOf(experience) - 1];
    public static long MostExperience => Data.Value.Compass[^1].Experience;

    static readonly Combat.Buff _sensing = new(0, 1, 0, true, []);
    public static Combat.Buff? BuffOf(int tid) => tid == Sensing ? _sensing : null;

    /// <summary>One map of a character. Uid counts for each character. Number says which kind, Spot which of the places of its map.</summary>
    public sealed record Map(int Uid, int Scene, int Number, int Spot, bool Open = false, bool Marked = false, Bonus Bonus = Bonus.None)
    {
        public Kind Kind => Kinds[Math.Clamp(Number, 0, Kinds.Length - 1)];
        public float[] Place => PlacesOn(Scene) is { Length: > 0 } all ? all[Spot % all.Length] : [0, 0, 0];
        public long ChestUid => FirstUid + Uid;
        public long Pack() => (long)(Spot + 1) << 16 | (long)Number << 8 | (long)Bonus << 4 | (Open ? 1L : 0) | (Marked ? 2L : 0);
        public static Map From(int uid, int scene, long v) => new(uid, scene, (int)(v >> 8 & 0xFF), (int)Math.Clamp((v >> 16) - 1, 0, 1_000_000), (v & 1) != 0, (v & 2) != 0, (Bonus)(v >> 4 & 0xF));
    }
    /// <summary>Num: twice the fragments. Quality: better chances. The client knows a third one that lets the compass follow the place.</summary>
    public enum Bonus { None, Num, Quality }

    const long FirstUid = 8_000_000; // of the chest. Only its owner is ever told of it
    public const int LastNumber = 900_000;
    public static bool IsChest(long uid) => uid is > FirstUid and <= FirstUid + LastNumber;
    public static Quests.Npc ChestOf(Map m) => new(ChestTid, m.ChestUid, m.Place[0], m.Place[1], m.Place[2], 0, Data.Value.Chest) { Mark = Mark };

    /// <summary>The square the map shows: its middle and the ratio the client makes the side from. The chest is always in it, but not in the middle.</summary>
    public static (double X, double Y, double Ratio) Picture(Map m, double accuracy)
    {
        double ratio = 0.5 * (1 - Math.Clamp(accuracy, 0, 0.5)), off = SideOf(ratio) / 2 * 0.7;
        var chance = new Random(HashCode(m.Uid, m.Scene, m.Spot)); // the same after every login
        return (m.Place[0] + off * (2 * chance.NextDouble() - 1), m.Place[1] + off * (2 * chance.NextDouble() - 1), ratio);
        static int HashCode(int a, int b, int c) => unchecked((a * 397 ^ b) * 397 ^ c);
    }
    public static double SideOf(double ratio) => 16000 * ratio + 4000;

    public static int LimitOf(int map, long experience) => Most.TryGetValue(map, out int n) && PlacesOn(map).Length > 0 ? n + Skill(experience).Limit : 0;
    public static int ResetsOf(long experience) => ResetsPerDay + Skill(experience).Resets;

    /// <summary>How long it takes to survey this many maps at once. The client only names the time for the compass itself.</summary>
    public static int SurveyTime(int maps, long experience) => (int)((5000 + 1000 * (maps - 1)) * (1 - Skill(experience).Time));

    public static (long Money, int Coins, int Token) CostOf(Kind k)
    {
        double rate = Config.Now.Merchants.Prices;
        return k.Token == 0 ? (Math.Max(1, (long)(1500 * rate)), 0, 0) : (0, Math.Max(1, (int)Math.Round(k.Coins * rate)), k.Token);
    }

    /// <summary>Where new maps of this kind lead, null if somebody has no room for that many.</summary>
    public static int[]? Draw(Bag bag, Leads to, int here, int count)
    {
        var owned = bag.Maps();
        if (count < 1 || owned.Length + count > MostOfAll) return null;
        var room = (to switch { Leads.Here => [here], Leads.City => Cities, _ => Most.Keys.ToArray() })
            .ToDictionary(m => m, m => LimitOf(m, bag.CompassExperience) - owned.Count(o => o.Scene == m));
        var scenes = new List<int>();
        while (scenes.Count < count)
        {
            var open = room.Where(r => r.Value > 0).Select(r => r.Key).ToArray();
            if (open.Length == 0) return null;
            int scene = open[Random.Shared.Next(open.Length)];
            room[scene]--;
            scenes.Add(scene);
        }
        return [.. scenes];
    }

    /// <summary>Everything or nothing. Returns what the player has to know if nothing was bought.</summary>
    public static string? Buy(Bag bag, int item, int count, int here)
    {
        int number = Array.FindIndex(Kinds, k => k.Item == item);
        if (number < 0 || count < 1) return "This cannot be bought here.";
        if (Draw(bag, Kinds[number].To, here, count) is not { } scenes) return "You cannot have more of these treasure maps. Dig up or discard some first.";
        var (money, coins, token) = CostOf(Kinds[number]);
        if (bag.Money < money * count || coins > 0 && bag.Count(Coin) < (long)coins * count || token != 0 && bag.Count(token) < count) return "You do not have enough for this treasure map.";
        if (money > 0) bag.Pay(-money * count);
        if (coins > 0) bag.Remove(Coin, coins * count);
        if (token != 0) bag.Remove(token, count);
        foreach (int scene in scenes) bag.AddMap(scene, number);
        return null;
    }

    // Shares of guides from 2020 and 2021 where they name some, the rest is ours.
    sealed record Filling(int[] Fragments, (int Item, double Chance)[] Items, double Picture, double Hoard, int Experience);
    static readonly Dictionary<int, Filling> Contents = new()
    {
        // Fragments: how many green, blue, purple and red ones
        [2] = new([3, 1, 0, 0], [(BlueToken, 0.30), (PurpleToken, 0.10), (SmallLink, 0.05)], 0.08, 0, 20),
        [3] = new([2, 3, 0, 0], [(PurpleToken, 0.115), (RedToken, 0.083), (LargeLink, 0.0084)], 0.08, 0, 60),
        [4] = new([0, 3, 3, 0], [(RedToken, 0.10), (LargeLink, 0.013)], 0, 0.135, 120),
        [5] = new([0, 0, 0, 5], [], 0, 0.65, 250),
    };
    public static int ExperienceOf(int quality) => Contents[quality].Experience;

    /// <summary>What is in the chest of a map. The extra share of the compass gives one more fragment of the best kind.</summary>
    public static List<(int Item, int Count)> Open(Map m, double extra, Random chance)
    {
        var c = Contents[m.Kind.Quality];
        double luck = m.Bonus == Bonus.Quality ? 1.5 : 1;
        var finds = new List<(int Item, int Count)>();
        void One(IReadOnlyDictionary<int, int[]> of, int quality, int count = 1) { if (of.GetValueOrDefault(quality) is { Length: > 0 } list) finds.Add((list[chance.Next(list.Length)], count)); }
        int best = Array.FindLastIndex(c.Fragments, n => n > 0);
        for (int i = 0; i < c.Fragments.Length; i++)
            for (int n = c.Fragments[i] + (i == best && chance.NextDouble() < extra ? 1 : 0); n > 0; n--) One(Data.Value.Fragments, i + 2, m.Bonus == Bonus.Num ? 2 : 1);
        foreach (var (item, share) in c.Items) if (chance.NextDouble() < share * luck) finds.Add((item, 1));
        if (chance.NextDouble() < c.Picture * luck) One(Data.Value.Pictures, Math.Min(m.Kind.Quality, 3));
        if (chance.NextDouble() < c.Hoard * luck) One(Data.Value.Hoards, m.Kind.Quality);
        return [.. finds.GroupBy(f => f.Item).Select(g => (g.Key, g.Sum(f => f.Count)))];
    }

    public static Bonus RollBonus(Random chance) => chance.NextDouble() switch { < 0.05 => Bonus.Num, < 0.1 => Bonus.Quality, _ => Bonus.None };
}
