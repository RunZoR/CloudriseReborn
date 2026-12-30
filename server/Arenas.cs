using System.Collections.Concurrent;

namespace CloudriseReborn;

/// <summary>
/// How large the place of a boss fight is. Scripts of the original server closed it, nobody has them. Here it reaches from the boss to where the ground around him is narrowest: the edge of
/// his platform, the door of his hall, the bridge that leads there. Whoever remembers it better sets it in the window of the game master, and data/arenas.json keeps it by the number
/// of the boss, in metres.
/// </summary>
static class Arenas
{
    /// <summary>In the open, or where the ground is not known. The last one is a little less than the leash of a boss.</summary>
    public const double Usual = 3500, Most = 5500;
    const double Least = 1000;
    static readonly OwnNumbers Kept = new("arenas.json", Least / 100, Most / 100, []);
    static readonly ConcurrentDictionary<(int Map, int X, int Y), double> Known = [];

    public static void Open(string dataDir) => Kept.Open(dataDir);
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

        static void Spread(IEnumerable<(int X, int Y)> from, Func<(int X, int Y), (int X, int Y), bool> takes)
        {
            var next = new Queue<(int X, int Y)>(from);
            while (next.TryDequeue(out var at))
                foreach (var (dx, dy) in ((int, int)[])[(1, 0), (-1, 0), (0, 1), (0, -1)])
                    if (takes(at, (at.X + dx, at.Y + dy))) next.Enqueue((at.X + dx, at.Y + dy));
        }
    }
}
