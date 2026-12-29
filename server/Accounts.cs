using System.Globalization;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Data.Sqlite;

namespace CloudriseReborn;

/// <summary>
/// Accounts with passwords, and the tickets that let the game in. The game itself never sees the password: the start program sends it to
/// <see cref="LoginServer"/> and gets a ticket, which works once, for a short time and only from the same address.
/// </summary>
sealed class Accounts(string dataDir)
{
    /// <summary>The account of whoever plays on the PC of the server without a password. It belongs to the owner, even before it has characters.</summary>
    public const string OwnerName = "local";
    public const string OldFileName = "accounts.json"; // from before there was a database
    const int Rounds = 600_000, SaltSize = 16, HashSize = 32;
    const int MostTickets = 5000, TicketsEach = 5;
    public static readonly TimeSpan TicketTime = TimeSpan.FromMinutes(3); // the game needs a while to start

    /// <summary>Rounds is kept with the hash, so that it can be raised later.</summary>
    public sealed record Entry(string Name, string Salt, string Hash, int Rounds, bool Admin, DateTime Created, bool Banned = false);
    public sealed record Summary(string Name, bool Admin, DateTime Created, bool Banned = false);
    public enum AdminChange { Changed, Unchanged, NotFound, LastAdmin, NotAuthorized, Banned }
    public enum BanChange { Changed, Unchanged, NotFound, IsAdmin }
    sealed record Ticket(string Account, string PasswordSalt, IPAddress From, DateTime Until);

    readonly Lock _ticketLock = new();
    readonly Dictionary<string, Ticket> _tickets = []; // by the hash of the ticket
    readonly string _dir = Path.GetFullPath(dataDir);

    /// <summary>Small and upper case count as the same name (NOCASE in the table), the way it was first written stays.</summary>
    static string Key(string name) => name.ToLowerInvariant();
    public static bool IsName(string name) => name.Length is >= 2 and <= 32 && name.All(ch => char.IsAsciiLetterOrDigit(ch) || ch is '_' or '-');
    public static bool IsPassword(string password) => password.Length is >= 8 and <= 128;

    bool _ready; // the file has been looked at and the old accounts are in it

    /// <summary>Null if there is nothing yet and nothing shall be made. The owner can use the command line while the server runs, so nothing is kept in memory.</summary>
    SqliteConnection? Connect(bool create)
    {
        if (_ready) return Database.Open(Path.Combine(_dir, Database.FileName), false);
        var old = Path.Combine(_dir, OldFileName);
        bool hasOld = File.Exists(old) || File.Exists(old + ".bak");
        if (!create && !hasOld && !Database.Exists(_dir)) return null;
        var c = Database.Ready(_dir);
        try
        {
            if (hasOld) using (var t = c.BeginTransaction())
            {
                if (Database.Number(c, "SELECT count(*) FROM imported_files WHERE name = @0", OldFileName) == 0)
                {
                    var all = SafeFile.Read(old, raw => JsonSerializer.Deserialize<Dictionary<string, Entry>>(raw) ?? throw new InvalidDataException()) ?? [];
                    foreach (var e in all.Values) if (Get(c, e.Name) is null) Put(c, e);
                    Database.Do(c, "INSERT INTO imported_files (name, imported_at) VALUES (@0, @1)", OldFileName, Database.Now);
                    Program.Log($"{OldFileName}: {all.Count} accounts moved to the database, the file stays as a backup");
                }
                t.Commit();
            }
            _ready = true;
            return c;
        }
        catch { c.Dispose(); throw; }
    }

    /// <summary>Another program can hold the file. Then this waits for a few seconds and gives up like for a file that is in use.</summary>
    T Use<T>(T nothing, Func<SqliteConnection, T> what, bool create = false)
    {
        try
        {
            using var c = Connect(create);
            return c is null ? nothing : what(c);
        }
        catch (SqliteException e) { throw new IOException(e.SqliteErrorCode is 5 or 6 ? "The database is busy. Is it open in another program with unsaved changes?" : "Database: " + e.Message, e); }
    }

    /// <summary>What is read stays true until it is written: nobody else can write in between.</summary>
    T Change<T>(T nothing, Func<SqliteConnection, T> what, bool create = false) => Use(nothing, c =>
    {
        using var t = c.BeginTransaction();
        var result = what(c);
        t.Commit();
        return result;
    }, create);

