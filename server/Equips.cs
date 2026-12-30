namespace CloudriseReborn;

/// <summary>
/// The values of a piece of equipment. They are drawn by the rules of the client's own script share/item_logic/equipment_generate
/// from its tables equip_pool and equip_rand_mother.
/// </summary>
static class Equips
{
    /// <summary>What a piece of equipment brings into the draw. Keys choose which values of a pool it may get.</summary>
    public sealed record Kind(int Class, int Quality, bool Pvp, int Level, int Vocations, string[] BasicKeys, string[] RandomKeys);
    /// <summary>Basic and Random are pools, the depths how many groups of them count.</summary>
    public sealed record Mother(int BasicDepth, string? Basic, int RandomDepth, string? Random);
    public sealed record Pool(bool FixedFirst, Dictionary<string, Group> Groups);
    /// <summary>Fixed groups come by weight, the others are drawn. Times is the number of values one group gives.</summary>
    public sealed record Group(bool Fixed, int Weight, int Times, bool Distinct, Entry[] Entries);
    /// <summary>One possible value. Share: how much of Times it takes. Curve: its size for each level.</summary>
    public sealed record Entry(string Prop, int Share, int Weight, int Vocations, int Qualities, string Key, int Curve);

    /// <summary>A drawn value, with everything the client needs to find it again in its own table.</summary>
    public sealed record Value(string Prop, double Amount, double Part, string Pool, string Group, string Key, int Vocations, int Qualities)
    {
        /// <summary>Bonus: what strengthening adds.</summary>
        public LuaTable ToLua(double bonus = 0) => new LuaTable(Prop, Amount, bonus == 0 ? 0L : bonus, Part).Set(6, Pool).Set(7, Group).Set(8, Key).Set(9, (long)Vocations).Set(10, (long)Qualities);
        public LuaTable Save() => new(Prop, Amount, Part, Pool, Group, Key, (long)Vocations, (long)Qualities);
        public static Value? From(object? o) => o is LuaTable { Array: [string prop, var amount, var part, string pool, string group, string key, long voc, long qual] }
            ? new(prop, Number(amount), Number(part), pool, group, key, (int)voc, (int)qual) : null;
        static double Number(object? o) => o switch { double d => d, long n => n, _ => 0 };
    }

    /// <summary>
    /// Mixed: values that are another one for each kind of fighter (prop_mastery), as "prop_num_add_*" and the share of the amount. Kinds of fighter:
    /// 1 physical, 2 magical, 3 tank, 4 healer. Fighters: which one a class is with each of its masteries.
    /// </summary>
    sealed record File(Dictionary<int, Kind> Kinds, Dictionary<string, Mother> Mothers, Dictionary<string, Pool> Pools, Dictionary<int, double[]>[] Curves,
        Dictionary<string, Dictionary<int, Dictionary<string, double>>> Mixed, Dictionary<int, int[]> Fighters);
    static readonly File Data = Content.Load<File>("equips.json");

    public static IReadOnlyCollection<int> All => Data.Kinds.Keys;
    /// <summary>Whether a value changes the attributes of a character here. Those against players and demons do not yet.</summary>
    public static bool Stats(string prop) => prop is CloudriseReborn.Stats.PveAttack or EnchantMain || prop.StartsWith("prop_num_add_") || Data.Mixed.ContainsKey(prop);
    /// <summary>An enchantment that raises the main attribute.</summary>
    const string EnchantMain = "prop_num_enchant_main";
    /// <summary>1 physical, 2 magical, 3 tank, 4 healer. Mastery from 0.</summary>
    public static int FighterOf(int vocation, int mastery) => Data.Fighters.GetValueOrDefault(vocation)?.ElementAtOrDefault(mastery) ?? 0;
    public static IReadOnlyCollection<string> Mixed => Data.Mixed.Keys;

    /// <summary>What a value on a piece means for a class and its mastery, by the rules of the client's ConvertMainPropToRealProp. Nothing if this kind of fighter gets nothing from it.</summary>
    public static IEnumerable<(string Prop, double Amount)> Real(string prop, double amount, int vocation, int mastery)
    {
        // "main" stands for the main attribute of the class. The numbered ones are for a group of classes that have the same.
        if (prop == EnchantMain || prop.StartsWith("prop_num_add_main", StringComparison.Ordinal)) return [(Combat.MainOf(vocation, mastery), amount)];
        if (!Data.Mixed.TryGetValue(prop, out var all)) return [(prop, amount)];
        return all.GetValueOrDefault(FighterOf(vocation, mastery))?.Select(p => (p.Key, amount * p.Value)) ?? [];
    }
    public static Kind? Of(int tid) => Data.Kinds.GetValueOrDefault(tid);
    public static string MotherKey(int tid, int equipClass, int quality, bool pvp) => $"{(pvp ? "pvp" : "pve")}_{((long)(tid >> 24) << 16 | (uint)equipClass) << 16 | (uint)quality}";

