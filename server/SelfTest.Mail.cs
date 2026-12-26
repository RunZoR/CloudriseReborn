using System.Net;
using System.Net.Sockets;

namespace CloudriseReborn;

/// <summary>Letters with items and money. With a server of its own.</summary>
static partial class SelfTest
{
    const int Weapon = 83886282; // has values and does not stack
    static readonly int Stacking = Shops.On(3).Where(m => m.Shop > 0).SelectMany(m => Shops.GoodsOf(m.Shop)).First(t => Items.Of(t) is { Stack: >= 10, Sell: > 0 });

    static async Task<bool> Post()
    {
        var dir = Path.Combine(Path.GetTempPath(), "cloudrise-selftest-" + Guid.NewGuid().ToString("N"));
        using var stop = new CancellationTokenSource(TimeSpan.FromSeconds(60));
        try
        {
            Directory.CreateDirectory(dir);
            MailDatabase(Path.Combine(dir, "post-datenbank"));
            var accounts = new Accounts(dir);
            var game = new Game(dir, accounts);
            var listener = new TcpListener(IPAddress.Loopback, 0);
            var serve = Program.Serve(listener, game, stop.Token);
            await Mailing((IPEndPoint)listener.LocalEndpoint, accounts, dir, stop.Token);
            Expect(!serve.IsCompleted, "Post: der Server läuft nach allem noch");
            stop.Cancel();
            await serve;
            await game.Closed(TimeSpan.FromSeconds(3));
            Console.WriteLine("Teil Post bestanden");
            return true;
        }
        catch (Exception e) { Console.WriteLine("Teil Post FEHLGESCHLAGEN: " + e); return false; }
        finally { stop.Cancel(); if (Directory.Exists(dir)) try { Directory.Delete(dir, true); } catch (IOException) { } }
    }

