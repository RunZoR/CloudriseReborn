namespace CloudriseReborn;

/// <summary>
/// Entering and leaving dungeons. Every group gets a copy of the map of its own, a player without a group too.
/// Nobody can be locked in: the place in front of the entrance is what gets saved, and it is where everybody ends up who may not stay.
/// </summary>
sealed partial class Game
{
    const int ReviveLeave = 5; // "leave the scene" in addons/RevivePanel

    /// <summary>Seconds before a stranger is brought out, only for the self-test. Otherwise the setting counts.</summary>
    public static int? LeaveAfter { get => OwnLeaveAfter.Now; set => OwnLeaveAfter.Now = value; }
    static readonly Setting<int?> OwnLeaveAfter = new(null);

    readonly Instances _instances = new();

    static string OwnerOf(long pid) => $"player:{pid}";
    static string OwnerOf(Connection c) => c.Team != 0 ? $"group:{c.Team}" : OwnerOf(Pid(c.Selected!));

    /// <summary>Those on a copy, also while they are still loading it.</summary>
    Connection[] Inside(Instance copy) => [.. SignedIn().Where(o => o.Selected is not null && o.Place.Copy == copy)];

    /// <summary>What to save as the place of a player: never one on a copy, it may be gone tomorrow, and never one on the map of a game.</summary>
    static Place LastingPlace(Connection c) => Travel.IsPlayground(c.Place.Map) ? Secluded.WayOut(c.Before, null) : c.Place.Copy is null ? c.Body ?? c.Place // in the spirit realm that of the body
        : c.Outside ?? (c.Place.Map == HomeRules.Map ? null : Travel.Command($"!map {c.Place.Map}", 0)) ?? Travel.BirthOf(c.Items?.Vocation ?? 0);

    /// <summary>A click on one of our portals. False if it is none.</summary>
    async Task<bool> DungeonTalk(Connection c, long uid, CancellationToken stop)
    {
        int map = c.Place.Map;
        if (Dungeons.Behind(uid) is > 0 and var behind)
            await c.Send(stop, World.InvokeClient, "EntranceToDungeonsNew", "CrashDungeonsDoor", behind, uid);
        else if (Dungeons.LedBy(uid) is { } zone) await GoTo(c, zone, stop);
        else if (!Dungeons.IsExit(map, uid) && Dungeons.StopOf(map, uid) < 0) return false;
        else if (c.Place.Copy is not { } copy) await LeaveDungeon(c, stop); // an administrator who looks around on the map itself
        else if (IsNotThereYet(c.Place, uid)) await Tell(c, "The portal opens when the boss next to it is defeated. To leave the dungeon type !leave", stop);
        else if (c.Watching is not null) await Tell(c, "The portal opens after the cutscene.", stop);
        else if (Dungeons.IsExit(map, uid)) await LeaveBy(c, uid, stop);
        else if (Dungeons.After(map, Dungeons.StopOf(map, uid), copy.Difficulty) is >= 0 and var next) await GoTo(c, Dungeons.Arrival(map, next) with { Copy = copy }, stop);
        else if (LeadsToSecret(copy)) await GoTo(c, SecretArrival(copy), stop);
        else await LeaveBy(c, uid, stop);
        return true;
    }

    /// <summary>Out through one of the portals. For a quest that is a step of its own (2995 in Yemo City).</summary>
    async Task LeaveBy(Connection c, long uid, CancellationToken stop)
    {
        if (c.Quests is { } quests) await Quests.Interact(c, quests, uid, stop, activeOnly: true);
        await LeaveDungeon(c, stop);
    }

    // ---- what is there only after a victory ----

    /// <summary>Whether somebody of a copy has yet to come: the next one in turn.</summary>
    static bool IsToCome(Instance copy, Dungeons.Boss b) => Dungeons.Waits(copy.Book, b.Tid) && b.Difficulties.Contains(copy.Difficulty) && !copy.HasSeen(Came(b.Tid));
    static string Came(int tid) => $"came/{tid}";

