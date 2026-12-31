namespace CloudriseReborn;

/// <summary>Maps, positions and who sees whom.</summary>
sealed partial class Game
{
    async Task<bool> WorldMessage(Connection c, int msg, object?[] a, CancellationToken stop)
    {
        switch (msg)
        {
            case 97: // player position, sent on every frame
                if (c.InWorld && a.FirstOrDefault() is LuaTable at && Num(at["x"]) is { } x && Num(at["y"]) is { } y && Num(at["z"]) is { } z && InWorldBounds(x, y, z))
                {
                    if (CanStep(c, x, y, z)) { c.Place = c.Place with { X = x, Y = y, Z = z }; c.Watch.LostSince = null; }
                    else if (Environment.TickCount64 - (c.Watch.LostSince ??= Environment.TickCount64) > LostFor)
                    {
                        c.Watch.LostSince = null;
                        c.Log("Character is put back to the last valid place");
                        await GoTo(c, c.Place, stop);
                        break;
                    }
                    Moved(c);
                    ShareAim(c);
                    _fight.Stepped(Pid(c.Selected!), c.Place);
                    if (Areas.At(c.Place.Map, c.Place.X, c.Place.Y) is var area && area != c.Area)
                        await c.SendFrame(World.SyncUpdate, World.Area(Pid(c.Selected!), c.Area = area), stop);
                    if (c.Quests is { } active && Environment.TickCount64 - c.LookedAround > 500)
                    {
                        c.LookedAround = Environment.TickCount64;
                        // A client that cannot play the cutscene never reports its end.
                        if (c.Lifting is var (waiting, since) && Environment.TickCount64 - since > LongestCutscene)
                        {
                            await LiftTo(c, waiting.To, stop);
                            break;
                        }
                        if (c.Lifting is null && Travel.LiftAt(c.Place) is { } lift && (active.Active.ContainsKey(lift.Quest) || active.Done.Contains(lift.Quest)))
                        {
                            c.Lifting = (lift, Environment.TickCount64);
                            var body = c.Selected!["prop_base_skeleton"] is long s && s != 1 ? "female" : "male";
                            // id, length (0: the client's own), start soon, can be skipped
                            await c.Send(stop, World.CutsceneStart, $"{lift.Cutscene}_{body}", 0, true, true);
                        }
                        if (await Quests.Arrive(c, active, stop)) await SaveQuests(c, stop);
                        await LookAround(c, stop);
                        await WatchTitles(c, stop);
                        await WatchMausoleum(c, stop);
                        await WatchStory(c, stop);
                        await WatchScenes(c, stop);
                        await WatchBiography(c, stop);
                        await WatchWay(c, stop);
                        await Quests.WatchTalks(c, stop);
                        if (!c.InWorld) break; // it can lead to another map
                    }
                    while (c.Quests is { } mine && c.Defeated.TryDequeue(out var won))
                    {
                        var (kind, level, share) = won;
                        if (await Quests.Defeated(c, mine, kind, stop)) await SaveQuests(c, stop);
                        await CountActivity(c, Activities.Bounty, kind, stop);
                        await AstralVictory(c, kind, stop);
                        c.Items?.Pay((long)Math.Ceiling(Items.EnemyMoney * share));
                        if (c.Mall?.Rules() is { Enabled: true } shop) c.Mall.Pay((long)Math.Ceiling(shop.EnemyCoins * share));
                        if (c.Items is { } own) own.Gain((long)Math.Ceiling(Levels.OfEnemy(level, own.Level) * share * _guilds.KillFactor(Pid(c.Selected!))));
                    }
                    while (c.Achieved.TryDequeue(out var done)) await CountActivity(c, done.Kind, done.What, stop);
                    await CountBosses(c, stop);
                    await TakeLoot(c, stop);
                    if (c.BountyDay != Loot.Period(1, DateTime.Now)) { await SendBounties(c, stop); await SendSpirits(c, stop); await SendWorldBosses(c, stop); await SendActivities(c, stop); await SendCalendar(c, stop); if (c.Quests is { } journal) await SendBook(c, Friendship.Earned(journal), false, stop); await SendTreasures(c, stop); } // some can be hunted again
                    await ItemNews(c, stop);
                    if (DateTime.UtcNow - c.PlaceSaved > TimeSpan.FromSeconds(30)) { SaveOnline(c); SavePlace(c); }
                }
                break;
            case World.CutsceneEnded when c.InWorld && c.Lifting is var (up, _): // watched or skipped
                await LiftTo(c, up.To, stop);
                break;
            case World.CutsceneEnded when c.InWorld && c.Watching is not null:
                await EndScene(c, stop);
                break;
            case 262 when c.InWorld && a.FirstOrDefault() is long id: // travel point clicked on the map
                if (Travel.Stations.TryGetValue((int)id, out var station)) await GoTo(c, station.Place, stop);
                else c.Log($"Travel point {id} is unknown");
                break;
            case World.Unstuck:
                if (a.Length == 0 && c.InWorld && c.Lifting is null && Allowed(c, c.Place.Map != 2050, "unstuck is unavailable on this map"))
                    _fight.Fall(Pid(c.Selected!));
                break;
            default:
                return false;
        }
        return true;
    }

