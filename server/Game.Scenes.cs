namespace CloudriseReborn;

/// <summary>
/// The cutscenes of a dungeon, and what changes on its map with them. Names, lengths and the parts of the map are the client's (table cutscene, zones of the map).
/// When each of them played is nowhere written, we conclude it from who acts in it, what they say and where.
/// </summary>
sealed partial class Game
{
    /// <summary>
    /// One cutscene. Every: each player sees it once, on coming near. Otherwise the whole copy sees it together: when the first comes near the place, or without
    /// a radius, when the bosses of this stop are defeated. Secret: when the hidden enemy at the end appears. Wakes: where whoever has seen it finds himself afterwards, and Chest: what the
    /// bosses leave behind stands there as well.
    /// </summary>
    internal sealed record Scene(string Name, int Stop, float[]? Near = null, double Radius = 0, bool Every = false, bool Secret = false, float[]? Wakes = null, float[]? Chest = null)
    {
        public Story.Film Film => Story.Films[Name];
    }

    /// <summary>Which scene plays when. Those the installed client does not have are left out.</summary>
    internal static readonly Dictionary<int, Scene[]> Scenes = new Dictionary<int, Scene[]>
    {
        [1001] = [Before(1001, 1, "cs_d37_01_yqy"), Hidden(1001, "cs_d37_02_yqy")],
        [1002] = [Before(1002, 0, "cs_d40_03"), Before(1002, 1, "cs_d40_01"), Hidden(1002, "cs_d40_02")],
        [1003] = [Before(1003, 1, "cg_d41_01"), After(1, "cg_d41_02"), Hidden(1003, "cg_d41_03")],
        [1009] = [After(0, "cg_d42_05"), Before(1009, 1, "cg_d42_02"), Before(1009, 2, "cg_d42_03"), After(2, "cg_d42_04")],
        [1010] = [After(0, "cs_d43_01"), Before(1010, 2, "cs_d43_05"), Before(1010, 4, "cg_d43_01"), Before(1010, 5, "cs_d43_02")],
        [1011] = [Before(1011, 2, "cg_d44_03"), Hidden(1011, "cg_d44_04")],
        [1012] = [Hidden(1012, "cg_d57_01")],
        [1014] = [Before(1014, 0, "cg_s26_03")],
        [1021] = [Before(1021, 2, "cg_d45_03"), Before(1021, 3, "cg_d45_01"), After(3, "cg_d45_05")],
        [1022] = [Before(1022, 0, "cg_d46_03"), Before(1022, 2, "cg_d46_02"), After(2, "cs_d46_01"), Hidden(1022, "cg_d46_01")],
        [1026] = [Before(1026, 0, "cg_d44_11")],
        [1028] =
        [
            new("cg_d55_01", 0, [16861, 22035, 9990], 3500),       // Wu Yeyu rides in
            // The evil sword awakens, she escapes. Everybody wakes up in front of the palace, with the chest beside him (the owner, 30 December 2026)
            new("cg_d55_02", 0, Wakes: [23855, 2924, 8518, 225], Chest: [23600, 2680, 8522, 45]),
            new("cg_d55_03", 1, [23855, 2924, 8518], 1500, true),  // in front of the palace
            new("cg_d55_04", 2),                                   // Wu Yeyu changes, the dragon falls
        ],
        [1033] = [new("cs_d54_02", 1, [-22943, -3729, 156619], 3000), Before(1033, 1, "cs_d54_01"), After(1, "cg_d54_03"), Before(1033, 2, "cg_d54_02"), Before(1033, 3, "cg_d54_01")],
        [1034] = [Arriving(1034, "cs_d47_01"), Before(1034, 0, "cs_d47_03_zn"), Before(1034, 1, "cs_d47_02_zn"), After(2, "cg_d47_01"), Before(1034, 3, "cg_d47_02"), After(3, "cg_d47_03")],
        [1040] = [After(2, "cg_d58_01"), Hidden(1040, "cg_d58_02")],
        [1041] = [Before(1041, 2, "cg_d34_01"), Hidden(1041, "cg_d34_02")],
        [1042] = [Arriving(1042, "cg_d59_01"), Before(1042, 2, "cg_d59_02"), After(2, "cg_d59_03")],
        [1047] = [Before(1047, 2, "cg_d81_1")],
        [1048] = [Before(1048, 1, "cg_d80_1"), Before(1048, 4, "cg_d80_2"), After(4, "cg_d80_3")],
        [1049] = [Before(1049, 1, "cg_m06_01"), Before(1049, 2, "cg_m06_02"), Hidden(1049, "cg_m06_03")],
        [1050] = [Arriving(1050, "cg_m01_01"), Before(1050, 3, "cg_m01_04")],
        [1057] = [Before(1057, 0, "cg_m01_02"), Before(1057, 1, "cg_m01_03")],
        [2525] = [After(3, "cg_s25_01")],
    }.Where(d => Dungeons.All.ContainsKey(d.Key)).ToDictionary(d => d.Key, d => d.Value.Where(s => Story.Films.ContainsKey(s.Name)).ToArray());

