using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace CloudriseReborn;

/// <summary>
/// The pages for the owner of the server: the management of the shop (--shop-admin), which only changes data/shop.json, the running server reads that file again,
/// and the window of the game master (/master), which needs the running game and therefore only works beside it, see <see cref="Game.Overview"/>.
///
/// Who gets in: it listens on 127.0.0.1 only, in every mode of the server. Whoever asks for data needs the key from the address the start prints.
/// The key stays the same from start to start (data/shop-key.txt), so a reload or a bookmark in the owner's browser keeps working.
/// Another website in the browser does not know it, and the check of the Host header stops one that points its own name at 127.0.0.1.
/// </summary>
sealed partial class ShopAdmin
{
    const int MostHead = 16 * 1024, MostBody = 1 << 20;

    readonly string _data, _file;
    readonly ShopArt _art;
    readonly Banners _banners;
    readonly ShopSettings.Live _settings;
    readonly TcpListener _listener;
    readonly Lock _saving = new();
    readonly Game? _game;

    const string KeyFile = "shop-key.txt";

    public string Key { get; }
    public int Port => ((IPEndPoint)_listener.LocalEndpoint).Port;
    public string Address => $"http://127.0.0.1:{Port}/#{Key}";
    /// <summary>The window of the game master for the server with this data folder.</summary>
    public static string MasterAddress(string data, int port) => $"http://127.0.0.1:{port}/master#{ReadKey(Path.Combine(data, KeyFile))}";

    public ShopAdmin(string data, string? client, int port, Game? game = null)
    {
        _game = game;
        _data = data;
        _file = Path.Combine(data, Mall.FileName);
        _art = new(data, client);
        _banners = new(data);
        _settings = new(data);
        Key = ReadKey(Path.Combine(data, KeyFile));
        _listener = new(IPAddress.Loopback, port); // not a setting on purpose
        _listener.Start();
    }

    /// <summary>The key of this data folder, made at the first start. Deleting the file makes a new one.</summary>
    static string ReadKey(string file)
    {
        if (File.Exists(file) && File.ReadAllText(file).Trim() is { Length: 48 } known && known.All(char.IsAsciiHexDigit)) return known;
        var key = Convert.ToHexString(RandomNumberGenerator.GetBytes(24));
        SafeFile.Write(file, Encoding.ASCII.GetBytes(key));
        return key;
    }

    /// <summary>The whole command: serves until Ctrl+C.</summary>
    public static async Task<int> Run(string data, string? client, int port, bool browser)
    {
        ShopAdmin admin;
        try { admin = new(data, client, port); }
        catch (SocketException e)
        {
            var key = ReadKey(Path.Combine(data, KeyFile));
            if (await IsRunning(port, key)) // a second double-click: show the page that is there
            {
                Announce($"http://127.0.0.1:{port}/#{key}", browser);
                return 0;
            }
            Console.Error.WriteLine($"Port {port} is in use ({e.SocketErrorCode}). Is the shop management already running? Otherwise: --shop-port <number>");
            return 1;
        }
        Mall.Load(data); // makes the example if there is no list yet
        admin._art.Prepare();
        Announce(admin.Address, browser);
        Console.WriteLine("Only reachable on this computer. Press Ctrl+C to stop.");
        using var stop = new CancellationTokenSource();
        Console.CancelKeyPress += (_, e) => { e.Cancel = true; stop.Cancel(); };
        await admin.Serve(stop.Token);
        return 0;
    }

