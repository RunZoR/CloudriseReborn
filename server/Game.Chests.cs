using System.Collections.Concurrent;

namespace CloudriseReborn;

/// <summary>
/// The reward chests of the dungeons. The client has one for each boss and difficulty and one for the whole dungeon, and it lists the loot with the chests, not with the
/// bosses. Everybody who took part has an opening of their own, even when they skip the cutscene at different times. Remaining says for whom it is still there, and what a
/// crowd of the same class leaves of the chance of equipment.
/// </summary>
sealed partial class Game
{
    /// <summary>How long opening one takes, our own rule. The self-test does not want to wait.</summary>
    public static int OpenTime { get => OwnOpenTime.Now; set => OwnOpenTime.Now = value; }
    static readonly Setting<int> OwnOpenTime = new(2000);
    sealed record Chest(Quests.Npc Npc, Instance Copy, string? After, ConcurrentDictionary<long, double> Remaining)
    {
        /// <summary>The dungeon and difficulty whose loot it has.</summary>
        public (int Map, int Mode) Of { get; init; } = (Copy.Map, Copy.Difficulty);
    }

    long _lastChest = 4_500_000;
    readonly ConcurrentDictionary<long, Chest> _chests = [];
    readonly ConcurrentDictionary<(int Scene, int Tid), byte> _chestsPut = [];

    void RewardEncounter(Instance copy, Enemy enemy, IReadOnlyDictionary<long, double> shares)
    {
        if (!Dungeons.All.TryGetValue(copy.Book, out var dungeon)) return;
        int mode = copy.Difficulty;
        var hidden = dungeon.Finale(mode);
        bool Includes(Dungeons.Stop s) => s.Bosses.Any(b => b.Tid == enemy.Npc.Tid);
        var stop = hidden is not null && Includes(hidden) ? hidden : dungeon.Stops.FirstOrDefault(Includes);
        if (stop is null) return;
        var standing = Standing(copy);
        if (stop.Bosses.Any(b => b.Difficulties.Contains(mode) && standing.Contains(b.Tid))) return; // they fight together, or one after the other
        var after = DefeatScene(copy.Book, Array.IndexOf(dungeon.Stops, stop));
        if (after is not null) copy.Ready.TryAdd(after, Environment.TickCount64);
        var crowd = CrowdOf(copy, shares.Keys);
        void Direct(int source)
        {
            if (!_chestsPut.TryAdd((copy.Uid, source), 0)) return;
            lock (_world) foreach (long pid in shares.Keys)
                if (_online.TryGetValue(pid, out var player) && player.Place.Copy == copy)
                    player.DungeonDrops.Enqueue((pid, copy.Book, mode, source, crowd[pid]));
        }
        var own = Dungeons.ChestAt(stop.Chests, mode, copy.Book);
        if ((own?.Tid ?? stop.Direct) is > 0 and var from && copy.See($"sharing/{from}")) ShareGear(copy, from, shares);
        if (own is not null) PutChest(copy, own, ChestPlace(copy.Book, stop), after, enemy.Npc.Level, crowd);
        else if (stop.Direct > 0) Direct(stop.Direct);
        if (Loot.Now.Enemies.ContainsKey(enemy.Npc.Tid)) Direct(enemy.Npc.Tid);
    }

    void PutChest(Instance copy, Dungeons.Chest box, float[] at, string? after, int level, IEnumerable<KeyValuePair<long, double>> owners)
    {
        if (!_chestsPut.TryAdd((copy.Uid, box.Tid), 0)) return;
        var npc = new Quests.Npc(box.Tid, Interlocked.Increment(ref _lastChest), at[0], at[1], at[2], at[3], box.Template, level) { Mode = copy.Difficulty };
        var chest = _chests[npc.Uid] = new(npc, copy, after, new(owners));
        foreach (var o in OnScene(copy.Uid)) PresentChest(o, chest);
    }

    /// <summary>The dungeon is at 100 percent: the chest for all of it, next to the last bosses or where the last ordinary enemy fell.</summary>
    void RewardCompletion(Instance copy, Progress progress, Enemy? last)
    {
        var dungeon = Dungeons.All[copy.Book];
        if (Dungeons.ChestAt(dungeon.Rewards, copy.Difficulty, copy.Book) is not { } reward
            || Items.ExactLoot(copy.Book, reward.Tid, copy.Difficulty).Length == 0 && !Loot.Now.Enemies.ContainsKey(reward.Tid)) return;
        float[] at = last is null or { Npc.Boss: true } ? progress.Stops[^1].RewardAt : [(float)last.Npc.X, (float)last.Npc.Y, (float)last.Npc.Z, (float)last.Npc.Face];
        PutChest(copy, reward, at, DefeatScene(copy.Book, dungeon.Stops.Length - 1), dungeon.Modes[copy.Difficulty].Level, CrowdOf(copy, progress.Fighters));
    }

