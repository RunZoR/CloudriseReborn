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
        /// <summary>What the client calls it, see <see cref="Names"/>. The numbers of the difficulties say nothing: 7 is extreme in a small dungeon and practice in a raid.</summary>
        public int Name { get; init; }
        /// <summary>The client's book of bosses leaves this difficulty out although its lists of the dungeons have it. The bosses and their fights are those of this other one, 0 if it has its own.</summary>
        public int Like { get; init; }
        /// <summary>For what the difficulties are worth: 1 practice, 2 normal, 3 hard, 4 extreme, 0 for a story run.</summary>
        public int Grade => Name switch { Dungeons.Practice => 1, Normal => 2, Hard => 3, Extreme => 4, _ => 0 };
        /// <summary>What the client writes in its progress window: the stops in their order, then the ordinary enemies. And the line of the secret encounter.</summary>
        public string[] Targets { get; init; } = [];
        public string? Secret { get; init; }
        /// <summary>The client has no lines of its own for this difficulty, those of <see cref="Like"/> count.</summary>
        public bool Borrows { get; init; }
        /// <summary>The client's words for the difficulties, by the number of <see cref="Name"/>. They stand here because the export asks for them, when there are no dungeons to load yet.</summary>
        public static readonly string[] Names = ["", "历程", "普通", "困难", "豪侠", "体验", "挑战", "冒险"];
        /// <summary>The numbers of these two lists in the client.</summary>
        public static long List(int map, int difficulty) => map * 10L + difficulty;
        public static long SecretList(int map, int difficulty) => map * 100L + difficulty * 10 + 1;
    }
    /// <summary>The numbers of <see cref="Mode.Names"/>.</summary>
    public const int Story = 1, Normal = 2, Hard = 3, Extreme = 4, Practice = 5;
    static readonly string[] English = ["", "story", "normal", "hard", "extreme", "easy", "challenge", "adventure"]; // the western version called practice easy
    /// <summary>"4 easy", for the chat.</summary>
    public static string Called(int difficulty, Mode mode) => mode.Name is > 0 and var name && name < English.Length ? $"{difficulty} {English[name]}" : difficulty.ToString();

    static int Lined(int map, int difficulty) => All[map].Modes[difficulty] is { Borrows: true, Like: var like } ? like : difficulty;
    /// <summary>The number of the lines in the progress window for this dungeon and difficulty, and of the one for its secret encounter.</summary>
    public static long ListOf(int map, int difficulty) => Mode.List(map, Lined(map, difficulty));
    public static long SecretListOf(int map, int difficulty) => Mode.SecretList(map, Lined(map, difficulty));

    /// <summary>The number the client knows the search by, how many players it brings together, and the milliseconds everybody has to accept. Refills: a running group may look for others to take the places of those who left.</summary>
    public sealed record Search(int Id, int Players, int Patience, bool Refills = false);
    /// <summary>A search of the client that leads into one of several dungeons by chance, like the one for the dungeon of the day.</summary>
    public sealed record Chance(int Id, int[] Maps, int Difficulty, int Level, int Players, int Patience);
    /// <summary>A search together with what it is for: one dungeon, or by chance one of several.</summary>
    public sealed record Queue(int Id, int[] Maps, int Difficulty, int Level, int Players, int Patience, bool Refills = false)
    {
        public int Map => Maps[0];
        public bool Mixed => Maps.Length > 1;
        /// <summary>Whether somebody who searches here can go along with those who search there. The client lists the same searches as belonging together.</summary>
        public bool Suits(Queue there) => ReferenceEquals(this, there) || Mixed && !there.Mixed && Difficulty == there.Difficulty && Maps.Contains(there.Map);
    }
    public sealed record Stand(int Map, float[] Place, Dictionary<string, JsonElement> Template);
    public sealed record Boss(int Tid, float[] Place, int[] Difficulties, Dictionary<string, JsonElement> Template)
    {
        /// <summary>The equipment level the client recommends against it for each difficulty, which is its own level in the table of strengths, and that of the normal difficulty.</summary>
        public Dictionary<int, int> Levels { get; init; } = [];
        public int Usual { get; init; }
    }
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
        /// <summary>The number the bosses themselves have in the lists of the items, 0 if a chest has their loot.</summary>
        public int Direct { get; init; }
        /// <summary>The chests of these bosses, where one of them stands, and where the one for the whole dungeon stands if these were the last bosses.</summary>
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
        /// <summary>The secret encounter at the end. The client's book of bosses has it only for the harder difficulties, and without a place.</summary>
        public Stop? Hidden { get; init; }
        public Stop? Finale(int mode) => Hidden?.Bosses.Any(b => b.Difficulties.Contains(mode)) == true ? Hidden : null;
        public Chest[] Rewards { get; init; } = [];
        /// <summary>The ways of its patrols.</summary>
        public Round[] Rounds { get; init; } = [];
        /// <summary>A gate and its switches by number, see <see cref="Barriers"/>.</summary>
        public Dictionary<int, Dictionary<string, JsonElement>> Pieces { get; init; } = [];
    }
    /// <summary>
    /// The way of a patrol (path_infos): its points, how many milliseconds somebody waits at each, and whether he walks in a circle or there and back. Kinds: who walks it, if its script says so.
    /// Otherwise the client does not know, so the group that stands where a way begins walks along it.
    /// </summary>
    public sealed record Round(bool Circle, float[][] Points, int[] Waits)
    {
        public int[] Kinds { get; init; } = [];
        public bool BeginsAt(float[] spot) => Math.Abs(Points[0][0] - spot[0]) < 300 && Math.Abs(Points[0][1] - spot[1]) < 300 && Math.Abs(Points[0][2] - spot[2]) < 300;
    }
    /// <summary>One of a patrol: its way, the number of the group, and how far beside the way he walks.</summary>
    public sealed record Patrol(Round Round, long Band, double X, double Y);
    /// <summary>Somebody who brings players to a map without a travel point.</summary>
    public sealed record Guide(int Map, float[] Place, Dictionary<string, JsonElement> Template, int To, float[] Arrive);
    public sealed record File(SortedDictionary<int, Dungeon> Dungeons, Dictionary<string, JsonElement> Gate, Dictionary<string, JsonElement> Exit) { public Guide[] Guides { get; init; } = []; public Chance[] Chances { get; init; } = []; }

    static readonly File Data = Content.Load<File>("dungeons.json");
    public static IReadOnlyDictionary<int, Dungeon> All => Data.Dungeons;
    /// <summary>One of the large ones for several groups.</summary>
    public static bool IsRaid(int map) => All.TryGetValue(map, out var d) && d.Raid;

    static readonly Dictionary<long, Queue> Queues = All.SelectMany(d => d.Value.Modes.Where(m => m.Value.Search is not null)
        .Select(m => new Queue(m.Value.Search!.Id, [d.Key], m.Key, m.Value.Level, m.Value.Search.Players, m.Value.Search.Patience, m.Value.Search.Refills)))
        .Concat(Data.Chances.Select(q => new Queue(q.Id, q.Maps, q.Difficulty, q.Level, q.Players, q.Patience))).ToDictionary(q => (long)q.Id);
    public static IReadOnlyCollection<Queue> Searches => Queues.Values;
    public static Queue? QueueOf(long id) => Queues.GetValueOrDefault(id);
    /// <summary>The search for exactly this dungeon, null if the client has none.</summary>
    public static Queue? QueueFor(int map, int difficulty) => All.TryGetValue(map, out var d) && d.Modes.TryGetValue(difficulty, out var mode) && mode.Search is { } search ? Queues.GetValueOrDefault(search.Id) : null;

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
    public static long GateNumber(int map, int stop) => GateUid(map, stop);

    /// <summary>The portals that stand on the maps: entrances in the open world, then gates and the way out in the dungeons.</summary>
    public static IEnumerable<(int Map, Quests.Npc Npc)> Portals
    {
        get
        {
            foreach (var (i, guide) in Data.Guides.Index()) yield return (guide.Map, At(FirstGuide + i, guide.Place, guide.Template));
            foreach (var (id, d) in All)
            {
                if (d.Door is { } door) yield return (door.Map, At(FirstDoor + id, door.Place, door.Template));
                for (int i = 0; i < d.Stops.Length; i++) if (GateOf(id, i) is { } gate) yield return (id, gate);
                if (IsApart(id)) yield return (id, At(GateUid(id, d.Stops.Length), d.Hidden!.Gate, Data.Exit));
                yield return (id, At(GateUid(id, Out), d.Exit, Data.Exit));
            }
        }
    }

    /// <summary>Whether a portal leads on from these bosses. From some one walks to the next, unless somebody has put a portal there.</summary>
    public static bool ByPortal(int map, int stop) => All[map].Stops is var stops && (stop + 1 == stops.Length || !stops[stop + 1].OnFoot || OwnPortals.Of(map, stop)?.Opens is not null);
    /// <summary>The portal after these bosses as it stands now, null if there is none.</summary>
    public static Quests.Npc? GateOf(int map, int stop) => ByPortal(map, stop) ? At(GateUid(map, stop), OwnPortals.Of(map, stop)?.Opens ?? (EndsHere(map, stop) ? WaysOut.GetValueOrDefault(map) : null) ?? GateAt(map, All[map].Stops[stop]), EndsHere(map, stop) ? Data.Exit : Data.Gate) : null;
    /// <summary>After the last bosses stands the portal of the original that leads out, NPC 80 "Leave Map". A quest of Yemo City (2995) asks for it. Where a secret encounter waits elsewhere, the last one leads there first.</summary>
    static bool EndsHere(int map, int stop) => stop + 1 == All[map].Stops.Length && !(All[map].Hidden is { } hidden && IsApart(hidden, All[map].Stops[^1]));
    /// <summary>Where that portal stood in the original, as far as a quest names the place.</summary>
    static readonly Dictionary<int, float[]> WaysOut = new() { [1028] = [-8840.6f, -9080.3f, 5738.9f, 148] };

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
    /// <summary>Where a guide leads, null if it is none.</summary>
    public static Place? LedBy(long uid) => uid - FirstGuide is >= 0 and var i && i < Data.Guides.Length ? At(Data.Guides[i].To, Data.Guides[i].Arrive) : null;
    public static bool IsExit(int map, long uid) => uid == GateUid(map, Out) || IsApart(map) && uid == GateUid(map, All[map].Stops.Length);

    /// <summary>The secret enemy lives far above or below the last arena, where nobody can walk: the portal beside the last boss leads there and one of its own out again.</summary>
    public static bool IsApart(int map) => All.TryGetValue(map, out var d) && d.Hidden is { } h && Math.Abs(h.Bosses[0].Place[2] - d.Stops[^1].Bosses[0].Place[2]) > 2000;
    /// <summary>Which stop a gate belongs to, -1 if it is none.</summary>
    public static int StopOf(int map, long uid) => All.TryGetValue(map, out var d) && uid - GateUid(map, 0) is >= 0 and var i && i < d.Stops.Length ? (int)i : -1;

    /// <summary>The next stop with a boss on this difficulty, -1 if that was the last one.</summary>
    public static int After(int map, int stop, int difficulty) =>
        All[map].Stops.Index().Where(s => s.Index > stop && s.Item.Bosses.Any(b => b.Difficulties.Contains(difficulty))).Select(s => s.Index).DefaultIfEmpty(-1).First();

    /// <summary>The two portals out of a dungeon: at the start and next to the last bosses of this difficulty.</summary>
    public static bool LeadsOut(int map, long uid, int difficulty) => IsExit(map, uid) || StopOf(map, uid) is >= 0 and var i && After(map, i, difficulty) < 0;

    static Place At(int map, float[] p) => new(map, p[0], p[1], p[2], p[3]);
    /// <summary>Where the way to these bosses begins.</summary>
    public static Place Arrival(int map, int stop) => At(map, OwnPortals.Of(map, stop)?.Begins ?? Barriers.ArrivalOf(map, stop) ?? All[map].Stops[stop].Enter);
    public static Place SecretArrival(int map) => At(map, All[map].Hidden!.Enter);
    /// <summary>Whether the secret encounter is somewhere else than the last bosses.</summary>
    public static bool IsApart(Stop hidden, Stop last) => hidden.Bosses[0].Place is var a && last.Bosses[0].Place is var b
        && (Math.Sqrt(Math.Pow(a[0] - b[0], 2) + Math.Pow(a[1] - b[1], 2)) > 3000 || Math.Abs(a[2] - b[2]) > 500);
    /// <summary>Where one comes back to, after a defeat or from outside: the start, later next to the last bosses that are defeated without a gap.</summary>
    public static Place Return(int map, int difficulty, Func<int, bool> alive)
    {
        var stops = All[map].Stops;
        int done = 0;
        while (done < stops.Length && !stops[done].Bosses.Any(b => b.Difficulties.Contains(difficulty) && alive(b.Tid))) done++;
        return done == 0 ? Arrival(map, 0) : At(map, stops[done - 1].Arrive);
    }

    static int TidOf(Dictionary<string, JsonElement> kind) => kind.TryGetValue("tid", out var tid) ? tid.GetInt32() : 0;

    // ---- for dungeons of somebody's own, see OwnDungeons ----

    /// <summary>A boss as he is in his own dungeon at this difficulty, null if he is not there.</summary>
    public static Boss? BossOf(int map, int difficulty, int tid) => !All.TryGetValue(map, out var d) || !d.Modes.ContainsKey(difficulty) ? null
        : d.Stops.Append(d.Hidden).OfType<Stop>().SelectMany(s => s.Bosses).FirstOrDefault(b => b.Tid == tid && b.Difficulties.Contains(difficulty));
    /// <summary>The ordinary enemies of a dungeon, each kind once.</summary>
    public static Dictionary<string, JsonElement>[] CommonOf(int map) => !All.TryGetValue(map, out var d) ? [] : [.. d.Stops.SelectMany(s => s.Ordinary).Concat(d.Ordinary).DistinctBy(TidOf)];
    public static bool IsCommon(int map, int difficulty, int tid) => All.TryGetValue(map, out var d) && d.Modes.ContainsKey(difficulty) && CommonOf(map).Any(k => TidOf(k) == tid);
    /// <summary>The boss in a place of somebody's own, as strong as in his dungeon.</summary>
    public static Quests.Npc Guest(int map, int difficulty, Boss boss, float[] at) => Spawn(All[map].Modes[difficulty], difficulty, boss with { Place = at }, All[map].Raid);
    /// <summary>One ordinary enemy somewhere else, made for the same players as the first boss of its dungeon.</summary>
    public static Quests.Npc? Common(int map, int difficulty, int tid, float[] at) => IsCommon(map, difficulty, tid) && StopsOf(map, difficulty) is [var first, ..]
        ? One(All[map], difficulty, first.Bosses.First(b => b.Difficulties.Contains(difficulty)), CommonOf(map).First(k => TidOf(k) == tid), at) : null;

    static Quests.Npc One(Dungeon d, int difficulty, Boss guarded, Dictionary<string, JsonElement> kind, float[] spot)
    {
        var (health, foe) = Against(d.Modes[difficulty], difficulty, guarded); // made for the same equipment as the boss they guard
        return At(Interlocked.Increment(ref _nextUid), spot, kind) with { Level = d.Modes[difficulty].Level, Mode = difficulty, Size = health, Power = foe > 0 ? Fight.OfHelper : 1, Foe = foe, Party = d.Modes[difficulty].Min, Tier = health,
            MadeFor = guarded.Levels.GetValueOrDefault(difficulty) };
    }
    /// <summary>The chest with the loot of a boss at this difficulty, null if he has none.</summary>
    public static Chest? ChestOf(int map, int difficulty, int tid) => !All.TryGetValue(map, out var d) ? null
        : d.Stops.Append(d.Hidden).OfType<Stop>().FirstOrDefault(s => s.Bosses.Any(b => b.Tid == tid && b.Difficulties.Contains(difficulty))) is { } stop ? ChestAt(stop.Chests, difficulty, map) : null;
    /// <summary>The portal between two parts, and the one that leads out.</summary>
    public static Quests.Npc PortalAt(long uid, float[] at, bool leadsOut, string? name = null) => At(uid, at, name is null ? leadsOut ? Data.Exit : Data.Gate
        : new(leadsOut ? Data.Exit : Data.Gate) { ["prop_base_name"] = JsonSerializer.SerializeToElement(name) });
    public static Quests.Npc SwitchAt(long uid, float[] at) => At(uid, at, Barriers.Lever!);

    static Dictionary<string, JsonElement>[] KindsOf(Dungeon d, Stop stop) => stop.Ordinary.Length > 0 ? stop.Ordinary : d.Ordinary;

    /// <summary>How many ordinary enemies stand on a new copy, without those of quests.</summary>
    public static int Crowd(int map, int difficulty, int packs, int members) =>
        StopsOf(map, difficulty).Sum(s => s.Groups(packs).Sum(p => Math.Min(members, p.Length))) + (packs > 0 ? Barriers.Guards(map, difficulty).Length * Math.Min(members, 3) : 0);

    /// <summary>The stops that have a boss at this difficulty.</summary>
    public static Stop[] StopsOf(int map, int difficulty) => [.. All[map].Stops.Where(s => s.Bosses.Any(b => b.Difficulties.Contains(difficulty)))];

    // For each player there, see Fight.Fit. In a recording of the original (Wu Yeyu, 1028 hard) the ten of a group had 61 times what the client's table gives one fighter of
    // that strength against them, and needed three and a half minutes. How much a boss for a single player had is not known.
    internal const double GroupHealth = 60;
    const double AloneHealth = 12;
    static long _nextUid = 6_000_000;

    // How many bars the client divides the health of a boss into ("x3" beside it). In recordings Wu Yeyu has three on two difficulties, Ismael on hard five or six and a boss of a later raid nine.
    // No table says it, probably one stands for a part of the time a fight should take.
    const int Bars = 3, RaidBars = 6;

    public static Quests.Npc Spawn(Mode mode, int difficulty, Boss boss, bool raid)
    {
        // Harder blows where the game asks for a group are our own rule.
        bool group = mode.Min > 1;
        var (health, foe) = Against(mode, difficulty, boss);
        return new(boss.Tid, Interlocked.Increment(ref _nextUid), boss.Place[0], boss.Place[1], boss.Place[2], boss.Place[3], boss.Template, mode.Level)
            { Boss = true, Size = (group ? GroupHealth : AloneHealth) * Config.Now.Bosses.Health * health, Power = group && foe <= 0 ? 1.5 : 1, Foe = foe, Party = mode.Min, Tier = health, Mode = difficulty, Like = mode.Like,
                MadeFor = boss.Levels.GetValueOrDefault(difficulty), Bars = raid ? RaidBars : Bars };
    }

    /// <summary>
    /// How strong a boss is in the original: how much more health than its level of character would give, and how much health those are expected to have who fight it. The client has the
    /// level of equipment each boss is made for, by difficulty (lv_templates), and the health of every level (fight_npc_prop). In a recording of the original a boss has 61 times that of
    /// its level for each player, in story 27 times for one player with three helpers.
    /// </summary>
    public static (double Health, double Foe) Against(Mode mode, int difficulty, Boss boss) =>
        !Config.Now.Bosses.ByDifficulty || mode.Name is not (Story or Normal or Hard or Extreme or Practice) || !boss.Levels.TryGetValue(difficulty, out int level) ? (1, 0)
        : (Combat.Fighter(level)[1] / Stats.EnemyHealth(mode.Level), Stats.Fitting(mode.Level, level));

    /// <summary>The level of equipment a dungeon is made for on this difficulty, the highest of its bosses.</summary>
    public static int GearFor(int map, int difficulty) => !All.TryGetValue(map, out var d) || !d.Modes.TryGetValue(difficulty, out var mode) ? 0
        : d.Stops.SelectMany(s => s.Bosses).Where(b => b.Difficulties.Contains(difficulty)).Select(b => b.Levels.GetValueOrDefault(difficulty)).DefaultIfEmpty().Max() is > 0 and var gear ? gear : Stats.Gear(mode.Level);

    /// <summary>
    /// The highest level of equipment that counts there, 0 for no limit. The original had this for dungeons and battlefields (prop_real_max_equip_lv). In a recording story does it, for the
    /// other difficulties it is not known, so there it goes by the settings.
    /// </summary>
    public static int MostGear(int map, int difficulty) =>
        All.TryGetValue(map, out var d) && d.Modes.TryGetValue(difficulty, out var mode) && (mode.Name == Story || Config.Now.Dungeons.FitEquipment) ? GearFor(map, difficulty) : 0;

    /// <summary>An enemy only a quest asks for, on a copy. Its rank counts in the open world only.</summary>
    public static Quests.Npc Wanted(Quests.Npc n, int difficulty) => n with { Uid = Interlocked.Increment(ref _nextUid), Mode = difficulty, Size = 1 };

    /// <summary>
    /// Bosses of one stop who fight one after another, by map. The programs of the client call the three of Yemo City sboss1 to sboss3, and those who only watch
    /// act_sboss. Players of the original speak of three fights in a row.
    /// </summary>
    static readonly Dictionary<int, int[]> Turns = new() { [1028] = [7790, 7791, 7792] };

    /// <summary>Whether this boss is not there at the beginning, but comes when the one before has fallen.</summary>
    public static bool Waits(int map, int tid) => Turns.TryGetValue(map, out var row) && Array.IndexOf(row, tid) > 0;

    /// <summary>Who comes now that this boss is defeated: the next one in turn who is there at this difficulty. Null if nobody does.</summary>
    public static Quests.Npc? Following(int map, int difficulty, int tid)
    {
        if (!Turns.TryGetValue(map, out var row) || Array.IndexOf(row, tid) is not (>= 0 and var turn) || !All.TryGetValue(map, out var d) || !d.Modes.TryGetValue(difficulty, out var mode)) return null;
        var bosses = d.Stops.SelectMany(s => s.Bosses).Where(b => b.Difficulties.Contains(difficulty)).ToArray();
        return row[(turn + 1)..].Select(next => bosses.FirstOrDefault(b => b.Tid == next)).OfType<Boss>().FirstOrDefault() is { } then ? Spawn(mode, difficulty, then, d.Raid) : null;
    }

    /// <summary>
    /// Who only stands there once the bosses of a stop are defeated, by map. The client does not say so. In Yemo City Yi Langxiangsi mourns the dead of the royal house
    /// at the place of the last fight.
    /// </summary>
    static readonly Dictionary<int, (int Stop, int[] Tids)> Later = new() { [1028] = (2, [5761, 5812, 5813, 5814]) };

    /// <summary>The stop whose bosses have to fall before this portal or NPC is there, -1 if it is there from the beginning.</summary>
    public static int ComesAfter(int map, Quests.Npc npc) => StopOf(map, npc.Uid) is >= 0 and var stop ? stop : Later.TryGetValue(map, out var later) && later.Tids.Contains(npc.Tid) ? later.Stop : -1;

    /// <summary>
    /// Everybody to fight on a new copy: the bosses of this difficulty, the enemies the quests ask for there and groups of ordinary ones on the way to each boss,
    /// so many and so large as the settings say. The groups of one dungeon take turns through its kinds of enemies.
    /// </summary>
    public static IEnumerable<Quests.Npc> Enemies(int map, int difficulty, int packs, int members)
    {
        var d = All[map];
        int level = d.Modes[difficulty].Level;
        var bosses = d.Stops.SelectMany(s => s.Bosses).Where(b => b.Difficulties.Contains(difficulty)).ToArray();
        foreach (var b in bosses.Where(b => !Waits(map, b.Tid))) yield return Spawn(d.Modes[difficulty], difficulty, b, d.Raid);
        foreach (var n in Quests.Enemies.GetValueOrDefault(map, []))
            if (bosses.All(b => b.Tid != n.Tid) && d.Hidden?.Bosses.Any(b => b.Tid == n.Tid) != true) yield return Wanted(n, difficulty);
        int kind = 0;
        foreach (var stop in d.Stops.Where(s => s.Bosses.Any(bosses.Contains)))
            foreach (var pack in stop.Groups(packs))
                foreach (var n in Group(stop, pack, d.Rounds.FirstOrDefault(r => r.BeginsAt(pack[0])))) yield return n;
        // Beside a switch they are half as strong again, see Barriers
        if (packs > 0 && Barriers.Of(map, difficulty) is { } gate)
            foreach (var round in Barriers.Guards(map, difficulty))
            {
                var (p, next) = (round.Points[0], round.Points[1]);
                double side = Math.Atan2(next[1] - p[1], next[0] - p[0]) + Math.PI / 2, face = side * 180 / Math.PI - 90;
                foreach (var n in Group(d.Stops[gate.Stop], [.. new[] { 0, 220, -220 }.Select(o => new[] { p[0] + (float)(o * Math.Cos(side)), p[1] + (float)(o * Math.Sin(side)), p[2], (float)((face + 360) % 360) })], round))
                    yield return n with { Size = n.Size * 1.5 };
            }

        IEnumerable<Quests.Npc> Group(Stop stop, float[][] pack, Round? round)
        {
            var guarded = stop.Bosses.First(bosses.Contains);
            var kinds = KindsOf(d, stop);
            // Whom the way names, otherwise somebody whom one sees walk
            if (round is not null && (round.Kinds.Length > 0 ? d.Ordinary.Where(k => round.Kinds.Contains(TidOf(k))) : kinds.Where(k => Combat.Strolls(TidOf(k)))).ToArray() is { Length: > 0 } walkers) kinds = walkers;
            if (kinds.Length == 0) yield break;
            long band = round is null ? 0 : Interlocked.Increment(ref _nextUid);
            foreach (var spot in pack.Take(members))
                yield return One(d, difficulty, guarded, kinds[kind++ % kinds.Length], spot) with { Walks = round is null ? null : new(round, band, spot[0] - round.Points[0][0], spot[1] - round.Points[0][1]) };
        }
    }
}