    async Task<bool> WorldFrame(Connection c, int type, byte[] p, CancellationToken stop)
    {
        switch (type)
        {
            case World.ClientTimeSync:
                await WatchHints(c, stop);
                await c.SendFrame(World.TimeSync, World.TimeReply(p), stop);
                break;
            case World.ClientEnter when c.InWorld: // the player was only set down elsewhere (LiftTo), its actor is still there
                c.Log("← Second entry");
                await c.SendFrame(World.SyncEnterFinish, World.EnterFinish(Pid(c.Selected!)), stop); // the client holds back all its messages until it gets this
                await ShowMausoleum(c, stop);
                break;
            case World.ClientEnter when c.Selected is { } actor && Holds(c):
                long pid = Pid(actor);
                c.Items ??= Bag.From(actor[ItemKey] as LuaTable, actor["prop_base_vocation"] is long job ? (int)job : 0);
                c.Quests ??= Quests.State.From(actor[QuestKey] as LuaTable, actor["prop_base_vocation"] is long v ? (int)v : 0);
                c.Items.CatchUp(c.Quests.Done.Where(Quests.All.ContainsKey).Select(id => Quests.All[id].Level));
                c.Quests.Level = c.Items.Level;
                OpenWallet(c, actor);
                ShowSavedPortrait(actor, c.Items);
                LearnToFly(c);
                UseStars(c);
                c.AstralTold = AstralNow(c);
                c.Outfit = World.Outfit.From(c.Items, c.Mall);
                EndTitles(c.Items);
                c.Titles = Titles.WornBy(c.Items);
                c.Log($"← Map loaded, character {pid} enters the world");
                c.Resources ??= new(actor["prop_base_vocation"] is long way ? (int)way : 0, Combat.MasteryOf(actor[IStorage.PreferenceKey] as LuaTable) == 1);
                c.Team = _teams.IdOf(pid);
                _guilds.Prepare(c);
                c.Area = Areas.At(c.Place.Map, c.Place.X, c.Place.Y);
                await c.SendFrame(World.SyncEnter, World.Enter(pid, actor, c.Place, c.Outfit, c.Items, c.Resources, c.Team, c.Mounts, c.Guild.Entered, GrowthOf(c), c.Titles, c.Mall?.Wallet), stop);
                await c.SendFrame(World.SyncEnterFinish, World.EnterFinish(pid), stop);
                c.Show(pid);
                _friends.Open(c); // from here on others can reach the player
                var met = Appear(c, pid);
                foreach (var m in c.Items.All()) await c.Send(stop, (int)m[0]!, m[1..]);
                await c.Send(stop, Titles.Whole, Titles.ListOf(c.Items)); // before the quests, which can add one
                foreach (var e in _fight.On(c.Place.Scene)) if (!IsOfMausoleum(c.Place.Map, e.Npc.Tid)) Present(c, e); // those come with the vision
                foreach (var flag in _fight.FlagsOn(c.Place.Scene)) PutUp(c, flag);
                (c.Watching, c.Telling) = (null, null);
                c.Quests.Standing.Told = false;
                var (daily, over) = ArrivingActivities(c);
                var absent = Quests.DoublesFor(c.Quests, c.Place.Map, _ => false).Where(d => !d.Shown).Select(d => d.Npc.Uid).ToHashSet();
                await Quests.Enter(c, c.Quests, stop, n => !IsAwaited(c.Place, n.Uid) && !IsOfMausoleum(c.Place.Map, n.Tid) && !absent.Contains(n.Uid) && (n.Tid != RespawnPoint || UsesRespawnPoints(c)), daily, over);
                await Biographies.Send(c, c.Quests, stop);
                PresentExits(c);
                await SaveQuests(c, stop, arriving: true); // some begin and end on arrival
                await EnterMausoleumMap(c, stop);
                await ShowZones(c, stop);
                PresentChests(c);
                PresentTreasures(c);
                ShowProgress(c);
                if (c.Place.Copy is { } entered && Dungeons.All.ContainsKey(entered.Map) && !IsCleared(entered.Map, entered.Uid)) await Tell(c, "The way out appears after the last boss. To leave earlier type !leave", stop);
                await c.Send(stop, ExteriorAll, c.Mall!.Wardrobe());
                await SendCoins(c, stop);
                await SendMounts(c, stop);
                await SendBounties(c, stop);
                await SendSpirits(c, stop);
                await SendTreasures(c, stop);
                TellCompass(c);
                await SendWorldBosses(c, stop, arriving: true);
                await ArriveAtCalendar(c, stop);
                await c.Send(stop, Talents.All, pid, Talents.List(Learn(c)));
                var pages = c.Selected![IStorage.PreferenceKey] as LuaTable;
                await c.Send(stop, Astral.All, Astral.Whole(c.Items.Vocation, pages));
                // Property 1386 alone does not fire the event that fills the star map selectors.
                await c.Send(stop, Combat.ConfigurationSync, Combat.ConfigurationsOf(pages));
                c.Skills = SkillLevels(c);
                c.Log($"Skills: {c.Skills}");
                if (_cooldowns.Of(Pid(c.Selected!)) is { Hash.Count: > 0 } resting) await c.Send(stop, Cooldowns.All, resting);
                if (_cooldowns.ChargesOf(pid) is { Hash.Count: > 0 } used) await c.Send(stop, Cooldowns.AllCharges, used);
                await SendReputations(c, stop); // the client goes through all NPCs again when it gets this
                _fight.Arrived(pid);
                await EnterHints(c, stop);
                ShowRespawnPoints(c); // only now a character that had fallen is alive again
                ShareEffects(pid, met);
                _teams.Entered(c);
                _friends.Entered(c);
                _mail.Entered(c);
                _guilds.Entered(c);
                await HomeEntered(c, stop);
                await EnterLesson(c, stop);
                break;
            case World.ClientLeave:
                c.Log("← Client leaves the game world");
                LeaveWorld(c);
                await c.Send(stop, World.LogoutMessage);
                break;
            case 8: // movement
                if (c.InWorld && Travel.Face(p) is { } face) c.Place = c.Place with { Face = face };
                break;
            default:
                return World.IsSightRequest(type, p);
        }
        return true;
    }