    public static (Value[] Basic, Value[] Random) Draw(int tid)
    {
        if (Of(tid) is not { } k || Data.Mothers.GetValueOrDefault(MotherKey(tid, k.Class, k.Quality, k.Pvp)) is not { } m) return ([], []);
        return (Draw(k, m.Basic, m.BasicDepth, k.BasicKeys), Draw(k, m.Random, m.RandomDepth, k.RandomKeys));
    }

    // The client also has pieces that never get a value: outfits, test pieces and a few sets without keys.
    static bool HasValues(int tid, Kind k) => Data.Mothers.GetValueOrDefault(MotherKey(tid, k.Class, k.Quality, k.Pvp))?.Basic is { } name && Data.Pools.GetValueOrDefault(name) is { } pool
        && pool.Groups.Values.SelectMany(g => g.Entries).Any(e => Fits(e, k, k.BasicKeys) && Data.Curves[e.Curve].ContainsKey(k.Level));
    static bool Fits(Entry e, Kind k, string[] keys) => (e.Vocations & k.Vocations) != 0 && (e.Qualities & 1 << k.Quality) != 0 && (e.Key == "" || keys.Contains(e.Key));

    // Equipment for characters by item level: with values, not for fights against players, and not one of the client's test pieces.
    static readonly Lazy<SortedDictionary<int, int[]>> ByLevel = new(() => new(Data.Kinds
        .Where(k => !k.Value.Pvp && k.Value.Quality <= 5 && Items.Of(k.Key) is { Slots: not 0 }
            && !Goods.NamesOf(k.Key).Any(n => n.Contains("测试") || n.Contains("Test ", StringComparison.OrdinalIgnoreCase))
            && HasValues(k.Key, k.Value))
        .GroupBy(k => k.Value.Level, k => k.Key).ToDictionary(g => g.Key, g => g.Order().ToArray())));

    /// <summary>
    /// A random piece of this item level for a class, of the best quality there is, every slot equally often. It can be worn at the given
    /// character level: if there is none, a lower item level counts, or with <paramref name="exact"/> one for later. 0 if there is nothing.
    /// </summary>
    public static int Piece(int itemLevel, int vocation, int level, bool exact = false, Func<int, bool>? fits = null)
    {
        static int Any(IEnumerable<int> from)
        {
            var best = from.GroupBy(k => Data.Kinds[k].Quality).MaxBy(g => g.Key)?.GroupBy(k => Items.Of(k)!.Slots).ToArray();
            if (best is null) return 0;
            int[] slot = [.. best[Random.Shared.Next(best.Length)]];
            return slot[Random.Shared.Next(slot.Length)];
        }
        foreach (var (_, all) in ByLevel.Value.Where(l => exact ? l.Key == itemLevel : l.Key <= itemLevel).Reverse())
        {
            int[] mine = [.. all.Where(k => Items.For(k, vocation) && (fits is null || fits(k)))];
            if (Any(mine.Where(k => Items.Of(k)!.Level <= level)) is not 0 and var tid) return tid;
            if (exact) return Any(mine);
        }
        return 0;
    }

    /// <summary>All pieces of exactly this item level that characters can get.</summary>
    public static int[] Worth(int itemLevel) => ByLevel.Value.GetValueOrDefault(itemLevel, []);

    public static int FromPool(IEnumerable<int> pool, int vocation, int tier)
    {
        var choices = pool.Where(id => Items.For(id, vocation) && Of(id) is { Pvp: false } k && k.Level == tier && HasValues(id, k)).ToArray();
        return choices.Length == 0 ? 0 : choices[Random.Shared.Next(choices.Length)];
    }

    /// <summary>The highest item level an enemy of the open world has. Grows with the level and ends where the dungeons begin, our own rule.</summary>
    public static int FieldLevel(int level, int most) => (int)Math.Min(most, 10 + 40.0 * (Math.Clamp(level, Levels.First, 73) - Levels.First) / (73 - Levels.First));

