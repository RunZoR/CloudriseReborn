using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace CloudriseReborn;

/// <summary>
/// Accounts with passwords, and the tickets that let the game in. The game itself never sees the password: the start program sends it to
/// <see cref="LoginServer"/> and gets a ticket, which works once, for a short time and only from the same address.
/// </summary>
sealed class Accounts(string dataDir)
{
    public const string FileName = "accounts.json";
    const int Rounds = 600_000, SaltSize = 16, HashSize = 32;
    const int MostTickets = 5000, TicketsEach = 5;
    public static readonly TimeSpan TicketTime = TimeSpan.FromMinutes(3); // the game needs a while to start

    /// <summary>Rounds is kept with the hash, so that it can be raised later.</summary>
    public sealed record Entry(string Name, string Salt, string Hash, int Rounds, bool Admin, DateTime Created, bool Banned = false);
    public sealed record Summary(string Name, bool Admin, DateTime Created, bool Banned = false);
    public enum AdminChange { Changed, Unchanged, NotFound, LastAdmin }
    public enum BanChange { Changed, Unchanged, NotFound, IsAdmin }
    sealed record Ticket(string Account, string PasswordSalt, IPAddress From, DateTime Until);

    readonly Lock _ticketLock = new();
    readonly Dictionary<string, Ticket> _tickets = []; // by the hash of the ticket
    readonly string _dir = Path.GetFullPath(dataDir);

    /// <summary>Small and upper case count as the same name, the way it was first written stays.</summary>
    static string Key(string name) => name.ToLowerInvariant();
    public static bool IsName(string name) => name.Length is >= 2 and <= 32 && name.All(ch => char.IsAsciiLetterOrDigit(ch) || ch is '_' or '-');
    public static bool IsPassword(string password) => password.Length is >= 8 and <= 128;

    // Keep this file in place: deleting it would let two processes lock different files.
    // Reads take the same lock because SafeFile.Read can restore the backup.
    FileStream? LockFile(bool createDirectory = false)
    {
        if (createDirectory) Directory.CreateDirectory(_dir);
        var path = Path.Combine(_dir, "accounts.lock");
        long start = Environment.TickCount64;
        while (true)
            try { return new FileStream(path, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None); }
            catch (DirectoryNotFoundException) when (!createDirectory) { return null; }
            catch (IOException e) when ((e.HResult & 0xFFFF) is 11 or 32 or 33)
            {
                if (Environment.TickCount64 - start >= 5000) throw new IOException("Die Kontodatei ist belegt.", e);
                Thread.Sleep(20);
            }
    }

    // Read every time: the owner can set a password from the command line while the server runs.
    Dictionary<string, Entry> Load() => SafeFile.Read(Path.Combine(_dir, FileName), raw => JsonSerializer.Deserialize<Dictionary<string, Entry>>(raw) ?? throw new InvalidDataException()) ?? [];

    public void BackUp()
    {
        using var access = LockFile();
        if (access is not null) SafeFile.BackUp(_dir);
    }

    public Entry? Find(string name)
    {
        using var access = LockFile();
        return access is null ? null : Load().GetValueOrDefault(Key(name));
    }

    public Summary[] List()
    {
        using var access = LockFile();
        if (access is null) return [];
        return Load().Values.OrderBy(e => e.Name, StringComparer.OrdinalIgnoreCase)
            .Select(e => new Summary(e.Name, e.Admin, e.Created, e.Banned)).ToArray();
    }

    public AdminChange SetAdmin(string name, bool admin)
    {
        using var access = LockFile();
        if (access is null) return AdminChange.NotFound;
        var all = Load();
        var key = Key(name);
        if (!all.TryGetValue(key, out var entry)) return AdminChange.NotFound;
        if (entry.Admin == admin) return AdminChange.Unchanged;
        if (!admin && all.Values.Count(e => e.Admin) == 1) return AdminChange.LastAdmin;
        all[key] = entry with { Admin = admin };
        Save(all);
        return AdminChange.Changed;
    }

    /// <summary>A banned account cannot log in any more. An administrator has to lose that role first.</summary>
    public BanChange SetBanned(string name, bool banned)
    {
        using var access = LockFile();
        if (access is null) return BanChange.NotFound;
        var all = Load();
        var key = Key(name);
        if (!all.TryGetValue(key, out var entry)) return BanChange.NotFound;
        if (entry.Banned == banned) return BanChange.Unchanged;
        if (banned && entry.Admin) return BanChange.IsAdmin;
        all[key] = entry with { Banned = banned };
        Save(all);
        return BanChange.Changed;
    }

