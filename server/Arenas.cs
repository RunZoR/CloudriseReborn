using System.Collections.Concurrent;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace CloudriseReborn;

/// <summary>
/// How large the place of a boss fight is. Scripts of the original server closed it, nobody has them. Here it reaches from the boss to where the ground around him is narrowest: the edge of
/// his platform, the door of his hall, the bridge that leads there. Whoever remembers it better sets it in the window of the game master, and data/arenas.json keeps it by the number
/// of the boss, in metres. Or he walks it off, round or with four corners, see <see cref="Shape"/>.
/// </summary>
static class Arenas
{
    /// <summary>
    /// A place somebody has walked off, in the units of the map: a circle, or a box with half its length and half its width, whose long side points that way (in degrees).
    /// </summary>
    public sealed record Shape(double X, double Y, double Far, double Along = 0, double Across = 0, double Turn = 0)
    {
        const double Smallest = 500, Largest = 9000;
        [JsonIgnore] public bool IsBox => Along > 0 && Across > 0;
        /// <summary>The number people give it: from the middle to the edge, or to the farther side.</summary>
        [JsonIgnore] public double Size => IsBox ? Math.Max(Along, Across) : Far;
        /// <summary>The same shape with another number.</summary>
        public Shape Sized(double size) => IsBox ? this with { Along = Along * size / Size, Across = Across * size / Size } : this with { Far = size };
        /// <summary>How far it reaches from its middle.</summary>
        [JsonIgnore] public double Reach => IsBox ? Math.Sqrt(Along * Along + Across * Across) : Far;
        [JsonIgnore] public bool Fits => double.IsFinite(X + Y + Turn) && (Along != 0 || Across != 0 ? Math.Min(Along, Across) >= Smallest / 2 && Reach <= Largest : Far is >= Smallest and <= Largest);

        public bool Holds(double x, double y)
        {
            double dx = x - X, dy = y - Y;
            if (!IsBox) return Math.Sqrt(dx * dx + dy * dy) <= Far;
            var (sin, cos) = Math.SinCos(Turn * Math.PI / 180);
            return Math.Abs(dx * cos + dy * sin) <= Along && Math.Abs(dy * cos - dx * sin) <= Across;
        }

        /// <summary>From both corners of one side and any spot on the side opposite.</summary>
        public static Shape Box((double X, double Y) one, (double X, double Y) two, (double X, double Y) opposite)
        {
            double dx = two.X - one.X, dy = two.Y - one.Y, side = Math.Max(1, Math.Sqrt(dx * dx + dy * dy)), depth = ((opposite.Y - one.Y) * dx - (opposite.X - one.X) * dy) / side;
            return new((one.X + two.X) / 2 - dy / side * depth / 2, (one.Y + two.Y) / 2 + dx / side * depth / 2, 0, side / 2, Math.Abs(depth) / 2, Math.Atan2(dy, dx) * 180 / Math.PI);
        }
    }

    const string ShapeFile = "arena-shapes.json", LookFile = "arena-look.txt";
    static readonly JsonSerializerOptions Lines = new() { WriteIndented = true };
    static readonly Lock Gate = new();
    static string? _dir;
    static Dictionary<string, Shape?> _shapes = []; // null: as measured, whatever is remembered
    /// <summary>
    /// Places that are no circle around the boss, as the owner remembers them. Huang Chenshui stands on a square platform of 36 m by 36 m, that is what he meant by 18 m. Gua Dazhuang stands
    /// at the edge of a clearing, whose middle comes from the ground there.
    /// </summary>
    static readonly Dictionary<string, Shape> Remembered = new() { ["1001/9007"] = new(-5029, -15514, 0, 1800, 1800, 58), ["1001/9009"] = new(23850, 3950, 3000) };

    /// <summary>What the wall can look like: effects of the client that stand upright and are called a wall. Which one the original used in its dungeons is not known, "" shows none.</summary>
    public static readonly string[] Looks =
    [
        Fight.Wall, "misc/special_wall201", .. Enumerable.Range(501, 8).Select(n => $"misc/special_wall{n}"), "misc/special_wall510", "misc/event_wall500", "misc/activity_icewall500", .. Enumerable.Range(500, 7).Select(n => $"scene/scene_wall{n}"),
        "scene/scene_wall601", "scene/scene_wallsign601", "system/system_wall201", "system/system_wall202", "system/affix_firewall001", .. Enumerable.Range(1, 6).Select(n => $"npc/boss_gsc_wall00{n}"), "",
    ];
    public static string Look { get; private set; } = Looks[0];

    public static Shape? ShapeOf(int map, int tid) => $"{map}/{tid}" is var key && _shapes.TryGetValue(key, out var own) ? own : Remembered.GetValueOrDefault(key);

