using System.Net;
using System.Net.Sockets;

namespace CloudriseReborn;

/// <summary>The auction house, with several players, some of them away. With a server of its own.</summary>
static partial class SelfTest
{
    static async Task<bool> Auction()
    {
        var dir = Path.Combine(Path.GetTempPath(), "cloudrise-selftest-" + Guid.NewGuid().ToString("N"));
        using var stop = new CancellationTokenSource(TimeSpan.FromMinutes(5));
        try
        {
            Directory.CreateDirectory(dir);
            AuctionDatabase(Path.Combine(dir, "auktion-datenbank"));
            var accounts = new Accounts(dir);
            var game = new Game(dir, accounts);
            var listener = new TcpListener(IPAddress.Loopback, 0);
            var serve = Program.Serve(listener, game, stop.Token);
            await Auctioning((IPEndPoint)listener.LocalEndpoint, accounts, dir, stop.Token);
            Expect(!serve.IsCompleted, "Auktion: der Server läuft nach allem noch");
            stop.Cancel();
            await serve;
            await game.Closed(TimeSpan.FromSeconds(3));
            Console.WriteLine("Teil Auktion bestanden");
            return true;
        }
        catch (Exception e) { Console.WriteLine("Teil Auktion FEHLGESCHLAGEN: " + e); return false; }
        finally { stop.Cancel(); if (Directory.Exists(dir)) try { Directory.Delete(dir, true); } catch (IOException) { } }
    }

    /// <summary>A database from before there were auctions, then what is kept over a restart.</summary>
    static void AuctionDatabase(string dir)
    {
        Directory.CreateDirectory(dir);
        using (var c = Database.Open(Path.Combine(dir, Database.FileName))) Database.Upgrade(c, dir, Database.Steps[..8]);
        Outside(dir, "INSERT INTO characters (id, account, slot, name, class, level, money, saved_at) VALUES (1, 'a', 1, 'Anna', 1, 5, 700, '2026-01-01 00:00:00')");
        var now = DateTime.UtcNow;
        now = now.AddTicks(-(now.Ticks % TimeSpan.TicksPerSecond));
        var sword = Bag.Parcel.New(Weapon, 1);
        var one = new Lot(5, 1, "Anna", sword, 100, 900, 18, 2, "Bert", 150, true, now, now.AddHours(24));
        using (var db = new Database(dir))
        {
            Expect(db.Load("a").Single()["prop_base_name"] is "Anna" && db.LastLot() == 0 && db.Lots().Count == 0, "Auktion: ältere Datenbank erweitert, Charaktere unverändert");
            using (db.Together())
            {
                db.SaveLot(one);
                db.SaveLot(one with { Id = 6 });
                db.DeleteLot(6);
                Expect(db.Lots().Single().Id == 5 && db.Lot(6) is null && db.LastLot() == 6, "Auktion: schon vor dem Schreiben lesbar");
            }
        }
        using (var db = new Database(dir))
        {
            var l = db.Lot(5)!;
            Expect(l with { Item = one.Item } == one && Pickle.Dump(l.Item.Shown()) == Pickle.Dump(sword.Shown()), "Auktion: Angebot nach einem Neustart gleich, die Waffe mit Nummer und Werten");
            Outside(dir, $"INSERT INTO auctions (seller_id, seller_name, item_id, start_price) VALUES (1, 'Anna', {Weapon}, 70)");
            Expect(db.Lots() is { Count: 2 } two && two.Single(x => x.Id == 6) is { Start: 70, Bidder: 0, Buyout: 0 } hand && hand.Ends > now.AddHours(23), "Auktion: ein Angebot von Hand gilt sofort");
        }
    }

