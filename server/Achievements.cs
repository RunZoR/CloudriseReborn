namespace CloudriseReborn;

/// <summary>
/// Achievements (modules/achieve and addons/Collection/Achievement). The client has their table and asks the server only how far somebody is and since when he has one. What they wait for is in Content.Achievements.cs. Many
/// had a script of their own on the original server ("without being hit once"), those stay open.
/// </summary>
static class Achievements
{
    public const string FileName = "achievements.json", Key = "achievements";
    /// <summary>What the client hears: number, how far and since when, as a whole or only what has changed. And properties: the points, those of the collections, and whether the page is there.</summary>
    public const int Told = 339, Points = 439, OtherPoints = 440, Open = 1061;
    /// <summary>A part of others: how many levels somebody has gained since the first one.</summary>
    public const int LevelsGained = 200;
    const double Near = 3000; // from the middle of a named part of a map

    // Whatever can count has a name: who does something calls it, and all achievements that wait for it move on.
    public static string Quest(int id) => "quest " + id;
    public static string Enemy(int tid) => "enemy " + tid;
    public static string Place(int map) => "place " + map;
    public static string Dungeon(int map, int mode) => $"dungeon {map} {mode}";
    /// <summary>In the export: the difficulty by its name, and the dungeon and the boss as the sentence calls them.</summary>
    public static string Fight(int difficulty, string dungeon, string boss) => $"fight {difficulty} {dungeon} {boss}";
    public static string Boss(int map, int mode, int tid) => $"boss {map} {mode} {tid}";
    public static string Made(int recipe) => "made " + recipe;
    public static string Gathered(string name) => "gathered " + name;
    public static string Harvest(string name) => "harvest " + name;
    public static string Home(int level) => "home " + level;
    public static string Strengthened(int level) => "strengthened " + level;
    public static string Bounty(int kind) => "bounty " + kind;
    public const string Level = "level", Mounts = "mounts", WorldChannel = "world", Friend = "friend", Fortune = "fortune", Gathering = "gathered", Making = "made", Cooked = "cooked", Dishes = "dishes",
        Recipes = "recipes", Enchanted = "enchanted", DuelWon = "duel", Bounties = "bounties";

    /// <summary>Hidden parts that only count, told apart by their name in the table alone ("number of duels won").</summary>
    public static readonly Dictionary<int, string> Counters = new()
    {
        [LevelsGained] = Level, [662] = Gathering, [1080] = Making, [792] = Cooked, [791] = Dishes, [1089] = Recipes, [679] = Enchanted, [10024] = DuelWon,
        [1600] = Bounty(0), [1601] = Bounty(1), [1602] = Bounty(2), [306] = Bounties,
    };

    /// <param name="Keys">What counts for it, any of these. Empty: only its parts, or something nobody measures.</param>
    /// <param name="Total">How often, or how much.</param>
    /// <param name="Classes">One bit for each class that can have it.</param>
    /// <param name="Parts">Other achievements. Whole: so many of them have to be done, otherwise what they have counted is added up.</param>
    /// <param name="Gifts">Things and how many.</param>
    /// <param name="Spot">Not the whole map, only around here.</param>
    /// <param name="Shown">The client lists it. All others are parts.</param>
    /// <param name="Room">The same for a cave without a known middle: left, top, width and height of its picture. Top is the largest y.</param>
    public sealed record Deed(string[] Keys, int Total, int Points, int Classes, int[] Parts, bool Whole, int Title, int[][] Gifts, float[]? Spot, bool Shown, float[]? Room = null)
    {
        /// <summary>Whether somebody there is in the named part of the map. Without one all of the map counts.</summary>
        public bool IsAt(double x, double y) => Spot is { } at ? Math.Pow(at[0] - x, 2) + Math.Pow(at[1] - y, 2) < Near * Near
            : Room is not [var left, var top, var width, var height] || x >= left && x <= left + width && y <= top && y >= top - height;
        /// <summary>Whether the server knows ground there.</summary>
        public bool HasGround(int map) => Spot is { } at ? Floor.HasNear(map, at[0], at[1], Near) : Room is not [var left, var top, var width, var height] || Floor.HasWithin(map, left, top - height, left + width, top);

        public bool IsFor(int vocation) => (Classes >> vocation & 1) != 0;
    }

    public static SortedDictionary<int, Deed> All => Book.All;

