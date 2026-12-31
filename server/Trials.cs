namespace CloudriseReborn;

/// <summary>
/// A guided test for whoever has the game at hand: it prepares one thing after the other, says what to do and asks one question. The list is docs/GUIDED-TEST.txt,
/// or data/tests.txt if somebody wants another one. The answers stand in data/test-results.txt, and server.log says when a test begins, so that everything up to the answer belongs to it.
/// </summary>
static class Trials
{
    public sealed record Trial(string Title, string[] Commands, string[] Words, string Question, bool Together);
    public sealed record Result(string Answer, string Note, DateTime At);

    const string OwnList = "tests.txt", Usual = "GUIDED-TEST.txt", ResultFile = "test-results.txt", OtherFile = "test-results.log";
    static readonly Lock Gate = new();
    static string _dir = "";

    public static void Open(string dataDir) => _dir = Path.GetFullPath(dataDir);

    /// <summary>
    /// "# title" begins a test, "!…" is a command the server gives for the player, "? …" the question, "+" means that two players are needed, "//" is a remark, everything else is said.
    /// </summary>
    public static Trial[] Read(string text)
    {
        var all = new List<Trial>();
        foreach (var line in text.Split('\n').Select(l => l.Trim()).Where(l => l.Length > 0 && !l.StartsWith("//", StringComparison.Ordinal)))
        {
            if (line[0] == '#') { all.Add(new(line[1..].Trim().Replace('|', '/'), [], [], "", false)); continue; }
            if (all.Count == 0) continue;
            var t = all[^1];
            all[^1] = line[0] switch
            {
                '!' => IsOwn(line) ? t : t with { Commands = [.. t.Commands, line] },
                '?' => t with { Question = line[1..].Trim() },
                '+' => t with { Together = true },
                _ => t with { Words = [.. t.Words, line] },
            };
        }
        return [.. all.Where(t => t.Title != "" && t.Question != "").DistinctBy(t => t.Title)];
    }

    /// <summary>The words of the test itself, which must not start another one.</summary>
    public static bool IsOwn(string line) => line.TrimStart('!').Split(' ')[0].ToLowerInvariant() is "test" or "yes" or "ja" or "no" or "nein" or "skip" or "weiter";

    static string? List() => _dir == "" ? null : new[] { Path.Combine(_dir, OwnList), Path.Combine(Path.GetDirectoryName(_dir) ?? "", "docs", Usual) }.FirstOrDefault(File.Exists);

    public static Trial[] All()
    {
        try { return List() is { } list ? Read(File.ReadAllText(list)) : []; }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return []; }
    }

    /// <summary>What still has to be tried: nobody has answered it, or it did not work and the list has been changed since, as every new version does.</summary>
    public static Func<Trial, bool> IsOpen(Dictionary<string, Result> results)
    {
        var changed = List() is { } list ? File.GetLastWriteTime(list) : DateTime.MinValue;
        return t => !results.TryGetValue(t.Title, out var r) || r.Answer != "yes" && r.At.AddSeconds(1) < changed;
    }

    /// <summary>The last answer to each test.</summary>
    public static Dictionary<string, Result> Results()
    {
        var r = new Dictionary<string, Result>();
        lock (Gate)
            foreach (var file in new[] { ResultFile, OtherFile })
                try
                {
                    if (_dir != "" && File.Exists(Path.Combine(_dir, file)))
                        foreach (var line in File.ReadLines(Path.Combine(_dir, file)))
                            if (line.Split(" | ") is [var at, var answer, var title, .. var rest]
                                && (DateTime.TryParse(at, System.Globalization.CultureInfo.InvariantCulture, out var time) ? time : DateTime.MinValue) is var when && !(r.TryGetValue(title, out var known) && known.At > when))
                                r[title] = new(answer, string.Join(" | ", rest), when);
                }
                catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        return r;
    }

    public static void Note(string title, string answer, string note)
    {
        string line = $"{DateTime.Now:yyyy-MM-dd HH:mm:ss} | {answer} | {title} | {string.Concat(note.Where(c => !char.IsControl(c)))}{Environment.NewLine}";
        lock (Gate)
            try { File.AppendAllText(Path.Combine(_dir, ResultFile), line); }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                // Some programs against blackmail let nobody unknown write to text files on the desktop. They leave logs alone.
                try { File.AppendAllText(Path.Combine(_dir, OtherFile), line); Program.Log($"The answer to a test is in data/{OtherFile}: {e.Message}"); }
                catch (Exception x) when (x is IOException or UnauthorizedAccessException) { Program.Log("The answer to a test cannot be saved: " + x.Message); }
            }
    }
}
