using System.Net;
using System.Net.Sockets;

namespace CloudriseReborn;

/// <summary>Exploring: the named areas of the maps, what a whole map gives, and walking there over the connection.</summary>
static partial class SelfTest
{
    /// <summary>The achievements for all areas of a map, and whether the server can tell that all of them can be reached: it knows no ground on map 13. Left out is 141, which the client hides and whose map 2528 it does not have.</summary>
    static readonly SortedDictionary<int, (int Map, int Areas, bool Known)> Explored = new()
    {
        [48] = (14, 8, true), [58] = (3, 19, true), [64] = (17, 13, true), [82] = (16, 7, true), [108] = (2526, 13, true), [112] = (2521, 5, true), [131] = (15, 15, true), [136] = (4, 19, true),
        [184] = (13, 5, false), [201] = (6, 16, true), [262] = (19, 8, true), [1109] = (21, 15, true),
    };

    static async Task<bool> ExplorationPart()
    {
        var dir = Path.Combine(Path.GetTempPath(), "cloudrise-selftest-" + Guid.NewGuid().ToString("N"));
        using var stop = new CancellationTokenSource(TimeSpan.FromSeconds(90));
        try
        {
            Directory.CreateDirectory(dir);
            ExplorationRules();
            await ExplorationTrip(dir, new Accounts(dir), stop.Token);
            Console.WriteLine("Teil Erkundung bestanden");
            return true;
        }
        catch (Exception e) { Console.WriteLine("Teil Erkundung FEHLGESCHLAGEN: " + e); return false; }
        finally { stop.Cancel(); if (Directory.Exists(dir)) try { Directory.Delete(dir, true); } catch (IOException) { } }
    }

    /// <summary>A place inside of an area: its middle, or that of the picture of a cave.</summary>
    static (double X, double Y) Inside(int part) => Achievements.All[part] switch
    {
        { Spot: { } at } => (at[0], at[1]),
        { Room: [var left, var top, var width, var height] } => (left + width / 2, top - height / 2),
        _ => throw new InvalidOperationException($"area {part} has no place"),
    };

    static void ExplorationRules()
    {
        Expect(Content.MiddleOf("-17812# -33968") is [-17812, -33968] && Content.MiddleOf("0#0") is null && Content.MiddleOf("") is null, "Exploring: the middle of an area, none where the client leaves it at zero");
        Expect(Content.PictureOf("m60_-153972_-35333_49302_27732_01") is [-153972, -35333, 49302, 27732] && Content.PictureOf("m60") is null && Content.PictureOf("") is null, "Exploring: the rectangle of a cave");
        var called = new[] { ("City", 1), ("Citywall", 2), ("Citywall·Night", 3), ("Townhall", 4), ("Townhouse", 5) }.ToLookup(m => m.Item1, m => m.Item2);
        Expect(Content.MapsCalled(called, "City").SequenceEqual([1]) && Content.MapsCalled(called, "Cityw").SequenceEqual([2]) && !Content.MapsCalled(called, "Town").Any() && !Content.MapsCalled(called, "Night").Any(),
            "Exploring: a shorter name of a map counts if only one map can be meant");

        var all = Achievements.All;
        foreach (var (id, (map, areas, known)) in Explored)
        {
            var whole = all[id];
            string here = Achievements.Place(map);
            if (whole.Parts.Length != areas || whole.Total != areas || !whole.Shown || whole.Parts.Any(p => all.GetValueOrDefault(p) is not { Total: 1 } one || !one.Keys.SequenceEqual([here]) || (one.Spot is null) == (one.Room is null)))
                throw new Exception($"Exploring: {id} should have {areas} areas on map {map}, each with a place");
            bool can = Achievements.CanEarn(id, 1, _ => false);
            if (can != known) throw new Exception($"Exploring: {id} on map {map} can be finished: {can}");
            // From one area to the next: the count goes up with each, twice in the same place changes nothing, the last one ends it
            var s = new Achievements.State(1);
            for (int i = 0; i < areas; i++)
            {
                var (x, y) = Inside(whole.Parts[i]);
                s.Walk(map, x, y);
                if (!s.Has(whole.Parts[i]) || s.NowOf(id) < i + 1 || s.Walk(map, x, y) is not null) throw new Exception($"Exploring: area {whole.Parts[i]} of {id} does not count once");
            }
            if (!s.Has(id) || s.NowOf(id) != areas) throw new Exception($"Exploring: {id} is not finished after all of its areas");
        }
        Expect(true, $"Exploring: {Explored.Count} maps with {Explored.Values.Sum(e => e.Areas)} areas, each counts once and all of them finish the map");

        // Two areas of map 4 share a number in different layers. The first server mixed them up
        var city = new Achievements.State(1);
        var (sx, sy) = Inside(13602);
        city.Walk(4, sx, sy);
        Expect(city.Has(13602) && !city.Has(13609) && city.NowOf(136) == 1, "Exploring: areas with the same number in another layer are apart");
        city.Walk(3, sx, sy);
        Expect(city.NowOf(136) == 1 && city.NowOf(58) == 0, "Exploring: the same place on another map is no area");
        // The cave below map 15 has no middle
        var cave = new Achievements.State(1);
        cave.Walk(15, 15700, 38600);
        Expect(!cave.Has(13115) && cave.NowOf(131) == 1, "Exploring: above ground is not in the cave");
        cave.Walk(15, -137500, -55900);
        Expect(cave.Has(13115), "Exploring: the cave counts");
        // The first visit of maps whose name the sentence shortens, and all maps together
        var first = new Achievements.State(1);
        foreach (int map in new[] { 2, 3, 4 }) first.Walk(map, 0, 0);
        Expect(new[] { 40, 250, 251 }.All(first.Has) && first.NowOf(261) == 3, "Exploring: the first visits of maps 2, 3 and 4 count");
        foreach (string key in all[261].Parts.SelectMany(p => all[p].Keys)) first.Reach(key, 1);
        Expect(first.Has(261), "Exploring: with all maps the one for all of them is done");

        // What waits for room stays bound
        var bag = Bag.From(null, 1);
        int gift = all[112].Gifts[0][0];
        FillUp(bag);
        bag.Await(gift, 1, true);
        Expect(bag.Awaits(gift) && ((LuaTable)Bag.From(bag.Save(), 1).Save()["waiting"]!).Array.Any(w => w is LuaTable { Array: [long tid, 1L, 1L] } && tid == gift), "Exploring: a gift that waits for room stays bound when it is saved");
    }

