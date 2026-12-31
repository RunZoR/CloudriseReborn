using System.Buffers.Binary;
using System.Text.Json;

namespace CloudriseReborn;

/// <summary>
/// Fishing (四海生金): rods, bait, water and what bites. The bite itself is a program of the client, skill 50, see Fight.Fishing.cs. The lists of the catches, which
/// special fish lives on which map and what the bait does come from the client. Chances, how many gleaming spots there are and where they lie are our own estimate,
/// see docs/03-Systems/Fishing.md.
/// </summary>
static class Fishing
{
    /// <summary>A gleaming spot in the water (生金穴): two lists for the two kinds of bait, how it looks and on which maps the special fish of it lives.</summary>
    public sealed record Kind(int[] First, int[] Second, Dictionary<string, JsonElement> Template, int[] Maps)
    {
        /// <summary>The fish it is known for. The second list begins with it.</summary>
        public int Special => Second.Length > 0 ? Second[0] : 0;
    }
    public sealed record Spot(int Tid, float X, float Y, float Z);
    /// <summary>Lists by the number of the client, Kinds by the figure, Spots by map. Local: what the scented bait finds in the open water of a map. Icons: what rises from the water with a catch.</summary>
    public sealed record File(Dictionary<int, int[]> Lists, Dictionary<int, Kind> Kinds, Dictionary<int, Spot[]> Spots, Dictionary<int, int[]> Local, Dictionary<int, string> Icons, Dictionary<int, int> Quality);

    static readonly Lazy<File> Data = new(() => Content.Load<File>("fishing.json"));

    public const int Shop = 39, Coin = 33554445;
    public const int Cast = 50, PutAway = 65;
    /// <summary>The bait on the hook ends together with the rod, the programs of the rods see to that.</summary>
    public static readonly IReadOnlyDictionary<int, int> Rods = new Dictionary<int, int> { [16782022] = 5000151, [16782023] = 5000142, [16782024] = 5000148, [16782025] = 5000149, [16782026] = 5000150 };
    public const int FirstRod = 16782022;
    /// <summary>Earthworm, shrimp and scented bait: the item, the skill that puts it on the hook, the buff.</summary>
    public const int Worm = 16777312, Shrimp = 16777313, Scented = 16777301;
    public static readonly (int Item, int Skill, int Buff)[] Baits = [(Worm, 113, 5000146), (Shrimp, 311, 5000147), (Scented, 315, 5000179)];
    public static bool IsRod(int tid) => Rods.ContainsKey(tid);

    // ---- The fish book of the client, addons/FishBook ----

    /// <summary>What its window lists, by the number in table 1: the bounty and other fish of its first page and the fish that are sold for fish bones of its second. The third page shows the rods.</summary>
    static readonly HashSet<int> Booked = [.. new[] { 4724, 4725, 4726, 4727, 4730, 60021, 60028, 60087, 60088, 60089 }, .. Enumerable.Range(60001, 7), .. Enumerable.Range(60156, 8), .. Enumerable.Range(4751, 15)];
    /// <summary>The number the book knows an item by, 0 if it does not list it as a fish.</summary>
    public static int InBook(int tid) => tid >> 24 == 1 && Booked.Contains(tid & 0xFFFFFF) ? tid & 0xFFFFFF : 0;
    public static int FromBook(int number) => Booked.Contains(number) ? 1 << 24 | number : 0;
    /// <summary>The limit the window of the client draws its bar against, in 两.</summary>
    public const int Heaviest = 50;
    /// <summary>The client names no weight of any fish. Our own estimate: all alike from 1 to the limit, the better of two after a ring stopped in the middle.</summary>
    public static int Weigh(long how, Random chance)
    {
        int one = chance.Next(1, Heaviest + 1);
        return how == Perfect ? Math.Max(one, chance.Next(1, Heaviest + 1)) : one;
    }
    public static bool IsBait(int tid) => Array.Exists(Baits, b => b.Item == tid);
    /// <summary>Skills whose program decides on the server whether they may begin at all.</summary>
    public static bool Decides(int skill) => skill == Cast || Array.Exists(Baits, b => b.Skill == skill);
    /// <summary>What the export has to keep for the programs.</summary>
    public static readonly (string Kind, int Id)[] Programs = [("skill", Cast), ("skill", PutAway), .. Baits.Select(b => ("skill", b.Skill)), .. Baits.Select(b => ("buff", b.Buff)), .. Rods.Values.Select(b => ("buff", b)),
        ("buff", 5000170), ("buff", 5000173), ("dummy", 5000014), ("dummy", 5000020)];

