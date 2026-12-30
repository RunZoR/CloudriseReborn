namespace CloudriseReborn;

/// <summary>
/// The bosses of the open world on the map of the client (addons/MapBase/MapWorldBoss, Map/Scene/MapSceneWorldBoss) and its countdown at their place
/// (ScreenFocusTracker/WorldBossTracker). The client marks a boss while its activity runs and only the one of the week, which it reckons itself.
/// </summary>
sealed partial class Game
{
    /// <summary>490 and 733 end in the same function of the client: values of the map, written with their full name.</summary>
    const int SceneValues = 490;
    const int WorldClaim = 2; // instead of the difficulty of a dungeon

    static long InMilliseconds(TimeSpan left) => DateTimeOffset.UtcNow.Add(left).ToUnixTimeMilliseconds();

    /// <summary>The activities that run, which bosses were already defeated this week, and who is on the way back. On arrival and when a new day begins.</summary>
    async Task SendWorldBosses(Connection c, CancellationToken stop, bool arriving = false)
    {
        if (c.Items is null || !Config.Now.Bosses.World) return;
        var running = new LuaTable();
        foreach (int scheme in WorldBosses.All.Select(b => b.Scheme).Distinct()) running.Set($"\0\0SchemeInfo.{scheme}.bInDuration", true);
        await c.Send(stop, CustomValues, Pid(c.Selected!), running, false, new LuaTable());
        MarkWorldBosses(c, arriving);
        var away = new LuaTable();
        foreach (var e in _fight.Away(c.Place.Scene)) Countdown(away, e);
        if (away.Hash.Count > 0) await c.Send(stop, SceneValues, c.Place.Scene, away);
    }

    /// <summary>The map greys out what this player has defeated this week.</summary>
    static void MarkWorldBosses(Connection c, bool arriving = false)
    {
        if (c.Items is not { } bag) return;
        var marks = BeatenBosses(bag, DateTime.Now);
        if (arriving && marks.Hash.Count == 0) return; // a figure arrives without any
        c.Post(World.SyncUpdate, World.Beaten(Pid(c.Selected!), marks));
    }

    /// <summary>For each map one bit for each boss, by its number of progress. The client asks for the difficulty 0, so the key is only the map.</summary>
    internal static LuaTable BeatenBosses(Bag bag, DateTime now)
    {
        long week = Loot.Period(3, now);
        var marks = new LuaTable();
        foreach (var map in WorldBosses.All.GroupBy(b => b.Map))
            if (map.Where(b => b.Progress is > 0 and < 32 && bag.Claimed(b.Map, WorldClaim, b.Tid, week)).Aggregate(0L, (all, b) => all | 1L << b.Progress - 1) is not 0 and var bits) marks.Set((long)map.Key, bits);
        return marks;
    }

    static void Countdown(LuaTable values, Enemy e)
    {
        long back = InMilliseconds(e.Back - DateTime.UtcNow);
        if (WorldBosses.ByUid(e.Npc.Uid) is { } boss)
        {
            string name = $"WorldBossReviveInfo.{boss.Number}.";
            values.Set(name + "dwReviveTimeStamp", back).Set(name + "szDisplayText", boss.Name)
                .Set(name + "fX", (double)boss.Place[0]).Set(name + "fY", (double)boss.Place[1]).Set(name + "fZ", (double)boss.Place[2]);
        }
        else if (Spirits.Of(e.Npc.Uid) is { } spirit)
        {
            string name = $"JambuBossReviveInfo.{spirit.Tid}.";
            values.Set(name + "qwReviveTimeStamp", back).Set(name + "fX", (double)e.Home.X).Set(name + "fY", (double)e.Home.Y);
        }
    }

    /// <summary>A boss of the open world or a spirit has fallen: everybody on the map sees when it returns.</summary>
    void TellReturn(Enemy e)
    {
        if (!e.Returns) return;
        var values = new LuaTable();
        Countdown(values, e);
        if (values.Hash.Count == 0) return;
        var frame = Pickle.Pack(SceneValues, e.Scene, values);
        foreach (var o in OnScene(e.Scene)) if (o.InWorld) o.Post(World.ScriptFrame, frame);
    }
}
