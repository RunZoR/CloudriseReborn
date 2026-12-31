using System.Collections.Immutable;

namespace CloudriseReborn;

/// <summary>
/// Homes: buying a plot, visiting, and what an island shows. Building is in Game.Furniture.cs, growing and making things in Game.HomeWork.cs.
/// Every planet of the client is a copy of the home map that is there while somebody is on it. What stands on an island is told when a player comes near it.
/// </summary>
sealed partial class Game
{
    const string HomeScript = "scripts/common/home/home_common.lua";
    // From the client
    const int BuyHome = 72, BuyFreeHome = 564, MoveHome = 515, ReturnHome = 146, NameHome = 13, OpenHome = 563, HomeMusic = 67, HomesOfPlanet = 94, ShareHome = 495, UnshareHome = 552;
    // To the client: about the own home
    const int OwnHome = 21, HomeBought = 134, HomeMoved = 653, HomeReturned = 200, HomeNamed = 222, HomeMusicSet = 254, GuestChanged = 283, HomeLog = 679, HomeResources = 128, HomeLevel = 90,
        FacilityLevel = 464, LandLevel = 696, NeighbourList = 54;
    // To the client: about the island it is on
    const int IslandEntered = 392, IslandLeft = 388, IslandAgain = 586, IslandLevel = 617, IslandFacility = 218, IslandLand = 755, IslandName = 116, IslandMusic = 52, IslandStock = 738, IslandGuest = 403, PlanetHomes = 425;

    /// <summary>What the server remembers about a player on the home map.</summary>
    public sealed class HomeVisit
    {
        public int Island;
        public bool RefreshLand, BuildBar;
        public (long Piece, int Slot, Place At, long Since)? Seat;
        public void Clear() => (Island, Seat, RefreshLand, BuildBar) = (0, null, false, false);
    }

    static long Milliseconds => DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
    static long InMilliseconds(DateTime t) => new DateTimeOffset(DateTime.SpecifyKind(t, DateTimeKind.Utc)).ToUnixTimeMilliseconds();

    // ---- where one is

    const string PlanetOwner = "planet:";
    static int PlanetOf(Place at) => at.Copy is { Map: HomeRules.Map } copy && copy.Owner.StartsWith(PlanetOwner, StringComparison.Ordinal) ? int.Parse(copy.Owner[PlanetOwner.Length..]) : 0;

    /// <summary>The planet somebody arrives on who did not name one: where it is already, else the own home.</summary>
    int PlanetFor(Connection c) => PlanetOf(c.Place) is > 0 and var here ? here : _homes.Of(c.Account) is { Stands: true } mine ? mine.Planet : HomeRules.FirstPlanet;

    /// <summary>Everybody on a planet is on the same copy of the map. Null if there are too many.</summary>
    Instance? PlanetCopy(int planet)
    {
        var middle = Travel.Command($"!map {HomeRules.Map}", 0) ?? HomeRules.OnIsland(1, up: 60);
        return _instances.Open(PlanetOwner + planet, middle, 1, Config.Now.Dungeons.MostCopies, i => Program.Log($"Copy {i.Uid} of the home map for planet {planet}"));
    }

    Home? HomeHere(Connection c) => c.InWorld && c.Visit.Island != 0 && PlanetOf(c.Place) is > 0 and var planet ? _homes.At(planet, c.Visit.Island) : null;
    static bool Owns(Connection c, Home h) => h.Account.Equals(c.Account, StringComparison.OrdinalIgnoreCase);
    static bool CanVisitPrivate(Connection c, Home h) => Owns(c, h) || c.Selected is { } me && h.Guests.ContainsKey(Pid(me));

    /// <summary>Those on the island of the home.</summary>
    Connection[] Around(Home h) => [.. SignedIn().Where(o => o.InWorld && o.Visit.Island == h.Island && PlanetOf(o.Place) == h.Planet)];
    void Show(Home h, params object?[] message)
    {
        var frame = Pickle.Pack(message);
        foreach (var o in Around(h)) o.Post(World.ScriptFrame, frame);
    }

    /// <summary>All characters of the account that are in the game.</summary>
    void TellOwner(Home h, params object?[] message)
    {
        foreach (var o in SignedIn().Where(o => o.InWorld && Owns(o, h))) o.Post(World.ScriptFrame, Pickle.Pack(message));
    }

