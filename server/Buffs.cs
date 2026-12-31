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
    public const string Haste = "prop_combat_cd_add_accelerate", Guard = "prop_num_result_skill_def", Armor = "prop_num_result_npc_def_reduce", LessHealing = "prop_num_result_be_heal_reduce",
        MoreHealing = "prop_num_eadd_be_heal", CriticalChance = "prop_num_eadd_cri", CriticalRate = "prop_num_rat_cri", CriticalBonus = "prop_num_eadd_cri_mul", CriticalLevel = "prop_num_erat_pcri_lv",
        Invincible = "prop_base_invincible_buff", Unstoppable = "prop_combat_state_unstoppable_lv", Enduring = "prop_combat_endure_force_buff", Hidden = "prop_base_stealth",
        PointPause = "prop_num_erat_kp_interval";
    /// <summary>Properties that protect from one kind of control up to a level, and its bits (module/buff, immune_prop__crowd_control_map).</summary>
    public static readonly (string Prop, int Control)[] Immunities = [("prop_combat_slow_down_immune_lv", 33), ("prop_combat_stun_immune_lv", 66), ("prop_combat_freeze_immune_lv", 4), ("prop_combat_immobilize_immune_lv", 136),
        ("prop_combat_silence_immune_lv", 272), ("prop_combat_sleep_immune_lv", 1536), ("prop_combat_charm_immune_lv", 6144)];
    static readonly string[] Speed = ["prop_num_erat_speed", "prop_num_eadd_speed"], Slower = ["prop_num_erat_speed_slow", "prop_num_eadd_speed_slow"], Attack = ["prop_num_rat_pd", "prop_num_erat_ad", "prop_num_erat_pd", "prop_num_erat_md", "prop_num_erat_main"];
    // Kinds of control as bits, from the client's combat_crowd_control
    const int Slowed = 1 | 32, Stunned = 2 | 64, Helpless = 2 | 64 | 4 | 512 | 1024 | 2048 | 4096, Rooted = 8 | 128;

    // Values are what the client's script of the buff wants to know.
    public sealed record Active(long Uid, int Tid, int Stack, long From, long Ends, int Time, LuaTable? Values)
    {
        public double Shield;
        public long[] Next = []; // when each of its beats comes, 0 for never again
    }
    public static Combat.Buff? KindOf(int tid) => Mounts.BuffOf(tid) ?? Gestures.BuffOf(tid) ?? Combat.BuffOf(tid) ?? Cooking.BuffOf(tid) ?? Treasures.BuffOf(tid);
    /// <summary>Told about every buff that has ended, also without a program of its own: whose, which one.</summary>
    public Action<long, int>? Gone;
    readonly Dictionary<long, List<Active>> _all = [];
    long _lastUid;
    static long Now => DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();

    /// <summary>For the programs of the skills (see <see cref="Fight"/>): a buff has begun or changed, with what it was before. A buff has ended, 3 if its time was over.</summary>
    public Action<long, Active, Active?>? Changed;
    public Action<long, Active, int>? Ended;
    /// <summary>What the passives of whoever gives a buff make of it.</summary>
    public Func<long, int, Combat.Buff, Combat.Buff>? Adjust;
    public const int OverInTime = 3;

    /// <summary>Gives the buff, or renews the one that is there.</summary>
    public Active? Give(long owner, int tid, int stack, int time, long from, LuaTable? values = null)
    {
        if (KindOf(tid) is not { } kind) return null;
        if (Adjust is not null) kind = Adjust(from, tid, kind);
        if (!_all.TryGetValue(owner, out var list)) _all[owner] = list = [];
        if (time <= 0) time = kind.Time;
        int at = list.FindIndex(b => b.Tid == tid && b.From == from);
        var old = at < 0 ? null : list[at];
        var now = new Active(old?.Uid ?? ++_lastUid, tid, Math.Clamp((old?.Stack ?? 0) + Math.Max(1, stack), 1, Math.Max(1, kind.Stacks)), from, time > 0 ? Now + time : 0, Math.Max(0, time), values);
        now.Shield = old?.Shield ?? 0;
        now.Next = old?.Next ?? [.. (kind.Beats ?? []).Select(b => Now + b.First)];
        if (at < 0) list.Add(now); else list[at] = now;
        if (kind.Shown) toOwnersMap(owner, Message(owner, now));
        Changed?.Invoke(owner, now, old);
        return Find(owner, tid, from);
    }

    public Active? Find(long owner, int tid, long from = 0) => _all.GetValueOrDefault(owner, []).Find(b => b.Tid == tid && (from == 0 || b.From == from));
    public Active? ByUid(long owner, long uid) => _all.GetValueOrDefault(owner, []).Find(b => b.Uid == uid);
    public Active[] AllOf(long owner) => [.. _all.GetValueOrDefault(owner, [])];

    /// <summary>Changes the stacks or the time of a buff that is there. Without stacks it ends.</summary>
    public void Alter(long owner, long uid, int? stack = null, int? time = null)
    {
        if (!_all.TryGetValue(owner, out var list) || list.FindIndex(b => b.Uid == uid) is not (>= 0 and var at)) return;
        if (stack <= 0) { Take(owner, list, b => b.Uid == uid); return; }
        var old = list[at];
        var now = old with { Stack = stack ?? old.Stack, Time = time ?? old.Time, Ends = time is { } ms ? ms > 0 ? Now + ms : 0 : old.Ends };
        (now.Shield, now.Next) = (old.Shield, old.Next);
        list[at] = now;
        if (KindOf(old.Tid)!.Shown) toOwnersMap(owner, Message(owner, now));
        Changed?.Invoke(owner, now, old);
    }

    /// <summary>Takes so many stacks away, 0 for all of them.</summary>
    public void Lose(long owner, int tid, int stacks, long from = 0)
    {
        foreach (var b in AllOf(owner))
            if (b.Tid == tid && (from == 0 || b.From == from)) Alter(owner, b.Uid, stacks <= 0 ? 0 : b.Stack - stacks);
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
        amount = Math.Min(Math.Round(amount), Math.Floor(most) - ShieldOf(owner));
        if (amount < 1) return;
        Give(owner, tid, 1, 0, from);
        if (_all.GetValueOrDefault(owner, []).Find(b => b.Tid == tid && b.From == from) is { } b) b.Shield += amount;
    }

    public double ShieldOf(long owner) => _all.GetValueOrDefault(owner, []).Sum(b => b.Shield);

    /// <summary>The shields take the damage, the oldest first, and end when they are used up. Returns what each has taken.</summary>
    public (int Tid, long From, double Amount)[] Absorb(long owner, double damage)
    {
        if (!_all.TryGetValue(owner, out var list)) return [];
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

    public void Clear(long owner, Func<int, bool>? except = null) { if (_all.TryGetValue(owner, out var list)) Take(owner, list, b => except?.Invoke(b.Tid) != true); }

    public void Remove(long owner, int tid) { if (_all.TryGetValue(owner, out var list)) Take(owner, list, b => b.Tid == tid); }
    /// <summary>Its fight is over: what it gave to others and what has no end of its own goes with it.</summary>
    public void Release(long from) { foreach (var (owner, list) in _all.ToArray()) if (owner != from) Take(owner, list, b => b.From == from && b.Time == 0); }
    /// <summary>Which buff has this uid, 0 for none.</summary>
    public int TidOf(long owner, long uid) => _all.GetValueOrDefault(owner, []).Find(b => b.Uid == uid)?.Tid ?? 0;

    bool Take(long owner, List<Active> list, Func<Active, bool> which, int why = 1)
    {
        var gone = list.Where(which).ToArray();
        foreach (var b in gone)
        {
            list.Remove(b);
            if (KindOf(b.Tid)!.Shown) toOwnersMap(owner, [End, owner, b.Uid]);
        }
        if (list.Count == 0 && _all.GetValueOrDefault(owner) == list) _all.Remove(owner);
        if (Ended is not null) foreach (var b in gone) Ended(owner, b, why);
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
    /// <summary>For levels, of which only the highest counts.</summary>
    public double Most(long owner, string prop) => Values(owner, prop).DefaultIfEmpty(0).Max();
    /// <summary>Whether a control does not take hold: standing firm helps against all kinds, some buffs only against one, each up to a level.</summary>
    public bool Resists(long owner, int tid) => KindOf(tid) is { Control: not 0 } kind
        && (kind.Level <= Most(owner, Unstoppable) || Immunities.Any(i => (kind.Control & i.Control) != 0 && kind.Level <= Most(owner, i.Prop)));
    public double Sum(long owner, string prop) => Values(owner, prop).Sum();
    /// <summary>What is left of a damage: several guards each take their share of the rest.</summary>
    public double Through(long owner) => Values(owner, Guard).Aggregate(1.0, (left, v) => left * (1 - Math.Clamp(v, 0, 1)));
    public double SpeedOf(long owner) => Math.Clamp(1 + Speed.Sum(p => Sum(owner, p)) - Slower.Sum(p => Sum(owner, p)), 0.1, 3);
    public double AttackOf(long owner) => Math.Max(0.1, 1 + Attack.Sum(p => Sum(owner, p)));

    bool Under(long owner, int control) => _all.TryGetValue(owner, out var list) && list.Any(b => (KindOf(b.Tid)!.Control & control) != 0);
    public bool IsStunned(long owner) => Under(owner, Stunned);
    public bool IsHelpless(long owner) => Under(owner, Helpless);
    public bool IsRooted(long owner) => Under(owner, Rooted);
    public bool IsSlowed(long owner) => Under(owner, Slowed);
}
