using System.Buffers.Binary;

namespace CloudriseReborn;

/// <summary>
/// The client's exact heights of a map, asset/hmaps/&lt;map&gt;: for every 25 x 25 units the floors one above the other, in steps of 10. The files are read
/// the way the client does it (140149810, 140148A10, 140148550), <see cref="Read"/> shows what is in them. Each part of a map is loaded when it is asked for.
/// </summary>
sealed class HeightMap
{
    const int Cell = 25, Step = 10, Side = 16; // a tile has 16 x 16 cells
    readonly int _wide, _high, _across, _down; // the map in tiles, a block in tiles
    readonly float _x, _y;
    readonly Func<string, byte[]?> _file;
    readonly Dictionary<(int, int), Tile[]?> _blocks = [];

    /// <summary>Picture: 3 bytes for each cell, the first is the number of its leaf. A leaf is a square of cells that are all alike.</summary>
    sealed record Tile(byte[] Data, int Picture, short[][] Leaves, int[] Places)
    {
        /// <summary>Where the record of its floors begins, only for <see cref="Raw"/>.</summary>
        public int PlaceOf(int cell) => Places[Data[Picture + 3 * cell]];
        public short[] At(int cell) => Data[Picture + 3 * cell] is var leaf && leaf < Leaves.Length ? Leaves[leaf] : throw new InvalidDataException("a cell without a leaf");
    }

    /// <summary>
    /// info.block: u8 kind (1 or 2), i32 tiles in x and in y, four floats of which the first two are the origin, i32 blocks in x and in y, i32 tiles of a block in x and
    /// in y. What follows, sizes and a checksum, is not needed. File: reads "x_y.block" of the same folder, null if there is none.
    /// </summary>
    public HeightMap(byte[] info, Func<string, byte[]?> file)
    {
        if (info.Length < 41 || info[0] is not (1 or 2)) throw new InvalidDataException("unknown kind of height map");
        int I32(int at) => BinaryPrimitives.ReadInt32LittleEndian(info.AsSpan(at));
        (_wide, _high, _across, _down) = (I32(1), I32(5), I32(33), I32(37));
        if (_wide is <= 0 or > 1 << 14 || _high is <= 0 or > 1 << 14 || _across is <= 0 or > 1 << 12 || _down is <= 0 or > 1 << 12) throw new InvalidDataException("the size of the height map makes no sense");
        (_x, _y) = (BinaryPrimitives.ReadSingleLittleEndian(info.AsSpan(9)), BinaryPrimitives.ReadSingleLittleEndian(info.AsSpan(13)));
        _file = file;
    }

    /// <summary>
    /// One block. u16 tiles in x and in y, u32 the size it has in memory, u32 the size of the pictures, u32 that of the marks, pictures, marks, then the tiles row by row:
    /// u32 its size in memory, u8 leaves (0 is 256), u32 where its picture begins, for each leaf u16 where its floors are in units of 8 bytes, with the top bit if they are borrowed.
    /// Then the floors of each place that has not come yet. Borrowed: u32, 12 bits x and 12 bits y of a tile of this block and 8 bits for the cell.
    /// Otherwise u8 how many, u16 marks, and for each u8 mask (bit 1 ground, bit 2 without it filled space such as water, whose top is the surface), i16 top, i16 bottom, u8 direction, i8 slope. At the end of a tile 0x3C8B.
    /// </summary>
    static Tile[] Read(byte[] b, int wide, int high)
    {
        int p = 0;
        int U8() => b[p++];
        int U16() { p += 2; return BinaryPrimitives.ReadUInt16LittleEndian(b.AsSpan(p - 2)); }
        int I32() { p += 4; return BinaryPrimitives.ReadInt32LittleEndian(b.AsSpan(p - 4)); }
        if (U16() != wide || U16() != high) throw new InvalidDataException("a block has another size than its map says");
        I32();
        int pictures = I32(), marks = I32(), from = p;
        if (pictures < 0 || marks < 0 || pictures > b.Length - from || marks > b.Length - from - pictures) throw new InvalidDataException("a block is cut off");
        p += pictures + marks;
        var tiles = new Tile[wide * high];
        for (int t = 0; t < tiles.Length; t++)
        {
            int size = I32(), leaves = U8() is > 0 and var some ? some : 256, picture = I32();
            if (picture < 0 || picture > pictures - 3 * Side * Side) throw new InvalidDataException("a tile without a picture");
            var where = new int[leaves];
            for (int i = 0; i < leaves; i++) where[i] = U16();
            var known = new Dictionary<int, short[]>();
            var begins = new Dictionary<int, int>();
            var all = new short[leaves][];
            var places = new int[leaves];
            int last = -1, used = 0;
            for (int i = 0; i < leaves; i++)
            {
                int place = where[i] & 0x7FFF;
                if (place > last)
                {
                    if (place != used) throw new InvalidDataException("the floors of a tile are not where they should be");
                    last = place;
                    if ((where[i] & 0x8000) != 0)
                    {
                        uint lender = (uint)I32();
                        int other = (int)(lender >> 12 & 0xFFF) * wide + (int)(lender & 0xFFF);
                        if (other >= t) throw new InvalidDataException("a tile borrows from one that comes later");
                        known[place] = tiles[other].At((int)(lender >> 24));
                        begins[place] = tiles[other].PlaceOf((int)(lender >> 24));
                        used++;
                    }
                    else
                    {
                        begins[place] = p;
                        var tops = new short[U8()];
                        U16();
                        for (int f = 0; f < tops.Length; f++) { U8(); tops[f] = (short)U16(); p += 4; }
                        known[place] = tops;
                        used += 1 + tops.Length;
                    }
                }
                all[i] = known.TryGetValue(place, out var floors) ? floors : throw new InvalidDataException("a leaf without floors");
                places[i] = begins[place];
            }
            if (used * 8 != size || U16() != 0x3C8B) throw new InvalidDataException("a tile does not add up");
            tiles[t] = new(b, from + picture, all, places);
        }
        return tiles;
    }