    /// <summary>Nothing more goes into this bag.</summary>
    static void FillUp(Bag bag)
    {
        for (int i = 0; i < 1000 && bag.Waiting == 0; i++) bag.Give(Weapon, 1);
        if (bag.Waiting == 0) throw new InvalidOperationException("the bag does not get full");
    }

    static async Task ExplorationTrip(string dir, Accounts accounts, CancellationToken all)
    {
        const int Village = 112, City = 58, VillageMap = 2521, CityMap = 3;
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(all);
        var game = new Game(dir, accounts);
        var listener = new TcpListener(IPAddress.Loopback, 0);
        var serve = Program.Serve(listener, game, stop.Token);
        _ = game.RunWorld(stop.Token);

        static Task Say(Peer p, params object?[] m) => p.Send(0xFF, Pickle.Pack(m));
        static async Task<object?[]> Get(Peer p, long id) { while (true) if (await p.Next() is var f && p.LastType == 0 && Pickle.Unpack(f) is var m && Equals(m[0], id)) return m; }
        static async Task<List<object?[]>> Until(Peer p)
        {
            var said = new List<object?[]>();
            await p.Send(World.ClientTimeSync, new byte[13]);
            while (true)
            {
                var f = await p.Next();
                if (p.LastType == World.TimeSync) return said;
                if (p.LastType == 0) said.Add(Pickle.Unpack(f));
            }
        }
        static async Task<List<object?[]>> Arrive(Peer p) { await Get(p, 772); await p.Send(World.ClientEnter, new byte[21]); return await Until(p); }
        async Task<(Peer P, TcpClient Tcp, long Pid)> Join(string account, bool admin, long pid = 0)
        {
            if (accounts.Find(account) is null) accounts.SetPassword(account, "ein gutes Wort", admin);
            var (p, tcp, _) = await Enter((IPEndPoint)listener.LocalEndpoint, accounts.Issue(accounts.Find(account)!, IPAddress.Loopback), account, all);
            p.WithDeeds = true;
            if (pid == 0)
            {
                await Say(p, 304, new LuaTable().Set("prop_base_name", account).Set("prop_base_vocation", 1).Set("prop_base_skeleton", 1));
                pid = (long)((LuaTable)(await Get(p, 628))[1]!)["pid"]!;
            }
            await Say(p, 10, pid);
            return (p, tcp, pid);
        }
        // What a list of achievements says of one: how far, and whether it is done. The last word counts
        static (long Now, bool Done)? Told(List<object?[]> said, int id) => said.Where(m => m[0] is (long)Achievements.Told).Select(m => (m[1] as LuaTable)?[(long)id] as LuaTable).LastOrDefault(r => r is not null) is { } row
            ? ((long)row["now"]!, row["time"] is long) : null;

        var (a, tcp, pid) = await Join("Wanderer", true);
        using var closing = tcp;
        await Arrive(a);
        var c = game.PlayerForTest(pid)!;
        async Task<List<object?[]>> Step(Peer p, double x, double y, double z) { await Say(p, 97, new LuaTable().Set("x", x).Set("y", y).Set("z", z)); return await Until(p); }
        // The administrator is set down a few metres off, so that his step is an ordinary one
        async Task<List<object?[]>> WalkTo(int part)
        {
            var (x, y) = Inside(part);
            c.Place = c.Place with { X = x + 50, Y = y };
            return await Step(a, x, y, c.Place.Z);
        }

        await Say(a, 115, 0, $"!map {VillageMap}");
        await Arrive(a);
        int[] village = Achievements.All[Village].Parts, city = Achievements.All[City].Parts;
        int gift = Achievements.All[Village].Gifts[0][0];
        // Where somebody arrives may be an area already
        var open = village.Where(p => !c.Deeds!.Has(p)).ToArray();
        long before = c.Deeds!.NowOf(Village);
        Expect(open.Length >= 3 && before == village.Length - open.Length, $"Exploring: {before} of {village.Length} areas known on arrival");

        // Another player, no administrator, claims to be somewhere he is not
        var (b, tcpB, pidB) = await Join("Schwindler", false);
        using var closingB = tcpB;
        await Arrive(b);
        await Say(a, 115, 0, "!summon Schwindler");
        await Arrive(b);
        await Until(a);
        var cheat = game.PlayerForTest(pidB)!;
        var (tx, ty) = Inside(open[^1]);
        cheat.Place = cheat.Place with { X = tx + 20_000, Y = ty };
        Expect(Told(await Step(b, tx, ty, cheat.Place.Z), open[^1]) is null && !cheat.Deeds!.Has(open[^1]), "Exploring: a jump into an area is refused and counts nothing");
        Expect(Told(await Step(b, double.NaN, ty, cheat.Place.Z), open[^1]) is null && Told(await Step(b, 1e30, ty, cheat.Place.Z), open[^1]) is null, "Exploring: neither does a place that is none");

        var one = await WalkTo(open[0]);
        Expect(Told(one, open[0]) == (1, true) && Told(one, Village) == (before + 1, false), "Exploring: the client hears of the area and how far the map is (339)");
        Expect(Told(await WalkTo(open[0]), open[0]) is null && c.Deeds.NowOf(Village) == before + 1, "Exploring: coming back counts nothing");

        // Another map has a count of its own
        await Say(a, 115, 0, $"!map {CityMap}");
        var there = await Arrive(a);
        long known = c.Deeds.NowOf(City);
        var next = city.First(p => !c.Deeds.Has(p));
        var two = await WalkTo(next);
        Expect(Told(two, City) == (known + 1, false) && Told(two, Village) is null && c.Deeds.NowOf(Village) == before + 1 && c.Deeds.Has(250), "Exploring: another map is counted apart, and the first visit of the city counts");

        // After a new login everything is still there, and the rest is found with a full bag
        tcp.Close();
        await Task.Delay(300, all);
        var (again, tcpAgain, _) = await Join("Wanderer", true, pid);
        using var closingAgain = tcpAgain;
        a = again;
        var back = await Arrive(a);
        c = game.PlayerForTest(pid)!;
        Expect(Told(back, Village) == (before + 1, false) && Told(back, City) == (c.Deeds!.NowOf(City), false) && c.Deeds.NowOf(City) >= known + 1 && Told(back, open[0]) == (1, true), "Exploring: both counts are kept");
        await Say(a, 115, 0, $"!map {VillageMap}");
        await Arrive(a);
        FillUp(c.Items!);
        List<object?[]> last = [];
        foreach (int part in open.Skip(1)) last = await WalkTo(part);
        Expect(Told(last, Village) == (village.Length, true) && c.Items!.Count(gift) == 0 && c.Items.Awaits(gift), "Exploring: the map is done, its gift waits for room in the bag");
        foreach (int slot in Enumerable.Range(1, 200).Where(n => c.Items!.At(Bag.Pack, n)?.Tid == Weapon).Take(5).ToArray()) c.Items!.Discard(Bag.Pack, slot);
        Expect(c.Items!.Count(gift) == 1, "Exploring: with room it comes");
        foreach (int part in village) await WalkTo(part);
        Expect(c.Items.Count(gift) == 1 && !c.Items.Awaits(gift), "Exploring: the gift comes only once");
        stop.Cancel();
    }
}
