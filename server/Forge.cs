namespace CloudriseReborn;

/// <summary>
/// What has been done to a piece of equipment since it was made. Strength: how often it was strengthened. Wear: how much of <see cref="Forge.Whole"/> is worn off.
/// Enchant: the item it was enchanted with, 0 for none. Gems: the items in its sockets, see <see cref="Gems.Parse"/>. Travels with the piece through trade, letters and auctions.
/// </summary>
sealed record Upgrade(int Strength = 0, int Wear = 0, int Enchant = 0, string Gems = "")
{
    public static readonly Upgrade None = new();
    public bool Broken => Wear >= Forge.Whole;
    public LuaTable Save() => new((long)Strength, (long)Wear, (long)Enchant, Gems);
    public static Upgrade From(object? o) => o is LuaTable { Array: [long strength, long wear, long enchant, .. var more] }
        ? new((int)Math.Clamp(strength, 0, 100), (int)Math.Clamp(wear, 0, Forge.Whole), Forge.EnchantOf((int)Math.Clamp(enchant, 0, int.MaxValue)) is null ? 0 : (int)enchant,
            more is [string gems, ..] ? CloudriseReborn.Gems.Text(CloudriseReborn.Gems.Parse(gems)) : "") : None;
}

/// <summary>
/// Strengthening, enchanting and repairing equipment. Prices, materials, limits and bonuses come from the client's tables, which it shows to the player.
/// The chance to succeed, the wear and whether the piece is bound are up to the server, see <see cref="Config.GearRules"/>.
/// </summary>
static class Forge
{
    /// <summary>The durability of new equipment, as the client counts it.</summary>
    public const int Whole = 100_000;

    public const int Strengthen = 256, Enchanting = 369, Repair = 52;           // from the client
    public const int Open = 515, Update = 618, Durability = 38, Strengthened = 146, NotStrengthened = 401; // to the client

    /// <summary>What one more level costs.</summary>
    public sealed record Price(long Money, int Material, int Count);
    /// <summary>Slots and Vocations are bit masks. Target: 0 only for pve equipment, 1 only for pvp, 2 both. MostLevel: the highest level of equipment, 0 for no limit.</summary>
    public sealed record Charm(int Id, int Level, string Prop, double Amount, int Slots, int Vocations, int FromLevel, int Target, int MostLevel);
    /// <summary>
    /// Prices: a key of kind, class, quality and strength, then the number of a list for pve and pvp (-1: none). A list goes by the level of the equipment.
    /// Limits: the same key without strength, the number of a list of the highest strength. Most and MostCharm: single items with limits of their own.
    /// CharmLimits: "pve_5_1" (mode, kind, class), then the highest charm from a level of equipment on.
    /// </summary>
    public sealed record File(Dictionary<int, int[]> Prices, Dictionary<int, int[]>[] PriceLists, Dictionary<int, int> Limits, Dictionary<int, int>[] LimitLists, Dictionary<int, int> Most,
        Dictionary<string, double[]> Bonus, Dictionary<int, Charm> Charms, Dictionary<string, SortedDictionary<int, int>> CharmLimits, Dictionary<int, int> MostCharm, HashSet<int> Lasting);

    static readonly File Data = Content.Load<File>("forge.json");
    public static int Count => Data.Prices.Count;
    public static IReadOnlyDictionary<int, Charm> Charms => Data.Charms;

    static readonly HashSet<int> Stones = [.. Data.PriceLists.SelectMany(l => l.Values).Where(p => p.Length > 1).Select(p => p[1])];
    /// <summary>Whether strengthening some equipment takes this.</summary>
    public static bool IsStone(int tid) => Stones.Contains(tid);

    /// <summary>The key of the client's price table.</summary>
    public static int Key(int tid, int equipClass, int quality, int strength) => tid >> 24 << 24 | equipClass << 16 | quality << 8 | strength;

    /// <summary>How often this can be strengthened. Jewellery cannot, except for class 17.</summary>
    public static int MostOf(int tid)
    {
        if (Equips.Of(tid) is not { } k || tid >> 24 == 7 && k.Class != 17) return 0;
        return Data.Most.TryGetValue(tid, out int own) ? own : Data.Limits.TryGetValue(Key(tid, k.Class, k.Quality, 0), out int list) ? Data.LimitLists[list].GetValueOrDefault(k.Level) : 0;
    }

    /// <summary>What the next level costs. Null if there is none, or if the client has no price for it.</summary>
    public static Price? NextOf(int tid, int strength) =>
        strength >= 0 && strength < MostOf(tid) && Equips.Of(tid) is { } k && Data.Prices.GetValueOrDefault(Key(tid, k.Class, k.Quality, strength))?[k.Pvp ? 1 : 0] is { } list and >= 0
            && Data.PriceLists[list].GetValueOrDefault(k.Level) is [var money, var material, var count] ? new(money, material, count) : null;

    /// <summary>What is in a piece and comes back when it is taken apart: the material of every level it has, and its gems. Failed attempts and charms do not count.</summary>
    public static Dictionary<int, int> Recovered(int tid, Upgrade up)
    {
        var all = new Dictionary<int, int>();
        void Add(int item, int count) { if (item != 0 && count > 0) all[item] = all.GetValueOrDefault(item) + count; }
        for (int s = 0; s < up.Strength && NextOf(tid, s) is { } price; s++) Add(price.Material, price.Count);
        foreach (int gem in CloudriseReborn.Gems.Parse(up.Gems)) Add(CloudriseReborn.Gems.Recovered(gem), 1);
        return all;
    }

    /// <summary>The part that strengthening adds to a value: 0.03 is 3 %.</summary>
    public static double BonusOf(string prop, int strength) => strength > 0 && Data.Bonus.GetValueOrDefault(prop) is { Length: > 0 } all ? all[Math.Min(strength, all.Length) - 1] : 0;

    public static Charm? EnchantOf(int tid) => Data.Charms.GetValueOrDefault(tid);

    /// <summary>Whether the charm goes on this equipment, by the rules of the client's _check_enchant.</summary>
    public static bool Fits(int charm, int tid, int vocation, int ownLevel)
    {
        if (EnchantOf(charm) is not { } e || Equips.Of(tid) is not { } k || Items.Of(tid) is not { } t) return false;
        if (e.MostLevel != 0 && e.MostLevel < k.Level || (e.Slots & t.Slots) == 0 || (e.Vocations & 1 << vocation) == 0 || ownLevel < e.FromLevel) return false;
        if (e.Target != 2 && e.Target != (k.Pvp ? 1 : 0)) return false;
        if (Data.MostCharm.TryGetValue(tid, out int own)) return e.Level <= own;
        if (!Data.CharmLimits.TryGetValue($"{(k.Pvp ? "pvp" : "pve")}_{tid >> 24}_{k.Class}", out var limits)) return true;
        var from = limits.Where(l => l.Key <= k.Level).ToArray();
        return from.Length == 0 || e.Level <= from[^1].Value;
    }

    /// <summary>Whether this wears out: weapons and armour, but no jewellery.</summary>
    public static bool Wears(int tid) => tid >> 24 is 5 or 6 && !Data.Lasting.Contains(tid);

    /// <summary>The price of a repair, calculated like the client's calc_repaircost. Coefficient: from the shop.</summary>
    public static long RepairPrice(int tid, int wear, double coefficient) =>
        wear <= 0 || !Wears(tid) || Items.Of(tid) is not { } t ? 0 : (long)Math.Ceiling(coefficient * t.Buy * 0.01 * wear / Whole);
}
