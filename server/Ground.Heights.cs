namespace CloudriseReborn;

/// <summary>
/// A net made from the exact heights, for maps without a waypoint net and to check the places taken from one. Two spots are connected only if one can walk
/// straight from one to the other, a step higher than the client climbs is a wall.
/// </summary>
sealed partial class Ground
{
    public const int Mesh = 200;
    const int Step = 50, Climb = 50;

    Ground((float X, float Y, float Z)[] nodes, int[][] links) { _nodes = nodes; _links = links; }

    /// <summary>Everything one can walk to from these places without going farther than `far` from the first of them. Null if none stands on a floor.</summary>
    public static Ground? FromHeights(HeightMap heights, IEnumerable<float[]> places, double far)
    {
        const int Most = 60_000;
        var nodes = new List<(float X, float Y, float Z)>();
        var links = new List<List<int>>();
        var known = new Dictionary<(int, int, int), int>();
        var open = new Queue<int>();
        int Node(int x, int y, int z)
        {
            if (known.TryGetValue((x, y, z), out int n)) return n;
            known[(x, y, z)] = n = nodes.Count;
            nodes.Add((x, y, z));
            links.Add([]);
            open.Enqueue(n);
            return n;
        }
        foreach (var p in places)
        {
            int x = (int)Math.Round(p[0] / Mesh) * Mesh, y = (int)Math.Round(p[1] / Mesh) * Mesh;
            // The nearest crossing of the mesh with a floor at this height
            foreach (var (dx, dy) in new[] { (0, 0), (1, 0), (-1, 0), (0, 1), (0, -1), (1, 1), (-1, -1), (1, -1), (-1, 1) })
                if (heights.Floor(x + dx * Mesh, y + dy * Mesh, p[2], 200) is { } z) { Node(x + dx * Mesh, y + dy * Mesh, z); break; }
            while (open.Count > 0 && nodes.Count < Most)
            {
                int at = open.Dequeue();
                var a = nodes[at];
                if (Math.Abs(a.X - p[0]) > far || Math.Abs(a.Y - p[1]) > far) continue;
                for (int dx = -1; dx <= 1; dx++)
                    for (int dy = -1; dy <= 1; dy++)
                    {
                        if (dx == 0 && dy == 0) continue;
                        double z = a.Z;
                        for (int s = Step; s <= Mesh && !double.IsNaN(z); s += Step) z = heights.Floor(a.X + dx * s, a.Y + dy * s, z, Climb) is { } next ? next : double.NaN;
                        if (!double.IsNaN(z)) links[at].Add(Node((int)a.X + dx * Mesh, (int)a.Y + dy * Mesh, (int)z));
                    }
            }
            open.Clear();
        }
        return nodes.Count == 0 ? null : new([.. nodes], [.. links.Select(l => l.ToArray())]);
    }
}