    /// <summary>The place of this boss from now on. Null: as large as it is found to be.</summary>
    public static void Set(int map, int tid, Shape? shape)
    {
        lock (Gate)
        {
            var next = new Dictionary<string, Shape?>(_shapes);
            if (shape is null && !Remembered.ContainsKey($"{map}/{tid}")) next.Remove($"{map}/{tid}"); else next[$"{map}/{tid}"] = shape;
            _shapes = next;
            if (_dir is not null) SafeFile.Write(Path.Combine(_dir, ShapeFile), JsonSerializer.SerializeToUtf8Bytes(next, Lines));
        }
    }

    public static void SetLook(string look)
    {
        if (!Looks.Contains(look)) return;
        Look = look;
        lock (Gate) if (_dir is not null) SafeFile.Write(Path.Combine(_dir, LookFile), System.Text.Encoding.UTF8.GetBytes(look));
    }

    static void OpenShapes(string dataDir)
    {
        lock (Gate)
        {
            (_dir, _shapes, Look) = (dataDir, [], Looks[0]);
            try
            {
                if (Path.Combine(dataDir, ShapeFile) is var shapes && File.Exists(shapes)) _shapes = (JsonSerializer.Deserialize<Dictionary<string, Shape?>>(File.ReadAllBytes(shapes)) ?? []).Where(s => s.Value is null or { Fits: true }).ToDictionary(s => s.Key, s => s.Value);
                if (Path.Combine(dataDir, LookFile) is var look && File.Exists(look) && File.ReadAllText(look).Trim() is var name && Looks.Contains(name)) Look = name;
            }
            catch (Exception e) when (e is JsonException or IOException or UnauthorizedAccessException) { Program.Log($"The places of the bosses are not used: {e.Message}"); }
        }
    }

    /// <summary>
    /// A square of this size around a boss, turned like the ground he stands on. Most of these places are platforms or halls, so the box around everything one can walk to without passing a
    /// narrow spot shows how it lies. Where that says nothing it is turned like the boss himself.
    /// </summary>
    public static Shape Square(int map, double x, double y, double z, double face, double half)
    {
        const int Step = 100, Narrow = 3;
        (int X, int Y)[] Beside = [(1, 0), (1, 1), (0, 1), (-1, 1), (-1, 0), (-1, -1), (0, -1), (1, -1)];
        var usual = new Shape(x, y, 0, half, half, face);
        if (Walkways.On(map) is not { } ground) return usual;
        int far = (int)(half * 1.7 / Step);
        var free = new HashSet<(int, int)>();
        for (int i = -far; i <= far; i++) for (int k = -far; k <= far; k++) if (i * i + k * k <= far * far && ground.Has(x + i * Step, y + k * Step, z)) free.Add((i, k));
        // Without its rim, so that a door or a bridge is no longer part of it
        var inner = free;
        for (int n = 0; n < Narrow; n++) inner = [.. inner.Where(p => Beside.All(b => inner.Contains((p.Item1 + b.X, p.Item2 + b.Y))))];
        if (inner.Count == 0) return usual;
        var room = new HashSet<(int X, int Y)>();
        Spread([inner.MinBy(p => p.Item1 * p.Item1 + p.Item2 * p.Item2)], (_, to) => inner.Contains(to) && room.Add(to));
        if (room.Count < 100) return usual;
        var (least, most, turn, middle) = (double.PositiveInfinity, 0.0, 0.0, (X: 0.0, Y: 0.0));
        for (int angle = 0; angle < 90; angle += 2)
        {
            var (sin, cos) = Math.SinCos(angle * Math.PI / 180);
            double[] along = [.. room.Select(p => p.X * cos + p.Y * sin).Order()], across = [.. room.Select(p => p.Y * cos - p.X * sin).Order()];
            // Its last two in a hundred on each side are corners of something else
            int cut = room.Count / 50;
            double a = along[cut], b = along[^(cut + 1)], c = across[cut], d = across[^(cut + 1)], area = (b - a) * (d - c);
            most = Math.Max(most, area);
            if (area >= least) continue;
            (least, turn, middle) = (area, angle, ((a + b) / 2 * cos - (c + d) / 2 * sin, (a + b) / 2 * sin + (c + d) / 2 * cos));
        }
        if (least > most * 0.9) return usual; // round, or too large to see its sides
        double off = Math.Sqrt(middle.X * middle.X + middle.Y * middle.Y) * Step;
        return off <= half * 0.4 ? new(x + middle.X * Step, y + middle.Y * Step, 0, half, half, turn) : usual with { Turn = turn };
    }

