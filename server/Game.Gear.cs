namespace CloudriseReborn;

/// <summary>
/// The best equipment a character has ever worn, for fights against enemies and against players. The client does not remember it: it asks for it on the card of a player, in the window of the dungeon queue and in
/// the list of groups, where it decides who is good enough for one, and it tells the player when it has risen (modules/visitingcard, addons/Recruitment, addons/EquipChange).
/// </summary>
sealed partial class Game
{
    const string BestGearKey = "best_gear"; // among the settings of the character
    const string BestPve = "\0\0Equip.PVEHistoryMaxEval", BestPvp = "\0\0Equip.PVPHistoryMaxEval", BestOfAll = "\0\0Equip.HistoryMaxEval";

    /// <summary>The highest average item level so far, against enemies and against players.</summary>
    public static (long Pve, long Pvp) BestGear(LuaTable? preferences) =>
        (preferences?[BestGearKey] as LuaTable)?.Array is [long pve, long pvp] ? (pve, pvp) : (0, 0);

    /// <summary>Looks at what is worn now. On arrival the client hears it in any case, later only when it has risen, and then it says so.</summary>
    async Task TellGear(Connection c, bool arrives, CancellationToken stop)
    {
        if (c.Items is not { } bag || c.Selected is not { } actor) return;
        var mine = actor[IStorage.PreferenceKey] as LuaTable;
        var (before, versus) = BestGear(mine);
        var (pve, pvp) = bag.GearLevels();
        bool better = pve > before, stronger = pvp > versus;
        if (better || stronger)
        {
            var next = PlayerPreferences.With(mine, BestGearKey, new LuaTable(before = Math.Max(before, pve), versus = Math.Max(versus, pvp)));
            c.Selected = PlayerPreferences.With(actor, IStorage.PreferenceKey, next);
            Store(c, IStorage.PreferenceKey, next);
        }
        else if (!arrives) return;
        var news = new LuaTable();
        if (!arrives && better) news.Set("MaxEvalChange|" + BestPve, true);
        if (!arrives && stronger) news.Set("MaxPVPEvalChange|" + BestPvp, true);
        await c.Send(stop, CustomValues, Pid(actor), new LuaTable().Set(BestPve, before).Set(BestPvp, versus).Set(BestOfAll, Math.Max(before, versus)), false, news);
    }
}
