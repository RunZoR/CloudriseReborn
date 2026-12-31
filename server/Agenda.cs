namespace CloudriseReborn;

/// <summary>
/// The window with the bosses of the week and the goals of the season (addons/PracticeRouteNew). Its icon beside the small map belongs to the server, and so does what happens on a click.
/// The lines come from the client's own tables. The server says who is beaten (property 458, one bit for each line of a dungeon) and how far somebody is with a goal.
/// The tasks of the day in the same window are quests of their own, those are not here yet.
/// </summary>
static class Agenda
{
    /// <summary>Client: an icon beside the small map has been clicked. Server: values the client keeps of a player, and which bosses he has beaten in this week.</summary>
    public const int Icon = 118, Values = 744, Beaten = 458;
    public const string Window = "PracticeRouteNew", Icons = "ActivityIcons", Script = "scripts/common/shedule/activity_recommend.lua";
    /// <summary>The quests of the day by the number of their pool. The client works out the rest of the list of activities from its own tables, but shows none before it has this. No export has these quests yet, so the lists it reads without asking are empty.</summary>
    public static LuaTable QuestsOfTheDay() => new LuaTable().Set(187L, new LuaTable()).Set(254L, new LuaTable()).Set(263L, new LuaTable()).Set(274L, new LuaTable()).Set(446L, new LuaTable()).Set(453L, new LuaTable());
    const string Key = "agenda", Changed = "Activity_update"; // among the settings of the character, and the word that makes the window look again

    /// <summary>A goal is reached when this line of a dungeon has been done once. Tier: 1 to 3, each has a prize of its own.</summary>
    public sealed record Goal(int Map, int Mode, int Line, int Tier, int Score, int[][] Gifts);
    /// <summary>What a class gets for enough goals of a tier: how many points it takes, and the things, each with how many.</summary>
    public sealed record Prize(int Score, int[][] Gifts);
    /// <param name="Lines">By map and difficulty: what there is to do, in the order of the client. The names of the bosses are in it.</param>
    /// <param name="Guides">The lessons of the window. They unlocked it in the original, here everybody has them behind him.</param>
    /// <param name="Prizes">By class.</param>
    public sealed record File(SortedDictionary<int, SortedDictionary<int, string[]>> Lines, SortedDictionary<int, Goal> Goals, int[] Guides, SortedDictionary<int, Prize[]> Prizes);

    static readonly Lazy<File> _all = new(() => Content.Bytes("agenda.json") is null ? new([], [], [], []) : Content.Load<File>("agenda.json"));
    public static File All => _all.Value;

    /// <summary>
    /// The line of a fight, from 1, or 0 if it has none. Most lines name the boss. Some only tell a story ("into the king's court"), those stand where the fight comes in the dungeon.
    /// The secret encounter has the last one.
    /// </summary>
    public static int LineOf(int map, int mode, Dungeons.Stop stop)
    {
        if (All.Lines.GetValueOrDefault(map)?.GetValueOrDefault(mode) is not { } lines) return 0;
        var secret = Dungeons.All[map].Finale(mode);
        if (stop == secret) return lines.Length;
        var open = lines.AsSpan(0, lines.Length - (secret is null ? 0 : 1)).ToArray();
        int Named(Dungeons.Stop s) => s.Bosses.Select(NameOf).Where(n => n.Length > 0).Select(n => Array.FindIndex(open, l => l.Contains(n, StringComparison.Ordinal)) + 1).FirstOrDefault(l => l > 0);
        if (Named(stop) is > 0 and var named) return named;
        var stops = Dungeons.StopsOf(map, mode);
        int place = Array.IndexOf(stops, stop) + 1;
        return place > 0 && place <= open.Length && !stops.Any(s => Named(s) == place) ? place : 0;
    }

    /// <summary>The line that no fight has: all the ordinary enemies.</summary>
    public static int RestOf(int map, int mode)
    {
        if (All.Lines.GetValueOrDefault(map)?.GetValueOrDefault(mode) is not { } lines) return 0;
        var fights = Dungeons.StopsOf(map, mode).Concat(Dungeons.All[map].Finale(mode) is { } secret ? [secret] : []).Select(s => LineOf(map, mode, s)).ToHashSet();
        return Enumerable.Range(1, lines.Length).Where(l => lines[l - 1].Length > 0 && !fights.Contains(l)).ToArray() is [var rest] ? rest : 0;
    }

    /// <summary>A boss as the lines name him: without the notation of the client.</summary>
    public static string NameOf(Dungeons.Boss boss)
    {
        string text = boss.Template.GetValueOrDefault("prop_base_name") is { ValueKind: System.Text.Json.JsonValueKind.String } name ? name.GetString()! : Combat.Create(boss.Tid, new(0, 0, 0, 0, 0))?.Text("prop_base_name") ?? "";
        return text.StartsWith("L(\"", StringComparison.Ordinal) && text.EndsWith("\")", StringComparison.Ordinal) ? text[3..^2] : text;
    }

    /// <summary>For property 458: by difficulty and map, a bit for each line done in this week.</summary>
    public static LuaTable Marks(IEnumerable<(int Map, int Mode, int Line)> done)
    {
        var t = new LuaTable();
        foreach (var dungeon in done.GroupBy(d => (long)d.Mode << 32 | (uint)d.Map)) t.Set(dungeon.Key, dungeon.Aggregate(0L, (bits, d) => bits | 1L << d.Line - 1));
        return t;
    }