    const string Columns = "name, password_salt, password_hash, password_rounds, role, created_at, banned";
    static Entry From(object?[] r) => new((string)r[0]!, (string)r[1]!, (string)r[2]!, (int)(long)r[3]!, r[4] is "admin",
        DateTime.TryParse(r[5] as string, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out var t) ? t : default, r[6] is 1L);
    static Entry? Get(SqliteConnection c, string name) => Database.Rows(c, $"SELECT {Columns} FROM accounts WHERE name = @0", name).Select(From).FirstOrDefault();
    static void Put(SqliteConnection c, Entry e) => Database.Do(c, $"INSERT INTO accounts ({Columns}) VALUES (@0, @1, @2, @3, @4, @5, @6) ON CONFLICT (name) DO UPDATE SET "
        + string.Join(", ", Columns.Split(", ").Skip(1).Select(x => $"{x} = excluded.{x}")),
        e.Name, e.Salt, e.Hash, (long)e.Rounds, e.Admin ? "admin" : "player", e.Created.ToUniversalTime().ToString("o", CultureInfo.InvariantCulture), e.Banned ? 1L : 0L);

    public Entry? Find(string name) => Use(null, c => Get(c, name));

    public Summary[] List() => Use([], c => Database.Rows(c, $"SELECT {Columns} FROM accounts").Select(From).OrderBy(e => e.Name, StringComparer.OrdinalIgnoreCase)
        .Select(e => new Summary(e.Name, e.Admin, e.Created, e.Banned)).ToArray());

    public AdminChange SetAdmin(string name, bool admin, string? by = null) => Change(AdminChange.NotFound, c =>
    {
        if (by is not null && Get(c, by) is not { Admin: true, Banned: false }) return AdminChange.NotAuthorized;
        if (Get(c, name) is not { } entry) return AdminChange.NotFound;
        if (by is not null && admin && entry.Banned) return AdminChange.Banned;
        if (entry.Admin == admin) return AdminChange.Unchanged;
        if (!admin && (by is null || !entry.Banned)
            && Database.Number(c, "SELECT count(*) FROM accounts WHERE role = 'admin' AND (@0 IS NULL OR banned = 0)", by) == 1)
            return AdminChange.LastAdmin;
        Put(c, entry with { Admin = admin });
        return AdminChange.Changed;
    });

    /// <summary>A banned account cannot log in any more. An administrator has to lose that role first.</summary>
    public BanChange SetBanned(string name, bool banned) => Change(BanChange.NotFound, c =>
    {
        if (Get(c, name) is not { } entry) return BanChange.NotFound;
        if (entry.Banned == banned) return BanChange.Unchanged;
        if (banned && entry.Admin) return BanChange.IsAdmin;
        Put(c, entry with { Banned = banned });
        return BanChange.Changed;
    });

    /// <summary>For the owner of the server: creates the account or gives it a new password. An account once made administrator stays one.</summary>
    public void SetPassword(string name, string password, bool admin)
    {
        if (!IsName(name) || !IsPassword(password)) throw new ArgumentException("Account name or password is not allowed");
        var (salt, hash) = Create(password);
        Change(false, c =>
        {
            var old = Get(c, name);
            Put(c, new(old?.Name ?? name, salt, hash, Rounds, admin || old is { Admin: true }, old?.Created ?? DateTime.UtcNow, !admin && old is { Banned: true }));
            return true;
        }, create: true);
    }

    /// <summary>The owner can assign old characters to a new administrator without overwriting an existing account.</summary>
    public bool CreateAdmin(string name, string password)
    {
        if (!IsName(name) || !IsPassword(password)) throw new ArgumentException("Account name or password is not allowed");
        return AddAccount(name, password, true);
    }

    /// <summary>A player makes an account. False if the name is taken, also by characters from the time without passwords: only the owner gives those away.</summary>
    public bool Register(string name, string password, Func<string, bool> hasCharacters)
    {
        if (!IsName(name) || !IsPassword(password) || Key(name) == OwnerName) return false;
        return AddAccount(name, password, false, hasCharacters);
    }

    bool AddAccount(string name, string password, bool admin, Func<string, bool>? hasCharacters = null)
    {
        var (salt, hash) = Create(password);
        return Change(false, c =>
        {
            if (hasCharacters?.Invoke(name) == true || Get(c, name) is not null) return false;
            Put(c, new(name, salt, hash, Rounds, admin, DateTime.UtcNow));
            return true;
        }, create: true);
    }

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