    async Task HomeEntered(Connection c, CancellationToken stop)
    {
        if (c.Quests?.Done.Contains(4877) == true) await HomeIntro(c, stop);
        if (c.Place.Map != HomeRules.Map) { if (_homes.Of(c.Account) is not null) await SendOwnHome(c, stop); return; }
        await SendOwnHome(c, stop);
        await c.Send(stop, NeighbourList, Neighbours(PlanetOf(c.Place), c));
        await LookAround(c, stop);
        // The first island snapshot may arrive before itemplace.OnSceneInit has created the base models.
        c.Visit.RefreshLand = c.Visit.Island != 0;
        if (HomeHere(c) is { } h && Owns(c, h) && c.Quests is { } q && q.CanAccept(4875))
        {
            await Quests.Accept(c, q, 4875, stop);
            await SaveQuests(c, stop);
        }
    }

    async Task RefreshHomeLand(Connection c, CancellationToken stop)
    {
        if (!c.Visit.RefreshLand) return;
        c.Visit.RefreshLand = false;
        if (HomeHere(c) is { } home)
        {
            // The blueprint panel reads the personal slots, not the shared island snapshot.
            if (Owns(c, home)) await SendOwnHome(c, stop);
            await c.Send(stop, IslandAgain, home.Island, IslandView(home, c));
        }
    }

    // actor_manager reads a big-endian zero followed by the literal custom path.
    static readonly int[] ResidenceIds = [1, 10, 13]; // plant, harvest, craft
    static int ResidenceDay => DateOnly.FromDateTime(DateTime.Now.AddHours(-6)).DayNumber;

    static Task HomeIntro(Connection c, CancellationToken stop)
    {
        int day = ResidenceDay;
        var ids = new LuaTable();
        var counts = new LuaTable();
        var claimed = new LuaTable();
        foreach (int id in ResidenceIds)
        {
            var task = c.Quests!.Residence.GetValueOrDefault(id);
            ids.Array.Add((long)id);
            counts.Array.Add(task.Day == day ? (long)task.Count : 0L);
            claimed.Array.Add(task.Day == day && task.Claimed);
        }
        // The client populates the quest rows on PLAYER.EVENT_CUSTOM_VALUE_INIT.
        return c.Send(stop, 744, Pid(c.Selected!), new LuaTable().Set("\0\0HomeSystem.HomeIntro", 4)
            .Set("\0\0HomeSystem.QuestIDs", ids).Set("\0\0HomeSystem.QuestProgress", counts)
            .Set("\0\0HomeSystem.QuestFinished", claimed), true, null);
    }

    // Opening the summary sends four callbacks. Refresh once, without granting progress.
    async Task<bool> ResidenceSummary(Connection c, object?[] values, CancellationToken stop)
    {
        if (values is [4869L, 1L, 1L] && c.Quests?.Done.Contains(4877) == true && c.Watch.Home.Take())
            await HomeIntro(c, stop);
        return true;
    }

    bool ResidenceProgress(Connection c, int id, int amount)
    {
        if (c.Quests is not { } q || !q.Done.Contains(4877) || amount <= 0) return false;
        int day = ResidenceDay, target = HomeRules.Data.Tasks[id].Target;
        var old = q.Residence.GetValueOrDefault(id);
        if (old.Day == day && (old.Claimed || old.Count >= target)) return false;
        q.Residence[id] = (day, Math.Min(target, (old.Day == day ? old.Count : 0) + amount), false);
        Store(c, QuestKey, q.Save());
        return true;
    }

    async Task<bool> ResidenceReward(Connection c, object?[] values, CancellationToken stop)
    {
        if (values is not [long slot] || slot < 1 || slot > ResidenceIds.Length) return false;
        if (c.Quests is not { } q || !q.Done.Contains(4877) || c.Items is not { } bag || !c.Watch.Home.Take()) return true;
        int id = ResidenceIds[(int)slot - 1];
        var task = HomeRules.Data.Tasks[id];
        var state = q.Residence.GetValueOrDefault(id);
        if (state.Day != ResidenceDay || state.Claimed || state.Count < task.Target) return true;
        if (!bag.CanHold(task.Rewards)) { await Tell(c, "Make room in your bag first.", stop); return true; }
        using (_store.Together())
        {
            q.Residence[id] = (state.Day, state.Count, true);
            foreach (var reward in task.Rewards) bag.Give(reward.Id, reward.Count, reward.Bound);
            Keep(c);
            Store(c, QuestKey, q.Save());
        }
        await ItemNews(c, stop);
        await HomeIntro(c, stop);
        return true;
    }