    /// <summary>
    /// Read when somebody asks for an achievement for the first time. The export needs the names of what counts before it has written this file: read together with them, a new installation
    /// had no achievements at all, and the server stopped at the first login.
    /// </summary>
    static class Book
    {
        public static readonly SortedDictionary<int, Deed> All = Content.Load<SortedDictionary<int, Deed>>(FileName);
        public static readonly Dictionary<string, int[]> Waiting = All.SelectMany(d => d.Value.Keys.SelectMany(Resolved).Select(k => (Key: k, Id: d.Key))).Distinct().GroupBy(x => x.Key).ToDictionary(g => g.Key, g => g.Select(x => x.Id).ToArray());
        public static readonly Dictionary<int, int[]> Wholes = All.SelectMany(d => d.Value.Parts.Select(p => (Part: p, d.Key))).GroupBy(x => x.Part).ToDictionary(g => g.Key, g => g.Select(x => x.Key).Distinct().ToArray());
    }

    /// <summary>The bosses of a sentence, as the dungeons of the server know them.</summary>
    public static IEnumerable<string> Resolved(string key)
    {
        if (!key.StartsWith("fight ", StringComparison.Ordinal)) return [key];
        var words = key.Split(' ', 4);
        int difficulty = int.Parse(words[1]);
        string[] who = words[3].Split('与', '和');
        static string Plain(string s) => s.StartsWith("L(\"", StringComparison.Ordinal) && s.EndsWith("\")", StringComparison.Ordinal) ? s[3..^2] : s;
        static bool Same(string a, string b) => a.Length > 0 && b.Length > 0 && (a.Contains(b, StringComparison.Ordinal) || b.Contains(a, StringComparison.Ordinal));
        return from d in Dungeons.All
               where Same(Plain(d.Value.Name), words[2])
               from mode in d.Value.Modes
               where mode.Value.Name == difficulty
               from stop in Dungeons.StopsOf(d.Key, mode.Key).Concat(d.Value.Finale(mode.Key) is { } secret ? [secret] : [])
               from boss in stop.Bosses
               where who.Any(w => Same(Agenda.NameOf(boss), w))
               select Boss(d.Key, mode.Key, boss.Tid);
    }

    /// <summary>Which achievements wait for this. For tests and for asking whether a call is worth it.</summary>
    public static IReadOnlyList<int> For(string key) => Book.Waiting.GetValueOrDefault(key) ?? [];

    // ---- whether it can be earned here ----

    /// <summary>
    /// Whether this class can get this one on this server, as far as the data tells: something here has to count for it, often enough. What no check below knows about does not count,
    /// so whoever asks for an achievement never waits for one that cannot come. quest: whether a quest can be handed in by somebody who does not have this achievement yet.
    /// </summary>
    public static bool CanEarn(int id, int vocation, Func<int, bool> quest) => All.TryGetValue(id, out var d) && Most(id, vocation, quest) >= d.Total;

    /// <summary>How far this one can get.</summary>
    static long Most(int id, int vocation, Func<int, bool> quest)
    {
        if (!All.TryGetValue(id, out var d) || !d.IsFor(vocation)) return 0;
        long own = d.Keys.SelectMany(Resolved).Select(k => MostOf(k, d, vocation, quest)).DefaultIfEmpty().Max();
        long parts = d.Whole ? d.Parts.Count(p => CanEarn(p, vocation, quest))
            : d.Parts.Aggregate(0L, (sum, p) => Most(p, vocation, quest) is var more && more > long.MaxValue - sum ? long.MaxValue : sum + more);
        return Math.Max(own, parts);
    }

