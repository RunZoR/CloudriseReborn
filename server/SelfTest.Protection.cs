using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;

namespace CloudriseReborn;

/// <summary>Accounts, tickets, saving, rules for players and messages meant to do harm. With a server of its own.</summary>
static partial class SelfTest
{
    static async Task<bool> Protection()
    {
        var dir = Path.Combine(Path.GetTempPath(), "cloudrise-selftest-" + Guid.NewGuid().ToString("N"));
        using var stop = new CancellationTokenSource(TimeSpan.FromMinutes(5));
        try
        {
            await Harmful(dir);
            Configuring();
            StatusReport(dir);
            Saving(dir);
            Databases(Path.Combine(dir, "datenbank"));
            MallFile(Path.Combine(dir, "shop"));
            MallDatabase(Path.Combine(dir, "shop-datenbank"));
            AccountDatabase(Path.Combine(dir, "konto-datenbank"));
            await ManagingTheShop(Path.Combine(dir, "shop-verwaltung"), stop.Token);
            MountDatabase(Path.Combine(dir, "mounts-datenbank"));
            FriendDatabase(Path.Combine(dir, "freunde-datenbank"));
            OldAccounts(Path.Combine(dir, "alte-konten"));
            Tickets(dir);
            AccountRoles(Path.Combine(dir, "roles"));
            Moderating(Path.Combine(dir, "moderation"));
            await AccountFile(Path.Combine(dir, "account-file"));
            var accounts = new Accounts(dir);
            using (var db = new Database(dir)) // somebody played here without a password before
            {
                db.Add("Besitzer", new LuaTable().Set("prop_base_name", "Zuerst da").Set("prop_base_vocation", 1L).Set("pid", 990001L).Set("slot", 1L));
                // Has done everything for the flying quest of its class, next to the NPC who takes it
                var lesson = Quests.All[Lesson];
                var taker = Quests.On(lesson.SubmitMap).First(n => n.Tid == lesson.SubmitNpc);
                db.Add("Fliegerin", new LuaTable().Set("prop_base_name", "Fliegerin").Set("prop_base_vocation", 1L).Set("prop_base_skeleton", 1L).Set("pid", 990002L).Set("slot", 1L)
                    .Set(IStorage.PlaceKey, new LuaTable((long)lesson.SubmitMap, (double)taker.X, (double)taker.Y, (double)taker.Z, 0.0))
                    .Set(IStorage.ItemKey, new LuaTable().Set("money", 0L).Set("level", (long)Levels.First + 44).Set("exp", 0L).Set("set", 9L))
                    .Set(IStorage.QuestKey, new LuaTable().Set("done", new LuaTable()).Set("active", new LuaTable(new LuaTable((long)Lesson, 4L, 0L)))));
                Expect(db.Flush(TimeSpan.FromSeconds(5)), "Charakter ohne Passwortkonto gespeichert");
            }
            var game = new Game(dir, accounts);
            using var certificate = LoginServer.Certificate(dir);
            TcpListener listener = new(IPAddress.Loopback, 0), logins = new(IPAddress.Loopback, 0);
            var serve = Program.Serve(listener, game, stop.Token);
            var login = new LoginServer(accounts, certificate, game.HasCharacters).Serve(logins, stop.Token);
            var at = (IPEndPoint)listener.LocalEndpoint;
            await LoggingIn((IPEndPoint)logins.LocalEndpoint, at, LoginServer.Fingerprint(certificate), accounts, stop.Token);
            await Rules(at, accounts, stop.Token);
            await Commands(at, accounts, stop.Token);
            await Malls(at, accounts, stop.Token);
            await Befriending(at, accounts, game, dir, stop.Token);
            await RiderInFight(stop.Token);
            await Riders(at, accounts, game, stop.Token);
            await Garbage(at, accounts, stop.Token);
            await Encrypted(Path.Combine(dir, "tls"), accounts, certificate, stop.Token);
            Expect(!serve.IsCompleted && !login.IsCompleted, "der Server läuft nach allem noch");
            stop.Cancel();
            await serve;
            await login;
            await game.Closed(TimeSpan.FromSeconds(3));
            Packs(dir);
            Console.WriteLine("Teil Schutz bestanden");
            return true;
        }
        catch (Exception e) { Console.WriteLine("Teil Schutz FEHLGESCHLAGEN: " + e); return false; }
        finally { stop.Cancel(); if (Directory.Exists(dir)) try { Directory.Delete(dir, true); } catch (IOException) { } }
    }

    static bool Throws<T>(Action what) where T : Exception { try { what(); return false; } catch (T) { return true; } }

    /// <summary>Tables inside each other, and one that contains the same table again and again.</summary>
    static byte[] Bomb(int levels, int wide)
    {
        var m = new List<byte> { 2, 11, 0, 0, 0, 0, 0 }; // two values, the first is an empty table with number 0
        void Table(int level)
        {
            m.AddRange([11, .. BitConverter.GetBytes(wide)]);
            if (level > 1) Table(level - 1); else m.AddRange([14, 0]);
            for (int i = 1; i < wide; i++) m.AddRange([14, (byte)(levels - level + 2 > levels ? 0 : levels - level + 2)]);
            m.Add(0);
        }
        Table(levels);
        return [.. m];
    }

