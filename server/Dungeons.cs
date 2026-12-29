using System.Text.Json;

namespace CloudriseReborn;

/// <summary>
/// The dungeons: difficulties, levels, group sizes, entrances and places of the bosses, all from the client's tables (see <see cref="Content"/>).
/// Where one arrives, the portals from boss to boss and the places of the ordinary enemies are our own, the original's are not in the client.
/// </summary>
static class Dungeons
{
    /// <summary>Level as the client counts it, and the size of the group.</summary>
    public sealed record Mode(int Level, int Min, int Most)
    {
        /// <summary>Only some difficulties have a group search in the client.</summary>
        public Search? Search { get; init; }
    }
    /// <summary>The number the client knows the search by, how many players it brings together, and the milliseconds everybody has to accept.</summary>
    public sealed record Search(int Id, int Players, int Patience);
    /// <summary>A search together with what it is for.</summary>
    public sealed record Queue(int Id, int Map, int Difficulty, int Level, int Players, int Patience);
    public sealed record Stand(int Map, float[] Place, Dictionary<string, JsonElement> Template);
    /// <summary>After: it only comes when the others of its stop are defeated, because the client does not say where it stood.</summary>
    public sealed record Boss(int Tid, float[] Place, int[] Difficulties, Dictionary<string, JsonElement> Template, bool After = false);
    /// <summary>A reward chest and the difficulties for which the client lists loot in it.</summary>
    public sealed record Chest(int Tid, int[] Difficulties, Dictionary<string, JsonElement> Template)
    {
        /// <summary>The bosses whose loot lies in it, nobody for the one of the whole dungeon.</summary>
        public int[] Of { get; init; } = [];
    }
    /// <summary>One or more bosses who stand together, where one arrives, the portal that leads on and the spots for groups of ordinary enemies.</summary>
    public sealed record Stop(float[] Arrive, float[] Gate, Boss[] Bosses)
    {
        /// <summary>Where one comes in: the start of the dungeon, or where the portal of the bosses before leads.</summary>
        public float[] Enter { get; init; } = Arrive;
        /// <summary>Reached on foot from the bosses before, there is no portal.</summary>
        public bool OnFoot { get; init; }
        public float[][][] Packs { get; init; } = [];
        /// <summary>The chests of these bosses, where one of them stands, where that of the hidden ones, and where the one for the whole dungeon if these were the last bosses.</summary>
        public Chest[] Chests { get; init; } = [];
        public float[] ChestAt { get; init; } = [];
        public float[] HiddenAt { get; init; } = [];
        public float[] RewardAt { get; init; } = [];
        /// <summary>So many of the groups, the first ones, stand where the client has a patrol.</summary>
        public int Known { get; init; }
        /// <summary>How long the way to these bosses is. 0 if it is not known, then the groups stand around the arrival.</summary>
        public double Way { get; init; }
        /// <summary>The enemies on this way, if they are not the same everywhere in the dungeon.</summary>
        public Dictionary<string, JsonElement>[] Ordinary { get; init; } = [];

        /// <summary>The groups that stand there: so many for each 100 meters of the way, spread evenly.</summary>
        public IEnumerable<float[][]> Groups(int most)
        {
            if (most <= 0) return [];
            if (Way <= 0) return Packs.Take(most);
            int others = Packs.Length - Known, wanted = Math.Clamp((int)Math.Ceiling(most * Way / 10000) - Known, 0, others);
            return Packs.Take(Known).Concat(Enumerable.Range(0, wanted).Select(i => Packs[Known + (int)((i + 0.5) * others / wanted)]));
        }
    }
    public sealed record Dungeon(string Name, SortedDictionary<int, Mode> Modes, Stand? Door, float[] Exit, Stop[] Stops, Dictionary<string, JsonElement>[] Ordinary, bool Raid = false)
    {
        /// <summary>The chests for a cleared dungeon.</summary>
        public Chest[] Rewards { get; init; } = [];
    }
    public sealed record File(SortedDictionary<int, Dungeon> Dungeons, Dictionary<string, JsonElement> Gate, Dictionary<string, JsonElement> Exit);

