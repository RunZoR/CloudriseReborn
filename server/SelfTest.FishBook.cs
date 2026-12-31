using System.Net;
using System.Net.Sockets;

namespace CloudriseReborn;

/// <summary>The fish book of the client and the set of equipment for fishing: the rules, and over the connection with catches that are fixed.</summary>
static partial class SelfTest
{
    const string NoCost = "prop_num_rat_fish_no_cost", OneMore = "prop_num_rat_fish_extra", Sooner = "prop_num_rat_fish_time_reduce";

    /// <summary>Every draw is the same share of its range.</summary>
    sealed class Rigged : Random
    {
        public double Share;
        public override double NextDouble() => Share;
        public override int Next(int minValue, int maxValue) => minValue + (int)(Share * (maxValue - minValue));
    }

    static int FishingSet => Suites.Data.Sets.First(s => s.Value.Any(b => b.Gives.ContainsKey(NoCost)) && s.Value.Any(b => b.Gives.ContainsKey(OneMore)) && s.Value.Any(b => b.Gives.ContainsKey(Sooner))).Key;

    static void FishBookRules()
    {
        Expect(Fishing.FromBook(4724) == (1 << 24 | 4724) && Fishing.InBook(1 << 24 | 60163) == 60163 && Fishing.InBook(1 << 24 | 4765) == 4765 && Fishing.InBook(Fishing.FirstRod) == 0 && Fishing.InBook(5 << 24 | 4724) == 0 && Fishing.FromBook(1) == 0,
            "Fish book: its fish are known by their number in table 1");
        var kept = Enumerable.Range(1, 30).SelectMany(Fishing.List).ToHashSet();
        Expect(new[] { 4724, 4730, 4751, 4765, 60001, 60021, 60089, 60163 }.All(n => Items.Of(Fishing.FromBook(n)) is not null) && kept.Any(t => Fishing.InBook(t) != 0), "Fish book: its fish are items that can be caught");
        var chance = new Random(9);
        int[] Weights(long how) => [.. Enumerable.Range(0, 4000).Select(_ => Fishing.Weigh(how, chance))];
        var (hit, perfect) = (Weights(Fishing.Hit), Weights(Fishing.Perfect));
        Expect(hit.Min() == 1 && hit.Max() == Fishing.Heaviest && perfect.Max() == Fishing.Heaviest && perfect.Average() > hit.Average() + 3, "Fish book: weights from 1 to the limit of the client, heavier with a perfect ring");

        int a = Fishing.FromBook(4724), b = Fishing.FromBook(60001);
        var bag = Bag.From(null, 1);
        bag.BookCatch(a, 30, 700);
        bag.BookCatch(a, 10, 700);
        bag.BookCatch(a, 5, 707);
        bag.BookCatch(Fishing.FirstRod, 0, 707); // something that is no fish of the book only counts
        Expect(bag.BookRod(Fishing.FirstRod) && !bag.BookRod(Fishing.FirstRod), "Fish book: a rod is entered once");
        var saved = Bag.From(bag.Save(), 1);
        Expect(saved.FishCaught == 4 && saved.HeaviestOf(a) == 30 && saved.HeaviestOf(a, 707) == 5 && saved.HeaviestOf(a, 714) == 0 && !saved.InFishBook(b) && saved.FishBook().Order().SequenceEqual(new[] { a, Fishing.FirstRod }.Order()),
            "Fish book: number, heaviest ever and heaviest of the week are saved");

        var suit = Bag.From(null, 1);
        suit.SetLevel(Levels.Last);
        Expect(suit.Stats().Shown(887) == 0 && Game.KeepsBaitOf(suit) == 0 && Game.OneMoreOf(suit) == 0, "Fishing set: without it nothing");
        foreach (var (tid, slot) in PiecesOf(FishingSet, 1)[..6]) { if (suit.At(suit.Worn, slot) is not null) suit.TakeOff(slot, Bag.Pack, null); PutOn(suit, tid, slot); }
        Expect(suit.Stats().Shown(887) is > 0 and < 1 && suit.Stats().Shown(887) == suit.OfSuites()[Sooner] && Game.KeepsBaitOf(suit) is > 0 and < 1 && Game.OneMoreOf(suit) is > 0 and < 1,
            $"Fishing set: bait kept {Game.KeepsBaitOf(suit)}, one more {Game.OneMoreOf(suit)}, sooner {suit.Stats().Shown(887)}");
    }

