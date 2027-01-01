namespace CloudriseReborn;

/// <summary>
/// The values of a piece of equipment. They are drawn by the rules of the client's own script share/item_logic/equipment_generate
/// from its tables equip_pool and equip_rand_mother.
/// </summary>
static class Equips
{
    /// <summary>What a piece of equipment brings into the draw. Keys choose which values of a pool it may get.</summary>
    /// <summary>Ways: for which kinds of fighters it is meant, one bit for each of the numbers in <see cref="Combat.Way"/>. 0 if the client does not say.</summary>
    public sealed record Kind(int Class, int Quality, bool Pvp, int Level, int Vocations, string[] BasicKeys, string[] RandomKeys, int Ways = 0);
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

    sealed record File(Dictionary<int, Kind> Kinds, Dictionary<string, Mother> Mothers, Dictionary<string, Pool> Pools, Dictionary<int, double[]>[] Curves);
    static readonly File Data = Content.Load<File>("equips.json");

    public static IReadOnlyCollection<int> All => Data.Kinds.Keys;
    /// <summary>Whether a value changes the attributes of a character here. Those against players and demons do not yet.</summary>
    public static bool Stats(string prop) => prop == CloudriseReborn.Stats.PveAttack || prop.StartsWith("prop_num_add_") || prop.StartsWith("prop_num_multi_") || prop == "prop_num_enchant_main" || Combat.HasMeaning(prop);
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

    /// <summary>Whether the client recommends a piece for this way of fighting of a class, as its tooltip says. True if it says nothing.</summary>
    public static bool Suits(int tid, int vocation, int mastery) => Of(tid) is not { Ways: > 0 and var ways } || (ways >> Combat.WayOf(vocation, mastery).Kind & 1) != 0;

    public static int FromPool(IEnumerable<int> pool, int vocation, int tier)
    {
        var choices = pool.Where(id => Items.For(id, vocation) && Of(id) is { Pvp: false } k && k.Level == tier && HasValues(id, k)).ToArray();
        return choices.Length == 0 ? 0 : choices[Random.Shared.Next(choices.Length)];
    }

    /// <summary>The highest item level an enemy of the open world has: what fits its level, and at the end what the first dungeons ask for. Our own rule.</summary>
    public static int FieldLevel(int level, int most) => Math.Min(most, level < 73 ? Math.Max(10, CloudriseReborn.Stats.Gear(level)) : 50);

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
/// The attributes of a character. The names and the values on the equipment come from the client. How they turn into health, attack and so on ran on the server of the original. Players
/// have measured it, and recordings and the client's table of companions agree with them, see docs/03-Systems/Combat.md.
/// </summary>
sealed class Stats
{
    /// <summary>
    /// The level of equipment somebody of this level has, and what the enemies around him are made for. The client says it for some (lv_templates: level 38 is 2, 64 is 28, 72 is 36, 73 is 40).
    /// From there on it grows much faster in the original, but our enemies outside of dungeons leave no such equipment.
    /// </summary>
    public static int Gear(int level) => Math.Max(1, level - Levels.First + 1) switch { <= 36 and var shown => shown, 37 => 40, var late => Math.Min(60, 50 + (late - 38) * 10 / 35) };

    // The client's table fight_npc_prop: health and blows of simple fighters, by the level of equipment they are made for.
    public static double EnemyHealth(int level) => Combat.Fighter(Gear(level))[1];
    public static double EnemyDefence(int level) => Combat.Fighter(Gear(level))[3];
    public static double EnemyBlow(int level) => Combat.Fighter(Gear(level))[0];

