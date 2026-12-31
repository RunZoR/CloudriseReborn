using System.Collections.Concurrent;
using System.Globalization;
using System.Text.RegularExpressions;
using Microsoft.Data.Sqlite;

namespace CloudriseReborn;

/// <summary>
/// Reports of players about others, and accounts that may not write in the chat for a time. Both stay in the database next to the accounts.
/// The reasons are those of the client's window (addons/Complaint). How long reports stay and how many somebody may send are our own rules.
/// </summary>
sealed partial class Moderation
{
    public const int KeepDays = 90;       // the owner's decision of 2026-12-31
    public const int MostADay = 20;       // reports of one account
    public const int LongestText = 300;
    public static readonly TimeSpan LongestMute = TimeSpan.FromDays(365);

    /// <summary>The words the client sends, and what an administrator reads.</summary>
    public static readonly IReadOnlyDictionary<string, string> Reasons = new Dictionary<string, string>
    {
        ["negative"] = "not taking part", ["afk"] = "idling on purpose", ["advertisement"] = "advertising", ["rude"] = "insults",
        ["waigua"] = "cheating", ["gongzuoshi"] = "suspected gold farming", ["custom"] = "other",
    };

    public enum Filing { Filed, Repeated, TooMany, NotFound, Myself }
    /// <summary>Text comes from the client of whoever reports and proves nothing.</summary>
    public sealed record Report(long Id, string At, string By, string ByAccount, long TargetId, string Target, string TargetAccount, string Reason, string Text, string? ClosedBy);

    readonly string _file;
    readonly ConcurrentDictionary<string, DateTime> _mutes = new(StringComparer.OrdinalIgnoreCase); // by account, in UTC

    /// <summary>The database has to be there already.</summary>
    public Moderation(string dataDir)
    {
        _file = Path.Combine(Path.GetFullPath(dataDir), Database.FileName);
        Tidy(DateTime.UtcNow);
        foreach (var r in Use(c => Database.Rows(c, "SELECT account, until FROM account_mutes")))
            if (Time((string)r[1]!) is { } until) _mutes[(string)r[0]!] = until;
    }

    T Use<T>(Func<SqliteConnection, T> what)
    {
        try
        {
            using var c = Database.Open(_file, false);
            using var t = c.BeginTransaction();
            var result = what(c);
            t.Commit();
            return result;
        }
        catch (SqliteException e) { throw new IOException(e.SqliteErrorCode is 5 or 6 ? "The database is busy" : "Database: " + e.Message, e); }
    }