    /// <summary>Green (2) or blue (3) equipment that the character can wear, close to the highest item level for the enemy. The other colour if there is none. 0 if there is nothing.</summary>
    public static int FieldPiece(int vocation, int level, int enemy, int quality, int most)
    {
        int top = FieldLevel(Math.Min(level, enemy), most);
        int[] can = [.. ByLevel.Value.Where(l => l.Key <= top).SelectMany(l => l.Value).Where(k => Data.Kinds[k].Quality is 2 or 3 && Items.For(k, vocation) && Items.Of(k)!.Level is >= Levels.First and var need && need <= level)];
        if (can.Any(k => Data.Kinds[k].Quality == quality)) can = [.. can.Where(k => Data.Kinds[k].Quality == quality)];
        if (can.Length == 0) return 0;
        int best = can.Max(k => Data.Kinds[k].Level);
        var slots = can.Where(k => Data.Kinds[k].Level > best - 10).GroupBy(k => Items.Of(k)!.Slots).ToArray();
        int[] slot = [.. slots[Random.Shared.Next(slots.Length)]];
        return slot[Random.Shared.Next(slot.Length)];
    }

    static int Pick<T>(List<T> from, Func<T, int> weight)
    {
        int at = Random.Shared.Next(Math.Max(1, from.Sum(weight))), i = 0;
        while (i < from.Count - 1 && at >= weight(from[i])) at -= weight(from[i++]);
        return i;
    }

    static Value[] Draw(Kind k, string? name, int depth, string[] keys)
    {
        if (name is null || Data.Pools.GetValueOrDefault(name) is not { } pool) return [];
        var ready = pool.Groups.Select(g => (Id: g.Key, Group: g.Value, Entries: Choose(g.Value,
            [.. g.Value.Entries.Where(e => Fits(e, k, keys))])))
            .Where(g => g.Entries.Count > 0).ToArray();
        var taken = new List<(string Id, Group Group, List<Entry> Entries)>();
        void Fixed()
        {
            foreach (var g in ready.Where(g => g.Group.Fixed).OrderByDescending(g => g.Group.Weight)) if (depth > 0) { taken.Add(g); depth--; }
        }
        void Drawn()
        {
            var rest = ready.Where(g => !g.Group.Fixed).ToList();
            while (depth > 0 && rest.Count > 0)
            {
                int i = Pick(rest, g => g.Group.Weight);
                taken.Add(rest[i]);
                rest.RemoveAt(i);
                depth--;
            }
        }
        if (pool.FixedFirst) { Fixed(); Drawn(); } else { Drawn(); Fixed(); }

        var r = new List<Value>();
        foreach (var (id, _, entries) in taken)
            foreach (var e in entries)
            {
                if (Data.Curves[e.Curve].GetValueOrDefault(k.Level) is not [var least, var most]) continue;
                double part = least == most ? 1 : Random.Shared.Next(100, 301) / 1000.0; // new equipment gets 10 to 30 % of the range
                r.Add(new(e.Prop, least + (most - least) * (least == most ? 0 : part), part, name, id, e.Key, e.Vocations, e.Qualities));
            }
        return [.. r];
    }

    /// <summary>Takes values until their shares fill the group. Small shares come first.</summary>
    static List<Entry> Choose(Group g, List<Entry> can)
    {
        var r = new List<Entry>();
        int left = g.Times;
        foreach (var same in can.GroupBy(e => e.Share).OrderBy(s => s.Key))
        {
            var rest = same.ToList();
            while (left > 0 && rest.Count > 0)
            {
                int i = Pick(rest, e => e.Weight);
                r.Add(rest[i]);
                if (g.Distinct) rest.RemoveAt(i);
                left -= Math.Max(1, same.Key);
            }
        }
        return r;
    }
}

/// <summary>
/// The attributes of a character. The names and the values on the equipment come from the client. How they turn into health, attack and so on
/// is our own rule, the original one ran on the server.
/// </summary>
sealed class Stats
{
    // The client's table has health and damage of fighters by level.
    public static double EnemyHealth(int level) => Combat.Fighter(level)[1];
    public static double EnemyDefence(int level) => Combat.Fighter(level)[3];
    public static double EnemyBlow(int level) => Combat.Fighter(level)[0];
    // Share of a slot in the gear level, from the client's equipment_evaluate
    static readonly Dictionary<int, double> SlotShare = new()
    {
        [11] = 2.1, [18] = 0.8, [19] = 0.8, [20] = 0.8, [1] = 1.25, [2] = 1.4, [3] = 1.1, [4] = 1.1, [5] = 1.4, [6] = 1.25, [7] = 1, [17] = 0.9, [21] = 0.9, [8] = 0.8, [9] = 0.8,
    };

