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

    /// <summary>Enemies for which the client lists loot: one item of the list.</summary>
    public Rule Listed { get; init; } = new() { Chance = 30 };
    /// <summary>The bosses of dungeons and their chests: one of the materials or tokens of the list. A file from before this rule has it too.</summary>
    public Rule Boss { get; init; } = new() { Chance = 100 };
    // Estimates, per eligible player. Completion rewards have a separate roll.
    public Rule Gear { get; init; } = new() { Chance = 50 };
    public Rule Completion { get; init; } = new() { Chance = 100 };
    public Rule Extra { get; init; } = new() { Chance = 5 };
    /// <summary>What counts for 100 percent of a dungeon. The client has the lines of the list, but neither numbers nor weights.</summary>
    public sealed record Steps
    {
        /// <summary>Percent for each stop with bosses, the ordinary enemies are the rest.</summary>
        public int BossWeight { get; init; } = 18;
        /// <summary>How many percent of the ordinary enemies have to be defeated.</summary>
        public int EnemyShare { get; init; } = 80;
        /// <summary>The secret encounter only appears if everything is done in this time after the first fight began. 0 is without a limit.</summary>
        public int SecretMinutes { get; init; } = 30;
        public Dictionary<int, int> SecretMinutesByMap { get; init; } = new() { [1001] = 45, [1011] = 45 };
        /// <summary>If only ordinary enemies are missing and nobody has defeated one for so long, some of them come to the place of the last boss. The original had nothing like it, so 0 is the default: they never come.</summary>
        public int GatherMinutes { get; init; }
        public int MinutesFor(int map) => SecretMinutesByMap.GetValueOrDefault(map, SecretMinutes);
    }
    public Steps Progress { get; init; } = new();

    public sealed record Luck
    {
        /// <summary>Raids where every boss has a piece of equipment for everybody.</summary>
        public int[] SureGear { get; init; } = [1048, 1050, 1056, 1057];
        /// <summary>In the other raids: after so many bosses without equipment the next one has some for certain. 0 switches it off.</summary>
        public int SureAfter { get; init; } = 4;
        /// <summary>Too many of one class in a raid lower the chance of equipment for them.</summary>
        public bool ClassLimits { get; init; } = true;
        /// <summary>So often, in percent, only pieces come into question that the player does not have yet.</summary>
        public double NewPieces { get; init; } = 75;
    }
    public Luck Fairness { get; init; } = new();

    /// <summary>How many tokens a boss of the hardest difficulty has for everybody.</summary>
    public sealed record Amounts
    {
        public int Dungeon { get; init; } = 10;
        public int Raid { get; init; } = 60;
    }
    public Amounts Tokens { get; init; } = new();

    /// <summary>From a version in between, whose reward chests were shared by the group. Read so that such a file still works, the rules above take its place.</summary>
    public sealed record Shared
    {
        public int Equipment { get; init; }
        public int Stones { get; init; }
        public double Other { get; init; }
    }
    public Shared? Bosses { get; init; }
    /// <summary>
    /// Outside of dungeons. What there is comes from the client (packages, materials of a map, bounties, gifts of the world bosses) or from notes on the original (green and blue equipment).
    /// How often it falls is our own rule, except for the times when a boss has something again.
    /// </summary>
    public sealed record FieldRules
    {
        /// <summary>Percent by the rank of the enemy.</summary>
        public sealed record Ranks
        {
            public double Ordinary { get; init; }
            public double Elite { get; init; }
            public double Boss { get; init; }
            public double Of(int rank) => rank switch { 2 => Boss, 1 => Elite, _ => Ordinary };
        }
        public Ranks Packages { get; init; } = new() { Ordinary = 10, Elite = 30, Boss = 100 };
        /// <summary>A boss has its piece for everybody once a day, afterwards it counts like an elite one.</summary>
        public Ranks Gear { get; init; } = new() { Ordinary = 0.5, Elite = 8, Boss = 100 };
        public double Specials { get; init; } = 3;
        public int MostItemLevel { get; init; } = 50;
        /// <summary>Experience and money compared with ordinary enemies.</summary>
        public double WorthElite { get; init; } = 3;
        public double WorthBoss { get; init; } = 10;
        public double WorthOf(int rank) => rank switch { 2 => WorthBoss, 1 => WorthElite, _ => 1 };
        /// <summary>Without effect since the server follows the numbers of the client, see <see cref="BountyShare"/>. Older files still have it.</summary>
        public double LateBounty { get; init; } = 50;
        /// <summary>World bosses: percent for the rare find, such as a mount, and for a piece of equipment of up to this item level.</summary>
        public double WorldRare { get; init; } = 2;
        public double WorldGear { get; init; } = 10;
        public int WorldItemLevel { get; init; } = 230;
        /// <summary>Nothing by chance, for tests.</summary>
        public static FieldRules Off => new() { Packages = new(), Gear = new(), Specials = 0, WorldRare = 0, WorldGear = 0 };
    }
    public FieldRules Field { get; init; } = new();

    /// <summary>All other enemies: a healing potion that fits their level.</summary>
    public Rule Common { get; init; } = new() { Chance = 10 };
    /// <summary>Own lists by enemy number. They replace all rules above, every line is rolled by itself.</summary>
    public Dictionary<int, Entry[]> Enemies { get; init; } = [];

    /// <summary>How long a group has for a roll, and its leader for assigning a find.</summary>
    public int RollSeconds { get; init; } = 60;
    public int AssignSeconds { get; init; } = 120;

    /// <summary>What the running server uses.</summary>
    public static Loot Now { get => Used.Now; set => Used.Now = value; }
    static readonly Setting<Loot> Used = new(new());

    static bool Happens(double percent, double factor) => Random.Shared.NextDouble() * 100 < percent * factor;
    static int Many(int min, int max) => Random.Shared.Next(min, max + 1);

    /// <summary>
    /// What one defeated enemy leaves. Only items that somebody can use (<paramref name="usable"/>).
    /// The factor is the rate of the server, and the bonus of a group.
    /// </summary>
    public List<(int Tid, int Count)> Roll(int map, int enemy, int level, Func<int, bool> usable, double factor, int difficulty = 0, bool boss = false)
    {
        List<(int, int)> result = [];
        if (Enemies.TryGetValue(enemy, out var own))
        {
            foreach (var e in own)
                if (usable(e.Item) && Happens(e.Chance, factor)) result.Add((e.Item, Many(e.Min, e.Max)));
            return result;
        }
        var listed = Items.LootOf(boss ? Items.LootMap(map, enemy) : map, enemy, difficulty);
        var (rule, pool) = listed.Length > 0 ? (boss ? Boss : Listed, listed) : (Common, Items.CommonLoot(level));
        int[] can = [.. pool.Where(usable)];
        if (can.Length > 0 && Happens(rule.Chance, factor)) result.Add((can[Random.Shared.Next(can.Length)], Many(rule.Min, rule.Max)));
        return result;
    }

    /// <summary>What an enemy outside of dungeons leaves for a group on top of <see cref="Roll"/>. Own lists replace this too.</summary>
    public List<(int Tid, int Count)> FieldRoll(int map, Quests.Npc enemy, int vocation, int level, Func<int, bool> usable, double factor)
    {
        List<(int, int)> result = [];
        if (Enemies.ContainsKey(enemy.Tid)) return result;
        void Add(int[] pool, double chance)
        {
            if (pool.Length > 0 && Happens(chance, factor)) result.Add((Pick(pool), 1));
        }
        Add([.. Items.PackagesOf(map, enemy.Level, enemy.Kind).Where(usable)], Field.Packages.Of(enemy.Rank));
        Add([.. Items.SpecialsOf(map, enemy.Kind).Where(usable)], Field.Specials);
        // The piece of a boss is personal, see BossPiece.
        if (enemy is { Rank: < 2, Kind: > 0 } && Happens(Field.Gear.Of(enemy.Rank), factor) && Equips.FieldPiece(vocation, level, enemy.Level, 2, Field.MostItemLevel) is not 0 and var piece) result.Add((piece, 1));
        return result;
    }

    /// <summary>The equipment of a boss outside of dungeons for one player, blue the first time of the day. 0 if there is none.</summary>
    public int BossPiece(Quests.Npc enemy, int vocation, int level, bool first, double factor) =>
        Happens(first ? Field.Gear.Boss : Field.Gear.Elite, factor) ? Equips.FieldPiece(vocation, level, enemy.Level, first ? 3 : 2, Field.MostItemLevel) : 0;

    /// <summary>What a world boss has for one player, once in the period.</summary>
    public List<(int Tid, int Count)> WorldGifts(WorldBosses.Boss boss, int vocation, int level, double factor)
    {
        List<(int Tid, int Count)> result = factor > 0 ? [.. boss.Gifts.Where(g => Items.For(g.Item, vocation)).Select(g => (g.Item, g.Count))] : [];
        int[] rare = [.. boss.Rare.Where(g => Items.Of(g.Item) is not null && Items.For(g.Item, vocation)).Select(g => g.Item)];
        if (rare.Length > 0 && Happens(Field.WorldRare, factor)) result.Add((Pick(rare), 1));
        if (Happens(Field.WorldGear, factor) && Equips.Piece(Field.WorldItemLevel, vocation, level) is not 0 and var piece) result.Add((piece, 1));
        return result;
    }

    /// <summary>When a bounty can be claimed again, as the original had it since July 2020: one player daily, a group on Thursday and Sunday, a raid on Sunday.</summary>
    public static long BountyPeriod(int kind, DateTime local) => kind switch { 0 => Period(1, local), 1 => Math.Max(Period(2, local), Period(3, local)), _ => Period(3, local) };

    /// <summary>How much of a bounty there is: twice for the first time, one and a half for the first ones of the week, then in full, then less and less until nothing is left.
    /// The map of the client reckons the same way (addons/MapBase/MapChiyuBoss) and shows the result.</summary>
    public static double BountyShare(int kind, bool first, int before)
    {
        if (first) return 2;
        var (some, less) = kind switch { 0 => (5, 0.25), 1 => (6, 0.2), _ => (1, 0.5) };
        return before < some ? 1.5 : before < 2 * some ? 1 : Math.Max(0, 1 - (before - 2 * some + 1) * less);
    }
    /// <summary>After so many in a week there is nothing more, the client counts up to here.</summary>
    public static int MostBounties(int kind) => kind switch { 0 => 15, 1 => 18, _ => 3 };

    // Server local time, like guild resets. The period is the day on which the current window began.
    internal static long Period(int refresh, DateTime local)
    {
        if (refresh is not (1 or 2 or 3)) return 0;
        var day = DateOnly.FromDateTime(local.AddHours(-6));
        int start = refresh == 2 ? (int)DayOfWeek.Thursday : (int)DayOfWeek.Sunday;
        return day.DayNumber - (refresh == 1 ? 0 : ((int)day.DayOfWeek - start + 7) % 7);
    }

    static int Pick(int[] ids) => ids.Length == 0 ? 0 : ids[Random.Shared.Next(ids.Length)];
    public static bool IsGear(int id) => Items.IsEquip(id) || Items.UseOf(id)?.Gear > 0 || id is 16789551 or 16789552;

    /// <summary>Whether the next piece should be one the player does not have.</summary>
    public bool WantsNew => Random.Shared.NextDouble() * 100 < Fairness.NewPieces;

    /// <summary>A piece of equipment of this source for a class, or the box with one. One for the way of fighting comes first, players remember it so. 0 if it has none.</summary>
    public int GearOf(int map, int mode, int source, int vocation, Func<int, bool>? owned = null, Func<int, bool>? suits = null)
    {
        int tier = Dungeons.All[map].Modes[mode].Gear;
        if (tier == 0) return 0;
        var pool = Items.ExactLoot(map, source, mode).Where(id => Items.For(id, vocation)).ToArray();
        if (Pick([.. pool.Where(id => Items.UseOf(id)?.Gear == tier || id is 16789551 or 16789552)]) is not 0 and var box) return box;
        var pieces = pool.Where(Items.IsEquip).ToArray();
        return Choose(fits => Equips.FromPool(pieces.Where(fits), vocation, tier), WantsNew ? owned : null, suits);
    }

    /// <summary>The first that finds something: new and for the way of fighting, only that, only new, any.</summary>
    public static int Choose(Func<Func<int, bool>, int> find, Func<int, bool>? owned, Func<int, bool>? suits)
    {
        if (suits is not null && owned is not null && find(id => suits(id) && !owned(id)) is not 0 and var best) return best;
        if (suits is not null && find(suits) is not 0 and var fitting) return fitting;
        if (owned is not null && find(id => !owned(id)) is not 0 and var fresh) return fresh;
        return find(_ => true);
    }

    /// <summary>How many pieces a raid boss has for a group that shares them. The numbers from ten players on are the client's, below that ours.</summary>
    public static int PiecesFor(int players) => players switch { >= 20 => 6, >= 17 => 5, >= 14 => 4, >= 10 => 3, >= 5 => 2, _ => 1 };

    /// <summary>
    /// What is left of the chance of equipment with so many of the same class, and of the same specialisation, in the raid.
    /// The client names the limits, how much is lost beyond them is our own rule.
    /// </summary>
    public static double CrowdFactor(int players, int sameSpec, int sameClass)
    {
        var (spec, all) = players switch { <= 13 => (3, 5), <= 17 => (4, 6), _ => (5, 8) };
        return Math.Min(1, Math.Min((double)spec / Math.Max(1, sameSpec), (double)all / Math.Max(1, sameClass)));
    }

    /// <summary>Whether this source has equipment for everybody by chance only, so that bad luck counts.</summary>
    public bool CountsMisses(int map, int mode, int source) => Fairness.SureAfter > 0 && Dungeons.IsRaid(map) && Dungeons.All[map].Modes[mode].Gear > 0
        && !Fairness.SureGear.Contains(map) && !Enemies.ContainsKey(source) && Dungeons.All[map].Rewards.All(c => c.Tid != source);

    // One personal draw. The book supplies the source and item_source the candidates.
    // Keep equipment, upgrade materials and optional finds independent.
    // crowd lowers the chance of equipment, gear is false if the group has shared it already, sure makes up for bad luck.
    public List<(int Tid, int Count)> Personal(int map, int mode, int source, int vocation, double factor, double crowd = 1, bool gear = true, bool sure = false, Func<int, bool>? owned = null, Func<int, bool>? suits = null)
    {
        var dungeon = Dungeons.All[map];
        var rules = dungeon.Modes[mode];
        if (Enemies.ContainsKey(source)) return Roll(map, source, rules.Level, id => Items.For(id, vocation), factor, mode, true);
        bool completion = dungeon.Rewards.Any(c => c.Tid == source);
        var pool = Items.ExactLoot(map, source, mode).Where(id => Items.For(id, vocation)).ToArray();
        List<(int Tid, int Count)> result = [];
        void Add(int id, Rule rule)
        {
            if (id > 0 && Happens(rule.Chance, factor)) result.Add((id, Many(rule.Min, rule.Max)));
        }
        static bool Material(int id) => id is >= 67109129 and <= 67109134 or >= 67116965 and <= 67116968
            or 16780285 or 16780288 or 16780289 or 16780292 or 16788387 or 16789719;
        if (rules.Token > 0 && !completion)
        {
            if (Happens(Boss.Chance, factor)) result.Add((rules.Token, dungeon.Raid ? Tokens.Raid : Tokens.Dungeon));
        }
        else if (!rules.Practice) Add(Pick([.. pool.Where(Material)]), Boss);
        if (gear && GearOf(map, mode, source, vocation, owned, suits) is not 0 and var award)
        {
            if (completion) Add(award, Completion);
            else Add(award, sure && factor > 0 ? Gear with { Chance = 100 / Math.Min(1, factor) } : Gear with { Chance = (Fairness.SureGear.Contains(map) ? 100 : Gear.Chance) * crowd });
        }
        // Some normal lists only have glazed stones in place of a runestone.
        static bool Stone(int id) => id is >= 67110401 and <= 67110404 or 67110414;
        bool stones = rules.Gear > 0 && !pool.Any(Material);
        if (stones) Add(Pick([.. pool.Where(Stone)]), Boss);
        Add(Pick([.. pool.Where(id => !Material(id) && !IsGear(id) && !(stones && Stone(id)))]), Extra);
        return result;
    }

    static readonly JsonSerializerOptions Format = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase, UnmappedMemberHandling = System.Text.Json.Serialization.JsonUnmappedMemberHandling.Disallow };

    /// <summary>Throws <see cref="InvalidDataException"/> with a text for the owner if something is wrong.</summary>
    public static Loot Parse(string text)
    {
        Loot loot;
        try { loot = JsonSerializer.Deserialize<Loot>(Regex.Replace(text, @"(?m)^\s*//.*$", ""), Format) ?? throw new JsonException("empty"); }
        catch (JsonException e) { throw new InvalidDataException($"{FileName} cannot be read{(e.LineNumber is { } line ? $", line {line + 1}" : "")}: {e.Message}"); }
        static bool Fine(double chance, int min, int max) => chance is >= 0 and <= 100 && min >= 1 && max >= min && max <= 1000;
        if (loot.Listed is not { } a || loot.Common is not { } b || loot.Boss is not { } c || !Fine(c.Chance, c.Min, c.Max) || loot.Gear is not { } d || !Fine(d.Chance, d.Min, d.Max) || d.Max > 20
            || loot.Completion is not { } finish || !Fine(finish.Chance, finish.Min, finish.Max) || finish.Max > 20
            || loot.Extra is not { } extra || !Fine(extra.Chance, extra.Min, extra.Max) || loot.Enemies is null || !Fine(a.Chance, a.Min, a.Max) || !Fine(b.Chance, b.Min, b.Max)
            || loot.Enemies.Values.Any(l => l is null || l.Any(e => e is null || !Fine(e.Chance, e.Min, e.Max))))
            throw new InvalidDataException($"{FileName}: chance must be between 0 and 100, min at least 1 and max between min and 1000, for gear at most 20");
        if (loot.Progress is not { SecretMinutesByMap: { } times } steps || steps.BossWeight is < 1 or > 100 || steps.EnemyShare is < 0 or > 100 || times.Values.Append(steps.SecretMinutes).Any(m => m is < 0 or > 1440) || steps.GatherMinutes is < 0 or > 60)
            throw new InvalidDataException($"{FileName}: under progress bossWeight must be between 1 and 100, enemyShare between 0 and 100 and minutes between 0 and 1440, gatherMinutes between 0 and 60");
        if (loot.Fairness is not { SureGear: not null } luck || luck.SureAfter is < 0 or > 100 || luck.NewPieces is not (>= 0 and <= 100))
            throw new InvalidDataException($"{FileName}: under fairness sureAfter and newPieces must be between 0 and 100");
        static bool Percent(params double[] all) => all.All(p => p is >= 0 and <= 100);
        if (loot.Field is not { Packages: { } packages, Gear: { } pieces } field || !Percent(packages.Ordinary, packages.Elite, packages.Boss, pieces.Ordinary, pieces.Elite, pieces.Boss, field.Specials, field.LateBounty, field.WorldRare, field.WorldGear)
            || field.MostItemLevel is < 0 or > 400 || field.WorldItemLevel is < 0 or > 400 || field.WorthElite is not (>= 0 and <= 100) || field.WorthBoss is not (>= 0 and <= 100))
            throw new InvalidDataException($"{FileName}: under field all chances and lateBounty must be between 0 and 100, mostItemLevel and worldItemLevel between 0 and 400, worthElite and worthBoss between 0 and 100");
        if (loot.Tokens is not { Dungeon: >= 1 and <= 1000, Raid: >= 1 and <= 1000 })
            throw new InvalidDataException($"{FileName}: tokens must be between 1 and 1000");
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
        // Loot of the enemies. Change it and restart the server. "drops" under rates in server.json multiplies every chance.
        // These amounts and chances are our own rules: the client of the game does not contain them.
        {
            // Personal dungeon rewards. Estimates per source and eligible character, independent of party size.
            // One material or token, one listed boss gear roll OR completion roll, one optional collectible or recipe.
            "boss": { "chance": 100, "min": 1, "max": 1 },
            "gear": { "chance": 50, "min": 1, "max": 1 },
            "completion": { "chance": 100, "min": 1, "max": 1 },
            "extra": { "chance": 5, "min": 1, "max": 1 },

            // When a dungeon is at 100 percent, which opens the reward chest for the whole dungeon. Estimates, the client only has the lines of the list.
            // bossWeight: percent for each boss, the ordinary enemies are the rest. enemyShare: how many percent of them have to be defeated.
            // secretMinutes: the secret encounter only appears if everything is done in this time after the first fight began, 0 is without a limit.
            // gatherMinutes: if all bosses are defeated and nobody finds the missing enemies for so long, some of them come to the place of the last boss. The original had
            // nothing like it, 0 switches it off.
            "progress": { "bossWeight": 18, "enemyShare": 80, "secretMinutes": 30, "secretMinutesByMap": { "1001": 45, "1011": 45 }, "gatherMinutes": 0 },

            // sureGear: raids where every boss has equipment for everybody, whatever the chance under gear.
            // sureAfter: in the other raids, after so many bosses without equipment the next one has some for certain. 0 switches it off. The number is an estimate.
            // classLimits: too many of one class in a raid lower their chance of equipment. newPieces: so often, in percent, only pieces the player does not have yet.
            "fairness": { "sureGear": [1048, 1050, 1056, 1057], "sureAfter": 4, "classLimits": true, "newPieces": 75 },

            // Tokens for everybody from each boss of the hardest difficulty. 60 is documented for the first raids, the other number is an estimate.
            "tokens": { "dungeon": 10, "raid": 60 },

            // Other enemies for which the client lists loot: one item of that list.
            "listed": { "chance": 30, "min": 1, "max": 1 },

            // Outside of dungeons. Chances in percent for ordinary enemies, elites and bosses. All numbers are estimates.
            // packages: food or materials for the crafts, open them in the bag. specials: a material that only the enemies of one map have.
            // gear: green or blue equipment up to mostItemLevel. A boss has a piece for everybody once a day, afterwards the chance of an elite counts.
            // worthElite, worthBoss: experience and money compared with an ordinary enemy.
            // World bosses pay once a week: worldRare is the chance of a rare find such as a mount,
            // worldGear of equipment up to worldItemLevel.
            "field": {
                "packages": { "ordinary": 10, "elite": 30, "boss": 100 },
                "gear": { "ordinary": 0.5, "elite": 8, "boss": 100 },
                "specials": 3, "mostItemLevel": 50, "worthElite": 3, "worthBoss": 10,
                "worldRare": 2, "worldGear": 10, "worldItemLevel": 230
            },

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
