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

    /// <summary>Another line of this server kept portraits with the settings of each character. They move to the account, where they are now, and the one shown stays.</summary>
    internal void MovePortraits(Connection c)
    {
        if (c.Items is not { } bag || c.Selected is not { } actor || c.Mall?.Wallet is not { } wallet
            || Honors.OldPortraits(actor[IStorage.PreferenceKey] as LuaTable) is not var (had, shown, without)) return;
        // Pictures that were free for a class there have no source here, so the one shown is kept like one that was earned.
        int Usable(int id, bool frame) => id != 0 && Portraits.All.TryGetValue(id, out var entry) && entry.Frame == frame && Portraits.Fits(actor, id) ? id : 0;
        int icon = Usable((int)(shown >> 16), false), border = Usable((int)(shown & 65535), true);
        foreach (int id in had.Append(icon).Append(border))
            if (id != 0 && !Portraits.IsDefault(actor, id) && Portraits.All.TryGetValue(id, out var known) && !known.Hidden) wallet.AddPortrait(id);
        if (bag.ChosenPortrait is null && (icon | border) != 0) bag.ChoosePortrait(Portraits.Pack(icon != 0 ? icon : (int)(Portraits.AtCreation(actor) >> 16), border));
        ShowSavedPortrait(actor, bag);
        c.Selected = PlayerPreferences.With(actor, IStorage.PreferenceKey, without);
        lock (wallet.Gate) // first, as everywhere
        using (_store.Together())
        {
            SaveWallet(c);
            Store(c, ItemKey, bag.Save());
            Store(c, IStorage.PreferenceKey, without);
        }
    }
}
