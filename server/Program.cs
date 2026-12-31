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
                Console.Error.WriteLine("Cannot read the server status: " + e.Message);
                return 1;
            }
        }
        Config config;
        try
        {
            config = Config.Load(data);
            Choreography.Open(data);
            Trials.Open(data);
            Sizes.Open(data);
            BossHealth.Open(data);
            Arenas.Open(data);
            OwnPortals.Open(data);
            if (int.TryParse(Opt("--port", ""), out int wanted)) config = config with { Port = wanted };
            if (int.TryParse(Opt("--login-port", ""), out int wantedLogin)) config = config with { LoginPort = wantedLogin };
            if (config.Lan && !args.Contains("--lan") && !args.Contains("--internet") && !args.Any(a => a is "--check-config" or "--start-info" or "--find-client" or "--selftest" or "--bot"))
                Log("Without --lan the server stays on this PC. Passwords are still required.");
            config = config.ForStart(args.Contains("--lan"), args.Contains("--accounts"), args.Contains("--internet"));
        }
        catch (InvalidDataException e) { Console.Error.WriteLine(e.Message); return 4; }
        if (args.Contains("--start-info")) { Console.WriteLine(ServerStatus.Of(config).Json()); return 0; }
        if (args.Contains("--check-config")) return 0;

        if (args.Contains("--check-pack")) return GamePack.Check(Opt("--check-pack", ""));
        // A pack stands in for the game where it is not installed. The one of the container may be missing, then data/content has to be there.
        string? pack = args.Contains("--find-client") || args.Contains("--make-pack") ? null
            : args.Contains("--pack") ? Opt("--pack", "") : Environment.GetEnvironmentVariable(GamePack.Variable) is { Length: > 0 } usual && File.Exists(usual) ? usual : null;
        if (pack is not null && !File.Exists(pack)) { Console.Error.WriteLine($"There is no game pack at {pack}, see docs/HOSTING.md"); return 2; }
        var client = pack is null && OperatingSystem.IsWindows() ? ClientFolder.Find(args.Contains("--client") ? Opt("--client", "") : null, data) : null;
        bool without = pack is not null || client is null && !args.Contains("--client") && !args.Contains("--find-client") && Content.IsReady(data);
        if (client is null && !without)
        {
            if (!OperatingSystem.IsWindows())
            {
                Console.Error.WriteLine($"The game data is missing or does not fit this version: {Path.Combine(data, "content")}. Make a game pack on a Windows PC with the game and copy it here, or copy its folder data/content, see docs/HOSTING.md");
                return 2;
            }
            Console.Error.WriteLine("Swords of Legends Online was not found. Please give the game folder: --client \"<folder>\"");
            return 2;
        }
        if (args.Contains("--find-client")) { Console.WriteLine(client); return 0; }

        if (client is not null)
        {
            try { Oodle.Init(Path.Combine(client, "bin64")); }
            catch (Exception e) when (e is FileNotFoundException or DllNotFoundException) { Console.Error.WriteLine(e.Message); return 1; }
            if (args.Contains("--make-pack")) return GamePack.Make(client, Opt("--make-pack", Path.Combine("game", "game.pack")));
        }
        if ((pack ?? client) is { } source)
        {
            try { Content.Prepare(source, data); }
            catch (Exception e) when (e is InvalidDataException or IOException or UnauthorizedAccessException) { Console.Error.WriteLine(e.Message); return 1; }
            Content.Answer(source, data);
            if (pack is not null) GC.Collect(2, GCCollectionMode.Aggressive, true, true); // reading the pack takes some GB, a home server has better use for them
        }

        if (args.Contains("--bot")) { await Bot.Run(config.Port, Opt("--account", "bot"), Opt("--ticket", "ticket"), CancellationToken.None); return 0; }
        if (args.Contains("--selftest")) return await SelfTest.Run(Opt("--selftest", "")) ? 0 : 1;
        if (args.Contains("--shop-admin"))
        {
            Config.Now = config;
            int shopPort = int.TryParse(Opt("--shop-port", ""), out int p) && p is >= 1024 and <= 65535 ? p : config.ShopPageAt;
            return await ShopAdmin.Run(data, client, shopPort, !args.Contains("--no-browser"));
        }

        FileStream claim;
        try { claim = ServerStatus.Claim(data); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            Console.Error.WriteLine("Data folder in use or not writable: " + e.Message);
            return 1;
        }
        using var session = claim;
        OpenLog(Path.Combine(data, "server.log"));
        try { Database.Prepare(data, true); } // before the copy, so that no damaged file becomes one
        catch (Exception e) when (e is InvalidDataException or NotSupportedException or Microsoft.Data.Sqlite.SqliteException) { Log("WARNING: " + e.Message); return 1; }
        SafeFile.BackUp(data);
        using var stop = new CancellationTokenSource();
        Console.CancelKeyPress += (_, e) => { e.Cancel = true; stop.Cancel(); };
        using var ending = System.Runtime.InteropServices.PosixSignalRegistration.Create(System.Runtime.InteropServices.PosixSignal.SIGTERM, s => { s.Cancel = true; stop.Cancel(); }); // systemctl stop
        Config.Now = config;
        try { Loot.Now = Loot.Load(data); }
        catch (Exception e) when (e is InvalidDataException or IOException or UnauthorizedAccessException) { Log(e.Message); return 4; }
        Log($"Server \"{config.ServerName}\", realm \"{config.RealmName}\", rates: experience {config.Rates.Experience}, money {config.Rates.Money}, drops {config.Rates.Drops}");
        // Whoever lets other computers in has to use passwords. There is no switch to do without.
        var accounts = config.Lan || config.Internet || config.Passwords ? new Accounts(data) : null;
        OwnDungeons.Open(data); // after the game data, it asks for bosses and enemies
        var game = new Game(data, accounts);
        var login = Task.CompletedTask;
        using var certificate = accounts is null ? null : LoginServer.Certificate(data);
        if (without) Log("No game folder: the game data is ready, packets are sent uncompressed.");
        if (config.Internet)
        {
            Log("INTERNET MODE: anyone may connect. The game only runs over TLS, and a password is always required.");
            if (config.TrustPlayers) Log("trustPlayers is ignored in internet mode: the rules against cheating stay on.");
            if (!accounts!.List().Any(a => a.Admin)) Log("There is no admin account yet: --create-admin <name>");
            Log(config.Registration ? "Anyone may create an account (registration in server.json)." : "Only the host creates new accounts.");
        }
        if (config.Lan) Log("LAN mode: other computers in the home network may connect.");
        if (accounts is null) Log("No passwords: any program on this computer can use any account.");
        else login = new LoginServer(accounts, certificate!, game.HasCharacters).Serve(new TcpListener(config.ListenOn, config.LoginAt), stop.Token);
        var play = Serve(new TcpListener(config.ListenOn, config.Port), game, stop.Token, config.Internet ? certificate : null);
        if (!play.IsCompleted && !login.IsFaulted) ServerStatus.Of(config).Publish(session);
        if (client is not null && !play.IsCompleted) _ = Task.Run(() => Content.WatchQuestions(client, data, stop.Token));
        // Beside the game, and whatever happens to it the game runs on. The address carries the key, so it goes to a window only, never into a log.
        if (config.ShopPage && !play.IsCompleted)
            _ = Task.Run(() => ShopAdmin.Beside(data, client, config.ShopPageAt, Console.Out, !Console.IsOutputRedirected, TimeSpan.FromSeconds(15), stop.Token, game));
        var ended = await Task.WhenAny(login == Task.CompletedTask ? Task.Delay(Timeout.Infinite, stop.Token) : login, play);
        stop.Cancel();
        await ended.ContinueWith(t => { if (t.Exception is { } e) Log("Server stopped: " + e.GetBaseException().Message); }, TaskScheduler.Default);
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
        if (!Accounts.IsName(name)) { Console.Error.WriteLine("The account name needs 2 to 32 characters: letters, digits, _ and -"); return 2; }
        if (ReadNewPassword(name) is not { } password) return 2;
        new Accounts(data).SetPassword(name, password, args.Contains("--admin"));
        Console.WriteLine($"Account {name} saved.");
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
            Console.Error.WriteLine("Use: --list-accounts, --grant-admin <name>, --revoke-admin <name> or --create-admin <name>, each optionally with --data <folder>.");
            return 2;
        }
        string name = list ? "" : args[commandAt + 1];
        if (!list && !Accounts.IsName(name))
        {
            Console.Error.WriteLine("The account name needs 2 to 32 characters: letters, digits, _ and -");
            return 2;
        }
        try
        {
            string data = Path.GetFullPath(dataAfterCommand ? args[end + 1] : commandAt == 2 ? args[1] : "data");
            var accounts = new Accounts(data);
            if (list)
            {
                var entries = accounts.List();
                Console.WriteLine("Account\tRole\tCreated (UTC)");
                foreach (var e in entries) Console.WriteLine($"{e.Name}\t{(e.Admin ? "admin" : e.Banned ? "banned" : "player")}\t{e.Created.ToUniversalTime():o}");
                return 0;
            }
            if (command == "--create-admin") return CreateAdmin(accounts, name);
            bool admin = command == "--grant-admin";
            string role = admin ? "admin" : "player";
            switch (accounts.SetAdmin(name, admin))
            {
                case Accounts.AdminChange.NotFound:
                    Console.Error.WriteLine($"Account {name} was not found.");
                    return 3;
                case Accounts.AdminChange.LastAdmin:
                    Console.Error.WriteLine($"Account {name} is the last admin account. Make another account admin first.");
                    return 4;
                case Accounts.AdminChange.Unchanged:
                    Console.WriteLine($"Account {name} already has the role {role}.");
                    return 0;
                default:
                    Console.WriteLine($"Account {name} now has the role {role}.");
                    return 0;
            }
        }
        catch (Exception e) when (e is IOException or InvalidDataException or UnauthorizedAccessException or ArgumentException)
        {
            Console.Error.WriteLine($"Account management failed: {e.Message}");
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
                Console.WriteLine($"Admin account {name} was created.");
                return 0;
            }
        }
        Console.Error.WriteLine($"Account {name} already exists.");
        return 3;
    }

    static string? ReadNewPassword(string name, bool utf8Redirected = false)
    {
        bool redirected = Console.IsInputRedirected;
        if (redirected && utf8Redirected) Console.InputEncoding = new System.Text.UTF8Encoding(encoderShouldEmitUTF8Identifier: false);
        else Console.Write($"New password for {name} (at least 8 characters): ");
        var password = ReadPassword();
        if (!Accounts.IsPassword(password)) { Console.Error.WriteLine("The password needs 8 to 128 characters."); return null; }
        if (!redirected)
        {
            Console.Write("Once more: ");
            if (ReadPassword() != password) { Console.Error.WriteLine("The two entries are different."); return null; }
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
        Log($"Server running on {listener.LocalEndpoint}");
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
            Log($"[{number}] Client connected");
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
            catch (Exception e) { Refuse($"Connection from {from}: {e.GetType().Name}: {e.Message}"); }
            finally { door.Leave(from); tcp.Dispose(); }
        }
        try
        {
            while (true)
            {
                TcpClient tcp;
                try { tcp = await listener.AcceptTcpClientAsync(stop); }
                catch (SocketException e) { Refuse("Connection failed: " + e.Message); await Task.Delay(20, stop); continue; }
                IPAddress? from = null;
                try
                {
                    from = (tcp.Client.RemoteEndPoint as IPEndPoint)?.Address;
                    tcp.Client.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.KeepAlive, true); // finds out when the other computer is gone
                }
                catch (Exception e) when (e is SocketException or ObjectDisposedException) { from = null; } // already gone
                if (from is null) { tcp.Dispose(); continue; }
                if (from.IsIPv4MappedToIPv6) from = from.MapToIPv4();
                if (!MayConnect(from, Config.Now.Internet)) { Refuse("Refused a connection from outside the home network"); tcp.Dispose(); continue; }
                if (!door.Enter(from)) { Refuse($"Too many connections, refused {from}"); tcp.Dispose(); continue; }
                _ = One(tcp, from);
            }
        }
        catch (OperationCanceledException) { }
        finally { listener.Stop(); }
    }
}