    Task SendOwnHome(Connection c, CancellationToken stop) => c.Send(stop, OwnHome, OwnView(_homes.Of(c.Account), c), null, null);

    bool OnOwnPlot(Connection c) => HomeRules.OnPlot(c.Place, c.Visit.Island) && HomeHere(c) is { } home && Owns(c, home);

    // Local HUD effect only. Keep its instance separate from ascending combat buff IDs.
    const long BuildBarUid = int.MaxValue;
    static void BuildControls(Connection c, bool enter)
    {
        if (c.Visit.BuildBar == enter || c.Selected is not { } actor) return;
        c.Visit.BuildBar = enter;
        long pid = Pid(actor);
        // Buff 3082 shows the build board. The shortcut style is a separate local actor property.
        c.Post(World.SyncUpdate, World.ShortcutStyle(pid, enter ? 134 : 0));
        // The client binds build controls on the transition from view to build.
        c.Post(World.ScriptFrame, Pickle.Pack(World.InvokeClient, "HOME", enter ? "OnTriggerEnter" : "OnTriggerLeave"));
        c.Post(World.ScriptFrame, enter
            ? Pickle.Pack(Buffs.Begin, pid, new LuaTable(), new LuaTable(), 0, 0, true, 0, pid, 1, 3082, BuildBarUid)
            : Pickle.Pack(Buffs.End, pid, BuildBarUid));
    }

    /// <summary>Every half second while the player walks: has it come to another island, has it stood up?</summary>
    async Task LookAround(Connection c, CancellationToken stop)
    {
        if (c.Place.Map != HomeRules.Map) return;
        StandUpIfGone(c);
        int island = HomeRules.IslandAt(c.Place, c.Visit.Island);
        if (island != 0 && c.Place.Copy is not null && HomeRules.BelowPlot(c.Place, island)
            && !_fight.HasWings(Pid(c.Selected!)) && _fight.DeathOf(Pid(c.Selected!)) is null && c.Watch.Resync.Take())
        {
            StandUp(c);
            c.Log($"Housing: fall below planet {PlanetOf(c.Place)}, island {island} at ({c.Place.X:F0}, {c.Place.Y:F0}, {c.Place.Z:F0})");
            await GoTo(c, HomeArrival(c.Place.Copy, island), stop);
            return;
        }
        if (island == c.Visit.Island) { BuildControls(c, OnOwnPlot(c)); return; }
        StandUp(c);
        BuildControls(c, false);
        if (c.Visit.Island != 0) await c.Send(stop, IslandLeft, c.Visit.Island);
        c.Visit.Island = island;
        if (island == 0) return;
        var home = HomeHere(c);
        await c.Send(stop, IslandEntered, island, home is null ? null : IslandView(home, c));
        BuildControls(c, OnOwnPlot(c));
    }

    /// <summary>A plot has another home now, or none.</summary>
    void PlotChanged(int planet, int island)
    {
        var home = _homes.At(planet, island);
        foreach (var o in SignedIn().Where(o => o.InWorld && o.Visit.Island == island && PlanetOf(o.Place) == planet))
        {
            o.Visit.Seat = null;
            BuildControls(o, false);
            o.Post(World.ScriptFrame, Pickle.Pack(IslandLeft, island));
            o.Post(World.ScriptFrame, Pickle.Pack(IslandEntered, island, home is null ? null : IslandView(home, o)));
            BuildControls(o, OnOwnPlot(o));
        }
    }

    // ---- what the client gets to see

    /// <summary>The client compares this with the number of its own account.</summary>
    static long OwnerNumber(Home h, Connection viewer) => Owns(viewer, h) ? viewer.OwnNumber : 1_000_000_000 + h.Id;
    static LuaTable Twelve(Func<int, long> of) => new([.. Enumerable.Range(1, HomeRules.Kinds).Select(i => (object?)of(i))]);
    static LuaTable MostResources(Home h) { var most = HomeRules.Limits(h); return Twelve(i => most[i - 1]); }

    static LuaTable BaseView(Home h, Connection viewer) => new LuaTable()
        .Set("planet_id", h.Stands ? h.Planet : 0).Set("island_id", h.Island).Set("pid", !h.Stands ? 0 : h.Owner != 0 ? h.Owner : Owns(viewer, h) ? Pid(viewer.Selected!) : 1L).Set("name", h.Name)
        .Set("level", h.Level).Set("land_lv", h.Land).Set("own_timestamp", h.Id == 0 ? 0 : InMilliseconds(h.Bought)).Set("bgm", h.Music).Set("sys_rename", false).Set("sys_recycle", false).Set("socre", h.Points);

