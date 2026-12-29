using System.Text.Json;
using System.Text.RegularExpressions;

namespace CloudriseReborn;

/// <summary>
/// How often enemies drop what. Which items the enemies of the client's list can drop stands in its tables (<see cref="Items.LootOf"/>).
/// How often, how many, and what every other enemy drops ran on the server of the original game: these are our own rules,
/// and the owner of the server changes them in data/loot.json.
/// </summary>
sealed class Loot
{
    public const string FileName = "loot.json";

    /// <summary>Chance in percent, and how many of the item.</summary>
    public sealed record Rule
    {
        public double Chance { get; init; }
        public int Min { get; init; } = 1;
        public int Max { get; init; } = 1;
    }

    /// <summary>One line of an own list.</summary>
    public sealed record Entry
    {
        public int Item { get; init; }
        public double Chance { get; init; }
        public int Min { get; init; } = 1;
        public int Max { get; init; } = 1;
    }

    /// <summary>What a boss of a dungeon leaves of its list, and the dungeon itself when the last one has fallen.</summary>
    public sealed record BossRule
    {
        /// <summary>Different pieces of equipment for every five players the difficulty is made for, at least for five.</summary>
        public int Equipment { get; init; } = 1;
        /// <summary>Of the stones for strengthening, for each player.</summary>
        public int Stones { get; init; } = 3;
        /// <summary>Chance in percent for one of the other things: recipes, songs, looks, mounts.</summary>
        public double Other { get; init; } = 30;
    }

    /// <summary>Enemies for which the client lists loot: one item of the list.</summary>
    public Rule Listed { get; init; } = new() { Chance = 30 };
    public BossRule Bosses { get; init; } = new();
    /// <summary>From the first version of the reward chests, which held one item of the list. Read so that such a file still works, Bosses takes its place.</summary>
    public Rule? Boss { get; init; }
    /// <summary>All other enemies: a healing potion that fits their level.</summary>
    public Rule Common { get; init; } = new() { Chance = 10 };
    /// <summary>Own lists by enemy number. They replace the rules above, every line is rolled by itself.</summary>
    public Dictionary<int, Entry[]> Enemies { get; init; } = [];

    /// <summary>How long a group has for a roll, and its leader for assigning a find.</summary>
    public int RollSeconds { get; init; } = 60;
    public int AssignSeconds { get; init; } = 120;

    /// <summary>What the running server uses.</summary>
    public static Loot Now { get; set; } = new();

    static bool Happens(double percent, double factor) => Random.Shared.NextDouble() * 100 < percent * factor;
    static int Many(int min, int max) => Random.Shared.Next(min, max + 1);

    /// <summary>
    /// What one defeated enemy leaves. Only items that somebody can use (<paramref name="usable"/>).
    /// The factor is the rate of the server, and the bonus of a group.
    /// </summary>
    public List<(int Tid, int Count)> Roll(int map, int enemy, int level, Func<int, bool> usable, double factor, int difficulty = 0)
    {
        List<(int, int)> result = [];
        if (Enemies.TryGetValue(enemy, out var own))
        {
            foreach (var e in own)
                if (usable(e.Item) && Happens(e.Chance, factor)) result.Add((e.Item, Many(e.Min, e.Max)));
            return result;
        }
        var listed = Items.LootOf(map, enemy, difficulty);
        var (rule, pool) = listed.Length > 0 ? (Listed, listed) : (Common, Items.CommonLoot(level));
        int[] can = [.. pool.Where(usable)];
        if (can.Length > 0 && Happens(rule.Chance, factor)) result.Add((can[Random.Shared.Next(can.Length)], Many(rule.Min, rule.Max)));
        return result;
    }

    /// <summary>An amount times the rate of the server. What is left of a whole one is a chance for one more.</summary>
    static int Whole(double amount) => (int)amount + (Happens(100, amount - (int)amount) ? 1 : 0);

