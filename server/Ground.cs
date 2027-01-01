using System.Buffers.Binary;

namespace CloudriseReborn;

/// <summary>
/// Spots of a map one can stand on: the nodes of the client's waypoint net, asset/hmaps/&lt;map&gt;/waypoints.graph.
/// Checked against the known places of NPCs: the heights fit within about ten units.
/// </summary>
sealed partial class Ground
{
    readonly (float X, float Y, float Z)[] _nodes;
    public (float X, float Y, float Z)[] Spots => _nodes;
    readonly int[][] _links; // per node the ones next to it

    /// <summary>
    /// graph: u32, u32 nodes, u32 edges, 8 bytes, u16; per node u32; u16; per edge u32; u16; then per node: u16 cell x, y, u16 height,
    /// 6 bytes, u16 count, that many u32, the numbers of its edges. Every edge is named by two nodes. The height is signed. info: 9 bytes, then the origin as float x, y. A cell is 25 units, a height step 10.
    /// </summary>
    public Ground(byte[] info, byte[] graph)
    {
        float x0 = BinaryPrimitives.ReadSingleLittleEndian(info.AsSpan(9)), y0 = BinaryPrimitives.ReadSingleLittleEndian(info.AsSpan(13));
        int U16(int at) => BinaryPrimitives.ReadUInt16LittleEndian(graph.AsSpan(at));
        int nodes = BinaryPrimitives.ReadInt32LittleEndian(graph.AsSpan(4)), edges = BinaryPrimitives.ReadInt32LittleEndian(graph.AsSpan(8));
        int p = 26 + 4 * nodes + 4 * edges;
        _nodes = new (float, float, float)[nodes];
        var ends = new (int First, int Second)[edges];
        Array.Fill(ends, (-1, -1));
        for (int i = 0; i < nodes; i++)
        {
            _nodes[i] = (x0 + U16(p) * 25, y0 + U16(p + 2) * 25, (short)U16(p + 4) * 10);
            int count = U16(p + 12);
            for (int k = 0; k < count; k++)
                if (BinaryPrimitives.ReadUInt32LittleEndian(graph.AsSpan(p + 14 + 4 * k)) is var edge && edge < edges)
                    ends[edge] = ends[edge].First < 0 ? (i, -1) : (ends[edge].First, i);
            p += 14 + 4 * count;
        }
        var links = new List<int>[nodes];
        for (int i = 0; i < nodes; i++) links[i] = [];
        foreach (var (first, second) in ends)
            if (second >= 0) { links[first].Add(second); links[second].Add(first); }
        _links = [.. links.Select(l => l.ToArray())];
    }