    /// <summary>Back to the character list. Nothing of the character stays behind for the next one.</summary>
    void LeaveWorld(Connection c)
    {
        CloseProgress(c);
        OnDisconnect(c);
        c.HideAll();
        c.HintsShown.Clear();
        c.Selected = null;
        c.Quests = null;
        c.Online = null;
        c.Brought = null;
        c.Way = new();
        c.Items = null;
        c.Mall = null;
        c.Mounts = null;
        c.Craft = null;
        c.Casting = null;
        c.Target = 0;
        c.Resources = null;
        c.Visit.Clear();
        c.Defeated.Clear();
        c.FieldDrops.Clear();
        c.Achieved.Clear();
        c.ActivitiesTold.Clear();
        c.Body = null;
    }

    /// <summary>Loads a map on the client. It answers with "client enter", then the player appears there.</summary>
    async Task GoTo(Connection c, Place at, CancellationToken stop)
    {
        _fight.StopSprint(Pid(c.Selected!));
        _fight.StopGesture(Pid(c.Selected!));
        CloseProgress(c);
        Vanish(c);
        if (at.Map == HomeRules.Map && at.Copy is null) at = at with { Copy = PlanetCopy(PlanetFor(c)) };
        c.Visit.Clear();
        if (at.Copy is null) c.Outside = null;
        else if (c.Place.Copy is null) c.Outside = c.Place;
        if (c.Guest != at.Copy) c.Guest = null;
        if (c.Body is { } body && Spirits.RealmOf(body.Map) != at.Map) c.Body = null;
        c.StrangerSince = null;
        c.Place = at;
        c.Watch.Steps.Fill();
        // The client keeps the player's own actor from map to map, moves it and takes all others away itself. Taking it away too would leave its
        // windows with an actor that is gone: icons and hints of skills stand still until the next login.
        long pid = Pid(c.Selected!);
        var known = c.HideAll();
        if (known.Contains(pid))
        {
            if (Config.Now.RebuildFigure) await c.SendFrame(World.SyncLeave, World.Leave(known), stop);
            else await c.Send(stop, World.SwitchScene, World.NextScene(at));
        }
        await c.Send(stop, World.LoadSceneMessage, World.LoadScene(pid, at));
    }