    static string Text(DateTime t) => t.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);
    static DateTime? Time(string text) =>
        DateTime.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out var t) ? t : null;

    /// <summary>Takes away reports that are too old, closed or not, and mutes that are over.</summary>
    public void Tidy(DateTime now) => Use(c =>
        Database.Do(c, "DELETE FROM player_reports WHERE reported_at < @0", Text(now.AddDays(-KeepDays)))
        + Database.Do(c, "DELETE FROM account_mutes WHERE until <= @0", Text(now)));

    // ---- reports

    public (Filing Result, long Id, string Target) File(long by, string byName, string byAccount, long target, string reason, string text, DateTime? at = null)
    {
        text = Clean(text);
        var now = at ?? DateTime.UtcNow;
        var day = Text(now.AddDays(-1));
        return Use(c =>
        {
            // The name and the account come from here, never from the client
            if (Database.Rows(c, "SELECT name, account FROM characters WHERE id = @0", target).FirstOrDefault() is not [string name, string account]) return (Filing.NotFound, 0L, "");
            if (account.Equals(byAccount, StringComparison.OrdinalIgnoreCase)) return (Filing.Myself, 0L, name);
            if (Database.Number(c, "SELECT count(*) FROM player_reports WHERE reporter_account = @0 AND target_id = @1 AND reason = @2 AND content = @3 AND reported_at > @4", byAccount, target, reason, text, day) > 0)
                return (Filing.Repeated, 0L, name);
            if (Database.Number(c, "SELECT count(*) FROM player_reports WHERE reporter_account = @0 AND reported_at > @1", byAccount, day) >= MostADay) return (Filing.TooMany, 0L, name);
            Database.Do(c, "INSERT INTO player_reports (reported_at, reporter_id, reporter_name, reporter_account, target_id, target_name, target_account, reason, content) VALUES (@0, @1, @2, @3, @4, @5, @6, @7, @8)",
                Text(now), by, byName, byAccount, target, name, account, reason, text);
            return (Filing.Filed, Database.Number(c, "SELECT last_insert_rowid()"), name);
        });
    }

    /// <summary>One line without line breaks, not cut in the middle of a character.</summary>
    static string Clean(string text)
    {
        text = new string([.. text.Select(ch => char.IsControl(ch) ? ' ' : ch)]).Trim();
        if (text.Length <= LongestText) return text;
        return text[..(char.IsHighSurrogate(text[LongestText - 1]) ? LongestText - 1 : LongestText)];
    }

    /// <summary>The newest first. Without the closed ones unless they are asked for.</summary>
    public List<Report> Reports(bool closedToo = false)
    {
        Tidy(DateTime.UtcNow);
        return Use(c => Database.Rows(c, "SELECT id, reported_at, reporter_name, reporter_account, target_id, target_name, target_account, reason, content, closed_by FROM player_reports "
                + (closedToo ? "" : "WHERE closed_by IS NULL ") + "ORDER BY id DESC")
            .ConvertAll(r => new Report((long)r[0]!, (string)r[1]!, (string)r[2]!, (string)r[3]!, (long)r[4]!, (string)r[5]!, (string)r[6]!, (string)r[7]!, (string)r[8]!, r[9] as string)));
    }

    /// <summary>False if there is no open report with this number.</summary>
    public bool Close(long id, string by) => Use(c => Database.Do(c, "UPDATE player_reports SET closed_by = @1, closed_at = @2 WHERE id = @0 AND closed_by IS NULL", id, by, Database.Now)) == 1;

    // ---- mutes

    /// <summary>How long the account may not write any more, null if it may.</summary>
    public TimeSpan? MutedFor(string account, DateTime? now = null) =>
        _mutes.TryGetValue(account, out var until) && until - (now ?? DateTime.UtcNow) is { Ticks: > 0 } left ? left : null;

    /// <summary>A new time replaces the old one.</summary>
    public void Mute(string account, TimeSpan time, string by)
    {
        var now = DateTime.UtcNow;
        var until = now + time;
        Use(c => Database.Do(c, "INSERT INTO account_mutes (account, until, muted_by, muted_at) VALUES (@0, @1, @2, @3) ON CONFLICT (account) DO UPDATE SET until = excluded.until, muted_by = excluded.muted_by, muted_at = excluded.muted_at",
            account, Text(until), by, Text(now)));
        _mutes[account] = until;
    }

    /// <summary>False if the account was not muted.</summary>
    public bool Unmute(string account)
    {
        bool was = MutedFor(account) is not null;
        Use(c => Database.Do(c, "DELETE FROM account_mutes WHERE account = @0", account));
        _mutes.TryRemove(account, out _);
        return was;
    }

    public (string Account, TimeSpan Left)[] Muted() =>
        [.. _mutes.Keys.Select(a => (a, MutedFor(a))).Where(m => m.Item2 is not null).Select(m => (m.a, m.Item2!.Value)).OrderBy(m => m.a, StringComparer.OrdinalIgnoreCase)];

    [GeneratedRegex("^([0-9]{1,6})([mhd]?)$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Duration();

    /// <summary>30 or 30m, 2h, 7d. Null for anything else, for nothing and for more than a year.</summary>
    public static TimeSpan? Span(string text)
    {
        if (Duration().Match(text) is not { Success: true } m) return null;
        int n = int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture);
        var time = m.Groups[2].Value.ToLowerInvariant() switch { "h" => TimeSpan.FromHours(n), "d" => TimeSpan.FromDays(n), _ => TimeSpan.FromMinutes(n) };
        return time > TimeSpan.Zero && time <= LongestMute ? time : null;
    }

    /// <summary>For people, rounded up to the minute: "2 d 3 h", "1 h 5 min", "1 min".</summary>
    public static string Words(TimeSpan time)
    {
        long minutes = Math.Max(1, (long)Math.Ceiling(time.TotalMinutes)), days = minutes / 1440, hours = minutes / 60 % 24;
        minutes %= 60;
        string[] parts = [.. new[] { (days, "d"), (hours, "h"), (minutes, "min") }.Where(p => p.Item1 > 0).Take(2).Select(p => $"{p.Item1} {p.Item2}")];
        return string.Join(' ', parts);
    }
}