    static async Task FishBookTrip(string dir, Accounts accounts, CancellationToken all)
    {
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(all);
        var game = new Game(dir, accounts);
        var listener = new TcpListener(IPAddress.Loopback, 0);
        var serve = Program.Serve(listener, game, stop.Token);
        _ = game.RunWorld(stop.Token);
        var at = (IPEndPoint)listener.LocalEndpoint;
        var dice = new Rigged();
        game.FishingDice = dice;

        static Task Say(Peer p, params object?[] m) => p.Send(0xFF, Pickle.Pack(m));
        static async Task<object?[]> Get(Peer p, long id) { while (true) if (await p.Next() is var f && p.LastType == 0 && Pickle.Unpack(f) is var m && Equals(m[0], id)) return m; }
        var updates = new List<byte[]>(); // what the clients hear of properties
        async Task<List<object?[]>> Until(Peer p)
        {
            var said = new List<object?[]>();
            await p.Send(World.ClientTimeSync, new byte[13]);
            while (true)
            {
                var f = await p.Next();
                if (p.LastType == World.TimeSync) return said;
                if (p.LastType == 0) said.Add(Pickle.Unpack(f)); else if (p.LastType == World.SyncUpdate) updates.Add(f);
            }
        }
        // Everything until the condition holds. The catch is booked by a task of its own
        async Task<List<object?[]>> Wait(Peer p, Func<List<object?[]>, bool> done)
        {
            var said = await Until(p);
            for (long ends = Environment.TickCount64 + 15_000; !done(said) && Environment.TickCount64 < ends;) { await Task.Delay(30, all); said.AddRange(await Until(p)); }
            if (!done(said)) throw new InvalidOperationException("Fish book: what was waited for did not come");
            return said;
        }
        static IEnumerable<LuaTable> Values(List<object?[]> said) => said.Where(m => m[0] is 744L).Select(m => (LuaTable)m[2]!);
        static object? Value(List<object?[]> said, string name) => Values(said).Select(v => v["\0\0FishSystem." + name]).LastOrDefault(v => v is not null);
        static object?[]? Called(List<object?[]> said, string function) => said.LastOrDefault(m => m is [714L, "FishBook", _, ..] && Equals(m[2], function));

        async Task<(Peer P, TcpClient Tcp, long Pid, List<object?[]> Arrived)> Join(string name, long pid = 0)
        {
            if (accounts.Find(name) is null) accounts.SetPassword(name, "ein gutes Wort", true);
            var (p, tcp, _) = await Enter(at, accounts.Issue(accounts.Find(name)!, IPAddress.Loopback), name, all);
            p.WithBounties = true; // the values of the character come with the same message
            if (pid == 0)
            {
                await Say(p, 304, new LuaTable().Set("prop_base_name", name).Set("prop_base_vocation", 1).Set("prop_base_skeleton", 1));
                pid = (long)((LuaTable)(await Get(p, 628))[1]!)["pid"]!;
            }
            await Say(p, 10, pid);
            await Get(p, 772);
            await p.Send(World.ClientEnter, new byte[21]);
            return (p, tcp, pid, await Until(p));
        }

        var (a, tcp, pid, first) = await Join("Buchfisch");
        Expect(Value(first, "PlayerInfo.nTotalFishNum") is null, "Fish book: empty for a character that never fished");
        const int A = 4751, B = 60001;
        int fishA = Fishing.FromBook(A), fishB = Fishing.FromBook(B), junk = Fishing.List(20).First(t => Fishing.InBook(t) == 0), bait = Fishing.Worm;
        await Say(a, 115, 0, $"!item {bait} 20");
        await Until(a);
        int map = game.PlaceForTest(pid)!.Map;
        int Has(int tid) => (int)Ask(dir, $"SELECT COALESCE(SUM(count), 0) FROM character_items WHERE character_id = {pid} AND item_id = {tid}");
        async Task<bool> Saved(int tid, int count) { for (int i = 0; i < 300 && Has(tid) != count; i++) await Task.Delay(30, all); return Has(tid) == count; }
        async Task<List<object?[]>> Catch(Peer p, int tid, long total, double share)
        {
            dice.Share = share;
            game.FightForTest.Landed!(pid, new(map, tid, bait, 5000146, -1, Fishing.Hit));
            return await Wait(p, s => Called(s, "RefreshFishBook") is { } m && Equals(m[4], total));
        }
        // Shares of the weight's range: 10, 30, 5 and 12
        var one = await Catch(a, fishA, 1, 9.5 / 50);
        Expect(Value(one, $"FishBook.{A}.bHas") is true && Equals(Value(one, $"FishBook.{A}.nWeight"), 10L) && Equals(Value(one, $"FishBook.{A}.nCurMaxWeight"), 10L) && Called(one, "RefreshFishBook") is [_, _, _, var tidA, _] && Equals(tidA, (long)A),
            "Fish book: the first catch is entered and the window hears of it");
        await Catch(a, fishA, 2, 29.5 / 50);
        var other = await Catch(a, fishB, 3, 11.5 / 50);
        Expect(Equals(Value(other, $"FishBook.{B}.nWeight"), 12L) && Value(other, $"FishBook.{A}.bHas") is null, "Fish book: a catch sends only its own entry and the number");
        var again = await Catch(a, fishA, 4, 4.5 / 50);
        Expect(Equals(Value(again, $"FishBook.{A}.nWeight"), 30L) && Equals(Value(again, $"FishBook.{A}.nCurMaxWeight"), 30L), "Fish book: a lighter one of the same kind does not count");
        var rubbish = await Catch(a, junk, 5, 0.5);
        Expect(Value(rubbish, $"FishBook.{junk & 0xFFFFFF}.bHas") is null && Equals(Value(rubbish, "PlayerInfo.nTotalFishNum"), 5L) && await Saved(bait, 15), "Fish book: what is no fish of the book counts in the number only");
        Expect(await Saved(fishA, 3) && await Saved(fishB, 1), "Fish book: and each catch is in the bag");

        // The window asks for the heaviest of the week, also somebody who has not caught one
        static object?[] Question(long number) => [Game.InvokeServer, "scripts/system_modules/system_utilities/fishing.lua", "GetGDMFishBookInfo", new LuaTable().Set("dwFishTID", number)];
        await Say(a, Question(A));
        var told = Called(await Wait(a, s => Called(s, "UpdateInfo") is not null), "UpdateInfo")!;
        Expect(told[3] is LuaTable { Array: [30L, "Buchfisch", 1L, "", long about] } && about == A, "Fish book: the heaviest of the week with name and class");
        var (watch, tcpWatch, watcher, _) = await Join("Zuschauer");
        using var closingWatch = tcpWatch;
        await Say(watch, Question(A));
        var seen = await Wait(watch, s => Called(s, "UpdateInfo") is not null);
        Expect(Called(seen, "UpdateInfo")![3] is LuaTable { Array: [30L, "Buchfisch", ..] } && Value(seen, $"FishBook.{A}.bHas") is null, "Fish book: somebody else hears of it, and has no entry of his own");
        await Say(watch, Question(4724));
        Expect(Called(await Wait(watch, s => Called(s, "UpdateInfo") is not null), "UpdateInfo")![3] is LuaTable { Array: [0L, "", 0L, "", 4724L] }, "Fish book: nobody has caught this one");
        await Say(watch, Question(1));
        Expect(Called(await Until(watch), "UpdateInfo") is null, "Fish book: a number that is not in the book is not answered");
        using (var database = new Database(dir))
        {
            long week = Game.FishingWeek;
            Expect(database.BestClaim(Bag.CaughtWeek, fishA, week * 1000, (week + 1) * 1000) is { Name: "Buchfisch", Class: 1 } best && best.Pid == pid && best.Value % 1000 == 30, "Fish book: the record is found again in the database");
        }

        // A new sign-in
        tcp.Dispose();
        var (back, tcpBack, _, arrived) = await Join("Buchfisch", pid);
        using var closing = tcpBack;
        Expect(Equals(Value(arrived, "PlayerInfo.nTotalFishNum"), 5L) && Equals(Value(arrived, $"FishBook.{A}.nWeight"), 30L) && Equals(Value(arrived, $"FishBook.{A}.nCurMaxWeight"), 30L) && Equals(Value(arrived, $"FishBook.{B}.nWeight"), 12L) && Value(arrived, $"FishBook.{B}.bHas") is true,
            "Fish book: all of it comes again on the next arrival");

        // A rod that is taken into the hand is in the book
        await Say(back, 115, 0, $"!item {Fishing.FirstRod} 1");
        var made = (LuaTable)((LuaTable)(await Until(back)).Last(m => m[0] is 12L)[1]!).Array[0]!;
        await Say(back, 502, ((LuaTable)made["crt"]!)["uid"], made["loc"], made["slot"]);
        var rod = await Wait(back, s => Value(s, $"FishBook.{Fishing.FirstRod & 0xFFFFFF}.bHas") is true);
        Expect(Value(rod, $"FishBook.{Fishing.FirstRod & 0xFFFFFF}.nWeight") is null, "Fish book: a rod is entered without a weight");

        // The set for fishing
        dice.Share = 0; // every chance that is there comes true
        await Catch(back, fishA, 6, 0);
        Expect(await Saved(fishA, 4) && await Saved(bait, 14), "Fishing set: without it one fish for one bait");
        await Say(back, 115, 0, "!level 72");
        await Until(back);
        updates.Clear();
        foreach (var (tid, slot) in PiecesOf(FishingSet, 1)[..6])
        {
            await Say(back, 115, 0, $"!item {tid} 1");
            var piece = (LuaTable)((LuaTable)(await Until(back)).Last(m => m[0] is 12L)[1]!).Array[0]!;
            await Say(back, 258, ((LuaTable)piece["crt"]!)["uid"], (long)Bag.Pack, piece["slot"], (long)Bag.FirstSet, slot);
            await Until(back);
        }
        var worn = game.BagForTest(pid)!;
        var sent = new Props();
        sent.Add(887, worn.OfSuites()[Sooner]);
        var property = sent.ToArray();
        Expect(worn.Stats().Shown(887) is > 0 && updates.Any(u => u.AsSpan().IndexOf(property) >= 0) && Game.KeepsBaitOf(worn) > 0 && Game.OneMoreOf(worn) > 0, "Fishing set: worn, the client hears its share for the wait and both chances are there");
        await Catch(back, fishA, 8, 0);
        Expect(await Saved(fishA, 6) && await Saved(bait, 14), "Fishing set: with luck two fish and the bait is kept");
        await Catch(back, fishA, 9, 0.999);
        Expect(await Saved(fishA, 7) && await Saved(bait, 13), "Fishing set: without luck one fish for one bait");

        // A full bag books nothing: a fish that would need a place of its own
        var full = game.BagForTest(pid)!;
        for (int i = 0; i < 80 && full.HasRoom; i++) { await Say(back, 115, 0, $"!item {Fishing.FirstRod} 1"); await Until(back); }
        int fresh = Fishing.FromBook(60002);
        long before = full.FishCaught;
        Expect(!full.HasRoom && !full.CanHold([new(fresh, 1)]), "Fish book: the bag is full");
        game.FightForTest.Landed!(pid, new(map, fresh, bait, 5000146, -1, Fishing.Hit));
        var refused = await Wait(back, s => s.Any(m => m[0] is 378L));
        Expect(full.FishCaught == before && !full.InFishBook(fresh) && Called(refused, "RefreshFishBook") is null && Value(refused, "PlayerInfo.nTotalFishNum") is null && await Saved(bait, 13), "Fish book: a full bag books nothing and keeps the bait");
        stop.Cancel();
        await serve;
        await game.Closed(TimeSpan.FromSeconds(3));
    }
}