    /// <summary>A database from before there were letters, then what is kept over a restart.</summary>
    static void MailDatabase(string dir)
    {
        Directory.CreateDirectory(dir);
        using (var c = Database.Open(Path.Combine(dir, Database.FileName))) Database.Upgrade(c, dir, Database.Steps[..7]);
        Outside(dir, "INSERT INTO characters (id, account, slot, name, class, level, money, saved_at) VALUES (1, 'a', 1, 'Anna', 1, 5, 700, '2026-01-01 00:00:00'), (2, 'b', 1, 'Bert', 2, 1, 0, '2026-01-01 00:00:00')");
        var now = DateTime.UtcNow;
        now = now.AddTicks(-(now.Ticks % TimeSpan.TicksPerSecond));
        var sword = Bag.Parcel.New(Weapon, 1);
        Letter One(long id, long to) => new(id, to, 1, "Anna", false, "Titel", "Text äöü", 5, 0, false, false, now, now.AddDays(30), new Dictionary<int, Bag.Parcel> { [1] = sword, [3] = Bag.Parcel.New(Stacking, 7) });
        using (var db = new Database(dir))
        {
            Expect(db.Load("a").Single()["prop_base_name"] is "Anna" && db.LastLetter() == 0 && db.Letters(2).Count == 0, "Post: ältere Datenbank erweitert, Charaktere unverändert");
            using (db.Together())
            {
                db.SaveLetter(One(10, 2));
                db.SaveLetter(One(11, 2));
                db.SaveLetter(One(12, 99)); // nobody has this number
                db.DeleteLetter(11);
                Expect(db.Letters(2).Single().Id == 10 && db.Letter(11) is null && db.LastLetter() == 12, "Post: schon vor dem Schreiben lesbar");
            }
            Expect(db.Flush(TimeSpan.FromSeconds(5)) && db.Letter(12) is null, "Post: ein Brief an niemanden stört die anderen nicht");
        }
        using (var db = new Database(dir))
        {
            var l = db.Letters(2).Single();
            Expect(l is { Id: 10, From: 1, Sender: "Anna", System: false, Title: "Titel", Content: "Text äöü", Money: 5 } && l.Sent == now, "Post: Brief nach einem Neustart gleich");
            Expect(l.Items.Count == 2 && l.Items[3].Count == 7 && l.Items[1].Uid == sword.Uid && Pickle.Dump(l.Items[1].Shown()) == Pickle.Dump(sword.Shown()), "Post: Waffe behält Nummer und Werte");
            Outside(dir, $"INSERT INTO letters (recipient_id, sender_name, title, money) VALUES (2, 'King', 'Von Hand', 50)");
            Outside(dir, $"INSERT INTO letter_items (letter_id, slot, item_id) SELECT max(id), 1, {Weapon} FROM letters");
            Expect(db.Letters(2) is { Count: 2 } two && two.Single(x => x.Id == 11) is { System: true, Money: 50, From: 0 } hand && hand.Items[1].Tid == Weapon && hand.Until > now.AddDays(29), "Post: ein Brief von Hand gilt sofort");
            Expect(db.ExpiredLetters(now).Count == 0 && db.ExpiredLetters(now.AddDays(31)).Count == 2, "Post: abgelaufene Briefe");
            db.Delete(1);
            Expect(db.Flush(TimeSpan.FromSeconds(5)) && db.Letter(10) is { From: 0, Sender: "Anna" }, "Post: der Brief bleibt, wenn der Absender gelöscht wird");
            db.Delete(2);
            Expect(db.Flush(TimeSpan.FromSeconds(5)) && Ask(dir, "SELECT (SELECT count(*) FROM letters) + (SELECT count(*) FROM letter_items)") == 0, "Post: mit der Figur verschwinden ihre Briefe");
        }

        // The bag: everything or nothing
        var bag = Bag.From(null, 1);
        bag.Pay(100);
        bag.Give(Weapon, 2);
        var (a, b) = (bag.Offerable(1)!, bag.Offerable(2)!);
        Expect(bag.Send([a, b], 101) is null && bag.Send([a, a], 0) is null && bag.Send([a with { Count = 2 }], 0) is null && bag.Send([a with { Uid = 1 }], 0) is null && bag.Money == 100 && bag.At(2, 2) is not null, "Post: Tasche gibt nur her, was da ist");
        bag.Held = [a.Uid];
        Expect(bag.Send([a], 0) is null, "Post: nichts aus einem laufenden Handel");
        bag.Held = [];
        var gone = bag.Send([a, b], 60)!;
        Expect(gone.Length == 2 && bag.Money == 40 && bag.At(2, 1) is null && bag.At(2, 2) is null, "Post: Gegenstände und Geld verlassen die Tasche");
        bag.Give(Weapon, 23);
        Expect(bag.Receive(gone[0]) && bag.Is(2, 24, a.Uid) && !bag.Receive(gone[1]) && bag.Save()["waiting"] is LuaTable { Array.Count: 0 }, "Post: volle Tasche nimmt nichts an");
    }

    static async Task Mailing(IPEndPoint game, Accounts accounts, string dir, CancellationToken stop)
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
        async Task<(Peer P, TcpClient Tcp, long Pid, List<object?[]> Said)> Join(string name, long pid = 0)
        {
            string account = Account(name);
            var (p, tcp, _) = await Enter(game, accounts.Issue(accounts.Find(account)!, IPAddress.Loopback), account, stop);
            if (pid == 0)
            {
                await Say(p, 304, new LuaTable().Set("prop_base_name", name).Set("prop_base_vocation", 1).Set("prop_base_skeleton", 1));
                pid = (long)((LuaTable)(await Get(p, 628))[1]!)["pid"]!;
            }
            await Say(p, 10, pid);
            await Get(p, 772);
            await p.Send(3, new byte[21]);
            return (p, tcp, pid, await Until(p));
        }
        static string Account(string name) => name.Replace('ä', 'a');
        var carrier = Shops.On(3).First(m => m.Shop == Shops.Post).Npc;
        async Task ToCarrier(Peer p)
        {
            await Say(p, 115, 0, $"!npc {carrier.Tid}");
            await Get(p, 772);
            await p.Send(3, new byte[21]);
            await Until(p);
        }
        // What is really on the disk
        async Task<bool> Saved(string sql, long wanted)
        {
            for (int i = 0; i < 60; i++) { if (Ask(dir, sql) == wanted) return true; await Task.Delay(50, stop); }
            Program.Log($"{sql}: {Ask(dir, sql)}");
            return false;
        }
        static string Money(long pid) => $"SELECT money FROM characters WHERE id = {pid}";
        static string Count(long pid, int tid) => $"SELECT coalesce(sum(count), 0) FROM character_items WHERE character_id = {pid} AND place = 2 AND item_id = {tid}";
        static LuaTable Bagged(List<object?[]> all, int tid) => all.Where(m => m is [12L, LuaTable]).SelectMany(m => ((LuaTable)m[1]!).Array).OfType<LuaTable>().Last(t => t["crt"] is LuaTable i && Equals(i["tid"], (long)tid));
        static LuaTable[] Listed(List<object?[]> all) => [.. ((LuaTable)Of(all, Mail.List)![1]!).Array.Cast<LuaTable>()];
        static LuaTable With(params (LuaTable Slot, long Count)[] items) => new([.. items.Select(i => (object?)new LuaTable(i.Slot["slot"], ((LuaTable)i.Slot["crt"]!)["uid"], i.Count, 2L))]);

