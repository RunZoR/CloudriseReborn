namespace CloudriseReborn;

/// <summary>
/// Entering and leaving dungeons. Every group gets a copy of the map of its own, a player without a group too.
/// Nobody can be locked in: the place in front of the entrance is what gets saved, and it is where everybody ends up who may not stay.
/// </summary>
sealed partial class Game
{
    const int ReviveLeave = 5; // "leave the scene" in addons/RevivePanel

    /// <summary>Seconds before a stranger is brought out, only for the self-test. Otherwise the setting counts.</summary>
    public static int? LeaveAfter;

    readonly Instances _instances = new();

    static string OwnerOf(long pid) => $"player:{pid}";
    static string OwnerOf(Connection c) => c.Team != 0 ? $"group:{c.Team}" : OwnerOf(Pid(c.Selected!));

    /// <summary>Those on a copy, also while they are still loading it.</summary>
    Connection[] Inside(Instance copy) => [.. SignedIn().Where(o => o.Selected is not null && o.Place.Copy == copy)];

    /// <summary>What to save as the place of a player: never one on a copy, it may be gone tomorrow.</summary>
    static Place LastingPlace(Connection c) => c.Place.Copy is null ? c.Body ?? c.Place // in the spirit realm that of the body
        : c.Outside ?? (c.Place.Map == HomeRules.Map ? null : Travel.Command($"!map {c.Place.Map}", 0)) ?? Travel.BirthOf(c.Items?.Vocation ?? 0);

    /// <summary>A click on one of our portals. False if it is none.</summary>
    async Task<bool> DungeonTalk(Connection c, long uid, CancellationToken stop)
    {
        int map = c.Place.Map;
        if (Dungeons.Behind(uid) is > 0 and var behind)
            await c.Send(stop, World.InvokeClient, "EntranceToDungeonsNew", "CrashDungeonsDoor", behind, uid);
        else if (Dungeons.LedBy(uid) is { } zone) await GoTo(c, zone, stop);
        else if (IsAwaited(c.Place, uid)) c.Log("A portal that is not there yet refused");
        else if (Dungeons.IsExit(map, uid)) await LeaveDungeon(c, stop);
        else if (LeadsToLair(c.Place, uid)) await GoTo(c, Dungeons.Lair(map) with { Copy = c.Place.Copy }, stop);
        else if (Dungeons.StopOf(map, uid) is >= 0 and var at)
        {
            var stops = Dungeons.All[map].Stops;
            if (stops[at].Bosses.Any(b => _fight.On(c.Place.Scene).Any(e => e.Npc.Tid == b.Tid)))
                await Tell(c, "The portal opens when the boss next to it is defeated. To leave the dungeon type !leave", stop);
            else if (c.Place.Copy is { } instance && (c.Watching is not null || !Released(instance, DefeatScene(map, at))))
                await Tell(c, "The portal opens after the cutscene.", stop);
            else if (at + 1 < stops.Length) await GoTo(c, Dungeons.Arrival(map, at + 1) with { Copy = c.Place.Copy }, stop);
            else await LeaveDungeon(c, stop);
        }
        else return false;
        return true;
    }

    /// <summary>The portals out appear when all bosses are defeated. Whoever wants to leave before that types !leave.</summary>
    bool IsAwaited(Place at, long uid) => at.Copy is { } copy && Dungeons.LeadsOut(copy.Map, uid) && !LeadsToLair(at, uid) && !IsCleared(copy.Map, copy.Uid);

    /// <summary>While the secret enemy of such a dungeon lives, the last portal leads to it instead of out.</summary>
    static bool LeadsToLair(Place at, long uid) => at.Copy is { } copy && Dungeons.IsApart(copy.Map) && Dungeons.StopOf(copy.Map, uid) == Dungeons.All[copy.Map].Stops.Length - 1 && AtSecret(copy) && !copy.HasSeen("finale-over");

    bool IsCleared(int map, int scene)
    {
        int difficulty = _instances.DifficultyOf(scene);
        var alive = _fight.On(scene).Select(e => e.Npc.Tid).ToHashSet();
        var dungeon = Dungeons.All[map];
        if (_instances.ByUid(scene) is { } copy)
        {
            if (copy.HasSeen("way-out")) return true; // what has opened stays open
            if (!Released(copy, DefeatScene(map, dungeon.Stops.Length - 1))) return false;
            if (copy.HasSeen("finale-ready") && dungeon.Finale(difficulty) is { } last && (!copy.HasSeen("finale-started") || last.Bosses.Any(b => alive.Contains(b.Tid)))) return false;
        }
        return !dungeon.Stops.Any(s => s.Bosses.Any(b => b.Difficulties.Contains(difficulty) && alive.Contains(b.Tid)));
    }

    void OpenExits(Enemy boss)
    {
        if (!boss.Npc.Boss || _instances.DifficultyOf(boss.Scene) == 0 || !Dungeons.All.ContainsKey(boss.Map) || !IsCleared(boss.Map, boss.Scene)) return;
        _instances.ByUid(boss.Scene)?.See("way-out");
        foreach (var o in OnScene(boss.Scene)) if (o.InWorld) PresentExits(o);
    }

    /// <summary>Also after an entry, the last boss may have fallen while the player was still loading.</summary>
    void PresentExits(Connection c)
    {
        if (c.Place.Copy is not { } copy || !Dungeons.All.ContainsKey(copy.Map)) return;
        foreach (var portal in Quests.On(copy.Map)) if (Dungeons.LeadsOut(copy.Map, portal.Uid) && !IsAwaited(c.Place, portal.Uid)) Present(c, portal);
    }

