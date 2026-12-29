using System.Buffers.Binary;
using System.IO.Compression;

namespace CloudriseReborn;

/// <summary>
/// Where one can walk around the enemies: a point every 50 units with its exact height, from the client's heights (<see cref="HeightMap.Around"/>). What is not in it is a
/// rock, a wall, a fence or a cliff. So an enemy goes around those, as in the client the figure would get stuck there while the server believes it is on its way.
/// walk.bin, packed: per map i32 number, i32 squares, then for each i32 x, i32 y (of 16 points) and 16 * 16 i16, the height in tens, the lowest number for none.
/// </summary>
sealed class Walkways
{
    public const string File = "walk.bin";
    const int Grid = HeightMap.Grid, Side = 16, Tens = 10;
    const double Step = 60;      // what a figure climbs from one point to the next, the client's 50 and a little for the rounding
    const int MostSteps = 2500, FewSteps = 600; // a longer search is not worth it (10 ms), and even less towards a place where it does not know the ground

    readonly Dictionary<(int, int), List<short[]>> _squares = [];
    public int Count { get; private set; }

    static readonly Lazy<Dictionary<int, Walkways>> Maps = new(() =>
    {
        try { return Content.Bytes(File) is { } b ? Read(b) : []; }
        catch (Exception e) when (e is IOException or InvalidDataException or ArgumentException) { Program.Log("The ways around the enemies cannot be read: " + e.Message); return []; }
    });
    /// <summary>Only for the self-test.</summary>
    internal static readonly System.Collections.Concurrent.ConcurrentDictionary<int, Walkways> Others = [];
    public static Walkways? On(int map) => (Others.TryGetValue(map, out var made) ? made : null) ?? Maps.Value.GetValueOrDefault(map);

    static int Down(int v, int by) => v >= 0 ? v / by : -((-v + by - 1) / by);

    public void Add(int x, int y, int z)
    {
        int gx = Down(x, Grid), gy = Down(y, Grid), cx = Down(gx, Side), cy = Down(gy, Side), at = (gy - cy * Side) * Side + gx - cx * Side;
        var here = _squares.TryGetValue((cx, cy), out var known) ? known : _squares[(cx, cy)] = [];
        short height = (short)Math.Clamp(z / Tens, short.MinValue + 1, short.MaxValue);
        if (here.Any(s => s[at] == height)) return;
        // Another storey gets a square of its own.
        var free = here.Find(s => s[at] == short.MinValue);
        if (free is null) { here.Add(free = new short[Side * Side]); Array.Fill(free, short.MinValue); }
        free[at] = height;
        Count++;
    }

    /// <summary>The height of a point of the grid that is closest to a height. Null if nobody can stand there.</summary>
    int? Point(int gx, int gy, double z, double reach)
    {
        int cx = Down(gx, Side), cy = Down(gy, Side), at = (gy - cy * Side) * Side + gx - cx * Side;
        if (!_squares.TryGetValue((cx, cy), out var here)) return null;
        int? best = null;
        foreach (var s in here) if (s[at] != short.MinValue && Math.Abs(s[at] * Tens - z) is var off && off <= reach) (best, reach) = (s[at] * Tens, off);
        return best;
    }

    static int Near(double v) => (int)Math.Round(v / Grid);

    /// <summary>The height of the ground at a place, between the points around it. Null if it is not known.</summary>
    public double? At(double x, double y, double z)
    {
        const double Reach = 150;
        int gx = (int)Math.Floor(x / Grid), gy = (int)Math.Floor(y / Grid);
        double px = x / Grid - gx, py = y / Grid - gy, sum = 0, weight = 0;
        for (int i = 0; i <= 1; i++)
            for (int k = 0; k <= 1; k++)
                if (Point(gx + i, gy + k, z, Reach) is { } height)
                {
                    double w = (i == 0 ? 1 - px : px) * (k == 0 ? 1 - py : py) + 1e-6;
                    (sum, weight) = (sum + w * height, weight + w);
                }
        return weight > 0.2 ? sum / weight : null;
    }

    /// <summary>The exact height of the point that is closest to a place, never between two. Null if nobody can stand there.</summary>
    public double? Top(double x, double y, double z) => Point(Near(x), Near(y), z, 150);

    /// <summary>Whether somebody can stand here, as far as it is known.</summary>
    public bool Has(double x, double y, double z) => Point(Near(x), Near(y), z, 150) is not null;