    // What a point is worth
    const double OfConstitution = 20, OfAttack = 5, OfHealing = 5, OfMain = 2, TankHealth = 1.4;
    // How many points of a rating make one percent at the highest level. Up to level 37 it takes less than half of them.
    const double PerStrength = 24, PerCritical = 28.8, PerFocus = 30, PerMastery = 24, PerHaste = 24, PerDefence = 24;
    static double Ease(int level) => 0.47 + 0.53 * Math.Clamp((level - 73) / 36.0, 0, 1);
    /// <summary>What everybody has of the main attribute and of constitution without equipment.</summary>
    static double Born(int level) => 4 + 0.9 * (level - Levels.First + 1);
    static double BornHealth(int level) => Combat.Fighter(Math.Max(1, level - Levels.First + 1))[1] / 4;

    /// <summary>The health of somebody of this level in full equipment of a level: what the pools of the equipment give in constitution on average, up to 125 and from 150 on.</summary>
    public static double Fitting(int level, int gear) => BornHealth(level) + OfConstitution * (Born(level) + Weight(gear));
    /// <summary>How much constitution a full set of this level gives. All other values grow with the level in the same way.</summary>
    static double Weight(int gear) => gear <= 125 ? 4.74 * gear : 10.79 * (gear - 90);
    // Share of a slot in the gear level, from the client's equipment_evaluate
    static readonly Dictionary<int, double> SlotShare = new()
    {
        [11] = 2.1, [18] = 0.8, [19] = 0.8, [20] = 0.8, [1] = 1.25, [2] = 1.4, [3] = 1.1, [4] = 1.1, [5] = 1.4, [6] = 1.25, [7] = 1, [17] = 0.9, [21] = 0.9, [8] = 0.8, [9] = 0.8,
    };

    /// <summary>Mastery: what it adds to the skills the passives of a way of fighting name, a share. Power: a stand-in for all that passives make of the attack where no programs run.</summary>
    public readonly double Health, Attack, AttackOnPlayers, Healing, Critical, Reduction, Power, Haste, Mastery;
    /// <summary>Every piece worn: for which kinds of fighters it is meant, and whether it is for PvP. A full set for the own kind makes tanks and healers stronger (see <see cref="Groundwork"/>).</summary>
    public readonly (int Ways, bool Pvp)[] Pieces;
    /// <summary>How many places there are for equipment that counts.</summary>
    public const int Places = 15;
    readonly List<(int Id, double Value, bool Whole)> _shown = [];
    // What the values are made of, before anything a buff changes, see With
    readonly string _main;
    readonly int _kind;
    readonly double _ease, _force, _strength, _critical, _focus, _evasion, _mastery, _attack, _onMonsters, _heal, _physical, _magical, _armour;
    /// <summary>Of gems. The client explains it as attack against monsters, so it does not count in a duel.</summary>
    public const string PveAttack = "prop_num_pve_d_pmth";
    /// <summary>Without equipment.</summary>
    public static readonly Stats Bare = new(0, Levels.First, []);
    /// <summary>A battle companion: what the client's table says for its level and role, without equipment.</summary>
    public static Stats Ally(double health, double attack, double healing, double defence) => new(health, attack, healing, defence);
    readonly bool _ally;
    const double AllyCritical = 0.05; // of a companion, an estimate
    Stats(double health, double attack, double healing, double defence)
    {
        (_ally, _main, _ease, Pieces, Power) = (true, "agi", 1, [], 1);
        (Health, Attack, AttackOnPlayers, Healing, Critical, Reduction) = (Math.Round(health), Math.Round(attack), Math.Round(attack), Math.Round(healing), AllyCritical, defence);
    }
    /// <summary>A companion has no ratings that would have to be turned into something first, so the buffs work on its values.</summary>
    Might OfAlly(Func<string, double> sum)
    {
        double L(double own, string name) => Might.Layers(sum, own, name);
        double attack = Math.Max(0, Math.Round(L(L(Attack, "pd"), "main") * L(1, "ad")));
        return new(0, attack, attack, Math.Max(0, Math.Round(L(Healing, "heal_value"))), Math.Clamp(L(Critical, "cri"), 0, 1), Math.Max(0, L(Might.UsualBonus, "cri_mul")), Math.Max(0, L(Might.UsualBonus, "cri_mul_heal")), 1, 0, 0,
            Math.Clamp(L(Reduction, "pdef"), -1, 0.95), Math.Clamp(L(Reduction, "mdef"), -1, 0.95), Math.Max(0, 1 + sum("prop_num_compute_ad")) * Math.Max(0, 1 + sum("prop_num_compute_ad_extra")),
            sum("prop_num_result_levitate_mul"), sum("prop_num_combat_dmg_endure"), sum("prop_num_combat_dmg_endure_f"));
    }

