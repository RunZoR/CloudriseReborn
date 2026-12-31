namespace CloudriseReborn;

/// <summary>
/// Effects that last for a while, on players and enemies. Which skill gives which one, how long and what it changes comes from the client's
/// tables. Most of the special ones run in scripts of the original server. Those are only shown so far.
/// </summary>
sealed class Buffs(Action<long, object?[]> toOwnersMap)
{
    /// <summary>Client messages: a buff begins or changes (same uid), a buff ends.</summary>
    public const int Begin = 567, End = 612;
    // Properties a buff can change, the ones the server calculates with
    public const string Guard = "prop_num_result_skill_def", Armor = "prop_num_result_npc_def_reduce", LessHealing = "prop_num_result_be_heal_reduce",
        MoreHealing = "prop_num_eadd_be_heal", CriticalChance = "prop_num_eadd_cri", CriticalRate = "prop_num_rat_cri", CriticalBonus = "prop_num_eadd_cri_mul", CriticalHealing = "prop_num_eadd_cri_mul_heal", CriticalLevel = "prop_num_erat_pcri_lv",
        Healing = "prop_num_eadd_heal", MoreHealth = "prop_num_erat_hp_max"; // how much better he heals others, how much more health he has
    /// <summary>What the passives of the ways of fighting give (see <see cref="Groundwork"/>): attack of everybody, of tanks and of healers in a full set for them, threat of tanks and in general, and how
    /// much less the enemies of the world do to somebody.</summary>
    public const string EveryAttack = "prop_num_sys_ad", TanksAttack = "prop_num_add_tank_damage", HealersAttack = "prop_num_add_heal_damage", TanksThreat = "prop_num_add_threat_tank",
        ThreatShare = "prop_combat_threat_mul_system_modify", AgainstWorld = "prop_num_eadd_def", MoreArmour = "prop_num_eadd_extra_def";
    static readonly string[] Speed = ["prop_num_erat_speed", "prop_num_eadd_speed", "prop_num_add_speed", "prop_num_sys_speed"], Slower = ["prop_num_erat_speed_slow", "prop_num_eadd_speed_slow", "prop_num_sys_speed_slow"];
    // Kinds of control as bits, from the client's combat_crowd_control
    const int Slowed = 1 | 32, Helpless = 2 | 64 | 4 | 512 | 1024 | 2048 | 4096, Rooted = 8 | 128;

    /// <summary>
    /// What a class does for everybody in its group: six signs over the group window, bright as long as somebody of the class is there (addons/RaidGrid/RaidGrid_LimitBreakSkill of the
    /// client, which says who gives what and how much). 6 and 9 are one class in two versions. The changes only count where the row of the buff has none of its own.
    /// </summary>
    public static readonly (int Buff, int[] From, Combat.Change[] Changes)[] OfCompany =
    [
        (1557, [1, 6, 9], [new("prop_num_erat_pd", 0.01, [])]), (1558, [3, 7], [new("prop_num_erat_md", 0.01, []), new(Healing, 0.01, [])]), (1556, [0, 6, 9], [new(MoreHealth, 0.03, [])]),
        (1559, [2, 4], [new(CriticalChance, 0.01, [])]), (1560, [5], [new(CriticalBonus, 0.03, [])]), (1561, [7, 8], [new(MoreHealing, 0.03, [])]),
    ];

