namespace CloudriseReborn;

/// <summary>Loot of defeated enemies, see <see cref="Loot"/>. It goes straight into the bag.</summary>
sealed partial class Game
{
    const int LootNotice = 489; // the client writes "X got item ×n" for a companion, see modules/drop

    /// <summary>
    /// A group gets one roll for all of it, and each find goes to one member who can use it. Who is alone gets a roll of their own.
    /// Nothing is rolled or given twice for one defeat.
    /// </summary>
    void Spoils(Enemy enemy, IReadOnlyDictionary<long, double> shares)
    {
        // The groups first: their lock must not be taken while holding the list of players.
        var groups = shares.ToDictionary(s => s.Key, s => _teams!.IdOf(s.Key) is > 0 and var team ? team : -s.Key);
        lock (_world)
            foreach (var party in shares.Where(s => _online.GetValueOrDefault(s.Key)?.Items is not null).GroupBy(s => groups[s.Key], s => (Pid: s.Key, Conn: _online[s.Key], Share: s.Value)))
            {
                var members = party.ToList();
                bool Usable(int tid) => members.Any(m => Items.For(tid, m.Conn.Items!.Vocation));
                foreach (var (tid, count) in Loot.Now.Roll(enemy.Map, enemy.Npc.Tid, enemy.Npc.Level, Usable, members.Sum(m => m.Share) * Config.Now.Rates.Drops))
                {
                    var can = members.Where(m => Items.For(tid, m.Conn.Items!.Vocation)).ToList();
                    var winner = can[Random.Shared.Next(can.Count)];
                    winner.Conn.Looted.Enqueue((tid, count));
                    var notice = Pickle.Pack(LootNotice, winner.Pid, new LuaTable().Set("uid", 0L).Set("tid", tid).Set("num", count));
                    foreach (var m in members)
                        if (m.Pid != winner.Pid && m.Conn.InWorld) m.Conn.Post(World.ScriptFrame, notice);
                }
            }
    }

    static async Task TakeLoot(Connection c, CancellationToken stop)
    {
        while (c.Items is { } bag && c.Looted.TryDequeue(out var found))
            if (bag.Loot(found.Tid, found.Count) is var taken && taken != true)
                await Tell(c, taken is null ? "Your bag is full. This loot is lost." : "Your bag is full. The loot waits until there is room.", stop);
    }
}