    // SetIndustryData compares both values. Upgrades here complete immediately.
    static LuaTable FacilityView(Home h) => new([.. Enumerable.Range(1, HomeRules.Facilities)
        .Select(i => (object?)new LuaTable().Set("level", h.Facility(i)).Set("upgrade_level", h.Facility(i)))]);

    static LuaTable SoilView(Home h, int soil)
    {
        var s = h.Soils.GetValueOrDefault(soil) ?? new(0, 0, 0, 0, 0);
        return new LuaTable().Set("type", HomeRules.KindOf(soil)).Set("idx", (soil - 1) % 2 + 1).Set("seed_id", s.Seed).Set("essence_id", s.Essence).Set("start_timestamp", s.Planted)
            .Set("water_times", s.Watered).Set("water_timestamp", s.WateredAt).Set("drop_id", 0).Set("grow_time", s.Seed == 0 ? 0 : (long)HomeRules.GrowthNeeded(h, s.Seed, s.Essence));
    }
    static LuaTable SoilsView(Home h) => new([.. Enumerable.Range(1, HomeRules.Soils).Select(i => (object?)SoilView(h, i))]);

    static LuaTable Keyed<K, V>(IEnumerable<KeyValuePair<K, V>> all, Func<K, object> key, Func<V, object?> value)
    {
        var t = new LuaTable();
        foreach (var (k, v) in all) t.Set(key(k), value(v));
        return t;
    }

    /// <summary>The whole own home. Without one the client needs the same table, with nothing in it.</summary>
    static LuaTable OwnView(Home? own, Connection c)
    {
        var h = own ?? new Home(0, c.Account, 0, 0, "", 0, "", DateTime.UtcNow);
        var recipes = Keyed(h.Recipes.Select(r => KeyValuePair.Create(r, true)), r => (long)r, _ => true);
        var guests = Keyed(h.Guests, p => p, g => new LuaTable().Set("pid", 0).Set("name", g.Name).Set("vocation", g.Vocation).Set("gid", ServerId));
        foreach (var (pid, t) in guests.Hash) ((LuaTable)t!).Hash[0] = new("pid", pid);
        return new LuaTable().Set("base", BaseView(h, c)).Set("resources", Twelve(i => h.Has(i))).Set("resources_max", MostResources(h)).Set("facilities", FacilityView(h)).Set("soils", SoilsView(h))
            .Set("recipes", new LuaTable().Set("recipe_map", recipes).Set("num", h.Recipes.Count))
            .Set("objects", new LuaTable().Set("obj_map", Keyed(h.Objects, id => (long)id, n => n)))
            .Set("essences", Keyed(h.Essences, id => (long)id, n => n))
            .Set("whitelist", new LuaTable().Set("list", guests).Set("num", h.Guests.Count))
            .Set("logs", new LuaTable()).Set("plans_info", PlansView(h)).Set("prefabs", PrefabsView(h)).Set("customs", new LuaTable());
    }

    /// <summary>A home as everybody sees it who stands on its island.</summary>
    static LuaTable IslandView(Home h, Connection viewer)
    {
        var objects = new Dictionary<int, long[]>();
        long[] Of(int id) => objects.TryGetValue(id, out var n) ? n : objects[id] = new long[3];
        foreach (var (id, n) in h.Objects) Of(id)[0] = n;
        foreach (var p in h.Pieces.Values) Of(p.Object)[p.White ? 2 : 1]++;
        var on = h.Pieces.Values.Where(p => p.Parent != 0).ToLookup(p => p.Parent, p => p.Uid);
        var decorations = new LuaTable().Set("version", BuildVersion).Set("inst_map", Keyed(h.Pieces, uid => uid, p => PieceView(p, on[p.Uid])))
            .Set("num", h.Pieces.Count).Set("point", h.Points).Set("render_cost", h.Render).Set("water_grid", new LuaTable([.. h.Pond.Select(n => (object?)n)])).Set("water_num", h.PondCells)
            .Set("bind_slots", new LuaTable());
        return new LuaTable().Set("owner", OwnerNumber(h, viewer)).Set("base", BaseView(h, viewer)).Set("facilities", FacilityView(h)).Set("soils", SoilsView(h))
            .Set("objects", new LuaTable().Set("num", h.Objects.Values.Sum()).Set("obj_map", Keyed(objects, id => (long)id, n => new LuaTable().Set("own_num", n[0]).Set("deco_num", n[1]).Set("white_num", n[2]))))
            .Set("decorations", decorations).Set("whitelist", Keyed(h.Guests, pid => pid, _ => true)).Set("prefabs", PrefabsView(h)).Set("customs", new LuaTable());
    }