    /// <summary>
    /// Sets the player down elsewhere on its map, without taking its actor away. The client moves it itself. A new actor would leave the
    /// area's music silent until the player reaches an area with other music: the client stops it, but thinks it is still playing.
    /// </summary>
    async Task LiftTo(Connection c, Place at, CancellationToken stop)
    {
        c.Lifting = null;
        _fight.StopSprint(Pid(c.Selected!));
        c.Place = at;
        c.Watch.Steps.Fill();
        await c.Send(stop, World.LoadSceneMessage, World.LoadScene((long)c.Selected!["pid"]!, at)); // an "entry" follows
        Moved(c);
    }

    List<long>? Appear(Connection c, long pid)
    {
        lock (_world)
        {
            _online[pid] = c;
            c.Shown = c.Place;
            c.ShownAt = 0;
            c.Walking = false;
            (c.Motion.Held, c.Motion.Jumped, c.Motion.Landed, c.Motion.SettleAt, c.Motion.Aim, c.Motion.Course) = (false, false, false, 0, 0, null);
            c.InWorld = true;
            (c.Online ??= OnlineTime.From(c.Selected?[IStorage.OnlineKey] as LuaTable)).Begin(Environment.TickCount64);
            return UpdateSight(c, pid, null, null);
        }
    }

    /// <summary>The player leaves its map, by travelling or by logging out.</summary>
    void Vanish(Connection c)
    {
        _trades.Left(c); // first, the client still listens
        lock (_world)
        {
            c.InWorld = false;
            c.Lifting = null;
            if (c.Selected is not { } actor || Pid(actor) is var pid && _online.GetValueOrDefault(pid) != c) return;
            var cell = Cell.At(c.Shown);
            RemoveFrom(cell, pid);
            _online.Remove(pid);
            foreach (long id in Nearby(cell)) if (_online[id].Hide(pid)) _online[id].Post(World.SyncLeave, World.Leave([pid]));
        }
        _fight.Abandon(Pid(c.Selected!));
    }

    const int LongestCutscene = 90_000; // milliseconds

    const int MoveInterval = 100; // milliseconds between two looks at how a player walks
    // In the air the others see a player this many steps ahead. With exactly one it is there just when the next message is due, and stops whenever that comes a little late.
    const double Ahead = 1.5;
    // On the ground they get a longer way and only hear again when the player leaves it, because every message sets the figure down anew and begins its move once more.
    const int WayAhead = 900, FirstWay = 300, TellBefore = 300, HaltAfter = 50; // milliseconds
    const double OffCourse = 30, Turned = 8; // units, degrees
    const double RunSpeed = 500;