    /// <summary>Whether there is ground on all sides. A figure is wider than a point, close to a rock it gets caught on the corner.</summary>
    bool IsRoomy(int gx, int gy, double z)
    {
        for (int i = -1; i <= 1; i++) for (int k = -1; k <= 1; k++) if ((i != 0 || k != 0) && Point(gx + i, gy + k, z, Step) is null) return false;
        return true;
    }

    /// <summary>Whether one can walk straight from one place to the other.</summary>
    /// <param name="roomy">Only where there is ground on all sides.</param>
    public bool IsStraight(double ax, double ay, double az, double bx, double by, bool roomy = false)
    {
        double way = Math.Sqrt((bx - ax) * (bx - ax) + (by - ay) * (by - ay));
        double z = Point(Near(ax), Near(ay), az, 150) ?? az;
        int steps = Math.Max(1, (int)(way / (Grid / 2.0)));
        var (lx, ly) = (Near(ax), Near(ay));
        for (int i = 1; i <= steps; i++)
        {
            int gx = Near(ax + (bx - ax) * i / steps), gy = Near(ay + (by - ay) * i / steps);
            if (gx == lx && gy == ly) continue;
            if (Point(gx, gy, z, Step) is not { } next || roomy && !IsRoomy(gx, gy, next)) return false;
            (lx, ly, z) = (gx, gy, next);
        }
        return true;
    }

    /// <summary>
    /// How much of a straight way somebody can leap or charge before he would leave the ground: the part up to the last point he can stand on. A gap no wider than a
    /// stair or a railing does not stop him, a wall or a cliff does. All of it if the ground is not known where he starts.
    /// </summary>
    public double Clear(double ax, double ay, double az, double bx, double by)
    {
        const double Gap = 160;
        if (Point(Near(ax), Near(ay), az, 150) is not { } z) return 1;
        double way = Math.Sqrt((bx - ax) * (bx - ax) + (by - ay) * (by - ay)), good = 0;
        for (double at = Grid / 2.0; at < way + Grid / 2.0; at += Grid / 2.0)
        {
            double here = Math.Min(at, way), part = here / way;
            if (Point(Near(ax + (bx - ax) * part), Near(ay + (by - ay) * part), z, Step + (here - good)) is { } next) (good, z) = (here, next);
            else if (here - good > Gap) break;
        }
        return way < 1 ? 1 : good / way;
    }

    /// <summary>
    /// The corners of a way around what stands between two places, the last one is the goal. Where nobody gets to the goal it ends as close to it
    /// as one can come, and is empty for somebody who is there already. Null if it knows nothing of the ground here or there.
    /// </summary>
    public List<(double X, double Y, double Z)>? Route(double ax, double ay, double az, double bx, double by, double bz)
    {
        var start = (X: Near(ax), Y: Near(ay));
        var goal = (X: Near(bx), Y: Near(by));
        if (Point(start.X, start.Y, az, 150) is not { } sz) return null;
        bool sure = Point(goal.X, goal.Y, bz, 150) is not null; // of the ground at the goal
        var open = new PriorityQueue<(int X, int Y, int Z), double>();
        var from = new Dictionary<(int X, int Y, int Z), (int X, int Y, int Z)>();
        var cost = new Dictionary<(int X, int Y, int Z), double>();
        var roomy = new Dictionary<(int X, int Y, int Z), bool>();
        double Left((int X, int Y, int Z) p) => Math.Sqrt((p.X - goal.X) * (double)(p.X - goal.X) + (p.Y - goal.Y) * (double)(p.Y - goal.Y));
        var first = (start.X, start.Y, sz);
        cost[first] = 0;
        open.Enqueue(first, 0);
        var best = first;
        double close = Left(first);
        int steps = 0;
        while (open.TryDequeue(out var p, out _) && ++steps <= (sure ? MostSteps : FewSteps))
        {
            double left = Left(p);
            if (left < close) (best, close) = (p, left);
            if (left < 1.5 && Math.Abs(p.Z - bz) < 200) break;
            for (int i = -1; i <= 1; i++)
                for (int k = -1; k <= 1; k++)
                {
                    if (i == 0 && k == 0 || Point(p.X + i, p.Y + k, p.Z, Step) is not { } z) continue;
                    // Not through the corner of a wall.
                    if (i != 0 && k != 0 && (Point(p.X + i, p.Y, p.Z, Step) is null || Point(p.X, p.Y + k, p.Z, Step) is null)) continue;
                    var next = (p.X + i, p.Y + k, z);
                    if (!roomy.TryGetValue(next, out bool room)) roomy[next] = room = IsRoomy(next.Item1, next.Item2, z);
                    double far = cost[p] + (i != 0 && k != 0 ? 1.41421 : 1) + (room ? 0 : 1);
                    if (cost.TryGetValue(next, out double known) && known <= far) continue;
                    (cost[next], from[next]) = (far, p);
                    open.Enqueue(next, far + Left(next));
                }
        }
        if (best == first) return sure ? [] : null;
        var all = new List<(int X, int Y, int Z)> { best };
        while (from.TryGetValue(all[^1], out var before)) all.Add(before);
        all.Reverse();
        // Only where it has to turn: from each corner on to the farthest point it can walk to straight.
        var corners = new List<(double X, double Y, double Z)>();
        for (int at = 0; at < all.Count - 1;)
        {
            int Farthest(int end, bool room)
            {
                for (int far = end; far > at + 1; far = at + (far - at) / 2 is var half && half > at + 1 ? Math.Min(far - 1, Math.Max(half, far - 8)) : at + 1)
                    if (IsStraight(all[at].X * Grid, all[at].Y * Grid, all[at].Z, all[far].X * Grid, all[far].Y * Grid, room)) return far;
                return at + 1;
            }
            int to = Farthest(all.Count - 1, true);
            if (to == at + 1) to = Farthest(Math.Min(all.Count - 1, at + 8), false); // a narrow place
            corners.Add((all[to].X * Grid, all[to].Y * Grid, all[to].Z));
            at = to;
        }
        if (close < 1.5) corners[^1] = (bx, by, At(bx, by, bz) ?? bz);
        return corners;
    }