    /// <summary>For the owner of the server: creates the account or gives it a new password. An account once made administrator stays one.</summary>
    public void SetPassword(string name, string password, bool admin)
    {
        if (!IsName(name) || !IsPassword(password)) throw new ArgumentException("Kontoname oder Passwort ist nicht erlaubt");
        var (salt, hash) = Create(password);
        using (LockFile(createDirectory: true))
        {
            var all = Load();
            var old = all.GetValueOrDefault(Key(name));
            all[Key(name)] = new(old?.Name ?? name, salt, hash, Rounds, admin || old is { Admin: true }, old?.Created ?? DateTime.UtcNow, !admin && old is { Banned: true });
            Save(all);
        }
    }

    /// <summary>The owner can assign old characters to a new administrator without overwriting an existing account.</summary>
    public bool CreateAdmin(string name, string password)
    {
        if (!IsName(name) || !IsPassword(password)) throw new ArgumentException("Kontoname oder Passwort ist nicht erlaubt");
        return AddAccount(name, password, true);
    }

    /// <summary>A player makes an account. False if the name is taken, also by characters from the time without passwords: only the owner gives those away.</summary>
    public bool Register(string name, string password, Func<string, bool> hasCharacters)
    {
        if (!IsName(name) || !IsPassword(password)) return false;
        return AddAccount(name, password, false, hasCharacters);
    }

    bool AddAccount(string name, string password, bool admin, Func<string, bool>? hasCharacters = null)
    {
        var (salt, hash) = Create(password);
        using var access = LockFile(createDirectory: true);
        var all = Load();
        if (hasCharacters?.Invoke(name) == true || !all.TryAdd(Key(name), new(name, salt, hash, Rounds, admin, DateTime.UtcNow))) return false;
        Save(all);
        return true;
    }

    void Save(Dictionary<string, Entry> all) => SafeFile.Write(Path.Combine(_dir, FileName), JsonSerializer.SerializeToUtf8Bytes(all, new JsonSerializerOptions { WriteIndented = true }));

    static (string Salt, string Hash) Create(string password)
    {
        var salt = RandomNumberGenerator.GetBytes(SaltSize);
        return (Convert.ToBase64String(salt), Convert.ToBase64String(Hash(password, salt, Rounds)));
    }

    static byte[] Hash(string password, byte[] salt, int rounds) => Rfc2898DeriveBytes.Pbkdf2(password, salt, rounds, HashAlgorithmName.SHA256, HashSize);

    /// <summary>Takes equally long for an unknown name, so that nobody can find out which accounts exist.</summary>
    public Entry? Check(string name, string password)
    {
        var e = Find(name);
        var hash = Hash(password, e is null ? new byte[SaltSize] : Convert.FromBase64String(e.Salt), e?.Rounds ?? Rounds);
        return e is not null && CryptographicOperations.FixedTimeEquals(hash, Convert.FromBase64String(e.Hash)) ? e : null;
    }

    static string Digest(string ticket) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(ticket)));
    static IPAddress Plain(IPAddress a) => a.IsIPv4MappedToIPv6 ? a.MapToIPv4() : a;

    public string Issue(Entry account, IPAddress from, DateTime? now = null)
    {
        var time = now ?? DateTime.UtcNow;
        var ticket = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
        lock (_ticketLock)
        {
            foreach (var t in _tickets.Where(t => t.Value.Until <= time).ToArray()) _tickets.Remove(t.Key);
            foreach (var t in _tickets.Where(t => t.Value.Account == account.Name).OrderByDescending(t => t.Value.Until).Skip(TicketsEach - 1).ToArray()) _tickets.Remove(t.Key);
            if (_tickets.Count >= MostTickets) _tickets.Remove(_tickets.MinBy(t => t.Value.Until).Key);
            _tickets[Digest(ticket)] = new(account.Name, account.Salt, Plain(from), time + TicketTime);
        }
        return ticket;
    }

    /// <summary>The account a ticket belongs to. Whatever the answer, the ticket is used up.</summary>
    public Entry? Redeem(string ticket, string name, IPAddress from, DateTime? now = null)
    {
        Ticket? t;
        lock (_ticketLock) if (!_tickets.Remove(Digest(ticket), out t)) return null;
        if (t.Until <= (now ?? DateTime.UtcNow) || !t.From.Equals(Plain(from)) || Key(t.Account) != Key(name)) return null;
        return Find(t.Account) is { Banned: false } entry && entry.Salt == t.PasswordSalt ? entry : null;
    }
}
