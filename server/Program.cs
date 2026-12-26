using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Authentication;
using System.Security.Cryptography.X509Certificates;

namespace CloudriseReborn;

static class Program
{
    static readonly Lock LogLock = new();
    static StreamWriter? _logFile;

    public static void Log(string s)
    {
        var line = $"{DateTime.Now:HH:mm:ss.fff} {s}";
        lock (LogLock)
            try
            {
                Console.WriteLine(line);
                _logFile?.WriteLine(line);
                if (_logFile is { BaseStream.Length: > MostLog }) OpenLog(_logPath);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or ObjectDisposedException) { } // a full disk must not stop the game
    }

    /// <summary>How often something went wrong that is a mistake of the server, for the self-test.</summary>
    public static int Faults;

    const long MostLog = 50_000_000;
    static string _logPath = "";

    /// <summary>A log that has become too long is put aside. Only one old one stays.</summary>
    static void OpenLog(string path)
    {
        _logFile?.Dispose();
        _logPath = path;
        if (File.Exists(path) && new FileInfo(path).Length > MostLog) File.Move(path, Path.ChangeExtension(path, ".alt.log"), true);
        _logFile = new StreamWriter(new FileStream(path, FileMode.Append, FileAccess.Write, FileShare.Read)) { AutoFlush = true };
    }

    [System.Runtime.InteropServices.DllImport("libc")] static extern uint umask(uint mask);

