namespace CloudriseReborn;

/// <summary>
/// Loot of defeated enemies, see <see cref="Loot"/> and <see cref="Drops"/>. The messages are read from the client's
/// modules/drop: with "need before greed" or "the leader assigns" set in the group, good finds wait for a decision,
/// everything else goes straight into the bag.
/// </summary>
sealed partial class Game
{
    const int LootNotice = 489, RollStart = 37, AssignStart = 28, RollPoints = 178, RollWon = 777, Assigned = 55;

    readonly Drops _drops = new();

    /// <summary>
    /// A group gets one roll of the dice for all of it, who is alone one of their own. Each find goes to one member who can use it, or the group decides.
    /// Nothing is rolled or given twice for one defeat. The loot of a dungeon's boss lies in its reward chest if the client has one, and bosses who fight
    /// together leave theirs when the last of them has fallen. At its end the dungeon gives something too.
    /// </summary>
    void Spoils(Enemy enemy, IReadOnlyDictionary<long, double> shares)
    {
        int difficulty = _instances.DifficultyOf(enemy.Scene); // 0 outside of dungeons
        if (difficulty > 0 && enemy is { Npc.Boss: true, CalledBy: 0 })
        {
            int[] left = BossesLeft(enemy.Scene), together = Items.Together(enemy.Map, enemy.Npc.Tid);
            if (together.Any(left.Contains) || Dungeons.Following(enemy.Map, difficulty, enemy.Npc.Tid, left).Any(next => together.Contains(next.Tid)) || !Once(enemy.Scene, together[0])) return;
            Leave(enemy.Npc.Tid);
            if (Dungeons.IsDone(enemy.Map, difficulty, enemy.Npc.Tid, left) && Once(enemy.Scene, 0)) Leave(0);
            return;
        }
        lock (_world)
            // A boss of the open world has something for everybody.
            foreach (var gift in WorldBosses.GiftsOf(enemy.Npc.Uid))
                foreach (long pid in shares.Keys)
                    if (_online.TryGetValue(pid, out var lucky) && lucky.Items is { } bag && Items.For(gift.Item, bag.Vocation)) lucky.Looted.Enqueue((gift.Item, gift.Count, false));
        ShareLoot(enemy.Map, enemy.Npc.Tid, enemy.Npc.Level, shares, difficulty, false);

        void Leave(int whose) { if (!PutChest(enemy, whose, shares, difficulty)) ShareLoot(enemy.Map, whose, enemy.Npc.Level, shares, difficulty, true); }
    }

    /// <summary>Rolls what an enemy leaves and shares it. Boss: of a dungeon, where 0 is what the dungeon itself gives, see <see cref="Loot.OfBoss"/>.</summary>
    void ShareLoot(int map, int tid, int level, IReadOnlyDictionary<long, double> shares, int difficulty, bool boss)
    {
        // The groups first: their lock must not be taken while holding the list of players.
        var groups = shares.ToDictionary(s => s.Key, s => _teams!.LootRules(s.Key));
        // What a raid boss of the original dropped was bound to whoever got it, as a recording shows. Its stones and materials can be passed on.
        bool Binds(int item) => boss && Config.Now.Gear.BindBossLoot && Equips.Of(item) is not null;
        int made = boss && Dungeons.All.TryGetValue(map, out var dungeon) && dungeon.Modes.TryGetValue(difficulty, out var mode) ? mode.Min : 1;
        lock (_world)
        {
            foreach (var party in shares.Where(s => _online.GetValueOrDefault(s.Key)?.Items is not null)
                .GroupBy(s => groups[s.Key]?.Team ?? -s.Key, s => (Pid: s.Key, Conn: _online[s.Key], Share: s.Value)))
            {
                var members = party.ToList();
                var rules = groups[members[0].Pid];
                bool Usable(int item) => members.Any(m => Items.For(item, m.Conn.Items!.Vocation));
                List<(int Tid, int Count)> finds;
                if (boss && Loot.Now.OfBoss(map, tid, difficulty, made, Usable, Config.Now.Rates.Drops) is { } his)
                {
                    foreach (var m in members) foreach (var (item, count) in his.Each) m.Conn.Looted.Enqueue((item, count, Binds(item)));
                    finds = his.Shared;
                }
                else if (tid == 0) return; // the client lists nothing for the whole dungeon
                else finds = Loot.Now.Roll(map, tid, level, Usable, members.Sum(m => m.Share) * Config.Now.Rates.Drops, difficulty);
                foreach (var (item, count) in finds)
                {
                    var can = members.Where(m => Items.For(item, m.Conn.Items!.Vocation)).ToList();
                    if (rules is { Way: Teams.NeedFirst or Teams.LeaderAssigns } g && members.Count > 1 && Goods.QualityOf(item) >= g.Grade)
                    {
                        Decide(g, item, count, Binds(item), members.ConvertAll(m => (m.Pid, m.Conn)), [.. can.Select(m => m.Pid)]);
                        continue;
                    }
                    var winner = can[Random.Shared.Next(can.Count)];
                    winner.Conn.Looted.Enqueue((item, count, Binds(item)));
                    var notice = Pickle.Pack(LootNotice, winner.Pid, new LuaTable().Set("uid", 0L).Set("tid", item).Set("num", count));
                    foreach (var m in members)
                        if (m.Pid != winner.Pid && m.Conn.InWorld) m.Conn.Post(World.ScriptFrame, notice);
                }
            }
        }
    }