        foreach (var (name, admin) in new[] { ("Absender", true), ("Empfänger", true), ("Fernab", false) }) accounts.SetPassword(Account(name), "ein gutes Wort", admin);
        var (a, tcpA, pidA, _) = await Join("Absender");
        using var closingA = tcpA;
        var (b, tcpB, pidB, _) = await Join("Empfänger");
        var (c, tcpC, pidC, _) = await Join("Fernab");
        await Fails(c, Mail.PostmanAway, "Post: nur beim Boten", 296, "Absender", "Hallo", "Text", 0, 0, new LuaTable(), 1);
        Expect(Listed(await Do(c, 363)).Length == 0, "Post: leere Liste (129)");
        await ToCarrier(a);
        await ToCarrier(b);
        Expect(Equals(Of(await Do(a, 11, carrier.Uid), Mail.Open)?[1], carrier.Uid), "Post: der Bote öffnet das Fenster (432)");
        Expect(((LuaTable)Of(await Do(a, 219, 3), 53)![2]!).Array.Cast<LuaTable>().Single(m => Equals(m["uuid"], carrier.Uid))["map_type"] is 8L, "Post: der Bote steht auf der Karte");
        await Do(a, 115, 0, "!money 1000");
        var sword = Bagged(await Do(a, 115, 0, $"!item {Weapon}"), Weapon);
        var potions = Bagged(await Do(a, 115, 0, $"!item {Stacking} 5"), Stacking);
        long swordUid = (long)((LuaTable)sword["crt"]!)["uid"]!;

        // To somebody who is there
        var said = await Do(a, 296, "Empfänger", "Für dich <b>", "Text mit äöü", 100, 0, With((sword, 1), (potions, 5)), 1);
        Expect(Of(said, Mail.Sent) is [_, "Empfänger", "Für dich <b>"] && said.FindIndex(m => Equals(m[0], 15L)) < said.FindIndex(m => Equals(m[0], 12L)), "Post: Brief verschickt (15), Titel unverändert");
        Expect(await Saved(Money(pidA), 1000 - 100 - 60) && await Saved(Count(pidA, Weapon), 0) && await Saved("SELECT count(*) FROM letter_items", 2), "Post: Porto 30 je Gegenstand, alles in einem Schritt gespeichert");
        var fresh = (LuaTable)Of(await Until(b), Mail.New)![1]!;
        long id = (long)fresh["mail_id"]!;
        Expect(fresh["type"] is 1L && fresh["status"] is "free" && fresh["title"] is "Für dich ‹b›" && fresh["sender_name"] is "Absender" && fresh["remit"] is 100L && fresh["charge"] is 0L
            && ((LuaTable)fresh["appendixes"]!)[1L] is LuaTable { Array: [(long)Weapon, 1L] } && fresh["content"] is null && (long)fresh["deadline"]! > DateTimeOffset.UtcNow.AddDays(29).ToUnixTimeMilliseconds(), "Post: neuer Brief wird gemeldet (220)");
        Expect(Listed(await Do(b, 363)).Single()["status"] is "free", "Post: Liste mit ungelesenem Brief");
        said = await Do(b, 165, id);
        var detail = (LuaTable)Of(said, Mail.Detail)![1]!;
        Expect(detail["content"] is "Text mit äöü" && Equals(((LuaTable)((LuaTable)detail["appendixes"]!)[1L]!)["uid"], swordUid) && Listed(await Do(b, 363)).Single()["status"] is "read", "Post: Inhalt (205), danach gelesen");
        await Fails(a, 4763304420719011787, "Post: fremde Briefe bleiben zu", 165, id);
        await Fails(a, 4763304420719011787, "Post: aus fremden Briefen nimmt man nichts", 190, id, 1);
        await Fails(b, 3660722462817673266, "Post: mit Inhalt lässt er sich nicht löschen", 44, id);