    LuaTable Neighbours(int planet, Connection viewer) => Keyed(_homes.On(planet).Select(h => KeyValuePair.Create(h.Island, h)), i => (long)i, h => new LuaTable()
        .Set("owner", h.Account.Equals(viewer.Account, StringComparison.OrdinalIgnoreCase) ? viewer.OwnNumber : 1_000_000_000 + h.Id)
        .Set("name", h.Name).Set("player_name", h.OwnerName).Set("player_portrait", 0).Set("level", h.Level).Set("sys_rename", false));

    // ---- messages

    async Task<bool> HomeMessage(Connection c, int msg, object?[] a, CancellationToken stop)
    {
        if (msg is not (BuyHome or BuyFreeHome or MoveHome or ReturnHome or NameHome or OpenHome or HomeMusic or HomesOfPlanet or ShareHome or UnshareHome) && !IsBuilding(msg) && !IsHomeWork(msg)) return false;
        if (!c.InWorld || c.Selected is null || c.Items is null || !Holds(c)) return true;
        if (!Allowed(c, c.Watch.Home.Take(), "too many messages about homes")) return true;
        if (IsBuilding(msg)) { await Build(c, msg, a, stop); return true; }
        if (IsHomeWork(msg)) { await HomeWork(c, msg, a, stop); return true; }
        switch (msg)
        {
            case HomesOfPlanet when At(a, 0) is { } planet && HomeRules.IsPlanet(planet):
                await c.Send(stop, PlanetHomes, planet, Neighbours((int)planet, c));
                return true;
            case BuyHome when At(a, 0) is { } planet && At(a, 1) is { } island && a.ElementAtOrDefault(2) is string name:
                await Buy(c, planet, island, name, stop);
                return true;
            case BuyFreeHome when At(a, 0) is { } galaxy && a.ElementAtOrDefault(1) is string name:
                if (_homes.Free(galaxy) is not var (freePlanet, freeIsland)) await Tell(c, "There is no free plot in this galaxy", stop);
                else await Buy(c, freePlanet, freeIsland, name, stop);
                return true;
        }
        if (_homes.Of(c.Account) is not { Stands: true } mine) { await Tell(c, "You do not have a home", stop); return true; }
        switch (msg)
        {
            case MoveHome when At(a, 0) is { } planet && At(a, 1) is { } island:
                if (!CanTalk(c, n => n.Tid == HomeRules.Administrator)) break;
                if (!HomeRules.IsPlanet(planet) || island is < 1 or > HomeRules.Islands || _homes.Move(mine.Id, (int)planet, (int)island) is not { } moved) { await Tell(c, "This plot is not free", stop); break; }
                TellOwner(moved, HomeMoved, moved.Planet, moved.Island, InMilliseconds(moved.Bought));
                PlotChanged(mine.Planet, mine.Island);
                PlotChanged(moved.Planet, moved.Island);
                break;
            case ReturnHome:
                if (_homes.Change(mine.Id, h => h with { Island = 0 }) is not { } given) break;
                c.Log($"Home {given.Id} is given back");
                TellOwner(given, HomeReturned);
                PlotChanged(mine.Planet, mine.Island);
                break;
            case NameHome when a.ElementAtOrDefault(0) is string name:
                if (!IsHomeName(name = name.Trim())) { await Tell(c, "The name needs 2 to 10 letters or digits", stop); break; }
                if (_homes.Change(mine.Id, h => h with { Name = name }) is not { } named) break;
                TellOwner(named, HomeNamed, name);
                Show(named, IslandName, name);
                break;
            case OpenHome when a.ElementAtOrDefault(0) is bool open:
                if (_homes.Change(mine.Id, h => h with { Public = open }) is not null) await Tell(c, open ? "Everybody may visit your home now" : "Only you and those who build with you can travel to your home now", stop);
                break;
            case HomeMusic when a.ElementAtOrDefault(0) is null or string { Length: <= 64 } or long:
                var music = a.ElementAtOrDefault(0)?.ToString() ?? "";
                if (_homes.Change(mine.Id, h => h with { Music = music }) is not { } playing) break;
                TellOwner(playing, HomeMusicSet, music);
                Show(playing, IslandMusic, music);
                break;
            case ShareHome when a.ElementAtOrDefault(0) is long pid:
                if (pid == Pid(c.Selected) || !_store.People([pid]).TryGetValue(pid, out var person)) { await Tell(c, "There is no such player", stop); break; }
                if (mine.Guests.ContainsKey(pid)) break;
                if (mine.Guests.Count >= MostGuests) { await Tell(c, $"No more than {MostGuests} players can be on the guest list", stop); break; }
                if (_homes.Change(mine.Id, h => h with { Guests = h.Guests.SetItem(pid, new(person.Name, person.Vocation)) }) is not { } shared) break;
                TellOwner(shared, GuestChanged, pid, true, person.Name, person.Vocation, ServerId);
                Show(shared, IslandGuest, pid, true);
                break;
            case UnshareHome when a.ElementAtOrDefault(0) is long pid && mine.Guests.TryGetValue(pid, out var gone):
                if (_homes.Change(mine.Id, h => h with { Guests = h.Guests.Remove(pid) }) is not { } alone) break;
                TellOwner(alone, GuestChanged, pid, false, gone.Name, gone.Vocation, ServerId);
                Show(alone, IslandGuest, pid, false);
                break;
            default:
                c.Log($"Home message {msg}: unexpected values");
                break;
        }
        return true;
    }