    /// <summary>The bosses of a copy that are not defeated, also those who only come when others have fallen. Without the helpers they have called.</summary>
    HashSet<int> Standing(Instance copy) => [.. _fight.On(copy.Uid).Where(e => e is { Npc.Boss: true, CalledBy: 0 }).Select(e => e.Npc.Tid),
        .. Dungeons.All.TryGetValue(copy.Book, out var dungeon) ? dungeon.Stops.SelectMany(s => s.Bosses).Where(b => IsToCome(copy, b)).Select(b => b.Tid) : []];

    /// <summary>Whether all bosses of a stop are defeated on a copy, and their cutscene is over.</summary>
    bool IsOver(Instance copy, int stop) => !IsAlive(copy, stop) && Released(copy, DefeatScene(copy.Book, stop));

    /// <summary>Whether all bosses of a dungeon are defeated, with the secret ones if they have come. What has opened then stays open.</summary>
    bool IsCleared(Instance copy)
    {
        if (copy.HasSeen("way-out")) return true;
        if (copy.Site is { } site) return site.Over;
        var dungeon = Dungeons.All[copy.Book];
        if (copy.HasSeen("finale-ready") && dungeon.Finale(copy.Difficulty) is not null && (!copy.HasSeen("finale-started") || IsHiddenAlive(copy))) return false;
        return Enumerable.Range(0, dungeon.Stops.Length).All(i => !IsAlive(copy, i)) && Released(copy, DefeatScene(copy.Book, dungeon.Stops.Length - 1));
    }

    /// <summary>The secret encounter of some dungeons has a place of its own, away from the last bosses. Then the last portal leads there while it goes on.</summary>
    bool LeadsToSecret(Instance copy) => copy.HasSeen("finale-started") && IsHiddenAlive(copy) && Dungeons.All[copy.Book] is { Hidden: { } hidden } dungeon && Dungeons.IsApart(hidden, dungeon.Stops[^1]);
    static Place SecretArrival(Instance copy) => Dungeons.SecretArrival(copy.Book) with { Copy = copy };

    /// <summary>
    /// The portals of a dungeon stay hidden until the bosses next to them are defeated, the two that lead out until all of them are. Whoever wants to leave before that uses the
    /// button beside the map or types !leave. Those who only come after a fight are not there either.
    /// </summary>
    bool IsNotThereYet(Place at, Quests.Npc npc)
    {
        if (at.Copy is not { } copy || !Dungeons.All.ContainsKey(copy.Book)) return false;
        int stop = Dungeons.ComesAfter(copy.Book, npc);
        if (Dungeons.LeadsOut(copy.Book, npc.Uid, copy.Difficulty)) return !IsCleared(copy) && !(stop >= 0 && LeadsToSecret(copy));
        if (stop < 0) return false;
        return Dungeons.After(copy.Book, stop, copy.Difficulty) < 0 ? !IsCleared(copy) : !IsOver(copy, stop); // who comes after the last bosses waits for the secret one too
    }
    bool IsNotThereYet(Place at, long uid) => Quests.On(at.Map).FirstOrDefault(n => n.Uid == uid) is { } npc && IsNotThereYet(at, npc);

    /// <summary>Bosses are defeated, or the cutscene after them is over: the portal to the next ones appears, or the two that lead out.</summary>
    void OpenGates(Instance copy)
    {
        if (!Dungeons.All.TryGetValue(copy.Book, out var dungeon)) return;
        if (IsCleared(copy)) { if (copy.See("way-out")) TellCopy(copy, "The portal that leads out has opened"); }
        else if (LeadsToSecret(copy) && copy.See("way-in")) TellCopy(copy, "A portal to a secret enemy has opened where the last boss stood");
        foreach (var (i, _) in dungeon.Stops.Index())
            if (Dungeons.After(copy.Book, i, copy.Difficulty) >= 0 && Dungeons.ByPortal(copy.Book, i) && dungeon.Stops[i].Bosses.Any(b => b.Difficulties.Contains(copy.Difficulty)) && IsOver(copy, i) && copy.See($"gate/{i}"))
                TellCopy(copy, OwnPortals.Of(copy.Book, i)?.Opens is null ? "A portal to the next boss has opened where this one stood" : "The portal to the next part has opened");
        foreach (var o in OnScene(copy.Uid)) if (o.InWorld) PresentGates(o);
    }