    void StartFinale(Instance copy)
    {
        if (!copy.HasSeen("finale-ready") || copy.Closed || !Dungeons.All.TryGetValue(copy.Book, out var dungeon)
            || dungeon.Finale(copy.Difficulty) is not { } hidden || !Released(copy, DefeatScene(copy.Book, dungeon.Stops.Length - 1))
            || Inside(copy).Any(o => o.InWorld && o.Watching is not null) || !copy.See("finale-starting")) return;
        foreach (var boss in hidden.Bosses.Where(b => b.Difficulties.Contains(copy.Difficulty)))
        {
            var enemy = _fight.Add(Dungeons.Spawn(dungeon.Modes[copy.Difficulty], copy.Difficulty, boss, dungeon.Raid), copy.Map, copy.Uid);
            foreach (var player in OnScene(copy.Uid)) if (player.InWorld) Present(player, enemy);
        }
        copy.See("finale-started");
        if (Scenes.GetValueOrDefault(copy.Book)?.Any(s => s.Secret) == true) foreach (var player in Inside(copy).Where(o => o.InWorld)) _fight.Spare(Pid(player.Selected!), SceneGrace); // its scene comes first
        foreach (var player in OnScene(copy.Uid)) ShowProgress(player);
        OpenGates(copy);
    }

    static bool Available(Connection c, Chest chest) => c.InWorld && c.Place.Copy == chest.Copy && c.Selected is { } actor
        && chest.Remaining.ContainsKey(Pid(actor)) && c.Watching is null && Released(chest.Copy, chest.After);

    static void PresentChest(Connection c, Chest chest)
    {
        if (Available(c, chest)) Present(c, chest.Npc);
    }

    /// <summary>A chest or a portal that was not there before.</summary>
    static void Present(Connection to, Quests.Npc chest)
    {
        if (!to.Show(chest.Uid)) return;
        to.Post(World.SyncEnter, World.EnterNpc(chest, nick: Quests.Nickname(to, chest)));
        to.Post(World.SyncEnterFinish, World.EnterFinish(chest.Uid));
    }

    internal Quests.Npc[] ChestsForTest(int scene) => [.. _chests.Values.Where(x => x.Copy.Uid == scene).Select(x => x.Npc)];

    void PresentChests(Connection c)
    {
        foreach (var chest in _chests.Values) PresentChest(c, chest);
    }

    void ClearChests(int scene)
    {
        foreach (var (uid, chest) in _chests) if (chest.Copy.Uid == scene) _chests.TryRemove(uid, out _);
        foreach (var key in _chestsPut.Keys) if (key.Scene == scene) _chestsPut.TryRemove(key, out _);
    }

    /// <summary>The player clicks a chest. False if it is none.</summary>
    async Task<bool> ChestTalk(Connection c, long uid, CancellationToken stop)
    {
        if (!_chests.TryGetValue(uid, out var chest)) return false;
        if (!Available(c, chest) || !Allowed(c, IsNear(c.Place, chest.Npc), "chest too far away")) return true;
        await Cast(c, OpenTime, "Opening", async () =>
        {
            if (!Available(c, chest) || !Holds(c) || !Allowed(c, IsNear(c.Place, chest.Npc), "chest too far away")) return false;
            long pid = Pid(c.Selected!);
            if (!await PersonalLoot(c, chest.Of.Map, chest.Of.Mode, chest.Npc.Tid, chest.Remaining.GetValueOrDefault(pid, 1), CancellationToken.None)) return false;
            chest.Remaining.TryRemove(pid, out _);
            if (chest.Remaining.IsEmpty) _chests.TryRemove(uid, out _);
            if (c.Hide(uid)) c.Post(World.SyncLeave, World.Leave([uid]));
            Program.Log($"Chest {chest.Npc.Tid} on copy {chest.Copy.Uid} opened by {pid}");
            return true;
        }, stop);
        return true;
    }
}
