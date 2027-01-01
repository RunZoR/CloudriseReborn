namespace CloudriseReborn;

/// <summary>
/// The progress of a dungeon in the window of the client (modules/pubquest and addons/QuestTrace). At 100 percent the chest for the whole dungeon
/// appears, and in time the secret encounter as well.
/// </summary>
sealed partial class Game
{
    const int ProgressOpen = 582, ProgressClose = 208, ProgressNews = 301, ProgressDone = 252;

    /// <summary>Overrides the time for the secret encounter in milliseconds, only for the self-test.</summary>
    internal static long? SecretTime { get => OwnSecretTime.Now; set => OwnSecretTime.Now = value; }
    static readonly Setting<long?> OwnSecretTime = new(null);

    /// <summary>Milliseconds until the missing enemies gather, only for the self-test.</summary>
    internal static long? GatherTime { get => OwnGatherTime.Now; set => OwnGatherTime.Now = value; }
    static readonly Setting<long?> OwnGatherTime = new(null);

    readonly Lock _tracing = new(); // the messages of one window have to stay in order

    static long ServerClock => DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();

    static bool AtSecret(Instance copy) => copy.HasSeen("finale-started");

    /// <summary>What the window shows on this copy: its number and its lines.</summary>
    (long List, Progress.Row[] Rows) ListOf(Instance copy, Progress progress)
    {
        if (!AtSecret(copy)) return (Dungeons.ListOf(copy.Book, copy.Difficulty), progress.Rows);
        var secret = Dungeons.All[copy.Book].Finale(copy.Difficulty)!;
        string text = Dungeons.All[copy.Book].Modes[copy.Difficulty].Secret ?? secret.Bosses[0].Template["prop_base_name"].GetString() ?? "";
        return (Dungeons.SecretListOf(copy.Book, copy.Difficulty), [new(text, copy.HasSeen("finale-over") ? 1 : 0, 1, 100, false)]);
    }

    // The texts of the client come in its own language if it looks them up itself.
    static object Wording(string text) => text.StartsWith("L(\"", StringComparison.Ordinal) ? new LText(text) : text;

    static LuaTable Numbers(Progress.Row[] rows) => new LuaTable().Set("TargetMonster", new LuaTable([.. rows.Select(r => (object?)(long)r.Now)]))
        .Set("TargetGear", new LuaTable()).Set("TargetCustom", new LuaTable());

    /// <summary>Opens the window, or opens it anew if its list or its time has changed.</summary>
    void ShowProgress(Connection c)
    {
        if (!c.InWorld || c.Place.Copy is not { Progress: { } progress } copy) return;
        lock (_tracing)
        {
            CloseProgress(c);
            var (list, rows) = ListOf(copy, progress);
            var templ = new LuaTable().Set("Name", Wording(Dungeons.All[copy.Book].Name)).Set("Description", "");
            // The client looks for TargetMonster1 to TargetMonster8 here, but for plain lists in the progress. As in recordings of the original the ordinary enemies have a bar with percent,
            // and a small gift stands beside every line with a chest.
            foreach (var (i, r) in rows.Index()) templ.Set($"TargetMonster{i + 1}", new LuaTable().Set("Max", r.Max).Set("Description", Wording(r.Text)).Set("Weight", r.Weight).Set("IsBar", r.Ordinary ? 1 : 0)
                .Set("RewardNpc", r.Gift).Set("Hint", r.Ordinary ? "0" : "")); // "0" keeps every ordinary enemy out of the chat
            c.Traced = list;
            c.Post(World.ScriptFrame, Pickle.Pack(ProgressOpen, new LuaTable().Set("ID", list).Set("status", 1).Set("endtime", AtSecret(copy) || progress.Complete ? 0L : progress.EndsAt).Set("level", "RewardNone")
                .Set("templ", templ)
                .Set("reward", new LuaTable().Set("Money", 0).Set("Exp", 0).Set("ExpPVP", 0).Set("RepuID", 0).Set("RepuValue", 0).Set("Items", new LuaTable()))
                .Set("progress", Numbers(rows))));
        }
    }

    /// <summary>Before the player leaves the map. The client forgets the list then, but its window would not.</summary>
    void CloseProgress(Connection c)
    {
        lock (_tracing)
        {
            if (c.Traced == 0) return;
            c.Post(World.ScriptFrame, Pickle.Pack(ProgressClose, c.Traced, false));
            c.Traced = 0;
        }
    }

    void TellProgress(Instance copy, Progress progress, bool done)
    {
        lock (_tracing)
        {
            var (list, rows) = ListOf(copy, progress);
            var news = Pickle.Pack(ProgressNews, new LuaTable().Set("ID", list).Set("status", 1).Set("progress", Numbers(rows)));
            foreach (var o in OnScene(copy.Uid).Where(o => o.InWorld && o.Traced == list))
            {
                o.Post(World.ScriptFrame, news);
                if (done) o.Post(World.ScriptFrame, Pickle.Pack(ProgressDone, list, new LuaTable()));
            }
        }
    }

    void TellCopy(Instance copy, string text)
    {
        foreach (var o in OnScene(copy.Uid)) if (o.InWorld) _ = Tell(o, text, CancellationToken.None);
    }