    const int MostGuests = 50;
    static bool IsHomeName(string name) => new System.Globalization.StringInfo(name).LengthInTextElements is >= 2 and <= 10 && name.Length <= 40 && name.All(ch => char.IsLetterOrDigit(ch) || char.IsSurrogate(ch) || ch is ' ' or '\'' or '-');

    async Task Buy(Connection c, long planet, long island, string name, CancellationToken stop)
    {
        var bag = c.Items!;
        var rules = Config.Now.Housing;
        name = name.Trim();
        if (!CanTalk(c, n => n.Tid == HomeRules.Administrator)) return;
        if (!IsHomeName(name)) { await Tell(c, "The name needs 2 to 10 letters or digits", stop); return; }
        var old = _homes.Of(c.Account);
        if (old is { Stands: true }) { await Tell(c, "Your account has a home already", stop); return; }
        long price = old is null ? rules.FirstPrice : rules.NextPrice;
        if (bag.Money < price) { await Tell(c, $"A home costs {price} silver", stop); return; }
        Home? home;
        using (_store.Together())
        {
            home = HomeRules.IsPlanet(planet) && island is >= 1 and <= HomeRules.Islands ? _homes.Buy(c.Account, Pid(c.Selected!), NameOf(c), (int)planet, (int)island, name) : null;
            if (home is not null) { bag.Pay(-price); Keep(c); }
        }
        if (home is null) { await Tell(c, "This plot is not free", stop); return; }
        await ItemNews(c, stop);
        c.Log($"Home {home.Id} bought on planet {planet}, island {island}");
        HomeGrown(home);
        TellOwner(home, HomeBought, home.Planet, home.Island, InMilliseconds(home.Bought), home.Name, null);
        foreach (var o in SignedIn().Where(o => o.InWorld && Owns(o, home))) await SendOwnHome(o, stop);
        PlotChanged(home.Planet, home.Island);
        await c.Send(stop, HomeLog, new LuaTable(1, Milliseconds, NameOf(c), home.Planet, home.Island));
    }

    // ---- NPCs and travelling

