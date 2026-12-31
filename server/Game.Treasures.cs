namespace CloudriseReborn;

/// <summary>
/// Treasure maps in the game: surveying with the compass, the chest only their owner sees, digging, reset and discard. The bag, the map and the compass of the client
/// read them from values of the character (addons/Bag/TreasureMapBag, addons/Map/TreasureMapBoard, addons/ScreenCompassTracker).
/// </summary>
sealed partial class Game
{
    const string TreasureScript = "scripts/system_modules/archaeology/mysterious_treasure_map_event.lua", TreasureHover = "scripts/system_modules/treasure/treasure.lua";
    const double DigReach = 350, StarReach = 1500; // the client asks for three metres
    const int DigTime = 3000;

    static LuaTable CompassOf(Bag bag) => new((long)Treasures.Compass,
        new LuaTable().Set("clv", Treasures.LevelOf(bag.CompassExperience)).Set("exp", bag.CompassExperience).Set("count", 1).Set("stamp", 0));

    // A set for treasure hunters adds to what the level of the compass gives, both are the same properties in the client
    internal static double AccuracyOf(Bag bag) => Treasures.Skill(bag.CompassExperience).Accuracy + bag.OfSuites().GetValueOrDefault("prop_num_rat_treasure_accurate");

    internal static int DigTimeOf(Bag bag) => (int)(DigTime * (1 - bag.OfSuites().GetValueOrDefault("prop_num_rat_treasure_time_reduce")));
    internal static double ExtraOf(Bag bag) => Treasures.Skill(bag.CompassExperience).Extra + bag.OfSuites().GetValueOrDefault("prop_num_rat_treasure_extra");

    static string TreasureList(int scene) => "\0\0TreasureMapItemList." + scene;

    /// <summary>All maps of the character. New: the places it got one for, the client then tells of it.</summary>
    static async Task SendTreasures(Connection c, CancellationToken stop, IEnumerable<int>? added = null)
    {
        if (c.Items is not { } bag) return;
        var maps = bag.Maps();
        double accuracy = c.Accuracy = AccuracyOf(bag);
        var values = new LuaTable().Set("\0\0TreasureMapSystem.nResetNum", (long)bag.MapResets(Loot.Period(1, DateTime.Now)));
        foreach (int scene in Treasures.Maps) values.Set(TreasureList(scene), new LuaTable([.. maps.Where(m => m.Scene == scene).Select(m => (object?)(long)m.Uid)]));
        foreach (var m in maps)
        {
            string name = $"\0\0TreasureMapItemInfo.{m.Uid}.";
            var (x, y, ratio) = Treasures.Picture(m, accuracy);
            values.Set(name + "szItemTID", $"{m.Kind.Item >> 24}_{m.Kind.Item & 0xFFFFFF}").Set(name + "dwSceneTID", (long)m.Scene).Set(name + "bUnseal", m.Open).Set(name + "bMarkedOnMap", m.Marked);
            // Where to dig is not told before the survey
            if (m.Open) values.Set(name + "fFakeX", x).Set(name + "fFakeY", y).Set(name + "fMapRatio", ratio)
                .Set(name + "szBonusType", m.Bonus switch { Treasures.Bonus.Num => "num", Treasures.Bonus.Quality => "quality", _ => "" });
        }
        var events = new LuaTable().Set("UpdateTreasureMapItemCVEvent|\0\0TreasureMapSystem.nResetNum", true);
        foreach (int scene in added?.Distinct() ?? []) events.Set("AddTreasureMapItemCVEvent|" + TreasureList(scene), true);
        await c.Send(stop, CustomValues, Pid(c.Selected!), values, false, events);
    }

    /// <summary>After a purchase or a box: saves and tells what is new.</summary>
    async Task NewTreasures(Connection c, CancellationToken stop)
    {
        if (c.Items is not { } bag || bag.NewMaps.Count == 0) return;
        int[] scenes = [.. bag.NewMaps];
        bag.NewMaps.Clear();
        Store(c, ItemKey, bag.Save());
        await SendTreasures(c, stop, scenes);
    }

    /// <summary>The chests of the surveyed maps, on arrival. The compass points at them unless the player switched it off.</summary>
    void PresentTreasures(Connection c)
    {
        if (c.Place.Copy is not null || c.Items is not { } bag) return;
        var here = bag.Maps().Where(m => m.Open && m.Scene == c.Place.Map).ToArray();
        foreach (var m in here) Present(c, Treasures.ChestOf(m));
        if (here.Length > 0 && !c.CompassOff) _fight.Sense(Pid(c.Selected!), true);
    }