    /// <summary>
    /// Whoever remembers a dungeon puts its portals in their place, on every difficulty at once. With nothing the portal after some bosses opens here, with "begin" the way to them begins
    /// here, with "off" both are as before. The window of the game master says which bosses are meant. Without that it is what one expects while playing: a portal belongs to the bosses who
    /// stand close, or to those who fell last, and a way leads to the first who still stand. Returns what to say about it.
    /// </summary>
    string PlacePortal(Connection me, string what, int tid = 0)
    {
        if (me.Place.Copy is not { } copy || !Dungeons.All.TryGetValue(copy.Book, out var dungeon)) return "Portals can only be placed inside a dungeon";
        double Off(Dungeons.Boss b) => Math.Sqrt(Math.Pow(b.Place[0] - me.Place.X, 2) + Math.Pow(b.Place[1] - me.Place.Y, 2) + Math.Pow(b.Place[2] - me.Place.Z, 2));
        const double Beside = 8000;
        var there = dungeon.Stops.Index().Where(s => s.Item.Bosses.Any(b => b.Difficulties.Contains(copy.Difficulty))).ToArray();
        var closest = there.MinBy(s => s.Item.Bosses.Min(Off));
        int stop = tid != 0 ? there.Where(s => s.Item.Bosses.Any(b => b.Tid == tid)).Select(s => s.Index).DefaultIfEmpty(-1).First()
            : what == "begin" ? there.Where(s => IsAlive(copy, s.Index)).Select(s => s.Index).DefaultIfEmpty(closest.Index).First()
            : what == "" && closest.Item.Bosses.Min(Off) > Beside ? there.Where(s => !IsAlive(copy, s.Index)).Select(s => s.Index).DefaultIfEmpty(closest.Index).Last() : closest.Index;
        if (stop < 0) return "This boss has no portal of its own";
        float[] here = [(float)me.Place.X, (float)me.Place.Y, (float)me.Place.Z, (float)me.Place.Face];
        var was = OwnPortals.Of(copy.Book, stop) ?? new();
        string which = $"{stop + 1}";
        if (what is not ("" or "begin" or "off")) return "Use !portal, !portal begin or !portal off";
        OwnPortals.Set(copy.Book, stop, what switch { "" => was with { Opens = here }, "begin" => was with { Begins = here }, _ => null });
        // Everybody in a copy of this dungeon sees it there at once, if it is open
        long uid = Dungeons.GateNumber(copy.Book, stop);
        if (Dungeons.GateOf(copy.Map, stop) is { } gate) Quests.Put(copy.Map, gate); else Quests.Take(copy.Map, uid);
        foreach (var o in SignedIn().Where(o => o.InWorld && o.Place.Copy?.Book == copy.Book))
        {
            if (o.Hide(uid)) o.Post(World.SyncLeave, World.Leave([uid]));
            PresentGates(o);
        }
        me.Log($"Portal of stop {stop} on {copy.Book}: {(what == "" ? "opens" : what)} at {me.Place.X:0} {me.Place.Y:0} {me.Place.Z:0}");
        return what switch
        {
            "" => IsOver(copy, stop) ? $"The portal after boss {which} is here from now on" : $"The portal after boss {which} opens here from now on, once he has fallen",
            "begin" => $"The way to boss {which} begins here from now on",
            _ => $"The portals of boss {which} are as before",
        };
    }

