namespace CloudriseReborn;

/// <summary>
/// The daily and weekly activities. Their quests begin on their own, are counted by what happens in the game and handed in from the client's window
/// for practice. After a reset they begin anew, and a reward nobody took is paid then.
/// </summary>
sealed partial class Game
{
    const int DailyTemplates = 67, QuestOver = 480;
    const string PracticeWindow = "PracticeRouteNew", PracticeValue = "\0\0PracticeRoute.Activity.";

    static long PayOf(Activities.Activity a) => Config.Now.Money(a.Money);

    /// <summary>Those the client should know of: what is for the level, and what is still to be handed in.</summary>
    static IEnumerable<(Activities.Activity Of, Activities.State Now)> ActivitiesOf(Bag bag, DateTime now)
    {
        foreach (var a in Activities.All)
            if ((a.Kind != Activities.Event || Config.Now.Events.Enabled) && bag.ActivityOf(a.Scheme) is var s && s.Period == a.Period(now) && s.Period > 0 && (a.IsFor(bag.Level) || (Activities.IsReady(a, s) || Activities.IsPaid(s)) && Activities.TwinOf(a)?.IsFor(bag.Level) != true)) yield return (a, s);
    }

    /// <summary>Begins what is new since the last reset. Runs under the character gate.</summary>
    bool RenewActivities(Connection c)
    {
        if (c.Items is not { } bag) return false;
        var now = DateTime.Now;
        bool paid = false, changed = false;
        foreach (var a in Activities.All)
        {
            var old = bag.ActivityOf(a.Scheme);
            long period = a.Period(now);
            if (old.Period >= period) continue; // also if the clock was set back
            bool ready = old.Period > 0 && Activities.IsReady(a, old);
            if (!ready && !a.IsFor(bag.Level)) continue;
            // The spirits counted before there was this window. Whoever had three of them has had the reward.
            int bits = a.Kind != Activities.Spirit || old.Period > 0 ? 0 : bag.LedAway(period) is var led && led >= Activities.SpiritsWanted ? Activities.SpiritsWanted | Activities.Paid : led;
            // Grown out of an activity whose quest goes on in this one: it takes along what was done.
            if (!ready && Activities.TwinOf(a) is { } twin && bag.ActivityOf(twin.Scheme) is var done && done.Period == period)
            {
                bits = done.Bits;
                bag.SetActivity(twin.Scheme, done with { Bits = done.Bits | Activities.Paid });
            }
            bag.SetActivity(a.Scheme, new(period, Activities.Choose(a, period, bag.Level), bits));
            changed = true;
            if (ready) { PayActivity(c, bag, a); paid = true; }
        }
        if (changed) Store(c, ItemKey, bag.Save());
        return paid;
    }

    static void PayActivity(Connection c, Bag bag, Activities.Activity a)
    {
        bag.Pay(PayOf(a));
        foreach (var g in Activities.Given(a)) if (Items.Of(g.Item) is not null && Fitting(bag, g.Item, g.Count) is > 0 and var fits) bag.Give(g.Item, fits);
        c.Log($"Reward of activity {a.Key}");
    }

    /// <summary>For the list of all quests on arrival: those that are open, and the numbers of the finished ones.</summary>
    (LuaTable[] Open, int[] Finished) ArrivingActivities(Connection c)
    {
        c.ActivitiesTold.Clear();
        if (c.Items is not { } bag) return ([], []);
        RenewActivities(c); // the caller tells about the items
        var all = ActivitiesOf(bag, DateTime.Now).ToArray();
        foreach (var (a, s) in all) c.ActivitiesTold[a.Scheme] = (Activities.QuestOf(a, s).Id, s.Bits);
        return ([.. all.Where(x => !Activities.IsPaid(x.Now)).Select(x => Activities.Record(x.Of, x.Now, PayOf(x.Of)))],
            [.. all.Where(x => Activities.IsPaid(x.Now)).Select(x => Activities.QuestOf(x.Of, x.Now).Id)]);
    }