    public static Dictionary<int, Walkways> Read(byte[] packed)
    {
        using var open = new MemoryStream();
        using (var z = new GZipStream(new MemoryStream(packed), CompressionMode.Decompress)) z.CopyTo(open);
        var b = open.GetBuffer().AsSpan(0, (int)open.Length);
        var all = new Dictionary<int, Walkways>();
        int at = 0;
        while (at < b.Length)
        {
            if (b.Length - at < 8) throw new InvalidDataException("the file is cut off");
            int map = BinaryPrimitives.ReadInt32LittleEndian(b[at..]), count = BinaryPrimitives.ReadInt32LittleEndian(b[(at + 4)..]);
            at += 8;
            const int Size = 8 + Side * Side * 2;
            if (count < 0 || count > (b.Length - at) / Size) throw new InvalidDataException("the file is cut off");
            var ways = all[map] = new();
            for (int i = 0; i < count; i++, at += Size)
            {
                var square = new short[Side * Side];
                for (int k = 0; k < square.Length; k++) if ((square[k] = BinaryPrimitives.ReadInt16LittleEndian(b[(at + 8 + k * 2)..])) != short.MinValue) ways.Count++;
                var key = (BinaryPrimitives.ReadInt32LittleEndian(b[at..]), BinaryPrimitives.ReadInt32LittleEndian(b[(at + 4)..]));
                (ways._squares.TryGetValue(key, out var here) ? here : ways._squares[key] = []).Add(square);
            }
        }
        return all;
    }

    public static byte[] Write(IEnumerable<(int Map, Walkways Ways)> maps)
    {
        using var s = new MemoryStream();
        using (var z = new GZipStream(s, CompressionLevel.Optimal))
        {
            Span<byte> b = stackalloc byte[8 + Side * Side * 2];
            foreach (var (map, ways) in maps)
            {
                BinaryPrimitives.WriteInt32LittleEndian(b, map);
                BinaryPrimitives.WriteInt32LittleEndian(b[4..], ways._squares.Values.Sum(v => v.Count));
                z.Write(b[..8]);
                foreach (var ((x, y), here) in ways._squares)
                    foreach (var square in here)
                    {
                        BinaryPrimitives.WriteInt32LittleEndian(b, x);
                        BinaryPrimitives.WriteInt32LittleEndian(b[4..], y);
                        for (int k = 0; k < square.Length; k++) BinaryPrimitives.WriteInt16LittleEndian(b[(8 + k * 2)..], square[k]);
                        z.Write(b);
                    }
            }
        }
        return s.ToArray();
    }
}