    /// <summary>What a player on a copy has not been shown yet. Also after an entry, a boss may have fallen while the player was still loading.</summary>
    void PresentGates(Connection c)
    {
        if (c.Place.Copy is not { } copy || !Dungeons.All.ContainsKey(copy.Book)) return;
        foreach (var npc in Quests.On(copy.Map))
            if ((Dungeons.ComesAfter(copy.Book, npc) >= 0 || Dungeons.IsExit(copy.Book, npc.Uid)) && !IsNotThereYet(c.Place, npc) && !(c.Quests is { } s && Quests.IsIdle(s, copy.Map, npc))) Present(c, npc);
    }

    /// <summary>The next boss in turn comes a moment after the one before has fallen.</summary>
    async Task Unveil(Instance copy, Enemy fallen)
    {
        if (fallen.CalledBy != 0 || Dungeons.Following(copy.Book, copy.Difficulty, fallen.Npc.Tid) is not { } next) return;
        await Task.Delay(NextAfter);
        lock (_world) if (!_online.Values.Any(o => o.Place.Copy == copy)) return; // nobody is there any more
        if (copy.Closed || !copy.See(Came(next.Tid))) return;
        var boss = _fight.Add(next, copy.Map, copy.Uid);
        foreach (var o in OnScene(copy.Uid)) Present(o, boss);
        Program.Log($"Boss {next.Tid} comes on {copy.Map} after {fallen.Npc.Tid}");
    }
    const int NextAfter = 2500;

    /// <summary>"Enter" in the window of the entrance: dungeon, difficulty, entrance, and the battle companions who come along, see Game.Allies.cs.</summary>
    async Task<bool> EnterDungeonButton(Connection c, object?[] values, CancellationToken stop)
    {
        if (values is not [long map, long difficulty, long door, ..] || map is < 1 or > int.MaxValue || difficulty is < 1 or > 100) return false;
        if (Dungeons.Behind(door) != map || !CanTalk(c, n => n.Uid == door)) { c.Log("Dungeon entrance refused"); return true; }
        if (Chosen(c, (int)map, (int)difficulty, values.ElementAtOrDefault(3), out var why) is not { } allies) { await Tell(c, why, stop); return true; }
        await EnterDungeon(c, (int)map, (int)difficulty, stop, allies: allies);
        return true;
    }

    async Task EnterDungeon(Connection c, int map, int difficulty, CancellationToken stop, bool found = false, bool change = false, Instance? into = null, Allies.Kind[]? allies = null)
    {
        var rules = Config.Now.Dungeons;
        long pid = Pid(c.Selected!);
        if (!Dungeons.All.TryGetValue(map, out var dungeon) || !dungeon.Modes.TryGetValue(difficulty, out var mode)) { await Tell(c, "This dungeon is not open at this difficulty", stop); return; }
        if (_fight.DeathOf(pid) is not null || c.Lifting is not null) return;
        if (!change && c.Place.Copy is { Map: not HomeRules.Map }) { await Tell(c, "You are in a dungeon already. Type !leave to get out", stop); return; }
        if (!Allowed(c, c.Items!.Level >= mode.Level, "level too low for the dungeon")) { await Tell(c, $"This dungeon needs level {mode.Level - Levels.First + 1}", stop); return; }
        var mates = _teams.Mates(pid);
        int size = Math.Max(1, mates.Count);
        // Whoever was in the dungeon alone and then founded a group has brought its copy along.
        string owner = OwnerOf(c);
        var copy = into ?? _instances.Find(map, found ? [owner] : [owner, OwnerOf(pid), .. mates.Where(m => m.Selected is not null).Select(m => OwnerOf(Pid(m.Selected!)))]);
        if (copy is { Closed: true }) { await Tell(c, "The dungeon of your group has ended", stop); return; }
        // A group that has begun may come back in smaller numbers, for example one that the finder put together by the settings.
        // Companions are there for those who are too few, and the window of the client has only two places for them.
        bool begun = copy?.Difficulty == difficulty;
        if (rules.FullGroups && !found && !begun && allies is not { Length: > 0 } && !Allowed(c, size >= mode.Min, "group too small for the dungeon")) { await Tell(c, $"This difficulty needs a group of at least {mode.Min} players", stop); return; }
        if (copy is not null)
        {
            var there = Inside(copy).Where(o => o != c).ToArray();
            if (copy.Difficulty != difficulty)
            {
                if (there.Length > 0) { await Tell(c, "Your group is in this dungeon at another difficulty", stop); return; }
                if (c.Team != 0 && !_teams.Leads(pid)) { await Tell(c, "Only the leader of the group can change the difficulty", stop); return; }
                CloseCopy(copy);
                copy = null;
            }
            else if (there.Count(o => Belongs(o, copy)) >= mode.Most) { await Tell(c, "This dungeon is full", stop); return; }
            else copy.Owner = owner;
        }
        copy ??= OpenCopy(owner, map, difficulty);
        if (copy is null) { await Tell(c, "Too many dungeons are open right now, please try again later", stop); return; }
        if (found) copy.Matched = true;
        if (allies is { Length: > 0 }) Hire(c, copy, allies);
        await GoTo(c, EntryOf(copy), stop);
    }