    static readonly File Data = Content.Load<File>("dungeons.json") is var read ? read with { Dungeons = new(read.Dungeons.ToDictionary(d => d.Key, d => d.Value with { Stops = Joined(d.Value.Stops) })) } : null!;
    public static IReadOnlyDictionary<int, Dungeon> All => Data.Dungeons;

    const double SamePlace = 1500, SameFloor = 300;
    /// <summary>
    /// The book of the client gives some bosses a place of their own that is the place of the one before: Tongpi stands where Li Xiaotang falls. They fought both at once. Such a boss
    /// comes when the one before is defeated, like those without a place, and shares his stop with him.
    /// </summary>
    internal static Stop[] Joined(Stop[] stops)
    {
        var all = new List<Stop>();
        foreach (var stop in stops)
        {
            if (all.Count > 0 && all[^1] is var last && stop.Bosses is [var late] && last.Bosses[0] is var first && late.Difficulties.All(first.Difficulties.Contains)
                && Math.Sqrt(Math.Pow(late.Place[0] - first.Place[0], 2) + Math.Pow(late.Place[1] - first.Place[1], 2)) < SamePlace && Math.Abs(late.Place[2] - first.Place[2]) < SameFloor)
                all[^1] = last with { Bosses = [.. last.Bosses, late with { After = true }], Chests = [.. last.Chests, .. stop.Chests] };
            else all.Add(stop);
        }
        return [.. all];
    }
    /// <summary>One of the large ones for several groups.</summary>
    public static bool IsRaid(int map) => All.TryGetValue(map, out var d) && d.Raid;

    static readonly Dictionary<long, Queue> Queues = All.SelectMany(d => d.Value.Modes.Where(m => m.Value.Search is not null)
        .Select(m => new Queue(m.Value.Search!.Id, d.Key, m.Key, m.Value.Level, m.Value.Search.Players, m.Value.Search.Patience))).ToDictionary(q => (long)q.Id);
    public static IReadOnlyCollection<Queue> Searches => Queues.Values;
    public static Queue? QueueOf(long id) => Queues.GetValueOrDefault(id);

    /// <summary>The chest for a difficulty, of one boss (0: any). As with all loot the nearest easier one counts if there is none.</summary>
    public static Chest? ChestAt(Chest[] chests, int difficulty, int boss = 0) =>
        chests.Where(c => (boss == 0 || c.Of.Contains(boss)) && c.Difficulties.Any(d => d <= difficulty)).MaxBy(c => c.Difficulties.Where(d => d <= difficulty).Max());

    const long FirstDoor = 4_000_000, FirstGate = 4_100_000;
    /// <summary>The number of the way out in the list of the gates of a dungeon, the others are the stops.</summary>
    const int Out = 99;

    static long GateUid(int map, int stop) => FirstGate + map * 100L + stop;

    /// <summary>The portals that stand on the maps: entrances in the open world, then gates and the way out in the dungeons.</summary>
    public static IEnumerable<(int Map, Quests.Npc Npc)> Portals
    {
        get
        {
            foreach (var (id, d) in All)
            {
                if (d.Door is { } door) yield return (door.Map, At(FirstDoor + id, door.Place, door.Template));
                foreach (var (i, stop) in d.Stops.Index().Where(s => s.Index + 1 == d.Stops.Length || !d.Stops[s.Index + 1].OnFoot)) yield return (id, At(GateUid(id, i), GateAt(id, stop), Data.Gate));
                yield return (id, At(GateUid(id, Out), d.Exit, Data.Exit));
            }
        }
    }

