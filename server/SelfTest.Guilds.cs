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
            db.SaveGuild(db.Guild(5)! with { Level = 3, Exp = 12, Tokens = 34, Day = "2026-01-01", DayExp = 5, Week = "2026-01-01", Kind = 2, NextKind = 1, Activity = 77, Tasks = new Dictionary<int, long> { [3] = 9 }, Votes = [new(1, 101)],
                BankRights = [new(2, 1, true, false)], Abilities = [new(2, now, null), new(101, now, now.AddDays(7))] });
            db.SaveGuildBank(5, new() { [(2, 60)] = new(77, 83886282, 3, false, null, null) });
            db.SaveGuildBank(99, new() { [(1, 1)] = new(78, 83886282, 3, false, null, null) }); // there is no such guild
            Expect(db.GuildBank(5).Count == 1 && db.Flush(TimeSpan.FromSeconds(5)) && Ask(dir, "SELECT count(*) FROM guild_bank_items") == 1, "Gilden: Lager einer aufgelösten Gilde wird nicht gespeichert");
        }
        using (var db = new Database(dir))
        {
            var g = db.Guild(5)!;
            Expect(g is { Name: "Wolken", Hobby: 5, Recruitment: "Kommt!", Notice: "Hallo\näöü" } && g.Founded == now && g.Ranks.Count == 10 && g.Ranks[2] == new Guild.Rank(3, "Rang 3", 8, true, 1L << 3 | 2) && g.Members.Single() == new Guild.Member(1, 1, "Notiz", now), "Gilden: nach einem Neustart gleich");
            Expect(g is { Level: 3, Exp: 12, Tokens: 34, Day: "2026-01-01", DayExp: 5, Week: "2026-01-01", Kind: 2, NextKind: 1, Activity: 77 } && g.Tasks[3] == 9 && g.Votes.Single() == new Guild.Vote(1, 101) && g.BankRights.Single() == new Guild.BankRight(2, 1, true, false)
                && g.Abilities.SequenceEqual([new(2, now, null), new(101, now, now.AddDays(7))]) && db.GuildBank(5) is { Count: 1 } bank && bank[(2, 60)] is { Uid: 77, Tid: 83886282, Count: 3 }, "Gilden: Stufe, Fähigkeiten, Aufgaben und Lager nach einem Neustart gleich");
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
        Expect(T(all[1]) is var info && info["name"] is "Wolken" && Equals(info["leader_id"], pidA) && info["leader_name"] is "Leiter" && info["hobby"] is 4L && info["member_capacity"] is 50L && info["resource"] is LuaTable && T(T(info["title_info"])[1L])["name"] is "Leader"
            && T(all[2]) is var me && Equals(me["id"], pidA) && me["title"] is 1L && T(all[3])[1L] is 2046L && T(all[3])[4L] is 16L && all.Length == 6 && T(all[5]).Array is { Count: Guilds.Ranks } limits && limits.All(l => l is 0L)
            && T(info["resource"]).Array is { Count: 7 } stocks && stocks.All(l => l is 0L), "Gilden: Angaben zur eigenen Gilde (683)");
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
        await Fails(x, -3474562716046588840, "eine fremde Einladung annehmen", 433, pidA, 0, number);
        await Fails(b, -3474562716046588840, "eine erfundene Einladung annehmen", 433, pidA, 0, number + 1);
        await Say(b, 433, pidA, 0, number);
        await Say(b, 433, pidA, 0, number);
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
        await Do(a, 534, pidX);
        await Do(x, 433, pidA, 1, await Invited(x));
        Expect(Of(await Until(a), Guilds.InviteDeclined) is [_, _, "Fremd"], "guilds: 1 declines an invitation, 0 accepts it (433)");

        // The menu of a name in the chat offers an invitation only with guildID 0 in the link
        await Do(x, 115, 5, "Hallo", null);
        Expect(Of(await Until(a), World.ChatMessage) is [_, 5L, string free, "Hallo", ..] && free.Contains($"pid=\"{pidX}\"") && free.Contains(" guildID=\"0\" guildName=\"\"]"), "guilds: the chat link of a player without a guild says so (378)");
        await Do(b, 115, 5, "Hallo", null);
        Expect(Of(await Until(a), World.ChatMessage) is [_, 5L, string taken, "Hallo", ..] && taken.Contains($" guildID=\"{id}\" guildName=\"Wolken\"]"), "guilds: the chat link of a member names the guild (378)");

        // Ranks: a new member may only speak
        foreach (var (what, m) in new (string, object?[])[] { ("einladen", [534, pidC]), ("entfernen", [20, pidA]), ("Ankündigung", [60, "x"]), ("Werbetext", [36, "x"]), ("Spielweise", [133, 1]), ("Rang vergeben", [539, pidA, 5]),
            ("Rechte", [340, 5, new LuaTable().Set(3, true)]), ("Leitung", [155, pidB]), ("Notiz", [55, pidA, "x"]), ("Bewerber", [450, pidC, 0]) }) await Fails(b, -8607542151222925755, "ohne Recht: " + what, m);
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
        await Say(a, 450, pidC, 0);
        await Say(b, 450, pidC, 0); // both say yes at the same time
        await Until(a);
        await Until(b);
        said = await Until(c);
        Expect(said.Count(m => m is [180L, ..]) == 1 && await Saved("SELECT count(*) FROM guild_members", 3) && await Saved("SELECT count(*) FROM guild_applications", 0), "Gilden: zwei nehmen zugleich an, einmal aufgenommen");
        await Do(x, 37, id);
        tcpX.Dispose();
        await Task.Delay(200, stop);
        await Do(b, 450, pidX, 1);
        Expect(await Saved("SELECT count(*) FROM guild_applications", 0) && Ask(dir, $"SELECT count(*) FROM guild_members WHERE character_id = {pidX}") == 0, "Gilden: Bewerber abgelehnt, der abgemeldet ist");
        await Fails(b, 7550829887659513449, "wer sich nicht beworben hat", 450, pidX, 0);
        (x, tcpX, _, _) = await Join("Fremd", pidX);
        await Do(x, 37, id);
        tcpX.Dispose();
        await Until(b);
        await Task.Delay(200, stop);
        await Do(b, 450, pidX, 0);
        said = await Until(a);
        Expect(Of(said, Guilds.Joined) is [_, _, LuaTable away] && away["online"] is false && (long)away["offline_time"]! > DateTimeOffset.UtcNow.AddMinutes(-5).ToUnixTimeMilliseconds(), "Gilden: aufgenommen, während er abgemeldet ist");
        (x, tcpX, _, said) = await Join("Fremd", pidX);
        using var closingX2 = tcpX;
        Expect(Of(said, Guilds.Enter) is not null && T(Of(said, Guilds.MemberList)![1]).Hash.Count == 4 && said.All(m => m is not [193L, ..]), "Gilden: beim Anmelden ist er dabei");
        Expect((await Until(a)).Any(m => m is [552L, _, LuaTable on] && Equals(on["pid"], pidX) && on["online"] is true), "Gilden: die anderen sehen ihn kommen");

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
        await Fails(c, -3474562716046588840, "die Einladung eines Herabgestuften gilt nicht", 433, pidB, 0, number);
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

        // The last place, two at once. First its login must be written, otherwise that overwrites what comes from outside
        await Saved($"SELECT count(*) FROM guild_members WHERE character_id = {pidB} AND seen_day <> ''", 1);
        Outside(dir, "WITH RECURSIVE n(i) AS (SELECT 1 UNION ALL SELECT i + 1 FROM n WHERE i < 47) INSERT INTO characters (id, account, slot, name, class, saved_at) SELECT 5000 + i, 'voll', i, 'Voll' || i, 1, '2026-01-01 00:00:00' FROM n");
        Outside(dir, $"INSERT INTO guild_members (guild_id, character_id, rank) SELECT {id}, id, 5 FROM characters WHERE account = 'voll'");
        await Do(x, 37, id);
        await Do(c, 37, id);
        await Say(a, 450, pidX, 0);
        await Say(b, 450, pidC, 0);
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

        await Growing();

        // Levels, abilities, tasks and the bank, with a new guild
        async Task Growing()
        {
            var (l, tcpL, pidL, _) = await Join("Kassenwart", admin: true);
            var (m, tcpM, pidM, _) = await Join("Sparer");
            using var closingL = tcpL; using var closingM = tcpM;
            foreach (var name in new[] { "Kassenwart", "Sparer" }) await Do(l, 115, 0, $"!level 15 {name}");
            await Do(l, 115, 0, "!money 20000");
            await Travel(l, $"!npc {office.Tid}");
            var said = await Do(l, Founding("Sparverein"));
            await Saved("SELECT count(*) FROM guilds WHERE name = 'Sparverein'", 1);
            long id = Ask(dir, "SELECT id FROM guilds WHERE name = 'Sparverein'");
            static LuaTable Info(List<object?[]> all) => T(Of(all, Guilds.Enter)![1]);
            Expect(Info(said) is var fresh && fresh["lv"] is 1L && fresh["exp"] is 0L && fresh["daily_exp"] is 5000L && fresh["vitality"] is 0L && fresh["bank_page"] is 1L && fresh["quest_progress_type"] is 1L && fresh["quest_progress_ready"] is 0L, "Gilden: eine neue hat Stufe 1, keine Marken und eine Seite Lager");
            var bits = T(Of(said, Guilds.Enter)![4]);
            Expect(T(bits[1L])[6L] is 3L && T(bits[2L])[1L] is 3L && T(bits[5L])[1L] is 1L && T(bits[5L])[2L] is 0L, "Gilden: Rechte am Lager je Rang");
            var abilities = T(Of(said, Guilds.AllAbilities)![1]);
            Expect(T(abilities[2L])["activate_time"] is > 0L && T(abilities[4L])["activate_time"] is 0L && T(abilities[7L])["buy_time"] is 0L && T(Of(said, Guilds.AllVotes)![1])[101L] is LuaTable && Of(said, Guilds.AllTasks) is [_, long, 0L, 0L, LuaTable, LuaTable], "Gilden: Fähigkeiten, Stimmen und Aufgaben (210, 530, 188)");
            await Do(l, 534, pidM);
            await Say(m, 433, pidL, 0, await Invited(m));
            await Until(m);
            await Until(l);

            // Buying
            const long NotYet = 8342059592154831987, Poor = 5425312826368609882;
            await Fails(m, -8607542151222925755, "ohne Recht keine Fähigkeit kaufen", 351, 2);
            await Fails(l, NotYet, "Fähigkeit einer höheren Stufe", 351, 4);
            await Fails(l, 7760992967351606199, "unbekannte Fähigkeit", 351, 9999);
            await Fails(l, Poor, "ohne Gildenmarken", 351, 2);
            said = await Do(l, 115, 0, "!guild exp 100000");
            Expect(Of(said, Guilds.Exp) is [_, long, 5000L, 5000L] && said.Any(x => x is [649L, _, "lv", 4L, ..]) && await Saved($"SELECT level * 100000 + exp FROM guilds WHERE id = {id}", 405000), "Gilden: Erfahrung hebt die Stufe, der Rest bleibt (127)");
            Expect(T(T(Of(await Until(m), Guilds.AllAbilities)![1])[4L])["activate_time"] is > 0L, "Gilden: mit der Stufe werden Fähigkeiten frei");
            await Do(m, 115, 0, "!guild tokens 5000");
            Expect(await Saved($"SELECT tokens FROM guilds WHERE id = {id}", 0), "Gilden: Marken schenken darf nur ein Verwalter");
            await Do(l, 115, 0, "!guild tokens 1000");
            await Fails(l, NotYet, "erst die Fähigkeit davor", 351, 7);
            await Until(m);
            await Say(l, 351, 2);
            await Say(l, 351, 2);
            said = await Until(l);
            Expect(Why(said) == 6696742044901476926 && Of(said, Guilds.BankPages) is [_, _, 2L] && said.Any(x => x is [652L, _, 7L, LuaTable seven] && seven["activate_time"] is > 0L) && await Saved($"SELECT tokens FROM guilds WHERE id = {id}", 900), "Gilden: Lagerseite gekauft, ein Doppelklick zahlt nur einmal");
            Expect(Of(await Until(m), Guilds.OneAbility) is not null, "Gilden: die anderen sehen den Kauf (652)");
            said = await Do(l, 351, 4);
            Expect(said.Any(x => x is [649L, _, "member_capacity", 80L, ..]) && Of(await Do(l, 75, "Sparverein"), Guilds.FoundList) is [_, LuaTable { Array: [LuaTable shown] }, ..] && shown["lv"] is 4L && shown["member_capacity"] is 80L, "Gilden: mehr Plätze, auch in der Liste");
            await Do(l, 351, 3);
            Expect(await Saved($"SELECT tokens FROM guilds WHERE id = {id}", 800), "Gilden: was hier nichts bewirkt, lässt sich nicht kaufen");
            for (int week = 0; week < 4; week++) said = await Do(l, 351, 101);
            Expect(T(Of(said, Guilds.OneAbility)![3])["usable_time"] is 2419200000L, "Gilden: Fähigkeit für vier Wochen im Voraus");
            await Fails(l, 306128842280613596, "nicht länger als vier Wochen", 351, 101);
            await Fails(m, -2515775521577540076, "nur wöchentliche Fähigkeiten empfehlen", 383, 2, true);
            Expect(Of(await Do(m, 383, 105, true), Guilds.OneVote) is [_, _, LuaTable vote] && vote["support_num"] is 1L && vote["is_support"] is true, "Gilden: Fähigkeit empfohlen (112)");
            await Fails(m, 283608959585465995, "nur einmal empfehlen", 383, 105, true);
            await Do(m, 383, 105, false);
            await Fails(m, 601821654764538290, "Empfehlung nur einmal zurücknehmen", 383, 105, false);
            await Do(l, 351, 1);
            Expect(await Saved($"SELECT count(*) FROM guild_abilities WHERE guild_id = {id}", 4) && await Saved($"SELECT tokens FROM guilds WHERE id = {id}", 500), "Gilden: Fähigkeiten gespeichert");

            // Tasks: the first login of a day, up to the reward
            tcpM.Dispose();
            await Task.Delay(200, stop);
            await Until(l);
            await Saved($"SELECT count(*) FROM guild_ability_votes WHERE guild_id = {id}", 0);
            Outside(dir, $"UPDATE guild_members SET seen_day = '' WHERE character_id = {pidM}; DELETE FROM guild_tasks WHERE guild_id = {id}; INSERT INTO guild_tasks VALUES ({id}, 1, 59); UPDATE guilds SET activity = 249, day_exp = 0 WHERE id = {id}");
            (m, tcpM, _, said) = await Join("Sparer", pidM);
            using var closingM2 = tcpM;
            Expect(said.Any(x => x is [107L, _, 1L, 60L]) && Of(said, Guilds.ActivityNow) is [_, _, 1L, 251L] && Of(said, Guilds.MilestoneReached) is [_, 1L] && said.Any(x => x is [649L, _, "vitality", 585L, ..]) && Of(said, Guilds.Exp) is [_, _, 9500L, 500L], "Gilden: Aufgabe und Stufe der Aktivität erreicht, Belohnung für alle");
            Expect((await Until(l)).Any(x => x is [552L, _, LuaTable did] && Equals(did["pid"], pidM) && did["round_vitality"] is long points && (points & 0xFFFFFFFFFFFF) == 5 && points >> 48 > 400), "Gilden: Beitrag des Mitglieds");
            tcpM.Dispose();
            await Task.Delay(200, stop);
            (m, tcpM, _, said) = await Join("Sparer", pidM);
            using var closingM3 = tcpM;
            Expect(Of(said, Guilds.TaskCount) is null && Of(said, Guilds.AllTasks) is [_, _, 251L, 0L, LuaTable counts, LuaTable stones] && counts[1L] is 60L && stones[1L] is true && stones[2L] is null, "Gilden: der Tag zählt nur einmal, der Stand kommt beim Anmelden");
            Expect(Of(await Do(l, 107, 2), Guilds.Field) is [_, _, "quest_progress_ready", 2L, ..] && await Saved($"SELECT next_activity_kind FROM guilds WHERE id = {id}", 2), "Gilden: Art der Aufgaben für die nächste Woche gewählt (107)");
            Outside(dir, $"UPDATE guilds SET week = '2020-01-02', day = '2020-01-02' WHERE id = {id}");
            said = await Do(l, 115, 0, "!guild exp 1");
            tcpM.Dispose();
            await Task.Delay(200, stop);
            (m, tcpM, _, said) = await Join("Sparer", pidM);
            using var closingM4 = tcpM;
            Expect(Info(said) is var next && next["quest_progress_type"] is 2L && next["quest_progress_ready"] is 0L && next["daily_exp"] is 5000L && Of(said, Guilds.AllTasks) is [_, _, 0L, 0L, LuaTable { Hash.Count: 0, Array.Count: 0 }, _], "Gilden: eine neue Woche beginnt von vorn, mit der gewählten Art");

            // The bank
            var chest = Shops.On(3).First(s => s.Shop == Shops.GuildBank).Npc;
            await Travel(l, $"!npc {chest.Tid}");
            await Until(l);
            int potion = Shops.GoodsOf(3).First(t => Items.Of(t)!.Stack >= 20 && (Items.Of(t)!.Storage & 1 << Bag.Pack) != 0);
            await Do(l, 115, 0, $"!item {potion} 8 Sparer");
            await Until(m);
            await Fails(m, -5676986602305340672, "Lager nur bei der Truhe", 398, 2, 1, 1, 1, null, null, null);
            await Say(l, 115, 0, "!summon Sparer");
            await Get(m, 772);
            await m.Send(3, new byte[21]);
            await Until(m);
            await Until(l);
            Expect(Of(await Do(l, 11, chest.Uid), Guilds.BankAll) is [_, LuaTable { Array.Count: 0 }, true, long at] && at == chest.Uid && Of(await Do(m, 11, chest.Uid), Guilds.BankAll) is not null, "Gilden: die Truhe öffnet das Lager (295)");
            int slotM = await SlotOf(8);
            long Bag2(long pid) => Ask(dir, $"SELECT coalesce(sum(count), 0) FROM character_items WHERE character_id = {pid} AND place = 2 AND item_id = {potion}");
            long mine = Bag2(pidM), theirs = Bag2(pidL);
            await Fails(m, 3412615320700336326, "auf dieser Seite nichts einlagern", 398, 2, slotM, 2, 1, null, null, 1);
            await Fails(m, 6055042078559791562, "eine Seite, die es nicht gibt", 398, 2, slotM, 3, 1, null, null, 1);
            await Say(m, 398, 2, slotM, 1, 7, null, null, 5);
            await Say(m, 398, 2, slotM, 1, 7, null, null, 100);
            await Until(m);
            Expect(Of(await Until(l), Guilds.BankChanged) is [_, LuaTable { Array: [LuaTable { Array: [1L, 7L, LuaTable item] }] }] && item["count"] is 5L && Equals(item["tid"], (long)potion) && await Saved($"SELECT count FROM guild_bank_items WHERE guild_id = {id} AND page = 1 AND slot = 7", 5) && await Saved($"SELECT {mine} - coalesce(sum(count), 0) FROM character_items WHERE character_id = {pidM} AND place = 2 AND item_id = {potion}", 5), "Gilden: eingelagert, die anderen sehen es (389)");
            async Task<LuaTable> There(int page, int slot) => T(T(Of(await Do(l, 11, chest.Uid), Guilds.BankAll)![1]).Array.Select(T).First(x => Equals(x.Array[0], (long)page) && Equals(x.Array[1], (long)slot)).Array[2]);
            long uid = (long)(await There(1, 7))["uid"]!;
            await Fails(m, -1457859855170658174, "ohne Recht nichts herausnehmen", 176, 1, 7, uid, 5, 2, -1, null);
            await Fails(m, -8607542151222925755, "Rechte am Lager gibt nur der Leiter", 33, 5, new LuaTable().Set(1, 3L));
            await Fails(l, -5167163209946497556, "Rechte für eine Seite, die es nicht gibt", 33, 5, new LuaTable().Set(3, 3L));
            await Do(l, 33, 5, new LuaTable().Set(1, 3L));
            Expect(Of(await Until(m), Guilds.BankRightsOf) is [_, _, LuaTable given] && T(given[5L])[1L] is 3L, "Gilden: Rechte am Lager geändert (79)");
            await Say(l, 176, 1, 7, uid, 5, 2, -1, null); // both take the same stack
            await Say(m, 176, 1, 7, uid, 5, 2, -1, null);
            await Until(l);
            await Until(m);
            Expect(await Saved($"SELECT count(*) FROM guild_bank_items WHERE guild_id = {id}", 0) && await Saved($"SELECT coalesce(sum(count), 0) FROM character_items WHERE character_id IN ({pidL}, {pidM}) AND place = 2 AND item_id = {potion}", mine + theirs), "Gilden: zwei greifen zugleich zu, einer bekommt es");
            // Parts, stacks and swapping
            await Do(l, 115, 0, $"!item {potion} 8 Sparer");
            await Until(m);
            slotM = await SlotOf(6);
            await Do(m, 398, 2, slotM, 1, 1, null, null, 6);
            uid = (long)(await There(1, 1))["uid"]!;
            await Do(l, 148, 1, 1, uid, 6, 2, 5, null, null, 2);
            Expect(await There(2, 5) is var part && part["count"] is 2L && !Equals(part["uid"], uid) && (await There(1, 1))["count"] is 4L, "Gilden: Stapel im Lager geteilt (148)");
            await Do(l, 148, 2, 5, part["uid"], 2, 1, 1, uid, 4, 2);
            Expect((await There(1, 1))["count"] is 6L && await Saved($"SELECT count(*) FROM guild_bank_items WHERE guild_id = {id}", 1), "Gilden: Stapel im Lager vereint");
            await Do(l, 176, 1, 1, uid, 5, 2, -1, null);
            await Do(l, 176, 1, 1, uid, 6, 2, -1, 7);
            await Do(l, 148, 1, 1, uid, 6, 1, 2, null, null, -3);
            await Fails(m, 2554646496533036242, "ohne Recht nicht auf eine andere Seite", 148, 1, 1, uid, 6, 2, 1, null, null, 6);
            Expect((await There(1, 1))["count"] is 6L, "Gilden: falsche Mengen ändern nichts");
            Expect((await Told(l, "!guild disband Sparverein")).Contains("guild bank") && await Saved($"SELECT count(*) FROM guilds WHERE id = {id}", 1), "Gilden: mit Sachen im Lager nicht aufzulösen");
            await Do(l, 176, 1, 1, uid, 6, 2, -1, null);
            Expect(await Saved($"SELECT count(*) FROM guild_bank_items WHERE guild_id = {id}", 0), "Gilden: alles wieder herausgenommen");

            // What abilities do, and a finished quest counts
            await Do(l, 115, 0, "!guild exp 2000000");
            await Do(l, 115, 0, "!guild tokens 5000");
            await Travel(l, $"!npc {Shops.On(3).First(s => s.Shop == Shops.Post).Npc.Tid}");
            await Saved($"SELECT count(*) FROM guilds WHERE id = {id} AND level > 6", 1);
            long Silver() => Ask(dir, $"SELECT money FROM characters WHERE id = {pidL}");
            long rich = Silver();
            await Do(l, 296, "Sparer", "Mit Porto", "Text", 0, 0, new LuaTable(), 1);
            Expect(await Saved($"SELECT money FROM characters WHERE id = {pidL}", rich - 30), "Gilden: ein Brief kostet Porto");
            await Do(l, 351, 11);
            await Do(l, 296, "Sparer", "Ohne Porto", "Text", 0, 0, new LuaTable(), 1);
            Expect(await Saved($"SELECT count(*) FROM letters WHERE recipient_id = {pidM}", 2) && Silver() == rich - 30, "Gilden: Briefe an Mitglieder sind mit der Fähigkeit frei");
            await Travel(l, "!npc 5595");
            await Do(l, 307, 2932, 105595);
            await Travel(l, "!npc 5597");
            await Do(l, 172, 2933, 0, 105597);
            Expect(await Saved($"SELECT count > 0 FROM guild_tasks WHERE guild_id = {id} AND task_id = 3", 1) && await Saved($"SELECT week_points > 0 FROM guild_members WHERE character_id = {pidL}", 1), "Gilden: abgeschlossene Quests zählen als Aufgabe");

            // Nonsense
            foreach (int msg in new[] { 351, 383, 107, 33, 12, 148, 398, 176 })
                foreach (var value in new object?[] { null, "x", 1.5, new LuaTable(id), long.MinValue, long.MaxValue, true })
                    await Say(m, msg, value, value, value, value, value, value, value, value, value);
            Expect((await Until(m)).Count >= 0 && Of(await Do(l, 115, 0, "!guild disband Sparverein"), Guilds.Dissolved) is not null, "Gilden: Unsinn schadet auch dem Lager nicht");

            async Task<int> SlotOf(int least)
            {
                for (int i = 0; i < 60; i++)
                {
                    if (Ask(dir, $"SELECT coalesce(max(slot), 0) FROM character_items WHERE character_id = {pidM} AND place = 2 AND item_id = {potion} AND count >= {least}") is > 0 and var s) return (int)s;
                    await Task.Delay(50, stop);
                }
                throw new Exception("no such stack");
            }
        }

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
