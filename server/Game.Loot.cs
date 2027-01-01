namespace CloudriseReborn;

/// <summary>
/// Loot of defeated enemies, see <see cref="Loot"/> and <see cref="Drops"/>. The messages are read from the client's
/// modules/drop: with "need before greed" or "the leader assigns" set in the group, good finds wait for a decision,
/// everything else goes straight into the bag.
/// </summary>
sealed partial class Game
{
    const int LootNotice = 489, RollStart = 37, AssignStart = 28, RollPoints = 178, RollWon = 777, Assigned = 55, FindsShown = 170;

    /// <summary>
    /// "Loot of ..." in the middle of the screen, one line after the other (modules/drop/item_assort, addons/DropItemShow). From: whose loot it is, the chests of the client have the name
    /// of their boss for that. Solo is for this player alone, team for the whole group. The lines in the chat and the list on the left the client makes itself.
    /// </summary>
    static Task ShowFinds(Connection c, int from, IReadOnlyCollection<(int Tid, int Count)> finds, CancellationToken stop) => finds.Count == 0 ? Task.CompletedTask
        : c.Send(stop, FindsShown, new LuaTable().Set("npc_id", from).Set("team", new LuaTable()).Set("solo", new LuaTable([.. finds.Select(f =>
            (object?)(new LuaTable().Set("tid", f.Tid).Set("num", f.Count) is var line && Equips.Of(f.Tid)?.Level is { } level ? line.Set("equip_lv", level) : line))])));

    readonly Drops _drops = new();

    /// <summary>
    /// A group gets one roll of the dice for all of it, who is alone one of their own. Each find goes to one member who can use it,
    /// or the group decides. Nothing is rolled or given twice for one defeat.
    /// </summary>
    void Spoils(Enemy enemy, IReadOnlyDictionary<long, double> shares)
    {
        int difficulty = _instances.DifficultyOf(enemy.Scene); // 0 outside of dungeons
        TellReturn(enemy);
        if (enemy.Npc.Event) CountEvent(enemy.Npc.Uid, shares.Keys);
        if (Spirits.Of(enemy.Npc.Uid) is not null)
        {
            lock (_world) foreach (long pid in shares.Keys) if (_online.TryGetValue(pid, out var c)) c.FieldDrops.Enqueue((pid, enemy.Npc, enemy.Map));
            return; // its list is the personal reward
        }
        // Bosses outside of dungeons have something for everybody who took part.
        if (difficulty == 0 && !Loot.Now.Enemies.ContainsKey(enemy.Npc.Tid) && (enemy.Npc.Rank == 2 || WorldBosses.ByUid(enemy.Npc.Uid) is not null || WorldBosses.BountyOf(enemy.Map, enemy.Npc.Tid) is not null))
            lock (_world) foreach (long pid in shares.Keys) if (_online.TryGetValue(pid, out var c)) c.FieldDrops.Enqueue((pid, enemy.Npc, enemy.Map));
        if (difficulty != 0 && _instances.ByUid(enemy.Scene) is { } copy)
        {
            if (copy.Site is not null) { SiteFallen(copy, enemy); return; }
            if (enemy is { Npc.Boss: true, CalledBy: 0 }) { RewardEncounter(copy, enemy, shares); CountBoss(copy, enemy, shares); }
            Advance(copy, enemy, shares);
            if (enemy.Npc.Boss) return;
        }
        if (WorldBosses.ByUid(enemy.Npc.Uid) is not null && !Loot.Now.Enemies.ContainsKey(enemy.Npc.Tid)) return; // its list is the personal reward
        ShareLoot(enemy.Map, enemy.Npc, difficulty == 0, shares);
    }

    /// <summary>What a raid boss of the original dropped was bound to whoever got it, as a recording shows. Its stones and materials can be passed on.</summary>
    static bool Binds(int item) => Config.Now.Gear.BindBossLoot && Loot.IsGear(item);

