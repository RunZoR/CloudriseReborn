namespace CloudriseReborn;

/// <summary>Portraits, see <see cref="Honors"/>. Titles are in Game.Titles.cs.</summary>
sealed partial class Game
{
    Task<bool> PortraitMessage(Connection c, int msg, object?[] a)
    {
        if (msg != Honors.UsePortrait) return Task.FromResult(false);
        if (!c.InWorld || c.Selected is not { } actor || At(a, 0) is not { } picture) return Task.FromResult(true);
        if (Honors.Show(actor[IStorage.PreferenceKey] as LuaTable, c.Items!.Vocation, picture, At(a, 1) ?? 0) is not { } next) { c.Log($"Portrait {picture} is not one of this character"); return Task.FromResult(true); }
        KeepHonors(c, next);
        long pid = Pid(c.Selected!);
        var frame = World.Portrait(pid, Honors.Shown(next));
        lock (_world) foreach (var o in Viewers(pid)) o.Post(World.SyncUpdate, frame);
        _friends.PortraitChanged(c, Honors.Shown(next));
        _teams.PortraitChanged(c);
        return Task.FromResult(true);
    }

    /// <summary>Whether an item with this portrait would be of any use to the character.</summary>
    internal static bool MayGetPortrait(Connection c, int id) => c is { Selected: { } actor, Items: { } bag } && Honors.AddPortrait(actor[IStorage.PreferenceKey] as LuaTable, bag.Vocation, id) is not null;

    void KeepHonors(Connection c, LuaTable next)
    {
        c.Selected = PlayerPreferences.With(PlayerPreferences.With(c.Selected!, IStorage.PreferenceKey, next), Honors.Actor, Honors.Shown(next));
        Store(c, IStorage.PreferenceKey, next);
    }

    async Task NewPortrait(Connection c, int portrait, CancellationToken stop)
    {
        if (c.Selected is not { } actor || Honors.AddPortrait(actor[IStorage.PreferenceKey] as LuaTable, c.Items!.Vocation, portrait) is not { } next) return;
        KeepHonors(c, next);
        await c.Send(stop, Honors.NewPortrait, portrait);
        c.Log($"New portrait {portrait}");
    }

    /// <summary>For two days in December 2026 titles were kept with the settings. They move to the bag, where they are now.</summary>
    void MoveTitles(Connection c)
    {
        if (c.Items is not { } bag || Honors.OldTitles(c.Selected?[IStorage.PreferenceKey] as LuaTable) is not var (titles, worn, without)) return;
        foreach (int title in titles) if (bag.TitleEnds(title) == 0 && Titles.All.ContainsKey(title)) bag.AddTitle(title, Bag.ForGood);
        foreach (int title in worn) if (Titles.All.TryGetValue(title, out var t) && bag.TitleEnds(title) != 0 && bag.TitleAt(t.Place) == 0) bag.WearTitle(t.Place, title);
        Store(c, ItemKey, bag.Save());
        KeepHonors(c, without);
    }
}