    /// <summary>How far one of its keys can bring it: 0 if nothing here calls it, without end for what is counted again and again.</summary>
    static long MostOf(string key, Deed d, int vocation, Func<int, bool> quest)
    {
        var words = key.Split(' ');
        int Number(int i) => int.Parse(words[i]);
        static long Once(bool can) => can ? 1 : 0;
        static long Ever(bool can) => can ? long.MaxValue : 0;
        static bool Enterable(int map) => Travel.Maps.TryGetValue(map, out var m) && m.Station != 0 || Dungeons.All.TryGetValue(map, out var dungeon) && dungeon.Door is not null;
        static bool Fought(int map, int mode) => Enterable(map) && Dungeons.All.TryGetValue(map, out var dungeon) && dungeon.Modes.TryGetValue(mode, out var m) && m.Level <= Levels.Last;
        return words[0] switch
        {
            Level => Levels.Last - Levels.First,
            // Two players are enough for these, and the calendar brings its lucky day by chance
            WorldChannel or Friend or Fortune => 1,
            DuelWon => long.MaxValue,
            Bounties => Ever(WorldBosses.Bounties.Any(b => b.Kind < 2 && Enterable(b.Map))),
            "bounty" => Ever(WorldBosses.Bounties.Any(b => b.Kind == Number(1) && Enterable(b.Map))),
            "quest" => Once(Quests.All.TryGetValue(Number(1), out var q) && (q.Vocations & 1 << vocation) != 0 && quest(Number(1))),
            "enemy" => Ever(Quests.Enemies.Any(m => Enterable(m.Key) && m.Value.Any(n => n.Tid == Number(1)))),
            // A named part of a map needs ground to stand on around its middle
            "place" => Once(Enterable(Number(1)) && d.HasGround(Number(1))),
            "dungeon" or "boss" => Once(Fought(Number(1), Number(2))),
            _ => 0,
        };
    }

    /// <summary>What has moved, and what of it is done now.</summary>
    public sealed record News(SortedSet<int> Moved, List<int> Done);

    /// <summary>How far a character is. Only what has begun is kept.</summary>
    public sealed class State(int vocation)
    {
        readonly SortedDictionary<int, long> _now = [];
        readonly SortedDictionary<int, long> _since = [];

        public long NowOf(int id) => _now.GetValueOrDefault(id);
        public bool Has(int id) => _since.ContainsKey(id);
        public long Points => _since.Keys.Sum(id => All.GetValueOrDefault(id)?.Points ?? 0);

        /// <summary>Something has happened so many times.</summary>
        public News? Count(string key, long times = 1) => Move(key, (now, _) => now + times);
        /// <summary>Something stands at this now. It never goes back.</summary>
        public News? Reach(string key, long value) => Move(key, (now, _) => Math.Max(now, value));
        /// <summary>Somebody walks about: named parts of the map he has come to.</summary>
        public News? Walk(int map, double x, double y) => Move(Place(map), (now, d) => d.IsAt(x, y) ? Math.Max(now, 1) : now);

        News? Move(string key, Func<long, Deed, long> next)
        {
            News? news = null;
            foreach (int id in For(key))
                if (All.TryGetValue(id, out var d) && d.IsFor(vocation) && !(Has(id) && d.Total == 1) && NowOf(id) is var before && next(before, d) is var after && after != before)
                    Set(id, d, after, news ??= new([], []));
            return news;
        }

        void Set(int id, Deed d, long value, News news)
        {
            // A part can go on counting for something larger after it is done itself
            _now[id] = Book.Wholes.ContainsKey(id) ? value : Math.Min(value, d.Total);
            news.Moved.Add(id);
            if (value >= d.Total && _since.TryAdd(id, DateTimeOffset.UtcNow.ToUnixTimeMilliseconds())) news.Done.Add(id);
            foreach (int whole in Book.Wholes.GetValueOrDefault(id) ?? [])
                if (All.TryGetValue(whole, out var w) && w.IsFor(vocation) && !Has(whole))
                {
                    long sum = w.Whole ? w.Parts.Count(Has) : w.Parts.Sum(NowOf);
                    if (sum != NowOf(whole)) Set(whole, w, sum, news);
                }
        }

        /// <summary>For the client: everything, or only these.</summary>
        public LuaTable Table(IEnumerable<int>? some = null)
        {
            var t = new LuaTable();
            foreach (int id in some ?? _now.Keys)
            {
                var one = new LuaTable().Set("now", NowOf(id));
                if (_since.TryGetValue(id, out long since)) one.Set("time", since);
                t.Set((long)id, one);
            }
            return t;
        }

        public static State From(LuaTable? preferences, int vocation)
        {
            var s = new State(vocation);
            foreach (var x in (preferences?[Key] as LuaTable)?.Array ?? [])
                if (x is LuaTable { Array: [long id, long now, ..] } one && All.ContainsKey((int)id))
                {
                    s._now[(int)id] = now;
                    if (one.Array.ElementAtOrDefault(2) is long since) s._since[(int)id] = since;
                }
            return s;
        }

        public LuaTable Save() => new([.. _now.Select(n => (object?)(_since.TryGetValue(n.Key, out long since) ? new LuaTable((long)n.Key, n.Value, since) : new LuaTable((long)n.Key, n.Value)))]);
    }
}