    static bool AtStar(Place at) => Travel.Stations.Values.Any(s => s.Map == at.Map && Math.Pow(s.X - at.X, 2) + Math.Pow(s.Y - at.Y, 2) < StarReach * StarReach && Math.Abs(s.Z - at.Z) < 600);

    /// <summary>At a Dragonstar the compass surveys all maps of this place, anywhere else it is switched on and off.</summary>
    async Task UseCompass(Connection c, CancellationToken stop)
    {
        long pid = Pid(c.Selected!);
        if (c.Items is not { } bag || !Allowed(c, c.Watch.Casts.Take(), "too many skills at once")) return;
        if (!_fight.IsCalm(pid) || c.Watching is not null) { await Tell(c, "The compass cannot be used now.", stop); return; }
        int Sealed() => bag.Maps().Count(m => !m.Open && m.Scene == c.Place.Map);
        if (c.Place.Copy is null && Sealed() is > 0 and var count)
        {
            if (AtStar(c.Place))
            {
                _fight.Dismount(pid);
                await Cast(c, Treasures.SurveyTime(count, bag.CompassExperience), "Surveying", async () =>
                {
                    if (!Holds(c) || !AtStar(c.Place)) return false;
                    foreach (var m in bag.Maps().Where(m => !m.Open && m.Scene == c.Place.Map)) bag.PutMap(m with { Open = true });
                    c.CompassOff = false;
                    Store(c, ItemKey, bag.Save());
                    await SendTreasures(c, CancellationToken.None);
                    PresentTreasures(c);
                    await Tell(c, "Your treasure maps of this place are surveyed. The map shows where to dig, the compass points there when you are close.", CancellationToken.None);
                    return true;
                }, stop);
                return;
            }
            await Tell(c, "To survey your treasure maps of this place use the compass at a Dragonstar.", stop);
        }
        c.CompassOff = !_fight.Sense(pid, null);
    }

    /// <summary>The player clicks the chest of a map. False if it is none.</summary>
    async Task<bool> TreasureTalk(Connection c, long uid, CancellationToken stop)
    {
        if (!Treasures.IsChest(uid)) return false;
        if (c.Items is not { } bag) return true;
        Treasures.Map? Buried() => c.Place.Copy is null ? bag.Maps().FirstOrDefault(m => m.ChestUid == uid && m.Open && m.Scene == c.Place.Map) : null;
        bool Close(Treasures.Map m) => Math.Pow(m.Place[0] - c.Place.X, 2) + Math.Pow(m.Place[1] - c.Place.Y, 2) < DigReach * DigReach && Math.Abs(m.Place[2] - c.Place.Z) < 300;
        if (Buried() is not { } map || !Allowed(c, Close(map), "treasure too far away")) return true;
        await Cast(c, DigTimeOf(bag), "Digging", async () =>
        {
            if (Buried() is not { } found || !Holds(c) || !Allowed(c, Close(found), "treasure too far away")) return false;
            var skill = Treasures.Skill(bag.CompassExperience);
            var finds = Config.Now.Rates.Drops > 0 ? Treasures.Open(found, ExtraOf(bag), Random.Shared) : [];
            bag.DropMap(found);
            foreach (var (item, count) in finds) if (Items.Of(item) is not null && Fitting(bag, item, count) is > 0 and var fits) bag.Give(item, fits);
            bag.CompassExperience += Treasures.ExperienceOf(found.Kind.Quality);
            Store(c, ItemKey, bag.Save());
            Unbury(c, found);
            await SendTreasures(c, CancellationToken.None);
            await c.Send(CancellationToken.None, CollectionGrown, Treasures.Compass, Treasures.LevelOf(bag.CompassExperience), bag.CompassExperience);
            if (Treasures.Skill(bag.CompassExperience) != skill) TellCompass(c);
            if (bag.Waiting > 0) await Tell(c, "Your bag is full. The loot waits until there is room.", CancellationToken.None);
            await ItemNews(c, CancellationToken.None);
            c.Log($"Treasure of map {found.Kind.Item} on {found.Scene}: {string.Join(", ", finds.Select(f => $"{f.Count} x {f.Item}"))}");
            return true;
        }, stop);
        return true;
    }

