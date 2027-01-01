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
                    if (_fight.RidesTo(Pid(c.Selected!)) is { } on) { RideAlong(c, on); break; }
                    if (CanStep(c, x, y, z)) { c.Place = c.Place with { X = x, Y = y, Z = z }; c.Watch.LostSince = null; }
                    else if (Environment.TickCount64 - (c.Watch.LostSince ??= Environment.TickCount64) > LostFor)
                    {
                        c.Watch.LostSince = null;
                        c.Log("Character is put back to the last valid place");
                        await GoTo(c, c.Place, stop);
                        break;
                    }
                    if (await OutOfTheWorld(c, stop)) break;
                    Moved(c);
                    ShareAim(c);
                    _fight.Stepped(Pid(c.Selected!), c.Place);
                    if (Areas.At(c.Place.Map, c.Place.X, c.Place.Y) is var area && area != c.Area)
                        await c.SendFrame(World.SyncUpdate, World.Area(Pid(c.Selected!), c.Area = area), stop);
                    await Achieve(c, d => d.Walk(c.Place.Map, c.Place.X, c.Place.Y), stop);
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
                        CallRivals(c);
                        await LookAround(c, stop);
                        await WatchTitles(c, stop);
                        await WatchMausoleum(c, stop);
                        await WatchStory(c, stop);
                        await HoldAtGate(c, stop);
                        await WatchScenes(c, stop);
                        await WatchBiography(c, stop);
                        await WatchEvents(c, stop);
                        await Quests.WatchTalks(c, stop);
                        if (!c.InWorld) break; // it can lead to another map
                    }
                    while (c.Quests is { } mine && c.Defeated.TryDequeue(out var won))
                    {
                        var (kind, level, share) = won;
                        if (await Quests.Defeated(c, mine, kind, stop)) await SaveQuests(c, stop);
                        await CountActivity(c, Activities.Bounty, kind, stop);
                        await AstralVictory(c, kind, stop);
                        await AgendaVictory(c, kind, stop);
                        await Achieve(c, d => d.Count(Achievements.Enemy(kind)), stop);
                        if (c.Place.Copy is { } fought && Dungeons.All.ContainsKey(fought.Map)) 
                        {
                            await Achieve(c, d => d.Reach(Achievements.Boss(fought.Map, fought.Difficulty, kind), 1), stop);
                            if (fought.Progress is null && IsCleared(fought)) await Achieve(c, d => d.Reach(Achievements.Dungeon(fought.Map, fought.Difficulty), 1), stop); // raids do not count in percent
                        }
                        c.Items?.Pay((long)Math.Ceiling(Items.EnemyMoney * share));
                        if (c.Mall?.Rules() is { Enabled: true } shop) c.Mall.Pay((long)Math.Ceiling(shop.EnemyCoins * share));
                        if (c.Items is { } own) own.Gain((long)Math.Ceiling(Levels.OfEnemy(level, own.Level) * share * _guilds.KillFactor(Pid(c.Selected!))));
                    }
                    while (c.Happened.TryDequeue(out string? happened)) await Achieve(c, d => d.Count(happened), stop);
                    if (Interlocked.Exchange(ref c.Cleared, null) is { } cleared)
                    {
                        await AgendaCleared(c, cleared, stop);
                        await Achieve(c, d => d.Reach(Achievements.Dungeon(cleared.Map, cleared.Difficulty), 1), stop);
                    }
                    while (c.Achieved.TryDequeue(out var done))
                        if (done.Kind == Activities.Random) await CountRandom(c, stop); else await CountActivity(c, done.Kind, done.What, stop);
                    await CountBosses(c, stop);
                    await TakeLoot(c, stop);
                    if (c.BountyDay != Loot.Period(1, DateTime.Now)) { await SendBounties(c, stop); await SendSpirits(c, stop); await SendWorldBosses(c, stop); await SendActivities(c, stop); await SendCalendar(c, stop); if (c.Quests is { } journal) await SendBook(c, Friendship.Earned(journal), false, stop); await SendTreasures(c, stop); } // some can be hunted again
                    await ItemNews(c, stop);
                    if (DateTime.UtcNow - c.PlaceSaved > TimeSpan.FromSeconds(30)) { SaveOnline(c); SavePlace(c); }
                }
                break;
            case World.Freed when c.InWorld: // left and right mouse button in turn
                _fight.Freed(Pid(c.Selected!));
                break;
            case World.CutsceneEnded when c.InWorld && c.Lifting is var (up, _): // watched or skipped
                await LiftTo(c, up.To, stop);
                break;
            case World.CutsceneEnded when c.InWorld && c.Watching is not null:
                await EndScene(c, stop);
                break;
            case 262 when c.InWorld && a.FirstOrDefault() is long id: // travel point clicked on the map
                if (Travel.Stations.TryGetValue((int)id, out var station)) await TravelTo(c, station, a.ElementAtOrDefault(1) is true, stop);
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
                c.Motion.Put = null;
                await c.SendFrame(World.SyncEnterFinish, World.EnterFinish(Pid(c.Selected!)), stop); // the client holds back all its messages until it gets this
                await ShowMausoleum(c, stop);
                break;
            case World.ClientEnter when c.Selected is { } actor && Holds(c):
                long pid = Pid(actor);
                c.Items ??= Bag.From(actor[ItemKey] as LuaTable, actor["prop_base_vocation"] is long job ? (int)job : 0, (actor[IStorage.PreferenceKey] as LuaTable)?[Bag.RestKey] as LuaTable);
                c.Items.Way = (int)Combat.MasteryOf(actor[IStorage.PreferenceKey] as LuaTable);
                c.Items.Most = MostGear(c);
                c.Quests ??= Quests.State.From(actor[QuestKey] as LuaTable, actor["prop_base_vocation"] is long v ? (int)v : 0);
                c.Items.CatchUp(c.Quests.Done.Where(Quests.All.ContainsKey).Select(id => Quests.All[id].Level));
                c.Quests.Level = c.Items.Level;
                OpenWallet(c, actor);
                MovePortraits(c);
                ShowSavedPortrait(actor, c.Items);
                LearnToFly(c);
                UseStars(c);
                c.AstralTold = AstralNow(c);
                c.Outfit = World.Outfit.From(c.Items, c.Mall, actor[IStorage.PreferenceKey] as LuaTable);
                MoveTitles(c);
                EndTitles(c.Items);
                c.Titles = Titles.WornBy(c.Items);
                c.Log($"← Map loaded, character {pid} enters the world");
                c.Resources ??= new(actor["prop_base_vocation"] is long way ? (int)way : 0, Combat.MasteryOf(actor[IStorage.PreferenceKey] as LuaTable) == 1);
                c.Team = _teams.IdOf(pid);
                _guilds.Prepare(c);
                c.Area = Areas.At(c.Place.Map, c.Place.X, c.Place.Y);
                await c.SendFrame(World.SyncEnter, World.Enter(pid, actor, c.Place, c.Outfit, c.Items, c.Resources, c.Team, c.Mounts, c.Guild.Entered, GrowthOf(c), c.Titles, c.Mall?.Wallet), stop);
                await c.SendFrame(World.SyncEnterFinish, World.EnterFinish(pid), stop);
                await ShowDaylight(c, stop);
                await ShowAgenda(c, stop);
                await ShowChapters(c, stop);
                c.Show(pid);
                _friends.Open(c); // from here on others can reach the player
                CallRivals(c, arrives: true);
                var met = Appear(c, pid);
                foreach (var m in c.Items.All()) await c.Send(stop, (int)m[0]!, m[1..]);
                await c.Send(stop, Titles.Whole, Titles.ListOf(c.Items)); // before the quests, which can add one
                foreach (var e in _fight.On(c.Place.Scene)) if (!IsOfMausoleum(c.Place.Map, e.Npc.Tid)) Present(c, e); // those come with the vision
                foreach (var flag in _fight.FlagsOn(c.Place.Scene)) PutUp(c, flag);
                (c.Watching, c.Telling) = (null, null);
                c.Quests.Standing.Told = false;
                var (daily, over) = ArrivingActivities(c);
                var absent = Quests.DoublesFor(c.Quests, c.Place.Map, _ => false, n => !IsNotThereYet(c.Place, n)).Where(d => !d.Shown).Select(d => d.Npc.Uid).ToHashSet();
                await Quests.Enter(c, c.Quests, stop, n => c.Place.Copy?.Site is not null || IsNotThereYet(c.Place, n) || IsPicked(pid, n.Uid) || IsOfMausoleum(c.Place.Map, n.Tid) || absent.Contains(n.Uid) || Quests.IsIdle(c.Quests, c.Place.Map, n) || n.Tid == RespawnPoint && !UsesRespawnPoints(c), daily, over);
                await GrantCollections(c, stop, listed: true, back: true); // before the biographies, which can ask for them
                await ShowDeeds(c, stop); // these too
                await Biographies.Send(c, c.Quests, stop);
                PresentGates(c); // the last boss may have fallen while the player was still loading
                PresentBarrier(c);
                await SaveQuests(c, stop, arriving: true); // some begin and end on arrival
                await EnterMausoleumMap(c, stop);
                await ShowZones(c, stop);
                PresentChests(c);
                _fight.Blank(pid);
                PresentSite(c);
                PresentTreasures(c);
                PresentGleaming(c);
                await ArriveAtFishBook(c, stop);
                PresentThings(c);
                ShowProgress(c);
                if (c.Place.Copy is { } entered && Dungeons.All.ContainsKey(entered.Map) && !IsCleared(entered) && entered.See($"told/{pid}")) await Tell(c, "The way out appears after the last boss. To leave earlier use the button beside the map or type !leave", stop);
                await c.Send(stop, ExteriorAll, c.Mall!.Wardrobe());
                await SendCoins(c, stop);
                await SendMounts(c, stop);
                await TellElixirs(c, stop);
                await ShowShouts(c, stop);
                await SendBounties(c, stop);
                await SendAllies(c, stop);
                await SendSpirits(c, stop);
                await SendTreasures(c, stop);
                TellCompass(c);
                await SendWorldBosses(c, stop, arriving: true);
                await ArriveAtEvents(c, stop);
                await c.Send(stop, Talents.All, pid, Talents.List(Learn(c)));
                var pages = c.Selected![IStorage.PreferenceKey] as LuaTable;
                await c.Send(stop, Astral.All, Astral.Whole(c.Items.Vocation, pages));
                // Property 1386 alone does not fire the event that fills the star map selectors.
                await c.Send(stop, Combat.ConfigurationSync, Combat.ConfigurationsOf(pages));
                c.Skills = SkillLevels(c);
                c.SkillLevels = Combat.LevelsOf(c.Items.Vocation, GrowthOf(c));
                c.Log($"Skills: {c.Skills}");
                UnpackEffects(c);
                await ArriveAtCalendar(c, stop);
                await TellGear(c, true, stop);
                await SendPracticeList(c, stop);
                if (_cooldowns.Of(Pid(c.Selected!)) is { Hash.Count: > 0 } resting) await c.Send(stop, Cooldowns.All, resting);
                if (_cooldowns.ChargesOf(pid) is { Hash.Count: > 0 } used) await c.Send(stop, Cooldowns.AllCharges, used);
                if (_cooldowns.ItemsOf(pid) is { } rests) await c.Send(stop, (int)rests[0]!, rests[1..]);
                await SendReputations(c, stop); // the client goes through all NPCs again when it gets this
                _fight.Arrived(pid);
                await EnterHints(c, stop);
                ShowRespawnPoints(c); // only now a character that had fallen is alive again
                ShareEffects(pid, met);
                BringAllies(c);
                _teams.Entered(c);
                _friends.Entered(c);
                _mail.Entered(c);
                _guilds.Entered(c);
                await HomeEntered(c, stop);
                await OfferWay(c, stop);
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
        c.Greeted = false;
        c.Selected = null;
        c.Quests = null;
        c.Online = null;
        c.Brought = null;
        c.Items = null;
        c.Mall = null;
        c.Mounts = null;
        c.Collected = null;
        c.Craft = null;
        c.Casting = null;
        c.Target = 0;
        c.Resources = null;
        c.Visit.Clear();
        c.Defeated.Clear();
        (c.Before, c.Arrived, c.Way, c.LastWay) = (null, null, null, 0);
        c.FieldDrops.Clear();
        (c.Unpacked, c.CalendarShown, c.AgendaTold) = (false, false, false);
        c.Deeds = null;
        c.Achieved.Clear();
        c.ActivitiesTold.Clear();
        c.PracticeTold = null;
        c.Body = null;
    }

    const string EffectKey = "effects"; // among the settings of the character: the long effects it had when the player left

    void KeepEffects(Connection c)
    {
        var was = c.Selected![IStorage.PreferenceKey] as LuaTable;
        var kept = _fight.Carried(Pid(c.Selected!));
        if (kept.Array.Count == 0 && was?[EffectKey] is not LuaTable { Array.Count: > 0 }) return;
        var next = PlayerPreferences.With(was, EffectKey, kept);
        c.Selected = PlayerPreferences.With(c.Selected!, IStorage.PreferenceKey, next);
        Store(c, IStorage.PreferenceKey, next);
    }

    /// <summary>Once after the login the character gets back what it still has of its long effects. Without its buff a meal is over.</summary>
    void UnpackEffects(Connection c)
    {
        if (c.Unpacked || c.Selected is not { } actor || c.Items is not { } bag) return;
        c.Unpacked = true;
        _fight.CarryBack(Pid(actor), (actor[IStorage.PreferenceKey] as LuaTable)?[EffectKey] as LuaTable);
        if (bag.Meal.Count == 0) return;
        if (!_fight.Eaten(Pid(actor))) bag.Meal = new Dictionary<string, double>();
        ShowOutfit(c, bag);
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
        if (Secluded.Is(at.Map)) { if (!Secluded.Is(c.Place.Map)) c.Before = LastingPlace(c); c.Arrived = at; }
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
        LeaveEvents(c);
        lock (_world)
        {
            c.InWorld = false;
            c.Lifting = null;
            if (c.Selected is not { } actor || Pid(actor) is var pid && _online.GetValueOrDefault(pid) != c) return;
            var cell = Cell.At(c.Shown);
            RemoveFrom(cell, pid);
            _online.Remove(pid);
            foreach (long id in Nearby(cell)) if (_online[id].Hide(pid)) _online[id].Post(World.SyncLeave, World.Leave([pid, .. _fight.BeastsOf(pid)]));
        }
        _fight.Abandon(Pid(c.Selected!));
        SendPartnerOff(Pid(c.Selected!));
        WriteTryout(c);
    }

    const int LongestCutscene = 90_000; // milliseconds

    const int MoveInterval = 100; // milliseconds between two looks at how a player walks
    // In the air the others see a player this many steps ahead. With exactly one it is there just when the next message is due, and stops whenever that comes a little late.
    const double Ahead = 1.5;
    // On the ground they get a longer way and only hear again when the player leaves it, because every message sets the figure down anew and begins its move once more.
    const int WayAhead = 900, FirstStretch = 300, TellBefore = 300, HaltAfter = 50; // milliseconds
    const double OffCourse = 30, Turned = 8; // units, degrees
    const double RunSpeed = 500;

    /// <summary>
    /// Passes a position on. The client reports it on every frame. The others see the player walk ahead of the last report, so that it does not stop between
    /// two messages, and then to where it really stopped.
    /// </summary>
    void Moved(Connection c)
    {
        WalkOnSigns(c);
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
        // The client names whole layers of height as long as there is ground under the feet, in the air any height. What is much faster than running is the leap of a skill.
        bool leaps = m.Jumped && dz != 0 && now - m.JumpedAt < 1200;
        bool ground = !leaps && Floor.Holds(c.Place.Z) && !_fight.IsSoaring(pid) && !_fight.IsGliding(pid) && (!walking || speed <= Math.Max(usual, RunSpeed) * 1.4);
        Place Low(Place at) => ground ? at with { Z = Floor.Under(at.Z) } : at;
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
                int lasts = c.Walking ? WayAhead : FirstStretch;
                goal = c.Place with { X = c.Place.X + vx * lasts / 1000, Y = c.Place.Y + vy * lasts / 1000 };
                course = (c.Place.X, c.Place.Y, vx, vy, c.Place.Face, now, lasts);
                frame = World.MoveTo(pid, Low(c.Place), Low(goal), speed, true, true);
                legs = World.Pace(pid, pace);
            }
        }
        else
        {
            // Predict a short horizontal step only. Extending the descent of a jump can put the goal below ground.
            if (steady) goal = c.Place with { X = c.Place.X + dx * Ahead, Y = c.Place.Y + dy * Ahead };
            frame = World.MoveTo(pid, Low(c.Place), Low(goal), speed, ground);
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

    /// <summary>Somebody carries the player. The others see that by themselves (message 484), so no steps are passed on, only who sees whom changes.</summary>
    void RideAlong(Connection c, Place on)
    {
        long pid = Pid(c.Selected!), now = Environment.TickCount64;
        c.Place = c.Place with { X = on.X, Y = on.Y, Z = on.Z };
        c.Watch.LostSince = null;
        if (now - c.ShownAt < MoveInterval) return;
        List<long>? met;
        lock (_world)
        {
            if (_online.GetValueOrDefault(pid) != c) return;
            var previous = Cell.At(c.Shown);
            (c.Shown, c.ShownAt, c.Walking) = (c.Place, now, false);
            met = UpdateSight(c, pid, previous, null);
        }
        ShareEffects(pid, met);
    }

    const double SkyAbove = 1500;                     // so far above the bottom of a map nobody lives
    const int StillFalls = 3000, FallsAgain = 10_000; // milliseconds

    /// <summary>
    /// Whoever falls below the world dies, and lies where there was ground under his feet last: there the others can raise him, and he does not fall again as soon as he stands up.
    /// On its way down the client names any height, on the ground the same whole layer again and again.
    /// </summary>
    async Task<bool> OutOfTheWorld(Connection c, CancellationToken stop)
    {
        double z = c.Place.Z, bottom = Travel.BottomOf(c.Place.Map);
        long now = Environment.TickCount64;
        if (z > bottom)
        {
            // The sky far below an island can be walked on as well, but that is no ground to come back to.
            if (z == c.Motion.Told && Floor.Holds(z) && z > bottom + SkyAbove) c.Motion.Firm = c.Place;
            c.Motion.Told = z;
            return false;
        }
        // The client still tells the last steps of its fall until it has arrived where it was put.
        if (c.Motion.Put is { } put && put.Scene == c.Place.Scene && now - c.Motion.FellAt < StillFalls) { c.Place = put; return true; }
        long pid = Pid(c.Selected!);
        bool again = now - c.Motion.FellAt < FallsAgain; // then the place before was not as firm as it seemed
        var back = !again && c.Motion.Firm is { } firm && firm.Scene == c.Place.Scene ? firm : c.Place.Copy is { } copy ? BackTo(copy) : CampOf(c) ?? Travel.Command($"!map {c.Place.Map}", 0) ?? Travel.BirthOf(c.Items!.Vocation);
        c.Log($"Fell out of map {c.Place.Map} at height {z:0}");
        (c.Motion.FellAt, c.Motion.Put) = (now, back);
        _fight.Fall(pid);
        if (back.Scene == c.Place.Scene) await LiftTo(c, back, stop); else await GoTo(c, back, stop);
        return true;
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

    void SavePlace(Connection c)
    {
        c.PlaceSaved = DateTime.UtcNow;
        Store(c, PlaceKey, LastingPlace(c).Save());
    }
}