    // Runs under the character gate. Save the claim and the inventory as one snapshot, including empty rolls.
    async Task<bool> PersonalLoot(Connection c, int map, int mode, int source, double crowd, CancellationToken stop)
    {
        if (c.Items is not { } bag || !Holds(c)) return false;
        long period = Loot.Period(Dungeons.All[map].Modes[mode].Refresh, DateTime.Now);
        if (Config.Now.Dungeons.LootLimits && bag.Claimed(map, mode, source, period))
        {
            await Tell(c, "You have already claimed this reward for the current reset period.", stop);
            return true;
        }
        if (bag.Waiting > 0)
        {
            await Tell(c, "Make room in your bag to claim your dungeon reward.", stop);
            return false;
        }
        bool shared = bag.Claimed(map, mode, -source, period) || c.Place.Copy?.HasSeen(SharedKey(source, Pid(c.Selected!))) == true;
        int tier = Dungeons.All[map].Modes[mode].Gear;
        bool counts = !shared && Loot.Now.CountsMisses(map, mode, source);
        var finds = Loot.Now.Personal(map, mode, source, bag.Vocation, DropsFor(c), crowd, !shared, counts && bag.Misses(tier) >= Loot.Now.Fairness.SureAfter, bag.Owns, id => Equips.Suits(id, bag.Vocation, WayOf(c)));
        if (counts) bag.Miss(tier, finds.Any(f => Loot.IsGear(f.Tid)) ? 0 : bag.Misses(tier) + 1);
        foreach (var (item, count) in finds) bag.Await(item, count, Binds(item));
        bag.Claim(map, mode, source, period);
        Store(c, ItemKey, bag.Save());
        if (finds.Count == 0) await Tell(c, "No personal drop this time.", stop);
        else if (bag.Waiting > 0) await Tell(c, "Your dungeon loot waits for room in your bag.", stop);
        await ItemNews(c, stop);
        await ShowFinds(c, source, finds, stop);
        return true;
    }

    /// <summary>The personal rewards of a boss outside of dungeons. Runs under the character gate, claims and inventory are saved as one.</summary>
    async Task FieldReward(Connection c, Quests.Npc enemy, int map, CancellationToken stop)
    {
        if (c.Items is not { } bag || !Holds(c)) return;
        const int Piece = 1; // instead of the difficulty of a dungeon
        double factor = DropsFor(c);
        var now = DateTime.Now;
        List<(int Tid, int Count)> finds = [];
        int reputation = 0;
        WorldBosses.Bounty? hunted = null;
        bool fresh = false;
        if (WorldBosses.ByUid(enemy.Uid) is { } boss)
        {
            long week = Loot.Period(3, now);
            if (Config.Now.Dungeons.LootLimits && bag.Claimed(map, WorldClaim, enemy.Tid, week)) await Tell(c, "You have already had the reward of this world boss this week. It resets on Sunday.", stop);
            else
            {
                finds.AddRange(Loot.Now.WorldGifts(boss, bag.Vocation, bag.Level, factor));
                bag.Pay(Config.Now.Money(boss.Money));
                bag.Claim(map, WorldClaim, enemy.Tid, week);
                MarkWorldBosses(c);
                await SendPracticeList(c, stop); // one of the activities
            }
        }
        else
        {
            if (WorldBosses.BountyOf(map, enemy.Tid) is { } bounty && Loot.BountyPeriod(bounty.Kind, now) is var period && !bag.Claimed(map, Bounty, enemy.Tid, period))
            {
                bool first = !bag.Claimed(map, FirstBounty, enemy.Tid, 1);
                long week = Loot.Period(3, now);
                double share = Loot.BountyShare(bounty.Kind, first, bag.BountiesOf(bounty.Kind, week));
                if (factor > 0) finds.AddRange(bounty.Gifts.Select(g => (g.Item, (int)Math.Floor(g.Count * share))).Where(g => g.Item2 > 0));
                reputation = (int)Math.Floor(bounty.Reputation * share);
                bag.SealExperience += (int)Math.Floor(bounty.Experience * share);
                (hunted, fresh) = (bounty, first);
                // The first time does not count for the week, the client says so.
                if (first) bag.Claim(map, FirstBounty, enemy.Tid, period); else bag.CountBounty(bounty.Kind, week);
                bag.Claim(map, Bounty, enemy.Tid, period);
            }
            if (enemy.Rank == 2)
            {
                long day = Loot.Period(1, now);
                bool first = !bag.Claimed(map, Piece, enemy.Tid, day);
                if (Loot.Now.BossPiece(enemy, bag.Vocation, bag.Level, first, factor) is not 0 and var piece) finds.Add((piece, 1));
                bag.Claim(map, Piece, enemy.Tid, day);
            }
        }
        foreach (var (item, count) in finds) if (Fitting(bag, item, count) is > 0 and var fits) bag.Give(item, fits);
        using (_store.Together())
        {
            Store(c, ItemKey, bag.Save());
            await GainReputation(c, Reputations.Bounties, reputation, 0, stop);
        }
        if (hunted is not null)
        {
            await TellBounty(c, hunted, stop);
            if (fresh) await Achieve(c, d => d.Count(Achievements.Bounty(hunted.Kind)), stop);
            if (hunted.Kind < 2) await Achieve(c, d => d.Count(Achievements.Bounties), stop);
        }
        if (bag.Waiting > 0) await Tell(c, "Your bag is full. The loot waits until there is room.", stop);
        await ItemNews(c, stop);
        await ShowFinds(c, enemy.Tid, finds, stop);
    }