    const int Mark = -2_000_000_000; // with the number of a line: what somebody has done is kept beside the loot he has had, so that both end with the week
    static long PeriodOf(int map, int mode) => Dungeons.All.GetValueOrDefault(map)?.Modes.GetValueOrDefault(mode) is { } how ? Loot.Period(how.Refresh, DateTime.Now) : 0;

    /// <summary>What this character has done since the last reset, for property 458.</summary>
    public static LuaTable BeatenBy(Bag bag) => Marks(
        from map in All.Lines from mode in map.Value let period = PeriodOf(map.Key, mode.Key) where period > 0
        from line in Enumerable.Range(1, mode.Value.Length) where bag.Claimed(map.Key, mode.Key, Mark - line, period) select (map.Key, mode.Key, line));

    /// <summary>A line of a dungeon is done. False if it already was in this week.</summary>
    public static bool Done(Bag bag, int map, int mode, int line)
    {
        long period = PeriodOf(map, mode);
        if (line <= 0 || period <= 0 || bag.Claimed(map, mode, Mark - line, period)) return false;
        bag.Claim(map, mode, Mark - line, period);
        return true;
    }

    static LuaTable? Kept(LuaTable? preferences, string part) => (preferences?[Key] as LuaTable)?[part] as LuaTable;
    static LuaTable With(LuaTable? preferences, string part, long id, long value)
    {
        var mine = preferences?[Key] as LuaTable;
        return PlayerPreferences.With(preferences, Key, PlayerPreferences.With(mine, part, PlayerPreferences.With(mine?[part] as LuaTable, id, value)));
    }

    /// <summary>How far somebody is with a goal: 0 not yet, 1 reached, 2 he has its reward.</summary>
    public static long StateOf(LuaTable? preferences, int goal) => Kept(preferences, "goals")?[(long)goal] as long? ?? 0;
    public static bool HasPrize(LuaTable? preferences, int tier) => Kept(preferences, "prizes")?[(long)tier] is 1L;

    /// <summary>The goals this line of a dungeon reaches. Null if it reaches no new one.</summary>
    public static (LuaTable Next, int[] Goals)? Reached(LuaTable? preferences, int map, int mode, int line)
    {
        int[] news = [.. All.Goals.Where(g => g.Value.Map == map && g.Value.Mode == mode && g.Value.Line == line && StateOf(preferences, g.Key) == 0).Select(g => g.Key)];
        return news.Length == 0 ? null : (news.Aggregate(preferences ?? new(), (p, id) => With(p, "goals", id, 1)), news);
    }

    /// <summary>The reward of a goal, once.</summary>
    public static (LuaTable Next, int[][] Gifts)? Claim(LuaTable? preferences, int goal) =>
        All.Goals.GetValueOrDefault(goal) is { } g && StateOf(preferences, goal) == 1 ? (With(preferences, "goals", goal, 2), g.Gifts) : null;

    public static int Points(LuaTable? preferences, int tier) => All.Goals.Where(g => g.Value.Tier == tier && StateOf(preferences, g.Key) > 0).Sum(g => g.Value.Score);

    /// <summary>The prize of a tier for a class, once and with enough points.</summary>
    public static (LuaTable Next, int[][] Gifts)? ClaimPrize(LuaTable? preferences, int vocation, int tier) =>
        All.Prizes.GetValueOrDefault(vocation) is { } prizes && tier >= 1 && tier <= prizes.Length && !HasPrize(preferences, tier) && Points(preferences, tier) >= prizes[tier - 1].Score
            ? (With(preferences, "prizes", tier, 1), prizes[tier - 1].Gifts) : null;

    // The values are kept by their path. Two empty bytes in front say that it is written out (client/actor_manager, "customs zpath").
    static string Path(string name) => "\0\0" + Window + "." + name;

    /// <summary>Everything the window wants to know when it opens for the first time.</summary>
    public static LuaTable Whole(LuaTable? preferences)
    {
        var t = new LuaTable();
        foreach (int id in All.Guides.Union([7, 22])) t.Set(Path($"GuideActivity.{id}.Finish"), 1L).Set(Path($"GuideActivity.{id}.GetReward"), 1L);
        t.Set(Path("Guide.Progress"), (long)Math.Max(100, All.Guides.Length)).Set(Path("Extend.Catalog"), true);
        for (int part = 1; part <= 10; part++) t.Set(Path($"Guide.GetReward{part}"), 1L);
        foreach (int id in All.Goals.Keys) Add(t, preferences, id);
        for (int tier = 1; tier <= 3; tier++) if (HasPrize(preferences, tier)) t.Set(Path($"SeasonGoalReward.{tier}"), 1L);
        return t;
    }
    static void Add(LuaTable t, LuaTable? preferences, int goal)
    {
        long state = StateOf(preferences, goal);
        if (state > 0) t.Set(Path($"SeasonGoal.{goal}.nFinish"), 1L);
        if (state > 1) t.Set(Path($"SeasonGoal.{goal}.nGetReward"), 1L);
    }

    /// <summary>What has changed. The third value of the message names an event for a path, with it the window looks again if it is open.</summary>
    public static object?[] News(long pid, LuaTable? preferences, int[] goals, int tier = 0)
    {
        var t = new LuaTable();
        foreach (int id in goals) Add(t, preferences, id);
        if (tier > 0) t.Set(Path($"SeasonGoalReward.{tier}"), 1L);
        return [Values, pid, t, null, new LuaTable().Set($"{Changed}|{Path("Changed")}", true)];
    }
}