    static async Task Auctioning(IPEndPoint game, Accounts accounts, string dir, CancellationToken stop)
    {
        async Task<object?[]> Get(Peer p, long id) { while (true) if (await p.Next() is var f && p.LastType == 0 && Pickle.Unpack(f) is var m && Equals(m[0], id)) return m; }
        async Task<List<object?[]>> Until(Peer p)
        {
            var all = new List<object?[]>();
            await p.Send(2, new byte[13]);
            while (true)
            {
                var f = await p.Next();
                if (p.LastType == World.TimeSync) return all;
                if (p.LastType == 0) all.Add(Pickle.Unpack(f));
            }
        }
        static Task Say(Peer p, params object?[] m) => p.Send(0xFF, Pickle.Pack(m));
        static object?[]? Of(List<object?[]> all, long id) => all.LastOrDefault(m => Equals(m[0], id));
        async Task<List<object?[]>> Do(Peer p, params object?[] m) { await Say(p, m); return await Until(p); }
        async Task Fails(Peer p, long error, string what, params object?[] m) => Expect(Of(await Do(p, m), Mail.Error)?[1] is long e && e == error, what);
        async Task<(Peer P, TcpClient Tcp, long Pid)> Join(string name, long pid = 0)
        {
            var (p, tcp, _) = await Enter(game, accounts.Issue(accounts.Find(name)!, IPAddress.Loopback), name, stop);
            if (pid == 0)
            {
                await Say(p, 304, new LuaTable().Set("prop_base_name", name).Set("prop_base_vocation", 1).Set("prop_base_skeleton", 1));
                pid = (long)((LuaTable)(await Get(p, 628))[1]!)["pid"]!;
            }
            await Say(p, 10, pid);
            await Get(p, 772);
            await p.Send(3, new byte[21]);
            await Until(p);
            return (p, tcp, pid);
        }
        var npc = Shops.On(3).First(m => m.Shop == Shops.Auction).Npc;
        async Task ToAuctioneer(Peer p)
        {
            await Say(p, 115, 0, $"!npc {npc.Tid}");
            await Get(p, 772);
            await p.Send(3, new byte[21]);
            await Until(p);
        }
        // What is really on the disk
        async Task<bool> Saved(string sql, long wanted)
        {
            for (int i = 0; i < 200; i++) { if (Ask(dir, sql) == wanted) return true; await Task.Delay(50, stop); }
            Program.Log($"{sql}: {Ask(dir, sql)}");
            return false;
        }
        static string Money(long pid) => $"SELECT money FROM characters WHERE id = {pid}";
        static string Count(long pid, int tid) => $"SELECT coalesce(sum(count), 0) FROM character_items WHERE character_id = {pid} AND place = 2 AND item_id = {tid}";
        static string Letters(long pid, string title) => $"SELECT coalesce(sum(money), 0) FROM letters WHERE recipient_id = {pid} AND title LIKE '{title}%'";
        static long Uid(List<object?[]> all, int tid) => (long)((LuaTable)all.Where(m => m is [12L, LuaTable]).SelectMany(m => ((LuaTable)m[1]!).Array).OfType<LuaTable>().Last(t => t["crt"] is LuaTable i && Equals(i["tid"], (long)tid))["crt"]!)["uid"]!;
        static object?[] Search(string name = "", long sort = 10, object? types = null, object? low = null, long from = 1)
            => [AuctionHouse.Search, 0, name, sort, from, low, null, null, types ?? new LuaTable(-1L, -1L, -1L, -1L), false];
        static (long Total, LuaTable[] Lots) Found(List<object?[]> all)
        {
            var reply = (LuaTable)Of(all, AuctionHouse.Results)![1]!;
            return ((long)reply["total"]!, [.. ((LuaTable)reply["auction_list"]!).Array.Cast<LuaTable>()]);
        }
        static object?[] Put(long uid, long lots, long count, long start, long buyout, long time = 2, bool anonymous = false)
            => [AuctionHouse.Put, new LuaTable(uid), lots, count, start, buyout, time, anonymous];

        foreach (var (name, admin) in new[] { ("Verkauf", true), ("Kauf", true), ("Dritter", true), ("Fernab", false) }) accounts.SetPassword(name, "ein gutes Wort", admin);
        var (a, tcpA, pidA) = await Join("Verkauf");
        using var closingA = tcpA;
        var (b, tcpB, pidB) = await Join("Kauf");
        using var closingB = tcpB;
        var (c, tcpC, pidC) = await Join("Dritter");
        using var closingC = tcpC;
        var (far, tcpFar, _) = await Join("Fernab");
        using var closingFar = tcpFar;
        await Fails(far, AuctionHouse.Away, "Auktion: nur beim Auktionator", Search());
        var tip = await Do(far, AuctionHouse.Market, Stacking);
        Expect(Of(tip, AuctionHouse.MarketPrice) is [_, long shown, 0L] && shown == Stacking && Of(tip, Mail.Error) is null, "Auktion: den Preis im Hinweisfenster gibt es überall, ohne Fehlermeldung");
        tcpFar.Dispose();
        foreach (var p in new[] { a, b, c }) await ToAuctioneer(p);
        Expect(Equals(Of(await Do(a, 11, npc.Uid), AuctionHouse.Open)?[1], npc.Uid), "Auktion: der Auktionator öffnet das Fenster (590)");

        const long Start = 100_000, Now = 200_000, Each = 5; // far above what the merchants pay
        await Do(a, 115, 0, "!money 100000");
        await Do(b, 115, 0, "!money 1000000");
        await Do(c, 115, 0, "!money 1000000");
        const long All = 2_100_000;
        long potions = Uid(await Do(a, 115, 0, $"!item {Stacking} 20"), Stacking);
        long sword = Uid(await Do(a, 115, 0, $"!item {Weapon}"), Weapon);
        long dayTwo = AuctionHouse.DepositFor(Start, Now, (int)Each, 24), halfDay = AuctionHouse.DepositFor(Start, 0, 1, 12);
        Expect(dayTwo == 4000 && halfDay == 1000 && AuctionHouse.DepositFor(1, 0, 3, 48) == 2, "Auktion: Pfand wie im Client gerechnet");

        foreach (var (what, m) in new (string, object?[])[]
        {
            ("billiger als beim Händler", Put(potions, 1, Each, 1, 0)),
            ("Sofortkauf unter dem Startpreis", Put(potions, 1, Each, Start, Start - 1)),
            ("mehr als auf einen Stapel passt", Put(potions, 1, 100_000, Start, 0)),
            ("mehr als man hat", Put(potions, 5, Each, Start, 0)),
            ("keine Laufzeit", Put(potions, 1, Each, Start, 0, 4)),
            ("Preis null", Put(potions, 1, Each, 0, 0)),
            ("Preis zu hoch", Put(potions, 1, Each, 500_000_000, 0)),
            ("negative Anzahl", Put(potions, -1, -5, Start, 0)),
            ("ein Gegenstand, den man nicht hat", Put(12345, 1, 1, Start, 0)),
        }) await Fails(a, AuctionHouse.Refused, "Auktion: abgelehnt, " + what, m);
        Expect(await Saved(Money(pidA), 100_000) && await Saved(Count(pidA, Stacking), 20) && await Saved("SELECT count(*) FROM auctions", 0), "Auktion: Abgelehntes kostet nichts");

        // Two lots of potions at once and the sword without a name and without a buyout price
        await Do(a, Put(potions, 2, Each, Start, Now));
        await Do(a, Put(sword, 1, 1, Start, 0, 1, true));
        long money = 100_000 - 2 * dayTwo - halfDay;
        Expect(await Saved(Money(pidA), money) && await Saved(Count(pidA, Stacking), 10) && await Saved(Count(pidA, Weapon), 0)
            && await Saved("SELECT count(*) FROM auctions", 3) && await Saved($"SELECT uid FROM auctions WHERE item_id = {Weapon}", sword), "Auktion: Ware und Pfand sind weg, die Angebote gespeichert");

        var found = Found(await Do(b, Search()));
        var blade = found.Lots.Single(l => Equals(((LuaTable)l["item"]!)["tid"], (long)Weapon));
        var drinks = found.Lots.Where(l => l != blade).OrderBy(l => (long)l["id"]!).ToArray();
        Expect(found.Total == 3 && blade["owner_name"] is "" && blade["anony"] is true && blade["price"] is Start && blade["buyout"] is null && drinks[0]["owner_name"] is "Verkauf" && drinks[0]["buyout"] is Now
            && ((LuaTable)drinks[0]["item"]!)["count"] is Each && (long)blade["deadline"]! > DateTimeOffset.UtcNow.AddHours(11).ToUnixTimeMilliseconds(), "Auktion: Suche (234), ohne Namen ist der Anbieter nicht zu sehen");
        Expect(Found(await Do(a, AuctionHouse.MySales)).Lots.Length == 3 && Found(await Do(b, AuctionHouse.MySales)).Total == 0, "Auktion: eigene Angebote");
        long[] Only(int tid) => [.. Enumerable.Range(0, 4).SelectMany(w => Enumerable.Range(0, 64).Select(bit => Enumerable.Range(0, 4).Select(i => i == w ? 1L << bit : 0L).ToArray())).First(m => Goods.In(tid, m))];
        Expect(Found(await Do(b, Search(Goods.NameOf(Stacking).ToUpperInvariant()))).Total == 2 && Found(await Do(b, Search("gibt es nicht"))).Total == 0, "Auktion: Suche nach dem Namen");
        Expect(Found(await Do(b, Search(types: new LuaTable([.. Only(Weapon).Cast<object?>()])))).Total == 1 && Found(await Do(b, Search(types: new LuaTable(0L, 0L, 0L, 0L)))).Total == 0, "Auktion: Suche nach der Art");
        Expect(Found(await Do(b, Search(low: 300L))).Total == 0 && Found(await Do(b, Search(from: 3))) is { Total: 3, Lots.Length: 1 }, "Auktion: Stufe und Seiten");
        Expect(Of(await Do(b, AuctionHouse.Market, Stacking), AuctionHouse.MarketPrice) is [_, _, Now / Each], "Auktion: Marktpreis je Stück (456)");

        // Bidding
        long swordLot = (long)blade["id"]!, first = (long)drinks[0]["id"]!, second = (long)drinks[1]["id"]!;
        await Fails(a, AuctionHouse.Refused, "Auktion: nicht auf das eigene Angebot bieten", AuctionHouse.PlaceBid, swordLot, Start);
        await Fails(b, AuctionHouse.Refused, "Auktion: nicht unter dem Startpreis", AuctionHouse.PlaceBid, swordLot, Start - 1);
        await Do(b, AuctionHouse.PlaceBid, swordLot, Start);
        Expect(await Saved(Money(pidB), 1_000_000 - Start) && await Saved($"SELECT bid FROM auctions WHERE id = {swordLot} AND bidder_id = {pidB}", Start), "Auktion: das Gebot liegt beim Angebot");
        await Fails(b, AuctionHouse.Refused, "Auktion: sich selbst überbietet man nicht", AuctionHouse.PlaceBid, swordLot, Start + 5);
        await Fails(c, AuctionHouse.Refused, "Auktion: gleich viel reicht nicht", AuctionHouse.PlaceBid, swordLot, Start);
        await Fails(a, AuctionHouse.Refused, "Auktion: mit Gebot nicht mehr zurückzuziehen", AuctionHouse.Cancel, swordLot);
        await Do(c, AuctionHouse.PlaceBid, swordLot, Start + 1000);
        Expect(await Saved(Money(pidC), 1_000_000 - Start - 1000) && await Saved(Letters(pidB, "Outbid:"), Start) && Of(await Until(b), AuctionHouse.Changed) is [_, long changed] && changed == swordLot, "Auktion: der Überbotene bekommt sein Geld per Post");
        Expect(Found(await Do(c, AuctionHouse.MyBids)).Lots.Single() is var mine && mine["bidder_name"] is "Dritter" && mine["price"] is Start + 1000, "Auktion: meine Gebote");
        Outside(dir, $"UPDATE auctions SET ends_at = datetime('now', '+1 minute') WHERE id = {swordLot}");
        await Do(b, AuctionHouse.PlaceBid, swordLot, Start + 2000);
        Expect(await Saved($"SELECT count(*) FROM auctions WHERE id = {swordLot} AND ends_at > datetime('now', '+8 minutes')", 1) && await Saved(Letters(pidC, "Outbid:"), Start + 1000), "Auktion: ein spätes Gebot verlängert");

        // Buying at once: two want the same lot, one of them clicks twice
        await Fails(b, AuctionHouse.Refused, "Auktion: nur zum angezeigten Preis", AuctionHouse.Buyout, first, Now - 1);
        await Say(b, AuctionHouse.Buyout, first, Now);
        await Say(c, AuctionHouse.Buyout, first, Now);
        await Say(b, AuctionHouse.Buyout, first, Now);
        await Until(b);
        await Until(c);
        long tax = AuctionHouse.TaxFor(Now), earned = Now - tax + dayTwo;
        Expect(tax == 10_000 && await Saved(Letters(pidA, "Sold:"), earned), "Auktion: der Erlös ohne Steuer und das Pfand kommen per Post");
        Expect(await Saved($"SELECT count(*) FROM letters WHERE title LIKE 'Bought:%'", 1) && await Saved($"SELECT sum(count) FROM letter_items i JOIN letters l ON l.id = i.letter_id WHERE l.title LIKE 'Bought:%'", Each)
            && await Saved($"SELECT sum(money) FROM characters WHERE id IN ({pidB}, {pidC})", 2_000_000 - Start - (Start + 1000) - (Start + 2000) - Now), "Auktion: genau einer hat gekauft und bezahlt");

        // Withdrawn: the potions come back, the deposit does not
        await Do(a, AuctionHouse.Cancel, second);
        Expect(await Saved($"SELECT count(*) FROM letters WHERE recipient_id = {pidA} AND title LIKE 'Offer withdrawn:%'", 1) && await Saved("SELECT count(*) FROM auctions", 1), "Auktion: zurückgezogen");
        await Fails(a, AuctionHouse.Refused, "Auktion: nicht zweimal", AuctionHouse.Cancel, second);

        // Bought while the seller is away
        await Do(a, Put(potions, 1, Each, Start, Now));
        money -= dayTwo;
        Expect(await Saved(Money(pidA), money), "Auktion: noch ein Angebot");
        long third = Ask(dir, $"SELECT max(id) FROM auctions");
        tcpA.Dispose();
        await Do(c, AuctionHouse.Buyout, third, Now);
        Expect(await Saved(Letters(pidA, "Sold:"), 2 * earned), "Auktion: auch wer abgemeldet ist, bekommt sein Geld");

        // Time is over: the highest bidder gets the sword while away, without a bid it comes back
        (a, var tcpA2, _) = await Join("Verkauf", pidA);
        using var closingA2 = tcpA2;
        await ToAuctioneer(a);
        long half = AuctionHouse.DepositFor(Start, Now, (int)Each, 12);
        await Do(a, Put(potions, 1, Each, Start, Now, 1));
        money -= half;
        Expect(await Saved(Money(pidA), money) && await Saved("SELECT count(*) FROM auctions", 2), "Auktion: ein Angebot, das niemand will");
        await c.Send(World.ClientLeave, []);
        await Fails(b, AuctionHouse.Unfinished, "Auktion: wer noch bietet, lässt sich nicht löschen", 166, pidB);
        tcpB.Dispose();
        Outside(dir, "UPDATE auctions SET ends_at = '2026-01-01 00:00:00'");
        Expect(await Saved("SELECT count(*) FROM auctions", 0), "Auktion: Abgelaufenes wird abgerechnet");
        Expect(await Saved(Letters(pidA, "Sold:"), 2 * earned + Start + 2000 - AuctionHouse.TaxFor(Start + 2000) + halfDay)
            && await Saved($"SELECT i.uid FROM letter_items i JOIN letters l ON l.id = i.letter_id WHERE l.recipient_id = {pidB} AND i.item_id = {Weapon}", sword)
            && await Saved($"SELECT count(*) FROM letters WHERE recipient_id = {pidA} AND title LIKE 'Not sold:%'", 1), "Auktion: der Höchstbietende bekommt die Waffe, der Rest geht zurück");

        // Nothing is lost and nothing doubled
        long kept = dayTwo + half, taxes = 2 * tax + AuctionHouse.TaxFor(Start + 2000);
        Expect(await Saved("SELECT (SELECT sum(money) FROM characters) + (SELECT coalesce(sum(money), 0) FROM letters) + (SELECT coalesce(sum(bid), 0) FROM auctions)", All - kept - taxes), "Auktion: alles Geld ist da, bis auf Steuer und einbehaltenes Pfand");
        Expect(await Saved($"SELECT (SELECT coalesce(sum(count), 0) FROM character_items WHERE item_id = {Stacking}) + (SELECT coalesce(sum(count), 0) FROM letter_items WHERE item_id = {Stacking})", 20), "Auktion: jeder Trank ist genau einmal da");

        // The most offers of one character, and junk
        await ToAuctioneer(a);
        Outside(dir, $"WITH RECURSIVE n(i) AS (SELECT 1 UNION ALL SELECT i + 1 FROM n WHERE i < {Config.Now.Auction.MostListings}) INSERT INTO auctions (seller_id, seller_name, item_id, start_price) SELECT {pidA}, 'Verkauf', {Stacking}, 100 FROM n");
        potions = Uid(await Do(a, 115, 0, $"!item {Stacking} 5"), Stacking); // none is left in the bag
        await Fails(a, AuctionHouse.TooMany, "Auktion: höchstens 50 Angebote", Put(potions, 1, Each, Start, 0));
        foreach (int msg in new[] { AuctionHouse.Search, AuctionHouse.MySales, AuctionHouse.MyBids, AuctionHouse.PlaceBid, AuctionHouse.Buyout, AuctionHouse.Put, AuctionHouse.Cancel, AuctionHouse.Market })
            foreach (var value in new object?[] { null, "x", 1.5, new LuaTable(1L), long.MinValue, long.MaxValue, true, double.NaN, new string('x', 5000) })
                await Say(a, msg, value, value, value, value, value, value, value, value, value);
        await Until(a);
    }
}