    /// <summary>A click on something that belongs to the homes. False if it does not.</summary>
    async Task<bool> HomeTalk(Connection c, long uid, CancellationToken stop)
    {
        if (HomeRules.Of(uid) is not var (stand, turn) || stand.Map != c.Place.Map) return false;
        bool offer = stand.Map == HomeRules.Map && stand.Tid == HomeRules.Administrator
            && c.Quests is { } state && (state.CanAccept(4872) || state.CanAccept(4867));
        if (c.Quests is { } q && await Quests.Interact(c, q, uid, stop, activeOnly: !offer)
            && stand.Tid == HomeRules.Administrator) return true;
        Task Open(string function, params object?[] values) => c.Send(stop, World.InvokeClient, ["HomeSystem", function, .. values]);
        // The window works with the own home, which the client forgets with every map.
        if (c.Place.Map != HomeRules.Map) await SendOwnHome(c, stop);
        switch (stand.Tid)
        {
            case HomeRules.WorldPortal when stand.Map == HomeRules.Map:
                if (_fight.DeathOf(Pid(c.Selected!)) is null && c.Lifting is null && Travel.Stations.TryGetValue(HomeRules.Cloudrise, out var gate))
                    await GoTo(c, gate.Place, stop);
                return true;
            case HomeRules.Administrator when stand.Map == HomeRules.Map && _homes.Of(c.Account) is not { Stands: true }:
                await Open("OpenHomePurchaseUI", true, PlanetFor(c), uid);
                return true;
            case HomeRules.Administrator:
            case HomeRules.Portal or HomeRules.WorldPortal: await Open("OpenHomeTransportUI", true, PlanetFor(c), uid); return true;
        }
        var home = HomeHere(c);
        if (home is null) { await Tell(c, "Nobody lives here. The administrator in the middle of the planet sells this plot", stop); return true; }
        bool farm = stand.Tid == HomeRules.Soil;
        if (farm || stand.Tid == HomeRules.Lode) { await Open("OpenCroplandPanel", true, (farm ? 20 : 30) + turn, uid); return true; }
        if (!Owns(c, home)) { await Tell(c, $"This belongs to the home of {home.OwnerName}", stop); return true; }
        switch (stand.Tid)
        {
            case HomeRules.Board: await Open("ToggleMainUI"); break;
            case HomeRules.Bench: await Open("ToggleCraftFrame"); break;
            case HomeRules.Storehouse: await Open("OpenUpgradePanel", true, HomeRules.Store, uid); break;
            case HomeRules.Carpenter: await Open("OpenUpgradePanel", true, 4, uid); break;
            case HomeRules.Stone: await Open("OpenUpgradePanel", true, 5, uid); break;
            case HomeRules.Tailor: await Open("OpenUpgradePanel", true, 6, uid); break;
            case HomeRules.Smith: await Open("OpenUpgradePanel", true, 7, uid); break;
        }
        return true;
    }

    async Task<bool> ResidenceCommand(Connection c, string line, CancellationToken stop)
    {
        var command = line.Trim().ToLowerInvariant();
        var words = line.Trim().Split(' ', 4, StringSplitOptions.RemoveEmptyEntries);
        bool blueprint = words.Length > 0 && words[0].Equals("!blueprint", StringComparison.OrdinalIgnoreCase);
        if (!blueprint && command is not ("!build" or "!relocate")) return false;
        if (!Allowed(c, c.Watch.Lines.Take(), "too many chat lines")) return true;
        await With(c, stop, async () =>
        {
            if (!c.InWorld || c.Selected is null || !Holds(c)) return;
            if (blueprint)
            {
                if (!OnOwnPlot(c) || HomeHere(c) is not { } mine) { await Tell(c, "Stand on your own building plot.", stop); return; }
                if (words.Length == 1)
                {
                    await SendOwnHome(c, stop);
                    var slots = Enumerable.Range(1, PlanSlots).Select(i => $"{i}: {mine.Plans.GetValueOrDefault((0, i))?.Name ?? "-"}");
                    await Tell(c, string.Join(" / ", slots), stop);
                    return;
                }
                if (words.Length >= 3 && long.TryParse(words[2], out long slot) && slot is >= 1 and <= PlanSlots)
                {
                    int action = (words[1].ToLowerInvariant(), words.Length) switch
                    {
                        ("save", 3) => SavePlan, ("load", 3) => LoadPlan, ("name", 4) => NamePlan, _ => 0
                    };
                    if (action != 0)
                    {
                        await HomeMessage(c, action, action == NamePlan ? [slot, words[3]] : [slot], stop);
                        return;
                    }
                }
                await Tell(c, Help.First(h => h.Name == "blueprint").Text, stop);
                return;
            }
            if (command == "!build")
            {
                if (OnOwnPlot(c))
                {
                    BuildControls(c, true);
                    await c.Send(stop, World.InvokeClient, "HOME", "ChangeToBuildHome");
                }
                else await Tell(c, "Stand on your own building plot.", stop);
                return;
            }
            if (c.Place.Map == HomeRules.Map && _homes.Of(c.Account) is { Stands: true }
                && Quests.On(HomeRules.Map).FirstOrDefault(n => n.Tid == HomeRules.Administrator) is { } manager
                && CanTalk(c, n => n.Uid == manager.Uid))
                await c.Send(stop, World.InvokeClient, "HomeSystem", "OpenHomePurchaseUI", true, PlanetFor(c), manager.Uid);
            else await Tell(c, "Visit the residence manager on the home planet with an existing home.", stop);
        });
        return true;
    }

