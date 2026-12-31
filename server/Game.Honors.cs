namespace CloudriseReborn;

sealed partial class Game
{
    /// <summary>For two days in December 2026 titles were kept with the settings. They move to the bag, where they are now.</summary>
    void MoveTitles(Connection c)
    {
        if (c.Items is not { } bag || Honors.OldTitles(c.Selected?[IStorage.PreferenceKey] as LuaTable) is not var (titles, worn, without)) return;
        foreach (int title in titles) if (bag.TitleEnds(title) == 0 && Titles.All.ContainsKey(title)) bag.AddTitle(title, Bag.ForGood);
        foreach (int title in worn) if (Titles.All.TryGetValue(title, out var t) && bag.TitleEnds(title) != 0 && bag.TitleAt(t.Place) == 0) bag.WearTitle(t.Place, title);
        Store(c, ItemKey, bag.Save());
        c.Selected = PlayerPreferences.With(c.Selected!, IStorage.PreferenceKey, without);
        Store(c, IStorage.PreferenceKey, without);
    }
}
