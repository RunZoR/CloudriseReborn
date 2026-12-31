namespace CloudriseReborn;

/// <summary>
/// The Qin mausoleum on the first map. It stands in the very place of the sword terrace, and the client shows both unless it is told which of the two there is.
/// The scripts of the original server that did so are lost. What belongs together is read from the client's cutscenes cg_g10_02, which leads into the
/// mausoleum, and cg_g10_04 (addons/CutScene/CutSceneCustom).
/// </summary>
sealed partial class Game
{
    static readonly string[] MausoleumParts = ["huangling", "gear_260"], TerraceParts = ["danmutaiqiao", "danmutai", "danmutai2", "shanti", "fudao", "zhanchang"];

    /// <summary>The quests that take place in the vision of the mausoleum. The last four are at the swords, at the other end of its hall.</summary>
    static readonly int[] MausoleumQuests = [2941, 2942, 2943, 2944, 2946, 2947, 2948, 2952, 2953, 2954, 2955];

    /// <summary>Where the cutscene leaves the player. The vision begins here, there is a floor with and without the mausoleum.</summary>
    public static readonly Place MausoleumDoor = new(5, 21567, -64076, 77690, 323);
    /// <summary>The platform of the swords. The hall leads to it: from the last enemy north and then east, on foot all the way by the height map. The roof ends 80 m before it.</summary>
    internal static readonly Place Swords = new(5, 45573, -45186, 77677, 0);
    /// <summary>The hall between the two, by the height map. Also walked by the self-test.</summary>
    internal static readonly (int X, int Y, int Z)[] Hall = [(29000, -63400, 77660), (28300, -59800, 77790), (30450, -54400, 77720), (32550, -49600, 77690), (34900, -45400, 77690), (37250, -43000, 77670), (41250, -44300, 77480)];
    /// <summary>Haocang waits for the player at the stone guardian far below, after the talk with him at the swords. Its cutscene shows the way there.</summary>
    const int TalkAtSwords = 2955, Guardian = 2956, AtGuardian = 5615;
    const double OpenAir = 8500, Roofed = 9500;
    const double DoorRadius = 1500, MausoleumRadius = 12000, BelowMausoleum = 1000;

    static bool SeesMausoleum(Connection c) => c.Quests is { } s && MausoleumQuests.Any(s.Active.ContainsKey);
    static double FromDoor(Place at) => Math.Sqrt(Math.Pow(at.X - MausoleumDoor.X, 2) + Math.Pow(at.Y - MausoleumDoor.Y, 2));
    static bool Near(Place at, double x, double y, double off) => Math.Pow(at.X - x, 2) + Math.Pow(at.Y - y, 2) < off * off;
    /// <summary>Out of the hall. The terrace has to be there again, because the platform may be one of the parts that are hidden with it. Two distances, so that it does not flicker.</summary>
    static bool AtSwords(Connection c) => Near(c.Place, Swords.X, Swords.Y, c.TerraceHidden ? OpenAir : Roofed);
    static bool Fallen(Place at) => at.Z < MausoleumDoor.Z - BelowMausoleum;

    /// <summary>Whoever comes from another side than the door has to get into the vision as well: its figures are the marks on the map, and they are up to 80 m from the door.</summary>
    internal static bool AtMausoleum(Place at) => FromDoor(at) < DoorRadius
        || Content.InMausoleum.Values.Any(p => Math.Pow(at.X - p[0], 2) + Math.Pow(at.Y - p[1], 2) < DoorRadius * DoorRadius);

    static bool IsOfMausoleum(int map, int tid) => Content.InMausoleum.ContainsKey((map, tid));

    /// <summary>
    /// The figures of the hall are part of the vision. On the terrace they would stand in the water.
    /// </summary>
    static bool SeesFigure(Connection c, int tid) => !IsOfMausoleum(c.Place.Map, tid) || c.InMausoleum;