    /// <summary>
    /// The portal that leads on opens where the bosses stood, on the side away from their chests, so nobody has to look for it. It is our own choice as all
    /// places of portals. The place in the file, close to the arrival, only counts if there is no ground next to the boss.
    /// </summary>
    static float[] GateAt(int map, Stop stop)
    {
        const double Aside = 500;
        var at = stop.Bosses[0].Place;
        foreach (int turn in (int[])[180, 150, 210, 0, 30, 330])
        {
            double way = (at[3] + turn) * Math.PI / 180, x = at[0] + Aside * Math.Cos(way), y = at[1] + Aside * Math.Sin(way);
            if (Walkways.On(map)?.Clear(at[0], at[1], at[2], x, y) < 0.999) continue;
            return [(float)x, (float)y, (float)Floor.At(map, x, y, at[2]), (float)((at[3] + turn + 180) % 360)];
        }
        return stop.Gate;
    }

    static Quests.Npc At(long uid, float[] at, Dictionary<string, JsonElement> template) =>
        new(template.TryGetValue("tid", out var tid) ? tid.GetInt32() : 0, uid, at[0], at[1], at[2], at[3], template, From: "guess");

    /// <summary>The dungeon behind an entrance, 0 if it is none.</summary>
    public static int Behind(long uid) => uid is > FirstDoor and < FirstGate && All.ContainsKey((int)(uid - FirstDoor)) ? (int)(uid - FirstDoor) : 0;
    public static bool IsExit(int map, long uid) => uid == GateUid(map, Out);
    /// <summary>Which stop a gate belongs to, -1 if it is none.</summary>
    public static int StopOf(int map, long uid) => All.TryGetValue(map, out var d) && uid - GateUid(map, 0) is >= 0 and var i && i < d.Stops.Length ? (int)i : -1;

    /// <summary>The next stop with a boss on this difficulty, -1 if that was the last one.</summary>
    public static int After(int map, int stop, int difficulty) =>
        All[map].Stops.Index().Where(s => s.Index > stop && s.Item.Bosses.Any(b => b.Difficulties.Contains(difficulty))).Select(s => s.Index).DefaultIfEmpty(-1).First();

    static Place At(int map, float[] p) => new(map, p[0], p[1], p[2], p[3]);
    /// <summary>Where the way to these bosses begins.</summary>
    public static Place Arrival(int map, int stop) => At(map, All[map].Stops[stop].Enter);
    /// <summary>Where one comes back to, after a defeat or from outside: the start, later next to the last bosses that are defeated without a gap.</summary>
    public static Place Return(int map, int difficulty, Func<int, bool> alive)
    {
        var stops = All[map].Stops;
        int done = 0;
        while (done < stops.Length && !stops[done].Bosses.Any(b => b.Difficulties.Contains(difficulty) && alive(b.Tid))) done++;
        return done == 0 ? Arrival(map, 0) : At(map, stops[done - 1].Arrive);
    }

    static Dictionary<string, JsonElement>[] KindsOf(Dungeon d, Stop stop) => stop.Ordinary.Length > 0 ? stop.Ordinary : d.Ordinary;

    // For each player there, see Fight.Fit. In a recording of the original (Wu Yeyu, 1028 hard) the ten of a group had 61 times what the client's table gives one fighter of
    // that strength against them, and needed three and a half minutes. How much a boss for a single player had is not known.
    const double GroupHealth = 60, AloneHealth = 12;
    static long _nextUid = 6_000_000;

    static Quests.Npc Fighter(Boss b, Mode mode, int difficulty)
    {
        // Harder blows where the game asks for a group are our own rule.
        bool group = mode.Min > 1;
        return new(b.Tid, Interlocked.Increment(ref _nextUid), b.Place[0], b.Place[1], b.Place[2], b.Place[3], b.Template, mode.Level)
            { Boss = true, Size = (group ? GroupHealth : AloneHealth) * Config.Now.Bosses.Health, Power = group ? 1.5 : 1, Mode = difficulty };
    }

    /// <summary>
    /// Bosses of one stop who fight one after another, by map. The programs of the client call the three of Yemo City sboss1 to sboss3, and those who only watch
    /// act_sboss. Players of the original speak of three fights in a row.
    /// </summary>
    static readonly Dictionary<int, int[]> Turns = new() { [1028] = [7790, 7791, 7792] };

    public static bool TakesTurns(int map, int tid) => Turns.TryGetValue(map, out var row) && row.Contains(tid);