    static async Task<int> Main(string[] args)
    {
        Console.OutputEncoding = System.Text.Encoding.UTF8;
        if (!OperatingSystem.IsWindows()) umask(0x3F); // 077: accounts, characters and the key are only for the user the server runs as
        if (AdminCommand(args) is { } adminDone) return adminDone;
        string Opt(string name, string def) { int i = Array.IndexOf(args, name); return i >= 0 && i + 1 < args.Length ? args[i + 1] : def; }
        var data = Path.GetFullPath(Opt("--data", "data"));

        if (AccountCommand(args, Opt, data) is { } done) return done;
        if (args.Contains("--status"))
        {
            try
            {
                if (ServerStatus.Read(data) is not { } status) return 3;
                Console.WriteLine(status.Json());
                return 0;
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidDataException or System.Text.Json.JsonException)
            {
                Console.Error.WriteLine("Serverstatus nicht lesbar: " + e.Message);
                return 1;
            }
        }
        Config config;
        try
        {
            config = Config.Load(data);
            if (int.TryParse(Opt("--port", ""), out int wanted)) config = config with { Port = wanted };
            if (int.TryParse(Opt("--login-port", ""), out int wantedLogin)) config = config with { LoginPort = wantedLogin };
            if (config.Lan && !args.Contains("--lan") && !args.Contains("--internet") && !args.Any(a => a is "--check-config" or "--start-info" or "--find-client" or "--selftest" or "--bot"))
                Log("Ohne --lan bleibt der Server auf diesem PC. Die Passwortpflicht bleibt aktiv.");
            config = config.ForStart(args.Contains("--lan"), args.Contains("--accounts"), args.Contains("--internet"));
        }
        catch (InvalidDataException e) { Console.Error.WriteLine(e.Message); return 4; }
        if (args.Contains("--start-info")) { Console.WriteLine(ServerStatus.Of(config).Json()); return 0; }
        if (args.Contains("--check-config")) return 0;

        var client = OperatingSystem.IsWindows() ? ClientFolder.Find(args.Contains("--client") ? Opt("--client", "") : null, data) : null;
        bool without = client is null && !args.Contains("--client") && !args.Contains("--find-client") && Content.IsReady(data);
        if (client is null && !without)
        {
            if (!OperatingSystem.IsWindows())
            {
                Console.Error.WriteLine($"Die Spieldaten fehlen oder passen nicht zu dieser Version: {Path.Combine(data, "content")}. Den Ordner data/content von einem Windows-PC mit Spiel kopieren, siehe docs/HOSTING.md");
                return 2;
            }
            Console.Error.WriteLine("Swords of Legends Online wurde nicht gefunden. Bitte den Spielordner angeben: --client \"<Ordner>\"");
            return 2;
        }
        if (args.Contains("--find-client")) { Console.WriteLine(client); return 0; }

        if (client is not null)
        {
            try { Oodle.Init(Path.Combine(client, "bin64")); }
            catch (Exception e) when (e is FileNotFoundException or DllNotFoundException) { Console.Error.WriteLine(e.Message); return 1; }

            try { Content.Prepare(client, data); }
            catch (Exception e) when (e is InvalidDataException or IOException) { Console.Error.WriteLine(e.Message); return 1; }
        }

        if (args.Contains("--bot")) { await Bot.Run(config.Port, Opt("--account", "bot"), Opt("--ticket", "ticket"), CancellationToken.None); return 0; }
        if (args.Contains("--selftest")) return await SelfTest.Run(Opt("--selftest", "")) ? 0 : 1;
        if (args.Contains("--shop-admin"))
        {
            Config.Now = config;
            int shopPort = int.TryParse(Opt("--shop-port", ""), out int p) && p is >= 1024 and <= 65535 ? p : Math.Min(config.Port + 200, 65535);
            return await ShopAdmin.Run(data, client, shopPort, !args.Contains("--no-browser"));
        }

        FileStream claim;
        try { claim = ServerStatus.Claim(data); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            Console.Error.WriteLine("Datenordner belegt oder nicht beschreibbar: " + e.Message);
            return 1;
        }
        using var session = claim;
        OpenLog(Path.Combine(data, "server.log"));
        try { Database.Prepare(data, true); } // before the copy, so that no damaged file becomes one
        catch (Exception e) when (e is InvalidDataException or NotSupportedException or Microsoft.Data.Sqlite.SqliteException) { Log("ACHTUNG: " + e.Message); return 1; }
        SafeFile.BackUp(data);
        using var stop = new CancellationTokenSource();
        Console.CancelKeyPress += (_, e) => { e.Cancel = true; stop.Cancel(); };
        using var ending = System.Runtime.InteropServices.PosixSignalRegistration.Create(System.Runtime.InteropServices.PosixSignal.SIGTERM, s => { s.Cancel = true; stop.Cancel(); }); // systemctl stop
        Config.Now = config;
        Log($"Server „{config.ServerName}“, Realm „{config.RealmName}“, Raten: Erfahrung {config.Rates.Experience}, Geld {config.Rates.Money}, Beute {config.Rates.Drops}");
        // Whoever lets other computers in has to use passwords. There is no switch to do without.
        var accounts = config.Lan || config.Internet || config.Passwords ? new Accounts(data) : null;
        var game = new Game(data, accounts);
        var login = Task.CompletedTask;
        using var certificate = accounts is null ? null : LoginServer.Certificate(data);
        if (without) Log("Ohne Spielordner: Die Spieldaten liegen bereit, Pakete gehen ungepackt hinaus.");
        if (config.Internet)
        {
            Log("INTERNET-BETRIEB: Jeder darf sich verbinden. Das Spiel läuft nur über TLS, Anmeldung nur mit Passwort.");
            if (!accounts!.List().Any(a => a.Admin)) Log("Es gibt noch kein Verwalterkonto: --create-admin <Name>");
            Log(config.Registration ? "Jeder darf sich ein Konto anlegen (registration in server.json)." : "Neue Konten legt nur der Betreiber an.");
        }
        if (config.Lan) Log("LAN-Betrieb: Andere Rechner im Heimnetz dürfen sich verbinden.");
        if (accounts is null) Log("Ohne Passwörter: Jedes Programm auf diesem Rechner kann jedes Konto benutzen.");
        else login = new LoginServer(accounts, certificate!, game.HasCharacters).Serve(new TcpListener(config.ListenOn, config.LoginAt), stop.Token);
        var play = Serve(new TcpListener(config.ListenOn, config.Port), game, stop.Token, config.Internet ? certificate : null);
        if (!play.IsCompleted && !login.IsFaulted) ServerStatus.Of(config).Publish(session);
        var ended = await Task.WhenAny(login == Task.CompletedTask ? Task.Delay(Timeout.Infinite, stop.Token) : login, play);
        stop.Cancel();
        await ended.ContinueWith(t => { if (t.Exception is { } e) Log("Server beendet: " + e.GetBaseException().Message); }, TaskScheduler.Default);
        await game.Closed(TimeSpan.FromSeconds(3));
        return ended.IsFaulted ? 1 : 0;
    }

    /// <summary>What the owner of the server does with accounts. Whoever can start this can also read the files, so no password is asked.</summary>
    static int? AccountCommand(string[] args, Func<string, string, string> opt, string data)
    {
        if (args.Contains("--fingerprint")) { using var c = LoginServer.Certificate(data); Console.WriteLine(LoginServer.Fingerprint(c)); return 0; }
        if (args.Contains("--has-password")) return new Accounts(data).Find(opt("--has-password", "")) is null ? 3 : 0;
        if (!args.Contains("--set-password")) return null;
        var name = opt("--set-password", "");
        if (!Accounts.IsName(name)) { Console.Error.WriteLine("Der Kontoname darf 2 bis 32 Zeichen haben: Buchstaben, Ziffern, _ und -"); return 2; }
        if (ReadNewPassword(name) is not { } password) return 2;
        new Accounts(data).SetPassword(name, password, args.Contains("--admin"));
        Console.WriteLine($"Konto {name} gespeichert.");
        return 0;
    }

