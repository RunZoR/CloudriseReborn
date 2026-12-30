using System.Net;
using System.Net.Sockets;

namespace CloudriseReborn;

/// <summary>The shop window: the file with the goods, orders that must not go through, buying, wearing, and what the database keeps.</summary>
static partial class SelfTest
{
    static void MallFile(string dir)
    {
        var now = new DateTime(2026, 6, 1, 12, 0, 0, DateTimeKind.Utc);
        var ids = Mall.All.Where(x => x.Value is { Klass: 3, Sold: true }).Select(x => x.Key).Take(2).ToArray();
        int ride = Mounts.All.First(m => m.Value.Open).Key;
        Expect(Mall.Parse($"[{{ \"mount\": {ride}, \"price\": 100 }}]").List(1, now).Hash.Single().Value is LuaTable { } sold && Convert.ToInt32(sold["class"]) == 5 && Convert.ToInt32(sold["customID"]) == ride && Throws<InvalidDataException>(() => Mall.Parse($"[{{ \"mount\": {ride}, \"exterior\": {ids[0]}, \"price\": 100 }}]"))
            && Throws<InvalidDataException>(() => Mall.Parse("[{ \"mount\": 1, \"price\": 100 }]")), "Shop: Mounts in der Warenliste");
        string One(string more, int id = 0) => $"{{ \"exterior\": {(id == 0 ? ids[0] : id)}, \"price\": 100{more} }}";
        Expect(new[] { "", "{}", "[null]", $"[{One("")}, {One("")}]", $"[{One("", 99999999)}]", $"[{One(", \"prise\": 1")}]", $"[{One(", \"salePrice\": 100")}]", $"[{One(", \"until\": \"morgen\"")}]", $"[{{ \"exterior\": {ids[0]} }}]" }
            .All(t => Throws<InvalidDataException>(() => Mall.Parse(t))), "Shop: Fehler in der Warenliste werden gemeldet");
        var g = Mall.Parse($"// Kommentar\n[{One(", \"salePrice\": 60, \"saleFrom\": \"2026-06-01 12:00\", \"saleUntil\": \"2026-06-02\", \"until\": \"2026-06-03\"")}]").Goods.Single();
        Expect(g.PriceAt(now) == 60 && g.PriceAt(now.AddSeconds(-1)) == 100 && g.PriceAt(now.AddDays(1)) == 100 && g.IsOnSale(now.AddDays(1)) && !g.IsOnSale(now.AddDays(2)), "Shop: Angebote und Verkauf enden pünktlich");
        Expect(!Mall.Parse($"[{One(", \"active\": false")}]").Goods.Single().IsOnSale(now) && Mall.Parse($"[{One(", \"active\": false")}]").List(1, now).Hash.Count == 0, "Shop: abgeschaltete Waren fehlen");

        Directory.CreateDirectory(dir);
        var example = Mall.Load(dir);
        Expect(Enumerable.Range(1, 3).All(body => new[] { 1, 2, 3, 8, 9, 10 }.All(tab => example.Goods.Any(x => x.Exterior != 0 && Mall.All[x.Exterior] is var e && e.Tab == tab && (e.Bodies >> body & 1) == 1))) && example.Goods.Count(x => x.Mount != 0) is >= 12 and <= 16 && example.Goods.All(x => x.Mount != 0 ? Mounts.All[x.Mount].Card : Mall.All[x.Exterior].HasCards) && example.Goods.Count is > 50 and < 400,
            "Shop: das Beispiel füllt jeden Reiter für jede Figur");
        var banners = new Banners(dir);
        Expect(banners.List(example, 1, now).Array.Count == 0, "Shop: ohne Bilder keine Werbeflächen");
        var picture = new byte[Banners.Piece * 2 + 5];
        new Random(1).NextBytes(picture);
        Directory.CreateDirectory(Path.Combine(dir, Banners.Folder));
        File.WriteAllBytes(Path.Combine(dir, Banners.Folder, "bottom.png"), picture);
        var advert = Mall.Parse($"[{One(", \"banner\": 2")}]");
        var on = new ShopSettings { TopOff = false, BottomOff = false };
        Expect(banners.List(advert, 1, now).Array.Count == 0, "Shop: Werbeflächen sind aus, solange sie niemand einschaltet");
        var shown = (LuaTable)banners.List(advert, Enumerable.Range(1, 3).First(b => (Mall.All[ids[0]].Bodies >> b & 1) == 1), now, on).Array.Single()!;
        var name = (string)shown["image"]!;
        var parts = Enumerable.Range(0, 3).Select(i => banners.Part(name, i)!.Value).ToArray();
        Expect(shown["position"] is 2 && shown["show_goods"] is string show && show == $"{ids[0]}#{ids[0]}#{ids[0]}" && Convert.FromBase64String(string.Concat(parts.Select(p => p.Data))).SequenceEqual(picture) && parts.Select(p => p.Last).SequenceEqual([false, false, true])
            && banners.Part(name, 3) is null && banners.Part(name, -1) is null && banners.Part("../shop", 0) is null && Throws<InvalidDataException>(() => Mall.Parse($"[{One(", \"banner\": 3")}]"))
            && Mall.Parse(Mall.Write(advert.Goods)).Goods.Single().Banner == 2, "Shop: Werbebild in Stücken, Klick zeigt die Ware");
        File.WriteAllText(Path.Combine(dir, Mall.FileName), "kaputt");
        Expect(Mall.Load(dir).Goods.Count == 0 && File.ReadAllText(Path.Combine(dir, Mall.FileName)) == "kaputt", "Shop: eine fehlerhafte Liste bleibt liegen, der Server läuft weiter");
    }

    /// <summary>A database from before there was a shop.</summary>
    static void MallDatabase(string dir)
    {
        Directory.CreateDirectory(dir);
        using (var c = Database.Open(Path.Combine(dir, Database.FileName))) Database.Upgrade(c, dir, Database.Steps[..1]);
        Outside(dir, "INSERT INTO characters (id, account, slot, name, class, money, saved_at) VALUES (7, 'local', 1, 'Alt', 1, 55, '2026-01-01 00:00:00')");
        int id = Mall.All.First(x => x.Value.Klass == 3 && x.Value.Fits(1, 1)).Key;
        using (var db = new Database(dir))
        {
            var old = db.Load("local").Single();
            Expect(db.LoadAccount("local")["coins"] is null && ((LuaTable)old[IStorage.ItemKey]!)["money"] is 55L && File.Exists(Path.Combine(dir, "backup", $"vor-version-{Database.Steps.Length}", Database.FileName)), "Shop: ältere Datenbank gesichert und erweitert, Charakter unverändert");
            var s = Mall.State.From(Wallet.From(db.LoadAccount("local")), null, 1, 1);
            s.Wallet.Buy(id, 300);
            Expect(s.Coins == Config.Now.Shop.StartCoins - 300 && s.Wear(26, id) && !s.Wear(25, id) && Throws<InvalidOperationException>(() => s.Wallet.Buy(id, 1)), "Shop: Startguthaben, Kauf, nur auf den passenden Platz");
            db.Save(7, IStorage.MallKey, s.Save());
            db.SaveAccount("local", s.Wallet.Save());
            Expect(db.LoadAccount("local")["coins"] is long soon && soon == s.Coins && db.LoadAccount("other")["coins"] is null, "Shop: Konto sofort lesbar, jedes für sich");
            Expect(db.Flush(TimeSpan.FromSeconds(5)), "Shop: gespeichert");
        }
        using (var db = new Database(dir))
        {
            var wallet = Wallet.From(db.LoadAccount("local"));
            var s = Mall.State.From(wallet, (LuaTable)db.Load("local").Single()[IStorage.MallKey]!, 1, 1);
            Expect(s.Coins == Config.Now.Shop.StartCoins - 300 && s.Has(id) && s.Worn.Single() == (26, id), "Shop: Münzen, Kleidung und was angezogen ist nach einem Neustart");
            Expect(!Mall.State.From(wallet, (LuaTable)db.Load("local").Single()[IStorage.MallKey]!, 4, 1).Worn.Any(), "Shop: unpassende Kleidung wird nicht angezogen");
            Expect(Throws<Microsoft.Data.Sqlite.SqliteException>(() => Outside(dir, "UPDATE account_shop SET coins = -1")), "Shop: kein negatives Guthaben");
            db.Delete(7);
            Expect(db.Flush(TimeSpan.FromSeconds(5)), "Shop: Charakter gelöscht");
            Outside(dir, "CREATE TABLE left_over (n INTEGER CHECK (n = 0)); INSERT INTO left_over SELECT count(*) FROM character_outfits"); // fails if something is left
            Expect(Wallet.From(db.LoadAccount("local")) is { IsNew: false } left && left.Has(id) && left.Coins == s.Coins, "Shop: Münzen und Kleidung bleiben dem Konto, neue Figuren bekommen kein zweites Startguthaben");
        }
    }

    /// <summary>A database in which coins, clothes and mounts belonged to each character.</summary>
    static void AccountDatabase(string dir)
    {
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir, Config.FileName), "{ \"shop\": { \"startCoins\": 1000 } }");
        using (var c = Database.Open(Path.Combine(dir, Database.FileName))) Database.Upgrade(c, dir, Database.Steps[..3]);
        string Hero(int pid, string account, string coins) => $"INSERT INTO characters (id, account, slot, name, class, saved_at, shop_coins) VALUES ({pid}, '{account}', {pid}, 'N{pid}', 1, '2026-01-01 00:00:00', {coins});";
        string Has(int pid, int id, int price, string slot = "NULL") => $"INSERT INTO character_exteriors (character_id, exterior_id, price, worn_slot) VALUES ({pid}, {id}, {price}, {slot});";
        Outside(dir, string.Concat(
            Hero(1, "one", "700"), Has(1, 11, 300, "26"), Hero(2, "one", "1000"), Hero(3, "one", "NULL"),            // one shopped, one did not, one never entered
            Hero(4, "earned", "1400"), Has(4, 11, 600), Hero(5, "earned", "0"), Has(5, 12, 1000, "26"),              // 1000 earned, 1600 spent
            Hero(6, "same", "700"), Has(6, 11, 300, "26"), Hero(7, "same", "700"), Has(7, 11, 300, "26"),            // both have the same coat
            Hero(8, "rider", "400"), Hero(9, "rider", "1000"), "INSERT INTO character_mounts (character_id, mount_id, favourite) VALUES (8, 21, 1), (9, 21, 0), (9, 22, 1);",
            Hero(10, "new", "NULL")));
        using var db = new Database(dir);
        long? Coins(string account) => db.LoadAccount(account)["coins"] as long?;
        long[] Clothes(string account) => [.. ((LuaTable)db.LoadAccount(account)["exteriors"]!).Array.Select(e => (long)((LuaTable)e!).Array[0]!)];
        Expect(Coins("one") == 700 && Coins("earned") == 1000 && Coins("same") == 700 && Coins("rider") == 400 && Coins("new") is null, "Shop: Guthaben je Konto zusammengelegt, Startguthaben einmal, Verdientes bleibt");
        Expect(Clothes("one") is [11] && Clothes("earned") is [11, 12] && Clothes("same") is [11] && ((LuaTable)db.LoadAccount("rider")["mounts"]!).Array.Count == 2, "Shop: alles Gekaufte gehört dem Konto");
        LuaTable? Part(string account, int pid, string part) => db.Load(account).Single(a => Equals(a["pid"], (long)pid))[part] as LuaTable;
        Expect(Part("same", 7, IStorage.MallKey)?.Array is [LuaTable { Array: [26L, 11L] }] && Part("one", 2, IStorage.MallKey) is null && Part("rider", 9, IStorage.MountKey)?.Array is [22L]
            && File.Exists(Path.Combine(dir, "backup", $"vor-version-{Database.Steps.Length}", Database.FileName)), "Shop: jede Figur behält, was sie trägt, Sicherung davor");
    }

    static async Task Malls(IPEndPoint game, Accounts accounts, CancellationToken stop)
    {
        accounts.SetPassword("Kundin", "ein gutes Wort", false);
        accounts.SetPassword("Zuschauer", "ein gutes Wort", true);

        async Task<object?[]> Get(Peer p, long id) { while (true) if (await p.Next() is var f && p.LastType == 0 && Pickle.Unpack(f) is var m && Equals(m[0], id)) return m; }
        async Task<(Peer P, TcpClient Tcp, byte[] Enter, List<object?[]> Said)> Join(string account, string name, long pid = 0)
        {
            var (p, tcp, _) = await Enter(game, accounts.Issue(accounts.Find(account)!, IPAddress.Loopback), account, stop);
            p.WithMall = true;
            if (pid == 0)
            {
                await p.Send(0xFF, Pickle.Pack(304, new LuaTable().Set("prop_base_name", name).Set("prop_base_vocation", 1).Set("prop_base_skeleton", 1).Set(IStorage.MallKey, new LuaTable().Set("coins", 999999))));
                pid = (long)((LuaTable)(await Get(p, 628))[1]!)["pid"]!;
            }
            await p.Send(0xFF, Pickle.Pack(10, pid));
            await Get(p, 772);
            await p.Send(3, new byte[21]);
            byte[] enter;
            do enter = await p.Next(); while (p.LastType != World.SyncEnter);
            return (p, tcp, enter, await Until(p, []));
        }
        // Everything up to the answer to a clock message
        async Task<List<object?[]>> Until(Peer p, List<byte[]> updates)
        {
            var all = new List<object?[]>();
            await p.Send(2, new byte[13]);
            while (true)
            {
                var f = await p.Next();
                if (p.LastType == World.TimeSync) return all;
                if (p.LastType == 0) all.Add(Pickle.Unpack(f));
                if (p.LastType == World.SyncUpdate) updates.Add(f);
            }
        }
        static bool Holds(byte[] frame, int id) => frame.AsSpan().IndexOf(Pickle.Pack(id).AsSpan(1)) >= 0;
        static object?[]? Of(List<object?[]> all, long id) => all.LastOrDefault(m => Equals(m[0], id));

        var (viewer, tcpViewer, _, _) = await Join("Zuschauer", "Zuschauer");
        using var closingViewer = tcpViewer;
        var (buyer, tcpBuyer, _, said) = await Join("Kundin", "Kundin");
        using var closingBuyer = tcpBuyer;
        Expect(Of(said, 102) is [_, LuaTable { Hash.Count: 0 }, ..] && Of(said, 368) is [_, _, 2000L, ..], "Shop: 2000 Münzen zum Start, ein mitgeschicktes Guthaben gilt nicht");
        long buyerPid;
        await buyer.Send(0xFF, Pickle.Pack(292));
        buyerPid = (long)(await Get(buyer, 228))[1]!;

        await buyer.Send(0xFF, Pickle.Pack(177, 0));
        var goods = ((LuaTable)(await Get(buyer, 778))[1]!).Hash.Select(kv => (LuaTable)kv.Value!).Where(g => g["class"] is not 5L).ToArray();
        Expect((await Get(buyer, 140))[1] is LuaTable { Array.Count: 0 }, "Shop: Liste der Werbeflächen zu den Waren");
        long Price(LuaTable g) => g["discount_price"] is long and > 0 and var sale ? sale : (long)g["price"]!;
        LuaTable Wish(LuaTable g, long? price = null, long count = 1) => new LuaTable().Set("id", g["id"]).Set("num", count).Set("price", price ?? Price(g)).Set("customID", g["customID"]);
        async Task<long> Order(long pay, long bound, object? gift, params LuaTable[] wishes)
        {
            await buyer.Send(0xFF, Pickle.Pack(34, 1, pay, bound, new LuaTable([.. wishes]), null, gift));
            return (long)(await Get(buyer, 667))[1]!;
        }
        Mall.Exterior What(LuaTable g) => Mall.All[(int)(long)g["customID"]!];
        var mine = goods.Where(g => What(g).Fits(1, 1)).ToArray();
        var coat = mine.First(g => What(g).Klass == 3 && g["discount_price"] is > 0L);
        var hair = mine.First(g => What(g).Klass == 2);
        var foreign = goods.First(g => !What(g).Fits(1, 1));
        Expect(goods.All(g => g["marks"] is "" && g["relate_ids"] is "" && g["sort"] is long && g["class"] is long && g["name"] is LText) && goods.Any(g => g["home_sort"] is long) && coat["discount_date_end"] is string { Length: 19 }, "Shop: Waren vollständig, Startseite und Angebot mit Ende");

        Expect(await Order(1, 0, null, Wish(coat, 1)) == 23 && await Order((long)coat["price"]!, 0, null, Wish(coat, (long)coat["price"]!)) == 23, "Shop: falscher Preis");
        Expect(await Order(0, 0, null, Wish(coat)) == 1015 && await Order(-Price(coat), 0, null, Wish(coat)) == 1015, "Shop: falsche Summe");
        Expect(await Order(Price(coat), Price(coat), null, Wish(coat)) == 25 && await Order(Price(coat), 0, new LuaTable().Set("pid", 1), Wish(coat)) == 20, "Shop: keine gebundenen Münzen, keine Geschenke");
        Expect(await Order(Price(coat) * 2, 0, null, Wish(coat), Wish(coat)) == 24 && await Order(0, 0, null, Wish(coat, null, 0)) == 24 && await Order(-5, 0, null, Wish(coat, null, -1)) == 24, "Shop: jedes Stück nur einmal");
        Expect(await Order(Price(foreign), 0, null, Wish(foreign)) == 306 && await Order(5, 0, null, new LuaTable().Set("id", 99999999).Set("num", 1).Set("price", 5)) == 4 && await Order(0, 0, null) == 101, "Shop: unpassend, unbekannt, leer");
        var many = mine.OrderByDescending(Price).Take(8).ToArray();
        Expect(await Order(many.Sum(Price), 0, null, [.. many.Select(g => Wish(g))]) == 2, "Shop: zu wenig Münzen, es wird nichts gekauft");
        await buyer.Send(0xFF, Pickle.Pack(34)); // nonsense
        Expect((long)(await Get(buyer, 667))[1]! == 4, "Shop: unvollständige Bestellung");
        int id = (int)(long)coat["customID"]!, hairId = (int)(long)hair["customID"]!;
        await buyer.Send(0xFF, Pickle.Pack(429, 26, id));
        Expect(Of(await Until(buyer, []), 263) is null, "Shop: was man nicht hat, kann man nicht tragen");

        await buyer.Send(0xFF, Pickle.Pack(34, 1, Price(coat) + Price(hair), 0, new LuaTable(Wish(coat), Wish(hair)), null, null));
        said = await Until(buyer, []);
        long left = 2000 - Price(coat) - Price(hair);
        Expect(Of(said, 667) is [_, 0L, ..] && said.Count(m => Equals(m[0], 371L)) == 2 && said.Count(m => Equals(m[0], 437L)) == 2 && Of(said, 368)?[2] is long rest && rest == left
            && ((LuaTable)Of(said, 745)![1]!)[(long)id] is 1L, "Shop: gekauft, Münzen abgezogen");
        Expect(await Order(Price(coat), 0, null, Wish(coat)) == 308, "Shop: kein zweites Mal");

        List<byte[]> own = [], seen = [];
        await Until(viewer, []);
        await buyer.Send(0xFF, Pickle.Pack(429, 25, id)); // a coat is no hair
        await buyer.Send(0xFF, Pickle.Pack(429, 26, id));
        await buyer.Send(0xFF, Pickle.Pack(429, 25, hairId));
        said = await Until(buyer, own);
        await Until(viewer, seen);
        Expect(said.Count(m => Equals(m[0], 263L)) == 2 && Holds(own[^1], id) && Holds(own[^1], hairId) && Holds(seen[^1], id) && Holds(seen[^1], hairId), "Shop: angezogen, der andere Spieler sieht es");
        await buyer.Send(0xFF, Pickle.Pack(322, 25));
        await buyer.Send(0xFF, Pickle.Pack(322, 25));
        said = await Until(buyer, own);
        await Until(viewer, seen);
        Expect(said.Count(m => Equals(m[0], 355L)) == 1 && !Holds(seen[^1], hairId) && Holds(seen[^1], id), "Shop: wieder ausgezogen");

        await viewer.Send(0xFF, Pickle.Pack(115, 0, "!coins 500 Kundin"));
        Expect((await Get(viewer, 378))[3] is string told && told.Contains($"{left + 500} shop coins") && Of(await Until(buyer, []), 368)?[2] is long more && more == left + 500, "Shop: Verwalter gibt Münzen");

        // The character selection shows the same as the world
        await buyer.Send(0xFF, Pickle.Pack(292));
        var shown = (LuaTable)((LuaTable)(await Get(buyer, 228))[2]!).Array.Single()!;
        Expect(shown["prop_sys_equips"] is LuaTable looks && Equals(looks[26L], (long)id) && looks[25L] is null && looks.Hash.Count + looks.Array.Count > 1 && shown["prop_sys_show_exterior"] is true && shown["prop_sys_show_equip_head"] is false && shown["prop_sys_show_equip_weapon"] is true
            && IStorage.Parts.All(p => shown[p] is null), "Shop: die Charakterauswahl zeigt Ausrüstung und Kleidung");
        await buyer.Send(0xFF, Pickle.Pack(429, 25, hairId));
        await buyer.Send(0xFF, Pickle.Pack(292));
        shown = (LuaTable)((LuaTable)(await Get(buyer, 228))[2]!).Array.Single()!;
        Expect(((LuaTable)shown["prop_sys_equips"]!)[25L] is long style && style == hairId && shown["prop_sys_show_equip_head"] is true, "Shop: und die Frisur");
        await buyer.Send(0xFF, Pickle.Pack(322, 25));
        await Until(buyer, []);
        tcpBuyer.Dispose();
        while (true) { await viewer.Next(); if (viewer.LastType == World.SyncLeave) break; }
        var (again, tcpAgain, enter, back) = await Join("Kundin", "", buyerPid);
        using var closingAgain = tcpAgain;
        Expect(Of(back, 368)?[2] is long kept && kept == left + 500 && Of(back, 102) is [_, LuaTable { Hash.Count: 2 }, _, LuaTable { Hash.Count: 1 }] && Holds(enter, id), "Shop: nach neuer Anmeldung noch da und angezogen");
        byte[] met;
        do met = await viewer.Next(); while (viewer.LastType != World.SyncEnter);
        Expect(Holds(met, id), "Shop: wer dazukommt, sieht die Kleidung sofort");

        // A second character of the same account, in the game at the same time
        var (sister, tcpSister, _, hers) = await Join("Kundin", "Schwester");
        using var closingSister = tcpSister;
        Expect(Of(hers, 368)?[2] is long shared && shared == left + 500 && Of(hers, 102) is [_, LuaTable { Hash.Count: 2 }, _, LuaTable { Hash.Count: 0 }], "Shop: die zweite Figur hat Münzen und Kleidung des Kontos, trägt aber nichts davon");
        var next = mine.First(g => What(g).Klass == 3 && g != coat);
        await Until(again, []);
        await sister.Send(0xFF, Pickle.Pack(34, 1, Price(next), 0, new LuaTable(Wish(next)), null, null));
        Expect(Of(said = await Until(sister, []), 667) is [_, 0L, ..] && Of(said, 306) is null, "Shop: die zweite Figur kauft");
        back = await Until(again, []);
        Expect(Of(back, 371)?[1] is long gift && gift == (long)next["customID"]! && Of(back, 368)?[2] is long now && now == left + 500 - Price(next), "Shop: die erste bekommt Stück und Guthaben sofort");
        await again.Send(0xFF, Pickle.Pack(34, 1, Price(next), 0, new LuaTable(Wish(next)), null, null));
        Expect(Of(await Until(again, []), 667) is [_, 308L, ..], "Shop: das Konto kauft nichts doppelt");
        await again.Send(0xFF, Pickle.Pack(429, 26, next["customID"]));
        Expect(Of(await Until(again, []), 263) is not null, "Shop: und kann es anziehen");
        await viewer.Send(0xFF, Pickle.Pack(115, 0, "!coins 100 Schwester"));
        await Get(sister, 368);
        await viewer.Send(0xFF, Pickle.Pack(115, 0, "!coins 100 Kundin"));
        Expect((await Get(sister, 368))[2] is long both && both == left + 700 - Price(next), "Shop: Münzen für eine Figur kommen beim Konto an");

        // Buying again without a new login. The client unlocks the window of the purchase only with 667, 306 belongs to an exchange
        long before = left + 700 - Price(next);
        var third = mine.Where(g => g != coat && g != hair && g != next).MinBy(Price)!;
        await sister.Send(0xFF, Pickle.Pack(34, 1, Price(third), 0, new LuaTable(Wish(third)), null, null));
        said = await Until(sister, []);
        Expect(Of(said, 667) is [_, 0L, ..] && Of(said, 306) is null && Of(said, 371)?[1] is long extra && extra == (long)third["customID"]! && Of(said, 368)?[2] is long less && less == before - Price(third), "Shop: ein zweiter Kauf in derselben Anmeldung");
    }
}