    /// <summary>Whether this boss is not there at the beginning, but comes when others have fallen.</summary>
    public static bool Waits(int map, Boss b) => b.After || Turns.TryGetValue(map, out var row) && Array.IndexOf(row, b.Tid) > 0;

    /// <summary>Who comes now that this boss is defeated and all those of <paramref name="left"/> still stand: the next in turn, or the hidden ones of its stop, once the others there are gone.</summary>
    public static Quests.Npc[] Following(int map, int difficulty, int tid, IReadOnlyCollection<int> left)
    {
        if (!All.TryGetValue(map, out var d) || !d.Modes.TryGetValue(difficulty, out var mode)) return [];
        bool Here(Boss b) => b.Difficulties.Contains(difficulty);
        if (d.Stops.FirstOrDefault(s => s.Bosses.Any(b => b.Tid == tid && !b.After)) is not { } stop) return [];
        if (Turns.TryGetValue(map, out var row) && Array.IndexOf(row, tid) is >= 0 and var turn
            && row[(turn + 1)..].Select(next => stop.Bosses.FirstOrDefault(b => b.Tid == next && Here(b))).OfType<Boss>().FirstOrDefault() is { } then) return left.Contains(then.Tid) ? [] : [Fighter(then, mode, difficulty)];
        return stop.Bosses.Any(b => !b.After && Here(b) && left.Contains(b.Tid)) ? [] : [.. stop.Bosses.Where(b => b.After && Here(b) && !left.Contains(b.Tid)).Select(b => Fighter(b, mode, difficulty))];
    }

    /// <summary>
    /// Who only stands there once the bosses of a stop are defeated, by map. The client does not say so. In Yemo City Yi Langxiangsi mourns the dead of the royal house
    /// at the place of the last fight.
    /// </summary>
    static readonly Dictionary<int, (int Stop, int[] Tids)> Later = new() { [1028] = (2, [5761, 5812, 5813, 5814]) };

    /// <summary>The stop whose bosses have to fall before this portal or NPC is there, -1 if it is there from the beginning.</summary>
    public static int ComesAfter(int map, Quests.Npc npc) => StopOf(map, npc.Uid) is >= 0 and var stop ? stop : Later.TryGetValue(map, out var later) && later.Tids.Contains(npc.Tid) ? later.Stop : -1;

    /// <summary>Whether the dungeon is done now that this boss is defeated: nobody of <paramref name="left"/> stands any more, and no hidden one is still to come.</summary>
    public static bool IsDone(int map, int difficulty, int tid, IReadOnlyCollection<int> left) => left.Count == 0 && Following(map, difficulty, tid, left).Length == 0;

    /// <summary>
    /// Everybody to fight on a new copy: the bosses of this difficulty, the enemies the quests ask for there and groups of ordinary ones on the way to each boss,
    /// so many and so large as the settings say. The groups of one dungeon take turns through its kinds of enemies.
    /// </summary>
    public static IEnumerable<Quests.Npc> Enemies(int map, int difficulty, int packs, int members)
    {
        var d = All[map];
        int level = d.Modes[difficulty].Level;
        var bosses = d.Stops.SelectMany(s => s.Bosses).Where(b => b.Difficulties.Contains(difficulty)).ToArray();
        foreach (var b in bosses.Where(b => !Waits(map, b))) yield return Fighter(b, d.Modes[difficulty], difficulty);
        foreach (var n in Quests.Enemies.GetValueOrDefault(map, []))
            if (bosses.All(b => b.Tid != n.Tid)) yield return n with { Uid = Interlocked.Increment(ref _nextUid), Mode = difficulty };
        int kind = 0;
        foreach (var stop in d.Stops.Where(s => s.Bosses.Any(bosses.Contains)))
            foreach (var pack in stop.Groups(packs))
                foreach (var spot in pack.Take(members))
                    yield return At(Interlocked.Increment(ref _nextUid), spot, KindsOf(d, stop) is var kinds ? kinds[kind++ % kinds.Length] : []) with { Level = level, Mode = difficulty };
    }
}
