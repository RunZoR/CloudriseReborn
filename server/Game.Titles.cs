namespace CloudriseReborn;

/// <summary>Titles: getting one from an item or a quest, wearing it, and the end of those that only last a while.</summary>
sealed partial class Game
{
    async Task<bool> TitleMessage(Connection c, int msg, object?[] a, CancellationToken stop)
    {
        if (msg is not (Titles.Wear or Titles.TakeOff)) return false;
        if (!c.InWorld || !Holds(c) || c.Items is not { } bag) return true;
        await WatchTitles(c, stop); // it may just have ended
        if (msg == Titles.Wear)
        {
            if (At(a, 0) is not (> 0 and <= int.MaxValue and var id) || bag.TitleEnds((int)id) == 0 || !Titles.All.TryGetValue((int)id, out var title) || !title.Fits(BodyOf(c))) { c.Log("This title is not there"); return true; }
            if (bag.TitleAt(title.Place) == id) return true;
            bag.WearTitle(title.Place, (int)id);
        }
        else
        {
            if (At(a, 0) is not (>= 1 and <= Titles.Places and var place) || bag.TitleAt((int)place) == 0) return true;
            bag.WearTitle((int)place, 0);
        }
        Store(c, ItemKey, bag.Save());
        ShowTitles(c);
        return true;
    }

    static int BodyOf(Connection c) => c.Selected?["prop_base_skeleton"] is long body and >= 0 and < 31 ? (int)body : 1;

    /// <summary>Whether an item with this title would be of use. One that only lasts a while can be made to last longer.</summary>
    internal static bool MayGetTitle(Connection c, int title) => c.Items is { } bag && Titles.All.TryGetValue(title, out var t) && t.Fits(BodyOf(c)) && bag.TitleEnds(title) != Bag.ForGood;

    async Task GiveTitle(Connection c, int title, CancellationToken stop)
    {
        if (c.Items is not { } bag || !MayGetTitle(c, title)) return;
        long had = bag.TitleEnds(title), time = Titles.All[title].Time;
        bag.AddTitle(title, time == 0 ? Bag.ForGood : Math.Max(had, Clock) + time);
        Store(c, ItemKey, bag.Save());
        await c.Send(stop, had == 0 ? Titles.Added : Titles.Changed, title, Titles.About(title, bag.TitleEnds(title)));
        c.Post(World.SyncUpdate, World.Titled(Pid(c.Selected!), c.Titles, Titles.OwnedBy(bag)));
        c.Log($"Title {title} received");
    }

    /// <summary>Achievements that need nothing but one quest. Those from before there were titles count on the next arrival.</summary>
    async Task TitlesFromQuests(Connection c, CancellationToken stop)
    {
        if (c.Quests is not { } quests) return;
        foreach (var (quest, title) in Titles.ByQuest)
            if (quests.Done.Contains(quest) && c.Items?.TitleEnds(title) == 0) await GiveTitle(c, title, stop);
    }

    static int[] EndTitles(Bag bag)
    {
        long now = Clock;
        int[] over = [.. bag.Titles().Where(t => t.Ends != Bag.ForGood && t.Ends <= now).Select(t => t.Title)];
        foreach (int title in over) bag.LoseTitle(title);
        return over;
    }

    async Task WatchTitles(Connection c, CancellationToken stop)
    {
        if (c.Items is not { } bag || EndTitles(bag) is not { Length: > 0 } over) return;
        Store(c, ItemKey, bag.Save());
        foreach (int title in over) await c.Send(stop, Titles.Removed, title);
        ShowTitles(c);
    }

    /// <summary>What the player wears now, for everybody who sees it.</summary>
    void ShowTitles(Connection c)
    {
        long pid = Pid(c.Selected!);
        lock (_world)
        {
            c.Titles = Titles.WornBy(c.Items!); // under the same lock as the arrival of others, so none of them keeps the old ones
            var frame = World.Titled(pid, c.Titles);
            foreach (var o in Viewers(pid)) o.Post(World.SyncUpdate, o == c ? World.Titled(pid, c.Titles, Titles.OwnedBy(c.Items!)) : frame);
        }
    }
}