    static int? AdminCommand(string[] args)
    {
        bool IsCommand(string arg) => arg is "--list-accounts" or "--grant-admin" or "--revoke-admin" or "--create-admin";
        int commandAt = args.Length > 2 && args[0] == "--data" ? 2 : 0;
        if (args.Length <= commandAt || !IsCommand(args[commandAt])) return null;
        string command = args[commandAt];
        bool list = command == "--list-accounts";
        int end = commandAt + (list ? 1 : 2);
        bool dataAfterCommand = commandAt == 0 && args.Length == end + 2 && args[end] == "--data";
        if (args.Length != end && !dataAfterCommand)
        {
            Console.Error.WriteLine("Aufruf: --list-accounts, --grant-admin <Name>, --revoke-admin <Name> oder --create-admin <Name>, jeweils optional mit --data <Ordner>.");
            return 2;
        }
        string name = list ? "" : args[commandAt + 1];
        if (!list && !Accounts.IsName(name))
        {
            Console.Error.WriteLine("Der Kontoname darf 2 bis 32 Zeichen haben: Buchstaben, Ziffern, _ und -");
            return 2;
        }
        try
        {
            string data = Path.GetFullPath(dataAfterCommand ? args[end + 1] : commandAt == 2 ? args[1] : "data");
            var accounts = new Accounts(data);
            if (list)
            {
                var entries = accounts.List();
                Console.WriteLine("Konto\tRolle\tErstellt (UTC)");
                foreach (var e in entries) Console.WriteLine($"{e.Name}\t{(e.Admin ? "Verwalter" : e.Banned ? "gesperrt" : "Spieler")}\t{e.Created.ToUniversalTime():o}");
                return 0;
            }
            if (command == "--create-admin") return CreateAdmin(accounts, name);
            bool admin = command == "--grant-admin";
            string role = admin ? "Verwalter" : "Spieler";
            switch (accounts.SetAdmin(name, admin))
            {
                case Accounts.AdminChange.NotFound:
                    Console.Error.WriteLine($"Konto {name} wurde nicht gefunden.");
                    return 3;
                case Accounts.AdminChange.LastAdmin:
                    Console.Error.WriteLine($"Konto {name} ist das letzte Verwalterkonto. Weise zuerst einem anderen Konto die Rolle Verwalter zu.");
                    return 4;
                case Accounts.AdminChange.Unchanged:
                    Console.WriteLine($"Konto {name} hat bereits die Rolle {role}.");
                    return 0;
                default:
                    Console.WriteLine($"Konto {name} hat jetzt die Rolle {role}.");
                    return 0;
            }
        }
        catch (Exception e) when (e is IOException or InvalidDataException or UnauthorizedAccessException or ArgumentException)
        {
            Console.Error.WriteLine($"Fehler bei der Kontoverwaltung: {e.Message}");
            return 1;
        }
    }

    static int CreateAdmin(Accounts accounts, string name)
    {
        if (accounts.Find(name) is null)
        {
            if (ReadNewPassword(name, utf8Redirected: true) is not { } password) return 2;
            if (accounts.CreateAdmin(name, password))
            {
                Console.WriteLine($"Verwalterkonto {name} wurde angelegt.");
                return 0;
            }
        }
        Console.Error.WriteLine($"Konto {name} existiert bereits.");
        return 3;
    }

    static string? ReadNewPassword(string name, bool utf8Redirected = false)
    {
        bool redirected = Console.IsInputRedirected;
        if (redirected && utf8Redirected) Console.InputEncoding = new System.Text.UTF8Encoding(encoderShouldEmitUTF8Identifier: false);
        else Console.Write($"Neues Passwort für {name} (mindestens 8 Zeichen): ");
        var password = ReadPassword();
        if (!Accounts.IsPassword(password)) { Console.Error.WriteLine("Das Passwort muss 8 bis 128 Zeichen haben."); return null; }
        if (!redirected)
        {
            Console.Write("Noch einmal: ");
            if (ReadPassword() != password) { Console.Error.WriteLine("Die beiden Eingaben sind verschieden."); return null; }
        }
        return password;
    }

