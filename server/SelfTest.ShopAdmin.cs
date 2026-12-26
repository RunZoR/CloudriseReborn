using System.Net;
using System.Text;
using System.Text.Json;

namespace CloudriseReborn;

/// <summary>The management page of the shop: who gets in, what may be saved, and that a running server takes it over.</summary>
static partial class SelfTest
{
    static async Task ManagingTheShop(string dir, CancellationToken stop)
    {
        Directory.CreateDirectory(dir);
        var live = new Mall.Live(dir);
        int before = live.Now.Goods.Count;
        var file = Path.Combine(dir, Mall.FileName);
        var admin = new ShopAdmin(dir, null, 0);
        Expect(new ShopAdmin(dir, null, 0).Key == admin.Key && admin.Key.Length == 48, "Shopverwaltung: der Schlüssel bleibt nach einem Neustart gleich");
        using var running = CancellationTokenSource.CreateLinkedTokenSource(stop);
        var serving = admin.Serve(running.Token);
        using var web = new HttpClient { BaseAddress = new($"http://127.0.0.1:{admin.Port}") };

        async Task<(int Status, string Text, HttpResponseMessage Answer)> Ask(string path, string? key = null, string? host = null, string? origin = null, string? post = null, string type = "application/json")
        {
            var request = new HttpRequestMessage(post is null ? HttpMethod.Get : HttpMethod.Post, path);
            if (key is not null) request.Headers.Add("X-Shop-Key", key);
            if (host is not null) request.Headers.Host = host;
            if (origin is not null) request.Headers.Add("Origin", origin);
            if (post is not null) request.Content = new StringContent(post, Encoding.UTF8, type);
            var answer = await web.SendAsync(request, stop);
            return ((int)answer.StatusCode, await answer.Content.ReadAsStringAsync(stop), answer);
        }

        Expect(await ShopAdmin.IsRunning(admin.Port, admin.Key) && !await ShopAdmin.IsRunning(admin.Port, new string('0', 48)), "Shopverwaltung: ein zweiter Start erkennt die laufende Seite");
        var page = await Ask("/");
        Expect(page.Status == 200 && page.Text.Contains("page.js") && !page.Text.Contains(admin.Key) && (await Ask("/page.js")).Status == 200 && (await Ask("/page.css")).Status == 200
            && page.Answer.Headers.GetValues("Content-Security-Policy").Single().Contains("frame-ancestors 'none'"), "Shopverwaltung: die Seite, ohne Schlüssel darin");
        Expect((await Ask("/api/state")).Status == 401 && (await Ask("/api/state", "falsch")).Status == 401 && (await Ask("/api/goods", post: "{}")).Status == 401, "Shopverwaltung: ohne Schlüssel nichts");
        Expect((await Ask("/api/state", admin.Key, "boese.example")).Status == 403 && (await Ask("/", host: "127.0.0.1.boese.example")).Status == 403
            && (await Ask("/api/state", admin.Key, origin: "http://boese.example")).Status == 403 && (await Ask("/api/state", admin.Key, "localhost:9999")).Status == 200, "Shopverwaltung: fremde Webseiten kommen nicht durch");
        Expect((await Ask("/api/atlas?0", admin.Key)).Status == 404 && (await Ask("/../server.json", admin.Key)).Status == 404, "Shopverwaltung: ohne Spielordner keine Bilder, keine fremden Dateien");

        var state = JsonDocument.Parse((await Ask("/api/state", admin.Key)).Text).RootElement;
        var revision = state.GetProperty("revision").GetString()!;
        Expect(state.GetProperty("goods").GetArrayLength() == before && state.GetProperty("items").GetArrayLength() > before && state.GetProperty("broken").ValueKind == JsonValueKind.Null, "Shopverwaltung: Waren und alle Gegenstände");

        int coat = Mall.All.First(x => x.Value.Klass == 3).Key;
        string Body(string goods, string? from = null) => $"{{\"revision\":\"{from ?? revision}\",\"goods\":{goods}}}";
        var one = $"[{{\"exterior\":{coat},\"price\":123,\"active\":false,\"note\":\"Januar\",\"from\":\"2027-01-01 00:00\"}}]";
        Expect((await Ask("/api/goods", admin.Key, post: Body(one), type: "text/plain")).Status == 415 && (await Ask("/api/goods", admin.Key, post: "kaputt")).Status == 400
            && (await Ask("/api/goods", admin.Key, post: Body($"[{{\"exterior\":{coat},\"price\":0}}]"))).Status == 400 && (await Ask("/api/goods", admin.Key, post: Body("[{\"exterior\":99999999,\"price\":5}]"))).Status == 400
            && live.Now.Goods.Count == before, "Shopverwaltung: falsche Eingaben werden nicht gespeichert");
        var saved = await Ask("/api/goods", admin.Key, post: Body(one));
        var good = live.Now.Goods.Single();
        Expect(saved.Status == 200 && good is { Price: 123, Active: false, Note: "Januar", From: "2027-01-01 00:00" } && File.Exists(file + ".bak"), "Shopverwaltung: gespeichert, der laufende Server liest neu, die alte Datei bleibt als .bak");
        Expect((await Ask("/api/goods", admin.Key, post: Body("[]"))).Status == 409, "Shopverwaltung: nichts überschreiben, was inzwischen geändert wurde");

        File.WriteAllText(file, "von Hand verschrieben");
        state = JsonDocument.Parse((await Ask("/api/state", admin.Key)).Text).RootElement;
        Expect(state.GetProperty("broken").GetString() is { Length: > 0 } && (await Ask("/api/goods", admin.Key, post: Body("[]", state.GetProperty("revision").GetString()))).Status == 400
            && File.ReadAllText(file) == "von Hand verschrieben" && live.Now.Goods.Count == 1, "Shopverwaltung: eine fehlerhafte Datei bleibt liegen, der Server behält die Waren");
        byte[] Png(int width, int height)
        {
            var b = new byte[57];
            new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0, 0, 0, 13, 0x49, 0x48, 0x44, 0x52 }.CopyTo(b, 0);
            System.Buffers.Binary.BinaryPrimitives.WriteInt32BigEndian(b.AsSpan(16), width);
            System.Buffers.Binary.BinaryPrimitives.WriteInt32BigEndian(b.AsSpan(20), height);
            new byte[] { 0, 0, 0, 0, 0x49, 0x45, 0x4E, 0x44, 0xAE, 0x42, 0x60, 0x82 }.CopyTo(b, b.Length - 12);
            return b;
        }
        async Task<int> Put(string path, byte[] body, string type, string? key)
        {
            var request = new HttpRequestMessage(HttpMethod.Post, path) { Content = new ByteArrayContent(body) };
            request.Content.Headers.ContentType = new(type);
            if (key is not null) request.Headers.Add("X-Shop-Key", key);
            return (int)(await web.SendAsync(request, stop)).StatusCode;
        }
        var picture = Png(462, 230);
        var target = Path.Combine(dir, Banners.Folder, "top.png");
        Expect(await Put("/api/banner?top", picture, "image/png", null) == 401 && await Put("/api/banner?top", picture, "image/jpeg", admin.Key) == 415 && await Put("/api/banner?side", picture, "image/png", admin.Key) == 404
            && await Put("/api/banner?top", Png(462, 140), "image/png", admin.Key) == 400 && await Put("/api/banner?top", picture[..^1], "image/png", admin.Key) == 400 && await Put("/api/banner?top", new byte[100], "image/png", admin.Key) == 400
            && !File.Exists(target), "Shopverwaltung: nur ein PNG in der richtigen Größe wird als Werbebild angenommen");
        Expect(await Put("/api/banner?top", picture, "image/png", admin.Key) == 200 && File.ReadAllBytes(target).SequenceEqual(picture) && (await Ask("/api/banner?top", admin.Key)).Status == 200
            && (await Ask("/api/banner?bottom", admin.Key)).Status == 404 && (await Ask("/api/banner?top")).Status == 401, "Shopverwaltung: Werbebild gespeichert und wieder gezeigt");
        var rules = new ShopSettings.Live(dir);
        Expect(rules.Now.Over(Config.Now.Shop) == Config.Now.Shop, "Shopverwaltung: ohne eigene Einstellungen gilt server.json");
        Expect(await Put("/api/settings", "{\"questCoins\":-1}"u8.ToArray(), "application/json", admin.Key) == 400 && await Put("/api/settings", "{\"port\":1}"u8.ToArray(), "application/json", admin.Key) == 400
            && await Put("/api/settings", "{\"enabled\":false,\"startCoins\":7,\"topOff\":true}"u8.ToArray(), "application/json", admin.Key) == 200
            && rules.Now.Over(Config.Now.Shop) is { Enabled: false, StartCoins: 7 } now && now.QuestCoins == Config.Now.Shop.QuestCoins
            && new Banners(dir).List(live.Now, 1, DateTime.UtcNow, rules.Now).Array.Count == 0, "Shopverwaltung: Einstellungen gelten ohne Neustart");
        // Along with the server: the port is taken, the server still says where the page is, and takes it over when it is free.
        int port = admin.Port; // the listener forgets it once it is stopped
        var window = new StringWriter();
        var quiet = new StringWriter();
        using var other = CancellationTokenSource.CreateLinkedTokenSource(stop);
        var beside = ShopAdmin.Beside(dir, null, admin.Port, TextWriter.Synchronized(window), true, TimeSpan.FromMilliseconds(100), other.Token);
        var service = ShopAdmin.Beside(dir, null, 0, TextWriter.Synchronized(quiet), false, TimeSpan.FromSeconds(1), other.Token);
        for (int i = 0; i < 100 && (window.ToString() == "" || quiet.ToString() == ""); i++) await Task.Delay(50, stop);
        Expect(window.ToString().Contains(admin.Address) && !beside.IsCompleted && quiet.ToString().Contains("is running") && !quiet.ToString().Contains(admin.Key),
            "Shopverwaltung: neben dem Server steht der Link im Fenster, ohne Fenster ohne Schlüssel");
        running.Cancel();
        await serving;
        bool taken = false;
        for (int i = 0; i < 100 && !taken; i++) { await Task.Delay(100, stop); taken = await ShopAdmin.IsRunning(port, admin.Key); }
        Expect(taken, "Shopverwaltung: der Server übernimmt die Seite, wenn der Port frei wird");
        other.Cancel();
        await Task.WhenAll(beside, service);
    }
}
