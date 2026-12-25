using System.Buffers.Binary;

namespace CloudriseReborn;

/// <summary>
/// Spots of a map one can stand on: the nodes of the client's waypoint net, asset/hmaps/&lt;map&gt;/waypoints.graph.
/// Checked against the known places of NPCs: the heights fit within about ten units.
/// </summary>
sealed class Ground
{
    readonly (float X, float Y, float Z)[] _nodes;

    /// <summary>
    /// graph: u32, u32 nodes, u32 edges, 8 bytes, u16; per node u32; u16; per edge u32; u16; then per node: u16 cell x, y, u16 height,
    /// 6 bytes, u16 count, that many u32. The height is signed. info: 9 bytes, then the origin as float x, y. A cell is 25 units, a height step 10.
    /// </summary>
    public Ground(byte[] info, byte[] graph)
    {
        float x0 = BinaryPrimitives.ReadSingleLittleEndian(info.AsSpan(9)), y0 = BinaryPrimitives.ReadSingleLittleEndian(info.AsSpan(13));
        int U16(int at) => BinaryPrimitives.ReadUInt16LittleEndian(graph.AsSpan(at));
        int nodes = BinaryPrimitives.ReadInt32LittleEndian(graph.AsSpan(4)), edges = BinaryPrimitives.ReadInt32LittleEndian(graph.AsSpan(8));
        int p = 26 + 4 * nodes + 4 * edges;
        _nodes = new (float, float, float)[nodes];
        for (int i = 0; i < nodes; i++)
        {
            _nodes[i] = (x0 + U16(p) * 25, y0 + U16(p + 2) * 25, (short)U16(p + 4) * 10);
            p += 14 + 4 * U16(p + 12);
        }
    }

    /// <summary>A point whose height is not known, with the height of the closest spot. The direction is 0. Null if there is none nearby.</summary>
    public float[]? At(float x, float y)
    {
        var n = _nodes.MinBy(n => (n.X - x) * (n.X - x) + (n.Y - y) * (n.Y - y));
        return Math.Abs(n.X - x) < 500 && Math.Abs(n.Y - y) < 500 ? [x, y, n.Z, 0] : null;
    }

    /// <summary>The spot closest to the wanted distance and direction from a place, on about the same height. Null if there is none nearby.</summary>
    public float[]? Near(float[] at, double distance, double angle)
    {
        double x = at[0] + distance * Math.Cos(angle), y = at[1] + distance * Math.Sin(angle), best = double.MaxValue;
        (float X, float Y, float Z)? found = null;
        foreach (var n in _nodes)
        {
            double fromAt = Math.Sqrt((n.X - at[0]) * (n.X - at[0]) + (n.Y - at[1]) * (n.Y - at[1])), up = Math.Abs(n.Z - at[2]);
            if (fromAt < 200 || fromAt > distance * 3 || up > 100 + fromAt * 0.6) continue;
            double way = Math.Sqrt((n.X - x) * (n.X - x) + (n.Y - y) * (n.Y - y)) + up;
            if (way < best) (best, found) = (way, n);
        }
        return found is { } f ? [f.X, f.Y, f.Z] : null;
    }
}