    static string ReadPassword()
    {
        if (Console.IsInputRedirected) return Console.ReadLine() ?? "";
        var s = new System.Text.StringBuilder();
        while (Console.ReadKey(true) is var k && k.Key != ConsoleKey.Enter)
            if (k.Key == ConsoleKey.Backspace) s.Length = Math.Max(0, s.Length - 1);
            else if (!char.IsControl(k.KeyChar)) s.Append(k.KeyChar);
        Console.WriteLine();
        return s.ToString();
    }

    /// <summary>
    /// Addresses of the own computer and of private networks. Nobody else gets in, even if the port is forwarded
    /// to the internet by mistake.
    /// </summary>
    public static bool IsPrivate(IPAddress a)
    {
        if (a.IsIPv4MappedToIPv6) a = a.MapToIPv4();
        if (IPAddress.IsLoopback(a)) return true;
        return a.GetAddressBytes() is [10, ..] or [172, >= 16 and <= 31, ..] or [192, 168, ..] or [169, 254, ..] && a.AddressFamily == AddressFamily.InterNetwork;
    }

    /// <summary>Who may connect at all. Only a server started with --internet takes everybody.</summary>
    public static bool MayConnect(IPAddress a, bool internet) => internet || IsPrivate(a);

    /// <summary>Listens on 127.0.0.1 unless started with --lan or --internet. With a certificate the game itself runs inside TLS, see tunnel.ps1.</summary>
    public static async Task Serve(TcpListener listener, Game game, CancellationToken stop, X509Certificate2? certificate = null)
    {
        _ = game.RunWorld(stop);
        listener.Start();
        Log($"Server läuft auf {listener.LocalEndpoint}");
        int id = 0;
        await Accept(listener, new Doorman(8, Config.Now.MaxPlayers), async (tcp, from) =>
        {
            Stream net = tcp.GetStream();
            if (certificate is not null)
            {
                var tls = new SslStream(net);
                net = tls;
                using var time = CancellationTokenSource.CreateLinkedTokenSource(stop);
                time.CancelAfter(TimeSpan.FromSeconds(10));
                await tls.AuthenticateAsServerAsync(new SslServerAuthenticationOptions { ServerCertificate = certificate, EnabledSslProtocols = SslProtocols.Tls12 | SslProtocols.Tls13 }, time.Token);
            }
            await using var closing = net;
            int number = Interlocked.Increment(ref id);
            Log($"[{number}] Client verbunden");
            await game.Playing(new Connection(tcp, net, from, number, game).RunAsync(stop));
        }, stop);
    }

    /// <summary>Takes connections until the server stops. Nothing that goes wrong with one of them may end this.</summary>
    public static async Task Accept(TcpListener listener, Doorman door, Func<TcpClient, IPAddress, Task> serve, CancellationToken stop)
    {
        long said = 0;
        void Refuse(string why) { if (Environment.TickCount64 - said > 1000) { said = Environment.TickCount64; Log(why); } } // the log is not for flooding either
        async Task One(TcpClient tcp, IPAddress from)
        {
            try { await serve(tcp, from); }
            catch (Exception e) { Refuse($"Verbindung von {from}: {e.GetType().Name}: {e.Message}"); }
            finally { door.Leave(from); tcp.Dispose(); }
        }
        try
        {
            while (true)
            {
                TcpClient tcp;
                try { tcp = await listener.AcceptTcpClientAsync(stop); }
                catch (SocketException e) { Refuse("Verbindung kam nicht zustande: " + e.Message); await Task.Delay(20, stop); continue; }
                IPAddress? from = null;
                try
                {
                    from = (tcp.Client.RemoteEndPoint as IPEndPoint)?.Address;
                    tcp.Client.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.KeepAlive, true); // finds out when the other computer is gone
                }
                catch (Exception e) when (e is SocketException or ObjectDisposedException) { from = null; } // already gone
                if (from is null) { tcp.Dispose(); continue; }
                if (from.IsIPv4MappedToIPv6) from = from.MapToIPv4();
                if (!MayConnect(from, Config.Now.Internet)) { Refuse("Verbindung von außerhalb des Heimnetzes abgelehnt"); tcp.Dispose(); continue; }
                if (!door.Enter(from)) { Refuse($"Zu viele Verbindungen, {from} abgelehnt"); tcp.Dispose(); continue; }
                _ = One(tcp, from);
            }
        }
        catch (OperationCanceledException) { }
        finally { listener.Stop(); }
    }
}
