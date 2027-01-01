using System.Text.Json;

namespace CloudriseReborn;

/// <summary>
/// The events of the open world (侠义事件, modules/areaquest): whoever comes to the place takes part, all count together, and everybody who did something gets the reward. The client knows
/// name, text, map and condition of each. What to do, where, how long and for what was sent by the original server and is estimated here, see docs/03-Systems/Heroic-Events.md.
/// What happens in the game is in Game.Events.cs.
/// </summary>
static class HeroicEvents
{
    /// <summary>How an event is played. The client has an icon for each of these numbers.</summary>
    public const int Hunt = 1, Elite = 2, Chief = 3, Gather = 4;
    /// <summary>How far an event reaches from its middle, how much higher or lower one may be, and how many of its figures stand there at once.</summary>
    public const double Reach = 2500, Height = 1500;
    public const int Most = 8;

    /// <summary>So many of these, any of them.</summary>
    public sealed record Goal(int Num, int[] Tids);
    /// <summary>Kind is the rank for the loot lists, as with other enemies.</summary>
    public sealed record Figure(int Kind, Dictionary<string, JsonElement> Template);
    /// <summary>Pre: the quests it needs, all of them or any.</summary>
    public sealed record Event(int Id, int Map, string Name, string Description, int[] Pre, bool Any, int Kind, int Level, float[] Place, float[][] Spots, Goal[] Goals)
    {
        public string Target => Kind == Gather ? "TargetGear" : "TargetMonster";
    }
    public sealed record File(Event[] Events, SortedDictionary<int, Figure> Figures);

    static readonly Lazy<File> Data = new(() => Content.Load<File>("events.json"));
    public static IReadOnlyList<Event> All => Data.Value.Events;
    static readonly Lazy<Dictionary<int, Event>> Known = new(() => All.ToDictionary(e => e.Id));
    public static Event? Of(int id) => Known.Value.GetValueOrDefault(id);
    static readonly Lazy<ILookup<int, Event>> ByMap = new(() => All.ToLookup(e => e.Map));
    public static IEnumerable<Event> On(int map) => ByMap.Value[map];
    /// <summary>What can be clicked for the events of a map, the client has to know these before (message 73).</summary>
    public static IEnumerable<int> ThingsOn(int map) => On(map).Where(e => e.Kind == Gather).SelectMany(e => e.Goals).SelectMany(g => g.Tids).Distinct();

    // Apart from everybody else, a new number for each figure
    const long FirstUid = 9_200_000, LastUid = 9_899_999;
    static long _last = FirstUid - 1;
    public static bool IsFigure(long uid) => uid is >= FirstUid and <= LastUid;

    public static Quests.Npc Appear(Event e, int goal, float[] at)
    {
        var tids = e.Goals[goal].Tids;
        int tid = tids[Random.Shared.Next(tids.Length)];
        long uid = FirstUid + (Interlocked.Increment(ref _last) - FirstUid) % (LastUid - FirstUid + 1);
        var figure = Data.Value.Figures[tid];
        int rank = goal == 0 ? e.Kind switch { Elite => 1, Chief => 2, _ => 0 } : 0;
        return new(tid, uid, at[0], at[1], at[2], Random.Shared.Next(360), figure.Template, e.Level, "event")
        {
            Event = true, Rank = rank, Kind = figure.Kind, Size = e.Kind == Gather ? 1 : Config.Now.Enemies.HealthOf(rank) * Config.Now.Events.Health,
        };
    }

    /// <summary>Whether a place belongs to it, also so far outside of the circle.</summary>
    public static bool Covers(Event e, Place at, double more = 0) => at.Copy is null && at.Map == e.Map && Math.Abs(at.Z - e.Place[2]) < Height
        && Math.Pow(at.X - e.Place[0], 2) + Math.Pow(at.Y - e.Place[1], 2) <= (Reach + more) * (Reach + more);