    /// <summary>How many of it the character can still have, the client names a limit for some items.</summary>
    static int Fitting(Bag bag, int item, int count) => Items.MostOf(item) is > 0 and var most ? Math.Clamp(most - bag.Count(item), 0, count) : count;

    void ShareLoot(int map, Quests.Npc enemy, bool outside, IReadOnlyDictionary<long, double> shares)
    {
        // The groups first: their lock must not be taken while holding the list of players.
        var groups = shares.ToDictionary(s => s.Key, s => _teams!.LootRules(s.Key));
        lock (_world)
        {
            foreach (var party in shares.Where(s => _online.GetValueOrDefault(s.Key)?.Items is not null)
                .GroupBy(s => groups[s.Key]?.Team ?? -s.Key, s => (Pid: s.Key, Conn: _online[s.Key], Share: s.Value)))
            {
                var members = party.ToList();
                var rules = groups[members[0].Pid];
                bool Usable(int tid) => members.Any(m => Items.For(tid, m.Conn.Items!.Vocation));
                var all = members.ConvertAll(m => (m.Pid, m.Conn));
                double share = members.Sum(m => m.Share);
                double factor = share * Config.Now.Rates.Drops;
                var finds = Loot.Now.Roll(map, enemy.Tid, enemy.Level, Usable, factor);
                if (outside && members[Random.Shared.Next(members.Count)].Conn.Items is { } wearer) finds.AddRange(Loot.Now.FieldRoll(map, enemy, wearer.Vocation, wearer.Level, Usable, factor));
                foreach (var (item, count) in finds)
                    HandOut(rules, item, count, false, all);
            }
        }
    }

    /// <summary>One find for a group: it decides, or one who can use it gets it. Only under lock (_world).</summary>
    void HandOut(Teams.Sharing? rules, int item, int count, bool bound, List<(long Pid, Connection Conn)> members)
    {
        var can = members.FindAll(m => Items.For(item, m.Conn.Items!.Vocation));
        if (rules is { Way: Teams.NeedFirst or Teams.LeaderAssigns } g && members.Count > 1 && Goods.QualityOf(item) >= g.Grade)
        {
            Decide(g, item, count, bound, members, [.. can.Select(m => m.Pid)]);
            return;
        }
        var winner = can[Random.Shared.Next(can.Count)];
        winner.Conn.Looted.Enqueue((item, count, bound));
        var notice = Pickle.Pack(LootNotice, winner.Pid, new LuaTable().Set("uid", 0L).Set("tid", item).Set("num", count));
        foreach (var m in members)
            if (m.Pid != winner.Pid && m.Conn.InWorld) m.Conn.Post(World.ScriptFrame, notice);
    }

    static string SharedKey(int source, long pid) => $"shared/{source}/{pid}";