    /// <summary>A golden shell for a while, nothing can stop him, nothing hurts him, no blow makes him flinch, nothing breaks his shell: levels, the highest one counts.</summary>
    public const string Golden = "prop_combat_endure_force_buff", Unstoppable = "prop_combat_state_unstoppable_lv", Invincible = "prop_base_invincible_buff", Steady = "prop_combat_immune_heavy_hit_buff", Locked = "prop_combat_endure_lock";
    /// <summary>Nobody sees him, see <see cref="Fight.IsHidden"/>.</summary>
    public const string Stealth = "prop_base_stealth";
    /// <summary>A tank uses one of the skills that keep something off. Some blows of bosses do more to a tank without one.</summary>
    public const string Mitigation = "prop_base_mitigation";
    /// <summary>Immune to a kind of control, up to a level (immune_prop__crowd_control_map in combat/module/buff).</summary>
    static readonly (string Prop, int Control)[] Immune = [("prop_combat_slow_down_immune_lv", 1 | 32), ("prop_combat_stun_immune_lv", 2 | 64), ("prop_combat_freeze_immune_lv", 4),
        ("prop_combat_immobilize_immune_lv", 8 | 128), ("prop_combat_silence_immune_lv", 16 | 256), ("prop_combat_sleep_immune_lv", 512 | 1024), ("prop_combat_charm_immune_lv", 2048 | 4096)];
    /// <summary>
    /// What a lasting effect of a buff or passive changes. 11 names its property, the others stand for one (combat/default/duration_effect.share): 1 to 6 and 18 make immune to a kind
    /// of control, 7 to hard blows, 8 is a golden shell, 9 nothing stops him, 10 nothing hurts him, 12 hides him, 14 a tank keeps something off, 16 takes all of the damage, 19 nothing breaks his shell.
    /// </summary>
    public static string ImmuneTo(int type) => EffectOf(type)!.Value.Prop;
    public static (string Prop, double Usual)? EffectOf(int type) => type switch
    {
        >= 1 and <= 6 => (Immune[type - 1].Prop, 1), 18 => (Immune[6].Prop, 1), 7 => (Steady, 1), 8 => (Golden, 1), 9 => (Unstoppable, 1), 10 => (Invincible, 9), 12 => (Stealth, 1), 14 => (Mitigation, 1), 16 => (Guard, 1), 19 => (Locked, 1), _ => null,
    };

    // Values are what the client's script of the buff wants to know.
    public sealed record Active(long Uid, int Tid, int Stack, long From, long Ends, int Time, LuaTable? Values)
    {
        /// <summary>Only what takes it for good ends it before its time, nobody can drive it out.</summary>
        public bool Fixed { get; init; }
        public double Shield;
        public long[] Next = []; // when each of its beats comes, 0 for never again
    }
    public static Combat.Buff? KindOf(int tid) => Mounts.BuffOf(tid) ?? Gestures.BuffOf(tid) ?? Combat.BuffOf(tid) ?? Cooking.BuffOf(tid) ?? Treasures.BuffOf(tid);
    /// <summary>Told about every buff that has ended, also without a program of its own: whose, which one.</summary>
    public Action<long, int>? Gone;
    readonly Dictionary<long, List<Active>> _all = [];
    long _lastUid;
    internal static long Now => DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();

    /// <summary>For the programs of the skills (see <see cref="Fight"/>): a buff has begun or changed, with what it was before. A buff has ended, and why.</summary>
    public Action<long, Active, Active?>? Changed;
    public Action<long, Active, int>? Ended;
    /// <summary>A kind of control did not get through: whose, which buff, from whom, and why in the number the client has a word for.</summary>
    public Action<long, int, long, long>? Refused;
    /// <summary>What the shields of somebody are worth has changed: whose, before and now.</summary>
    public Action<long, double, double>? Shielded;
    /// <summary>The buffs that take the control from somebody have changed.</summary>
    public Action<long>? Holds;
    /// <summary>What the passives of whoever gives a buff make of it.</summary>
    public Func<long, int, Combat.Buff, Combat.Buff>? Adjust;
    /// <summary>
    /// Why a buff ends, in the numbers its program goes by (OnBuffEnd, combat/module/buff of the client): somebody takes it, or takes it for good, it is driven out or he is freed, its
    /// time is over, another one comes in its place, he falls, he leaves the map, he puts it away by hand. A rune of a Summoner that is taken comes back after a while, one that
    /// is taken for good does not.
    /// </summary>
    public const int Taken = 0, ForGood = 1, DrivenOut = 2, OverInTime = 3, Replaced = 4, Falls = 5, Leaves = 6, ByHand = 7;