    /// <summary>In the open, or where the ground is not known. The last one is a little less than the leash of a boss.</summary>
    public const double Usual = 3500, Most = 5500;
    const double Least = 1000;
    /// <summary>What players of the original have said so far, in metres.</summary>
    static readonly OwnNumbers Kept = new("arenas.json", Least / 100, Most / 100, new() { [184] = 35, [199] = 20, [205] = 20, [5665] = 40, [9008] = 30 }); // Zi Sanqian, Li Xiaotang, Tongpi, Mengdu, Gui Langjun
    static readonly ConcurrentDictionary<(int Map, int X, int Y), double> Known = [];

    public static void Open(string dataDir) { Kept.Open(dataDir); OpenShapes(dataDir); }
    public static bool Fits(double metres) => Kept.Fits(metres);
    public static void Set(int tid, double metres) => Kept.Set(tid, metres);

    /// <summary>How far it reaches around the place where the boss stands at the beginning.</summary>
    public static double Of(int tid, int map, double x, double y, double z) =>
        Kept.Of(tid) * 100 ?? Known.GetOrAdd((map, (int)x, (int)y), _ => Measure([.. Floor.Around(map, x, y, z, 6300)], x, y, z));

    const int Cell = 100, Bucket = 300, Near = 290, Climb = 140, Far = 60, First = 22, Last = 52; // the last three in cells

    /// <summary>
    /// The ground as a net of points two to four metres apart. From the boss outwards: which part of a circle around him can be walked through? Where that is hardly more than half and less
    /// than a little closer or farther out, his place ends. If it only gets less and less, it ends where most of the circle runs through walls.
    /// </summary>
    internal static double Measure((int X, int Y, int Z)[] spots, double x, double y, double z)
    {
        var net = spots.ToLookup(s => ((int)Math.Floor(s.X / (double)Bucket), (int)Math.Floor(s.Y / (double)Bucket)));
        double? Height(int gx, int gy, double from, double reach)
        {
            double px = x + gx * Cell, py = y + gy * Cell;
            var (cx, cy) = ((int)Math.Floor(px / Bucket), (int)Math.Floor(py / Bucket));
            double best = Near * Near;
            double? found = null;
            for (int i = -1; i <= 1; i++)
                for (int k = -1; k <= 1; k++)
                    foreach (var s in net[(cx + i, cy + k)])
                        if (Math.Abs(s.Z - from) <= reach && (s.X - px) * (s.X - px) + (s.Y - py) * (s.Y - py) is var off && off < best) (best, found) = (off, s.Z);
            return found;
        }
        if (Height(0, 0, z, 300) is not { } ground) return Usual;
        // Everything one can walk to
        var all = new Dictionary<(int X, int Y), double> { [(0, 0)] = ground };
        Spread([(0, 0)], (from, to) =>
        {
            if (all.ContainsKey(to) || to.X * to.X + to.Y * to.Y > Far * Far || Height(to.X, to.Y, all[from], Climb) is not { } h) return false;
            all[to] = h;
            return true;
        });
        // How many metres of each circle lead on, seen from what can be reached without leaving it
        var open = new SortedDictionary<int, double>();
        var inside = new HashSet<(int X, int Y)> { (0, 0) };
        for (int r = First - 6; r <= Last + 6; r += 2)
        {
            Spread([.. inside], (_, to) => all.ContainsKey(to) && to.X * to.X + to.Y * to.Y <= r * r && inside.Add(to));
            int ways = 0;
            for (int a = 0; a < 360; a++)
            {
                var (cos, sin) = (Math.Cos(a * Math.PI / 180), Math.Sin(a * Math.PI / 180));
                if (inside.Contains(((int)Math.Round((r - 1) * cos), (int)Math.Round((r - 1) * sin))) && all.ContainsKey(((int)Math.Round((r + 1) * cos), (int)Math.Round((r + 1) * sin)))) ways++;
            }
            open[r] = ways / 360.0;
        }
        bool Narrow(int r) => open[r] <= 0.55;
        double Length(int r) => open[r] * r;
        int[] rings = [.. open.Keys.Where(r => r is >= First and <= Last)];
        foreach (int r in rings)
            if (Narrow(r) && open.Keys.Where(o => o >= First - 2 && Math.Abs(o - r) <= 4).All(o => Length(r) <= Length(o) * 1.03)) return (r + 1) * Cell;
        return rings.Where(r => open[r] <= 0.4).Select(r => (r + 1.0) * Cell).FirstOrDefault(Usual);

    }

    /// <summary>From one point to the next, wherever that is allowed.</summary>
    static void Spread(IEnumerable<(int X, int Y)> from, Func<(int X, int Y), (int X, int Y), bool> takes)
    {
        var next = new Queue<(int X, int Y)>(from);
        while (next.TryDequeue(out var at))
            foreach (var (dx, dy) in ((int, int)[])[(1, 0), (-1, 0), (0, 1), (0, -1)])
                if (takes(at, (at.X + dx, at.Y + dy))) next.Enqueue((at.X + dx, at.Y + dy));
    }
}