    static void Unbury(Connection c, Treasures.Map m) { if (c.Hide(m.ChestUid)) c.Post(World.SyncLeave, World.Leave([m.ChestUid])); }

    /// <summary>How much the level of the compass adds: the window of the client counts with it.</summary>
    static void TellCompass(Connection c)
    {
        var skill = Treasures.Skill(c.Items!.CompassExperience);
        if (skill.Resets + skill.Limit > 0) c.Post(World.SyncUpdate, World.Compass(Pid(c.Selected!), skill.Resets, skill.Limit));
    }

    static Treasures.Map? MapNamed(Connection c, object?[] values) => values is [long scene, long uid, ..] ? c.Items!.Maps().FirstOrDefault(m => m.Scene == scene && m.Uid == uid) : null;

    async Task<bool> MarkTreasureButton(Connection c, object?[] values, CancellationToken stop)
    {
        if (values is not [long, long, ..]) return false;
        if (!Allowed(c, c.Watch.Treasure.Take(), "too many messages about treasure maps") || MapNamed(c, values) is not { Open: true } m) return true;
        c.Items!.PutMap(m with { Marked = !m.Marked });
        Store(c, ItemKey, c.Items.Save());
        await SendTreasures(c, stop);
        return true;
    }

    /// <summary>Another place for the same map. It stays surveyed.</summary>
    async Task<bool> ResetTreasureButton(Connection c, object?[] values, CancellationToken stop)
    {
        if (values is not [long, long, ..]) return false;
        if (!Allowed(c, c.Watch.Treasure.Take(), "too many messages about treasure maps") || MapNamed(c, values) is not { } m) return true;
        var bag = c.Items!;
        long day = Loot.Period(1, DateTime.Now);
        if (!m.Open || c.Place.Copy is not null || c.Place.Map != m.Scene) { await Tell(c, "Only a surveyed map of the place you are in can be reset.", stop); return true; }
        if (bag.MapResets(day) >= Treasures.ResetsOf(bag.CompassExperience)) { await Tell(c, "You cannot reset more maps today. It starts anew at 6:00.", stop); return true; }
        int spots = Treasures.PlacesOn(m.Scene).Length;
        Unbury(c, m);
        bag.CountMapReset(day);
        bag.PutMap(m with { Spot = spots > 1 ? (m.Spot + 1 + Random.Shared.Next(spots - 1)) % spots : 0 });
        Store(c, ItemKey, bag.Save());
        await SendTreasures(c, stop);
        PresentTreasures(c);
        return true;
    }

    async Task<bool> DiscardTreasureButton(Connection c, object?[] values, CancellationToken stop)
    {
        if (values is not [long, long, ..]) return false;
        if (!Allowed(c, c.Watch.Treasure.Take(), "too many messages about treasure maps") || MapNamed(c, values) is not { } m) return true;
        c.Items!.DropMap(m);
        Store(c, ItemKey, c.Items.Save());
        Unbury(c, m);
        await SendTreasures(c, stop);
        return true;
    }

    /// <summary>A box of maps for the current map. False if the item is none.</summary>
    async Task<bool> TreasureBox(Connection c, int place, int slot, CancellationToken stop)
    {
        var bag = c.Items!;
        if (bag.At(place, slot) is not { } box || !Treasures.Boxes.TryGetValue(box.Tid, out var holds)) return false;
        if (c.Place.Copy is not null || Treasures.Draw(bag, Treasures.Leads.Here, c.Place.Map, holds.Maps) is not { } scenes)
        {
            bag.Refuse(place, slot);
            await Tell(c, $"There is no room for {holds.Maps} treasure maps of this place, or it has none.", stop);
        }
        else if (bag.Consume(place, slot, 1)) foreach (int scene in scenes) bag.AddMap(scene, 0);
        await ItemNews(c, stop);
        await NewTreasures(c, stop);
        return true;
    }

    /// <summary>"!compass", for every player, in case the client offers no other way to use it.</summary>
    async Task<bool> CompassCommand(Connection c, string line, CancellationToken stop)
    {
        if (!line.Trim().Equals("!compass", StringComparison.OrdinalIgnoreCase)) return false;
        if (!Allowed(c, c.Watch.Lines.Take(), "too many chat lines")) return true;
        await With(c, stop, async () => { if (c.InWorld && c.Selected is not null && Holds(c)) await UseCompass(c, stop); });
        return true;
    }
}