    const double Meeting = 3500; // how close to a boss its scene begins
    static Scene Before(int map, int stop, string name) => new(name, stop, Dungeons.All.GetValueOrDefault(map)?.Stops.ElementAtOrDefault(stop)?.Bosses[0].Place ?? [], Meeting);
    static Scene After(int stop, string name) => new(name, stop);
    static Scene Arriving(int map, string name) => new(name, 0, Dungeons.All.GetValueOrDefault(map)?.Stops[0].Enter ?? [], Meeting);
    static Scene Hidden(int map, string name) => new(name, 0, Dungeons.All.GetValueOrDefault(map)?.Hidden?.Bosses[0].Place ?? [], SceneReach, Secret: true);

    /// <summary>
    /// What stands on the map after these cutscenes. The banners of Hezhao (bai) and of Wuzhao (hei) hang in the same places, and the client would show both.
    /// The floor diban, which the second cutscene breaks, always comes back: the portal and the chests stand there. texiao are three effects at the dragon, one of them twenty times its size.
    /// The map hides them from the start, and shown they are a surface in the air that grows and grows (the owner, 30 December 2026), so they stay hidden.
    /// </summary>
    internal static LuaTable? ZonesOf(Instance copy)
    {
        if (copy.Book != 1028) return null;
        bool free = copy.HasSeen("cg_d55_02"), fallen = copy.HasSeen("cg_d55_04");
        return new LuaTable().Set("bai", !free).Set("hei", free).Set("diban", true).Set("binglong", !fallen).Set("texiao", false).Set("binglong01", fallen);
    }

    static Scene? SceneAfter(int map, int index) => Scenes.GetValueOrDefault(map)?.FirstOrDefault(s => s.Stop == index && s.Near is null);
    static string? DefeatScene(int map, int index) => SceneAfter(map, index)?.Name;
    /// <summary>Where the chest of these bosses stands.</summary>
    internal static float[] ChestPlace(int map, Dungeons.Stop stop) => SceneAfter(map, Array.IndexOf(Dungeons.All[map].Stops, stop))?.Chest ?? stop.ChestAt;
    static bool Released(Instance copy, string? scene) => scene is null || copy.HasSeen("released/" + scene);

    void ReleaseScene(Instance copy, string name)
    {
        copy.See("released/" + name);
        foreach (var player in Inside(copy).Where(o => o.InWorld && o.Watching is null)) PresentChests(player);
        StartFinale(copy);
        OpenGates(copy);
    }

    const int AfterDefeat = 3000, SceneGrace = 3000; // milliseconds: until the scene begins, and until the enemies notice a player again
    const double SceneReach = 9000; // who is farther away does not see a scene that somebody else has reached

    static Task ShowZones(Connection c, CancellationToken stop) =>
        c.Place.Copy is { } copy && ZonesOf(copy) is { } zones ? c.Send(stop, World.InvokeClient, "DesignFunction", "SetSceneZoneListVisible", zones) : Task.CompletedTask;