    /// <summary>Tells the client what is different from what it knows.</summary>
    async Task SendActivities(Connection c, CancellationToken stop)
    {
        if (c.Items is not { } bag || !c.InWorld) return;
        bool paid = RenewActivities(c);
        var now = ActivitiesOf(bag, DateTime.Now).ToDictionary(x => x.Of.Scheme);
        // First what is gone: two activities can have the same quest, one after the other.
        foreach (var (scheme, (quest, bits)) in c.ActivitiesTold.ToArray())
        {
            if (now.TryGetValue(scheme, out var x) && Activities.QuestOf(x.Of, x.Now).Id == quest && (bits & ~x.Now.Bits) == 0) continue;
            if (now.TryGetValue(scheme, out x) && x.Of.Kind == Activities.Spirit && Activities.QuestOf(x.Of, x.Now).Id == quest && x.Now.Bits > bits) continue; // a number, not bits
            c.ActivitiesTold.Remove(scheme);
            if ((bits & Activities.Paid) != 0) await c.Send(stop, Biographies.QuestDone, quest, false);
            else await c.Send(stop, Biographies.QuestStopped, quest);
        }
        await SendPracticeList(c, stop);
        foreach (var (scheme, (a, s)) in now)
        {
            int quest = Activities.QuestOf(a, s).Id;
            bool known = c.ActivitiesTold.TryGetValue(scheme, out var told);
            if (known && told.Bits == s.Bits) continue;
            c.ActivitiesTold[scheme] = (quest, s.Bits);
            if (Activities.IsPaid(s))
            {
                if (known) await c.Send(stop, QuestOver, quest);
                await c.Send(stop, Biographies.QuestDone, quest, true);
            }
            else if (known) await c.Send(stop, 100, Activities.Change(a, s));
            else await c.Send(stop, 636, Activities.Record(a, s, PayOf(a)));
        }
        if (!paid) return;
        await Tell(c, "The reward of an activity you had finished before the reset was added to your bag.", stop);
        await ItemNews(c, stop);
    }

    /// <summary>Something happened that an activity may ask for. What is the enemy or the map of the dungeon.</summary>
    async Task CountActivity(Connection c, string kind, int what, CancellationToken stop)
    {
        if (c.Items is not { } bag) return;
        RenewActivities(c);
        bool any = false;
        foreach (var (a, s) in ActivitiesOf(bag, DateTime.Now).ToArray())
        {
            if (a.Kind != kind || Activities.IsPaid(s) || Activities.IsReady(a, s)) continue;
            int bits = kind switch
            {
                Activities.Dungeon => Activities.MapOf(s) == what ? 1 : 0,
                Activities.Bounty => s.Bits | Activities.QuestOf(a, s).Goals.Index().Where(g => g.Item.Tid == what).Aggregate(0, (all, g) => all | 1 << g.Index),
                _ => s.Bits + 1
            };
            if (bits == s.Bits) continue;
            bag.SetActivity(a.Scheme, s with { Bits = bits });
            any = true;
        }
        if (!any) return;
        Store(c, ItemKey, bag.Save());
        await SendActivities(c, stop);
    }

    async Task HandInActivity(Connection c, int quest, CancellationToken stop)
    {
        if (c.Items is not { } bag) return;
        await SendActivities(c, stop); // the reset may have been a moment ago
        var mine = ActivitiesOf(bag, DateTime.Now).FirstOrDefault(x => Activities.QuestOf(x.Of, x.Now).Id == quest && Activities.IsReady(x.Of, x.Now));
        if (mine.Of is not { } a) { c.Log($"Activity quest {quest} is not complete"); return; }
        bag.SetActivity(a.Scheme, mine.Now with { Bits = mine.Now.Bits | Activities.Paid });
        PayActivity(c, bag, a);
        Store(c, ItemKey, bag.Save()); // the mark and the reward are saved as one
        await SendActivities(c, stop);
        await ItemNews(c, stop);
    }

    /// <summary>The window for practice asks for its quests again.</summary>
    async Task<bool> PracticeButton(Connection c, object?[] values, CancellationToken stop)
    {
        c.PracticeTold = null;
        await SendActivities(c, stop);
        return true;
    }

