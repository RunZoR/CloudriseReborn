namespace CloudriseReborn;

/// <summary>
/// The bosses with a bounty on the map of the client. It marks them for whoever has the seal, and reads from the values of the character what the mark
/// and its window say, see modules/map/map_chiyu and addons/MapBase/MapChiyuBoss. The rewards are in Game.Loot.cs.
/// </summary>
sealed partial class Game
{
    const int CustomValues = 744, CollectionGrown = 558;
    const int Bounty = 0, FirstBounty = -1; // claims, instead of the difficulty of a dungeon
    const string Hunt = "ChiyuSystem.", Hunted = "ChiyuBossCVEvent", HuntsReset = "ChiyuBossCVClear";

    /// <summary>In the original a quest gave the seal, but the server does not have it. So everybody has one.</summary>
    static LuaTable SealOf(Bag bag) => new((long)WorldBosses.Seal,
        new LuaTable().Set("clv", WorldBosses.SealLevel(bag.SealExperience)).Set("exp", bag.SealExperience).Set("count", 1).Set("stamp", 0));

    // Two zeros in front: the name is written out instead of a number from the client's list of names.
    static string ValueName(string name) => "\0\0" + Hunt + name;

    static LuaTable BountyValues(LuaTable t, Bag bag, WorldBosses.Bounty b, DateTime now) => t
        .Set(ValueName("nKillTimes." + b.Name), bag.Claimed(b.Map, FirstBounty, b.Tid, 1) ? 1L : 0L)
        .Set(ValueName("bWeeklyCD." + b.Name), bag.Claimed(b.Map, Bounty, b.Tid, Loot.BountyPeriod(b.Kind, now)));

    static LuaTable WeekValues(LuaTable t, Bag bag, DateTime now)
    {
        for (int kind = 0; kind <= 2; kind++) t.Set(ValueName("nWeeklyTypeCount." + kind), (long)bag.BountiesOf(kind, Loot.Period(3, now)));
        // With 0 the client would promise a chance of equipment for the first raid boss of the week, whose list is not known.
        return t.Set(ValueName("nWeeklyFirstKill"), 1L);
    }

    /// <summary>All of them, on arrival and when a new day begins. The event lets open maps draw their marks anew.</summary>
    static async Task SendBounties(Connection c, CancellationToken stop)
    {
        if (c.Items is not { } bag) return;
        var now = DateTime.Now;
        c.BountyDay = Loot.Period(1, now);
        var values = WeekValues(new(), bag, now);
        foreach (var b in WorldBosses.Bounties) BountyValues(values, bag, b, now);
        await c.Send(stop, CustomValues, Pid(c.Selected!), values, false, new LuaTable().Set(HuntsReset + "|" + ValueName("nCustomValueClear"), true));
    }

    /// <summary>One of them was defeated.</summary>
    static async Task TellBounty(Connection c, WorldBosses.Bounty b, CancellationToken stop)
    {
        if (c.Items is not { } bag) return;
        var now = DateTime.Now;
        string last = ValueName("szLastBossEnvName");
        await c.Send(stop, CollectionGrown, WorldBosses.Seal, WorldBosses.SealLevel(bag.SealExperience), bag.SealExperience);
        await c.Send(stop, CustomValues, Pid(c.Selected!), BountyValues(WeekValues(new(), bag, now), bag, b, now).Set(last, b.Name), false, new LuaTable().Set(Hunted + "|" + last, true));
    }
}