    /// <summary>
    /// Stars: what the Astral Essence adds, by the same names, see <see cref="Astral.Gains"/>. Way: the way of fighting, 0 or 1. Most: no piece counts for more than one of this level, 0 for
    /// no limit. The original did that in some dungeons and battlefields (prop_real_max_equip_lv).
    /// </summary>
    public Stats(int vocation, int ownLevel, IEnumerable<(int Slot, int Tid, IEnumerable<Equips.Value> Values)> worn, IReadOnlyDictionary<string, double>? stars = null, double vigour = 1, int way = 0, int most = 0)
    {
        var sum = new Dictionary<string, double>();
        double gear = 0, counted = 0;
        var (main, kind) = Combat.WayOf(vocation, way);
        void Count(string prop, double amount)
        {
            if (prop.StartsWith("prop_num_add_main", StringComparison.Ordinal) || prop == "prop_num_enchant_main") prop = main; // "main" stands for the main attribute of the class
            foreach (var (means, share) in Combat.MeaningOf(prop, kind)) sum[means] = sum.GetValueOrDefault(means) + amount * share;
        }
        var pieces = new List<(int, bool)>();
        foreach (var (slot, tid, values) in worn)
        {
            if (Equips.Of(tid) is { } piece && SlotShare.ContainsKey(slot)) pieces.Add((piece.Ways, piece.Pvp));
            int own = Equips.Of(tid)?.Level ?? 0, real = most > 0 ? Math.Min(own, most) : own;
            gear += own * SlotShare.GetValueOrDefault(slot);
            counted += real * SlotShare.GetValueOrDefault(slot);
            foreach (var v in values) Count(v.Prop, own > real ? v.Amount * Weight(real) / Weight(own) : v.Amount);
        }
        foreach (var (prop, amount) in stars ?? new Dictionary<string, double>()) Count(prop, amount);
        double Of(string name) => sum.GetValueOrDefault("prop_num_add_" + name);
        double born = Born(ownLevel), ease = Ease(ownLevel), force = sum.GetValueOrDefault(main) + born, vitality = Of("vit") + born;
        // The main attribute also gives strength and critical hits, agility a little more of these. Fortune helps to focus.
        bool agile = main == "prop_num_add_agi";
        double strength = Math.Max(Of("pdef_minus_lv"), Of("mdef_minus_lv")) + force * ToStrength(agile), critical = Math.Max(Of("pcri_lv"), Of("mcri_lv")) + force * ToCritical(agile);
        double focus = Of("con_lv") + Of("luc") * 3.125, mastery = Of("skillful_lv"), haste = Of("cd_accelerate_lv");
        double Percent(double rating, double points) => rating / (points * ease * 100);
        double stronger = 1 + Percent(strength, PerStrength), attack = Math.Max(Of("pd"), Of("md")), onMonsters = sum.GetValueOrDefault(PveAttack);
        Health = Math.Round((BornHealth(ownLevel) + OfConstitution * vitality + Of("hp_max")) * (kind == 3 ? TankHealth : 1) * Math.Max(0.1, vigour));
        // The main attribute of healers gives healing instead: the window of the client names no attack under it. A tank gets two thirds, an estimate. In a full set both make up for it by the
        // bonus their passives give for it, so at the highest levels all three are about as strong.
        double byMain = OfMain * force * ToAttack(kind);
        AttackOnPlayers = Math.Round((OfAttack * attack + byMain) * stronger);
        Attack = Math.Round((OfAttack * (attack + onMonsters) + byMain) * stronger);
        Healing = kind == 4 ? Math.Round((OfHealing * Of("heal_value") + OfMain * force) * (1 + (stronger - 1) / 2)) : Attack;
        Critical = Math.Clamp(Percent(critical, PerCritical), 0, 1);
        Reduction = Math.Clamp(Percent((Of("pdef_lv") + Of("mdef_lv")) / 2 + Of("extra_def_lv"), PerDefence), 0, 0.5);
        // Mastery makes some skills of each class stronger, about half of the damage. The passives say which ones, so this half only stands in for them.
        Mastery = Percent(mastery, PerMastery);
        Pieces = [.. pieces];
        double level = Math.Round(gear / 16.4), now = Math.Round(counted / 16.4), over = Math.Max(0, now - 150);
        bool full = pieces.Count(p => p.Item1 == 0 || (p.Item1 >> kind & 1) != 0) >= Places;
        Power = (1 + Mastery / 2) * (!full ? 1 : kind switch { 3 => 1.7 + over * 0.02, 4 => 5 + over * 0.025, _ => 1 }); // the numbers of passive 2 and 3
        (_main, _kind, _ease, _force, _strength, _critical, _focus, _mastery) = (main.Replace("prop_num_add_", ""), kind, ease, force, strength, critical, focus, mastery);
        (_attack, _onMonsters, _heal, _physical, _magical, _armour) = (attack, onMonsters, Of("heal_value"), Of("pdef_lv"), Of("mdef_lv"), Of("extra_def_lv"));
        _evasion = Of("con_res_lv") + (kind == 3 ? Of("luc") * 3.125 : 0); // fortune helps tanks to see through a blow as well
        void Show(int id, double v, bool whole = true) => _shown.Add((id, v, whole));
        double Own(string name) => Of(name) + (main == "prop_num_add_" + name ? born : 0);
        Show(295, level); Show(296, level); Show(331, now);                                           // level of the equipment, and how much of it counts here
        Show(779, Own("str")); Show(780, Own("agi")); Show(781, Own("tech")); Show(782, Own("spi")); Show(783, Of("luc")); Show(784, vitality);
        Show(788, Attack); Show(791, Attack); Show(792, Healing);                                    // attack, healing
        Show(793, Of("pdef_lv")); Show(794, Of("mdef_lv")); Show(797, strength); Show(798, strength);
        Show(803, Critical, false); Show(806, Might.UsualBonus, false); Show(807, Might.UsualBonus, false); Show(828, mastery);
        Show(313, Might.UsualFocus + Percent(focus, PerFocus), false); Show(314, Percent(_evasion, PerFocus), false); Show(799, Reduction, false); Show(800, Reduction, false);
        foreach (int n in (int[])[825, 826, 827]) Show(n, Mastery, false);                            // what mastery adds, for the window and for both kinds of skills it strengthens
        // The program of the cast shortens the wait for the bite by this share, on the client as on the server, so both have to know it (prop_num_rat_fish_time_reduce)
        Show(887, sum.GetValueOrDefault("prop_num_rat_fish_time_reduce"), false);
        Haste = Percent(haste, PerHaste); // told apart from the rest, buffs change it: see Fight.TellHaste
        _original = [Of("pd"), Of("md"), strength, strength, mastery, critical, critical, Of("cri_res_lv"), focus, _evasion, haste, Of("pdef_lv"), Of("mdef_lv"), Health];
    }

