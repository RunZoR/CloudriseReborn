using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Authentication;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Text.Json;

namespace CloudriseReborn;

/// <summary>
/// Here the start program logs in, over TLS: one line of JSON { op, account, password } there, one line { ok, ticket, error } back.
/// The certificate is our own, so players compare its fingerprint, which the owner of the server gives them.
/// </summary>
sealed class LoginServer(Accounts accounts, X509Certificate2 certificate, Func<string, bool> hasCharacters)
{
    const int MostLine = 1024;
    static readonly TimeSpan Patience = TimeSpan.FromSeconds(10);
    readonly Doorman _door = new(4, 100);
    readonly Tries<IPAddress> _wrong = new(10, TimeSpan.FromMinutes(5)), _new = new(5, TimeSpan.FromHours(1));
    // Many computers may try the same account together. Whoever has logged in from an address before is not held up by that.
    readonly Tries<string> _guessed = new(30, TimeSpan.FromMinutes(15));
    readonly HashSet<(string Account, IPAddress From)> _known = []; // under itself
    const int MostKnown = 100_000;
    readonly SemaphoreSlim _hashing = new(Math.Max(1, Environment.ProcessorCount / 4)); // checking a password is hard work on purpose

    sealed record Request(string? op, string? account, string? password);

    public async Task Serve(TcpListener listener, CancellationToken stop)
    {
        listener.Start();
        Program.Log($"Anmeldung läuft auf {listener.LocalEndpoint}, Fingerabdruck {Fingerprint(certificate)}");
        await Program.Accept(listener, _door, (tcp, from) => Answer(tcp, from, stop), stop);
    }

    async Task Answer(TcpClient tcp, IPAddress from, CancellationToken server)
    {
        using var time = CancellationTokenSource.CreateLinkedTokenSource(server);
        time.CancelAfter(Patience);
        try
        {
            await using var tls = new SslStream(tcp.GetStream());
            await tls.AuthenticateAsServerAsync(new SslServerAuthenticationOptions { ServerCertificate = certificate, EnabledSslProtocols = SslProtocols.Tls12 | SslProtocols.Tls13 }, time.Token);
            var reply = await Decide(await ReadLine(tls, time.Token), from, time.Token);
            await tls.WriteAsync(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(reply) + "\n"), time.Token);
            await tls.ShutdownAsync();
        }
        catch (Exception e) when (e is IOException or OperationCanceledException or AuthenticationException or InvalidDataException or JsonException or SocketException or ObjectDisposedException)
        {
            Program.Log($"Anmeldung von {from} abgebrochen: {e.GetType().Name}"); // never the content, it may hold a password
        }
    }

    static async Task<byte[]> ReadLine(Stream s, CancellationToken stop)
    {
        var line = new byte[MostLine];
        for (int n = 0; ;)
        {
            int got = await s.ReadAsync(line.AsMemory(n), stop);
            if (got == 0) throw new EndOfStreamException();
            int end = Array.IndexOf(line, (byte)'\n', n, got);
            if (end >= 0) return line[..end];
            if ((n += got) == MostLine) throw new InvalidDataException("Zeile zu lang");
        }
    }

    async Task<Dictionary<string, object>> Decide(byte[] line, IPAddress from, CancellationToken stop)
    {
        static Dictionary<string, object> No(string why) => new() { ["ok"] = false, ["error"] = why };
        if (JsonSerializer.Deserialize<Request>(line) is not { op: "login" or "register", account: { } name, password: { } password } r) return No("invalid");
        if (!Accounts.IsName(name)) return No("name");
        if (!Accounts.IsPassword(password)) return No("password");
        bool register = r.op == "register";
        if (register && !Config.Now.Registration) return No("closed");
        if (!_wrong.Count(from) || register && !_new.Count(from)) { Program.Log($"Anmeldung von {from} abgelehnt: zu viele Versuche"); return No("wait"); }
        var key = name.ToLowerInvariant();
        bool known;
        lock (_known) known = IPAddress.IsLoopback(from) || _known.Contains((key, from));
        if (!register && !known && !_guessed.Count(key)) { Program.Log($"Anmeldung von {from} abgelehnt: zu viele Versuche für dasselbe Konto"); return No("wait"); }
        Accounts.Entry? account;
        await _hashing.WaitAsync(stop);
        try
        {
            if (register && !await Task.Run(() => accounts.Register(name, password, hasCharacters), stop)) return No("taken");
            account = register ? accounts.Find(name) : await Task.Run(() => accounts.Check(name, password), stop);
        }
        finally { _hashing.Release(); }
        if (account is null) { Program.Log($"Falsches Passwort oder unbekanntes Konto, von {from}"); return No("wrong"); }
        _wrong.Forgive(from);
        if (!register && !known) _guessed.Forgive(key);
        lock (_known) { if (_known.Count >= MostKnown) _known.Clear(); _known.Add((key, from)); }
        if (account.Banned) { Program.Log($"Gesperrtes Konto {account.Name} abgewiesen, von {from}"); return No("banned"); }
        Program.Log($"Konto {account.Name} {(register ? "angelegt" : "angemeldet")}, von {from}");
        return new() { ["ok"] = true, ["ticket"] = accounts.Issue(account, from), ["account"] = account.Name, ["server"] = Config.Now.ServerName, ["tls"] = Config.Now.Internet };
    }

    public static string Fingerprint(X509Certificate2 c) => Convert.ToHexString(SHA256.HashData(c.RawData));

    /// <summary>The certificate of this server, made at the first start. Whoever has the file can pretend to be this server, it stays in the data folder.</summary>
    public static X509Certificate2 Certificate(string dataDir)
    {
        var file = Path.Combine(dataDir, "login-certificate.pfx");
        if (!File.Exists(file))
        {
            using var key = RSA.Create(3072);
            var request = new CertificateRequest("CN=CloudriseReborn", key, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
            request.CertificateExtensions.Add(new X509BasicConstraintsExtension(false, false, 0, true));
            using var made = request.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddYears(20));
            SafeFile.Write(file, made.Export(X509ContentType.Pfx));
        }
        return X509CertificateLoader.LoadPkcs12FromFile(file, null);
    }
}
