namespace CloudriseReborn;

/// <summary>
/// Files that must survive a crash or a power cut. The new content is written next to the old one and then takes its place, so there is always
/// one complete file. The one before stays as ".bak" and is used if the file itself cannot be read.
/// </summary>
static class SafeFile
{
    /// <summary>Unix only knows "locked" or "not locked", so there a second file keeps the other server out.</summary>
    sealed class Guarded(FileStream guard, string path) : FileStream(path, FileMode.Create, FileAccess.Write, FileShare.Read, 4096, FileOptions.DeleteOnClose)
    {
        protected override void Dispose(bool disposing) { base.Dispose(disposing); if (disposing) guard.Dispose(); }
    }

    /// <summary>Only one server per data directory. Windows removes the status on close, even after a crash.</summary>
    public static FileStream Session(string path)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        if (!OperatingSystem.IsWindows()) return new Guarded(new FileStream(path + ".lock", FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None), path);
        return new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.Read, 4096, FileOptions.DeleteOnClose);
    }

    public static void Write(string path, byte[] content)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var fresh = path + ".neu";
        using (var f = new FileStream(fresh, FileMode.Create, FileAccess.Write, FileShare.None))
        {
            f.Write(content);
            f.Flush(true); // really on the disk before it replaces the old one
        }
        for (int attempt = 1; ; attempt++)
            try
            {
                if (File.Exists(path)) File.Replace(fresh, path, path + ".bak"); else File.Move(fresh, path);
                return;
            }
            catch (Exception e) when (attempt < 5 && (e is IOException or UnauthorizedAccessException)) { Thread.Sleep(20 * attempt); } // a virus scanner looks at it
    }

    /// <summary>Null if there is neither the file nor a backup. Throws <see cref="InvalidDataException"/> if both are damaged, and then changes nothing.</summary>
    public static T? Read<T>(string path, Func<byte[], T> parse) where T : class
    {
        var backup = path + ".bak";
        if (File.Exists(path))
        {
            if (Try(path, parse) is { } whole) return whole;
            if (!File.Exists(backup) || Try(backup, parse) is not { } older) throw new InvalidDataException($"{Path.GetFileName(path)} ist beschädigt und es gibt keine lesbare Sicherung");
            Program.Log($"ACHTUNG: {Path.GetFileName(path)} ist beschädigt, die Sicherung davor wird benutzt");
            File.Move(path, $"{path}.defekt-{DateTime.Now:yyyyMMdd-HHmmss-fff}");
            File.Copy(backup, path);
            return older;
        }
        if (!File.Exists(backup)) return null;
        if (Try(backup, parse) is not { } last) throw new InvalidDataException($"{Path.GetFileName(backup)} ist beschädigt");
        Program.Log($"ACHTUNG: {Path.GetFileName(path)} fehlt, die Sicherung davor wird benutzt");
        File.Copy(backup, path);
        return last;
    }

    static T? Try<T>(string path, Func<byte[], T> parse) where T : class
    {
        var raw = File.ReadAllBytes(path); // an unreadable disk is not a damaged file: that error goes up
        try { return parse(raw); }
        catch (Exception e) when (e is InvalidDataException or InvalidCastException or IndexOutOfRangeException or ArgumentException or NullReferenceException or System.Text.Json.JsonException) { return null; }
    }

    const string Stamp = "yyyy-MM-dd_HH-mm-ss";

    /// <summary>Copies characters and accounts to data/backup when the server starts. The newest ten copies stay.</summary>
    public static void BackUp(string data)
    {
        bool database = File.Exists(Path.Combine(data, Database.FileName)); // the files from before are in it
        string[] files = Directory.Exists(data) ? database ? [] : [.. Directory.GetFiles(data, "actors_*.bin"), .. Directory.GetFiles(data, Accounts.OldFileName)] : [];
        if (files.Length == 0 && !database) return;
        var all = Path.Combine(data, "backup");
        var here = Path.Combine(all, DateTime.Now.ToString(Stamp));
        Directory.CreateDirectory(here);
        foreach (var f in files) File.Copy(f, Path.Combine(here, Path.GetFileName(f)), true);
        if (database) Database.Copy(data, Path.Combine(here, Database.FileName));
        var old = Directory.GetDirectories(all).Where(d => DateTime.TryParseExact(Path.GetFileName(d), Stamp, null, default, out _)).OrderDescending().Skip(10);
        foreach (var d in old) Directory.Delete(d, true);
    }
}