    /// <summary>Called whenever the vision or the quests may have changed.</summary>
    void ShowFigures(Connection c)
    {
        if (!c.InWorld || c.Place.Map != MausoleumDoor.Map) return;
        // Also the defeated ones: they would count as seen and stand there again after their return.
        if (!c.InMausoleum) foreach (var npc in Quests.Enemies[c.Place.Map].Where(n => IsOfMausoleum(c.Place.Map, n.Tid))) TakeAway(c, npc.Uid);
        else foreach (var enemy in _fight.On(c.Place.Scene).Where(e => IsOfMausoleum(c.Place.Map, e.Npc.Tid) && !c.Sees(e.Npc.Uid))) Present(c, enemy);
    }

    void TakeAway(Connection c, long uid)
    {
        if (!c.Hide(uid)) return;
        c.Post(World.SyncLeave, World.Leave([uid]));
        _fight.Part(Pid(c.Selected!), uid);
    }

    /// <summary>The player enters the map: whoever left in the middle of the vision is in it again.</summary>
    Task EnterMausoleumMap(Connection c, CancellationToken stop)
    {
        c.InMausoleum = c.Place.Map == MausoleumDoor.Map && SeesMausoleum(c) && !AtSwords(c) && !Fallen(c.Place)
            && (FromDoor(c.Place) < MausoleumRadius || Hall.Any(p => Near(c.Place, p.X, p.Y, MausoleumRadius)));
        c.KeepTerrace = false;
        return ShowMausoleum(c, stop);
    }

    /// <summary>Tells the client what stands there. It only listens after its entry is confirmed.</summary>
    async Task ShowMausoleum(Connection c, CancellationToken stop)
    {
        if (c.Place.Map != MausoleumDoor.Map) return;
        var parts = new LuaTable();
        foreach (var part in MausoleumParts) parts.Set(part, c.InMausoleum);
        bool hide = c.InMausoleum && !c.KeepTerrace && !AtSwords(c);
        if (hide || c.TerraceHidden) foreach (var part in TerraceParts) parts.Set(part, !hide);
        c.TerraceHidden = hide;
        await c.Send(stop, World.InvokeClient, "DesignFunction", "SetSceneZoneListVisible", parts);
        ShowFigures(c);
    }

    /// <summary>
    /// Called while the player walks. Begins the vision at the door or near one of its figures and ends it with its last quest, at the swords. Should the floor be missing somewhere, the player comes back
    /// to the door and the terrace stays from then on: both at once look odd, but one can walk there.
    /// </summary>
    async Task WatchMausoleum(Connection c, CancellationToken stop)
    {
        if (c.Place.Map != MausoleumDoor.Map || c.Lifting is not null || c.Watching is not null || _fight.DeathOf(Pid(c.Selected!)) is not null) return;
        bool sees = SeesMausoleum(c);
        if (c.InMausoleum && sees)
        {
            if (!Fallen(c.Place))
            {
                if (!c.KeepTerrace && c.TerraceHidden == AtSwords(c)) await ShowMausoleum(c, stop); // through the end of the hall
                return;
            }
            c.Log("Fell out of the mausoleum, the terrace stays visible");
            c.KeepTerrace = true;
        }
        else if (!c.InMausoleum && !(sees && AtMausoleum(c.Place) && !Fallen(c.Place)))
        {
            await WatchGuardian(c, stop);
            return;
        }
        c.InMausoleum = sees;
        c.Log(sees ? "→ The mausoleum appears" : "→ The mausoleum disappears");
        if (sees || !AtSwords(c) && !Fallen(c.Place)) await LiftTo(c, MausoleumDoor, stop); // the second entry shows it
        else // there is a floor without the hall as well
        {
            await ShowMausoleum(c, stop);
            await WatchGuardian(c, stop);
        }
    }

    /// <summary>
    /// The story goes on 770 m below the swords, and nothing but a fall leads there. The cutscene after the talk shows the flight, so the player is there once it is over.
    /// Also for those who left during it. That a script did this in the original is our conclusion.
    /// </summary>
    async Task WatchGuardian(Connection c, CancellationToken stop)
    {
        if (!AtSwords(c) || Fallen(c.Place) || c.Quests is not { } s || !s.Done.Contains(TalkAtSwords) || !s.CanAccept(Guardian) || Story.Due(s, c.Place) is not null
            || Quests.Near(AtGuardian, c.Place.Map) is not { } there) return;
        c.Log("→ To Haocang at the stone guardian");
        await LiftTo(c, there, stop);
    }
}
