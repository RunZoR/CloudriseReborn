namespace CloudriseReborn;

/// <summary>Achievements, see <see cref="Achievements"/>.</summary>
sealed partial class Game
{
    /// <summary>All the client has to know after a login. What somebody has done before there were achievements counts as well, but without a word for each.</summary>
    async Task ShowDeeds(Connection c, CancellationToken stop)
    {
        if (c.Items is not { } bag || c.Selected is not { } actor || Achievements.All.Count == 0) return;
        c.Deeds ??= Achievements.State.From(actor[IStorage.PreferenceKey] as LuaTable, bag.Vocation);
        var done = new List<int>();
        foreach (var news in Known(c, c.Deeds, bag)) done.AddRange(news.Done);
        if (done.Count > 0) await Reward(c, done, false, stop);
        KeepDeeds(c);
        await c.Send(stop, Achievements.Told, c.Deeds.Table(), false);
    }

    /// <summary>What can be found out again at any time.</summary>
    IEnumerable<Achievements.News> Known(Connection c, Achievements.State deeds, Bag bag)
    {
        var all = new List<Achievements.News?> { deeds.Reach(Achievements.Level, bag.Level - Levels.First), deeds.Reach(Achievements.Mounts, c.Mounts?.Ids.Count() ?? 0), deeds.Walk(c.Place.Map, c.Place.X, c.Place.Y) };
        var craft = Craft(c);
        all.Add(deeds.Reach(Achievements.Recipes, craft.Learned.Keys.Count(id => Crafting.Of(id) is { Cooking: false })));
        all.Add(deeds.Reach(Achievements.Dishes, craft.Learned.Keys.Count(id => Crafting.Of(id) is { Cooking: true })));
        for (int level = _homes.Of(c.Account)?.Level ?? 0; level > 0; level--) all.Add(deeds.Reach(Achievements.Home(level), 1));
        if (c.Quests is { } quests) all.AddRange(quests.Done.Select(id => deeds.Reach(Achievements.Quest(id), 1)));
        return all.OfType<Achievements.News>();
    }

    /// <summary>Something has happened that achievements may wait for.</summary>
    async Task Achieve(Connection c, Func<Achievements.State, Achievements.News?> what, CancellationToken stop)
    {
        if (c.Deeds is not { } deeds || what(deeds) is not { } news) return;
        if (news.Done.Count > 0) await Reward(c, news.Done, true, stop);
        KeepDeeds(c);
        await c.Send(stop, Achievements.Told, deeds.Table(news.Moved), true);
        if (news.Done.Count == 0) return;
        await ItemNews(c, stop);
        if (c.Quests is { } s) await Biographies.Refresh(c, s, stop); // one of them can open a biography
    }

    /// <summary>A home is new or has a higher level: everybody of its account who is there hears of it in his own turn.</summary>
    void HomeGrown(Home home)
    {
        foreach (var o in SignedIn().Where(o => Owns(o, home)))
            for (int level = 1; level <= home.Level; level++) o.Happened.Enqueue(Achievements.Home(level));
    }

    /// <summary>Points, things and titles. What does not fit into the bag waits for room.</summary>
    async Task Reward(Connection c, List<int> done, bool heard, CancellationToken stop)
    {
        foreach (int id in done)
        {
            var deed = Achievements.All[id];
            foreach (var gift in deed.Gifts) if (gift is [var item, var count] && Items.Of(item) is not null) c.Items!.Await(item, count, true);
            if (deed.Title != 0) await GiveTitle(c, deed.Title, stop);
        }
        if (heard) await c.SendFrame(World.SyncUpdate, World.Renown(Pid(c.Selected!), c.Deeds!.Points), stop);
        c.Log($"Achievements: {string.Join(", ", done.Take(30))}, {c.Deeds!.Points} points");
    }

    void KeepDeeds(Connection c)
    {
        var next = PlayerPreferences.With(c.Selected![IStorage.PreferenceKey] as LuaTable, Achievements.Key, c.Deeds!.Save());
        c.Selected = PlayerPreferences.With(c.Selected!, IStorage.PreferenceKey, next);
        Store(c, IStorage.PreferenceKey, next);
    }
}