    /// <summary>Gives the buff, or renews the one that is there. How one meets another is in combat/module/buff of the client, see <see cref="Combat.Buff"/>.</summary>
    /// <param name="own">An enemy does it to himself: he steps out of reach and does nothing meanwhile, however little can hold him otherwise.</param>
    public Active? Give(long owner, int tid, int stack, int time, long from, LuaTable? values = null, bool stays = false, bool own = false)
    {
        if (KindOf(tid) is not { } kind) return null;
        if (Adjust is not null) kind = Adjust(from, tid, kind);
        if (time <= 0) time = kind.Time;
        long ends = time > 0 ? Now + time : 0;
        var there = AllOf(owner);
        if (kind.Unless is { } never && there.Any(b => never.Contains(b.Tid))) return null;
        if (kind.Control != 0 && !own && Resists(owner, kind) is not 0 and var why) { Refused?.Invoke(owner, tid, from, why); return null; }
        var old = kind.Meets switch { 2 => null, 0 => there.FirstOrDefault(b => b.Tid == tid && b.From == from), _ => there.FirstOrDefault(b => b.Tid == tid) };
        if (old is not null && kind.Meets is 3 or 4)
        {
            if (kind.Meets == 4 && old.Ends >= Now + time) return old;
            Alter(owner, old.Uid, 0, why: Replaced);
            old = null;
        }
        if (old is null && kind.Group is { } group && AllOf(owner).FirstOrDefault(b => KindOf(b.Tid)?.Group == group) is { } rival)
        {
            if (KindOf(rival.Tid)!.Rank is var rank && (rank > kind.Rank || rank == kind.Rank && kind.Holds)) return null;
            Alter(owner, rival.Uid, 0, why: Replaced);
        }
        if (!_all.TryGetValue(owner, out var list)) _all[owner] = list = [];
        bool renews = old is null || !kind.Keeps && old.Ends != 0 && (ends == 0 || old.Ends < ends);
        var now = new Active(old?.Uid ?? ++_lastUid, tid, Math.Clamp((old?.Stack ?? 0) + Math.Max(1, stack), 1, Math.Max(1, kind.Stacks)), old?.From ?? from, renews ? ends : old!.Ends, renews ? Math.Max(0, time) : old!.Time, old is null ? values : old.Values) { Fixed = old?.Fixed ?? stays };
        now.Shield = old?.Shield ?? 0;
        now.Next = old?.Next ?? [.. (kind.Beats ?? []).Select(b => Now + b.First)];
        if (old is null) list.Add(now); else list[list.FindIndex(b => b.Uid == old.Uid)] = now;
        if (kind.Shown) toOwnersMap(owner, Message(owner, now));
        Changed?.Invoke(owner, now, old);
        if (kind.Control != 0) Holds?.Invoke(owner);
        // Whoever cannot be held any more is free at once.
        if (kind.Changes.Any(c => c.Prop is Unstoppable or Invincible || Immune.Any(i => i.Prop == c.Prop)))
            foreach (var b in AllOf(owner)) if ((!own || b.Uid != now.Uid) && KindOf(b.Tid) is { Control: not 0 } held && Resists(owner, held) != 0) Alter(owner, b.Uid, 0, why: DrivenOut);
        return ByUid(owner, now.Uid);
    }

    // What the client writes over somebody who cannot be held (combat/module/buff): nothing hurts him, nothing slows him, nothing stops him. The rest belongs to the kinds of control in the order of Immune.
    public const long Untouchable = 5562495510899039965, NeverSlower = -4858710311099341131, Unstopped = -6616111925580727349;
    static readonly long[] Reasons = [NeverSlower, 8282198387922246303, -8472979340244804061, 5686638157863015661, 4492621962913769504, -6422477040153190401, 722841870499797382];

    /// <summary>Why a kind of control does not get through to somebody, 0 if it does.</summary>
    long Resists(long owner, Combat.Buff kind)
    {
        int level = Math.Max(1, kind.Grade);
        if (LevelOf(owner, Invincible) >= level) return Untouchable;
        if (LevelOf(owner, Unstoppable) >= level && level < 2) return (kind.Control & ~Slowed) == 0 ? NeverSlower : Unstopped;
        return Array.FindIndex(Immune, i => (kind.Control & i.Control) != 0 && LevelOf(owner, i.Prop) >= level) is >= 0 and var at ? Reasons[at] : 0;
    }

    public Active? Find(long owner, int tid, long from = 0) => _all.GetValueOrDefault(owner, []).Find(b => b.Tid == tid && (from == 0 || b.From == from));
    public Active? ByUid(long owner, long uid) => _all.GetValueOrDefault(owner, []).Find(b => b.Uid == uid);
    public Active[] AllOf(long owner) => [.. _all.GetValueOrDefault(owner, [])];

