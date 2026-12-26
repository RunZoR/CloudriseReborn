using System.Net;
using System.Net.Sockets;

namespace CloudriseReborn;

/// <summary>Guilds with several players, some of them offline. With a server of its own.</summary>
static partial class SelfTest
{
    static async Task<bool> GuildPart()
    {
        var dir = Path.Combine(Path.GetTempPath(), "cloudrise-selftest-" + Guid.NewGuid().ToString("N"));
        using var stop = new CancellationTokenSource(TimeSpan.FromSeconds(60));
        try
        {
            Directory.CreateDirectory(dir);
            GuildDatabase(Path.Combine(dir, "gilden-datenbank"));
            var accounts = new Accounts(dir);
            var game = new Game(dir, accounts);
            var listener = new TcpListener(IPAddress.Loopback, 0);
            var serve = Program.Serve(listener, game, stop.Token);
            var running = game.RunWorld(stop.Token);

            await Guilding((IPEndPoint)listener.LocalEndpoint, accounts, dir, stop.Token);
            Expect(!serve.IsCompleted, "Gilden: der Server läuft nach allem noch");
            stop.Cancel();
            await serve;
            await game.Closed(TimeSpan.FromSeconds(3));
            Console.WriteLine("Teil Gilden bestanden");
            return true;
        }
        catch (Exception e) { Console.WriteLine("Teil Gilden FEHLGESCHLAGEN: " + e); return false; }
        finally { stop.Cancel(); if (Directory.Exists(dir)) try { Directory.Delete(dir, true); } catch (IOException) { } }
    }

    /// <summary>A database from before there were guilds, then what is kept over a restart.</summary>
    static void GuildDatabase(string dir)
    {
        Directory.CreateDirectory(dir);
        using (var c = Database.Open(Path.Combine(dir, Database.FileName))) Database.Upgrade(c, dir, Database.Steps[..9]);
        Outside(dir, "INSERT INTO characters (id, account, slot, name, class, level, money, saved_at) VALUES (1, 'a', 1, 'Anna', 1, 5, 700, '2026-01-01 00:00:00'), (2, 'b', 1, 'Bert', 2, 1, 0, '2026-01-01 00:00:00'), (3, 'c', 1, 'Cora', 2, 1, 0, '2026-01-01 00:00:00')");
        var now = DateTime.UtcNow;
        now = now.AddTicks(-(now.Ticks % TimeSpan.TicksPerSecond));
        Guild One(long id, string name, params long[] members) => new(id, name, 5, "Kommt!", "Hallo\näöü", now, [.. Enumerable.Range(1, 10).Select(n => new Guild.Rank(n, $"Rang {n}", 11 - n, n < 4, 1L << n | 2))],
            [.. members.Select((m, i) => new Guild.Member(m, i + 1, "Notiz", now))], []);
        using (var db = new Database(dir))
        {
            Expect(db.Load("a").Single()["prop_base_name"] is "Anna" && db.LastGuild() == 0 && db.GuildOf(1) == 0 && db.GuildEntries().Count == 0, "Gilden: ältere Datenbank erweitert, Charaktere unverändert");
            using (db.Together())
            {
                db.SaveGuild(One(5, "Wolken", 1, 2, 99) with { Askers = [new(3, now), new(98, now)] }); // 98 and 99 do not exist
                Expect(db.GuildOf(2) == 5 && db.GuildsAskedBy(3).Single() == 5 && db.GuildEntries().Single() is { Leader: "Anna", Members: 3 } && db.LastGuild() == 5, "Gilden: schon vor dem Schreiben lesbar");
            }
            Expect(db.Flush(TimeSpan.FromSeconds(5)) && db.Guild(5)!.Members.Count == 2 && db.Guild(5)!.Askers.Single().Pid == 3, "Gilden: wer nicht mehr da ist, stört die anderen nicht");
            // Somebody moves to another guild within one writing, in the order that would collide
            using (db.Together()) { db.SaveGuild(One(6, "Berge", 2)); db.SaveGuild(One(5, "Wolken", 1)); }
            Expect(db.Flush(TimeSpan.FromSeconds(5)) && db.GuildOf(2) == 6 && Ask(dir, "SELECT count(*) FROM guild_members") == 2, "Gilden: Wechsel der Gilde in einem Schritt");
            using (db.Together()) { db.SaveGuild(One(7, "Berge", 2)); db.DeleteGuild(6); }
            Expect(db.Flush(TimeSpan.FromSeconds(5)) && db.GuildOf(2) == 7 && db.Guild(6) is null, "Gilden: der Name einer aufgelösten Gilde ist frei");
        }
        using (var db = new Database(dir))
        {
            var g = db.Guild(5)!;
            Expect(g is { Name: "Wolken", Hobby: 5, Recruitment: "Kommt!", Notice: "Hallo\näöü" } && g.Founded == now && g.Ranks.Count == 10 && g.Ranks[2] == new Guild.Rank(3, "Rang 3", 8, true, 1L << 3 | 2) && g.Members.Single() == new Guild.Member(1, 1, "Notiz", now), "Gilden: nach einem Neustart gleich");
            Expect(Ask(dir, "SELECT count(*) FROM guild_members_by_name WHERE guild = 'Wolken' AND member = 'Anna' AND rank = 'Rang 1'") == 1, "Gilden: lesbare Übersicht für Menschen");
        }
        Outside(dir, "PRAGMA foreign_keys = OFF; DELETE FROM characters WHERE id = 1");
        using (var db = new Database(dir)) Expect(db.Guild(5) is null && db.Guild(7) is not null, "Gilden: ohne Mitglieder verschwindet eine Gilde beim Start");
    }