    /// <summary>Called while a player walks in a dungeon.</summary>
    async Task WatchScenes(Connection c, CancellationToken stop)
    {
        if (c.Place.Copy is not { } copy || !Scenes.TryGetValue(copy.Book, out var scenes)) return;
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
                if (spot.Length < 3 || Far(spot, c.Place) > scene.Radius) continue;
                if (!scene.Secret && ShutOn(copy)?.Stop == scene.Stop) continue; // nobody meets a boss through a shut gate
                if (scene.Secret ? !copy.HasSeen("finale-started") || !IsHiddenAlive(copy) : !scene.Every && (!IsAlive(copy, scene.Stop) || scene.Stop > 0 && IsAlive(copy, scene.Stop - 1))) continue;
                if (_fight.IsFighting(pid)) continue; // the enemies on the way come first
            }
            else
            {
                if (!Dungeons.All[copy.Book].Stops[scene.Stop].Bosses.Any(b => b.Difficulties.Contains(copy.Difficulty))) { if (copy.See(key)) ReleaseScene(copy, scene.Name); continue; } // nobody to defeat in this mode
                if (IsAlive(copy, scene.Stop)) { copy.Ready.TryRemove(key, out _); continue; }
                if (now - copy.Ready.GetOrAdd(key, now) < AfterDefeat) continue;
            }
            // A distant peer must not skip the sequence for the players still at the boss.
            if (scene.Near is null && Far(Dungeons.All[copy.Book].Stops[scene.Stop].Bosses[0].Place, c.Place) > SceneReach
                && Inside(copy).Any(o => o.InWorld && Far(Dungeons.All[copy.Book].Stops[scene.Stop].Bosses[0].Place, o.Place) <= SceneReach)) continue;
            if (!copy.See(key)) continue;
            // Everybody went on by the portal before it began: only the map changes
            if (scene.Near is null && Far(Dungeons.All[copy.Book].Stops[scene.Stop].Bosses[0].Place, c.Place) > SceneReach) { await ShowZones(c, stop); ReleaseScene(copy, scene.Name); continue; }
            foreach (var o in scene.Every ? [c] : Inside(copy).Where(o => o.InWorld && (o == c || Far([(float)c.Place.X, (float)c.Place.Y, (float)c.Place.Z], o.Place) < SceneReach))) Play(o, scene);
            if (scene.Near is null) copy.Ready["playing/" + scene.Name] = now + scene.Film.Length + 5000;
            return;
        }
    }

    static double Far(float[] a, Place b) => Math.Sqrt(Math.Pow(a[0] - b.X, 2) + Math.Pow(a[1] - b.Y, 2) + Math.Pow(a[2] - b.Z, 2));

    bool IsAlive(Instance copy, int stop)
    {
        var standing = Standing(copy);
        return Dungeons.All[copy.Book].Stops[stop].Bosses.Any(b => standing.Contains(b.Tid));
    }

    bool IsHiddenAlive(Instance copy) => Dungeons.All[copy.Book].Hidden is { } hidden && _fight.On(copy.Uid).Any(e => hidden.Bosses.Any(b => b.Tid == e.Npc.Tid));

    /// <summary>Nobody notices the player as long as it runs.</summary>
    void Play(Connection c, Scene scene)
    {
        if (c.Selected is not { } actor) return;
        string name = scene.Film.For(actor["prop_base_skeleton"] is long body ? body : 1);
        c.Watching = (scene.Name, Environment.TickCount64 + scene.Film.Length + 5000);
        _fight.Spare(Pid(actor), scene.Film.Length + 5000);
        c.Log($"→ Cutscene {name}");
        c.Post(World.ScriptFrame, Pickle.Pack(World.CutsceneStart, name, 0, true, true)); // may be skipped, also where the client's table says no
    }

    /// <summary>Watched, skipped, or taking too long: now the map changes.</summary>
    async Task EndScene(Connection c, CancellationToken stop)
    {
        var watching = c.Watching;
        c.Watching = null;
        _fight.Spare(Pid(c.Selected!), SceneGrace);
        await ShowZones(c, stop);
        await EndStory(c, stop);
        if (c.Place.Copy is { } copy && watching is { } played)
        {
            if (Scenes.GetValueOrDefault(copy.Book)?.FirstOrDefault(s => s.Name == played.Scene)?.Wakes is { } bed)
                await LiftTo(c, c.Place with { X = bed[0], Y = bed[1], Z = bed[2], Face = bed[3] }, stop);
            if (copy.Ready.ContainsKey(played.Scene)) ReleaseScene(copy, played.Scene);
            else PresentChests(c);
        }
    }
}