    /// <summary>Every spot one can walk to from a place and how far that is, the closest first. Empty if the place is not on the net.</summary>
    public List<(float[] At, double Far)> Around(float[] from, double farthest)
    {
        var all = new List<(float[], double)>();
        int start = Nearest(from);
        if (start < 0 || Off(_nodes[start], from) > 1000) return all;
        var next = new PriorityQueue<int, double>();
        var done = new HashSet<int>();
        next.Enqueue(start, 0);
        while (next.TryDequeue(out int at, out double far))
        {
            if (!done.Add(at)) continue;
            var a = _nodes[at];
            all.Add(([a.X, a.Y, a.Z], far));
            foreach (int to in _links[at])
            {
                var b = _nodes[to];
                double way = far + Math.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y) + (a.Z - b.Z) * (a.Z - b.Z));
                if (way <= farthest && !done.Contains(to)) next.Enqueue(to, way);
            }
        }
        return all;
    }

    /// <summary>Places to stand around a spot of the net: its neighbours, and the middles between spots that are connected without a real slope.</summary>
    public IEnumerable<float[]> Room(float[] from, double farthest)
    {
        foreach (var (at, _) in Around(from, farthest))
        {
            yield return at;
            var a = _nodes[Nearest(at)];
            foreach (int to in _links[Nearest(at)])
            {
                var b = _nodes[to];
                if (Math.Abs(a.Z - b.Z) <= 0.3 * Math.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y))) yield return [(a.X + b.X) / 2, (a.Y + b.Y) / 2, (a.Z + b.Z) / 2];
            }
        }
    }

    /// <summary>Every way that leads to one place without a slope steeper than allowed. The net itself also runs over cliffs.</summary>
    public sealed class Ways(Ground ground, float[] origin, double[] far, int[] next)
    {
        public float[] Origin => origin;
        int Spot(float[] at) => ground.Nearest(at) is var n && n >= 0 && Off(ground._nodes[n], at) <= 1000 ? n : -1;
        /// <summary>How far one walks from there, infinite if no way leads here.</summary>
        public double Farness(float[] at) => Spot(at) is >= 0 and var n ? far[n] : double.PositiveInfinity;
        /// <summary>The spots on the way from there to here. Null if there is none.</summary>
        public float[][]? From(float[] at)
        {
            if (Spot(at) is not (>= 0 and var n) || double.IsInfinity(far[n])) return null;
            var path = new List<float[]>();
            for (; n >= 0; n = next[n]) path.Add([ground._nodes[n].X, ground._nodes[n].Y, ground._nodes[n].Z]);
            return [.. path];
        }
        public IEnumerable<(float[] At, double Far)> All() => Enumerable.Range(0, far.Length).Where(n => !double.IsInfinity(far[n])).Select(n => (new[] { ground._nodes[n].X, ground._nodes[n].Y, ground._nodes[n].Z }, far[n]));
    }

    int[]? _islands;

    /// <summary>Whether one can walk from one place to the other. Null if one of them is not on the net.</summary>
    public bool? Joins(float[] a, float[] b)
    {
        if (!Has(a) || !Has(b)) return null;
        if (_islands is null)
        {
            _islands = new int[_nodes.Length];
            int count = 0;
            var open = new Stack<int>();
            for (int i = 0; i < _nodes.Length; i++)
            {
                if (_islands[i] != 0) continue;
                _islands[i] = ++count;
                open.Push(i);
                while (open.TryPop(out int at)) foreach (int to in _links[at]) if (_islands[to] == 0) { _islands[to] = count; open.Push(to); }
            }
        }
        return _islands[Nearest(a)] == _islands[Nearest(b)];
    }

    /// <summary>Whether a place stands on the net itself, not only somewhere near it.</summary>
    public bool Has(float[] at) => Nearest(at) is >= 0 and var n && Off(_nodes[n], at) <= 350;

    static double Off((float X, float Y, float Z) n, float[] at) => Math.Abs(n.X - at[0]) + Math.Abs(n.Y - at[1]) + Math.Abs(n.Z - at[2]);
    const int Square = 800;
    Dictionary<(int, int), List<int>>? _squares; // the nodes by place, made when first asked for
    (int X, int Y) _low, _high;

    int Nearest(float[] at)
    {
        if (_nodes.Length == 0) return -1;
        static int In(float v) => (int)MathF.Floor(v / Square);
        if (_squares is null)
        {
            _squares = [];
            for (int i = 0; i < _nodes.Length; i++)
                (_squares.TryGetValue((In(_nodes[i].X), In(_nodes[i].Y)), out var here) ? here : _squares[(In(_nodes[i].X), In(_nodes[i].Y))] = []).Add(i);
            (_low, _high) = ((_squares.Keys.Min(k => k.Item1), _squares.Keys.Min(k => k.Item2)), (_squares.Keys.Max(k => k.Item1), _squares.Keys.Max(k => k.Item2)));
        }
        var (cx, cy) = (In(at[0]), In(at[1]));
        int best = -1, farthest = new[] { cx - _low.X, _high.X - cx, cy - _low.Y, _high.Y - cy }.Max();
        double least = double.MaxValue;
        // Outwards in rings, until the next one cannot hold anything closer
        for (int ring = 0; ring <= farthest && (ring - 1) * (double)Square < least; ring++)
            for (int x = cx - ring; x <= cx + ring; x++)
                for (int y = cy - ring; y <= cy + ring; y += x == cx - ring || x == cx + ring || ring == 0 ? 1 : 2 * ring)
                    if (_squares.TryGetValue((x, y), out var here))
                        foreach (int i in here)
                            if (Off(_nodes[i], at) is var off && (off < least || off == least && i < best)) (best, least) = (i, off);
        return best;
    }

    /// <summary>All ways to a place, see <see cref="Ways"/>. Null if the place is not on the net.</summary>
    public Ways? WaysFrom(float[] origin, double steepest)
    {
        int start = Nearest(origin);
        if (start < 0 || Off(_nodes[start], origin) > 1000) return null;
        var far = new double[_nodes.Length];
        var next = new int[_nodes.Length];
        Array.Fill(far, double.PositiveInfinity);
        Array.Fill(next, -1);
        far[start] = 0;
        var open = new PriorityQueue<int, double>();
        open.Enqueue(start, 0);
        while (open.TryDequeue(out int at, out double way))
        {
            if (way > far[at]) continue;
            var a = _nodes[at];
            foreach (int to in _links[at])
            {
                var b = _nodes[to];
                double flat = Math.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y)), up = Math.Abs(a.Z - b.Z);
                if (up > flat * steepest || way + Math.Sqrt(flat * flat + up * up) is var sum && sum >= far[to]) continue;
                (far[to], next[to]) = (sum, at);
                open.Enqueue(to, sum);
            }
        }
        return new(this, origin, far, next);
    }

    /// <summary>A point whose height is not known, with the height of the closest spot. The direction is 0. Null if there is none nearby.</summary>
    public float[]? At(float x, float y)
    {
        var n = _nodes.MinBy(n => (n.X - x) * (n.X - x) + (n.Y - y) * (n.Y - y));
        return Math.Abs(n.X - x) < 500 && Math.Abs(n.Y - y) < 500 ? [x, y, n.Z, 0] : null;
    }

    /// <summary>The spot of the net closest to a place, whatever its height. Unlike <see cref="At"/> one can stand there for certain. Null if there is none nearby.</summary>
    public float[]? SpotAt(float x, float y)
    {
        var n = _nodes.MinBy(n => (n.X - x) * (n.X - x) + (n.Y - y) * (n.Y - y));
        return Math.Abs(n.X - x) < 500 && Math.Abs(n.Y - y) < 500 ? [n.X, n.Y, n.Z] : null;
    }

    /// <summary>The spot closest to the wanted distance and direction from a place, on about the same height. Null if there is none nearby.</summary>
    public float[]? Near(float[] at, double distance, double angle, float[]? taken = null)
    {
        double x = at[0] + distance * Math.Cos(angle), y = at[1] + distance * Math.Sin(angle), best = double.MaxValue;
        (float X, float Y, float Z)? found = null;
        foreach (var n in _nodes)
        {
            double fromAt = Math.Sqrt((n.X - at[0]) * (n.X - at[0]) + (n.Y - at[1]) * (n.Y - at[1])), up = Math.Abs(n.Z - at[2]);
            if (fromAt < 200 || fromAt > distance * 3 || up > 100 + fromAt * 0.6) continue;
            if (taken is not null && Math.Sqrt((n.X - taken[0]) * (n.X - taken[0]) + (n.Y - taken[1]) * (n.Y - taken[1])) < 150) continue;
            double way = Math.Sqrt((n.X - x) * (n.X - x) + (n.Y - y) * (n.Y - y)) + up;
            if (way < best) (best, found) = (way, n);
        }
        return found is { } f ? [f.X, f.Y, f.Z] : null;
    }
}