        // Taking twice at once
        await Say(b, 98, id);
        await Say(b, 98, id);
        await Say(b, 190, id, 1);
        await Say(b, 190, id, 1);
        said = await Until(b);
        Expect(said.Count(m => m is [323L, ..]) == 1 && said.Count(m => m is [740L, ..]) == 1 && Of(said, Mail.Error)?[1] is -1000989512402999306, "Post: ein Doppelklick gibt alles nur einmal");
        Expect(await Saved(Money(pidB), 100) && await Saved(Count(pidB, Weapon), 1) && await Saved($"SELECT uid FROM character_items WHERE character_id = {pidB} AND item_id = {Weapon} AND place = 2", swordUid)
            && await Saved("SELECT count(*) FROM letter_items", 1), "Post: Geld und dieselbe Waffe sind angekommen");
        sword = Bagged(said, Weapon);

        // Sending the rest back
        Expect(Equals(Of(await Do(b, 50, id), Mail.SentBack)?[1], id), "Post: zurückschicken (47)");
        var back = (LuaTable)Of(await Until(a), Mail.New)![1]!;
        Expect(back["type"] is 2L && back["title"] is "Returned: Für dich ‹b›" && back["remit"] is 0L && ((LuaTable)back["appendixes"]!)[1L] is LuaTable { Array: [_, 5L] }, "Post: der Absender bekommt den Rest zurück");
        await Fails(a, 6733415163406306200, "Post: Zurückgeschicktes geht nicht noch einmal zurück", 50, back["mail_id"]);
        await Do(a, 190, back["mail_id"], 1);
        Expect(Equals(Of(await Do(a, 44, back["mail_id"]), Mail.Deleted)?[1], back["mail_id"]) && await Saved(Count(pidA, Stacking), 5) && await Saved("SELECT count(*) FROM letters", 0), "Post: leerer Brief gelöscht (563)");

        // Payment on delivery, the recipient is offline while it is sent and the sender when it is paid
        tcpA.Dispose();
        await Fails(b, 3926430517285599909, "Post: Geld und Preis zugleich geht nicht", 296, "Absender", "Ware", "", 5, 70, With((sword, 1)), 1);
        Expect(Of(await Do(b, 296, "ABSENDER", "Ware", "", 0, 70, With((sword, 1)), 1), Mail.Sent) is not null && await Saved(Money(pidB), 70), "Post: Nachnahme an jemanden, der abgemeldet ist");
        tcpB.Dispose();
        (a, tcpA, _, said) = await Join("Absender", pidA);
        using var closingA2 = tcpA;
        fresh = (LuaTable)Of(said, Mail.New)![1]!;
        id = (long)fresh["mail_id"]!;
        Expect(fresh["charge"] is 70L && Listed(await Do(a, 363)).Length == 1, "Post: beim Anmelden wird der neue Brief gemeldet");
        await Fails(a, 5529314128347073686, "Post: erst zahlen, dann nehmen", 190, id, 1);
        await Say(a, 218, id);
        Expect((await Do(a, 218, id)).Count(m => m is [23L, ..]) == 1 && await Saved(Money(pidA), 840 - 70) && await Saved($"SELECT money FROM letters WHERE recipient_id = {pidB}", 70), "Post: nur einmal bezahlt (23), das Geld ist unterwegs");
        await Fails(a, 6733415163406306200, "Post: Bezahltes geht nicht zurück", 50, id);
        Expect(Of(await Do(a, 190, id, 1), Mail.ItemTaken) is [_, _, 1L, long] && await Saved(Count(pidA, Weapon), 1), "Post: nach dem Bezahlen abgeholt (740)");
        (b, tcpB, _, said) = await Join("Empfänger", pidB);
        using var closingB = tcpB;
        fresh = (LuaTable)Of(said, Mail.New)![1]!;
        Expect(fresh["title"] is "Paid: Ware" && fresh["remit"] is 70L, "Post: der Verkäufer bekommt sein Geld auch, wenn er abgemeldet war");
        await Do(b, 98, fresh["mail_id"]);
        Expect(await Saved(Money(pidB), 140), "Post: und kann es abholen (323)");

