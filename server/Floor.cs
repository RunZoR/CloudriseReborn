using System.Buffers.Binary;

namespace CloudriseReborn;

/// <summary>
/// How high the ground is, for enemies on their way. The client takes over the height the server names. When a figure sets off it looks for the floor 50 units
/// up and down from there, and without one it falls instead of walking.
/// The spots come from the client's waypoint net (see <see cref="Ground"/>), around the enemies also from its exact heights (<see cref="HeightMap"/>).
/// They are written to ground.bin: per map i32 number, i32 spots, then i32 x, y, z for each.
/// </summary>
static class Floor
{
    public const string File = "ground.bin";
    const int Cell = 400;
    const double Climb = 300; // how far the ground may be from the height somebody has. Beyond that it is another storey
    static readonly Lazy<Dictionary<int, Spots>> Maps = new(() =>
    {
        try { return Content.Bytes(File) is { } b ? Read(b) : []; }
        catch (Exception e) when (e is IOException or InvalidDataException or ArgumentException) { Program.Log("The heights of the ground cannot be read: " + e.Message); return []; }
    });

    static (int, int) In(double x, double y) => ((int)Math.Floor(x / Cell), (int)Math.Floor(y / Cell));

    /// <summary>The known heights of a map, sorted into squares.</summary>
    public sealed class Spots
    {
        readonly Dictionary<(int, int), List<(int X, int Y, int Z)>> _in = [];
        public int Count { get; private set; }
        public IEnumerable<(int X, int Y, int Z)> All => _in.Values.SelectMany(s => s);

        public void Add(int x, int y, int z)
        {
            var at = In(x, y);
            (_in.TryGetValue(at, out var here) ? here : _in[at] = []).Add((x, y, z));
            Count++;
        }

        public IEnumerable<(int X, int Y, int Z)> Around(double x, double y, double z, double far)
        {
            var ((ax, ay), (bx, by)) = (In(x - far, y - far), In(x + far, y + far));
            var near = new List<(double Way, (int, int, int) At)>();
            for (int cx = ax; cx <= bx; cx++)
                for (int cy = ay; cy <= by; cy++)
                    if (_in.TryGetValue((cx, cy), out var here))
                        foreach (var s in here)
                            if (Math.Sqrt((s.X - x) * (s.X - x) + (s.Y - y) * (s.Y - y)) is var way && way <= far && Math.Abs(s.Z - z) <= 100 + way / 2) near.Add((way, s));
            return near.OrderBy(n => n.Way).Select(n => n.At);
        }

        /// <summary>Whether there is ground so near, at any height.</summary>
        public bool HasNear(double x, double y, double far)
        {
            var ((ax, ay), (bx, by)) = (In(x - far, y - far), In(x + far, y + far));
            for (int cx = ax; cx <= bx; cx++)
                for (int cy = ay; cy <= by; cy++)
                    if (_in.TryGetValue((cx, cy), out var here) && here.Any(s => (s.X - x) * (s.X - x) + (s.Y - y) * (s.Y - y) < far * far)) return true;
            return false;
        }

        /// <summary>The height of a place, about as high as somebody is there. Null without a spot nearby.</summary>
        public double? At(double x, double y, double z)
        {
            var (cx, cy) = In(x, y);
            var near = new List<(double Off, int Z)>();
            for (int i = -1; i <= 1; i++)
                for (int k = -1; k <= 1; k++)
                    if (_in.TryGetValue((cx + i, cy + k), out var here))
                        foreach (var s in here)
                            if (Math.Abs(s.Z - z) <= Climb && (s.X - x) * (s.X - x) + (s.Y - y) * (s.Y - y) is var off && off < Cell * Cell) near.Add((Math.Sqrt(off), s.Z));
            if (near.Count == 0) return null;
            // One spot tells on which floor this is, then only those count that one can walk to from there. Otherwise the edge of a terrace would be a slope.
            var first = near.MinBy(n => n.Off + Math.Abs(n.Z - z));
            double sum = 0, weight = 0;
            foreach (var (off, height) in near.Where(n => Math.Abs(n.Z - first.Z) <= 30 + n.Off + first.Off).OrderBy(n => n.Off).Take(4)) { double w = 1 / (off * off + 100); sum += height * w; weight += w; }
            return sum / weight;
        }
    }