    /// <summary>Where somebody comes in from outside: where one comes back to, but never into the middle of a fight against a boss. Then it is the start.</summary>
    Place EntryOf(Instance copy) => BackTo(copy) is var at && copy.Site is null && Dungeons.All.ContainsKey(copy.Book) && _fight.IsInBattle(at) ? Dungeons.Arrival(copy.Book, 0) with { Copy = copy } : at;

    /// <summary>Where one comes in again: the way behind the bosses that are defeated need not be walked twice.</summary>
    Place BackTo(Instance copy)
    {
        if (copy.Site is not null) return SiteStart(copy);
        if (!Dungeons.All.ContainsKey(copy.Book)) return copy.Entry with { Copy = copy };
        // Only ordinary enemies are missing for 100 percent: from the start one passes all of them, the portals are open.
        if (copy.Progress is { BossesDone: true, Complete: false }) return Dungeons.Arrival(copy.Book, 0) with { Copy = copy };
        if (LeadsToSecret(copy)) return SecretArrival(copy);
        return Dungeons.Return(copy.Book, copy.Difficulty, Standing(copy).Contains) with { Copy = copy };
    }

    /// <summary>"Reset" in the same window: dungeon and its name.</summary>
    async Task<bool> ResetDungeonButton(Connection c, object?[] values, CancellationToken stop)
    {
        if (values is not [long map, ..] || map is < 1 or > int.MaxValue) return false;
        if (_instances.Find((int)map, OwnerOf(c)) is not { } copy) await Tell(c, "This dungeon is fresh already", stop);
        else if (c.Team != 0 && !_teams.Leads(Pid(c.Selected!))) await Tell(c, "Only the leader of the group can reset the dungeon", stop);
        else if (Inside(copy).Length > 0) await Tell(c, "Everybody has to leave the dungeon first", stop);
        else { CloseCopy(copy); await Tell(c, "The dungeon has been reset", stop); }
        return true;
    }

    void CloseCopy(Instance copy)
    {
        if (!_instances.Close(copy)) return;
        Empty(copy.Uid);
        Program.Log($"Copy {copy.Uid} of map {copy.Map} is gone");
    }

    async Task LeaveDungeon(Connection c, CancellationToken stop)
    {
        if (c.Place.Copy is null && Secluded.Is(c.Place.Map)) { await Follow(c, Secluded.WayOut(c.Before, null), stop); return; }
        if (c.Place.Copy is null) { await Tell(c, "You are not in a dungeon", stop); return; }
        await GoTo(c, LastingPlace(c), stop);
        SavePlace(c);
    }