    static async Task Guilding(IPEndPoint game, Accounts accounts, string dir, CancellationToken stop)
    {
        var frames = new Dictionary<Peer, List<byte[]>>(); // property updates since the last look
        async Task<object?[]> Get(Peer p, long id) { while (true) if (await p.Next() is var f && p.LastType == 0 && Pickle.Unpack(f) is var m && Equals(m[0], id)) return m; }
        async Task<List<object?[]>> Until(Peer p)
        {
            var all = new List<object?[]>();
            frames[p] = [];
            await p.Send(2, new byte[13]);
            while (true)
            {
                var f = await p.Next();
                if (p.LastType == World.TimeSync) return all;
                if (p.LastType == 0) all.Add(Pickle.Unpack(f));
                else if (p.LastType == World.SyncUpdate) frames[p].Add(f);
            }
        }
        static Task Say(Peer p, params object?[] m) => p.Send(0xFF, Pickle.Pack(m));
        static object?[]? Of(List<object?[]> all, long id) => all.LastOrDefault(m => Equals(m[0], id));
        static long Why(List<object?[]> all) => Of(all, Guilds.Error)?[1] is long e ? e : 0;
        async Task<List<object?[]>> Do(Peer p, params object?[] m) { await Say(p, m); return await Until(p); }
        async Task Fails(Peer p, long error, string what, params object?[] m) { long e = Why(await Do(p, m)); Expect(e == error, $"Gilden: {what}{(e == error ? "" : $" ({e})")}"); }
        async Task<(Peer P, TcpClient Tcp, long Pid, List<object?[]> Said)> Join(string name, long pid = 0, bool admin = false)
        {
            accounts.SetPassword(name, "ein gutes Wort", admin);
            var (p, tcp, _) = await Enter(game, accounts.Issue(accounts.Find(name)!, IPAddress.Loopback), name, stop);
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
        async Task<List<object?[]>> Travel(Peer p, string command)
        {
            await Say(p, 115, 0, command);
            await Get(p, 772);
            await p.Send(3, new byte[21]);
            return await Until(p);
        }
        async Task<bool> Saved(string sql, long wanted)
        {
            for (int i = 0; i < 60; i++) { if (Ask(dir, sql) == wanted) return true; await Task.Delay(50, stop); }
            Program.Log($"{sql}: {Ask(dir, sql)}");
            return false;
        }
        static LuaTable T(object? o) => (LuaTable)o!;
        static object?[] Row(object? o) => [.. T(o).Array];
        static object?[] Founding(string name, long hobby = 4) => [554, name, 0, hobby];
        bool Wears(Peer p, long pid, long guild, string name) => frames[p].Any(f => f.AsSpan().SequenceEqual(World.Guild(pid, guild, name)));
        async Task<long> Invited(Peer p) => (long)T(T(Of(await Until(p), Guilds.Box)![1]).Array[0])["msg_id"]!;

        var (a, tcpA, pidA, _) = await Join("Leiter", admin: true);
        var (b, tcpB, pidB, _) = await Join("Vize");
        var (c, tcpC, pidC, _) = await Join("Mitglied");
        var (x, tcpX, pidX, _) = await Join("Fremd");
        using var closingA = tcpA; using var closingX = tcpX;
        foreach (var name in new[] { "Vize", "Mitglied" }) await Do(a, 115, 0, $"!level 15 {name}");

        // Founding
        var office = Shops.On(3).First(m => m.Shop == Shops.Guild).Npc;
        await Travel(a, $"!npc {office.Tid}");
        Expect(Equals(Of(await Do(a, 11, office.Uid), Guilds.Open)?[1], office.Uid), "Gilden: der Verwalter öffnet das Fenster (675)");
        Expect(T(Of(await Do(a, 219, 3), 53)![2]).Array.Cast<LuaTable>().Single(m => Equals(m["uuid"], office.Uid))["map_type"] is 22L, "Gilden: der Verwalter steht auf der Karte");
        await Fails(b, Guilds.TooFarAway, "gründen nur beim Verwalter", Founding("Wolken"));
        await Fails(a, 2694226957570071588, "gründen erst ab Stufe 15", Founding("Wolken"));
        await Do(a, 115, 0, "!level 15");
        await Fails(a, -4746857794983958869, "gründen kostet Geld", Founding("Wolken"));
        await Do(a, 115, 0, "!money 25000");
        foreach (var (error, what, name, hobby) in new (long, string, string, long)[]
        {
            (-7388988100674348736, "Name zu kurz", " W ", 4), (-7388988100674348736, "Name zu lang", new('W', 21), 4), (6991423945836850535, "Name mit Auszeichnung", "<b>Wolken", 4),
            (6991423945836850535, "Name mit Link", "[link]", 4), (6991423945836850535, "Name mit Steuerzeichen", "Wol\u200bken", 4), (-8211391768160872371, "ohne Spielweise", "Wolken", 0), (-8211391768160872371, "falsche Spielweise", "Wolken", 8),
        }) await Fails(a, error, what, Founding(name, hobby));
        Expect(await Saved($"SELECT money FROM characters WHERE id = {pidA}", 25000), "Gilden: Abgelehntes kostet nichts");
        await Say(a, Founding(" Wolken "));
        await Say(a, Founding("Zweite"));
        var said = await Until(a);
        Expect(Of(said, Guilds.Welcome) is [_, "Wolken"] && Why(said) == -784338509190221403 && await Saved($"SELECT money FROM characters WHERE id = {pidA}", 15000) && await Saved("SELECT count(*) FROM guilds", 1), "Gilden: gegründet, ein Doppelklick zahlt nur einmal");
        long id = Ask(dir, "SELECT id FROM guilds");
        var all = Of(said, Guilds.Enter)!;
        Expect(T(all[1]) is var info && info["name"] is "Wolken" && Equals(info["leader_id"], pidA) && info["leader_name"] is "Leiter" && info["hobby"] is 4L && info["member_capacity"] is 50L && T(T(info["title_info"])[1L])["name"] is "Leader"
            && T(all[2]) is var me && Equals(me["id"], pidA) && me["title"] is 1L && T(all[3])[1L] is 2046L && T(all[3])[4L] is 16L && all.Length == 6, "Gilden: Angaben zur eigenen Gilde (683)");
        Expect(T(T(Of(said, Guilds.MemberList)![1])[pidA]) is var leader && leader["online"] is true && leader["offline_time"] is 0L && leader["title"] is 1L, "Gilden: Mitgliederliste (161)");
        Expect(Wears(a, pidA, id, "Wolken"), "Gilden: Name über dem Kopf (106, 107)");
        await Fails(b, -6298873926711528359, "ohne Gilde keine Ankündigung", 60, "Hallo");
        await Fails(b, 2457416545797695144, "ohne Gilde kein Gildenchat", 115, 6, "Hallo", null);

        // Inviting
        await Fails(a, -4236917544571818487, "sich selbst einladen", 534, pidA);
        await Fails(a, -4236917544571818487, "einen Unbekannten einladen", 56, "Niemand");
        await Fails(a, 8162612666248528583, "einladen erst ab Stufe 10", 534, pidX);
        await Do(a, 115, 0, "!level 10 Fremd");
        await Do(b, 396, pidA);
        await Fails(a, Friends.IgnoredByTarget, "Ignorierte können nicht einladen", 56, "Vize");
        Expect(Of(await Until(b), Guilds.Box) is null, "Gilden: der andere sieht davon nichts");
        await Do(b, 375, pidA);
        await Do(a, 56, "VIZE");
        said = await Until(b);
        var box = T(T(Of(said, Guilds.Box)![1]).Array[0]);
        long number = (long)box["msg_id"]!;
        Expect(box["tag"] is "guild" && Row(box["pinfo"]) is [long from, "Leiter", "Wolken", 0L] && from == pidA, "Gilden: Einladung über den Namen (656)");
        await Fails(a, -2674947858234891256, "nicht zweimal einladen", 534, pidB);
        await Fails(x, -3474562716046588840, "eine fremde Einladung annehmen", 433, pidA, 1, number);
        await Fails(b, -3474562716046588840, "eine erfundene Einladung annehmen", 433, pidA, 1, number + 1);
        await Say(b, 433, pidA, 1, number);
        await Say(b, 433, pidA, 1, number);
        await Say(b, 104, number); // the client closes the box itself
        said = await Until(b);
        Expect(Of(said, Guilds.Welcome) is [_, "Wolken"] && said.Count(m => m is [683L, ..]) == 1 && T(said.Last(m => m is [161L, ..])[1]).Hash.Count == 2, "Gilden: angenommen, doppelt zählt einmal");
        said = await Until(a);
        Expect(Of(said, Guilds.Joined) is [_, _, LuaTable came] && Equals(came["pid"], pidB) && came["title"] is 5L && came["online"] is true && Of(said, Guilds.InviteDeclined) is null, "Gilden: die anderen sehen den Neuen (350)");
        await Do(a, 534, pidC);
        number = await Invited(c);
        await Do(c, 104, number);
        Expect(Of(await Until(a), Guilds.InviteDeclined) is [_, _, "Mitglied"], "Gilden: Nein zu einer Einladung (104, 26)");
        await Fails(a, -2674947858234891256, "nach einem Nein nicht gleich noch einmal", 534, pidC);

        // Ranks: a new member may only speak
        foreach (var (what, m) in new (string, object?[])[] { ("einladen", [534, pidC]), ("entfernen", [20, pidA]), ("Ankündigung", [60, "x"]), ("Werbetext", [36, "x"]), ("Spielweise", [133, 1]), ("Rang vergeben", [539, pidA, 5]),
            ("Rechte", [340, 5, new LuaTable().Set(3, true)]), ("Leitung", [155, pidB]), ("Notiz", [55, pidA, "x"]), ("Bewerber", [450, pidC, 1]) }) await Fails(b, -8607542151222925755, "ohne Recht: " + what, m);
        await Fails(a, -4599206097067492220, "unbenutzter Rang", 539, pidB, 7);
        await Fails(a, -8607542151222925755, "einen zweiten Leiter gibt es nicht", 539, pidB, 1);
        await Fails(a, -8607542151222925755, "der Leiter bleibt Leiter", 539, pidA, 2);
        await Fails(a, -5741375533428409547, "Rang für einen Fremden", 539, pidX, 2);
        await Do(a, 539, pidB, 2);
        Expect(Of(await Until(b), Guilds.Changed) is [_, _, LuaTable up] && Equals(up["pid"], pidB) && up["title"] is 2L && await Saved($"SELECT rank FROM guild_members WHERE character_id = {pidB}", 2), "Gilden: neuer Rang (552)");
        await Fails(b, -8607542151222925755, "niemand wirft den Leiter hinaus", 20, pidA);
        await Do(a, 115, 0, "!level 16 Vize");
        Expect(Of(await Until(b), Guilds.Changed) is [_, _, LuaTable grown] && Equals(grown["pid"], pidB) && Equals(grown["lv"], (long)Levels.First + 15), "Gilden: eine neue Stufe kommt sofort an (552)");

        // Applying, also while everybody is away
        await Fails(c, 8295498490870706125, "bei einer unbekannten Gilde bewerben", 37, id + 5);
        Expect(Why(await Do(c, 37, id)) == -2964246886667824565 && Of(await Until(b), Guilds.Applied) is [_, _, LuaTable card] && Row(card) is [long asks, "Mitglied", 51L, 1L, ..] && asks == pidC, "Gilden: Bewerbung kommt an (390)");
        await Fails(c, -4394502503231612153, "zweimal bewerben", 37, id);
        await Say(a, 450, pidC, 1);
        await Say(b, 450, pidC, 1); // both say yes at the same time
        await Until(a);
        await Until(b);
        said = await Until(c);
        Expect(said.Count(m => m is [180L, ..]) == 1 && await Saved("SELECT count(*) FROM guild_members", 3) && await Saved("SELECT count(*) FROM guild_applications", 0), "Gilden: zwei nehmen zugleich an, einmal aufgenommen");
        await Do(x, 37, id);
        tcpX.Dispose();
        await Task.Delay(200, stop);
        await Do(b, 450, pidX, 0);
        Expect(await Saved("SELECT count(*) FROM guild_applications", 0) && Ask(dir, $"SELECT count(*) FROM guild_members WHERE character_id = {pidX}") == 0, "Gilden: Bewerber abgelehnt, der abgemeldet ist");
        await Fails(b, 7550829887659513449, "wer sich nicht beworben hat", 450, pidX, 1);
        (x, tcpX, _, _) = await Join("Fremd", pidX);
        await Do(x, 37, id);
        tcpX.Dispose();
        await Until(b);
        await Task.Delay(200, stop);
        await Do(b, 450, pidX, 1);
        said = await Until(a);
        Expect(Of(said, Guilds.Joined) is [_, _, LuaTable away] && away["online"] is false && (long)away["offline_time"]! > DateTimeOffset.UtcNow.AddMinutes(-5).ToUnixTimeMilliseconds(), "Gilden: aufgenommen, während er abgemeldet ist");
        (x, tcpX, _, said) = await Join("Fremd", pidX);
        using var closingX2 = tcpX;
        Expect(Of(said, Guilds.Enter) is not null && T(Of(said, Guilds.MemberList)![1]).Hash.Count == 4 && said.All(m => m is not [193L, ..]), "Gilden: beim Anmelden ist er dabei");
        Expect(Of(await Until(a), Guilds.Changed) is [_, _, LuaTable on] && Equals(on["pid"], pidX) && on["online"] is true, "Gilden: die anderen sehen ihn kommen");

        // Offline and back
        tcpC.Dispose();
        LuaTable? off = null;
        for (int i = 0; i < 40 && off is null; i++) { await Task.Delay(50, stop); off = Of(await Until(a), Guilds.Changed)?[2] as LuaTable; }
        Expect(Equals(off?["pid"], pidC) && off!["online"] is false && off["offline_time"] is long and > 0, "Gilden: abgemeldet mit Uhrzeit");

        // Chat
        await Say(a, 115, 6, "Hallo Gilde", null);
        await Until(a);
        Expect((await Until(b)).Any(m => m is [_, 6L, _, "Hallo Gilde", ..]) && (await Until(x)).Any(m => m is [_, 6L, _, "Hallo Gilde", ..]), "Gilden: Gildenchat (Kanal 6)");
        await Do(x, 396, pidA);
        await Do(a, 115, 6, "Noch einmal", null);
        Expect((await Until(b)).Any(m => m is [_, 6L, _, "Noch einmal", ..]) && !(await Until(x)).Any(m => m is [_, 6L, ..]), "Gilden: Ignorierte sind auch dort still");
        await Do(x, 375, pidA);
        await Do(a, 340, 5, new LuaTable().Set(4, false));
        Expect(Of(await Until(x), Guilds.RightsOf) is [_, _, 5L, LuaTable now] && now[4L] is false && now[2L] is false, "Gilden: Rechte eines Rangs geändert (436)");
        await Fails(x, 6021968497441746949, "ohne Recht kein Gildenchat", 115, 6, "Hallo", null);
        await Fails(a, 1570255535049843324, "Rechte des Leiters bleiben", 340, 1, new LuaTable().Set(4, false));
        await Fails(a, -5167163209946497556, "unbekanntes Recht", 340, 5, new LuaTable().Set(11, true));
        await Fails(a, -5167163209946497556, "Recht mit falschem Wert", 340, 5, new LuaTable().Set(2, 1L));

        // Names and order of the ranks
        LuaTable Used(params bool[] v) => new([.. v.Concat(Enumerable.Repeat(false, 10 - v.Length)).Cast<object?>()]);
        LuaTable names = new([.. Enumerable.Range(1, 10).Select(n => (object?)$"Rang <{n}>")]), order = new([.. Enumerable.Range(1, 10).Select(n => (object?)(long)n)]);
        await Fails(a, 761341845978677590, "ein Rang mit Mitgliedern bleibt", 119, Used(true, true), names, order);
        await Fails(a, -6362476911131427154, "mindestens zwei Ränge", 119, Used(true), names, order);
        await Fails(a, 8663389837110484944, "der Leiter steht oben", 119, Used(false, true, true, true, true), names, order);
        await Fails(a, 8663389837110484944, "jeder Platz nur einmal", 119, Used(true, true, true, true, true), names, new LuaTable([.. Enumerable.Repeat((object?)1L, 10)]));
        await Fails(a, 4782964324944113897, "Rangname zu kurz", 119, Used(true, true, true, true, true), new LuaTable([.. Enumerable.Repeat((object?)"x", 10)]), order);
        await Fails(a, 8663389837110484944, "unvollständige Ränge", 119, Used(true, true), new LuaTable("ab"), order);
        await Do(a, 119, Used(true, true, true, false, true), names, order);
        Expect(Of(await Until(b), Guilds.Field) is [_, _, "title_info", LuaTable ranks, ..] && T(ranks[2L])["name"] is "Rang ‹2›" && T(ranks[4L])["usable"] is false && await Saved("SELECT usable FROM guild_ranks WHERE rank = 4", 0), "Gilden: Ränge umbenannt (649)");

        // Texts
        await Do(b, 60, "Treffen <b>heute</b>\n[link]");
        Expect(Of(await Until(x), Guilds.Field) is [_, _, "notice", "Treffen ‹b›heute‹/b›\n(link)", ..], "Gilden: Ankündigung kommt ohne Auszeichnung an");
        await Fails(b, 2078393765845342203, "Ankündigung zu lang", 60, new string('ä', 131));
        await Fails(b, -5334666589396460008, "Werbetext zu lang", 36, new string('ä', 101));
        await Fails(x, 8975880404661385423, "Notiz zu lang", 55, pidX, new string('ä', 21));
        await Do(b, 36, "Wir suchen dich");
        await Do(b, 133, 3);
        await Do(x, 55, pidX, "Heiler");
        Expect(Of(await Until(a), Guilds.Changed) is [_, _, LuaTable memo] && memo["memo"] is "Heiler", "Gilden: eigene Notiz geht immer");
        await Fails(x, -8607542151222925755, "Notiz an einen Höheren", 55, pidA, "x");

        // The list
        said = await Do(x, 288, 1, 1);
        Expect(Of(said, Guilds.List) is [_, LuaTable { Array: [LuaTable entry] }, 1L, 1L] && entry["name"] is "Wolken" && entry["leader_name"] is "Leiter" && entry["member_sum"] is 4L && entry["recruit"] is "Wir suchen dich" && entry["hobby"] is 3L, "Gilden: Gildenliste (302)");
        Expect(Of(await Do(x, 288, 99999, 4), Guilds.List) is [_, LuaTable { Array.Count: 0 }, 1L, 1L], "Gilden: Liste nach Spielweise");
        Expect(Of(await Do(x, 75, "wOLK", true), Guilds.FoundList) is [_, LuaTable { Array.Count: 1 }, ..], "Gilden: Suche nach Namen (175)");

        // A client that was loading a map meanwhile gets everything anew
        await Say(a, 115, 0, "!map 3");
        await Get(a, 772);
        await Do(b, 60, "Neu");
        await a.Send(3, new byte[21]);
        said = await Until(a);
        Expect(said.FindIndex(m => m is [193L, ..]) is >= 0 and var clear && clear < said.FindIndex(m => m is [683L, ..]) && T(Of(said, Guilds.Enter)![1])["notice"] is "Neu", "Gilden: nach dem Laden wieder auf dem Stand");
        await Until(a);
        Expect(Of(await Travel(a, "!map 3"), Guilds.Enter) is null, "Gilden: ohne Änderung kommt sie nicht noch einmal");

        // Leaving, removing
        await Fails(a, 8836223801820629518, "der Leiter kann nicht austreten", 470);
        await Until(x);
        await Do(b, 20, pidX);
        said = await Until(x);
        Expect(Of(said, Guilds.YouAreOut) is [_, "Vize"] && Of(said, Guilds.Clear) is not null && Wears(x, pidX, 0, "") && Of(await Until(a), Guilds.Kicked) is [_, _, LuaTable by, LuaTable whom] && Row(by)[1] is "Vize" && Row(whom)[1] is "Fremd", "Gilden: entfernt (332, 568)");
        await Fails(x, 2457416545797695144, "danach kein Gildenchat mehr", 115, 6, "Hallo", null);
        await Do(b, 20, pidC);
        Expect(await Saved("SELECT count(*) FROM guild_members", 2), "Gilden: auch wer abgemeldet ist, lässt sich entfernen");
        (c, tcpC, _, said) = await Join("Mitglied", pidC);
        using var closingC = tcpC;
        Expect(Of(said, Guilds.Enter) is null, "Gilden: er ist danach in keiner Gilde");

        // An invitation of somebody who has lost the right to
        await Do(b, 534, pidC);
        number = await Invited(c);
        await Do(a, 539, pidB, 5);
        await Fails(c, -3474562716046588840, "die Einladung eines Herabgestuften gilt nicht", 433, pidB, 1, number);
        await Do(a, 539, pidB, 3);

        // Handing over
        await Fails(a, 7586880217614534725, "Leitung nur an den zweiten Rang", 155, pidB);
        await Fails(a, -5741375533428409547, "Leitung nur an Mitglieder", 155, pidX);
        await Do(a, 539, pidB, 2);
        await Say(a, 155, pidB);
        await Say(a, 155, pidB);
        said = await Until(a);
        Expect(said.Count(m => m is [481L, ..]) == 1 && Of(said, Guilds.NewLeader) is [_, _, long was, long next, 2L] && was == pidA && next == pidB && Why(said) == -8607542151222925755 && await Saved("SELECT character_id FROM guild_members WHERE rank = 1", pidB)
            && await Saved($"SELECT rank FROM guild_members WHERE character_id = {pidA}", 2), "Gilden: Leitung übergeben (481, 782), nur einmal");
        await Until(b);
        Expect(Of(await Do(b, 60, "Ich leite"), Guilds.Field) is not null, "Gilden: der Neue hat alle Rechte");

        // A leader cannot be deleted, nobody else can delete it either
        await b.Send(World.ClientLeave, []);
        await Say(b, 166, pidB);
        while (true) if (await Get(b, Guilds.Error) is [_, 240333363180540929]) break;
        await Say(c, 166, pidB);
        await Until(c);
        Expect(await Saved($"SELECT count(*) FROM characters WHERE id = {pidB}", 1), "Gilden: der Leiter lässt sich nicht löschen");
        tcpB.Dispose();
        (b, tcpB, _, _) = await Join("Vize", pidB);
        using var closingB = tcpB;

        // The last place, two at once
        Outside(dir, "WITH RECURSIVE n(i) AS (SELECT 1 UNION ALL SELECT i + 1 FROM n WHERE i < 47) INSERT INTO characters (id, account, slot, name, class, saved_at) SELECT 5000 + i, 'voll', i, 'Voll' || i, 1, '2026-01-01 00:00:00' FROM n");
        Outside(dir, $"INSERT INTO guild_members (guild_id, character_id, rank) SELECT {id}, id, 5 FROM characters WHERE account = 'voll'");
        await Do(x, 37, id);
        await Do(c, 37, id);
        await Say(a, 450, pidX, 1);
        await Say(b, 450, pidC, 1);
        var (one, two) = (await Until(a), await Until(b));
        Expect(await Saved("SELECT count(*) FROM guild_members", 50) && (Why(one) == 8457769490467261685) != (Why(two) == 8457769490467261685), "Gilden: den letzten Platz bekommt nur einer");
        Outside(dir, "DELETE FROM characters WHERE account = 'voll'");
        Expect(Of(await Do(a, 288, 1, 7), Guilds.List) is [_, LuaTable { Array: [LuaTable less] }, ..] && less["member_sum"] is 3L, "Gilden: Änderungen von Hand gelten sofort");

        // Deleting a member and leaving
        var (gone, tcpGone, pidGone, left, tcpLeft) = Ask(dir, $"SELECT count(*) FROM guild_members WHERE character_id = {pidX}") == 1 ? (x, tcpX, pidX, c, tcpC) : (c, tcpC, pidC, x, tcpX);
        await Until(a);
        await gone.Send(World.ClientLeave, []);
        await Say(gone, 166, pidGone);
        Expect((await Get(a, Guilds.Gone))[2] is long lost && lost == pidGone && await Saved("SELECT count(*) FROM guild_members", 2), "Gilden: ein gelöschter Charakter verlässt die Gilde (118)");
        tcpGone.Dispose();
        await Until(b);
        Expect(Why(await Do(a, 470)) == -6694436055095692905 && Of(await Until(b), Guilds.Gone) is [_, _, long who] && who == pidA && Wears(a, pidA, 0, ""), "Gilden: austreten (118, 193)");

        // Two found a guild with the same name at the same moment
        accounts.SetPassword("Vize", "ein gutes Wort", true);
        await Until(left);
        await Do(a, 115, 0, "!money 20000 " + (left == x ? "Fremd" : "Mitglied"));
        await Do(a, 115, 0, "!level 15 " + (left == x ? "Fremd" : "Mitglied"));
        await Travel(a, $"!npc {office.Tid}");
        await Travel2(left, left == x ? "Fremd" : "Mitglied");
        await Fails(a, 3252447508942911810, "derselbe Name in anderer Schreibweise", Founding("WOLKEN"));
        await Task.WhenAll(Say(a, Founding("Ägypten")), Say(left, Founding("ägypten")));
        (one, two) = (await Until(a), await Until(left));
        Expect((Why(one) == 3252447508942911810) != (Why(two) == 3252447508942911810) && await Saved("SELECT count(*) FROM guilds", 2), "Gilden: zwei gründen zugleich mit demselben Namen, einer gewinnt");

        // Disbanding
        async Task<string> Told(Peer p, string line) => Of(await Do(p, 115, 0, line), World.ChatMessage)?[3] as string ?? "";
        Expect((await Told(b, "!guild disband")).Contains("disband Wolken") && (await Told(b, "!guild disband Falsch")).Contains("disband Wolken") && await Saved("SELECT count(*) FROM guilds", 2), "Gilden: auflösen nur mit dem Namen");
        accounts.SetPassword("Vize", "ein gutes Wort", false);
        Expect(Of(await Do(b, 115, 0, "!guild disband wolken"), Guilds.Dissolved) is [_, _, "Wolken"] && Wears(b, pidB, 0, "") && await Saved("SELECT count(*) FROM guilds", 1), "Gilden: aufgelöst (511), auch ohne Verwalter zu sein");
        await Fails(b, -6298873926711528359, "danach ohne Gilde", 470);

        // Nonsense
        foreach (int msg in new[] { 554, 37, 450, 534, 56, 433, 470, 20, 539, 55, 340, 119, 36, 60, 133, 288, 75, 155 })
            foreach (var value in new object?[] { null, "x", 1.5, new LuaTable(id), long.MinValue, true, new string('x', 5000) })
                await Say(b, msg, value, value, value);
        said = await Until(b);
        Expect(said.Count > 0 && Of(await Do(a, 288, 1, 7), Guilds.List) is not null, "Gilden: Unsinn schadet nicht");

        async Task Travel2(Peer p, string name)
        {
            await Say(a, 115, 0, $"!summon {name}");
            await Get(p, 772);
            await p.Send(3, new byte[21]);
            await Until(p);
            await Until(a);
        }
    }
}