    /// <summary>
    /// Fills the list of the window. The client asks for it only after it was told of a new day (seen with its own scripts), so it gets it on arrival and whenever another quest is up.
    /// Without this the window stays empty.
    /// </summary>
    async Task SendPracticeList(Connection c, CancellationToken stop)
    {
        if (c.Items is not { } bag) return;
        var now = DateTime.Now;
        var all = ActivitiesOf(bag, now).ToArray();
        // World bosses have no quest, the window reads a value of the character. They pay once a week here.
        long bosses = bag.ClaimsSince(Loot.Period(3, now), (map, mode, _) => map > 0 && mode == WorldClaim);
        var described = Activities.OnlyDescribed.Where(a => a.IsFor(bag.Level)).ToArray();
        string news = string.Join(' ', all.Concat(described.Select(a => (Of: a, Now: default(Activities.State)))).Select(x => $"{x.Of.Scheme}:{Activities.QuestOf(x.Of, x.Now).Id}:{x.Now.Choice}")) + $" {bosses} {now:d}";
        if (c.PracticeTold == news) return;
        if (c.PracticeTold is not null)
        {
            await c.Send(stop, World.InvokeClient, PracticeWindow, "UpdateDateChangeTime"); // the window counts the hours to six o'clock from midnight
            await c.Send(stop, World.InvokeClient, PracticeWindow, "UpdateActivityDate");
        }
        c.PracticeTold = news;
        var (templates, schemes) = (new LuaTable(), new LuaTable());
        foreach (var (a, s) in all.Concat(described.Select(a => (a, default(Activities.State)))))
        {
            int quest = Activities.QuestOf(a, s).Id;
            templates.Set(quest, Activities.Template(a, s, PayOf(a)));
            schemes.Set((long)a.Scheme, new LuaTable((long)quest));
        }
        foreach (var (group, none) in Agenda.QuestsOfTheDay().Hash) if (schemes[group] is null) schemes.Set(group, none); // the window breaks if one it always looks for is missing
        if (templates.Hash.Count > 0) await c.Send(stop, DailyTemplates, templates);
        await c.Send(stop, CustomValues, Pid(c.Selected!), new LuaTable().Set(PracticeValue + "world_boss.nFinishNumber", bosses).Set("\0\0RandomDungeonInfo.Count", (long)bag.ActivityOf(RandomDungeon).In(Loot.Period(1, now))), false, new LuaTable());
        await c.Send(stop, World.InvokeClient, PracticeWindow, "SetActivitiesTables", schemes);
    }

    const int RandomDungeon = 1069; // the client's number of the entrance that leads into one of several dungeons
    const int MostRandom = 4;       // so many it counts in a day

    /// <summary>A dungeon of the search by chance is finished. The window of the queue shows how many of them there were today.</summary>
    async Task CountRandom(Connection c, CancellationToken stop)
    {
        if (c.Items is not { } bag) return;
        long today = Loot.Period(1, DateTime.Now);
        int done = bag.ActivityOf(RandomDungeon).In(today);
        if (done >= MostRandom) return;
        bag.SetActivity(RandomDungeon, new(today, 0, done + 1));
        Store(c, ItemKey, bag.Save());
        await c.Send(stop, CustomValues, Pid(c.Selected!), new LuaTable().Set("\0\0RandomDungeonInfo.Count", done + 1L), false, new LuaTable());
    }

    /// <summary>Where to go for an activity: the enemies of a bounty, or the entrance of the dungeon.</summary>
    static Task TraceActivity(Connection c, int quest, long scene, CancellationToken stop)
    {
        if (c.Items is not { } bag || ActivitiesOf(bag, DateTime.Now).FirstOrDefault(x => Activities.QuestOf(x.Of, x.Now).Id == quest) is not { Of: { } a, Now: var s } || Activities.IsPaid(s)) return Task.CompletedTask;
        static object? Point(float x, float y, float z, long uid, int tid) => new LuaTable().Set("fX", (double)x).Set("fY", (double)y).Set("fZ", (double)z).Set("area", 0).Set("uid", uid).Set("tid", tid);
        List<object?> points = [];
        if (a.Kind == Activities.Bounty && !Activities.IsReady(a, s))
            foreach (var (i, g) in Activities.QuestOf(a, s).Goals.Index())
                if (g.Map == scene && (s.Bits >> i & 1) == 0 && WorldBosses.BountyOf(g.Map, g.Tid) is { } b) points.Add(Point(b.Place[0], b.Place[1], b.Place[2], 0, g.Tid));
        if (a.Kind == Activities.Dungeon && !Activities.IsReady(a, s))
            foreach (var (map, door) in Dungeons.Portals)
                if (map == scene && Dungeons.Behind(door.Uid) == Activities.MapOf(s)) points.Add(Point(door.X, door.Y, door.Z, door.Uid, door.Tid));
        return c.Send(stop, 528, quest, scene, new LuaTable().Set("npc_uids", new LuaTable()).Set("points", new LuaTable([.. points]))
            .Set("regions", new LuaTable()).Set("regions_type", new LuaTable()).Set("icon_type", 1).Set("submit", new LuaTable()));
    }
}