    /// <summary>
    /// The page that runs along with the game server. If the port is taken, for example by shop.cmd, the server goes on and takes the page over
    /// once the port is free. Nothing here may stop the server.
    /// </summary>
    /// <param name="show">False if nobody sees the window: the output of a service ends up in a log, which must not have the key.</param>
    public static async Task Beside(string data, string? client, int port, TextWriter window, bool show, TimeSpan retry, CancellationToken stop, Game? game = null)
    {
        void Say(string address) => window.WriteLine(show ? $"{Environment.NewLine}  Shop management: {address}{Environment.NewLine}  Game master:     {address.Replace("/#", "/master#")}{Environment.NewLine}"
            : "Shop management is running. For its address run --shop-admin --no-browser with the same --data folder.");
        try
        {
            for (bool told = false; !stop.IsCancellationRequested; await Task.Delay(retry, stop))
            {
                ShopAdmin admin;
                try { admin = new(data, client, port, game); }
                catch (SocketException)
                {
                    if (told) continue;
                    told = true;
                    var key = ReadKey(Path.Combine(data, KeyFile));
                    if (await IsRunning(port, key)) Say($"http://127.0.0.1:{port}/#{key}");
                    else window.WriteLine($"Shop management: port {port} is in use, the page starts once it is free.");
                    continue;
                }
                try
                {
                    Mall.Load(data);
                    admin._art.Prepare();
                }
                catch { admin._listener.Stop(); throw; }
                Say(admin.Address);
                await admin.Serve(stop);
                return;
            }
        }
        catch (OperationCanceledException) { }
        catch (Exception e) { window.WriteLine($"Shop management did not start, the game runs without it: {e.Message}"); }
    }

