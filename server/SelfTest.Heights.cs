namespace CloudriseReborn;

/// <summary>How high the ground is: the spots the server goes by, and the client's exact heights they are made from.</summary>
static partial class SelfTest
{
    static void Heights()
    {
        static Floor.Spots Of(params (int X, int Y, int Z)[] all) { var s = new Floor.Spots(); foreach (var (x, y, z) in all) s.Add(x, y, z); return s; }
        // The ground between known spots, on the storey somebody is on
        var floor = Floor.Read(Floor.Write([(7, Of((0, 0, 100), (200, 0, 140), (0, 0, 900))), (8, Of((-390, -10, 5)))]));
        Expect(floor.Count == 2 && floor[7].At(1, 0, 130) is > 99 and < 101 && floor[7].At(100, 0, 200) is > 119 and < 121 && floor[7].At(0, 0, 850) is > 899 and < 901
            && floor[7].At(5000, 0, 33) is null && floor[8].At(-410, 0, 0) is 5 && Floor.At(999999, 0, 0, 12) == 12, "Höhe des Bodens");
        // Where the clients take somebody for standing: in the middle of the top layer, never above it and never below a thin floor
        var square = new Walkways();
        for (int x = -500; x <= 500; x += 50) for (int y = -500; y <= 500; y += 50) if (x < 350 || x > 400) square.Add(x, y, x > 400 ? 40 : x < -200 ? 20 : 0);
        Walkways.Others[999998] = square;
        static int Layer(double z) => (int)MathF.Ceiling((float)z * 0.1f); // as the client reckons
        Expect(Layer(Floor.Stand(999998, 10, 10, 3)) == 0 && Layer(Floor.Stand(999998, -480, 0, 3)) == 2 && Layer(Floor.Stand(999998, -215, 0, 3)) == 0 && Layer(Floor.Stand(999998, -240, 0, 3)) == 2
            && Layer(Floor.Stand(999997, 0, 0, 13740)) == 1374 && Layer(Floor.Stand(999997, 0, 0, -9820)) == -982 && Layer(Floor.Stand(999997, 0, 0, 6581.4)) == 659, "Höhe der Füße: genau die Schicht, die der Client für den Boden hält");
        Expect(square.Clear(0, 0, 0, 200, 0) == 1 && square.Clear(0, 0, 0, 450, 0) is 1 && square.Clear(0, 0, 0, 0, 2000) is > 0.24 and < 0.27 && square.Clear(5000, 0, 0, 9000, 0) == 1, $"ein Ansturm endet, wo der Boden endet, und kommt über eine schmale Lücke: {square.Clear(0, 0, 0, 200, 0)} {square.Clear(0, 0, 0, 450, 0)} {square.Clear(0, 0, 0, 0, 2000)} {square.Clear(5000, 0, 0, 9000, 0)}");
        Walkways.Others.TryRemove(999998, out _);
        var turn = World.TurnTo(7, new(1, 0, 0, 0, 90), -90, 7400, true);
        Expect(turn.Length == 47 && BitConverter.ToSingle(turn, 31) == -90 && BitConverter.ToInt32(turn, 35) == 7400 && BitConverter.ToInt32(turn, 39) == 1, "langsam drehen, wie es der Client liest");
        Expect(Of((0, 0, 0), (40, 0, 200), (80, 0, 200)).At(10, 0, 0) == 0 && Of((0, 0, 0), (40, 0, 200), (80, 0, 200)).At(35, 0, 180) == 200, "die Kante einer Terrasse ist keine Schräge");

        // 48 x 32 cells: flat at 100, a ramp up to a platform at 420 with room below, and a rock one cannot climb
        static short[] Land(int x, int y, bool ramp) => y < 8 && x >= 24 ? [10, 42] : ramp && y < 8 && x >= 8 ? [(short)(10 + 2 * (x - 7))] : x is >= 10 and < 14 && y is >= 20 and < 24 ? [30] : [10];
        HeightMap Map(bool ramp, Func<byte[], byte[]>? spoil = null) => new(HeightInfo(3, 2, -600, -400, 2), name => name switch
        {
            "0_0.block" => (spoil ?? (b => b))(HeightBlock(2, 2, (x, y) => Land(x, y, ramp))),
            "1_0.block" => HeightBlock(1, 2, (x, y) => Land(x + 32, y, ramp)),
            _ => null,
        });
        var map = Map(true);
        Expect(map.Floors(-590, 390).SequenceEqual([100]) && map.Floors(10, -390).SequenceEqual([100, 420]) && map.Floors(590, -250).SequenceEqual([100, 420]) && map.Floors(-340, 110).SequenceEqual([300])
            && map.Floors(-225, -390).SequenceEqual([260]) && !map.Floors(-610, 0).Any() && !map.Floors(0, 400).Any(), "genaue Höhen: Stockwerke einer Stelle, auch aus einem zweiten Teil der Karte");
        Expect(map.Raw(10, -390) is [0, 0, 0, 1, 10, 7, 45, -12, 1, 42, 39, 45, -12] && map.Raw(590, -250) is { Length: 13 } && map.Raw(0, 400) is null, $"genaue Höhen: alles, was eine Stelle enthält ({string.Join(' ', map.Raw(10, -390) ?? [])})");
        Expect(map.Floor(10, -390, 390, 100) == 420 && map.Floor(10, -390, 390, 10) is null, "genaue Höhen: der nächste Boden in Reichweite");
        var around = map.Around(-500, 300, 90, 5000);
        Expect(around.Contains((500, -300, 420)) && around.Contains((500, -300, 100)) && !around.Any(p => p.X is > -350 and < -250 && p.Y is > 100 and < 200), "genaue Höhen: über die Rampe hinauf, unter die Brücke, nicht auf den Felsen");
        Expect(!Map(false).Around(-500, 300, 90, 5000).Any(p => p.Z > 100) && map.Around(-500, 300, 90, 200) is var close && close.Count is > 20 and < 60, "genaue Höhen: ohne Rampe kein Weg nach oben, und nur so weit wie gewünscht");
        string Broken(Func<byte[], byte[]> spoil) { try { Map(true, spoil).Floors(-590, 390).Any(); return ""; } catch (InvalidDataException e) { return e.Message; } }
        Expect(Broken(b => { b[^1] ^= 1; return b; }).Contains("add up") && Broken(b => b[..^40]).Length > 0 && Broken(b => b[..10]).Length > 0 && Broken(b => { b[0] = 9; return b; }).Contains("size"), "genaue Höhen: beschädigte Dateien fallen auf");

        // The spots from the net, made exact where they would be wrong
        (float, float, float)[] net = [.. Enumerable.Range(0, 24).Select(i => (-550 + 100f * (i % 6), -150 + 100f * (i / 6), 100f)), (-575, -375, 100), (-75, -375, 380)];
        bool proven = false;
        float[][] homes = [[-500, 300, 95, 0]];
        Expect(Content.Exact(map, [], homes, 5000, ref proven).Count == 0 && !proven, "genaue Höhen: ohne Vergleich mit den Wegpunkten bleiben sie weg");
        string Unfit() { bool no = false; try { Content.Exact(map, [.. net.Select(n => (n.Item1, n.Item2, n.Item3 + 50))], homes, 5000, ref no); return ""; } catch (InvalidDataException e) { return e.Message; } }
        Expect(Unfit().Contains("fit"), "genaue Höhen: passen sie nicht zu den Wegpunkten, werden sie verworfen");
        var exact = Content.Exact(map, net, homes, 5000, ref proven);
        var spots = Of([.. net.Select(n => ((int)n.Item1, (int)n.Item2, (int)n.Item3))]);
        int off = exact.Count(p => spots.At(p.X, p.Y, p.Z) is not { } z || Math.Abs(z - p.Z) > 12), more = Floor.Refine(spots, exact, HeightMap.Grid);
        double worst = exact.Max(p => Math.Abs(spots.At(p.X, p.Y, p.Z)!.Value - p.Z));
        Expect(proven && off > 50 && more > 0 && more < exact.Count / 2 && worst <= 15, $"genaue Höhen: {more} von {exact.Count} Stellen genügen, vorher lagen {off} daneben, jetzt höchstens {worst:0}");
    }