    /// <summary>Whether the client would let this character take part: the condition of the client.</summary>
    public static bool IsOpen(Event e, Quests.State s) => e.Pre.Length == 0 || (e.Any ? e.Pre.Any(s.Done.Contains) : e.Pre.All(s.Done.Contains));
    /// <summary>Our own rule: far too weak characters do not hear of it.</summary>
    public static bool IsFor(Event e, int level) => level >= e.Level - Config.Now.Events.LevelsBelow;

    // ---- what it gives. All of this is our own estimate, except that the events of map 2526 give half as much experience again, which the notes of July 2021 say ----

    const int Plateau = 2526;
    public static long ExperienceOf(Event e, int level) => (long)(Levels.OfQuest(e.Level, level) * Config.Now.Events.Experience * (e.Map == Plateau ? 1.5 : 1));
    public static long MoneyOf(Event e) => Config.Now.Money((long)(20 * e.Level * Config.Now.Events.Money));
    public const int Token = 33554490;
    public static int TokensOf(Event e) => e.Kind is Elite or Chief ? Config.Now.Events.Tokens * 2 : Config.Now.Events.Tokens;

    // ---- as the client wants it ----

    public const int Open = 1, Active = 2, Locked = 5;
    const int LastId = 640; // the client has 636 of them

    static LuaTable Point(float[] at) => new LuaTable().Set("fX", (double)at[0]).Set("fY", (double)at[1]);
    static LuaTable Circle(Event e) => new(new LuaTable(Point(e.Place)).Set("radius", Reach));

    public static LuaTable Progress(Event e, int[] done) => new LuaTable().Set(e.Target, new LuaTable([.. done.Select(n => (object?)(long)n)]));

    public static LuaTable Template(Event e)
    {
        var t = new LuaTable()
            .Set("SceneID", e.Map << 4).Set("Name", new LText(e.Name)).Set("Description", new LText(e.Description)).Set("Lv", e.Level).Set("Shape", Circle(e))
            .Set("MapIconPosition", Point(e.Place)).Set("GameplayType", e.Kind).Set("Area", 0).Set("ExtraTips", "");
        foreach (var (i, g) in e.Goals.Index())
            t.Set(e.Target + (i + 1), new LuaTable().Set("Num", g.Num).Set("IDs", new LuaTable([.. g.Tids.Select(x => (object?)(long)x)]))
                .Set("Description", new LText(Data.Value.Figures[g.Tids[0]].Template["prop_base_name"].GetString() ?? "")).Set("Hint", "0"));
        return t;
    }

    static LuaTable Reward(Event e, int level) => new LuaTable().Set("Money", MoneyOf(e)).Set("Exp", ExperienceOf(e, level)).Set("ExpPVP", 0)
        .Set("ItemIDs1", Token).Set("ItemNum1", TokensOf(e)).Set("ItemBind1", 1);

    public static LuaTable Record(Event e, int status, long ends, int[] done, int level) => new LuaTable().Set("ID", e.Id).Set("status", status).Set("endtime", ends)
        .Set("blacklist_npc", new LuaTable()).Set("templ", Template(e)).Set("progress", Progress(e, done)).Set("reward", Reward(e, level))
        .Set("limit", new LuaTable().Set("LimitPreMainIDs", new LuaTable([.. e.Pre.Select(q => (object?)(long)q)])).Set("LimitPreMainOp", e.Any ? 1 : 0));

    /// <summary>Those the character has finished before, one bit each. The client shows the others as unknown until the player is there.</summary>
    public static LuaTable Finished(Func<int, bool> done)
    {
        var words = new long[LastId / 64 + 1];
        foreach (var e in All) if (done(e.Id)) words[(e.Id - 1) / 64] |= 1L << (e.Id - 1) % 64;
        return new([.. words.Select(w => (object?)w)]);
    }

    /// <summary>Where to go: the circle, and everything that is left.</summary>
    public static LuaTable Trace(Event e, IEnumerable<(long Uid, int Tid, double X, double Y, double Z)> left) => new LuaTable()
        .Set("points", new LuaTable([.. left.Take(20).Select(p => (object?)new LuaTable().Set("fX", p.X).Set("fY", p.Y).Set("fZ", p.Z).Set("uid", p.Uid).Set("tid", p.Tid))]))
        .Set("regions", Circle(e));
}