    /// <summary>An enemy on a copy has been defeated.</summary>
    void Advance(Instance copy, Enemy enemy, IReadOnlyDictionary<long, double> shares)
    {
        if (copy.Progress is not { } progress) return;
        var dungeon = Dungeons.All[copy.Book];
        var alive = Standing(copy);
        if (AtSecret(copy))
        {
            if (enemy.Npc.Boss && !dungeon.Finale(copy.Difficulty)!.Bosses.Any(b => alive.Contains(b.Tid)) && copy.See("finale-over")) TellProgress(copy, progress, true);
            return;
        }
        BeginProgress(copy, progress);
        ExpireProgress(copy, progress); // the last enemy may fall before anybody has looked at the clock again
        if (!progress.Defeated(enemy.Home.Uid, enemy.Npc.Boss, alive, shares.Keys)) return;
        bool complete = progress.Complete && copy.See("complete");
        TellProgress(copy, progress, complete);
        if (!complete)
        {
            if (enemy.Npc.Boss && progress.BossesDone)
                TellCopy(copy, $"The dungeon is at {progress.Percent} percent. Defeat {progress.Missing} more enemies for the last reward chest. Leave and enter again to begin at the start, the portals stay open");
            return;
        }
        FinishProgress(copy, progress, enemy);
    }

    /// <summary>100 percent: the last chest, and in time the secret encounter.</summary>
    void FinishProgress(Instance copy, Progress progress, Enemy? last)
    {
        var dungeon = Dungeons.All[copy.Book];
        RewardCompletion(copy, progress, last);
        foreach (var o in OnScene(copy.Uid).Where(o => !copy.HasSeen(Late(Pid(o.Selected!))) || progress.Fighters.Contains(Pid(o.Selected!)))) { o.Cleared = copy; if (copy.HasSeen(ByChance)) o.Achieved.Enqueue((Activities.Random, copy.Map)); }
        lock (_world) foreach (long pid in progress.Fighters) if (_online.TryGetValue(pid, out var c)) c.Achieved.Enqueue((Activities.Dungeon, copy.Map));
        if (dungeon.Finale(copy.Difficulty) is null || copy.HasSeen("finale-lost")) return;
        copy.See("finale-ready");
        float[] lair = dungeon.Hidden!.Bosses[0].Place, before = dungeon.Stops[^1].Bosses[0].Place;
        if (Dungeons.IsApart(copy.Map)) TellCopy(copy, "A secret enemy appears in another part of the dungeon. The portal beside the last boss leads to it");
        else if (Math.Abs(lair[0] - before[0]) + Math.Abs(lair[1] - before[1]) > 3000) TellCopy(copy, "A secret enemy appears further on, beyond the place of the last boss");
        else if (last is not { Npc.Boss: true }) TellCopy(copy, "A secret enemy appears where the last boss stood");
        StartFinale(copy);
    }

    void BeginProgress(Instance copy, Progress progress)
    {
        bool secret = Dungeons.All[copy.Book].Finale(copy.Difficulty) is not null;
        long now = ServerClock;
        if (!progress.Begin(now, secret ? Loot.Now.Progress.MinutesFor(copy.Book) : 0) || progress.EndsAt == 0) return;
        if (SecretTime is { } own) progress.Shorten(now + own);
        foreach (var o in OnScene(copy.Uid)) ShowProgress(o); // now with its clock
    }

    void ExpireProgress(Instance copy, Progress progress)
    {
        if (!progress.Expire(ServerClock)) return;
        copy.See("finale-lost");
        foreach (var o in OnScene(copy.Uid)) ShowProgress(o);
        TellCopy(copy, "The time is over, the secret enemy will not appear. The last reward chest can still be reached");
    }

    /// <summary>Once a second for every player on a copy.</summary>
    void WatchProgress(Connection c, Instance copy)
    {
        if (copy.Progress is not { } progress) return;
        if (_fight.IsFighting(Pid(c.Selected!))) BeginProgress(copy, progress);
        ExpireProgress(copy, progress);
        lock (progress.Gathered) Gather(copy, progress);
    }

    /// <summary>
    /// 100 percent must always be possible, so never more enemies are asked for than there are. If the owner of the server wants it, the missing ones also come to the
    /// last arena once all bosses are defeated, a few at a time. The original did not do that.
    /// </summary>
    void Gather(Instance copy, Progress progress)
    {
        if (!progress.BossesDone || progress.Complete || copy.HasSeen("complete")) return;
        var living = _fight.On(copy.Uid).Where(e => progress.Counts(e.Home.Uid)).ToArray();
        if (progress.Settle(living.Length, Environment.TickCount64))
        {
            foreach (var o in OnScene(copy.Uid)) ShowProgress(o);
            if (!progress.Complete || !copy.See("complete")) return;
            TellProgress(copy, progress, true);
            FinishProgress(copy, progress, null);
            return;
        }
        if (GatherTime is null && Loot.Now.Progress.GatherMinutes == 0) return; // as in the original: whoever wants all of them has to look for them
        if (Environment.TickCount64 - progress.ChangedAt < (GatherTime ?? Loot.Now.Progress.GatherMinutes * 60_000L) || living.Any(e => progress.Gathered.Contains(e.Home.Uid) && e.Attackers.Count > 0)) return;
        progress.Wait();
        var arena = progress.Stops[^1];
        float[][] spots = [arena.Bosses[0].Place, arena.ChestAt, arena.RewardAt, arena.Arrive];
        int come = 0;
        foreach (var e in living.Where(e => !progress.Gathered.Contains(e.Home.Uid)).Take(Math.Min(spots.Length, progress.Missing)))
        {
            if (_fight.Move(e.Home.Uid, spots[come]) is not { } moved) continue;
            come++;
            progress.Gathered.Add(moved.Npc.Uid);
            foreach (var o in OnScene(copy.Uid).Where(o => o.InWorld))
            {
                if (o.Hide(moved.Npc.Uid)) o.Post(World.SyncLeave, World.Leave([moved.Npc.Uid]));
                Present(o, moved);
            }
        }
        if (come > 0) TellCopy(copy, $"{progress.Missing} enemies are missing for 100 percent. Some of them have come to the place of the last boss");
    }
}
