namespace CloudriseReborn;

/// <summary>
/// The cutscenes of a dungeon, and what changes on its map with them. Names, lengths and the parts of the map are the client's (table cutscene, zones of the map).
/// When each of them played is nowhere written, we conclude it from who acts in it and where. Only for Yemo City so far.
/// </summary>
sealed partial class Game
{
    /// <summary>
    /// One cutscene. Every: each player sees it once, on coming near. Otherwise the whole copy sees it together: when the first comes near the place, or without
    /// a radius, when the bosses of this stop are defeated. Three: the client has it for each body, otherwise only the small one is extra.
    /// </summary>
    sealed record Scene(string Name, int Length, int Stop, bool Three, float[]? Near = null, double Radius = 0, bool Every = false);

    static readonly Dictionary<int, Scene[]> Scenes = new()
    {
        [1028] =
        [
            new("cg_d55_01", 20_000, 0, false, [16861, 22035, 9990], 3500), // Wu Yeyu rides in
            new("cg_d55_02", 21_000, 0, true),                              // the evil sword awakens, she escapes
            new("cg_d55_03", 34_700, 1, true, [23855, 2924, 8518], 1500, true), // in front of the palace
            new("cg_d55_04", 58_000, 2, true),                              // Wu Yeyu changes, the dragon falls
        ],
    };

    /// <summary>
    /// What stands on the map after these cutscenes. The banners of Hezhao (bai) and of Wuzhao (hei) hang in the same places, and the client would show both.
    /// The floor diban, which the second cutscene breaks, always comes back: the portal and the chests stand there.
    /// </summary>
    internal static LuaTable? ZonesOf(Instance copy)
    {
        if (copy.Map != 1028) return null;
        bool free = copy.HasSeen("cg_d55_02"), fallen = copy.HasSeen("cg_d55_04");
        return new LuaTable().Set("bai", !free).Set("hei", free).Set("diban", true).Set("binglong", !fallen).Set("texiao", !fallen).Set("binglong01", fallen);
    }

    const int AfterDefeat = 3000, SceneGrace = 3000; // milliseconds: until the scene begins, and until the enemies notice a player again
    const double SceneReach = 9000; // who is farther away does not see a scene that somebody else has reached

    static Task ShowZones(Connection c, CancellationToken stop) =>
        c.Place.Copy is { } copy && ZonesOf(copy) is { } zones ? c.Send(stop, World.InvokeClient, "DesignFunction", "SetSceneZoneListVisible", zones) : Task.CompletedTask;

    /// <summary>Called while a player walks in a dungeon.</summary>
    async Task WatchScenes(Connection c, CancellationToken stop)
    {
        if (c.Place.Copy is not { } copy || !Scenes.TryGetValue(copy.Map, out var scenes)) return;
        long now = Environment.TickCount64;
        if (c.Watching is var (_, until) && now > until) await EndScene(c, stop); // a client that cannot play it never reports the end
        long pid = Pid(c.Selected!);
        if (c.Watching is not null || _fight.DeathOf(pid) is not null) return;
        foreach (var scene in scenes)
        {
            string key = scene.Every ? $"{scene.Name}/{pid}" : scene.Name;
            if (copy.HasSeen(key)) continue;
            if (scene.Near is { } spot)
            {
                if (Far(spot, c.Place) > scene.Radius || !scene.Every && !IsAlive(copy, scene.Stop)) continue;
                if (_fight.IsFighting(pid)) continue; // the enemies on the way come first
            }
            else
            {
                if (IsAlive(copy, scene.Stop)) { copy.Ready.TryRemove(key, out _); continue; }
                if (now - copy.Ready.GetOrAdd(key, now) < AfterDefeat) continue;
            }
            if (!copy.See(key)) continue;
            // Everybody went on by the portal before it began: only the map changes
            if (scene.Near is null && Far(Dungeons.All[copy.Map].Stops[scene.Stop].Bosses[0].Place, c.Place) > SceneReach) { await ShowZones(c, stop); continue; }
            foreach (var o in scene.Every ? [c] : Inside(copy).Where(o => o.InWorld && (o == c || Far([(float)c.Place.X, (float)c.Place.Y, (float)c.Place.Z], o.Place) < SceneReach))) Play(o, scene);
            return;
        }
    }

    static double Far(float[] a, Place b) => Math.Sqrt(Math.Pow(a[0] - b.X, 2) + Math.Pow(a[1] - b.Y, 2) + Math.Pow(a[2] - b.Z, 2));

    bool IsAlive(Instance copy, int stop)
    {
        var bosses = Dungeons.All[copy.Map].Stops[stop].Bosses;
        return _fight.On(copy.Uid).Any(e => bosses.Any(b => b.Tid == e.Npc.Tid));
    }

    /// <summary>Nobody notices the player as long as it runs.</summary>
    void Play(Connection c, Scene scene)
    {
        if (c.Selected is not { } actor) return;
        long body = actor["prop_base_skeleton"] is long b ? b : 1;
        string name = scene.Name + (body == 3 ? "_luoli" : !scene.Three ? "" : body == 2 ? "_female" : "_male");
        c.Watching = (scene.Name, Environment.TickCount64 + scene.Length + 5000);
        _fight.Spare(Pid(actor), scene.Length + 5000);
        c.Log($"→ Cutscene {name}");
        c.Post(World.ScriptFrame, Pickle.Pack(World.CutsceneStart, name, 0, true, true)); // may be skipped, also where the client's table says no
    }

    /// <summary>Watched, skipped, or taking too long: now the map changes.</summary>
    async Task EndScene(Connection c, CancellationToken stop)
    {
        c.Watching = null;
        _fight.Spare(Pid(c.Selected!), SceneGrace);
        await ShowZones(c, stop);
    }
}