    /// <summary>Opens the roll window of everybody, or the assign window of the leader.</summary>
    void Decide(Teams.Sharing group, int tid, int count, bool bound, List<(long Pid, Connection Conn)> members, HashSet<long> usable)
    {
        // The leader assigns. If the leader did not take part, the group rolls instead.
        long leader = group.Way == Teams.LeaderAssigns && members.Any(m => m.Pid == group.Leader) ? group.Leader : 0;
        int roll = Loot.Now.RollSeconds, assign = Loot.Now.AssignSeconds;
        var drop = new Drops.Drop
        {
            Uid = _drops.NextUid(), Tid = tid, Count = count, Bound = bound, Looters = [.. members.Select(m => m.Pid)], Usable = usable, Leader = leader,
            // A little longer than the client counts, its own "pass" at the end should still arrive.
            Until = Environment.TickCount64 + (leader == 0 ? roll + 3 : assign) * 1000L,
        };
        _drops.Add(drop);
        long now = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        var item = new LuaTable().Set("uid", drop.Uid).Set("tid", tid).Set("num", count).Set("bind", bound ? 2 : 0).Set("state", 0)
            .Set("roll_time", roll * 1000).Set("disp_time", assign * 1000).Set("operate_time", 0)
            .Set("roll_end", now + roll * 1000L).Set("disp_end", now + assign * 1000L);
        if (leader == 0)
        {
            var frame = Pickle.Pack(RollStart, item);
            foreach (var m in members) if (m.Conn.InWorld) m.Conn.Post(World.ScriptFrame, frame);
            return;
        }
        var uids = new LuaTable([.. members.Select(m => (object?)m.Pid)]);
        var about = new LuaTable();
        foreach (var m in members)
            about.Set(m.Pid, new LuaTable().Set("index", group.Places.GetValueOrDefault(m.Pid, 1))
                .Set("voc", m.Conn.Items!.Vocation).Set("name", m.Conn.Selected?["prop_base_name"] as string ?? ""));
        var window = Pickle.Pack(AssignStart, item, leader, uids, about);
        foreach (var m in members) if (m.Pid == leader && m.Conn.InWorld) m.Conn.Post(World.ScriptFrame, window);
    }

    bool DropMessage(Connection c, int msg, object?[] a)
    {
        long pid = c.Selected?["pid"] is long p ? p : 0;
        switch (msg)
        {
            case 160 when a.ElementAtOrDefault(0) is long uid && At(a, 1) is { } choice: // the answer of a roll window
                if (_drops.Answer(pid, uid, (int)choice) is not { } said) break;
                var points = Pickle.Pack(RollPoints, pid, new LuaTable().Set("uid", uid).Set("tid", said.Drop.Tid), choice, said.Points);
                lock (_world) foreach (var o in Here(said.Drop)) o.Post(World.ScriptFrame, points);
                if (said.Done) Settle(said.Drop);
                break;
            case 138 when a.ElementAtOrDefault(0) is long uid && a.ElementAtOrDefault(1) is long target: // the leader has chosen
                lock (_world) if (!_online.ContainsKey(target)) break;
                if (_drops.Assign(pid, uid, target) is { } drop) Settle(drop);
                break;
            case 160 or 138:
                break;
            default: return false;
        }
        return true;
    }

    // Only under lock (_world)
    IEnumerable<Connection> Here(Drops.Drop d) =>
        d.Looters.Select(p => _online.GetValueOrDefault(p)).OfType<Connection>().Where(o => o.InWorld);

    /// <summary>Gives a decided drop to its winner and tells the others.</summary>
    void Settle(Drops.Drop d)
    {
        lock (_world)
        {
            var here = d.Looters.Where(p => _online.GetValueOrDefault(p)?.Items is not null).ToHashSet();
            long winner = Drops.Winner(d, here);
            if (winner != 0) _online[winner].Looted.Enqueue((d.Tid, d.Count, d.Bound));
            var about = new LuaTable().Set("uid", d.Uid).Set("tid", d.Tid).Set("num", d.Count);
            // A roll tells who has won. An assignment, or nobody, closes the window of the leader.
            var frame = d.Leader == 0 && winner != 0 ? Pickle.Pack(RollWon, winner, about) : Pickle.Pack(Assigned, about, winner);
            foreach (var o in Here(d)) o.Post(World.ScriptFrame, frame);
            Program.Log($"Loot {d.Tid} x{d.Count}: {(winner == 0 ? "nobody takes it" : "for " + winner)}");
        }
    }

    /// <summary>Once a second: decides what nobody has decided in time.</summary>
    void SettleDrops()
    {
        foreach (var drop in _drops.Due(Environment.TickCount64)) Settle(drop);
    }

    static async Task TakeLoot(Connection c, CancellationToken stop)
    {
        while (c.Items is { } bag && c.Looted.TryDequeue(out var found))
            if (bag.Loot(found.Tid, found.Count, found.Bound) is var taken && taken != true)
                await Tell(c, taken is null ? "Your bag is full. This loot is lost." : "Your bag is full. The loot waits until there is room.", stop);
    }
}