    /// <summary>The guide of the client says that bait costs money and everything else fish bones. The first rod was a present of a quest that is not in the client, so it costs money here too.</summary>
    public static bool ForMoney(int tid) => IsBait(tid) || tid == FirstRod;
    /// <summary>In fish bones, of which a special fish brings 5 to 20. Our own, the client names no price. 0: no rod.</summary>
    public static int PriceOfRod(int tid) => tid switch { 16782023 => 60, 16782024 => 120, 16782025 => 240, 16782026 => 400, _ => 0 };
    /// <summary>Money for bait and the first rod, our own: the client has the same number, 10, at every item that has no price.</summary>
    public static long MoneyFor(int tid) => tid switch { Worm => 30, Shrimp => 120, Scented => 90, FirstRod => 500, _ => 0 };

    public static Spot[] SpotsOn(int map) => Data.Value.Spots.GetValueOrDefault(map, []);
    public static IEnumerable<int> Maps => Data.Value.Spots.Keys;
    public static Kind? KindOf(int tid) => Data.Value.Kinds.GetValueOrDefault(tid);
    public static int[] List(int number) => Data.Value.Lists.GetValueOrDefault(number, []);
    public static int[] LocalOf(int map) => Data.Value.Local.GetValueOrDefault(map, []);
    public static string? IconOf(int tid) => Data.Value.Icons.GetValueOrDefault(tid);

    // The figures of the gleaming spots. Only the player they belong to is told of them.
    const long FirstUid = 8_910_000;
    const int MostSpots = 1000;
    public static long UidOf(int index) => FirstUid + index;
    /// <summary>Which spot of its map a figure is, -1 if it is none.</summary>
    public static int IndexOf(long uid) => uid is >= FirstUid and < FirstUid + MostSpots ? (int)(uid - FirstUid) : -1;
    public static Quests.Npc FigureOf(int index, Spot s) => new(s.Tid, UidOf(index), s.X, s.Y, s.Z, 0, KindOf(s.Tid)?.Template ?? []);

    // ---- The catch ----

    /// <summary>How the ring was stopped, in the numbers of the program: in the middle, within the marked part, beside it.</summary>
    public const int Perfect = 0, Hit = 1, Missed = -1;
    const int Common = 1, Generic = 15, OfCloudrise = 18, Junk = 20, Cloudrise = 14;

    /// <summary>What bites. Spot: the gleaming one the float lies in, 0 for open water. 0 if the client lists nothing.</summary>
    public static int Draw(int map, int spot, int bait, long how, Random chance)
    {
        int One(int[] from) => from.Length == 0 ? 0 : from[chance.Next(from.Length)];
        int Weighed(int[] from)
        {
            double Weight(int tid) => Data.Value.Quality.GetValueOrDefault(tid) switch { <= 2 => 10, 3 => how == Perfect ? 6 : 4, 4 => how == Perfect ? 2 : 1, _ => how == Perfect ? 0.6 : 0.3 };
            double left = chance.NextDouble() * from.Sum(Weight);
            foreach (int tid in from) if ((left -= Weight(tid)) < 0) return tid;
            return from.LastOrDefault();
        }
        if (how is not (Perfect or Hit)) return One(List(Junk));
        if (spot != 0 && KindOf(spot) is { } kind)
        {
            if (bait == Scented) return One([.. SpecialsOf(map)]) is not 0 and var any ? any : kind.Special;
            bool special = chance.NextDouble() < (bait == Shrimp ? how == Perfect ? 0.5 : 0.4 : how == Perfect ? 0.85 : 0.75);
            // The worm finds what the first list has. The rarest fish are only in the second one, for the shrimp.
            int[] others = bait == Shrimp ? [.. kind.Second.Where(i => i != kind.Special)] : [.. kind.First.Where(i => i != kind.Special)];
            return special && (bait == Shrimp || kind.First.Contains(kind.Special)) || others.Length == 0 ? kind.Special : Weighed(others);
        }
        if (bait == Scented) return One(LocalOf(map) is { Length: > 0 } local ? local : List(Generic));
        return Weighed(map == Cloudrise && List(OfCloudrise) is { Length: > 0 } here ? here : List(Common));
    }

