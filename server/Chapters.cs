namespace CloudriseReborn;

/// <summary>
/// The chapters of the story in the window with the storyline (addons/QuestChapter, modules/quest/quest_chapter). The client has their table and works out by itself how far somebody
/// is, but it shows none at all before it knows which rewards were taken (265). A chapter can have two of them: one for its quests, one for everything it asks for.
/// </summary>
static class Chapters
{
    /// <summary>Server: the rewards that were taken, {[number] = true}. Client: take one (chapter, true for the one of its quests). Server: here it is.</summary>
    public const int Taken = 265, Take = 511, Given = 761;
    const int ForQuests = 1024; // added to the number of a chapter: the reward for its quests
    const string Key = "chapters"; // among the settings of the character

    /// <param name="Before">One of these quests opens the chapter.</param>
    /// <param name="Camp">Only for one of the two camps, which nobody belongs to here.</param>
    /// <param name="Since">From this time on, in ms.</param>
    /// <param name="All">Quests that must be done, those of other classes do not count.</param>
    /// <param name="Any">Of these one is enough.</param>
    /// <param name="Others">Asks for reputation or an achievement, which nobody has here.</param>
    /// <param name="Gifts">For everything: things, each with how many and whether they are bound.</param>
    public sealed record Chapter(int Level, int[] Before, bool Camp, long Since, int[] All, int[] Any, int[] Biographies, bool Others, int[][] Gifts, int[][] QuestGifts);

    static readonly Lazy<SortedDictionary<int, SortedDictionary<int, Chapter>>> _all = new(() => Content.Bytes("chapters.json") is null ? [] : Content.Load<SortedDictionary<int, SortedDictionary<int, Chapter>>>("chapters.json"));
    /// <summary>By class and number.</summary>
    public static SortedDictionary<int, SortedDictionary<int, Chapter>> All => _all.Value;

    static bool Open(Chapter c, Quests.State s, DateTimeOffset now) =>
        s.Level >= c.Level && !c.Camp && (c.Before.Length == 0 || c.Before.Any(s.Done.Contains)) && now.ToUnixTimeMilliseconds() >= c.Since;

    public static bool QuestsDone(Chapter c, Quests.State s, DateTimeOffset now)
    {
        bool Mine(int quest) => !Quests.All.TryGetValue(quest, out var q) || s.ForMe(q);
        int[] all = [.. c.All.Where(Mine)], any = [.. c.Any.Where(Mine)];
        return Open(c, s, now) && all.All(s.Done.Contains) && (any.Length == 0 || any.Any(s.Done.Contains));
    }

    public static bool Finished(Chapter c, Quests.State s, DateTimeOffset now) => QuestsDone(c, s, now) && !c.Others && c.Biographies.All(b => s.Told.GetValueOrDefault(b) > 0);

    public static LuaTable TakenBy(LuaTable? preferences)
    {
        var t = new LuaTable();
        foreach (var (id, _) in (preferences?[Key] as LuaTable)?.Hash ?? []) t.Set(id, true);
        return t;
    }

    /// <summary>One of the two rewards of a chapter, once.</summary>
    public static (LuaTable Next, int[][] Gifts)? Claim(LuaTable? preferences, Quests.State s, int chapter, bool forQuests, DateTimeOffset now)
    {
        return All.GetValueOrDefault(s.Vocation)?.GetValueOrDefault(chapter) is { } c ? Claim(preferences, s, chapter, c, forQuests, now) : null;
    }
    internal static (LuaTable Next, int[][] Gifts)? Claim(LuaTable? preferences, Quests.State s, int chapter, Chapter c, bool forQuests, DateTimeOffset now)
    {
        var gifts = forQuests ? c.QuestGifts : c.Gifts;
        long id = forQuests ? ForQuests + chapter : chapter;
        var mine = preferences?[Key] as LuaTable;
        return gifts.Length == 0 || mine?[id] is not null || !(forQuests ? QuestsDone(c, s, now) : Finished(c, s, now)) ? null : (PlayerPreferences.With(preferences, Key, PlayerPreferences.With(mine, id, 1L)), gifts);
    }
}