    static async Task<bool> HomeOnly(bool fits, Func<Task> act) { if (fits) await act(); return fits; }

    /// <summary>"Travel" in the window of the portal or on the map: planet and island, 0 for the middle.</summary>
    async Task<bool> HomeTravelButton(Connection c, object?[] values, CancellationToken stop)
    {
        if (values is not [long planet, long island, ..] || !HomeRules.IsPlanet(planet) || island is < 0 or > HomeRules.Islands) return false;
        await GoHome(c, (int)planet, (int)island, stop);
        return true;
    }

    async Task GoHome(Connection c, int planet, int island, CancellationToken stop)
    {
        if (_fight.DeathOf(Pid(c.Selected!)) is not null || c.Lifting is not null) return;
        if (c.Place.Copy is { Map: not HomeRules.Map }) { await Tell(c, "Leave the dungeon first", stop); return; }
        if (_homes.At(planet, island) is { Public: false } home && !Allowed(c, CanVisitPrivate(c, home), "this home is closed for visitors")) { await Tell(c, "This home is closed for visitors", stop); return; }
        if (PlanetCopy(planet) is not { } copy) { await Tell(c, "Too many planets are visited right now, please try again later", stop); return; }
        await GoTo(c, HomeArrival(copy, island), stop);
    }

    static Place HomeArrival(Instance copy, int island) => (island == 0 ? copy.Entry : HomeRules.OnIsland(island, up: 60)) with { Copy = copy };

    async Task HomeUnstuck(Connection c, CancellationToken stop)
    {
        if (c.Place.Map == HomeRules.Map && PlanetOf(c.Place) is > 0 and var planet) await GoHome(c, planet, c.Visit.Island, stop);
    }

    /// <summary>"!home": for testing, without silver and without waiting.</summary>
    async Task HomeCommand(Connection c, string[] w, CancellationToken stop)
    {
        Task Say(string text) => Tell(c, text, stop);
        var mine = _homes.Of(c.Account);
        if (w.Length < 2)
        {
            if (mine is not { Stands: true }) { await GoHome(c, PlanetFor(c), 0, stop); return; }
            await GoHome(c, mine.Planet, mine.Island, stop);
            return;
        }
        if (mine is null) { await Say("Buy a home first, from the administrator in the middle of a planet"); return; }
        bool given = int.TryParse(w.ElementAtOrDefault(2), out int n);
        Home? now = w[1].ToLowerInvariant() switch
        {
            "resources" => _homes.Change(mine.Id, h => h with { Resources = Enumerable.Range(1, HomeRules.Kinds).ToImmutableSortedDictionary(i => i, i => given ? Math.Clamp(n, 0L, 100_000) : HomeRules.Limits(h)[i - 1]) }),
            "furniture" => _homes.Change(mine.Id, h => h with { Objects = HomeRules.Data.Objects.Where(o => o.Value.Script is not "" || o.Key % 5 == 0 || o.Key == n || o.Key == HomeRules.Water)
                .Aggregate(h.Objects, (all, o) => all.SetItem(o.Key, Math.Max(all.GetValueOrDefault(o.Key), o.Key == HomeRules.Water ? HomeRules.MostWater : Math.Clamp(o.Value.Most == 0 ? 20 : o.Value.Most, 1, 20)))) }),
            "recipes" => _homes.Change(mine.Id, h => h with { Recipes = [.. HomeRules.Data.Recipes.Keys] }),
            "level" when given && n >= 1 && n <= HomeRules.LastLevel => _homes.Change(mine.Id, h => h with { Level = n }),
            "facilities" when given && n is >= 1 and <= 5 => _homes.Change(mine.Id, h => h with { Facilities = Enumerable.Range(1, HomeRules.Facilities).ToImmutableSortedDictionary(i => i, _ => (long)n) }),
            "grow" => _homes.Change(mine.Id, h => h with { Soils = h.Soils.ToImmutableSortedDictionary(s => s.Key, s => s.Value with { Planted = s.Value.Planted - HomeRules.GrowTime, WateredAt = 0 }) }),
            _ => null,
        };
        if (now is null) { await Say("Use: " + Help.First(h => h.Name == "home").Text); return; }
        foreach (var o in SignedIn().Where(o => o.InWorld && Owns(o, now))) await SendOwnHome(o, stop);
        foreach (var o in Around(now)) await o.Send(stop, IslandAgain, now.Island, IslandView(now, o));
        await Say("Done");
    }
}