        // Full bag
        Expect(Of(await Do(a, 115, 0, $"!gift {Weapon} 9 Empfänger"), 378)?[3] is string yes && yes.Contains("on its way"), "Post: !gift schickt einen Brief vom Server");
        var letters = Listed(await Do(b, 363));
        Expect(letters.Length == 3 && letters.Count(l => l["type"] is 2L && l["title"] is "A gift for you") == 2, "Post: mehr als acht Gegenstände werden zwei Briefe");
        id = (long)letters.Single(l => ((LuaTable)l["appendixes"]!).Hash.Count + ((LuaTable)l["appendixes"]!).Array.Count == 8)["mail_id"]!;
        await Do(b, 115, 0, $"!item {Weapon} 24");
        await Fails(b, -1942975372930547621, "Post: volle Tasche, der Gegenstand bleibt im Brief", 190, id, 1);
        Expect(await Saved($"SELECT count(*) FROM letter_items WHERE letter_id = {id}", 8) && await Saved(Count(pidB, Weapon), 24), "Post: nichts verloren, nichts doppelt");

        // Refused
        foreach (var (error, what, m) in new (long, string, object?[])[]
        {
            (-2544701165572924110, "unbekannter Name", [296, "Niemand", "T", "x", 0, 0, null, 1]),
            (8699587472659921218, "an sich selbst", [296, "Absender", "T", "x", 0, 0, null, 1]),
            (-4485664928192537995, "zu wenig Geld", [296, "Empfänger", "T", "x", 100000, 0, null, 1]),
            (8195661421697139645, "negatives Geld", [296, "Empfänger", "T", "x", -5, 0, null, 1]),
            (-5281126955005840878, "negativer Preis", [296, "Empfänger", "T", "x", 0, -5, null, 1]),
            (-8279072550333054035, "Preis ohne Ware", [296, "Empfänger", "T", "x", 0, 5, null, 1]),
            (-8279072550333054035, "ohne Titel", [296, "Empfänger", " ", "x", 0, 0, null, 1]),
            (-8279072550333054035, "ganz leer", [296, "Empfänger", "T", "", 0, 0, null, 1]),
            (-8612847066955569857, "zu langer Titel", [296, "Empfänger", new string('x', 101), "x", 0, 0, null, 1]),
            (6286311583786558322, "zu langer Text", [296, "Empfänger", "T", new string('ä', 769), 0, 0, null, 1]),
            (-8279072550333054035, "ein Gegenstand, den man nicht hat", [296, "Empfänger", "T", "x", 0, 0, new LuaTable(new LuaTable(1L, 5L, 1L, 2L)), 1]),
        }) await Fails(a, error, "Post: " + what, m);
        Expect(await Saved(Money(pidA), 770), "Post: Abgelehntes kostet nichts");
        await Do(b, 396, pidA);
        await Fails(a, 7592236499101229982, "Post: Ignorierte können nicht schreiben", 296, "Empfänger", "T", "x", 0, 0, null, 1);
        await Fails(b, -8073520312982645207, "Post: an Ignorierte schreibt man nicht", 296, "Absender", "T", "x", 0, 0, null, 1);
        await Do(b, 375, pidA);
        foreach (int msg in new[] { 165, 296, 218, 190, 98, 50, 44, 130 })
            foreach (var value in new object?[] { null, "x", 1.5, new LuaTable(id), long.MinValue, true, new string('x', 5000) })
                await Say(a, msg, value, value, value, value, value, value);
        await Until(a);

