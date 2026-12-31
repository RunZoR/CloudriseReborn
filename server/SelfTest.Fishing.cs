using System.Net;
using System.Net.Sockets;

namespace CloudriseReborn;

/// <summary>Fishing: the water, the lists, the merchant, and casts with the program of the client over the connection: no water, broken off, caught, missed, full bag, a gleaming spot.</summary>
static partial class SelfTest
{
    static async Task<bool> FishingPart()
    {
        var dir = Path.Combine(Path.GetTempPath(), "cloudrise-selftest-" + Guid.NewGuid().ToString("N"));
        using var stop = new CancellationTokenSource(TimeSpan.FromSeconds(360)); // a bite takes six to eight seconds even with the best rod
        try
        {
            Directory.CreateDirectory(dir);
            FishingRules();
            await FishingTrip(dir, new Accounts(dir), stop.Token);
            FishBookRules();
            var book = Path.Combine(dir, "book");
            Directory.CreateDirectory(book);
            await FishBookTrip(book, new Accounts(book), stop.Token);
            Console.WriteLine("Teil Angeln bestanden");
            return true;
        }
        catch (Exception e) { Console.WriteLine("Teil Angeln FEHLGESCHLAGEN: " + e); return false; }
        finally { stop.Cancel(); if (Directory.Exists(dir)) try { Directory.Delete(dir, true); } catch (IOException) { } }
    }

    static void FishingRules()
    {
        // Water: runs of squares, two surfaces above each other, and what is out of reach
        var pond = Fishing.Water.From([.. Enumerable.Range(-3, 6).Select(x => (x, 2, 100)), (4, 2, 100), (0, 2, 900)]);
        var kept = Fishing.Water.Read(Fishing.Water.Write([(7, pond), (8, Fishing.Water.From([]))]));
        Expect(pond.Runs == 3 && kept[7].Runs == 3 && kept[8].Runs == 0 && kept[7].At(-250, 250, 60, 50) == 100 && kept[7].At(50, 250, 700, 300) == 900 && kept[7].At(350, 250, 100, 50) is null
            && kept[7].At(50, 350, 100, 50) is null && kept[7].At(50, 250, 400, 100) is null && kept[7].At(double.NaN, 0, 0, 100) is null, "Fishing: the surface of the water is kept and found again");
        bool Fails(byte[] b) { try { Fishing.Water.Read(b); return false; } catch (InvalidDataException) { return true; } }
        var file = Fishing.Water.Write([(7, pond)]);
        Expect(Fails(file[..^1]) && Fails(file[..6]), "Fishing: a cut off file of waters is refused");

        foreach (int map in Fishing.Maps) Program.Log($"Fishing on map {map}: {Fishing.SpotsOn(map).Length} spots");
        Expect(new[] { 2, 3, 4, 6, 15, 16, 17, 2526 }.All(m => Fishing.SpotsOn(m).Length is >= 5 and <= 20) && Fishing.Maps.All(Fishing.KnowsWater) && Fishing.KnowsWater(14), "Fishing: every map with special fish has spots for them");
        Expect(Fishing.Maps.SelectMany(m => Fishing.SpotsOn(m).Select(s => (m, s))).All(x => Fishing.KindOf(x.s.Tid)!.Maps.Contains(x.m) && Fishing.WaterAt(x.m, x.s.X, x.s.Y, x.s.Z, 5) is not null), "Fishing: all spots lie on the water, each on a map its fish lives on");

        var chance = new Random(5);
        int[] Many(int map, int spot, int bait, long how, int times = 3000) => [.. Enumerable.Range(0, times).Select(_ => Fishing.Draw(map, spot, bait, how, chance))];
        double Share(int[] all, int one) => all.Count(i => i == one) / (double)all.Length;
        const int Blue = 8279, Golden = 8286;
        var (blue, golden) = (Fishing.KindOf(Blue)!, Fishing.KindOf(Golden)!);
        Expect(Many(2, 0, Fishing.Worm, Fishing.Hit).All(Fishing.List(1).Contains) && Many(14, 0, Fishing.Worm, Fishing.Hit).All(Fishing.List(18).Contains) && Many(2, Blue, Fishing.Shrimp, Fishing.Missed).All(Fishing.List(20).Contains), "Fishing: open water, Cloudrise and a missed ring have lists of their own");
        Expect(Share(Many(3, Blue, Fishing.Worm, Fishing.Hit), blue.Special) is > 0.7 and < 0.8 && Share(Many(3, Blue, Fishing.Worm, Fishing.Perfect), blue.Special) is > 0.8 and < 0.9 && Share(Many(16, Golden, Fishing.Worm, Fishing.Perfect), golden.Special) == 0
            && Share(Many(16, Golden, Fishing.Shrimp, Fishing.Hit), golden.Special) is > 0.35 and < 0.45, "Fishing: the worm finds no rare fish, the shrimp does");
        Expect(Many(3, Blue, Fishing.Scented, Fishing.Hit).All(Fishing.SpecialsOf(3).Contains) && Many(14, 0, Fishing.Scented, Fishing.Hit).All(Fishing.LocalOf(14).Contains) && Fishing.LocalOf(14).Length > 0, "Fishing: the scented bait finds what lives on the map");
        Expect(Fishing.Maps.SelectMany(m => Fishing.SpotsOn(m).SelectMany(s => Fishing.Baits.SelectMany(b => Many(m, s.Tid, b.Item, Fishing.Hit, 20)))).All(i => Items.Of(i) is not null && Fishing.IconOf(i) is not ""), "Fishing: every catch is an item the server knows");

        var bag = Bag.From(null, 1);
        bag.Empties(3, 4, 700);
        Expect(Game.FishingWeek > 0, "Fishing: there is a week to count in");
        var saved = Bag.From(bag.Save(), 1);
        Expect(saved.HasEmptied(3, 4, 700) && !saved.HasEmptied(3, 4, 701) && !saved.HasEmptied(3, 5, 700) && !saved.HasEmptied(4, 4, 700), "Fishing: an emptied spot is saved for the week");
        Expect(Items.Of(Fishing.Worm)!.Sell < Fishing.MoneyFor(Fishing.Worm) && Items.Of(Fishing.Shrimp)!.Sell < Fishing.MoneyFor(Fishing.Shrimp) && Fishing.Rods.Keys.All(r => Items.Of(r) is not null && Buffs.KindOf(Fishing.Rods[r]) is not null)
            && Fishing.Baits.All(b => Buffs.KindOf(b.Buff) is not null), "Fishing: rods and bait are known, and bait brings no profit");
    }

