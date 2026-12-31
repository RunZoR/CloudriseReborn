namespace CloudriseReborn;

/// <summary>Reputation with the factions: what gives some, and telling the client. The rules are in <see cref="Reputations"/>.</summary>
sealed partial class Game
{
    /// <summary>The whole list. From then on the client takes single changes.</summary>
    static async Task SendReputations(Connection c, CancellationToken stop)
    {
        await c.Send(stop, World.Reputations, World.Factions(c.Quests?.Standing));
        if (c.Quests is { } s) s.Standing.Told = true;
    }

    /// <summary>For chapters and biographies that are over. The caller saves.</summary>
    static async Task<bool> SettleReputation(Connection c, CancellationToken stop)
    {
        if (c.Quests is not { } s) return false;
        var won = s.Standing.Settle(s);
        foreach (var (faction, points) in won) await TellReputation(c, faction, points, stop);
        return won.Count > 0;
    }

    static Task TellReputation(Connection c, int faction, int points, CancellationToken stop) =>
        c.Quests is { Standing: { Told: true } standing } ? c.Send(stop, Reputations.Changed, standing.Of(faction), (long)points) : Task.CompletedTask;

    /// <summary>Adds points, saves and tells the client. Runs under the character gate.</summary>
    async Task<int> GainReputation(Connection c, int faction, int points, int below, CancellationToken stop)
    {
        if (c.Quests is not { } s || !Holds(c) || s.Standing.Add(faction, points, below) is var added && added == 0) return 0;
        await TellReputation(c, faction, added, stop);
        await Biographies.Refresh(c, s, stop);
        Store(c, QuestKey, s.Save());
        return added;
    }

    /// <summary>A boss of a dungeon has fallen: everybody who fought and is still there counts it.</summary>
    void CountBoss(Instance copy, Enemy enemy, IReadOnlyDictionary<long, double> shares)
    {
        if (!Dungeons.All.TryGetValue(copy.Book, out var d) || !d.Stops.Append(d.Hidden).Any(s => s?.Bosses.Any(b => b.Tid == enemy.Npc.Tid) == true)) return;
        lock (_world) foreach (long pid in shares.Keys)
            if (_online.TryGetValue(pid, out var player) && player.Place.Copy == copy) player.Beaten.Enqueue((pid, copy.Book, copy.Difficulty, enemy.Npc.Tid));
    }

    /// <summary>Each boss gives reputation once until its rewards reset. That limit is our own rule, the client only knows the level up to which one gives any.</summary>
    async Task CountBosses(Connection c, CancellationToken stop)
    {
        while (c.Beaten.TryDequeue(out var won))
        {
            var (pid, map, mode, boss) = won;
            if (c.Items is not { } bag || c.Quests is null || !Holds(c) || pid != Pid(c.Selected!)) continue;
            long period = Loot.Period(Dungeons.All[map].Modes[mode].Refresh, DateTime.Now);
            if (bag.Claimed(map, mode + Reputations.Remembered, boss, period)) continue;
            using (_store.Together())
            {
                int added = 0;
                foreach (var (faction, points, below) in Reputations.OfBoss(map, mode, bag.Vocation)) added += await GainReputation(c, faction, points, below, stop);
                if (added == 0) continue;
                bag.Claim(map, mode + Reputations.Remembered, boss, period);
                Store(c, ItemKey, bag.Save());
            }
        }
    }
}