    /// <summary>The heights somebody can stand at in this place. None outside of the map or where a file is missing.</summary>
    public IEnumerable<int> Floors(double x, double y) => Tops(x, y).Select(top => top * Step);

    /// <summary>
    /// Everything a cell holds, also what nobody has a name for yet: the two bytes behind the number of its leaf, its marks, and for each floor mask, top, bottom, direction and slope.
    /// For whoever looks for something in it, see "ground" in Content.Questions.cs.
    /// </summary>
    public int[]? Raw(double x, double y)
    {
        if (TileAt(x, y) is not (var tile, var cell)) return null;
        int at = tile.PlaceOf(cell);
        byte[] b = tile.Data;
        var all = new List<int> { b[tile.Picture + 3 * cell + 1], b[tile.Picture + 3 * cell + 2], BinaryPrimitives.ReadUInt16LittleEndian(b.AsSpan(at + 1)) };
        for (int f = 0; f < b[at]; f++)
        {
            var floor = b.AsSpan(at + 3 + 7 * f);
            all.AddRange([floor[0], BinaryPrimitives.ReadInt16LittleEndian(floor[1..]), BinaryPrimitives.ReadInt16LittleEndian(floor[3..]), floor[5], (sbyte)floor[6]]);
        }
        return [.. all];
    }

    /// <summary>
    /// The surface of open water in squares of this size, by the middle of each: number of the square in x and y, height. Water under a bridge counts if somebody
    /// has room between the two, water inside of a rock does not. Only the parts of the map with one of these places in or near them are read, because unpacking all of a map takes long.
    /// </summary>
    public IEnumerable<(int X, int Y, int Z)> Water(int size, IEnumerable<float[]> near)
    {
        const int Room = 150;
        const double Reach = 1200;
        double breadth = (double)_across * Side * Cell, depth = (double)_down * Side * Cell;
        var wanted = new HashSet<(int, int)>();
        foreach (var p in near)
            foreach (double off in new[] { -Reach, Reach })
                foreach (double aside in new[] { -Reach, Reach }) wanted.Add(((int)Math.Floor((p[0] + off - _x) / breadth), (int)Math.Floor((p[1] + aside - _y) / depth)));
        // Block by block and none of them kept: whoever walks over a whole map would hold all of it in memory otherwise.
        for (int down = 0; down * _down < _high; down++)
            for (int across = 0; across * _across < _wide; across++)
            {
                int wide = Math.Min(_across, _wide - across * _across), high = Math.Min(_down, _high - down * _down);
                if (!wanted.Contains((across, down)) || BlockAt(across, down) is not { } tiles) continue;
                double left = _x + across * _across * Side * Cell, bottom = _y + down * _down * Side * Cell;
                for (int y = (int)Math.Ceiling(bottom / size - 0.5); (y + 0.5) * size < bottom + high * Side * Cell; y++)
                    for (int x = (int)Math.Ceiling(left / size - 0.5); (x + 0.5) * size < left + wide * Side * Cell; x++)
                    {
                        int cx = (int)(((x + 0.5) * size - left) / Cell), cy = (int)(((y + 0.5) * size - bottom) / Cell);
                        var tile = tiles[cy / Side * wide + cx / Side];
                        byte[] b = tile.Data;
                        int at = tile.PlaceOf((cy & 15) << 4 | cx & 15), floors = b[at];
                        int Of(int floor, int of) => BinaryPrimitives.ReadInt16LittleEndian(b.AsSpan(at + 3 + 7 * floor + of)) * Step;
                        for (int f = 0; f < floors; f++)
                        {
                            if ((b[at + 3 + 7 * f] & 3) != 2) continue;
                            int surface = Of(f, 1);
                            bool open = true;
                            for (int o = 0; o < floors && open; o++) open = o == f || Of(o, 1) <= surface || Of(o, 3) >= surface + Room;
                            if (open) yield return (x, y, surface);
                        }
                    }
            }
    }