    static async Task FishingTrip(string dir, Accounts accounts, CancellationToken all)
    {
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(all);
        var game = new Game(dir, accounts);
        var listener = new TcpListener(IPAddress.Loopback, 0);
        var serve = Program.Serve(listener, game, stop.Token);
        _ = game.RunWorld(stop.Token);
        var at = (IPEndPoint)listener.LocalEndpoint;
        const int Map = 3, Best = 16782026;

        static Task Say(Peer p, params object?[] m) => p.Send(0xFF, Pickle.Pack(m));
        static async Task<object?[]> Get(Peer p, long id) { while (true) if (await p.Next() is var f && p.LastType == 0 && Pickle.Unpack(f) is var m && Equals(m[0], id)) return m; }
        static async Task<(List<object?[]> Said, List<(int Type, byte[] Frame)> Frames)> Until(Peer p)
        {
            var said = new List<object?[]>();
            var frames = new List<(int, byte[])>();
            await p.Send(World.ClientTimeSync, new byte[13]);
            while (true)
            {
                var f = await p.Next();
                if (p.LastType == World.TimeSync) return (said, frames);
                if (p.LastType == 0) said.Add(Pickle.Unpack(f)); else frames.Add((p.LastType, f));
            }
        }
        static async Task<(List<object?[]> Said, List<(int Type, byte[] Frame)> Frames)> Do(Peer p, params object?[] m) { await Say(p, m); return await Until(p); }
        static async Task<(List<object?[]> Said, List<(int Type, byte[] Frame)> Frames)> Arrive(Peer p) { await Get(p, 772); await p.Send(World.ClientEnter, new byte[21]); return await Until(p); }
        static bool Hears(List<object?[]> said, string part) => said.Any(m => m[0] is 378L && (m[3] as string ?? (m[3] as LText)?.Code ?? m[3]?.ToString() ?? "").Contains(part, StringComparison.Ordinal));
        // Texts of the client itself, told by their channel
        static bool Warned(List<object?[]> said, long channel) => said.Any(m => m is [378L, long on, ..] && on == channel && m[3] is LText);
        static bool Full(List<object?[]> said) => Hears(said, "bag is full") || Warned(said, 62);
        static string Words(List<object?[]> said) => string.Concat(said.Where(m => m[0] is 378L or 694L).Select(m => $" [{string.Join(", ", m)}]"));
        static IEnumerable<LuaTable> News(List<object?[]> said) => said.Where(m => m[0] is 12L).SelectMany(m => ((LuaTable)m[1]!).Array).OfType<LuaTable>();
        async Task<(Peer P, TcpClient Tcp, long Pid)> Join(string name, bool admin)
        {
            accounts.SetPassword(name, "ein gutes Wort", admin);
            var (p, tcp, _) = await Enter(at, accounts.Issue(accounts.Find(name)!, IPAddress.Loopback), name, all);
            p.WithGleaming = true;
            await Say(p, 304, new LuaTable().Set("prop_base_name", name).Set("prop_base_vocation", 1).Set("prop_base_skeleton", 1));
            long pid = (long)((LuaTable)(await Get(p, 628))[1]!)["pid"]!;
            await Say(p, 10, pid);
            return (p, tcp, pid);
        }

        var (guide, tcpGuide, _) = await Join("Lotsin", true);
        using var closing = tcpGuide;
        await Arrive(guide);
        var (a, tcp, pid) = await Join("Anglerin", false);
        using var closingToo = tcp;
        await Arrive(a);

        // The merchant: bait and the first rod for money, better rods for fish bones
        var npc = Shops.On(14).Single(m => m.Shop == Fishing.Shop).Npc;
        await Say(guide, 115, 0, $"!npc {npc.Tid}");
        await Arrive(guide);
        await Do(guide, 115, 0, "!money 100000 Anglerin");
        async Task Fetch() { await Do(guide, 115, 0, "!summon Anglerin"); }
        await Fetch();
        await Arrive(a);
        var goods = ((LuaTable)((LuaTable)(await Do(a, 11, npc.Uid)).Said.Single(m => m[0] is 606L)[1]!)["goods"]!).Array.Cast<LuaTable>().ToArray();
        LuaTable Row(int tid) => goods.Single(g => Equals(g["tid"], (long)tid));
        Expect(Fishing.Baits.All(b => Row(b.Item)["price"] is long and > 0 && Row(b.Item)["currency1_tid"] is null) && Row(Fishing.FirstRod)["price"] is long and > 0 && Equals(Row(Best)["currency1_tid"], (long)Fishing.Coin) && Row(Best)["price"] is 0L, "Fishing: bait and the first rod cost money, better rods fish bones");
        Task<(List<object?[]> Said, List<(int Type, byte[] Frame)> Frames)> Buy(int tid, int count) => Do(a, 29, npc.Uid, Fishing.Shop, Row(tid)["id"], count, -1, new LuaTable());
        var pieces = new Dictionary<int, (long Uid, long Loc, long Slot)>();
        void Note(List<object?[]> said) { foreach (var n in News(said)) if (n["crt"] is LuaTable t) pieces[(int)(long)t["tid"]!] = ((long)t["uid"]!, (long)n["loc"]!, (long)n["slot"]!); }
        Note((await Buy(Fishing.Worm, 20)).Said);
        Note((await Buy(Fishing.FirstRod, 1)).Said);
        Expect(!News((await Buy(Best, 1)).Said).Any(n => n["crt"] is LuaTable), "Fishing: no rod for fish bones without them");
        await Do(guide, 115, 0, $"!item {Best} 1 Anglerin");
        Note((await Until(a)).Said);
        Expect(pieces.ContainsKey(Fishing.Worm) && pieces.ContainsKey(Fishing.FirstRod) && pieces.ContainsKey(Best), "Fishing: bait and rods are in the bag");
        int Has(int tid) => (int)Ask(dir, $"SELECT COALESCE(SUM(count), 0) FROM character_items WHERE character_id = {pid} AND item_id = {tid}");
        async Task<bool> Saved(int tid, int count) { for (int i = 0; i < 100 && Has(tid) != count; i++) await Task.Delay(30, all); return Has(tid) == count; }
        Task<(List<object?[]> Said, List<(int Type, byte[] Frame)> Frames)> UseItem(int tid) => Do(a, 502, pieces[tid].Uid, pieces[tid].Loc, pieces[tid].Slot);

        double x = npc.X, y = npc.Y, z = npc.Z, face = 0;
        Task Ask112(int skill) => Say(a, 112, skill, 0, null, new LuaTable(x, y, z, face), new LuaTable().Set("__dir", 0L));
        static bool Began(List<(int Type, byte[] Frame)> frames) => frames.Any(f => f.Type == World.MoveCombat);
        // Everything until the condition holds, with the time it may take
        async Task<(List<object?[]> Said, List<(int Type, byte[] Frame)> Frames)> Wait(Func<List<object?[]>, bool> done, int ms)
        {
            var (said, frames) = (new List<object?[]>(), new List<(int, byte[])>());
            for (long ends = Environment.TickCount64 + ms; !done(said) && Environment.TickCount64 < ends;) { await Task.Delay(40, all); var (more, moved) = await Until(a); said.AddRange(more); frames.AddRange(moved); }
            return (said, frames);
        }
        async Task Hook()
        {
            await Ask112(113);
            var (said, _) = await Wait(s => s.Any(m => m[0] is long id && id == Buffs.Begin && m.ElementAtOrDefault(10) is 5000146L), 3000);
            Expect(said.Any(m => m[0] is long id && id == Buffs.Begin && m.ElementAtOrDefault(10) is 5000146L), "Fishing: the bait is on the hook");
        }

        // Without a rod nothing of it can be used, and without bait the program says so
        await Ask112(Fishing.Cast);
        Expect(!Began((await Until(a)).Frames), "Fishing: no cast without a rod");
        var rod = await UseItem(Best);
        Expect(rod.Said.Any(m => m[0] is long id && id == Buffs.Begin && m.ElementAtOrDefault(10) is 5000150L), "Fishing: the rod is in the hand");
        await Ask112(Fishing.Cast);
        var bare = await Until(a);
        Expect(!Began(bare.Frames) && bare.Said.Any(m => m is [694L, long who, ..] && who == pid) && Warned(bare.Said, 62), "Fishing: no cast without bait, and the player hears why" + Words(bare.Said));
        await Hook();
        // On dry land the float finds no water. All clients hear that the cast is over
        await Ask112(Fishing.Cast);
        var dry = await Wait(s => s.Any(m => m is [694L, ..]), 3000);
        Expect(dry.Said.Any(m => m is [694L, long who, ..] && who == pid) && Warned(dry.Said, 63), "Fishing: no cast on dry land" + Words(dry.Said));
        Expect((await Do(a, 524, 0, 500)).Said.Count >= 0 && await Saved(Fishing.Worm, 20), "Fishing: nothing was used up so far");

        // To a gleaming spot: seven metres in front of it, at the height of the water
        var spots = Fishing.SpotsOn(Map);
        async Task<(List<object?[]> Said, List<(int Type, byte[] Frame)> Frames)> GoTo(double tx, double ty, double tz)
        {
            await Say(guide, 97, new LuaTable().Set("x", tx).Set("y", ty).Set("z", tz));
            await Until(guide);
            await Fetch();
            var there = await Arrive(a);
            (x, y, z) = (tx, ty, tz);
            return there;
        }
        await Say(guide, 115, 0, $"!map {Map}");
        await Arrive(guide);
        static long[] Seen(List<(int Type, byte[] Frame)> frames, int type) => [.. frames.Where(f => f.Type == type && f.Frame.Length >= 8).Select(f => BitConverter.ToInt64(f.Frame))];
        var spot = spots[0];
        var here = await GoTo(spot.X - 700, spot.Y, spot.Z);
        Expect(Enumerable.Range(0, spots.Length).All(i => Seen(here.Frames, World.SyncEnter).Contains(Fishing.UidOf(i))), "Fishing: the player sees all spots of the map");
        Expect(!Seen((await Until(guide)).Frames, World.SyncLeave).Any(u => Fishing.IndexOf(u) >= 0), "Fishing: and nobody hears of another one's");

        async Task Ready() { if ((await UseItem(Best)).Said.Any(m => m[0] is long id && id == Buffs.Begin && m.ElementAtOrDefault(10) is 5000150L)) return; await UseItem(Best); }
        static LuaTable? Ring(List<object?[]> said) => said.FirstOrDefault(m => m is [714L, "FISHING", "FishQteStart", LuaTable, ..])?[3] as LuaTable;
        // One cast up to the bite. Answer: how long after its beginning the ring is stopped, null for never
        async Task<(List<object?[]> Said, List<(int Type, byte[] Frame)> Frames)> Fish(Func<double, double?> answer, bool forged = false)
        {
            await Ask112(Fishing.Cast);
            var cast = await Wait(s => Ring(s) is not null || s.Any(m => m is [694L, ..]), 12000);
            Expect(Began(cast.Frames) && Ring(cast.Said) is not null, "Fishing: something bites after a while" + Words(cast.Said));
            var ring = Ring(cast.Said)!;
            double wanted = Convert.ToDouble(ring["targetAngle"]) / Convert.ToDouble(ring["speed"]) * 1000;
            if (answer(wanted) is { } took)
            {
                if (forged) await Say(a, 524, 5000, 5000 + took); else await Task.Delay((int)took, all);
                await Say(a, 524, 5000, 5000 + took);
                await Say(a, 524, 5000, 5000); // a second answer changes nothing
            }
            var end = await Wait(s => s.Any(m => m[0] is 12L) || Hears(s, "bag is full"), 4500);
            return ([.. cast.Said, .. end.Said], [.. cast.Frames, .. end.Frames]);
        }
        int[] Caught(List<object?[]> said) => [.. News(said).Where(n => n["crt"] is LuaTable t && !Equals(t["tid"], (long)Fishing.Worm)).Select(n => (int)(long)((LuaTable)n["crt"]!)["tid"]!)];
        async Task Rest() { await Wait(_ => false, 6000); } // the rest of the skill, the float comes back

        await Ready();
        await Hook();
        // Broken off while waiting for the bite: nothing taken, nothing given
        await Ask112(Fishing.Cast);
        await Wait(_ => false, 1500);
        await Say(a, 461, 3);
        var broken = await Wait(_ => false, 9500);
        Expect(Ring(broken.Said) is null && !News(broken.Said).Any() && await Saved(Fishing.Worm, 20), "Fishing: broken off, no bite and no bait used up");

        // The spot: the ring stopped in time
        var hit = await Fish(wanted => wanted);
        var kind = Fishing.KindOf(spot.Tid)!;
        Expect(Caught(hit.Said) is [var fish] && kind.First.Contains(fish) && await Saved(fish, 1) && await Saved(Fishing.Worm, 19) && hit.Said.Any(m => m is [469L, ..]), "Fishing: a fish of the spot for one bait" + string.Concat(Caught(hit.Said).Select(i => " " + i)));
        Expect(Seen(hit.Frames, World.SyncLeave).Contains(Fishing.UidOf(0)), "Fishing: the spot is empty for this week");
        await Rest();

        // Open water where it was, and an answer that cannot be true counts as none
        var late = await Fish(_ => 60_000, forged: true);
        Expect(Caught(late.Said) is [var junk] && Fishing.List(20).Contains(junk) && await Saved(Fishing.Worm, 18), "Fishing: a ring stopped at an impossible time is a missed one" + string.Concat(Caught(late.Said).Select(i => " " + i)));
        await Rest();

        // A full bag loses neither bait nor fish. The spot stays. What was caught before has to go: the same thing again would still fit on its stack
        Expect(game.PlayerForTest(pid)!.Items!.Remove(Caught(late.Said)[0], 1), "Fishing: the bag is empty of the last catch");
        var next = await GoTo(spots[1].X - 700, spots[1].Y, spots[1].Z);
        Expect(!Seen(next.Frames, World.SyncEnter).Contains(Fishing.UidOf(0)) && Seen(next.Frames, World.SyncEnter).Contains(Fishing.UidOf(1)), "Fishing: the emptied spot does not come back on the next arrival" + string.Concat(Seen(next.Frames, World.SyncEnter).Where(u => Fishing.IndexOf(u) >= 0).Select(u => " " + Fishing.IndexOf(u))));
        await Ready();
        await Hook();
        await Ask112(Fishing.Cast);
        await Do(guide, 115, 0, "!item 16782022 1 Anglerin"); // one more, while the float is out
        for (int i = 0; i < 40; i++) await Do(guide, 115, 0, $"!item {Fishing.FirstRod} 1 Anglerin");
        var full = await Wait(s => Full(s), 13000);
        Expect(!Caught(full.Said).Any(i => i != Fishing.FirstRod) && Full(full.Said) && await Saved(Fishing.Worm, 18) && !Seen(full.Frames, World.SyncLeave).Contains(Fishing.UidOf(1)), "Fishing: a full bag costs neither bait nor spot");
        stop.Cancel();
        await serve;
        await game.Closed(TimeSpan.FromSeconds(3));
    }
}