        // Too old, a full box, a deleted character
        await Do(a, 296, "Fernab", "Alt", "", 10, 0, null, 1);
        await Until(c);
        Expect(await Saved($"SELECT count(*) FROM letters WHERE recipient_id = {pidC}", 1), "Post: Geld ohne Text geht");
        Outside(dir, $"UPDATE letters SET expires_at = '2026-01-01 00:00:00' WHERE recipient_id = {pidC}");
        Expect(Listed(await Do(c, 363)).Length == 0, "Post: Abgelaufenes ist nicht mehr zu sehen");
        Outside(dir, $"WITH RECURSIVE n(i) AS (SELECT 1 UNION ALL SELECT i + 1 FROM n WHERE i < 100) INSERT INTO letters (recipient_id, sender_name, kind, title) SELECT {pidC}, 'x', 'player', 'x' FROM n");
        await Fails(a, Mail.BoxFull, "Post: höchstens 100 Briefe im Kasten", 296, "Fernab", "T", "x", 0, 0, null, 1);
        Expect(Listed(await Do(c, 363)).Length == 100, "Post: die ganze Liste kommt an");
        Outside(dir, $"DELETE FROM letters WHERE sender_name = 'x'");
        potions = await Slot(a, Stacking);
        await Do(a, 296, "Fernab", "Zu spät", "", 0, 0, With((potions, 5)), 1);
        await c.Send(World.ClientLeave, []);
        await Say(c, 166, pidC);
        await Get(a, Mail.New);
        Expect(await Saved($"SELECT count(*) FROM letters WHERE recipient_id = {pidA} AND title = 'Returned: Zu spät'", 1) && await Saved($"SELECT count(*) FROM letters WHERE recipient_id = {pidC}", 0), "Post: vom gelöschten Empfänger kommt alles zurück");
        tcpC.Dispose();

        // Mass mail. An account without the role, next to the carrier
        accounts.SetPassword("Werber", "ein gutes Wort", true);
        var (w, tcpW, pidW, _) = await Join("Werber");
        await ToCarrier(w);
        await Do(w, 115, 0, "!money 5000");
        tcpW.Dispose();
        accounts.SetPassword("Werber", "ein gutes Wort", false);
        (w, tcpW, _, _) = await Join("Werber", pidW);
        using var closingW = tcpW;
        for (int i = 0; i < Mail.MostADay; i++) await Say(w, 296, "Empfänger", "Werbung", "Kauf!", 0, 0, null, 1);
        said = await Do(w, 296, "Empfänger", "Werbung", "Kauf!", 0, 0, null, 1);
        Expect(said.Count(m => m is [15L, ..]) == Mail.MostADay && Of(said, Mail.Error)?[1] is Mail.TooMany && await Saved(Money(pidW), 5000 - 30 * Mail.MostADay), "Post: höchstens 30 Briefe am Tag, jeder kostet Porto");

        // The bag as the server tells it on arrival: finds a stack
        async Task<LuaTable> Slot(Peer p, int tid)
        {
            await Say(p, 115, 0, "!map 3");
            await Get(p, 772);
            await p.Send(3, new byte[21]);
            var all = await Until(p);
            var pack = (LuaTable)((LuaTable)Of(all, 399)![1]!)["pack"]!;
            var (slot, item) = pack.Array.Select((v, i) => ((object)(long)(i + 1), v)).Concat(pack.Hash.Select(kv => (kv.Key, kv.Value))).First(e => e.Item2 is LuaTable t && Equals(t["tid"], (long)tid));
            await ToCarrier(p);
            return new LuaTable().Set("slot", slot).Set("crt", item);
        }
    }

    static long Ask(string dir, string sql)
    {
        using var c = Database.Open(Path.Combine(dir, Database.FileName));
        using var q = c.CreateCommand();
        q.CommandText = sql;
        return q.ExecuteScalar() is long n ? n : -1;
    }
}
