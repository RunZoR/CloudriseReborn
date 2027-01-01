namespace CloudriseReborn;

/// <summary>
/// Daily and weekly activities: a quest that comes back with every reset. The window, levels, resets and rewards come from the client, which activity
/// has which quest at a time was decided by the original server. What counts is in Game.Activities.cs.
/// </summary>
static class Activities
{
    public sealed record Gift(int Item, int Count);
    /// <summary>An enemy to defeat.</summary>
    public sealed record Goal(int Map, int Tid);
    /// <summary>One without goals of its own gets them from the kind of its activity.</summary>
    public sealed record Quest(int Id, string Name, string Description, int Level, Goal[] Goals);
    /// <summary>Scheme is the number the client asks for. Refresh: 1 daily, 2 from Thursday, 3 from Sunday, 4 from both.</summary>
    public sealed record Activity(int Scheme, string Key, string Kind, int Min, int Max, int Refresh, long Money, Gift[] Gifts, Quest[] Quests)
    {
        public bool IsFor(int level) => level >= Min && level <= Max;
        public long Period(DateTime now) => Refresh == 4 ? Spirits.HalfWeek(now) : Loot.Period(Refresh, now);
    }

    /// <summary>What a character has of an activity. Choice is the quest or the dungeon it got, Bits what is done of it, see <see cref="Paid"/>.</summary>
    public readonly record struct State(long Period, int Choice, int Bits)
    {
        /// <summary>What is done of it in this period, nothing if it is from an older one.</summary>
        public int In(long period) => Period == period ? Bits : 0;
    }

    public const string Dungeon = "dungeon", Spirit = "spirit", Bounty = "bounty", Biography = "biography", Event = "event";
    /// <summary>One the server does not have yet, such as the arenas. The window only tells what it is about and promises no reward.</summary>
    public const string Described = "described";
    public const string Random = "random"; // not one of them: a dungeon of the search that leads into one of several
    /// <summary>The client leaves a quest that repeats in this way out of its list of quests and out of the lines beside the map. It only shows in the window for practice.</summary>
    const int OnlyInWindow = 2;
    public const int Paid = 8;          // the bit for a reward that was taken, below it are up to three goals or a number
    public const int Choices = 60;      // no more fit into the saved number
    public const int SpiritsWanted = 3, EventsWanted = 3; // our own estimate

    static readonly Activity[] Listed = [.. Content.Load<Activity[]>("activities.json").Where(a => a.Quests.Length is > 0 and <= Choices)];
    public static readonly Activity[] All = [.. Listed.Where(a => a.Kind != Described)];
    /// <summary>Those the window has a text for and nothing else.</summary>
    public static readonly Activity[] OnlyDescribed = [.. Listed.Where(a => a.Kind == Described)];
    static readonly HashSet<int> Numbers = [.. All.SelectMany(a => a.Quests).Select(q => q.Id)];
    public static bool Knows(long quest) => quest is > 0 and < int.MaxValue && Numbers.Contains((int)quest);

    // The text of each quest names its dungeons: two for grown characters, three for those on their journey. Both of the first need the highest level,
    // so those who have not reached it get one of the other small ones instead. That is our own rule.
    static readonly int[] Small = [1042, 1049, 1012, 1022, 1040, 1041, 2525, 1028, 1002, 1001];
    const int Highest = 2, Journey = 7;

    static int NeedOf(int map) => CloudriseReborn.Dungeons.All.TryGetValue(map, out var d) ? d.Modes.Values.Min(m => m.Level) : int.MaxValue;

    /// <summary>The activity with the same quest for other levels, null for most.</summary>
    public static Activity? TwinOf(Activity a) => a.Kind == Bounty ? null : All.FirstOrDefault(o => o != a && o.Quests[0].Id == a.Quests[0].Id);

    /// <summary>Which quest or dungeon a character of this level gets in this period. All of the same level get the same, so that they can go together.</summary>
    public static int Choose(Activity a, long period, int level)
    {
        int[] open;
        if (a.Kind == Dungeon)
        {
            var (from, to) = a.Max < Levels.Last ? (Journey, Small.Length) : NeedOf(Small[0]) <= level ? (0, Highest) : (Highest, Journey);
            open = [.. Enumerable.Range(from, to - from).Where(i => NeedOf(Small[i]) <= level)];
            if (open.Length == 0) return Enumerable.Range(from, to - from).MinBy(i => NeedOf(Small[i]));
        }
        else
        {
            int[] needs = [.. a.Quests.Select(q => q.Goals.Select(g => WorldBosses.BountyOf(g.Map, g.Tid)?.Level ?? 0).DefaultIfEmpty(0).Max())];
            open = [.. needs.Index().Where(n => n.Item <= Math.Max(level, needs.Min())).Select(n => n.Index)];
        }
        long turn = a.Refresh switch { 1 => period, 4 => period * 2 / 7, _ => period / 7 };
        return open[(int)(turn % open.Length)];
    }