    /// <summary>Changes the stacks or the time of a buff that is there, with 0 it lasts for ever. Without stacks it ends.</summary>
    public void Alter(long owner, long uid, int? stack = null, int? time = null, int why = Taken)
    {
        if (!_all.TryGetValue(owner, out var list) || list.FindIndex(b => b.Uid == uid) is not (>= 0 and var at)) return;
        if (stack <= 0) { Take(owner, list, b => b.Uid == uid && !(b.Fixed && why is Taken or DrivenOut or Replaced), why); return; }
        var old = list[at];
        var now = old with { Stack = stack ?? old.Stack, Time = time ?? old.Time, Ends = time is { } ms ? ms > 0 ? Now + ms : 0 : old.Ends };
        (now.Shield, now.Next) = (old.Shield, old.Next);
        list[at] = now;
        if (KindOf(old.Tid)!.Shown) toOwnersMap(owner, Message(owner, now));
        Changed?.Invoke(owner, now, old);
        if (KindOf(old.Tid)!.Control != 0) Holds?.Invoke(owner);
    }

    /// <summary>Takes so many stacks away, 0 for all of them.</summary>
    public void Lose(long owner, int tid, int stacks, long from = 0, int why = Taken)
    {
        foreach (var b in AllOf(owner))
            if (b.Tid == tid && (from == 0 || b.From == from)) Alter(owner, b.Uid, stacks <= 0 ? 0 : b.Stack - stacks, why: why);
    }

    // Without a time a buff stays until it is taken away.
    // The seventh value makes the client run the buff's own script. Flying, for one, happens only there.
    static object?[] Message(long owner, Active b) =>
        [Begin, owner, new LuaTable(), b.Values ?? new LuaTable(), b.Time, b.Ends, KindOf(b.Tid)!.Script, 0, b.From, b.Stack, b.Tid, b.Uid];

    /// <summary>What a player who arrives has to know about this actor.</summary>
    public object?[][] Of(long owner) => [.. _all.GetValueOrDefault(owner, []).Where(b => KindOf(b.Tid)!.Shown).Select(b => Message(owner, b))];

    /// <summary>The beats that have come since the last call: whose buff, who gave it, which one.</summary>
    public List<(long Owner, long From, int Tid, Combat.Beat Beat)> Due()
    {
        long now = Now;
        var due = new List<(long, long, int, Combat.Beat)>();
        foreach (var (owner, list) in _all)
            foreach (var b in list)
                for (int i = 0; i < b.Next.Length; i++)
                    while (b.Next[i] > 0 && b.Next[i] <= now && (b.Time == 0 || b.Next[i] <= b.Ends))
                    {
                        var beat = KindOf(b.Tid)!.Beats![i];
                        due.Add((owner, b.From, b.Tid, beat));
                        b.Next[i] = beat.Every > 0 ? b.Next[i] + Math.Max(100, beat.Every) : 0;
                    }
        return due;
    }

    /// <summary>A shield is carried by a buff. All of one owner together are worth at most as much as its health.</summary>
    public void Protect(long owner, int tid, double amount, double most, long from)
    {
        double was = ShieldOf(owner);
        amount = Math.Min(Math.Round(amount), Math.Floor(most) - was);
        if (amount < 1) return;
        Give(owner, tid, 1, 0, from);
        if (_all.GetValueOrDefault(owner, []).Find(b => b.Tid == tid && b.From == from) is { } b) b.Shield += amount;
        Shielded?.Invoke(owner, was, ShieldOf(owner));
    }

    /// <summary>A program makes the shield of a buff thicker or thinner.</summary>
    public void Reshield(long owner, Active buff, double by)
    {
        double was = ShieldOf(owner);
        buff.Shield = Math.Max(0, buff.Shield + by);
        Shielded?.Invoke(owner, was, ShieldOf(owner));
    }

    public double ShieldOf(long owner) => _all.GetValueOrDefault(owner, []).Sum(b => b.Shield);