    /// <summary>
    /// In a raid the group may roll for the equipment of a boss, or its leader assigns it. As the client explains: not for a group of the finder,
    /// and not if somebody has had this boss already. Then everybody gets the equipment personally, like everything else always.
    /// </summary>
    void ShareGear(Instance copy, int source, IReadOnlyDictionary<long, double> shares)
    {
        if (copy.Matched || !Dungeons.IsRaid(copy.Book) || Dungeons.All[copy.Book].Modes[copy.Difficulty] is not { Gear: > 0 } mode || Loot.Now.Enemies.ContainsKey(source)) return;
        // The groups first: their lock must not be taken while holding the list of players.
        var groups = shares.Keys.ToDictionary(pid => pid, pid => _teams!.LootRules(pid));
        long period = Loot.Period(mode.Refresh, DateTime.Now);
        var claimed = new List<Connection>();
        lock (_world)
            foreach (var party in shares.Keys.Where(pid => groups[pid] is { Way: Teams.NeedFirst or Teams.LeaderAssigns } && _online.GetValueOrDefault(pid) is { Items: not null } o && o.Place.Copy == copy)
                .GroupBy(pid => groups[pid]!.Team, pid => (Pid: pid, Conn: _online[pid])))
            {
                var members = party.ToList();
                if (members.Count < 2 || members.Any(m => m.Conn.Items!.Claimed(copy.Book, copy.Difficulty, source, period) || m.Conn.Items.Claimed(copy.Book, copy.Difficulty, -source, period))) continue;
                int[] pieces = [.. Enumerable.Range(0, Loot.PiecesFor(members.Count))
                    .Select(_ => members[Random.Shared.Next(members.Count)].Conn).Select(o => Loot.Now.GearOf(copy.Book, copy.Difficulty, source, o.Items!.Vocation, null, id => Equips.Suits(id, o.Items!.Vocation, WayOf(o)))).Where(id => id != 0)];
                if (pieces.Length == 0) continue;
                foreach (int item in pieces) HandOut(groups[members[0].Pid], item, 1, Binds(item), members);
                foreach (var (pid, conn) in members)
                {
                    copy.See(SharedKey(source, pid));
                    conn.Items!.Claim(copy.Book, copy.Difficulty, -source, period);
                    claimed.Add(conn);
                }
            }
        foreach (var c in claimed)
            _ = Task.Run(() => With(c, CancellationToken.None, () => { if (c.Items is { } bag && Holds(c)) Store(c, ItemKey, bag.Save()); return Task.CompletedTask; }));
    }

    /// <summary>What the crowd of its class leaves each player of the chance of equipment.</summary>
    Dictionary<long, double> CrowdOf(Instance copy, IEnumerable<long> pids)
    {
        lock (_world)
        {
            var who = pids.ToDictionary(pid => pid, pid => _online.GetValueOrDefault(pid) is { Items: { } bag } o ? (Class: bag.Vocation, Spec: Combat.MasteryOf(o.Selected?[IStorage.PreferenceKey] as LuaTable)) : (Class: -1, Spec: 0));
            bool limited = Loot.Now.Fairness.ClassLimits && !copy.Matched && Dungeons.IsRaid(copy.Book);
            return who.ToDictionary(w => w.Key, w => !limited || w.Value.Class < 0 ? 1 : Loot.CrowdFactor(who.Count, who.Values.Count(o => o == w.Value), who.Values.Count(o => o.Class == w.Value.Class)));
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

    async Task TakeLoot(Connection c, CancellationToken stop)
    {
        while (c.Items is { Waiting: 0 } && c.DungeonDrops.TryPeek(out var reward))
        {
            if (c.Selected is { } actor && Pid(actor) == reward.Player
                && !await PersonalLoot(c, reward.Map, reward.Mode, reward.Source, reward.Crowd, stop)) break;
            c.DungeonDrops.TryDequeue(out _);
        }
        while (c.Items is { Waiting: 0 } && c.FieldDrops.TryDequeue(out var won))
            if (c.Selected is { } hero && Pid(hero) == won.Player)
            {
                if (Spirits.Of(won.Enemy.Uid) is { } spirit) await SpiritReward(c, spirit, won.Enemy.Mode, stop);
                else await FieldReward(c, won.Enemy, won.Map, stop);
            }
        while (c.Items is { } bag && c.Looted.TryDequeue(out var found))
            if (Fitting(bag, found.Tid, found.Count) is not (> 0 and var fits)) await Tell(c, "You cannot carry more of this item.", stop);
            else if (bag.Loot(found.Tid, fits, found.Bound) is var taken && taken != true)
                await Tell(c, taken is null ? "Your bag is full. This loot is lost." : "Your bag is full. The loot waits until there is room.", stop);
    }
}