    // How much a point of the main attribute gives besides: strength, critical hits, attack
    static double ToStrength(bool agile) => agile ? 0.5 : 0.6;
    static double ToCritical(bool agile) => agile ? 0.4 : 0.3;
    static double ToAttack(int kind) => kind switch { 4 => 0, 3 => 2.0 / 3, _ => 1 };

    /// <summary>The same with what buffs and passives change at the moment. Sum: all changes of a property together.</summary>
    public Might With(Func<string, double> sum)
    {
        if (_ally) return OfAlly(sum);
        double L(double own, string name) => Might.Layers(sum, own, name);
        double Percent(double rating, double points) => rating / (points * _ease * 100);
        string own = _main is "tech" or "spi" ? "m" : "p"; // magical or physical
        bool agile = _main == "agi";
        double main = L(L(_force, "main"), _main), more = main - _force;
        double strong = 1 + L(Percent(L(_strength + more * ToStrength(agile), own + "def_minus_lv"), PerStrength), own + "def_minus");
        double every = L(1, "ad"), trained = 1 + sum(Buffs.TanksAttack) + sum(Buffs.HealersAttack);
        double Attack(double weapon) => Math.Max(0, Math.Round(L(OfAttack * weapon + OfMain * main * ToAttack(_kind), own + "d") * strong * every * trained));
        double armour = Math.Clamp(Percent((L(_physical, "pdef_lv") + L(_magical, "mdef_lv")) / 2 + _armour, PerDefence), 0, 0.5);
        double now = Attack(_attack + _onMonsters);
        return new(main, now, Attack(_attack),
            _kind == 4 ? Math.Round(L(OfHealing * _heal + OfMain * main, "heal_value") * (1 + (strong - 1) / 2)) : Math.Round(now / trained),
            Math.Clamp(L(Percent(L(_critical + more * ToCritical(agile), own + "cri_lv") + L(0, "cri_lv"), PerCritical), "cri") + L(0, own + "cri"), 0, 1),
            Math.Max(0, L(Might.UsualBonus, "cri_mul")), Math.Max(0, L(Might.UsualBonus, "cri_mul_heal")),
            L(Might.UsualFocus + Percent(L(_focus, "con_lv"), PerFocus), "con"), L(Percent(L(_evasion, "con_res_lv"), PerFocus), "con_res"),
            L(Percent(L(_mastery, "skillful_lv"), PerMastery), "skillful"), Math.Clamp(L(armour, "pdef"), -1, 0.95), Math.Clamp(L(armour, "mdef"), -1, 0.95),
            Math.Max(0, 1 + sum("prop_num_compute_ad")) * Math.Max(0, 1 + sum("prop_num_compute_ad_extra")),
            sum("prop_num_result_levitate_mul"), sum("prop_num_combat_dmg_endure"), sum("prop_num_combat_dmg_endure_f"));
    }

    readonly double[] _original = [];
    /// <summary>
    /// The ratings from equipment, stars and level alone, 1914 to 1927: attack, strength, mastery, critical hits, focus, evasion, haste, defence, health. Programs reckon with them, a talent
    /// turns a part of the haste into strength for example (passive/1080023). The client never asks for them.
    /// </summary>
    public double? Original(int id) => id is >= 1914 and <= 1927 && _original.Length > id - 1914 ? _original[id - 1914] : null;

    /// <summary>What the character window shows under this number, null if it does not.</summary>
    public double? Shown(int id) => _shown.FindIndex(s => s.Id == id) is >= 0 and var at ? _shown[at].Value : null;

    /// <summary>For the owner everything the character window shows, for the others the health and the gear level.</summary>
    public void Add(Props p, bool self)
    {
        if (self)
            foreach (var (id, v, whole) in _shown) if (whole) p.Add(id, (long)Math.Round(v)); else p.Add(id, v);
        else foreach (int id in (int[])[295, 296, 331]) if (Shown(id) is { } gear) p.Add(id, (long)gear); // the plate over the name of a target takes 331 or 295, his card 296
        p.Add(304, (long)Health); // prop_num_result_hp_max
    }
}