    static void Announce(string address, bool browser)
    {
        Console.WriteLine($"Shop management: {address}");
        if (browser && OperatingSystem.IsWindows())
            try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(address) { UseShellExecute = true }); }
            catch (Exception e) when (e is System.ComponentModel.Win32Exception or FileNotFoundException) { Console.WriteLine("Please open the address yourself."); }
    }

    /// <summary>True if the shop management of this data folder already answers on the port.</summary>
    public static async Task<bool> IsRunning(int port, string key)
    {
        using var web = new System.Net.Http.HttpClient { Timeout = TimeSpan.FromSeconds(5) };
        var ask = new System.Net.Http.HttpRequestMessage(System.Net.Http.HttpMethod.Get, $"http://127.0.0.1:{port}/api/state");
        ask.Headers.Add("X-Shop-Key", key);
        try { return (await web.SendAsync(ask)).IsSuccessStatusCode; }
        catch (Exception e) when (e is System.Net.Http.HttpRequestException or TaskCanceledException) { return false; }
    }

    public async Task Serve(CancellationToken stop)
    {
        using var room = new SemaphoreSlim(32);
        try
        {
            while (true)
            {
                var tcp = await _listener.AcceptTcpClientAsync(stop);
                await room.WaitAsync(stop);
                _ = Task.Run(async () =>
                {
                    try { await Answer(tcp, stop); }
                    catch (Exception e) when (e is IOException or SocketException or OperationCanceledException or ObjectDisposedException) { }
                    catch (Exception e) { Console.Error.WriteLine($"Shop-Verwaltung: {e.GetType().Name}: {e.Message}"); }
                    finally { tcp.Dispose(); try { room.Release(); } catch (ObjectDisposedException) { } }
                }, CancellationToken.None);
            }
        }
        catch (OperationCanceledException) { }
        finally { _listener.Stop(); }
    }

    // ---- a small part of HTTP, one request per connection ----

    sealed record Request(string Method, string Path, string Query, Dictionary<string, string> Headers, byte[] Body);
    sealed record Reply(int Status, string Type, byte[] Body);

    static Reply Json(object value, int status = 200) => new(status, "application/json; charset=utf-8", JsonSerializer.SerializeToUtf8Bytes(value, Web));
    static Reply Fail(int status, string message) => Json(new { error = message }, status);
    static readonly JsonSerializerOptions Web = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };

    async Task Answer(TcpClient tcp, CancellationToken stop)
    {
        using var time = CancellationTokenSource.CreateLinkedTokenSource(stop);
        time.CancelAfter(TimeSpan.FromSeconds(20));
        var net = tcp.GetStream();
        Reply reply;
        try { reply = await Read(net, time.Token) is not { } request ? Fail(400, "bad request") : request.Path.StartsWith("/api/game", StringComparison.Ordinal) ? await Master(request, time.Token) : Handle(request); }
        catch (Exception e) when (e is InvalidDataException or UnauthorizedAccessException) { reply = Fail(500, e.Message); }
        var head = $"HTTP/1.1 {reply.Status} {(reply.Status == 200 ? "OK" : "Error")}\r\nContent-Type: {reply.Type}\r\nContent-Length: {reply.Body.Length}\r\n"
            + "Connection: close\r\nCache-Control: no-store\r\nX-Content-Type-Options: nosniff\r\nX-Frame-Options: DENY\r\nReferrer-Policy: no-referrer\r\nCross-Origin-Resource-Policy: same-origin\r\n"
            + "Content-Security-Policy: default-src 'self'; frame-ancestors 'none'; base-uri 'none'; form-action 'none'\r\n\r\n";
        await net.WriteAsync(Encoding.ASCII.GetBytes(head), time.Token);
        await net.WriteAsync(reply.Body, time.Token);
        tcp.Client.Shutdown(SocketShutdown.Send);
    }

    static async Task<Request?> Read(Stream net, CancellationToken stop)
    {
        var buffer = new byte[MostHead];
        int got = 0, end;
        while ((end = buffer.AsSpan(0, got).IndexOf("\r\n\r\n"u8)) < 0)
        {
            if (got == buffer.Length) return null;
            int n = await net.ReadAsync(buffer.AsMemory(got), stop);
            if (n == 0) return null;
            got += n;
        }
        var lines = Encoding.ASCII.GetString(buffer, 0, end).Split("\r\n");
        if (lines[0].Split(' ') is not [var method, var target, _] || !target.StartsWith('/')) return null;
        var headers = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var line in lines.Skip(1))
        {
            int colon = line.IndexOf(':');
            if (colon <= 0 || !headers.TryAdd(line[..colon], line[(colon + 1)..].Trim())) return null; // nothing twice
        }
        if (headers.ContainsKey("Transfer-Encoding")) return null;
        int length = 0;
        if (headers.TryGetValue("Content-Length", out var text) && (!int.TryParse(text, out length) || length is < 0 or > MostBody)) return null;
        var body = new byte[length];
        int have = Math.Min(length, got - end - 4);
        buffer.AsSpan(end + 4, have).CopyTo(body);
        await net.ReadExactlyAsync(body.AsMemory(have), stop);
        int q = target.IndexOf('?');
        return new(method, q < 0 ? target : target[..q], q < 0 ? "" : target[(q + 1)..], headers, body);
    }

    /// <summary>The name in the Host header. A port other than ours is fine, a tunnel may use one.</summary>
    static bool IsOwnHost(string host) => Uri.TryCreate("http://" + host, UriKind.Absolute, out var u) && u.UserInfo == "" && u.PathAndQuery == "/" && u.Host is "127.0.0.1" or "localhost";

    static Reply? Stranger(Request r) =>
        !r.Headers.TryGetValue("Host", out var host) || !IsOwnHost(host) ? Fail(403, "wrong host")
        : r.Headers.TryGetValue("Origin", out var origin) && origin != "http://" + host ? Fail(403, "wrong origin") : null;

    Reply? WithoutKey(Request r) =>
        !r.Headers.TryGetValue("X-Shop-Key", out var key) || !CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(key), Encoding.UTF8.GetBytes(Key))
            ? Fail(401, "This page was opened without its key. Start shop.cmd (on Linux --shop-admin) and use the page it opens.") : null;

    static bool IsJson(Request r) => r.Headers.TryGetValue("Content-Type", out var type) && type.StartsWith("application/json", StringComparison.Ordinal);

    /// <summary>The window of the game master: what it shows, and what its buttons do.</summary>
    async Task<Reply> Master(Request r, CancellationToken stop)
    {
        if ((Stranger(r) ?? WithoutKey(r)) is { } refused) return refused;
        if (_game is null) return Fail(503, "The game does not run here. Start the server and open the page it names.");
        switch (r.Method, r.Path)
        {
            case ("GET", "/api/game"): return Json(_game.Overview(long.TryParse(r.Query, out long me) ? me : 0));
            case ("GET", "/api/game/lists"): return Json(new { lists = Game.Lists(), classes = _art.Vocations, server = Config.Now.ServerName });
            case ("GET", "/api/game/own"): return Json(Game.OwnChoices());
            case ("GET", "/api/game/items"): return Json(Game.FindItems(Uri.UnescapeDataString(r.Query)));
            case ("GET", "/api/game/buffs"): return Json(Game.FindBuffs(Uri.UnescapeDataString(r.Query)));
            case ("POST", "/api/game") when IsJson(r):
                Game.Wish? wish;
                try { wish = JsonSerializer.Deserialize<Game.Wish>(r.Body, Web); } catch (JsonException) { wish = null; }
                return wish is null ? Fail(400, "bad request") : Json(new { said = await _game.Obey(wish, stop) });
            default: return Fail(404, "not found");
        }
    }

    Reply Handle(Request r)
    {
        if (Stranger(r) is { } refused) return refused;
        if (r.Method == "GET" && Page(r.Path) is { } page) return page;
        if (WithoutKey(r) is { } keyless) return keyless;
        return (r.Method, r.Path) switch
        {
            ("GET", "/api/state") => State(),
            ("GET", "/api/sprites") => Json(_art.Sprites.ToDictionary(s => s.Key, s => new object[] { s.Value.Atlas, s.Value.X, s.Value.Y, s.Value.W, s.Value.H })),
            ("GET", "/api/atlas") => int.TryParse(r.Query, out int n) && _art.Atlas(n) is { } dds ? new(200, "application/octet-stream", dds) : Fail(404, "no such picture"),
            ("GET", "/api/banner") => Array.IndexOf(Banners.Places, r.Query) is >= 0 and var at && _banners.Read(at + 1) is { } png ? new(200, "image/png", png) : Fail(404, "no such picture"),
            ("POST", "/api/banner") => r.Headers.TryGetValue("Content-Type", out var kind) && kind == "image/png" ? SavePicture(r.Query, r.Body) : Fail(415, "PNG only"),
            ("POST", "/api/settings") => IsJson(r) ? SaveSettings(r.Body) : Fail(415, "JSON only"),
            ("POST", "/api/goods") => IsJson(r) ? Save(r.Body) : Fail(415, "JSON only"),
            _ => Fail(404, "not found"),
        };
    }

    static Reply? Page(string path)
    {
        var (name, type) = path switch
        {
            "/" => ("page.html", "text/html; charset=utf-8"),
            "/page.js" => ("page.js", "text/javascript; charset=utf-8"),
            "/page.css" => ("page.css", "text/css; charset=utf-8"),
            "/master" => ("master.html", "text/html; charset=utf-8"),
            "/master.js" => ("master.js", "text/javascript; charset=utf-8"),
            "/master.css" => ("master.css", "text/css; charset=utf-8"),
            _ => ("", ""),
        };
        if (name == "") return null;
        using var from = typeof(ShopAdmin).Assembly.GetManifestResourceStream("shopadmin." + name) ?? throw new InvalidDataException($"{name} is missing in the program file");
        var all = new MemoryStream();
        from.CopyTo(all);
        return new(200, type, all.ToArray());
    }

    // ---- the data ----

    static string Revision(byte[] content) => Convert.ToHexString(SHA256.HashData(content));

    Reply State()
    {
        byte[] content = File.Exists(_file) ? File.ReadAllBytes(_file) : [];
        IReadOnlyList<Mall.Good> goods = [];
        string? broken = null;
        try { if (content.Length > 0) goods = Mall.Parse(Encoding.UTF8.GetString(content).TrimStart('﻿')).Goods; }
        catch (InvalidDataException e) { broken = e.Message; }
        var own = _settings.Now;
        var shop = own.Over(Config.Now.Shop);
        return Json(new
        {
            revision = Revision(content), broken, goods = goods.Select(Row), items = Items(), vocations = _art.Vocations, pictures = _art.Sprites.Count > 0,
            settings = new { shop.Enabled, shop.StartCoins, shop.QuestCoins, shop.EnemyCoins, topOff = own.Off(1), bottomOff = own.Off(2) },
            banners = new[] { 1, 2 }.Select(place => new { name = Banners.Places[place - 1], Banners.Size(place).Width, Banners.Size(place).Height, picture = _banners.Read(place) is not null }),
        });
    }

    Reply SavePicture(string place, byte[] png)
    {
        int at = Array.IndexOf(Banners.Places, place) + 1;
        if (at == 0) return Fail(404, "no such area");
        var (width, height) = Banners.Size(at);
        if (!Banners.Fits(png, at)) return Fail(400, $"the picture must be a PNG of {width} x {height} pixels, at most {Banners.MostBytes / 1_000_000} MB");
        lock (_saving)
        {
            Directory.CreateDirectory(Path.Combine(_data, Banners.Folder));
            SafeFile.Write(Path.Combine(_data, Banners.Folder, place + ".png"), png);
        }
        Console.WriteLine($"{DateTime.Now:HH:mm:ss} {Banners.Folder}/{place}.png saved");
        return Json(new { });
    }

    Reply SaveSettings(byte[] body)
    {
        ShopSettings settings;
        try { settings = ShopSettings.Parse(Encoding.UTF8.GetString(body)); }
        catch (InvalidDataException e) { return Fail(400, e.Message); }
        lock (_saving) SafeFile.Write(Path.Combine(_data, ShopSettings.FileName), settings.Write());
        Console.WriteLine($"{DateTime.Now:HH:mm:ss} {ShopSettings.FileName} saved");
        return Json(new { });
    }

    static object Row(Mall.Good g) => new { g.Exterior, g.Mount, g.Price, g.SalePrice, g.SaleFrom, g.SaleUntil, g.From, g.Until, g.Home, g.Banner, g.Active, g.Note };

    IEnumerable<object> Items()
    {
        object Item(int exterior, int mount, int tab, int quality, int bodies, int classes, bool sold, bool card, string raw, string?[] icons)
        {
            var (zh, en, de) = _art.Name(raw);
            return new { exterior, mount, tab, quality, bodies, classes, sold, card, zh, en, de, icons };
        }
        foreach (var (id, x) in Mall.All.OrderByDescending(e => e.Key)) yield return Item(id, 0, x.Tab, x.Quality, x.Bodies, x.Classes, x.Sold, x.HasCards, x.Name, [x.Icon, x.Male, x.Female, x.Small]);
        foreach (var (id, m) in Mounts.All.Where(m => m.Value.Open).OrderByDescending(e => e.Key))
            yield return Item(0, id, 5, m.Quality, 14, m.Classes, m.Listed, m.Card, m.Name, [m.Icon, null, null, null]);
    }

    /// <summary>The whole list at once. It is checked with the same rules as the file, and only written if nobody changed the file meanwhile.</summary>
    Reply Save(byte[] body)
    {
        string revision, goods;
        try
        {
            using var doc = JsonDocument.Parse(body);
            revision = doc.RootElement.GetProperty("revision").GetString() ?? "";
            goods = doc.RootElement.GetProperty("goods").GetRawText();
        }
        catch (Exception e) when (e is JsonException or KeyNotFoundException or InvalidOperationException) { return Fail(400, "bad request"); }
        lock (_saving)
        {
            byte[] content = File.Exists(_file) ? File.ReadAllBytes(_file) : [];
            if (Revision(content) != revision) return Fail(409, "shop.json was changed elsewhere");
            byte[] fresh;
            try
            {
                if (content.Length > 0) Mall.Parse(Encoding.UTF8.GetString(content).TrimStart('﻿')); // a broken file is the owner's to repair
                var list = Mall.Parse(goods);
                if (list.Goods.Any(g => g.Note is null || g.Note.Length > 200)) return Fail(400, "a note may have 200 characters");
                fresh = Encoding.UTF8.GetBytes(Mall.Write(list.Goods));
            }
            catch (InvalidDataException e) { return Fail(400, e.Message); }
            SafeFile.Write(_file, fresh);
            Console.WriteLine($"{DateTime.Now:HH:mm:ss} {Mall.FileName} saved");
            return Json(new { revision = Revision(fresh) });
        }
    }
}