    static byte[] HeightInfo(int wide, int high, float x, float y, int block)
    {
        using var s = new MemoryStream();
        using var w = new BinaryWriter(s);
        w.Write((byte)1); w.Write(wide); w.Write(high); w.Write(x); w.Write(y); w.Write(x + wide * 400); w.Write(y + high * 400);
        w.Write((wide + block - 1) / block); w.Write((high + block - 1) / block); w.Write(block); w.Write(block);
        w.Write(0); w.Write(0); w.Write(0); w.Write(0); w.Write(new byte[16]);
        return s.ToArray();
    }

    /// <summary>A block of the client's exact heights, from the floors of each cell. Tiles borrow floors that an earlier one has already, as in the original.</summary>
    static byte[] HeightBlock(int wide, int high, Func<int, int, short[]> floors)
    {
        using var pictures = new MemoryStream();
        using var tiles = new MemoryStream();
        using var t = new BinaryWriter(tiles);
        var lent = new Dictionary<string, uint>();
        for (int ty = 0; ty < high; ty++)
            for (int tx = 0; tx < wide; tx++)
            {
                var leaves = new List<short[]>();
                var picture = new byte[768];
                for (int cell = 0; cell < 256; cell++)
                {
                    var here = floors(tx * 16 + (cell & 15), ty * 16 + (cell >> 4));
                    int leaf = leaves.FindIndex(l => l.SequenceEqual(here));
                    if (leaf < 0) { leaf = leaves.Count; leaves.Add(here); }
                    picture[3 * cell] = (byte)leaf;
                }
                using var body = new MemoryStream();
                using var b = new BinaryWriter(body);
                var where = new List<ushort>();
                int used = 0;
                foreach (var l in leaves)
                {
                    bool borrowed = lent.TryGetValue(string.Join(',', l), out uint lender);
                    where.Add((ushort)(used | (borrowed ? 0x8000 : 0)));
                    if (borrowed) { b.Write(lender); used++; continue; }
                    b.Write((byte)l.Length); b.Write((ushort)0);
                    foreach (short top in l) { b.Write((byte)1); b.Write(top); b.Write((short)(top - 3)); b.Write((byte)45); b.Write((sbyte)-12); }
                    used += 1 + l.Length;
                }
                for (int cell = 0; cell < 256; cell++) lent.TryAdd(string.Join(',', leaves[picture[3 * cell]]), (uint)(cell << 24 | ty << 12 | tx));
                t.Write(used * 8); t.Write((byte)leaves.Count); t.Write((int)pictures.Length);
                foreach (ushort at in where) t.Write(at);
                t.Write(body.ToArray()); t.Write((ushort)0x3C8B);
                pictures.Write(picture);
            }
        using var s = new MemoryStream();
        using var w = new BinaryWriter(s);
        w.Write((ushort)wide); w.Write((ushort)high); w.Write(0); w.Write((int)pictures.Length); w.Write(16);
        w.Write(pictures.ToArray()); w.Write(new byte[16]); w.Write(tiles.ToArray());
        return s.ToArray();
    }
}