    /// <summary>"Enter" in the window of the entrance: dungeon, difficulty, entrance. A fourth value would be companions, there are none yet.</summary>
    async Task<bool> EnterDungeonButton(Connection c, object?[] values, CancellationToken stop)
    {
        if (values is not [long map, long difficulty, long door, ..] || map is < 1 or > int.MaxValue || difficulty is < 1 or > 100) return false;
        if (Dungeons.Behind(door) != map || !CanTalk(c, n => n.Uid == door)) { c.Log("Dungeon entrance refused"); return true; }
        await EnterDungeon(c, (int)map, (int)difficulty, stop);
        return true;
    }

    async Task EnterDungeon(Connection c, int map, int difficulty, CancellationToken stop, bool found = false, bool change = false)
    {
        var rules = Config.Now.Dungeons;
        long pid = Pid(c.Selected!);
        if (!Dungeons.All.TryGetValue(map, out var dungeon) || !dungeon.Modes.TryGetValue(difficulty, out var mode)) { await Tell(c, "This dungeon is not open at this difficulty", stop); return; }
        if (_fight.DeathOf(pid) is not null || c.Lifting is not null) return;
        if (!change && c.Place.Copy is { Map: not HomeRules.Map }) { await Tell(c, "You are in a dungeon already. Type !leave to get out", stop); return; }
        if (!Allowed(c, c.Items!.Level >= mode.Level, "level too low for the dungeon")) { await Tell(c, $"This dungeon needs level {mode.Level - Levels.First + 1}", stop); return; }
        var mates = _teams.Mates(pid);
        int size = Math.Max(1, mates.Count);
        // A group that has begun may come back in smaller numbers, for example one that the finder put together by the settings.
        bool begun = _instances.Find(map, OwnerOf(c)) is { } own && own.Difficulty == difficulty;
        if (rules.FullGroups && !found && !begun && !Allowed(c, size >= mode.Min, "group too small for the dungeon")) { await Tell(c, $"This difficulty needs a group of at least {mode.Min} players", stop); return; }

        // Whoever was in the dungeon alone and then founded a group has brought its copy along.
        string owner = OwnerOf(c);
        var copy = _instances.Find(map, found ? [owner] : [owner, OwnerOf(pid), .. mates.Where(m => m.Selected is not null).Select(m => OwnerOf(Pid(m.Selected!)))]);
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
            else if (there.Length >= mode.Most) { await Tell(c, "This dungeon is full", stop); return; }
            else copy.Owner = owner;
        }
        copy ??= _instances.Open(owner, Dungeons.Arrival(map, 0), difficulty, rules.MostCopies, i =>
        {
            var all = Dungeons.Enemies(map, difficulty, rules.Groups, rules.GroupSize).ToArray();
            i.Progress = new(map, difficulty, all.Where(n => !n.Boss).Select(n => n.Uid), Dungeons.Crowd(map, difficulty, rules.Groups, rules.GroupSize));
            foreach (var npc in all) _fight.Add(npc, map, i.Uid);
            Program.Log($"Copy {i.Uid} of map {map}, difficulty {difficulty}, for {i.Owner}");
        });
        if (copy is null) { await Tell(c, "Too many dungeons are open right now, please try again later", stop); return; }
        if (found) copy.Matched = true;
        await GoTo(c, BackTo(copy), stop);
    }

    /// <summary>Where one comes in again: the way behind the bosses that are defeated need not be walked twice.</summary>
    Place BackTo(Instance copy)
    {
        if (!Dungeons.All.ContainsKey(copy.Map)) return copy.Entry with { Copy = copy };
        // Only ordinary enemies are missing for 100 percent: from the start one passes all of them, the portals are open.
        if (copy.Progress is { BossesDone: true, Complete: false }) return Dungeons.Arrival(copy.Map, 0) with { Copy = copy };
        var alive = _fight.On(copy.Uid).Select(e => e.Npc.Tid).ToHashSet();
        return Dungeons.Return(copy.Map, copy.Difficulty, alive.Contains) with { Copy = copy };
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
        _fight.Clear(copy.Uid);
        ClearChests(copy.Uid);
        Program.Log($"Copy {copy.Uid} of map {copy.Map} is gone");
    }

    async Task LeaveDungeon(Connection c, CancellationToken stop)
    {
        if (c.Place.Copy is null) { await Tell(c, "You are not in a dungeon", stop); return; }
        await GoTo(c, LastingPlace(c), stop);
        SavePlace(c);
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
                if (Scenes.TryGetValue(copy.Map, out var scenes))
                {
                    await WatchScenes(c, stop);
                    foreach (var scene in scenes.Where(s => s.Near is null && !Released(copy, s.Name)))
                        if (copy.Ready.TryGetValue("playing/" + scene.Name, out long deadline) && Environment.TickCount64 > deadline)
                            ReleaseScene(copy, scene.Name);
                }
                WatchProgress(c, copy);
                BringWanted(c, copy);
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
        foreach (var gone in _instances.Sweep(used, rules.KeepMinutes * 60_000L))
        {
            _fight.Clear(gone.Uid);
            ClearChests(gone.Uid);
            Program.Log($"Copy {gone.Uid} of map {gone.Map} is gone, nobody was there");
        }
    }
}
