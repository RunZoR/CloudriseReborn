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
    /// <summary>One or more bosses who stand together, where one arrives, the portal that leads on and the spots for groups of ordinary enemies.</summary>
    public sealed record Stop(float[] Arrive, float[] Gate, Boss[] Bosses)
    {
        public float[][][] Packs { get; init; } = [];
    }
    public sealed record Dungeon(string Name, SortedDictionary<int, Mode> Modes, Stand? Door, float[] Exit, Stop[] Stops, Dictionary<string, JsonElement>[] Ordinary, bool Raid = false);
    public sealed record File(SortedDictionary<int, Dungeon> Dungeons, Dictionary<string, JsonElement> Gate, Dictionary<string, JsonElement> Exit);

    static readonly File Data = Content.Load<File>("dungeons.json");
    public static IReadOnlyDictionary<int, Dungeon> All => Data.Dungeons;
    /// <summary>One of the large ones for several groups.</summary>
    public static bool IsRaid(int map) => All.TryGetValue(map, out var d) && d.Raid;

    static readonly Dictionary<long, Queue> Queues = All.SelectMany(d => d.Value.Modes.Where(m => m.Value.Search is not null)
        .Select(m => new Queue(m.Value.Search!.Id, d.Key, m.Key, m.Value.Level, m.Value.Search.Players, m.Value.Search.Patience))).ToDictionary(q => (long)q.Id);
    public static IReadOnlyCollection<Queue> Searches => Queues.Values;
    public static Queue? QueueOf(long id) => Queues.GetValueOrDefault(id);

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
                foreach (var (i, stop) in d.Stops.Index()) yield return (id, At(GateUid(id, i), stop.Gate, Data.Gate));
                yield return (id, At(GateUid(id, Out), d.Exit, Data.Exit));
            }
        }
    }

    static Quests.Npc At(long uid, float[] at, Dictionary<string, JsonElement> template) =>
        new(template.TryGetValue("tid", out var tid) ? tid.GetInt32() : 0, uid, at[0], at[1], at[2], at[3], template, From: "guess");

    /// <summary>The dungeon behind an entrance, 0 if it is none.</summary>
    public static int Behind(long uid) => uid is > FirstDoor and < FirstGate && All.ContainsKey((int)(uid - FirstDoor)) ? (int)(uid - FirstDoor) : 0;
    public static bool IsExit(int map, long uid) => uid == GateUid(map, Out);
    /// <summary>Which stop a gate belongs to, -1 if it is none.</summary>
    public static int StopOf(int map, long uid) => All.TryGetValue(map, out var d) && uid - GateUid(map, 0) is >= 0 and var i && i < d.Stops.Length ? (int)i : -1;

    public static Place Arrival(int map, int stop) => All[map].Stops[stop].Arrive is var p ? new(map, p[0], p[1], p[2], p[3]) : throw new InvalidOperationException();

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

    /// <summary>Who comes now that this boss is defeated and all those of <paramref name="left"/> still stand: the hidden ones of its stop, once the others there are gone.</summary>
    public static Quests.Npc[] Following(int map, int difficulty, int tid, IReadOnlyCollection<int> left)
    {
        if (!All.TryGetValue(map, out var d) || !d.Modes.TryGetValue(difficulty, out var mode)) return [];
        bool Here(Boss b) => b.Difficulties.Contains(difficulty);
        return d.Stops.FirstOrDefault(s => s.Bosses.Any(b => b.Tid == tid && !b.After)) is { } stop && !stop.Bosses.Any(b => !b.After && Here(b) && left.Contains(b.Tid))
            ? [.. stop.Bosses.Where(b => b.After && Here(b) && !left.Contains(b.Tid)).Select(b => Fighter(b, mode, difficulty))] : [];
    }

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
        foreach (var b in bosses.Where(b => !b.After)) yield return Fighter(b, d.Modes[difficulty], difficulty);
        foreach (var n in Quests.Enemies.GetValueOrDefault(map, []))
            if (bosses.All(b => b.Tid != n.Tid)) yield return n with { Uid = Interlocked.Increment(ref _nextUid), Mode = difficulty };
        int kind = 0;
        foreach (var stop in d.Stops.Where(s => s.Bosses.Any(bosses.Contains)))
            foreach (var pack in stop.Packs.Take(packs))
                foreach (var spot in pack.Take(members))
                    yield return At(Interlocked.Increment(ref _nextUid), spot, d.Ordinary[kind++ % d.Ordinary.Length]) with { Level = level, Mode = difficulty };
    }
}
