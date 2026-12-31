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
        /// <summary>The item level of the equipment from this difficulty. Zero for practice and extreme modes.</summary>
        public int Gear { get; init; }
        public int Refresh { get; init; }
        public int Token { get; init; }
        public bool Practice { get; init; }
        /// <summary>1 practice, 2 normal, 3 hard, 4 heroic, 0 for a story run.</summary>
        public int Grade { get; init; }
        /// <summary>What the client writes in its progress window: the stops in their order, then the ordinary enemies. And the line of the secret encounter.</summary>
        public string[] Targets { get; init; } = [];
        public string? Secret { get; init; }
        /// <summary>The numbers of these two lists in the client.</summary>
        public static long List(int map, int difficulty) => map * 10L + difficulty;
        public static long SecretList(int map, int difficulty) => map * 100L + difficulty * 10 + 1;
    }
    /// <summary>The number the client knows the search by, how many players it brings together, and the milliseconds everybody has to accept.</summary>
    public sealed record Search(int Id, int Players, int Patience);
    /// <summary>A search together with what it is for.</summary>
    public sealed record Queue(int Id, int Map, int Difficulty, int Level, int Players, int Patience);
    public sealed record Stand(int Map, float[] Place, Dictionary<string, JsonElement> Template);
    public sealed record Boss(int Tid, float[] Place, int[] Difficulties, Dictionary<string, JsonElement> Template);
    /// <summary>A reward chest and the difficulties for which the client lists loot in it.</summary>
    public sealed record Chest(int Tid, int[] Difficulties, Dictionary<string, JsonElement> Template);
    /// <summary>One or more bosses who stand together, where one arrives, the portal that leads on and the spots for groups of ordinary enemies.</summary>
    public sealed record Stop(float[] Arrive, float[] Gate, Boss[] Bosses)
    {
        /// <summary>Where one comes in: the start of the dungeon, or where the portal of the bosses before leads.</summary>
        public float[] Enter { get; init; } = Arrive;
        /// <summary>Reached on foot from the bosses before, there is no portal.</summary>
        public bool OnFoot { get; init; }
        public float[][][] Packs { get; init; } = [];
        /// <summary>The chests of these bosses, where one of them stands, and where the one for the whole dungeon stands if these were the last bosses.</summary>
        public int Direct { get; init; }
        public Chest[] Chests { get; init; } = [];
        public float[] ChestAt { get; init; } = [];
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
        /// <summary>A final encounter without a position in the book.</summary>
        public Stop? Hidden { get; init; }
        public Stop? Finale(int mode) => Hidden?.Bosses.Any(b => b.Difficulties.Contains(mode)) == true ? Hidden : null;
        public Chest[] Rewards { get; init; } = [];
    }
    /// <summary>Somebody who brings players to a map without a travel point.</summary>
    public sealed record Guide(int Map, float[] Place, Dictionary<string, JsonElement> Template, int To, float[] Arrive);
    public sealed record File(SortedDictionary<int, Dungeon> Dungeons, Dictionary<string, JsonElement> Gate, Dictionary<string, JsonElement> Exit) { public Guide[] Guides { get; init; } = []; }

    static readonly File Data = Content.Load<File>("dungeons.json");
    public static IReadOnlyDictionary<int, Dungeon> All => Data.Dungeons;
    /// <summary>One of the large ones for several groups.</summary>
    public static bool IsRaid(int map) => All.TryGetValue(map, out var d) && d.Raid;

    static readonly Dictionary<long, Queue> Queues = All.SelectMany(d => d.Value.Modes.Where(m => m.Value.Search is not null)
        .Select(m => new Queue(m.Value.Search!.Id, d.Key, m.Key, m.Value.Level, m.Value.Search.Players, m.Value.Search.Patience))).ToDictionary(q => (long)q.Id);
    public static IReadOnlyCollection<Queue> Searches => Queues.Values;
    public static Queue? QueueOf(long id) => Queues.GetValueOrDefault(id);

    // A book row can list the right chests in the wrong order (Wild Demon Isle).
    // Only switch within this encounter and only to a list for the requested mode.
    public static Chest? ChestAt(Chest[] chests, int difficulty, int map = 0)
    {
        var named = chests.FirstOrDefault(c => c.Difficulties.Contains(difficulty));
        if (map == 0 || named is null || Items.ExactLoot(map, named.Tid, difficulty).Length > 0) return named;
        return chests.FirstOrDefault(c => Items.ExactLoot(map, c.Tid, difficulty).Length > 0) ?? named;
    }

    const long FirstDoor = 4_000_000, FirstGuide = 4_090_000, FirstGate = 4_100_000;
    /// <summary>The number of the way out in the list of the gates of a dungeon, the others are the stops.</summary>
    const int Out = 99;

    static long GateUid(int map, int stop) => FirstGate + map * 100L + stop;

    /// <summary>The portals that stand on the maps: entrances in the open world, then gates and the way out in the dungeons.</summary>
    public static IEnumerable<(int Map, Quests.Npc Npc)> Portals
    {
        get
        {
            foreach (var (i, guide) in Data.Guides.Index()) yield return (guide.Map, At(FirstGuide + i, guide.Place, guide.Template));
            foreach (var (id, d) in All)
            {
                if (d.Door is { } door) yield return (door.Map, At(FirstDoor + id, door.Place, door.Template));
                foreach (var (i, stop) in d.Stops.Index().Where(s => s.Index + 1 == d.Stops.Length || !d.Stops[s.Index + 1].OnFoot)) yield return (id, At(GateUid(id, i), stop.Gate, Data.Gate));
                if (IsApart(id)) yield return (id, At(GateUid(id, d.Stops.Length), d.Hidden!.Gate, Data.Exit));
                yield return (id, At(GateUid(id, Out), d.Exit, Data.Exit));
            }
        }
    }

    static Quests.Npc At(long uid, float[] at, Dictionary<string, JsonElement> template) =>
        new(template.TryGetValue("tid", out var tid) ? tid.GetInt32() : 0, uid, at[0], at[1], at[2], at[3], template, From: "guess");

    /// <summary>The dungeon behind an entrance, 0 if it is none.</summary>
    public static int Behind(long uid) => uid is > FirstDoor and < FirstGate && All.ContainsKey((int)(uid - FirstDoor)) ? (int)(uid - FirstDoor) : 0;
    /// <summary>Where a guide leads, null if it is none.</summary>
    public static Place? LedBy(long uid) => uid - FirstGuide is >= 0 and var i && i < Data.Guides.Length ? At(Data.Guides[i].To, Data.Guides[i].Arrive) : null;
    public static bool IsExit(int map, long uid) => uid == GateUid(map, Out) || IsApart(map) && uid == GateUid(map, All[map].Stops.Length);

    /// <summary>The secret enemy lives far above or below the last arena, where nobody can walk: the portal beside the last boss leads there and one of its own out again.</summary>
    public static bool IsApart(int map) => All.TryGetValue(map, out var d) && d.Hidden is { } h && Math.Abs(h.Bosses[0].Place[2] - d.Stops[^1].Bosses[0].Place[2]) > 2000;
    public static Place Lair(int map) => At(map, All[map].Hidden!.Arrive);
    /// <summary>Which stop a gate belongs to, -1 if it is none.</summary>
    public static int StopOf(int map, long uid) => All.TryGetValue(map, out var d) && uid - GateUid(map, 0) is >= 0 and var i && i < d.Stops.Length ? (int)i : -1;

    /// <summary>The two portals out of a dungeon: at the start and next to the last bosses.</summary>
    public static bool LeadsOut(int map, long uid) => IsExit(map, uid) || StopOf(map, uid) is >= 0 and var i && i + 1 == All[map].Stops.Length;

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

    /// <summary>How many ordinary enemies stand on a new copy, without those of quests.</summary>
    public static int Crowd(int map, int difficulty, int packs, int members) =>
        StopsOf(map, difficulty).Sum(s => s.Groups(packs).Sum(p => Math.Min(members, p.Length)));

    /// <summary>The stops that have a boss at this difficulty.</summary>
    public static Stop[] StopsOf(int map, int difficulty) => [.. All[map].Stops.Where(s => s.Bosses.Any(b => b.Difficulties.Contains(difficulty)))];

    const double BossHealth = 12;
    static long _nextUid = 6_000_000;

    public static Quests.Npc Spawn(Mode mode, int difficulty, Boss boss)
    {
        int group = Math.Max(1, mode.Min);
        return new(boss.Tid, Interlocked.Increment(ref _nextUid), boss.Place[0], boss.Place[1], boss.Place[2], boss.Place[3], boss.Template, mode.Level)
            { Boss = true, Size = BossHealth * group * Config.Now.Bosses.Health, Power = group > 1 ? 1.5 : 1, Mode = difficulty };
    }

    /// <summary>An enemy only a quest asks for, on a copy. Its rank counts in the open world only.</summary>
    public static Quests.Npc Wanted(Quests.Npc n, int difficulty) => n with { Uid = Interlocked.Increment(ref _nextUid), Mode = difficulty, Size = 1 };

    /// <summary>
    /// Everybody to fight on a new copy: the bosses of this difficulty, the enemies the quests ask for there and groups of ordinary ones on the way to each boss,
    /// so many and so large as the settings say. The groups of one dungeon take turns through its kinds of enemies.
    /// </summary>
    public static IEnumerable<Quests.Npc> Enemies(int map, int difficulty, int packs, int members)
    {
        var d = All[map];
        int level = d.Modes[difficulty].Level;
        var bosses = d.Stops.SelectMany(s => s.Bosses).Where(b => b.Difficulties.Contains(difficulty)).ToArray();
        foreach (var b in bosses) yield return Spawn(d.Modes[difficulty], difficulty, b);
        foreach (var n in Quests.Enemies.GetValueOrDefault(map, []))
            if (bosses.All(b => b.Tid != n.Tid) && d.Hidden?.Bosses.Any(b => b.Tid == n.Tid) != true) yield return Wanted(n, difficulty);
        int kind = 0;
        foreach (var stop in d.Stops.Where(s => s.Bosses.Any(bosses.Contains)))
            foreach (var pack in stop.Groups(packs))
                foreach (var spot in pack.Take(members))
                    yield return At(Interlocked.Increment(ref _nextUid), spot, KindsOf(d, stop) is var kinds ? kinds[kind++ % kinds.Length] : []) with { Level = level, Mode = difficulty };
    }
}
