namespace CloudriseReborn;

/// <summary>
/// The sign-in of the day (addons/ActivityRun, DailySign). Once a day, from six in the morning on, a character signs in and draws its fortune, one of twelve buffs that last a day. From the first
/// time on fourteen days belong together, and the third, fifth, seventh, tenth and fourteenth time in them have a gift. The rules are those of the original (wiki.biligame.com/gjqtwiki/龙星历),
/// the window and the fortunes are in the client. The list of the gifts came from the server and is lost: how many there are here is an estimate, that they belong to the sign-in is not.
/// </summary>
static class Almanac
{
    /// <summary>The icon beside the small map, the window it opens, and the scripts of the original server behind its buttons.</summary>
    public const string Icon = "SignDaily", Window = "ActivityRun", Script = "scripts/common/shedule/play_somethings_scheduler.lua", GiftScript = "scripts/activities/activity_run.lua", GiftList = "DailySign_1";
    public const int Days = 14;
    /// <summary>The character level from which the window tells of itself, shown as 15.</summary>
    public const int From = Levels.First + 14;
    /// <summary>1_11171 is what a merchant takes for his goods (应卯签), 1_1261 changes the fortune of the day (转逆铃).</summary>
    public const int Token = 1 << 24 | 11171, Bell = 1 << 24 | 1261;
    const long Silver = 500;
    const string Key = "signin"; // among the settings of the character
    const long Day = 86_400_000;

    static readonly SortedDictionary<int, (int Item, int Count)> Gifts = new() { [3] = (Token, 2), [5] = (Bell, 1), [7] = (Token, 3), [10] = (Bell, 1), [14] = (Token, 5) };
    /// <summary>All of the group DailySignInBuff: more healing taken, more from cooking, luck, fishing, friendship and so on. The server knows what the first one does, the others only show.</summary>
    public const int Lucky = 6_000_010; // the best of them
    static readonly int[] Fortunes = [.. Enumerable.Range(6_000_001, 12)];

    /// <summary>When it began, how often within the fourteen days, on which day last, the fortune and until when.</summary>
    sealed record State(long First, int Count, int Last, int Fortune, long Until, LuaTable Taken);
    static State Of(LuaTable? preferences)
    {
        var t = preferences?[Key] as LuaTable;
        long N(string name) => t?[name] as long? ?? 0;
        return new(N("first"), (int)N("count"), (int)N("last"), (int)N("fortune"), N("until"), t?["taken"] as LuaTable ?? new());
    }
    static LuaTable With(LuaTable? preferences, State s) => PlayerPreferences.With(preferences, Key, new LuaTable().Set("first", s.First).Set("count", (long)s.Count).Set("last", (long)s.Last)
        .Set("fortune", (long)s.Fortune).Set("until", s.Until).Set("taken", s.Taken));

    static long Ms(DateTimeOffset now) => now.ToUnixTimeMilliseconds();
    /// <summary>The number of the day, which begins at six by the clock of the server.</summary>
    static int DayOf(DateTimeOffset now) => (int)(now.LocalDateTime.AddHours(-6).Date - DateTime.UnixEpoch).TotalDays;
    static bool Runs(State s, DateTimeOffset now) => s.First > 0 && Ms(now) < s.First + Days * Day;

    public static bool SignedToday(LuaTable? preferences, DateTimeOffset now) => Of(preferences).Last == DayOf(now);

    /// <summary>Signs in. Null if that was already done today.</summary>
    public static (LuaTable Next, int Fortune)? Sign(LuaTable? preferences, DateTimeOffset now, Random dice)
    {
        var s = Of(preferences);
        if (s.Last == DayOf(now)) return null;
        if (!Runs(s, now)) s = s with { First = Ms(now), Count = 0, Taken = new() };
        s = s with { Count = Math.Min(Days, s.Count + 1), Last = DayOf(now), Fortune = Fortunes[dice.Next(Fortunes.Length)], Until = Ms(now) + Day };
        return (With(preferences, s), s.Fortune);
    }

    public static long Pay => Silver;

    /// <summary>Another fortune for the rest of the time. Null without one.</summary>
    public static (LuaTable Next, int Fortune)? Turn(LuaTable? preferences, DateTimeOffset now, Random dice)
    {
        var s = Of(preferences);
        if (FortuneOf(preferences, now) is null) return null;
        int[] others = [.. Fortunes.Where(f => f != s.Fortune)];
        s = s with { Fortune = others[dice.Next(others.Length)] };
        return (With(preferences, s), s.Fortune);
    }

    /// <summary>The fortune that still holds, and for how many milliseconds.</summary>
    public static (int Fortune, int Left)? FortuneOf(LuaTable? preferences, DateTimeOffset now) =>
        Of(preferences) is { Fortune: > 0 } s && s.Until - Ms(now) is > 1000 and <= Day and var left ? (s.Fortune, (int)left) : null;

    /// <summary>The gift of a day, once.</summary>
    public static (LuaTable Next, int Item, int Count)? Claim(LuaTable? preferences, long day, DateTimeOffset now)
    {
        var s = Of(preferences);
        if (!Runs(s, now) || day < 1 || day > s.Count || !Gifts.TryGetValue((int)day, out var gift) || s.Taken[day] is not null) return null;
        return (With(preferences, s with { Taken = PlayerPreferences.With(s.Taken, day, 1L) }), gift.Item, gift.Count);
    }

    /// <summary>The list of gifts, for the function SetSignRewardTables of the window.</summary>
    public static LuaTable List() => new(new LuaTable().Set("ID", 1L).Set("szName", "Gifts").Set("szTitle", $"Sign in on {Days} days").Set("szSignHelps", $"The {string.Join(", ", Gifts.Keys.SkipLast(1))} and {Gifts.Keys.Last()}. sign-in within {Days} days have a gift. A new round begins {Days} days after the first one.")
        .Set("tSignRewards", new LuaTable([.. Enumerable.Range(1, Days).Select(d => (object?)(Gifts.TryGetValue(d, out var g) ? new LuaTable().Set("tid", (long)g.Item).Set("count", (long)g.Count) : new LuaTable().Set("tid", 0L).Set("count", 0L)))])));

    /// <summary>What the client keeps about it, by the paths of its values (see <see cref="Agenda"/>). The event makes an open window look again.</summary>
    public static object?[] Values(long pid, LuaTable? preferences, DateTimeOffset now)
    {
        var s = Of(preferences);
        bool runs = Runs(s, now);
        const string List = "\0\0ActivityRun." + GiftList;
        // What is not there has to be false: a value of nothing does not arrive.
        var t = new LuaTable().Set("\0\0SignDaily.bTodaySign", s.Last == DayOf(now)).Set("\0\0SignDaily.FirstSignTime", runs ? s.First : false).Set($"{List}.Start", true).Set($"{List}.State", runs ? (long)s.Count : 0L)
            .Set("\0\0Almanac.good1.dwBuffTID", FortuneOf(preferences, now)?.Fortune is { } f ? (long)f : null);
        foreach (int day in Gifts.Keys) t.Set($"{List}.GetReward.{day}", runs && s.Taken[(long)day] is not null);
        return [Agenda.Values, pid, t, null, new LuaTable().Set("AR_SignUpdate|\0\0SignDaily.Changed", true)];
    }
}
