namespace CloudriseReborn;

/// <summary>The chapters of the story and their rewards, see <see cref="Chapters"/>.</summary>
sealed partial class Game
{
    Task ShowChapters(Connection c, CancellationToken stop) => c.Send(stop, Chapters.Taken, Chapters.TakenBy(c.Selected?[IStorage.PreferenceKey] as LuaTable));

    async Task<bool> ChapterMessage(Connection c, int msg, object?[] a, CancellationToken stop)
    {
        if (msg != Chapters.Take) return false;
        if (At(a, 0) is not { } chapter || c.Selected is not { } actor || c.Items is not { } bag || c.Quests is not { } quests || !Holds(c)) return true;
        bool forQuests = a.ElementAtOrDefault(1) is true;
        if (Chapters.Claim(actor[IStorage.PreferenceKey] as LuaTable, quests, (int)Math.Clamp(chapter, 0, 1000), forQuests, DateTimeOffset.UtcNow) is not var (next, gifts)) return true;
        foreach (var gift in gifts) if (gift is [var item, var count, var bound]) bag.Await(item, count, bound != 0); // what does not fit into the bag waits for room
        c.Selected = PlayerPreferences.With(actor, IStorage.PreferenceKey, next);
        Store(c, IStorage.PreferenceKey, next);
        Store(c, ItemKey, bag.Save());
        c.Log($"Takes the reward of chapter {chapter}{(forQuests ? " for its quests" : "")}: {string.Join(", ", gifts.Select(g => $"{g[0]}x{g[1]}"))}");
        await c.Send(stop, Chapters.Given, chapter, forQuests);
        await ItemNews(c, stop);
        return true;
    }
}