    /// <summary>A skill the way the client writes it, with one more value in its table.</summary>
    static byte[] SkillFrame(object? extra, float aim = 1)
    {
        var table = Pickle.Pack(new LuaTable().Set("__dir", 0L).Set("x", extra));
        table = [0x81, 0, 0, (byte)(extra is LuaTable ? 2 : 1), .. table[1..]];
        var f = new List<byte>(new byte[165]);
        f.AddRange(BitConverter.GetBytes(1032011)); f.AddRange(new byte[9]);
        foreach (float v in (float[])[aim, 2, 3, 90]) f.AddRange(BitConverter.GetBytes(v));
        f.AddRange([0, 0, (byte)table.Length, (byte)(table.Length >> 8), .. table, .. new byte[16]]);
        return [.. f];
    }

    static async Task Harmful(string dir)
    {
        var fine = SkillFrame(new LuaTable(1.5, 2L));
        var point = SkillFrame(1L);
        point[177] = 1;
        byte[] chosen = [.. point[..178], .. BitConverter.GetBytes(42f), .. new byte[12], .. point[178..]];
        Expect(World.Cast.From(chosen)?.Aim() is { X: 42, With: not null }, "chosen point and custom data survive the optional vector");
        Expect(World.Cast.From(fine)!.Checked()!.AsSpan().SequenceEqual(fine.AsSpan(165)), "eine ordentliche Fähigkeit geht unverändert an die anderen");
        Expect(new[] { SkillFrame(new LText("x")), SkillFrame(new byte[] { 0xFF, 0xFE }), SkillFrame(1L, float.NaN), SkillFrame(1L)[..^1], [.. SkillFrame(1L), 0], new byte[178] }.All(f => World.Cast.From(f)!.Checked() is null),
            "Objekte, rohe Daten und falsche Längen in Fähigkeiten gehen nicht an andere Spieler");
        var alone = new Game(Path.Combine(dir, "ohne-passwort"));
        Expect(alone.Admit("x", "local", IPAddress.Parse("192.168.1.9")) is null, "ohne Passwörter kommt kein anderer Rechner hinein");
        await alone.Closed(TimeSpan.FromSeconds(5));
        Expect(Throws<InvalidDataException>(() => Pickle.Unpack([1, .. Enumerable.Repeat((byte)13, 1_000_000)])), "endlos verschachtelte Objekte werden abgelehnt");
        Expect(Throws<InvalidDataException>(() => Pickle.Unpack([0xFF, 0xFF, 0xFF, 0xFF, 0])) && Throws<InvalidDataException>(() => Pickle.Unpack([0xFF, 1])), "falsche LZ4-Größen werden abgelehnt");
        Expect(Throws<InvalidDataException>(() => Pickle.Unpack([1, 11, 0xFF, 0xFF, 0xFF, 0x7F])), "eine Tabelle mit falscher Größe auch");
        var clock = System.Diagnostics.Stopwatch.StartNew();
        var bomb = Pickle.Unpack(Bomb(12, 20)); // 20 times itself on every level
        Expect(bomb.All(b => Pickle.Dump(b).Length <= 4001) && Throws<InvalidDataException>(() => Pickle.Pack(bomb)) && clock.Elapsed.TotalSeconds < 5, "eine Tabelle, die sich vervielfacht, bleibt klein");
        Expect(Pickle.Dump("a\r\n12:00 [1] falsch") == "\"a\\0d\\0a12:00 [1] falsch\"", "niemand schreibt eigene Zeilen ins Protokoll");
        var random = new Random(4);
        for (int i = 0; i < 20000; i++)
        {
            var raw = new byte[random.Next(1, 200)];
            random.NextBytes(raw);
            if (i % 2 == 0) for (int k = 0; k < raw.Length; k++) raw[k] %= 17; // mostly valid tags
            try { foreach (var v in Pickle.Unpack(raw)) Pickle.Dump(v); } catch (InvalidDataException) { }
        }
        Expect(true, "20000 zufällige Nachrichten gelesen oder sauber abgelehnt");
    }