    public static Quest QuestOf(Activity a, State s) => a.Quests[a.Kind == Dungeon ? 0 : Math.Min(s.Choice, a.Quests.Length - 1)];
    public static int MapOf(State s) => Small[Math.Min(s.Choice, Small.Length - 1)];

    /// <summary>The value of <see cref="State.Bits"/> with everything done.</summary>
    public static int Full(Activity a, State s) => a.Kind switch { Spirit => SpiritsWanted, Event => EventsWanted, Bounty => (1 << QuestOf(a, s).Goals.Length) - 1, _ => 1 };
    public static bool IsReady(Activity a, State s) => s.Bits == Full(a, s);
    public static bool IsPaid(State s) => (s.Bits & Paid) != 0;

    static int StatusOf(Activity a, State s) => IsPaid(s) ? 5 : IsReady(a, s) ? Quests.Ready : Quests.Accepted;
    static string GoalKind(Activity a) => a.Kind == Bounty ? "TargetMonster" : "TargetCustom";

    static LuaTable Progress(Activity a, State s) => new LuaTable().Set(GoalKind(a), a.Kind == Bounty
        ? new LuaTable([.. QuestOf(a, s).Goals.Select((_, i) => (object?)(s.Bits >> i & 1))]) : new LuaTable((long)(s.Bits & ~Paid)));

    /// <summary>The quest as the client wants it, without its progress.</summary>
    public static LuaTable Template(Activity a, State s, long money)
    {
        var q = QuestOf(a, s);
        int map = a.Kind == Dungeon ? CloudriseReborn.Dungeons.All.GetValueOrDefault(MapOf(s))?.Door?.Map ?? 0 : q.Goals.FirstOrDefault()?.Map ?? 0;
        var t = new LuaTable()
            .Set("Name", new LText(q.Name)).Set("Description", new LText(q.Description)).Set("Summary", "").Set("FinishTraceHint", "")
            .Set("Type", 1).Set("IconType", 1).Set("Lv", Math.Max(q.Level, Levels.First)).Set("LimitLvMin", Math.Max(q.Level, 1)).Set("LimitCamp", 0)
            .Set("SubmitID", 0).Set("SceneID", map << 4).Set("SubmitSceneID", 0).Set("AutoAcceptID", 0)
            .Set("AutoSubmit", 1).Set("Repeat", OnlyInWindow).Set("NpcDifficulty", 0xFFFF).Set("CanGiveup", 0)
            .Set("LimitQuestIDs", new LuaTable()).Set("LimitPreMainIDs", new LuaTable())
            .Set("RewardMoney", money).Set("RewardCoin", 0).Set("RewardEnergy", 0).Set("RewardExp", 0).Set("RewardExpPVP", 0).Set("RewardGalaxy", 0).Set("RewardCoefficientID", 0);
        foreach (var (i, g) in Given(a).Index())
            t.Set("RewardFixedItemIDs" + (i + 1), g.Item).Set("RewardFixedItemNum" + (i + 1), g.Count).Set("RewardFixedItemBind" + (i + 1), 1);
        LuaTable Line(string text, int max, int scene) => new LuaTable().Set("Num", max).Set("Max", max).Set("Description", new LText(text)).Set("Hint", "0").Set("TraceScene", scene << 4);
        if (a.Kind == Bounty)
            foreach (var (i, g) in q.Goals.Index())
                t.Set(GoalKind(a) + (i + 1), Line($"L(\"{WorldBosses.BountyOf(g.Map, g.Tid)?.Name}\")", 1, g.Map).Set("IDs", new LuaTable((long)g.Tid)));
        else if (a.Kind != Described) t.Set(GoalKind(a) + 1, Line(a.Kind == Dungeon ? CloudriseReborn.Dungeons.All[MapOf(s)].Name : q.Name, Full(a, s), map));
        return t;
    }

    public static LuaTable Record(Activity a, State s, long money) => Change(a, s).Set("blacklist_npc", new LuaTable()).Set("templ", Template(a, s, money));
    public static LuaTable Change(Activity a, State s) => new LuaTable().Set("ID", QuestOf(a, s).Id).Set("status", StatusOf(a, s)).Set("progress", Progress(a, s));

    /// <summary>The rewards that have a use here. The client also names fragments of a system the server does not have.</summary>
    public static IEnumerable<Gift> Given(Activity a) => a.Gifts.Where(g => g.Item >> 24 == 2);
}
