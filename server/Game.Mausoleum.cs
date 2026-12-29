namespace CloudriseReborn;

/// <summary>
/// The Qin mausoleum on the first map. It stands in the very place of the sword terrace, and the client shows both unless it is told which of the two there is.
/// The scripts of the original server that did so are lost. What belongs together is read from the client's cutscenes cg_g10_02, which leads into the
/// mausoleum, and cg_g10_04 (addons/CutScene/CutSceneCustom).
/// </summary>
sealed partial class Game
{
    static readonly string[] MausoleumParts = ["huangling", "gear_260"], TerraceParts = ["danmutaiqiao", "danmutai", "danmutai2", "shanti", "fudao", "zhanchang"];

    /// <summary>The quests that take place in the vision of the mausoleum.</summary>
    static readonly int[] MausoleumQuests = [2941, 2942, 2943, 2944, 2946, 2947, 2948];

    /// <summary>Where the cutscene leaves the player. The vision begins and ends here, there is a floor with and without the mausoleum.</summary>
    public static readonly Place MausoleumDoor = new(5, 21567, -64076, 77690, 323);
    const double DoorRadius = 1500, MausoleumRadius = 12000, BelowMausoleum = 1000;

    static bool SeesMausoleum(Connection c) => c.Quests is { } s && MausoleumQuests.Any(s.Active.ContainsKey);
    static double FromDoor(Place at) => Math.Sqrt(Math.Pow(at.X - MausoleumDoor.X, 2) + Math.Pow(at.Y - MausoleumDoor.Y, 2));
    static bool Fallen(Place at) => at.Z < MausoleumDoor.Z - BelowMausoleum;

    /// <summary>The player enters the map: whoever left in the middle of the vision is in it again.</summary>
    static Task EnterMausoleumMap(Connection c, CancellationToken stop)
    {
        c.InMausoleum = c.Place.Map == MausoleumDoor.Map && SeesMausoleum(c) && FromDoor(c.Place) < MausoleumRadius && !Fallen(c.Place);
        c.KeepTerrace = false;
        return ShowMausoleum(c, stop);
    }

    /// <summary>Tells the client what stands there. It only listens after its entry is confirmed.</summary>
    static async Task ShowMausoleum(Connection c, CancellationToken stop)
    {
        if (c.Place.Map != MausoleumDoor.Map) return;
        var parts = new LuaTable();
        foreach (var part in MausoleumParts) parts.Set(part, c.InMausoleum);
        bool hide = c.InMausoleum && !c.KeepTerrace;
        if (hide || c.TerraceHidden) foreach (var part in TerraceParts) parts.Set(part, !hide);
        c.TerraceHidden = hide;
        await c.Send(stop, World.InvokeClient, "DesignFunction", "SetSceneZoneListVisible", parts);
    }

    /// <summary>
    /// Called while the player walks. Begins the vision at the door and ends it with its last quest. Should the floor be missing somewhere, the player comes back
    /// to the door and the terrace stays from then on: both at once look odd, but one can walk there.
    /// </summary>
    async Task WatchMausoleum(Connection c, CancellationToken stop)
    {
        if (c.Place.Map != MausoleumDoor.Map || c.Lifting is not null || c.Watching is not null || _fight.DeathOf(Pid(c.Selected!)) is not null) return;
        bool sees = SeesMausoleum(c);
        if (c.InMausoleum && sees)
        {
            if (!Fallen(c.Place)) return;
            c.Log("Fell out of the mausoleum, the terrace stays visible");
            c.KeepTerrace = true;
        }
        else if (!c.InMausoleum && !(sees && FromDoor(c.Place) < DoorRadius && !Fallen(c.Place))) return;
        c.InMausoleum = sees;
        c.Log(sees ? "→ The mausoleum appears" : "→ The mausoleum disappears");
        await LiftTo(c, MausoleumDoor, stop); // the second entry shows it
    }
}