    public static Dictionary<int, Spots> Read(byte[] b)
    {
        var all = new Dictionary<int, Spots>();
        int at = 0;
        int Next() { int v = BinaryPrimitives.ReadInt32LittleEndian(b.AsSpan(at)); at += 4; return v; }
        while (at < b.Length)
        {
            int map = Next(), count = Next();
            if (count < 0 || count > (b.Length - at) / 12) throw new InvalidDataException("the file is cut off");
            var spots = all[map] = new();
            for (int i = 0; i < count; i++) spots.Add(Next(), Next(), Next());
        }
        return all;
    }

    public static byte[] Write(IEnumerable<(int Map, Spots Spots)> maps)
    {
        using var s = new MemoryStream();
        Span<byte> b = stackalloc byte[12];
        foreach (var (map, spots) in maps)
        {
            BinaryPrimitives.WriteInt32LittleEndian(b, map);
            BinaryPrimitives.WriteInt32LittleEndian(b[4..], spots.Count);
            s.Write(b[..8]);
            foreach (var (x, y, z) in spots.All)
            {
                BinaryPrimitives.WriteInt32LittleEndian(b, x);
                BinaryPrimitives.WriteInt32LittleEndian(b[4..], y);
                BinaryPrimitives.WriteInt32LittleEndian(b[8..], z);
                s.Write(b);
            }
        }
        return s.ToArray();
    }

    /// <summary>
    /// Adds exact heights where the ones known so far would be wrong. First few that are far apart, then those in between, so an even slope needs hardly any.
    /// </summary>
    public static int Refine(Spots spots, IReadOnlyCollection<(int X, int Y, int Z)> exact, int grid)
    {
        const double Wrong = 12; // the exact ones come in steps of 10
        int before = spots.Count;
        foreach (int every in new[] { 4 * grid, 2 * grid, grid, grid, grid }) // three times the closest ones, because a new spot also moves the height of its neighbours
            foreach (var (x, y, z) in exact)
                if (x % every == 0 && y % every == 0 && !(spots.At(x, y, z) is { } known && Math.Abs(known - z) <= Wrong)) spots.Add(x, y, z);
        return spots.Count - before;
    }

    /// <summary>The known spots around a place, the closest first. None that is much higher or lower: that is another storey, or a cliff.</summary>
    public static IEnumerable<(int X, int Y, int Z)> Around(int map, double x, double y, double z, double far) => Maps.Value.TryGetValue(map, out var spots) ? spots.Around(x, y, z, far) : [];

    public static bool HasNear(int map, double x, double y, double far) => Maps.Value.TryGetValue(map, out var spots) && spots.HasNear(x, y, far);

    /// <summary>Whether there is ground inside of this rectangle, at any height.</summary>
    public static bool HasWithin(int map, double left, double bottom, double right, double top) => Maps.Value.TryGetValue(map, out var spots) && spots.All.Any(s => s.X >= left && s.X <= right && s.Y >= bottom && s.Y <= top);

    /// <summary>The lowest known ground of a map, null if none is known.</summary>
    public static double? Lowest(int map) => Maps.Value.TryGetValue(map, out var spots) && spots.Count > 0 ? spots.All.Min(s => s.Z) : null;

    /// <summary>The height of the ground at a place, about as high as somebody is there. Without a spot nearby it stays what it is.</summary>
    public static double At(int map, double x, double y, double z) => Walkways.On(map)?.At(x, y, z) ?? (Maps.Value.TryGetValue(map, out var spots) ? spots.At(x, y, z) : null) ?? z;

    /// <summary>
    /// The height at which the clients take somebody for standing on the ground. They keep it in layers of 10 units and round a height up to the next one (140166840):
    /// above the top layer a figure falls first, and below a thin floor, a square or a bridge, it is in the air for good and does not walk a step. So this is the
    /// middle of the top layer.
    /// </summary>
    public static double Stand(int map, double x, double y, double z) => Math.Ceiling(Math.Round(Walkways.On(map)?.Top(x, y, z) ?? At(map, x, y, z), 2) / Layer) * Layer - Layer / 2;
    const double Layer = 10;

    /// <summary>
    /// The client names its own height in whole layers as long as it stands on something. In the air it is any number. That is how the server knows whether a player has
    /// ground under the feet, also where it does not know the ground itself.
    /// </summary>
    public static bool Holds(double z) => Math.Abs(z / Layer - Math.Round(z / Layer)) < 0.001;
    /// <summary>The middle of the layer such a height is the top of, for the others who see the player walk.</summary>
    public static double Under(double z) => Math.Round(z / Layer) * Layer - Layer / 2;
}