    const int ExitButton = 163;
    /// <summary>The button "Exit" the client shows beside the map in a dungeon and in every game.</summary>
    async Task<bool> ExitMessage(Connection c, int msg, CancellationToken stop)
    {
        if (msg != ExitButton || !c.InWorld || c.Selected is null) return false;
        await LeaveDungeon(c, stop);
        return true;
    }

    /// <summary>"!leave", for every player. Also the way out of the map of the homes.</summary>
    async Task<bool> LeaveCommand(Connection c, string line, CancellationToken stop)
    {
        if (!line.Trim().Equals("!leave", StringComparison.OrdinalIgnoreCase)) return false;
        if (!Allowed(c, c.Watch.Lines.Take(), "too many chat lines")) return true;
        await With(c, stop, async () => { if (c.InWorld && c.Selected is not null) await LeaveDungeon(c, stop); });
        return true;
    }

    /// <summary>Whether the player may stay where it is. Administrators who followed a player may.</summary>
    static bool Belongs(Connection c, Instance copy) => !copy.Closed && (copy.Map == HomeRules.Map || copy.Owner == OwnerOf(c) || copy.Owner == OwnerOf(Pid(c.Selected!)) || c.Guest == copy);

    async Task RunDungeons(CancellationToken stop)
    {
        using var clock = new PeriodicTimer(TimeSpan.FromSeconds(1));
        try { while (await clock.WaitForNextTickAsync(stop)) try { await WatchDungeons(stop); } catch (Exception e) when (e is not OperationCanceledException) { Program.Log("Dungeons: " + e); } }
        catch (OperationCanceledException) { }
    }

    /// <summary>Once a second: brings out who no longer belongs to a copy, and clears away the empty ones.</summary>
    async Task WatchDungeons(CancellationToken stop)
    {
        var rules = Config.Now.Dungeons;
        int patience = LeaveAfter ?? rules.LeaveSeconds;
        var used = new HashSet<int>();
        foreach (var c in SignedIn())
        {
            if (c.Selected is null || c.Place.Copy is not { } copy) { c.StrangerSince = null; continue; }
            used.Add(copy.Uid);
            // A gate that is taken means the player is doing something right now. It is looked at again a second later.
            if (!c.InWorld || !await c.Gate.WaitAsync(0, stop)) continue;
            try
            {
                if (!c.InWorld || c.Selected is null || c.Place.Copy != copy) continue;
                if (Scenes.TryGetValue(copy.Book, out var scenes))
                {
                    await WatchScenes(c, stop);
                    foreach (var scene in scenes.Where(s => s.Near is null && !Released(copy, s.Name)))
                        if (copy.Ready.TryGetValue("playing/" + scene.Name, out long deadline) && Environment.TickCount64 > deadline)
                            ReleaseScene(copy, scene.Name);
                }
                WatchProgress(c, copy);
                BringWanted(c, copy);
                ReadWords(c, copy);
                if (copy.HasSeen("finale-ready") && !copy.HasSeen("finale-started")) StartFinale(copy);
                if (Belongs(c, copy)) { c.StrangerSince = null; continue; }
                if (c.StrangerSince is null)
                {
                    c.StrangerSince = Environment.TickCount64;
                    await Tell(c, $"This dungeon belongs to another group now. You will be brought to the entrance in {patience} seconds", stop);
                }
                if (Environment.TickCount64 - c.StrangerSince >= patience * 1000L) await LeaveDungeon(c, stop);
            }
            catch (Exception e) when (e is not OperationCanceledException) { c.Log("Leaving the dungeon: " + e.Message); }
            finally { c.Gate.Release(); }
        }
        WatchAllies();
        foreach (var gone in _instances.Sweep(used, rules.KeepMinutes * 60_000L))
        {
            Empty(gone.Uid);
            Program.Log($"Copy {gone.Uid} of map {gone.Map} is gone, nobody was there");
        }
    }

    void Empty(int scene)
    {
        SendAlliesOff(scene);
        _fight.Clear(scene);
        ClearChests(scene);
    }
}