    public readonly double Health, Attack, AttackOnPlayers, Healing, Critical, Reduction, Power;
    readonly List<(int Id, double Value, bool Whole)> _shown = [];
    public const double BaseCritical = 0.1;
    /// <summary>Of gems. The client explains it as attack against monsters, so it does not count in a duel.</summary>
    public const string PveAttack = "prop_num_pve_d_pmth";
    /// <summary>Without equipment.</summary>
    public static readonly Stats Bare = new(0, Levels.First, []);

    /// <summary>Healing value on equipment is a third more than the attack in its place (prop_mastery), so it counts that much less. Our own rule, like the 2 for the attack.</summary>
    const double HealingShare = 2 / 1.333;

    /// <summary>Stars: what the Astral Essence adds, by the same names, see <see cref="Astral.Gains"/>. Mastery from 0.</summary>
    public Stats(int vocation, int ownLevel, IEnumerable<(int Slot, int Tid, IEnumerable<Equips.Value> Values)> worn, IReadOnlyDictionary<string, double>? stars = null, int mastery = 0)
    {
        var sum = new Dictionary<string, double>();
        double gear = 0;
        var own = Combat.Fighter(ownLevel);
        string main = Combat.MainOf(vocation, mastery);
        void Count(string prop, double amount)
        {
            foreach (var (real, part) in Equips.Real(prop, amount, vocation, mastery)) sum[real] = sum.GetValueOrDefault(real) + part;
        }
        foreach (var (slot, tid, values) in worn)
        {
            gear += (Equips.Of(tid)?.Level ?? 0) * SlotShare.GetValueOrDefault(slot);
            foreach (var v in values) Count(v.Prop, v.Amount);
        }
        foreach (var (prop, amount) in stars ?? new Dictionary<string, double>()) Count(prop, amount);
        double Of(string name) => sum.GetValueOrDefault("prop_num_add_" + name);
        double attack = Math.Max(Of("pd"), Of("md")), critical = Math.Max(Of("pcri_lv"), Of("mcri_lv")), defence = (Of("pdef_lv") + Of("mdef_lv")) / 2;
        double through = Math.Max(Of("pdef_minus_lv"), Of("mdef_minus_lv"));
        Health = Math.Round(own[2] + Of("vit") * 10 + Of("hp_max"));
        Attack = Math.Round(own[0] * 7 + sum.GetValueOrDefault(main) + attack * 2 + sum.GetValueOrDefault(PveAttack));
        Healing = Math.Round(Attack - attack * 2 + Math.Max(attack * 2, Of("heal_value") * HealingShare));
        AttackOnPlayers = Attack - Math.Round(sum.GetValueOrDefault(PveAttack));
        Critical = Math.Min(0.6, BaseCritical + (critical + Of("luc")) / 5000);
        Reduction = defence / (defence + 2000);
        Power = 1 + (through + Of("skillful_lv")) / 5000;
        double level = Math.Round(gear / 16.4);
        void Show(int id, double v, bool whole = true) => _shown.Add((id, v, whole));
        Show(295, level); Show(296, level); Show(331, level);                                         // gear level
        Show(779, Of("str")); Show(780, Of("agi")); Show(781, Of("tech")); Show(782, Of("spi")); Show(783, Of("luc")); Show(784, Of("vit"));
        Show(788, Attack); Show(791, Attack); Show(792, Healing);                            // attack, healing
        Show(793, Of("pdef_lv")); Show(794, Of("mdef_lv")); Show(797, through); Show(798, through);
        Show(803, Critical, false); Show(313, Of("con_lv") / 5000, false); Show(828, Of("skillful_lv"));
        Show(835, Of("cd_accelerate_lv") / 5000, false);
    }

    /// <summary>What the character window shows under this number, null if it does not.</summary>
    public double? Shown(int id) => _shown.FindIndex(s => s.Id == id) is >= 0 and var at ? _shown[at].Value : null;

    /// <summary>For the owner everything the character window shows, for the others the health and the gear level.</summary>
    public void Add(Props p, bool self)
    {
        if (self)
            foreach (var (id, v, whole) in _shown) if (whole) p.Add(id, (long)Math.Round(v)); else p.Add(id, v);
        else if (Shown(296) is { } gear) p.Add(296, (long)gear);
        p.Add(304, (long)Health); // prop_num_result_hp_max
    }
}
