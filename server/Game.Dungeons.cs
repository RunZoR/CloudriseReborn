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

    /// <summary>What to save as the place of a player: never one on a copy, it may be gone tomorrow, and never one on the map of a game.</summary>
    static Place LastingPlace(Connection c) => Travel.IsPlayground(c.Place.Map) ? Secluded.WayOut(c.Before, null) : c.Place.Copy is null ? c.Place
        : c.Outside ?? (c.Place.Map == HomeRules.Map ? null : Travel.Command($"!map {c.Place.Map}", 0)) ?? Travel.BirthOf(c.Items?.Vocation ?? 0);

    /// <summary>A click on one of our portals. False if it is none.</summary>
    async Task<bool> DungeonTalk(Connection c, long uid, CancellationToken stop)
    {
        int map = c.Place.Map;
        if (Dungeons.Behind(uid) is > 0 and var behind)
            await c.Send(stop, World.InvokeClient, "EntranceToDungeonsNew", "CrashDungeonsDoor", behind, uid);
        else if (Dungeons.IsExit(map, uid)) await LeaveDungeon(c, stop);
        else if (Dungeons.StopOf(map, uid) is >= 0 and var at)
        {
            int next = Dungeons.After(map, at, _instances.DifficultyOf(c.Place.Scene));
            if (!IsOver(c.Place.Scene, map, at)) await Tell(c, "The portal opens when the boss next to it is defeated. To leave the dungeon type !leave", stop);
            else if (next >= 0) await GoTo(c, Dungeons.Arrival(map, next) with { Copy = c.Place.Copy }, stop);
            else await LeaveDungeon(c, stop);
        }
        else return false;
        return true;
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
        copy ??= OpenCopy(owner, map, difficulty);
        if (copy is null) { await Tell(c, "Too many dungeons are open right now, please try again later", stop); return; }
        await GoTo(c, BackTo(copy), stop);
    }

    /// <summary>Where one comes in again: the way behind the bosses that are defeated need not be walked twice.</summary>
    Place BackTo(Instance copy)
    {
        if (!Dungeons.All.ContainsKey(copy.Map)) return copy.Entry with { Copy = copy };
        var alive = _fight.On(copy.Uid).Select(e => e.Npc.Tid).ToHashSet();
        var stops = Dungeons.All[copy.Map].Stops;
        return Dungeons.Return(copy.Map, copy.Difficulty, tid => alive.Contains(tid) || stops.SelectMany(s => s.Bosses).Any(b => b.Tid == tid && IsToCome(copy.Uid, copy.Map, b))) with { Copy = copy };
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
            Empty(gone.Uid);
            Program.Log($"Copy {gone.Uid} of map {gone.Map} is gone, nobody was there");
        }
    }

    void Empty(int scene)
    {
        _fight.Clear(scene);
        ClearChests(scene);
        lock (_happened) _happened.RemoveWhere(h => h.Scene == scene);
    }

    /// <summary>What happens only once on a copy, by a number of ours: two bosses may fall at the same moment.</summary>
    readonly HashSet<(int Scene, int What)> _happened = [];
    bool Once(int scene, int what) { lock (_happened) return _happened.Add((scene, what)); }

    /// <summary>Whether somebody has yet to come: the next in turn, or a hidden one.</summary>
    bool IsToCome(int scene, int map, Dungeons.Boss b) { if (!Dungeons.Waits(map, b)) return false; lock (_happened) return !_happened.Contains((scene, -b.Tid)); }

    /// <summary>Whether all bosses of a stop are defeated on a copy, also those that come after the others.</summary>
    bool IsOver(int scene, int map, int stop)
    {
        int difficulty = _instances.DifficultyOf(scene);
        var bosses = Dungeons.All[map].Stops[stop].Bosses.Where(b => b.Difficulties.Contains(difficulty)).ToArray();
        if (bosses.Any(b => IsToCome(scene, map, b))) return false;
        return !_fight.On(scene).Any(e => bosses.Any(b => b.Tid == e.Npc.Tid));
    }

    /// <summary>The portals of a dungeon stay hidden until the bosses next to them are defeated, and so do those who only come after the fight.</summary>
    bool IsNotThereYet(Place at, Quests.Npc npc) => at.Copy is not null && Dungeons.ComesAfter(at.Map, npc) is >= 0 and var stop && !IsOver(at.Scene, at.Map, stop);

    /// <summary>The bosses of a stop are defeated: the portal to the next ones appears, or the one that leads out.</summary>
    void OpenGate(Enemy fallen)
    {
        if (fallen.CalledBy != 0 || !Dungeons.All.TryGetValue(fallen.Map, out var dungeon)) return;
        int stop = Array.FindIndex(dungeon.Stops, s => s.Bosses.Any(b => b.Tid == fallen.Npc.Tid));
        if (stop < 0 || !IsOver(fallen.Scene, fallen.Map, stop) || Quests.On(fallen.Map).FirstOrDefault(n => Dungeons.StopOf(fallen.Map, n.Uid) == stop) is null) return;
        string text = Dungeons.After(fallen.Map, stop, _instances.DifficultyOf(fallen.Scene)) >= 0 ? "A portal to the next boss has opened where this one stood" : "The portal that leads out has opened";
        foreach (var o in OnScene(fallen.Scene))
        {
            if (!o.InWorld) continue;
            foreach (var n in Quests.On(fallen.Map)) if (Dungeons.ComesAfter(fallen.Map, n) == stop) Present(o, n);
            _ = Tell(o, text, CancellationToken.None);
        }
    }

    /// <summary>The bosses that still stand on a copy, without the helpers they have called.</summary>
    int[] BossesLeft(int scene) => [.. _fight.On(scene).Where(e => e is { Npc.Boss: true, CalledBy: 0 }).Select(e => e.Npc.Tid)];

    /// <summary>The next boss in turn and the hidden one of a dungeon come a few seconds after the one before has fallen.</summary>
    async Task Unveil(Enemy fallen)
    {
        await Task.Delay(Dungeons.TakesTurns(fallen.Map, fallen.Npc.Tid) ? NextAfter : HiddenAfter);
        var left = BossesLeft(fallen.Scene);
        lock (_world) if (!_online.Values.Any(o => o.Place.Scene == fallen.Scene)) return; // nobody is there any more
        foreach (var npc in Dungeons.Following(fallen.Map, fallen.Npc.Mode, fallen.Npc.Tid, left))
        {
            if (!Once(fallen.Scene, -npc.Tid)) continue;
            var boss = _fight.Add(npc, fallen.Map, fallen.Scene);
            foreach (var o in OnScene(fallen.Scene)) Present(o, boss);
            Program.Log($"Boss {npc.Tid} comes on {fallen.Map} after {fallen.Npc.Tid}");
        }
    }
    const int HiddenAfter = 5000, NextAfter = 2500;
}