    /// <summary>The shields take the damage, the oldest first, and end when they are used up. Returns what each has taken.</summary>
    public (int Tid, long From, double Amount)[] Absorb(long owner, double damage)
    {
        if (!_all.TryGetValue(owner, out var list)) return [];
        double was = ShieldOf(owner);
        var taken = new List<(int, long, double)>();
        foreach (var b in list.Where(b => b.Shield > 0).ToArray())
        {
            double part = Math.Min(b.Shield, damage);
            if (part <= 0) break;
            b.Shield -= part;
            damage -= part;
            taken.Add((b.Tid, b.From, part));
            if (b.Shield <= 0) Take(owner, list, x => x == b);
        }
        if (taken.Count > 0) Shielded?.Invoke(owner, was, ShieldOf(owner));
        return [.. taken];
    }

    /// <summary>Ends what is over. Returns whose buffs have changed.</summary>
    public long[] Expire()
    {
        long now = Now;
        var changed = new List<long>();
        foreach (var (owner, list) in _all.ToArray())
            if (Take(owner, list, b => b.Time > 0 && b.Ends <= now, OverInTime)) changed.Add(owner);
        return [.. changed];
    }

    /// <summary>Ends one buff if its time is over, for whoever waits for it to the moment.</summary>
    public void Expire(long owner, long uid) { if (ByUid(owner, uid) is { Time: > 0 } b && b.Ends <= Now + 1) Alter(owner, uid, stack: 0, why: OverInTime); }

    public void Clear(long owner, int why = Leaves) { _sheltered.Remove(owner); if (_all.TryGetValue(owner, out var list)) Take(owner, list, _ => true, why); }
    /// <summary>He falls. What belongs to him for ever stays: runes, stances, the marks of his passives (die_clean in the tables).</summary>
    public void Fall(long owner) { _sheltered.Remove(owner); if (_all.TryGetValue(owner, out var list)) Take(owner, list, b => KindOf(b.Tid) is not { Outlives: true }, Falls); }

    readonly Dictionary<long, double> _sheltered = [];

    /// <summary>A program makes somebody invulnerable without a buff (SetInvincibleLevel), a boss that rises into the air for example. 0 ends it.</summary>
    public void Shelter(long owner, double level) { if (level > 0) _sheltered[owner] = level; else _sheltered.Remove(owner); }

    /// <summary>Its fight is over: what it gave to others and what has no end of its own goes with it.</summary>
    public void Release(long from) { foreach (var (owner, list) in _all.ToArray()) if (owner != from) Take(owner, list, b => b.From == from && b.Time == 0, Leaves); }
    public void Remove(long owner, int tid, int why = Taken) { if (_all.TryGetValue(owner, out var list)) Take(owner, list, b => b.Tid == tid, why); }
    /// <summary>Which buff has this uid, 0 for none.</summary>
    public int TidOf(long owner, long uid) => _all.GetValueOrDefault(owner, []).Find(b => b.Uid == uid)?.Tid ?? 0;

    bool Take(long owner, List<Active> list, Func<Active, bool> which, int why = Taken)
    {
        var gone = list.Where(which).ToArray();
        double shield = gone.Sum(b => b.Shield);
        foreach (var b in gone)
        {
            list.Remove(b);
            if (KindOf(b.Tid)!.Shown) toOwnersMap(owner, [End, owner, b.Uid]);
        }
        if (list.Count == 0 && _all.GetValueOrDefault(owner) == list) _all.Remove(owner);
        if (Ended is not null) foreach (var b in gone) Ended(owner, b, why);
        if (gone.Any(b => KindOf(b.Tid)!.Control != 0)) Holds?.Invoke(owner);
        if (shield > 0) Shielded?.Invoke(owner, ShieldOf(owner) + shield, ShieldOf(owner));
        if (Gone is not null) foreach (var b in gone) Gone(owner, b.Tid);
        return gone.Length > 0;
    }

    public bool Has(long owner, int tid) => _all.TryGetValue(owner, out var list) && list.Any(b => b.Tid == tid && (b.Time == 0 || b.Ends > Now));

    /// <summary>The condition of an effect: nobody who has the buff, below 0 only those who have it.</summary>
    public bool Allows(long owner, int unless) => unless == 0 || Has(owner, Math.Abs(unless)) == unless < 0;

    /// <summary>What passives change, for as long as the player is in the world.</summary>
    public readonly Dictionary<long, Combat.Change[]> Always = [];
    /// <summary>What the programs of the skills change at the moment, on players and enemies.</summary>
    public readonly Dictionary<long, (string Prop, double Value)[]> Scoped = [];

