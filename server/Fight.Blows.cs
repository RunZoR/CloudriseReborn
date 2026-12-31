namespace CloudriseReborn;

/// <summary>
/// How hard the enemies of a dungeon hit. Only the original server had the numbers, they are measured in two recordings of the original, see docs/03-Systems/Bosses.md. What a row of the
/// client's tables says it takes a share of (property1) means one of these, by the client's own list (combat/server/combat_system):
/// 17, 20 and 303 the attack on anybody, 300 and 302 the attack on a tank, 4000 to 4003 a whole measure for tanks or for the others.
/// </summary>
sealed partial class Fight
{
    const int Tanks = 300, TanksToo = 302; // prop_num_result_td, prop_num_result_td_chaos
    /// <summary>Of the health somebody with fitting equipment has: what a boss takes with a share of 1, from the others and from a tank before its armour.</summary>
    const double OnAll = 0.1, OnTank = 0.2;
    /// <summary>The same for the tank by those who are no boss, compared to what they do to the others.</summary>
    const double HelperOnTank = 1.2;
    /// <summary>How hard those hit who help a boss or stand on the way to it, compared to the boss, and those who fight in his place.</summary>
    internal const double OfHelper = 0.3, InPlace = 0.6;
    /// <summary>What is left of a blow on a tank. The recording shows it, our armour is far too thin for that.</summary>
    const double BehindArmour = 0.35;

    double RowOf(int effect, string column) => Lua.Number(_stage?.Library.Row("effect", effect)?[column]) is { } n ? Lua.Real(n) : 0;

    /// <summary>What a share of 1 is worth, before armour. Outside of dungeons the level of the enemy decides, whatever it is a share of.</summary>
    double Worth(Enemy e, int kind) => e.Npc.Foe <= 0 ? Stats.EnemyBlow(e.Npc.Level) * e.Npc.Power : e.Npc.Foe * kind switch
    {
        4000 or 4002 => 1.4,
        4001 or 4003 => 1,
        Tanks or TanksToo => e.Npc.Power * (e.Npc.Power > OfHelper ? OnTank : OnAll * HelperOnTank),
        _ => e.Npc.Power * OnAll,
    };

    /// <summary>Tanks take less from the enemies of a dungeon, those who fight close to an enemy a tenth less from all of them (prop_num_eadd_def of their passives).</summary>
    double Guard(long from, long pid) => _enemies.GetValueOrDefault(from) is not { } e ? 1 : (e.Npc.Foe > 0 && IsTank(pid) ? BehindArmour : 1) * (1 - Math.Clamp(Buffs.Sum(pid, Buffs.AgainstWorld), 0, 0.9));

    /// <summary>
    /// How much each gets when an effect reaches so many: from more than its row says on (shared_damage_min) they share what those would get, as the client reckons it (get_share_num).
    /// Shared: the book of the dungeons says that everybody shares it. A fight for ten is no harder for three, the others are thought to stand beside them.
    /// </summary>
    double Each(Enemy? by, int most, bool shared, int reached)
    {
        if (shared) most = 1;
        if (most <= 0 || reached <= 0) return 1;
        double count = by is { Npc: { Foe: > 0, Party: > 1 } npc } && most < npc.Party ? reached * Math.Max(1, npc.Party / (double)Math.Max(1, Fighters(by).Length)) : reached;
        return Math.Min(1, most / count);
    }
}