    /// <summary>
    /// Passes a position on. The client reports it on every frame. The others see the player walk ahead of the last report, so that it does not stop between
    /// two messages, and then to where it really stopped.
    /// </summary>
    void Moved(Connection c)
    {
        var m = c.Motion;
        long now = Environment.TickCount64, passed = now - c.ShownAt;
        if (m.Last.X != c.Place.X || m.Last.Y != c.Place.Y || m.Last.Z != c.Place.Z) m.Last = (c.Place.X, c.Place.Y, c.Place.Z, now);
        bool halted = m.Course is not null && now - m.Last.At >= HaltAfter; // its figure goes on for the others until they hear of it
        if (passed < MoveInterval && !halted) return;
        double dx = c.Place.X - c.Shown.X, dy = c.Place.Y - c.Shown.Y, dz = c.Place.Z - c.Shown.Z, way = Math.Sqrt(dx * dx + dy * dy + dz * dz);
        bool walking = way >= 1 && !halted;
        bool settle = m.SettleAt != 0 && now >= m.SettleAt && (m.Landed || !walking);
        if (!walking && !c.Walking && c.Place.Face == c.Shown.Face && !settle) return;
        if (settle) (m.Jumped, m.Landed, m.SettleAt) = (false, false, 0);
        else if (m.Jumped && !m.Landed && walking != c.Walking) m.SettleAt = walking ? 0 : now + SettleAfter; // at its highest point a jump seems to stand for a moment
        long pid = Pid(c.Selected!);
        double pace = _fight.PaceOf(pid), usual = RunSpeed * pace, speed = c.Walking && walking ? way * 1000 / Math.Max(1, passed) : Math.Max(500, way * 1000 / Math.Max(1, passed));
        bool steady = walking && way <= MostSpeed * Hurry(c, pid) * MoveInterval / 1000;
        bool ground = OnFoot(c, pid, walking, dx, dy, dz, speed, usual);
        double flat = Math.Sqrt(dx * dx + dy * dy);
        byte[]? frame = null, legs = null;
        Place goal = c.Place;
        (double, double, double, double, double, long, int)? course = null;
        if (ground && steady && flat >= 1)
        {
            // How long the first step took is not known, and the reports never come evenly.
            if (!c.Walking || Math.Abs(speed - usual) < usual * 0.15) speed = usual;
            if (m.Course is { } old && !settle && now - old.At < old.For - TellBefore && Math.Abs(Math.IEEERemainder(c.Place.Face - old.Face, 360)) <= Turned
                && Math.Sqrt(Math.Pow(old.X + old.Vx * (now - old.At) / 1000 - c.Place.X, 2) + Math.Pow(old.Y + old.Vy * (now - old.At) / 1000 - c.Place.Y, 2)) <= OffCourse)
                course = old; // they see it where it is
            else
            {
                double vx = dx / flat * speed, vy = dy / flat * speed;
                int lasts = c.Walking ? WayAhead : FirstWay;
                goal = c.Place with { X = c.Place.X + vx * lasts / 1000, Y = c.Place.Y + vy * lasts / 1000 };
                course = (c.Place.X, c.Place.Y, vx, vy, c.Place.Face, now, lasts);
                frame = World.MoveTo(pid, c.Place, goal, speed, true, true);
                legs = World.Pace(pid, pace);
            }
        }
        else
        {
            // Predict a short horizontal step only. Extending the descent of a jump can put the goal below ground.
            if (steady) goal = c.Place with { X = c.Place.X + dx * Ahead, Y = c.Place.Y + dy * Ahead };
            frame = World.MoveTo(pid, c.Place, goal, speed, ground && !walking);
        }
        List<long>? met;
        lock (_world)
        {
            if (_online.GetValueOrDefault(pid) != c) return;
            var previous = Cell.At(c.Shown);
            c.Shown = c.Place;
            c.ShownAt = now;
            c.Walking = walking;
            m.Course = course;
            met = UpdateSight(c, pid, previous, frame);
            if (met is { Count: > 0 }) m.Course = null; // who has just come into sight hears of the walk with the next step
            if (legs is not null) foreach (var o in Viewers(pid)) if (o != c) o.Post(World.SyncUpdate, legs);
        }
        if (legs is not null) _ = KeepLegsMoving(c, pid, pace, now);
        ShareEffects(pid, met);
    }

    /// <summary>
    /// The client looks for the animation of a walk when the pace (1325) changes. As the move begins that can be too early, as with enemies (see Fight.SetOff),
    /// so it changes by a hundredth a moment later.
    /// </summary>
    async Task KeepLegsMoving(Connection c, long pid, double pace, long since)
    {
        await Task.Delay(80);
        if (_fight.PaceOf(pid) != pace) return; // not under the lock below, a fight takes the two the other way round
        var frame = World.Pace(pid, pace + 0.01);
        lock (_world)
            if (_online.GetValueOrDefault(pid) == c && c.Motion.Course is { } course && course.At == since)
                foreach (var o in Viewers(pid)) if (o != c) o.Post(World.SyncUpdate, frame);
    }

    /// <summary>
    /// Whether the others may let a player walk on their ground. Everything else, jumps, falls, flights and the leaps of skills, needs the switch for the air,
    /// which moves a figure anywhere but shows no steps. The client does not say which it is, so the slope and the speed decide, both estimates.
    /// </summary>
    bool OnFoot(Connection c, long pid, bool walking, double dx, double dy, double dz, double speed, double usual) =>
        !c.Motion.Jumped && !_fight.IsAloft(pid) && (!walking || Math.Abs(dz) <= Math.Max(10, 1.2 * Math.Sqrt(dx * dx + dy * dy)) && speed <= Math.Max(usual, RunSpeed) * 1.4);

    void SavePlace(Connection c)
    {
        c.PlaceSaved = DateTime.UtcNow;
        Store(c, PlaceKey, LastingPlace(c).Save());
    }
}