    /// <summary>
    /// What a boss of a dungeon leaves (boss 0: the dungeon at its end), for each player and for all of them together. Null if nothing is listed for it, or if the
    /// owner made a list for it: then <see cref="Roll"/> counts. Players: how many the difficulty is made for.
    /// </summary>
    public (List<(int Tid, int Count)> Each, List<(int Tid, int Count)> Shared)? OfBoss(int map, int boss, int difficulty, int players, Func<int, bool> usable, double rate)
    {
        if (Enemies.ContainsKey(boss) || Items.LootOf(map, boss, difficulty) is not { Length: > 0 } listed) return null;
        List<(int, int)> each = [], shared = [];
        foreach (int stone in listed.Where(Forge.IsStone))
            if (Whole(Bosses.Stones * rate) is > 0 and var many) each.Add((stone, many));
        int[] gear = [.. listed.Where(i => Items.IsEquip(i) && usable(i))];
        Random.Shared.Shuffle(gear);
        shared.AddRange(gear.Take(Whole(Bosses.Equipment * Math.Max(1, players / 5) * rate)).Select(i => (i, 1)));
        int[] other = [.. listed.Where(i => !Forge.IsStone(i) && !Items.IsEquip(i) && usable(i))];
        // The easiest difficulties list nothing else, and nobody likes to open an empty chest.
        if (other.Length > 0 && Happens(listed.Any(i => Forge.IsStone(i) || Items.IsEquip(i)) ? Bosses.Other : 100, rate)) shared.Add((other[Random.Shared.Next(other.Length)], 1));
        return (each, shared);
    }

    static readonly JsonSerializerOptions Format = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase, UnmappedMemberHandling = System.Text.Json.Serialization.JsonUnmappedMemberHandling.Disallow };

    /// <summary>Throws <see cref="InvalidDataException"/> with a text for the owner if something is wrong.</summary>
    public static Loot Parse(string text)
    {
        Loot loot;
        try { loot = JsonSerializer.Deserialize<Loot>(Regex.Replace(text, @"(?m)^\s*//.*$", ""), Format) ?? throw new JsonException("empty"); }
        catch (JsonException e) { throw new InvalidDataException($"{FileName} cannot be read{(e.LineNumber is { } line ? $", line {line + 1}" : "")}: {e.Message}"); }
        static bool Fine(double chance, int min, int max) => chance is >= 0 and <= 100 && min >= 1 && max >= min && max <= 1000;
        if (loot.Listed is not { } a || loot.Common is not { } b || loot.Boss is { } c && !Fine(c.Chance, c.Min, c.Max) || loot.Enemies is null || !Fine(a.Chance, a.Min, a.Max) || !Fine(b.Chance, b.Min, b.Max)
            || loot.Enemies.Values.Any(l => l is null || l.Any(e => e is null || !Fine(e.Chance, e.Min, e.Max))))
            throw new InvalidDataException($"{FileName}: chance must be between 0 and 100, min at least 1 and max between min and 1000");
        if (loot.Bosses is not { Equipment: >= 0 and <= 20, Stones: >= 0 and <= 1000, Other: >= 0 and <= 100 })
            throw new InvalidDataException($"{FileName}: bosses needs equipment 0 to 20, stones 0 to 1000 and other 0 to 100");
        if (loot.RollSeconds is < 5 or > 600 || loot.AssignSeconds is < 5 or > 600)
            throw new InvalidDataException($"{FileName}: rollSeconds and assignSeconds must be between 5 and 600");
        return loot;
    }

    /// <summary>Makes the file with the defaults at the first start.</summary>
    public static Loot Load(string dataDir)
    {
        var path = Path.Combine(dataDir, FileName);
        if (File.Exists(path)) return Parse(File.ReadAllText(path));
        SafeFile.Write(path, System.Text.Encoding.UTF8.GetBytes(Example));
        return Parse(Example);
    }

    public const string Example = """
        // Loot of the enemies. Change it and restart the server. "drops" under rates in server.json multiplies every chance, and the amounts of the bosses.
        // These amounts and chances are our own rules: the client of the game does not contain them.
        {
            // Bosses of dungeons and their reward chests, from the list the client has for each of them and each difficulty. The dungeon gives as much again when its last
            // boss has fallen.
            //   equipment: so many different pieces for every five players the difficulty is made for. Only the lists of the large and the hardest dungeons hold any.
            //   stones: for strengthening, so many for each player. other: chance in percent for one of the other things, such as recipes, songs and mounts.
            //   If a list holds nothing but other things, there is always one of them.
            "bosses": { "equipment": 1, "stones": 3, "other": 30 },

            // Other enemies for which the client lists loot: one item of that list.
            "listed": { "chance": 30, "min": 1, "max": 1 },

            // All other enemies: a healing potion that fits their level (none below level 5). Chance 0 switches it off.
            "common": { "chance": 10, "min": 1, "max": 1 },

            // Own lists, by enemy number. They replace the rules above, every line is rolled by itself. Example:
            //   "702": [ { "item": 17077317, "chance": 50, "min": 1, "max": 3 } ]
            "enemies": {},

            // A group that shares by "need before greed" or by its leader has this long to decide.
            "rollSeconds": 60,
            "assignSeconds": 120
        }
        """;
}