    IEnumerable<double> Values(long owner, string prop) => Always.GetValueOrDefault(owner, []).Where(c => c.Prop == prop).Select(c => c.Value)
        .Concat(Scoped.GetValueOrDefault(owner, []).Where(c => c.Prop == prop).Select(c => c.Value)).Concat(Lasting(owner, prop));
    IEnumerable<double> Lasting(long owner, string prop) => _all.GetValueOrDefault(owner, []).SelectMany(b => KindOf(b.Tid)!.Changes.Where(c => c.Prop == prop)
        .Select(c => c.Value * (c.Steps.Length == 0 ? b.Stack : c.Steps[Math.Min(b.Stack, c.Steps.Length) - 1])));
    public double Sum(long owner, string prop) => Values(owner, prop).Sum();
    /// <summary>All changes of everything together, for whoever needs many of them at once.</summary>
    public Dictionary<string, double> Sums(long owner)
    {
        var all = new Dictionary<string, double>();
        void Add(string prop, double value) => all[prop] = all.GetValueOrDefault(prop) + value;
        foreach (var c in Always.GetValueOrDefault(owner, [])) Add(c.Prop, c.Value);
        foreach (var (prop, value) in Scoped.GetValueOrDefault(owner, [])) Add(prop, value);
        foreach (var b in _all.GetValueOrDefault(owner, [])) foreach (var c in KindOf(b.Tid)!.Changes) Add(c.Prop, c.Value * (c.Steps.Length == 0 ? b.Stack : c.Steps[Math.Min(b.Stack, c.Steps.Length) - 1]));
        return all;
    }
    /// <summary>Of several levels the highest one counts.</summary>
    public double LevelOf(long owner, string prop) => Math.Max(Values(owner, prop).DefaultIfEmpty(0).Max(), prop == Invincible ? _sheltered.GetValueOrDefault(owner) : 0);
    public bool Any(long owner, string prop) => LevelOf(owner, prop) > 0;
    /// <summary>What is left of a damage: several guards each take their share of the rest.</summary>
    public double Through(long owner) => Values(owner, Guard).Aggregate(1.0, (left, v) => left * (1 - Math.Clamp(v, 0, 1)));
    public double SpeedOf(long owner) => Math.Clamp(1 + Speed.Sum(p => Sum(owner, p)) - Slower.Sum(p => Sum(owner, p)), 0.1, 3);
    double Layers(long owner, double own, string name) => Might.Layers(p => Sum(owner, p), own, name);
    /// <summary>How well somebody heals, 1 is normal.</summary>
    public double HealingOf(long owner) => Math.Max(0, Layers(owner, 1, "heal") * Layers(owner, 1, "heal_extra") * (1 + Sum(owner, "prop_num_compute_heal")) * (1 + Sum(owner, "prop_num_compute_heal_extra")));
    /// <summary>How well somebody can be healed. Whatever makes it harder takes its share of the rest, like the guards.</summary>
    public double HealedOf(long owner) => Math.Max(0, Layers(owner, 1, "be_heal")) * Values(owner, LessHealing).Aggregate(1.0, (left, v) => left * (1 - Math.Clamp(v, 0, 1)));
    /// <summary>How much stronger an enemy hits, for players see <see cref="Stats.With"/>. What it hits with is not known, so of physical and magical attack the one counts that has changed more.</summary>
    public double AttackOf(long owner)
    {
        double physical = Layers(owner, 1, "pd"), magical = Layers(owner, 1, "md");
        return Math.Max(0.1, (Math.Abs(physical - 1) >= Math.Abs(magical - 1) ? physical : magical) * Layers(owner, 1, "ad"));
    }

    /// <summary>Whether one of these kinds of control (bits) holds somebody.</summary>
    public bool Under(long owner, int control) => _all.TryGetValue(owner, out var list) && list.Any(b => (KindOf(b.Tid)!.Control & control) != 0);
    public bool IsHelpless(long owner) => Under(owner, Helpless);
    public bool IsRooted(long owner) => Under(owner, Rooted);
    public bool IsSlowed(long owner) => Under(owner, Slowed);
}
