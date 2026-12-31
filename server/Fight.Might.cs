namespace CloudriseReborn;

/// <summary>
/// How much a blow takes. The order and the rules are those of the client's combat/compute_result_system, which has the part of the original server in it: amount and shares of the attack, what
/// everything he does is multiplied with, somebody on the ground or behind a golden shell, what the target keeps off, whether it sees through the blow, and a critical hit.
/// </summary>
sealed partial class Fight
{
    /// <summary>One effect that takes health. Kind: 1 and 4 no armour helps against, 2 a physical blow, 3 a magical one, 0 is not known. Forced: what is certain, by the bits of forced_state in its
    /// row. Wide: it hits more than one.</summary>
    internal readonly record struct Stroke(int Kind, int Forced = 0, bool Wide = false)
    {
        public bool Pure => Kind is 1 or 4;
        public bool Sure => (Forced & 1) != 0 || Kind == 4; // nobody sees through it
        public bool Never => (Forced & 4) != 0 || Kind == 4;
        public bool Always => (Forced & 2) != 0;
    }

    /// <summary>What a player can do at this moment, with everything his buffs and passives change.</summary>
    internal Might MightOf(long pid) => MightOf(pid, out _);
    Might MightOf(long pid, out Func<string, double> sum)
    {
        var all = Buffs.Sums(pid);
        sum = p => all.GetValueOrDefault(p);
        return statsOf(pid).With(sum);
    }

    const double BothAtOnce = 0.75; // a critical hit on somebody on the ground does not get all of both

    static (double Damage, bool Critical) Rolled(double mean, double more, double chance, double bonus, Stroke how)
    {
        bool critical = !how.Never && (how.Always || Random.Shared.NextDouble() < chance);
        return (Math.Round(mean * more * (critical ? 1 + bonus : 1) * (critical && more > 1 ? BothAtOnce : 1) * (how.Kind == 4 ? 1 : 0.9 + Random.Shared.NextDouble() * 0.2)), critical);
    }

    /// <summary>Whether the target does not see through it. Otherwise most of the damage and everything else it does is gone. Might: of the player who does it, an enemy never misses on its own.</summary>
    internal bool Focused(Might? might, long target, Stroke how)
    {
        return how.Sure || Buffs.IsHelpless(target) || Random.Shared.NextDouble() < FocusOn(might, target);
    }

    /// <summary>How often that is so. A program that pays out what is left of a lasting effect counts with it (GetComputeConRatio).</summary>
    internal double FocusOn(Might? might, long target) => Math.Clamp((might?.Focus ?? 1) - (_enemies.ContainsKey(target) ? Might.Layers(p => Buffs.Sum(target, p), 0, "con_res") : MightOf(target).Evasion), 0, 1);

    /// <summary>How hard an enemy is hit by a player.</summary>
    internal (double Damage, bool Critical) Blow(Enemy e, Might might, double mean, Stroke how, bool focused = true, long by = 0)
    {
        long uid = e.Npc.Uid;
        if (e.Safe || IsGuarded(e) || e.Run is { Walls.Length: > 0 } walled && Walled(e, walled, by)) return (0, false);
        mean *= Buffs.Through(uid) * (e.Run?.Phase.Taken ?? 1);
        if (how.Kind == 4) return Rolled(mean, 1, 0, 0, how);
        mean *= might.Dealt * Math.Max(0, 1 + Buffs.Sum(uid, Buffs.Armor)) * (how.Pure ? 1 : 1 - Stats.EnemyDefence(e.Npc.Level)) * (focused ? 1 : 1 - Might.SeenThrough);
        if (e.MostShell > 0) mean *= Math.Max(0, 1 + (e.ShellBroken ? might.OnBroken : might.OnShell));
        return Rolled(mean, 1 + (TumbleOf(uid) is >= 1 and <= 3 ? Math.Max(0, might.Lifted) : 0), might.Critical, might.CriticalBonus, how);
    }

    /// <summary>How hard a player hits the one it duels with.</summary>
    internal (double Damage, bool Critical) BlowOn(long target, Might might, double mean, Stroke how, bool focused = true)
    {
        var own = MightOf(target, out var sum);
        mean *= DuelStrength * Buffs.Through(target) * Behind(target);
        if (how.Kind != 4) mean *= might.Dealt * (how.Pure ? 1 : 1 - ArmourOf(own, how)) * (focused ? 1 : 1 - Missing(sum));
        var (damage, critical) = Rolled(mean, 1, might.Critical - Might.Layers(sum, 0, "cri_res"), might.CriticalBonus, how);
        return (Math.Min(damage, Math.Round(statsOf(target).Health * MostAtOnce)), critical);
    }