    /// <summary>Only in memory: the settings themselves count for the whole program, and the other part runs at the same time.</summary>
    static void Configuring()
    {
        static bool Bad(string text) => Throws<InvalidDataException>(() => Config.Parse(text));
        Expect(Config.Parse("{}") == new Config() && Config.Parse("// nur ein Name\r\n{\r\n  // Kommentar\r\n  \"realmName\": \"Jadewald // Süd\"\r\n}").RealmName == "Jadewald // Süd", "Einstellungen: was fehlt, bleibt die Vorgabe");
        Expect(new Config().Enemies is var usual && usual.HealthOf(0) == 1 && usual.HealthOf(1) == 3 && usual.HealthOf(2) == 10 && Bad("{\"enemies\": {\"boss\": 0}}"), "Elite und Bosse haben mehr Leben, einstellbar");
        Expect(Config.Parse("{\"enemies\": {\"attack\": false, \"sight\": 2, \"damage\": 0.25}}").Enemies is { Attack: false, Sight: 2, Stroll: true, Damage: 0.25 } && Bad("{\"enemies\": {\"sight\": 0}}") && Bad("{\"enemies\": {\"damage\": -1}}"), "Einstellungen: Gegner");
        Expect(new Config().SkillsByLevel && !Config.Parse("{\"skillsByLevel\": false}").SkillsByLevel, "Settings: skills come with the level unless the owner wants all of them at once");
        Expect(!new Config().TrustPlayers && Config.Parse("{\"trustPlayers\": true}").TrustPlayers, "Einstellungen: Regeln gelten, bis der Besitzer etwas anderes will");
        Expect(Config.Parse("{\"bosses\": {\"health\": 2, \"world\": false}}").Bosses is { Health: 2, World: false, ReturnMinutes: 20 } && Bad("{\"bosses\": {\"health\": 0}}") && Bad("{\"bosses\": null}"), "Einstellungen: Bosse");
        Expect(Bad("") && Bad("{ \"prot\": 1 }") && Bad("{ \"port\": 80 }") && Bad("{ \"serverName\": \"a:b\" }") && Bad("{ \"serverName\": null }") && Bad("{ \"rates\": { \"money\": -1 } }") && Bad("{ \"rates\": null }")
            && Bad("{ \"address\": \"192.168.1.2\" }") && Bad("{ \"lan\": true, \"address\": \"8.8.8.8\" }") && Bad("{ \"port\": 65500 }"), "Tippfehler und unsinnige Werte werden gemeldet");
        var c = Config.Parse("{ \"lan\": true, \"rates\": { \"money\": 1.5 } }");
        Expect(c.Money(500) == 750 && c.Rates.Experience == 1 && c.LoginAt == 8101, "Raten und Ports");
        var standard = new Config();
        var prepared = c with { Address = "192.168.1.20" };
        Expect(standard.ForStart(false, false) == standard && standard.ListenOn.Equals(IPAddress.Loopback)
            && standard.ForStart(false, true) is { Lan: false, Passwords: true }
            && prepared.ForStart(false, false) is { Lan: false, Passwords: true, Address: "" } local && local.ListenOn.Equals(IPAddress.Loopback),
            "ohne ausdrücklichen LAN-Start nur dieser PC, konfigurierte Passwortpflicht bleibt");
        Expect(standard.ForStart(true, false) is { Passwords: true } host && host.ListenOn.Equals(IPAddress.Any)
            && prepared.ForStart(true, false).ListenOn.Equals(IPAddress.Parse(prepared.Address)), "LAN immer mit Passwort und gewählter Adresse");
        Expect(standard.ForStart(false, false, true) is { Passwords: true, Internet: true, Lan: false } open && open.ListenOn.Equals(IPAddress.Any) && ServerStatus.Of(open).Mode == "internet"
            && Throws<InvalidDataException>(() => standard.ForStart(true, false, true)) && !Config.Parse("{ \"lan\": true }").Internet, "Internet nur ausdrücklich und immer mit Passwort");
        IPAddress outside = IPAddress.Parse("8.8.8.8");
        Expect(!Program.MayConnect(outside, false) && Program.MayConnect(outside, true), "fremde Adressen nur im Internet-Betrieb");
    }

    static void StatusReport(string dir)
    {
        Expect(new[] { "", "0 1 1", $"{Content.Version} 1 1" }.Select(Content.WhyRead).Distinct().Count() == 3, "die Meldung zu den Spieldaten nennt den Grund");
        var settings = new Config { Port = 8200, ServerName = "Frühling" };
        Expect(ServerStatus.Of(settings).Mode == "local" && ServerStatus.Of(settings.ForStart(false, true)).Mode == "accounts",
            "lokaler Testbetrieb und Passwortbetrieb sind unterscheidbar");
        var state = ServerStatus.Of(settings.ForStart(true, false));
        using (var session = ServerStatus.Claim(dir))
        {
            Expect(ServerStatus.Read(dir) is null, "vor der Bereitschaft kein Serverstatus");
            state.Publish(session);
            Expect(Throws<IOException>(() => ServerStatus.Claim(dir).Dispose()), "kein zweiter Server mit denselben Daten");
            Expect(state.Mode == "lan" && state.LoginPort == 8300 && ServerStatus.Read(dir) == state
                && ServerStatus.Read(Path.Combine(dir, ".")) == state, "laufender Server meldet Modus und Ports wiederholt lokal");
        }
        Expect(ServerStatus.Read(dir) is null, "nach dem Beenden bleibt kein veralteter Serverstatus");
    }

    static void Saving(string dir)
    {
        var file = Path.Combine(dir, "probe.bin");
        static string Whole(byte[] b) => Encoding.UTF8.GetString(b) is var s && s.StartsWith("ok") ? s : throw new InvalidDataException();
        Expect(SafeFile.Read(file, Whole) is null, "noch keine Datei");
        SafeFile.Write(file, "ok 1"u8.ToArray());
        SafeFile.Write(file, "ok 2"u8.ToArray());
        File.WriteAllText(file + ".neu", "o"); // the computer stopped while writing
        Expect(SafeFile.Read(file, Whole) == "ok 2", "ein abgebrochenes Speichern schadet nicht");
        File.WriteAllBytes(file, new byte[4]);
        Expect(SafeFile.Read(file, Whole) == "ok 1" && File.ReadAllText(file) == "ok 1" && Directory.GetFiles(dir, "probe.bin.defekt-*").Length == 1, "eine beschädigte Datei wird durch die Sicherung ersetzt und aufgehoben");
        File.WriteAllBytes(file, new byte[4]);
        File.WriteAllBytes(file + ".bak", new byte[4]);
        Expect(Throws<InvalidDataException>(() => SafeFile.Read(file, Whole)) && new FileInfo(file).Length == 4, "sind beide beschädigt, bleibt alles liegen");
    }