    Tile[]? BlockAt(int across, int down)
    {
        try { return _file($"{across}_{down}.block") is { } b ? Read(b, Math.Min(_across, _wide - across * _across), Math.Min(_down, _high - down * _down)) : null; }
        catch (ArgumentOutOfRangeException) { throw new InvalidDataException("a block is cut off"); }
        catch (IndexOutOfRangeException) { throw new InvalidDataException("a block is cut off"); }
    }

    short[] Tops(double x, double y) => TileAt(x, y) is (var tile, var cell) ? tile.At(cell) : [];

    (Tile Tile, int Cell)? TileAt(double x, double y)
    {
        double cx = Math.Floor((x - _x) / Cell), cy = Math.Floor((y - _y) / Cell);
        if (cx < 0 || cy < 0 || cx >= _wide * Side || cy >= _high * Side) return null;
        var (tx, ty) = ((int)cx / Side, (int)cy / Side);
        var at = (X: tx / _across, Y: ty / _down);
        int wide = Math.Min(_across, _wide - at.X * _across);
        if (!_blocks.TryGetValue(at, out var tiles))
        {
            tiles = BlockAt(at.X, at.Y);
            _blocks[at] = tiles;
        }
        return tiles is null ? null : (tiles[(ty - at.Y * _down) * wide + tx - at.X * _across], ((int)cy & 15) << 4 | (int)cx & 15);
    }

    /// <summary>The floor of a place that is closest to a height, null if there is none within reach.</summary>
    public int? Floor(double x, double y, double z, double reach)
    {
        int? best = null;
        foreach (short top in Tops(x, y))
            if (Math.Abs(top * Step - z) is var off && off <= reach) (best, reach) = (top * Step, off);
        return best;
    }

    /// <summary>
    /// Everywhere one can walk to from a place, as far as `far` away, one point every <see cref="Grid"/> units. A step higher than the client climbs (50) is a wall.
    /// So nothing on top of rocks and fences is in it, and no other storey without stairs to it.
    /// </summary>
    public HashSet<(int X, int Y, int Z)> Around(double x, double y, double z, double far)
    {
        const double Climb = 50, Start = 150;
        var seen = new HashSet<(int X, int Y, int Z)>();
        var open = new Queue<(int X, int Y, int Z)>();
        void Go(int px, int py, double from, double reach)
        {
            if ((px - x) * (px - x) + (py - y) * (py - y) <= far * far && Floor(px, py, from, reach) is { } floor && seen.Add((px, py, floor))) open.Enqueue((px, py, floor));
        }
        Go((int)Math.Round(x / Grid) * Grid, (int)Math.Round(y / Grid) * Grid, z, Start);
        while (open.TryDequeue(out var p))
        {
            Go(p.X + Grid, p.Y, p.Z, Climb);
            Go(p.X - Grid, p.Y, p.Z, Climb);
            Go(p.X, p.Y + Grid, p.Z, Climb);
            Go(p.X, p.Y - Grid, p.Z, Climb);
        }
        return seen;
    }

    public const int Grid = 50;
}