    static double ArmourOf(Might might, Stroke how) => how.Kind switch { 2 => might.Physical, 3 => might.Magical, _ => (might.Physical + might.Magical) / 2 };
    /// <summary>What a player takes off a blow he has seen through.</summary>
    static double Missing(Func<string, double> sum) => Math.Clamp(Might.Layers(sum, Might.SeenThrough, "con_mul"), 0, 1);

    /// <summary>A talent of the Berserkers: behind a shield they have made themselves they take 6 % less. It has no program in the client, its text is all there is.</summary>
    const int Sheltered = 1020090;
    double Behind(long pid) => PerksOf(pid).Passives.Contains(Sheltered) && Buffs.AllOf(pid).Any(b => b.Shield > 0 && b.From == pid) ? 0.94 : 1;

    /// <summary>What is left of the blow of an enemy at a player.</summary>
    internal (double Damage, bool Critical) BlowBy(long from, long pid, double mean, Stroke how, bool focused = true)
    {
        var own = MightOf(pid, out var sum);
        mean *= Buffs.Through(pid) * Behind(pid);
        if (how.Kind == 4) return Rolled(mean, 1, 0, 0, how);
        if (!how.Pure) mean *= (1 - ArmourOf(own, how)) * Guard(from, pid);
        mean *= (1 - Math.Clamp(sum("prop_num_result_npc_reduce") + (how.Wide ? sum("prop_num_result_aoe_def") : 0), -1, 0.95)) * (focused ? 1 : 1 - Missing(sum));
        return Rolled(mean, 1, EnemyCritical - Might.Layers(sum, 0, "cri_res"), Might.UsualBonus, how);
    }

    /// <summary>What a share is taken of: 11 the health of the one who helps, 1001 of the one who is helped, 95 the healing value and 195 that of his animals, 506 what he does on average, 510 the main attribute, the others the attack.</summary>
    double Of(int property, Might? might, long by, long whom) => property switch
    {
        11 => might is null ? 0 : statsOf(by).Health, 1001 => statsOf(whom).Health, 95 => might?.Healing ?? 0, 195 => (might?.Healing ?? 0) * Pets(by, "heal_value"), 510 => might?.Main ?? 0,
        117 => (might?.Attack ?? 0) * Pets(by, "pd"), 120 => (might?.Attack ?? 0) * Pets(by, "md"), 506 => might?.Total(HasteOf(by)) ?? 0,
        17 or 20 or 300 or (>= 4000 and <= 4003) => might?.Attack ?? 0, _ => 0,
    };
    /// <summary>How much stronger the animals and helpers of a player are.</summary>
    double Pets(long by, string what) => Math.Max(0, 1 + Buffs.Sum(by, "prop_num_combat_pet_rat_" + what));

    readonly Dictionary<long, (Stats Of, Dictionary<int, double> Values)> _told = []; // what the window of each player shows

    /// <summary>The character window shows what somebody can do now, not only what the equipment gives. Called once a second with the lock held.</summary>
    void TellMight(long who)
    {
        var (m, stats) = (MightOf(who), statsOf(who));
        bool known = _told.TryGetValue(who, out var was);
        var now = new Dictionary<int, double>
        {
            [788] = m.Attack, [791] = m.Attack, [792] = m.Healing, [803] = m.Critical, [806] = m.CriticalBonus, [807] = m.CriticalHealing, [313] = m.Focus, [314] = m.Evasion,
            [825] = m.Mastery, [826] = m.Mastery, [827] = m.Mastery, [799] = m.Physical, [800] = m.Magical,
        };
        // New equipment comes to the client with its own values, without what the buffs make of them.
        double Had(int id) => known && was.Of == stats ? was.Values[id] : stats.Shown(id) ?? 0;
        var news = now.Where(x => Math.Abs(Had(x.Key) - x.Value) > 1e-6).Select(x => (x.Key, x.Value)).ToArray();
        double mastery = known ? was.Values[826] : stats.Mastery;
        _told[who] = (stats, now);
        if (news.Length > 0) frameToPlayer(who, World.SyncUpdate, World.Values(who, news));
        if (mastery != m.Mastery) foreach (int n in (int[])[826, 827]) _stage?.Changes(who, n, mastery, m.Mastery);
    }
}