    static byte[] Raw(string file) { using var f = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete); var all = new byte[f.Length]; f.ReadExactly(all); return all; }

    static void Tickets(string dir)
    {
        var a = new Accounts(dir);
        IPAddress here = IPAddress.Loopback, there = IPAddress.Parse("192.168.1.9");
        a.SetPassword("Chef", "ein gutes Wort", true);
        Expect(a.Check("chef", "ein gutes Wort") is { Admin: true, Name: "Chef" } && a.Check("Chef", "ein gutes wort") is null && a.Check("niemand", "ein gutes Wort") is null, "nur das richtige Passwort gilt");
        Expect(Directory.GetFiles(dir, "players.db*").Length > 0 && !Directory.GetFiles(dir, "players.db*").Any(f => Encoding.UTF8.GetString(Raw(f)).Contains("gutes")), "das Passwort steht nicht in der Datei");
        var chef = a.Find("Chef")!;
        var t = a.Issue(chef, here);
        Expect(a.Redeem(t, "chef", here)?.Name == "Chef" && a.Redeem(t, "chef", here) is null, "ein Ticket gilt einmal");
        Expect(a.Redeem(a.Issue(chef, here), "Chef", there) is null, "nicht von einem anderen Rechner");
        Expect(a.Redeem(a.Issue(chef, here), "Andere", here) is null, "nicht für ein anderes Konto");
        Expect(a.Redeem(a.Issue(chef, here), "Chef", here, DateTime.UtcNow + Accounts.TicketTime) is null, "nicht nach Ablauf");
        Expect(a.Redeem("", "Chef", here) is null && a.Redeem("ticket", "Chef", here) is null, "erfundene Tickets gelten nicht");
        t = a.Issue(chef, here);
        new Accounts(dir).SetPassword("chef", "ein neues Wort", false);
        Expect(a.Redeem(t, "Chef", here) is null && a.Find("Chef") is { Admin: true, Name: "Chef" } && a.Check("Chef", "ein gutes Wort") is null, "ein neues Passwort macht alte Tickets ungültig");
        Expect(a.Redeem(a.Issue(chef, here), "Chef", here) is null, "auch ein spät mit dem alten Passwortstand ausgestelltes Ticket ist ungültig");
        Expect(!a.Register("CHEF", "noch ein Wort", _ => false) && !a.Register("alt", "noch ein Wort", n => n == "alt") && !a.Register("kurz", "kurz", _ => false) && !a.Register("../x", "noch ein Wort", _ => false),
            "vergebene Namen, alte Charaktere und schlechte Angaben werden abgelehnt");
        var tries = new Tries<IPAddress>(3, TimeSpan.FromMinutes(1));
        Expect(tries.Count(here) && tries.Count(here) && tries.Count(here) && !tries.Count(here) && tries.Count(there), "zu viele Versuche sperren die Adresse");
        var names = new Tries<string>(2, TimeSpan.FromMinutes(1));
        Expect(names.Count("a") && names.Count("a") && !names.Count("a") && names.Count("b"), "auch die Versuche für ein Konto sind begrenzt");
        var door = new Doorman(2, 3);
        Expect(door.Enter(there) && door.Enter(there) && !door.Enter(there) && door.Enter(here) && !door.Enter(here), "Verbindungen je Adresse und insgesamt sind begrenzt");
        door.Leave(there);
        Expect(door.Enter(there), "ein freier Platz wird wieder vergeben");
    }

    static void AccountRoles(string dir)
    {
        var a = new Accounts(dir);
        Expect(a.List().Length == 0, "die Liste ohne Kontodatei ist leer");
        a.SetPassword("Zora", "ein gutes Wort", true);
        a.SetPassword("Ada", "ein anderes Wort", false);
        var ada = a.Find("Ada")!;
        var zora = a.Find("Zora")!;
        Expect(a.List().SequenceEqual(new Accounts.Summary[] { new("Ada", false, ada.Created), new("Zora", true, zora.Created) }),
            "die Liste sortiert Namen und zeigt Rolle und Erstellungsdatum");
        string All() { using var c = Database.Open(Path.Combine(dir, Database.FileName), false); return string.Join("\n", Database.Rows(c, "SELECT * FROM accounts").Select(r => string.Join(",", r))); }
        var before = All();
        Expect(a.SetAdmin("zora", false) == Accounts.AdminChange.LastAdmin && a.SetAdmin("fehlt", true) == Accounts.AdminChange.NotFound
            && a.SetAdmin("Ada", false) == Accounts.AdminChange.Unchanged && All() == before,
            "das letzte Verwalterkonto bleibt bestehen, Fehler und unveränderte Rollen schreiben nichts");
        Expect(a.SetAdmin("zora", false, by: "Zora") == Accounts.AdminChange.LastAdmin
            && a.SetAdmin("Ada", true, by: "Ada") == Accounts.AdminChange.NotAuthorized && All() == before,
            "chat role changes require an administrator and preserve the last administrator");
        var ticket = a.Issue(zora, IPAddress.Loopback);
        Expect(a.SetAdmin("ada", true) == Accounts.AdminChange.Changed && a.SetAdmin("ZORA", false) == Accounts.AdminChange.Changed,
            "Verwalterrolle geben und danach entziehen");
        var reopened = new Accounts(dir);
        Expect(reopened.Find("Ada") == (ada with { Admin = true }) && reopened.Find("zora") == (zora with { Admin = false })
            && a.Redeem(ticket, "zora", IPAddress.Loopback) is { Admin: false },
            "nur die Rolle ändert sich, beim Einlösen eines Tickets gilt der neue Stand");
    }

    static async Task AccountFile(string dir)
    {
        var a = new Accounts(dir);
        var b = new Accounts(Path.Combine(dir, "."));
        Expect(a.CreateAdmin("Chef", "ein gutes Wort") && !b.CreateAdmin("CHEF", "ein anderes Wort")
            && b.Check("chef", "ein gutes Wort") is { Admin: true },
            "lokal ein Verwalterkonto anlegen, ohne ein bestehendes Konto zu verändern");
        a.SetPassword("Gast", "ein gutes Wort", false);
        var read = Task.Run(a.List);
        var write = Task.Run(() => b.CreateAdmin("Zora", "ein gutes Wort"));
        await Task.WhenAll(read, write);
        Expect(write.Result && read.Result.Any(e => e.Name == "Chef") && a.List().Select(e => e.Name).SequenceEqual(new[] { "Chef", "Gast", "Zora" }),
            "gleichzeitiges Lesen und Schreiben behält alle Konten");

        var revocations = await Task.WhenAll(
            Task.Run(() => a.SetAdmin("Chef", false)),
            Task.Run(() => b.SetAdmin("Zora", false)));
        Expect(revocations.Count(r => r == Accounts.AdminChange.Changed) == 1
            && revocations.Count(r => r == Accounts.AdminChange.LastAdmin) == 1
            && a.List().Count(e => e.Admin) == 1,
            "bei zwei gleichzeitigen Entzügen bleibt ein Verwalterkonto bestehen");
    }

    static async Task<(Peer Peer, TcpClient Tcp, string Answer)> Enter(IPEndPoint game, string ticket, string account, CancellationToken stop)
    {
        var tcp = new TcpClient();
        await tcp.ConnectAsync(game, stop);
        var p = new Peer(tcp.GetStream(), stop);
        await p.Start();
        await p.Send(0, [.. new byte[22], .. Pickle.Pack(ticket, 0, account, 1, 1, "2.1.19", "", 0, "x", "de")]);
        return (p, tcp, Encoding.UTF8.GetString(await p.Next()));
    }

    static async Task<bool> IsClosed(Peer p) { try { while (true) await p.Next(); } catch (Exception e) when (e is IOException or EndOfStreamException) { return true; } }

    static async Task LoggingIn(IPEndPoint logins, IPEndPoint game, string fingerprint, Accounts accounts, CancellationToken stop)
    {
        async Task<JsonElement?> Ask(string line)
        {
            using var tcp = new TcpClient();
            await tcp.ConnectAsync(logins, stop);
            await using var tls = new SslStream(tcp.GetStream(), false, (_, c, _, _) => Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(c!.GetRawCertData())) == fingerprint);
            await tls.AuthenticateAsClientAsync("CloudriseReborn");
            await tls.WriteAsync(Encoding.UTF8.GetBytes(line + "\n"), stop);
            using var read = new StreamReader(tls);
            try { return await read.ReadLineAsync(stop) is { } s ? JsonDocument.Parse(s).RootElement : null; } catch (IOException) { return null; }
        }
        Task<JsonElement?> Do(string op, string account, string password) => Ask(JsonSerializer.Serialize(new { op, account, password }));
        static string Why(JsonElement? e) => e?.GetProperty("error").GetString() ?? "";
        var made = await Do("register", "Gast", "Pässwört 1");
        Expect(made?.GetProperty("ok").GetBoolean() == true, "Konto über die verschlüsselte Anmeldung angelegt");
        var (p, tcp, answer) = await Enter(game, made!.Value.GetProperty("ticket").GetString()!, "gast", stop);
        Expect(answer == "ok" && Id(await p.Next()) == 414, "mit dem Ticket ins Spiel");
        tcp.Dispose();
        Expect(accounts.Find("gast") is { Admin: false }, "wer sich selbst anlegt, ist kein Verwalter");
        // The names are known from the public code: nobody may take the owner's account from outside, not even before it has characters.
        Expect(Why(await Do("register", "besitzer", "Pässwört 1")) == "taken" && Why(await Do("register", "Local", "Pässwört 1")) == "taken" && Why(await Do("login", "local", "Pässwört 1")) == "wrong"
            && accounts.Find("local") is null && accounts.Find("Besitzer") is null, "Konten des Besitzers kann von außen niemand beanspruchen");
        Expect(accounts.CreateAdmin("local", "Pässwört 3") && accounts.CreateAdmin("Besitzer", "Pässwört 3") && accounts.Find("Besitzer") is { Admin: true }, "am Server selbst geht es");
        Expect(Why(await Do("register", "gast", "Pässwört 2")) == "taken" && Why(await Do("login", "Gast", "Pässwört 2")) == "wrong" && Why(await Do("login", "Fremd", "Pässwört 1")) == "wrong", "falsches Passwort und fremde Namen abgelehnt");
        Expect((await Do("login", "Gast", "Pässwört 1"))?.GetProperty("ok").GetBoolean() == true, "das richtige geht");
        Expect(Why(await Ask("{}")) == "invalid" && await Ask("kein JSON") is null && await Ask(new string('x', 5000)) is null, "Unsinn an der Anmeldung schadet nicht");
        foreach (var ticket in new[] { "local-prototype", made.Value.GetProperty("ticket").GetString()! })
        {
            (p, tcp, answer) = await Enter(game, ticket, "Gast", stop);
            Expect(answer == "error auth-failed" && await IsClosed(p), "falsches oder benutztes Ticket: abgewiesen und getrennt");
            tcp.Dispose();
        }
        for (int i = 0; i < 7; i++) await Do("login", "Gast", "falsch falsch");
        Expect(Why(await Do("login", "Gast", "Pässwört 1")) == "wait", "nach zu vielen falschen Versuchen ist Pause");
    }

    /// <summary>With a certificate the game answers only inside TLS.</summary>
    static async Task Encrypted(string dir, Accounts accounts, System.Security.Cryptography.X509Certificates.X509Certificate2 certificate, CancellationToken stop)
    {
        var listener = new TcpListener(IPAddress.Loopback, 0);
        using var own = CancellationTokenSource.CreateLinkedTokenSource(stop);
        var game = new Game(dir, accounts);
        var serve = Program.Serve(listener, game, own.Token, certificate);
        var at = (IPEndPoint)listener.LocalEndpoint;
        using (var plain = new TcpClient())
        {
            await plain.ConnectAsync(at, stop);
            await plain.GetStream().WriteAsync(new byte[64], stop);
            var all = new MemoryStream();
            try { await plain.GetStream().CopyToAsync(all, stop); } catch (IOException) { }
            Expect(all.Length < 64, "ohne TLS keine Begrüßung");
        }
        using var tcp = new TcpClient();
        await tcp.ConnectAsync(at, stop);
        await using var tls = new SslStream(tcp.GetStream(), false, (_, c, _, _) => c!.GetRawCertData().AsSpan().SequenceEqual(certificate.RawData));
        await tls.AuthenticateAsClientAsync("CloudriseReborn");
        var p = new Peer(tls, stop);
        await p.Start();
        await p.Send(0, [.. new byte[22], .. Pickle.Pack(accounts.Issue(accounts.Find("Chef")!, IPAddress.Loopback), 0, "Chef", 1, 1, "2.1.19", "", 0, "x", "de")]);
        Expect(Encoding.UTF8.GetString(await p.Next()) == "ok" && Id(await p.Next()) == 414, "mit TLS ins Spiel");
        own.Cancel();
        await serve;
        await game.Closed(TimeSpan.FromSeconds(3));
    }

    /// <summary>What an ordinary player may not do.</summary>
    static async Task Rules(IPEndPoint game, Accounts accounts, CancellationToken stop)
    {
        var (c, tcp, _) = await Enter(game, accounts.Issue(accounts.Find("Gast")!, IPAddress.Loopback), "Gast", stop);
        using var closing = tcp;
        async Task<object?[]> Get(long id) { while (true) if (await c.Next() is var f && c.LastType == 0 && Pickle.Unpack(f) is var m && Equals(m[0], id)) return m; }
        async Task<List<(int Type, byte[] Data)>> Until() // everything up to the answer to a clock message
        {
            var all = new List<(int, byte[])>();
            await c.Send(2, new byte[13]);
            while (true) { var f = await c.Next(); if (c.LastType == 2) return all; all.Add((c.LastType, f)); }
        }
        Task Ask(params object?[] m) => c.Send(0xFF, Pickle.Pack(m));
        Task Walk(double x, double y, double z) => Ask(97, new LuaTable().Set("x", x).Set("y", y).Set("z", z));
        async Task<LuaTable[]> Actors() { await Ask(292); return [.. ((LuaTable)(await Get(228))[2]!).Array.Cast<LuaTable>()]; }
        await Get(414);
        LuaTable Wish(object name, long way = 1) => new LuaTable().Set("prop_base_name", name).Set("prop_base_vocation", way);
        foreach (var (bad, text) in new (LuaTable, long)[] { (new(), Game.NameLength), (Wish(5), Game.NameLength), (Wish("  "), Game.NameLength), (Wish(new string('n', 41)), Game.NameLength),
            (Wish("<b>"), Game.NameLetters), (Wish("A", 99), Game.ClassAndBody), (Wish("A").Set("x", new string('x', 70000)), Game.NameForbidden) })
        {
            await Ask(304, bad);
            Expect((await c.Next()) is var f && c.LastType == 0 && Pickle.Unpack(f) is [270L, long said] && said == text, "a refused creation is answered, so the button comes back");
        }
        Expect((await Actors()).Length == 0, "unbrauchbare Charaktere werden nicht angelegt");
        foreach (var name in new[] { "Eins", "Zwei" }) { await Ask(304, new LuaTable().Set("prop_base_name", name).Set("prop_base_vocation", 1).Set("server_items", new LuaTable().Set("money", 999999L))); await Get(628); }
        long one = (long)(await Actors())[0]["pid"]!, two = (long)(await Actors())[1]["pid"]!;
        async Task Play(long pid) { await Ask(10, pid); await Get(772); await c.Send(3, new byte[21]); await Get(546); }
        await Play(one);
        await Until();

        await Ask(115, 0, "!item 17077317 5"); await Ask(115, 0, "!stufe 50"); await Ask(115, 0, "!karte 3");
        Expect((await Until()).Count == 0, "Testbefehle nur für Verwalter");
        var b = Place.Birth;
        var far = Quests.On(b.Map).MaxBy(n => Math.Pow(n.X - b.X, 2) + Math.Pow(n.Y - b.Y, 2))!;
        bool isFar = Math.Pow(far.X - b.X, 2) + Math.Pow(far.Y - b.Y, 2) > 1500 * 1500;
        await Ask(11, far.Uid);
        if (isFar) Expect((await Until()).Count == 0, "kein Gespräch über die halbe Karte");
        await Walk(b.X + 300, b.Y, b.Z);
        await Walk(b.X + 50000, b.Y, b.Z);
        await Walk(double.MaxValue, double.NaN, b.Z);
        await Until();
        await Task.Delay(3200, stop);
        await Walk(b.X + 50000, b.Y, b.Z);
        var back = (LuaTable)(await Get(772))[3]!;
        Expect(Convert.ToDouble(back.Array[0]) == b.X + 300, "wer springt, landet wieder an der letzten gültigen Stelle");
        await c.Send(3, new byte[21]); await Get(546);
        var cast = new byte[233];
        BitConverter.TryWriteBytes(cast.AsSpan(165), 1033053); // a buff of another class
        await c.Send(9, cast);
        await Task.Delay(300, stop);
        Expect(!(await Until()).Any(f => f.Type == 0 && Id(f.Data) == Buffs.Begin), "keine Fähigkeiten anderer Klassen");
        Expect(Combat.IsShared(1000011) && !Combat.IsShared(1033053) && !Combat.IsShared(615), "der Sprung (1000011) gehört jeder Klasse");
        await c.Send(9, new byte[100000]);
        for (int i = 0; i < 30; i++) await Ask(115, 0, "Werbung");
        Expect((await Until()).Count(f => f.Type == 0 && Id(f.Data) == 378) is > 0 and <= 10, "Chat ist begrenzt");

        // Another character without leaving first: nothing may come along
        await Ask(166, one);
        await Get(228);
        await Play(two);
        await c.Send(4, []);
        await Get(330);
        Expect((await Actors()).Length == 2, "ein Charakter im Spiel lässt sich nicht löschen");
        await Ask(166, one);
        Expect(((LuaTable)(await Get(228))[2]!).Array.Count == 1, "danach schon");
        await Ask(10, two);
        await Get(772);
        // The same character on a second connection: the first may no longer enter with it
        var (d, tcpD, _) = await Enter(game, accounts.Issue(accounts.Find("Gast")!, IPAddress.Loopback), "Gast", stop);
        using var closingD = tcpD;
        await d.Send(0xFF, Pickle.Pack(10, two));
        Expect(await Farewell(c) == "error duplicate-login", "derselbe Charakter spielt nur einmal, auch vor dem Eintritt, und die erste Verbindung erfährt den Grund");

        // Quitting: the server closes with the reason on which the client ends, and what comes after it does not count
        await d.Send(3, new byte[21]);
        while (!(await d.Next() is var f && d.LastType == 0 && Id(f) == 546)) { }
        await d.Send(0xFF, Pickle.Pack(392));
        try { await d.Send(0xFF, Pickle.Pack(304, Wish("Danach"))); } catch (IOException) { }
        Expect(await Farewell(d) == "client-exit", "quitting the game is answered with client-exit");
        var (e, tcpE, _) = await Enter(game, accounts.Issue(accounts.Find("Gast")!, IPAddress.Loopback), "Gast", stop);
        using var closingE = tcpE;
        async Task<object?[]> Answer(params object?[] m)
        {
            await e.Send(0xFF, Pickle.Pack(m));
            while (true) if (await e.Next() is var f && e.LastType == 0 && Pickle.Unpack(f) is var got && got[0] is 228L or 628L or 270L or 772L) return got;
        }
        Expect(((LuaTable)(await Answer(292))[2]!).Array.Count == 1, "the character is still there and nothing sent after quitting was done");
        for (int i = 1; i < 20; i++) Expect((await Answer(304, Wish("Voll" + i)))[0] is 628L, "room for another character");
        Expect(await Answer(304, Wish("Zuviel")) is [270L, Game.TooManyCharacters], "more than 20 characters are refused with an answer");
        Expect(await Answer(304, Wish("Voll1")) is [270L, Game.NameTaken], "a taken name is refused with an answer");
        Expect(await Answer(10, two) is [772L, ..], "after quitting the character can be played again");
    }

    /// <summary>The reason in the last frame before the server closes, null if it gives none.</summary>
    static async Task<string?> Farewell(Peer p)
    {
        string? why = null;
        try { while (true) { var f = await p.Next(); why = p.LastType == 1 ? Encoding.UTF8.GetString(f) : null; } }
        catch (Exception e) when (e is IOException or EndOfStreamException) { return why; }
    }

    /// <summary>Random bytes, before and after logging in, and too much of everything.</summary>
    static async Task Garbage(IPEndPoint game, Accounts accounts, CancellationToken stop)
    {
        async Task Raw(int seed)
        {
            var random = new Random(seed);
            using var tcp = new TcpClient();
            await tcp.ConnectAsync(game, stop);
            var data = new byte[random.Next(1, 5000)];
            random.NextBytes(data);
            try { await tcp.GetStream().WriteAsync(data, stop); if (seed % 2 == 0) await Task.Delay(50, stop); } catch (IOException) { }
        }
        await Task.WhenAll(Enumerable.Range(0, 60).Select(Raw));
        Expect(true, "60 Verbindungen mit zufälligen Bytes");

        object? Any(Random r, int depth) => r.Next(depth > 3 ? 9 : 11) switch
        {
            0 => null, 1 => true, 2 => (long)r.Next(-5, 20), 3 => r.NextInt64(long.MinValue, long.MaxValue), 4 => r.NextDouble() * 1e9, 5 => double.NaN, 6 => "!x", 7 => new string('ä', r.Next(300)), 8 => (long)r.Next(),
            9 => new LuaTable([.. Enumerable.Range(0, r.Next(4)).Select(_ => Any(r, depth + 1))]),
            _ => new LuaTable().Set("x", Any(r, depth + 1)).Set("prop_base_name", Any(r, depth + 1)).Set(1.5, Any(r, depth + 1)),
        };
        long[] known = [351, 383, 107, 33, 12, 148, 398, 176, 363, 165, 296, 218, 190, 98, 50, 44, 130, 402, 292, 304, 166, 10, 97, 262, 379, 11, 307, 172, 382, 258, 198, 434, 395, 127, 298, 337, 222, 140, 502, 29, 158, 287, 219, 361, 115,
            195, 24, 508, 131, 9, 420, 125, 455, 263, 111, 181, 187, 403, 506, 186, 393, 331, 283, 356,
            7, 503, 401, 396, 375, 435, 104,
            554, 37, 450, 534, 56, 433, 470, 20, 539, 55, 340, 119, 36, 60, 133, 288, 75, 155,
            274, 422, 390, 462, 109, 334, 487, 413, 59, 535, 202, 498, 78, 284, 473];
        var (maker, tcpM, _) = await Enter(game, accounts.Issue(accounts.Find("Chef")!, IPAddress.Loopback), "Chef", stop);
        await maker.Next();
        var pids = new List<long>();
        for (int i = 0; i < 5; i++)
        {
            await maker.Send(0xFF, Pickle.Pack(304, new LuaTable().Set("prop_base_name", "Z" + i).Set("prop_base_vocation", i)));
            pids.Add((long)((LuaTable)Pickle.Unpack(await maker.Next())[1]!)["pid"]!);
        }
        tcpM.Dispose();
        int faults = Program.Faults;
        async Task Strange(int seed)
        {
            var r = new Random(seed);
            var (p, tcp, answer) = await Enter(game, accounts.Issue(accounts.Find("Chef")!, IPAddress.Loopback), "Chef", stop);
            using var closing = tcp;
            Expect(answer == "ok", "Anmeldung für die Störversuche");
            var read = IsClosed(p);
            try
            {
                if (seed > 0) { await p.Send(0xFF, Pickle.Pack(10, pids[seed])); await p.Send(3, new byte[21]); } // most of them in the world
                for (int i = 0; i < 400 && !read.IsCompleted; i++)
                {
                    var raw = new byte[r.Next(400)];
                    r.NextBytes(raw);
                    if (r.Next(8) == 0) await p.Send(r.Next(256), raw);
                    else await p.Send(0xFF, Pickle.Pack([known[r.Next(known.Length)], .. Enumerable.Range(0, r.Next(6)).Select(_ => Any(r, 0))]));
                }
            }
            catch (IOException) { }
            tcp.Close();
            try { await read; } catch (Exception e) when (e is ObjectDisposedException or InvalidDataException) { }
        }
        await Task.WhenAll(Enumerable.Range(0, 5).Select(Strange)); // five tickets at a time
        Expect(Program.Faults == faults, "gültige Nachrichten mit unsinnigen Werten lösen keinen Serverfehler aus");

        var (flood, tcpF, _) = await Enter(game, accounts.Issue(accounts.Find("Chef")!, IPAddress.Loopback), "Chef", stop);
        using var closingF = tcpF;
        var ended = IsClosed(flood);
        try { for (int i = 0; i < 40000 && !ended.IsCompleted; i++) await flood.Send(8, new byte[1]); } catch (IOException) { }
        Expect(await ended && flood.LastType != 1, "wer den Server überschwemmt, wird getrennt");
        var (still, tcpS, fine) = await Enter(game, accounts.Issue(accounts.Find("Chef")!, IPAddress.Loopback), "Chef", stop);
        Expect(fine == "ok", "danach kommen andere noch hinein");
        tcpS.Dispose();
    }
}
