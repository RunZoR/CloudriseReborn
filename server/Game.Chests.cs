using System.Collections.Concurrent;

namespace CloudriseReborn;

/// <summary>
/// The reward chests of the dungeons. The client has one for each boss and difficulty and one for the whole dungeon, and it lists the loot
/// with the chests, not with the bosses. Where they stood, when they appeared and how many finds they held ran on the server of the original game,
/// here they stand next to the place of the boss as soon as it is defeated. Opening one shares what <see cref="Loot.OfBoss"/> rolls by the rules of the group, once.
/// </summary>
sealed partial class Game
{
    /// <summary>How long opening one takes, our own rule. The self-test does not want to wait.</summary>
    public static int OpenTime = 2000;

    /// <summary>Whose: the boss whose loot lies in it, 0 for that of the whole dungeon.</summary>
    sealed record Chest(Quests.Npc Npc, int Map, int Scene, int Difficulty, int Whose, IReadOnlyDictionary<long, double> Shares);

    long _lastChest = 4_500_000; // above the portals, below everything that is created while the server runs
    readonly ConcurrentDictionary<long, Chest> _chests = [];

    /// <summary>Puts up the chest with the loot of a defeated boss, or with 0 that of the whole dungeon, whose last boss it was. False if the client has none.</summary>
    bool PutChest(Enemy boss, int whose, IReadOnlyDictionary<long, double> shares, int difficulty)
    {
        if (!Dungeons.All.TryGetValue(boss.Map, out var dungeon) || dungeon.Stops.FirstOrDefault(s => s.Bosses.Any(b => b.Tid == boss.Npc.Tid)) is not { } stop) return false;
        if (Dungeons.ChestAt(whose == 0 ? dungeon.Rewards : stop.Chests, difficulty, whose) is not { } chest) return false;
        // A hidden boss stands where the one before it has fallen, whose chest may still be there
        var at = whose == 0 ? stop.RewardAt : stop.Bosses.First(b => b.Tid == whose).After ? stop.HiddenAt : stop.ChestAt;
        var npc = new Quests.Npc(chest.Tid, Interlocked.Increment(ref _lastChest), at[0], at[1], at[2], at[3], chest.Template, boss.Npc.Level) { Mode = difficulty };
        _chests[npc.Uid] = new(npc, boss.Map, boss.Scene, difficulty, whose, shares);
        foreach (var o in OnScene(boss.Scene)) if (o.InWorld) Present(o, npc);
        Program.Log($"Chest {chest.Tid} on copy {boss.Scene}");
        return true;
    }

    static void Present(Connection to, Quests.Npc chest)
    {
        if (!to.Show(chest.Uid)) return;
        to.Post(World.SyncEnter, World.EnterNpc(chest));
        to.Post(World.SyncEnterFinish, World.EnterFinish(chest.Uid));
    }

    /// <summary>The unopened chests, for a player who arrives on the copy.</summary>
    void PresentChests(Connection c) { foreach (var chest in _chests.Values.Where(x => x.Scene == c.Place.Scene)) Present(c, chest.Npc); }

    internal Quests.Npc[] ChestsForTest(int scene) => [.. _chests.Values.Where(x => x.Scene == scene).Select(x => x.Npc)];

    void ClearChests(int scene)
    {
        foreach (var (uid, chest) in _chests) if (chest.Scene == scene) _chests.TryRemove(uid, out _);
    }

    /// <summary>The player clicks a chest. False if it is none.</summary>
    async Task<bool> ChestTalk(Connection c, long uid, CancellationToken stop)
    {
        if (!_chests.TryGetValue(uid, out var chest)) return false;
        if (chest.Scene != c.Place.Scene || !Allowed(c, IsNear(c.Place, chest.Npc), "chest too far away")) return true;
        if (!chest.Shares.ContainsKey(Pid(c.Selected!))) { await Tell(c, "This chest belongs to those who defeated the boss.", stop); return true; }
        await Cast(c, OpenTime, "Opening", () =>
        {
            if (!Holds(c) || !_chests.TryRemove(uid, out _)) return Task.FromResult(false); // somebody was faster
            foreach (var o in OnScene(chest.Scene)) if (o.Hide(uid)) o.Post(World.SyncLeave, World.Leave([uid]));
            Program.Log($"Chest {chest.Npc.Tid} on copy {chest.Scene} opened by {Pid(c.Selected!)}");
            // An own list of the owner may name the chest or the boss
            ShareLoot(chest.Map, Loot.Now.Enemies.ContainsKey(chest.Npc.Tid) ? chest.Npc.Tid : chest.Whose, chest.Npc.Level, chest.Shares, chest.Difficulty, true);
            return Task.FromResult(true);
        }, stop);
        return true;
    }
}