    public static IEnumerable<int> SpecialsOf(int map) => Data.Value.Kinds.Values.Where(k => k.Maps.Contains(map) && k.Special != 0).Select(k => k.Special);

    // ---- The water ----

    /// <summary>The surface of the open water of a map in squares, row by row in runs of the same height. In water.bin: map, runs, then row, first square, how many, height for each, all i32.</summary>
    public sealed class Water
    {
        public const string File = "water.bin";
        public const int Square = 100;
        readonly record struct Run(int From, int Count, int Z);
        readonly Dictionary<int, List<Run>> _rows = [];
        public int Runs => _rows.Values.Sum(r => r.Count);

        public static Water From(IEnumerable<(int X, int Y, int Z)> squares)
        {
            var w = new Water();
            foreach (var row in squares.GroupBy(s => s.Y))
                foreach (var level in row.GroupBy(s => s.Z))
                {
                    int from = 0, count = 0;
                    foreach (int x in level.Select(s => s.X).Order())
                    {
                        if (count > 0 && x == from + count) { count++; continue; }
                        if (count > 0) w.Add(row.Key, new(from, count, level.Key));
                        (from, count) = (x, 1);
                    }
                    if (count > 0) w.Add(row.Key, new(from, count, level.Key));
                }
            return w;
        }

        void Add(int row, Run run) => (_rows.TryGetValue(row, out var there) ? there : _rows[row] = []).Add(run);

        /// <summary>The surface at a place that is closest to a height, null without one within reach.</summary>
        public double? At(double x, double y, double z, double reach)
        {
            if (!double.IsFinite(x + y + z) || Math.Abs(x) > 1e7 || Math.Abs(y) > 1e7) return null;
            int cx = (int)Math.Floor(x / Square);
            double? best = null;
            foreach (var run in _rows.GetValueOrDefault((int)Math.Floor(y / Square), []))
                if (cx >= run.From && cx < run.From + run.Count && Math.Abs(run.Z - z) <= reach) (best, reach) = (run.Z, Math.Abs(run.Z - z));
            return best;
        }

        public static byte[] Write(IEnumerable<(int Map, Water Water)> maps)
        {
            using var s = new MemoryStream();
            Span<byte> b = stackalloc byte[4];
            void Put(int v, Span<byte> b) { BinaryPrimitives.WriteInt32LittleEndian(b, v); s.Write(b); }
            foreach (var (map, water) in maps)
            {
                Put(map, b);
                Put(water.Runs, b);
                foreach (var (row, runs) in water._rows) foreach (var run in runs) { Put(row, b); Put(run.From, b); Put(run.Count, b); Put(run.Z, b); }
            }
            return s.ToArray();
        }

        public static Dictionary<int, Water> Read(byte[] b)
        {
            var all = new Dictionary<int, Water>();
            int at = 0;
            int Next() { if (at > b.Length - 4) throw new InvalidDataException("the file is cut off"); int v = BinaryPrimitives.ReadInt32LittleEndian(b.AsSpan(at)); at += 4; return v; }
            while (at < b.Length)
            {
                int map = Next(), count = Next();
                if (count < 0 || count > (b.Length - at) / 16) throw new InvalidDataException("the file is cut off");
                var water = all[map] = new();
                for (int i = 0; i < count; i++) water.Add(Next(), new(Next(), Next(), Next()));
            }
            return all;
        }
    }

    static readonly Lazy<Dictionary<int, Water>> Waters = new(() =>
    {
        try { return Content.Bytes(Water.File) is { } b ? Water.Read(b) : []; }
        catch (Exception e) when (e is IOException or InvalidDataException or ArgumentException) { Program.Log("The waters cannot be read: " + e.Message); return []; }
    });

    /// <summary>How high the water stands at a place, null if there is none or the server does not know the waters of the map.</summary>
    public static double? WaterAt(int map, double x, double y, double z, double reach) => Waters.Value.GetValueOrDefault(map)?.At(x, y, z, reach);
    public static bool KnowsWater(int map) => Waters.Value.ContainsKey(map);
}
