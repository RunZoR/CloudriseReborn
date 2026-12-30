using System.Text.Json.Nodes;

namespace CloudriseReborn;

/// <summary>
/// Rows of the client's tables for whoever develops this server and has no tools at hand: what data/questions.txt asks for on the next start is in data/content/answers.json then.
/// One question per line: the name of a table and the keys of the rows, nothing behind it for a small table as a whole, or * for the names of all tables.
/// "npcs ~TEXT" looks for the rows of a table that have this text anywhere, "npcs *" gives a table as a whole however large it is.
/// "files TEXT" lists the names of the files in the client's archive with this text, "text TEXT" what is in them, "lines 2-20 WORD TEXT" only the lines with a word and those around them.
/// "bytes FROM COUNT TEXT" gives some bytes of a file nobody has a description for. "ground MAP X Y FAR" gives all that the height map holds there. See docs/TOOLS.md.
/// </summary>
static partial class Content
{
    const string QuestionFile = "questions.txt", AnswerFile = "answers.json", LiveFile = "answers-live.json";
    const int MostAnswered = 40_000_000; // characters
    const int MostWhole = 3000; // of a table that is asked for as a whole
    const int MostFound = 200; // of the rows with a text
    const int MostFiles = 200, MostText = 300_000; // files with their content, and how long each may be
    const int MostLines = 3000, MostAround = 200, MostGround = 4000; // lines of one file, lines around a hit, and how far the ground is told
    const int MostBytes = 2048; // enough to find out how a file is built

    /// <summary>
    /// While the server runs the questions may change as well, and nobody has to wait for the next start: the answers are in data/content/answers-live.json a little later. Reading
    /// the tables takes a while, but the game goes on meanwhile.
    /// </summary>
    public static async Task WatchQuestions(string client, string dataDir, CancellationToken stop)
    {
        string asked = Path.Combine(dataDir, QuestionFile);
        DateTime Changed() { try { return File.GetLastWriteTimeUtc(asked); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return default; } }
        var seen = Changed();
        try
        {
            while (true)
            {
                await Task.Delay(10_000, stop);
                if (Changed() is var now && now == seen) continue;
                Answer(client, dataDir, LiveFile);
                seen = Changed();
            }
        }
        catch (OperationCanceledException) { }
    }

    public static void Answer(string client, string dataDir, string answers = AnswerFile)
    {
        string asked = Path.Combine(dataDir, QuestionFile);
        if (!File.Exists(asked)) return;
        try
        {
            var lines = File.ReadAllLines(asked).Select(l => l.Trim()).Where(l => l.Length > 0 && !l.StartsWith('#')).Distinct().Take(500).ToArray();
            if (lines.Length == 0) return; // all are answered, and the answers should stay
            string found = "";
            Exception? error = null;
            // The tables are nested deeply, so this needs more stack than the main thread has.
            var t = new Thread(() => { try { using var archive = new ClientArchive(client); found = Answers(new(archive.Read("data/caches/all_tables.new_cache")), lines, archive.Files, f => archive.Has(f) ? archive.Read(f) : null); } catch (Exception e) { error = e; } }, 256 << 20);
            if (answers == LiveFile) t.Priority = ThreadPriority.BelowNormal;
            t.Start();
            t.Join();
            if (error is not null) throw new InvalidDataException(error.Message, error);
            Directory.CreateDirectory(Path.Combine(dataDir, "content"));
            File.WriteAllText(Path.Combine(dataDir, "content", answers), found);
            Program.Log($"{lines.Length} questions to the tables of the game are answered in data/content/{answers}");
            // Deleting or moving a file can be forbidden in this folder, writing it is not.
            File.WriteAllLines(asked, Answered(File.ReadAllLines(asked)));
        }
        catch (Exception e) when (e is InvalidDataException or IOException or UnauthorizedAccessException) { Program.Log("The questions to the tables of the game are not answered: " + e.Message); }
    }

    /// <summary>The file of the questions afterwards: what has been answered becomes a remark, so it is not asked again.</summary>
    public static string[] Answered(string[] lines) => [.. lines.Select(l => l.TrimStart().StartsWith('#') || l.Trim() == "" ? l : "# answered: " + l)];

    /// <summary>For each line the rows it asks for, or why there are none.</summary>
    public static string Answers(ClientTables tables, string[] lines, IEnumerable<string>? files = null, Func<string, byte[]?>? read = null)
    {
        var all = new JsonObject();
        var asked = lines.Select(l => (Line: l, Words: l.Split([' ', ',', '\t'], StringSplitOptions.RemoveEmptyEntries))).Where(a => a.Words.Length > 0).ToArray();
        var rows = tables.Rows([.. asked.Select(a => a.Words[0]).Distinct()]);
        // The small tables all at once: each reading goes through everything there is.
        string[] small = [.. asked.Where(a => a.Words.Length == 1 && a.Words[0] != "*" && rows[a.Words[0]].Keys.Count <= MostWhole).Select(a => a.Words[0]).Distinct()];
        Dictionary<string, Dictionary<object, object?>> loaded = [];
        try { if (small.Length > 0) loaded = tables.Load(small.ToDictionary(n => n, _ => 9), small); }
        catch (Exception e) when (IsUnreadable(e)) { } // then one after the other, and only the bad one has no answer
        int size = 0;
        foreach (var (line, words) in asked)
        {
            var (keys, row) = rows[words[0]];
            JsonNode? answer;
            try
            {
                if (size > MostAnswered) answer = "too much for one file";
                else if (words[0] == "files" && words.Length > 1)
                {
                    var names = (files ?? []).Where(f => words[1..].All(w => f.Contains(w, StringComparison.OrdinalIgnoreCase))).Order(StringComparer.Ordinal).ToArray();
                    answer = new JsonObject { ["all"] = names.Length, ["first"] = new JsonArray([.. names.Take(MostWhole).Select(n => (JsonNode?)n)]) };
                }
                else if (words[0] == "text" && words.Length > 1)
                {
                    var some = new JsonObject();
                    foreach (var name in (files ?? []).Where(f => words[1..].All(w => f.Contains(w, StringComparison.OrdinalIgnoreCase))).Order(StringComparer.Ordinal).Take(MostFiles))
                        some[name] = read?.Invoke(name) is not { } whole ? "missing" : whole.Length > MostText ? $"{whole.Length} bytes" : System.Text.Encoding.UTF8.GetString(whole);
                    answer = some;
                }
                else if (words[0] == "lines" && words.Length > 3)
                {
                    var some = new JsonObject();
                    int[] around = [.. words[1].Split('-').Select(n => int.TryParse(n, out int some) ? Math.Clamp(some, 0, MostAround) : 0)];
                    foreach (var name in (files ?? []).Where(f => words[3..].All(w => f.Contains(w, StringComparison.OrdinalIgnoreCase))).Order(StringComparer.Ordinal).Take(MostFiles))
                        some[name] = read?.Invoke(name) is { } whole ? LinesWith(System.Text.Encoding.UTF8.GetString(whole), words[2], around[0], around[^1]) : "missing";
                    answer = some;
                }
                else if (words[0] == "bytes" && words.Length > 3)
                {
                    int from = int.TryParse(words[1], out int first) ? Math.Max(0, first) : 0, count = int.TryParse(words[2], out int many) ? Math.Clamp(many, 0, MostBytes) : 0;
                    var some = new JsonObject();
                    foreach (var name in (files ?? []).Where(f => words[3..].All(w => f.Contains(w, StringComparison.OrdinalIgnoreCase))).Order(StringComparer.Ordinal).Take(5))
                        some[name] = read?.Invoke(name) is { } whole ? $"{whole.Length} bytes: {Convert.ToHexString(whole.AsSpan(Math.Min(from, whole.Length), Math.Min(count, Math.Max(0, whole.Length - from))))}" : "missing";
                    answer = some;
                }
                else if (words[0] == "ground" && words.Length > 4)
                {
                    double[] at = [.. words[1..5].Select(w => double.TryParse(w, System.Globalization.CultureInfo.InvariantCulture, out double n) ? n : 0)];
                    answer = GroundAround($"asset/hmaps/{Str(tables.Rows("scene")["scene"].Row((long)at[0]), "map")}/", at[1], at[2], Math.Clamp(at[3], 0, MostGround), read);
                }
                else if (words is [_, "*"]) answer = tables.Load(new() { [words[0]] = 9 }, words[0]).TryGetValue(words[0], out var full) ? Node(full) : "no such table";
                else if (words[0] == "*") answer = new JsonObject(tables.Sizes().Select(p => KeyValuePair.Create(p.Key, (JsonNode?)p.Value)));
                else if (words.Length > 1 && words[1].StartsWith('~') && words[1].Length > 1)
                {
                    // All of it, because the keys of some tables are names
                    var found = tables.Load(new() { [words[0]] = 9 }, words[0]).GetValueOrDefault(words[0], []).Where(r => HasText(r.Key, words[1][1..]) || HasText(r.Value, words[1][1..])).ToArray();
                    answer = new JsonObject { ["all"] = found.Length, ["first"] = new JsonObject(found.Take(MostFound).Select(r => KeyValuePair.Create(r.Key.ToString() ?? "", Node(r.Value)))) };
                }
                else if (words.Length > 1)
                {
                    var some = new JsonObject();
                    foreach (var word in words[1..].Distinct()) some[word] = long.TryParse(word, out long id) ? Node(row(id)) : "only numbers";
                    answer = keys.Count == 0 ? "no such table, or its keys are no numbers" : some;
                }
                else if (keys.Count > MostWhole) answer = $"{keys.Count} rows, ask for single ones";
                else answer = (loaded.Count > 0 ? loaded : tables.Load(new() { [words[0]] = 9 }, words[0])).TryGetValue(words[0], out var whole) ? Node(whole) : "no such table";
            }
            catch (Exception e) when (IsUnreadable(e)) { answer = e.Message; }
            size += answer?.ToJsonString().Length ?? 0;
            all[line] = answer;
        }
        return all.ToJsonString(Json);
    }

    /// <summary>The lines of a file with a word, each with its number, and some before and after it.</summary>
    internal static JsonNode LinesWith(string text, string word, int before, int after)
    {
        var all = text.Split('\n');
        var told = new SortedSet<int>();
        int hits = 0;
        for (int i = 0; i < all.Length; i++)
            if (all[i].Contains(word, StringComparison.OrdinalIgnoreCase) && ++hits > 0 && told.Count < MostLines)
                for (int n = Math.Max(0, i - before); n <= Math.Min(all.Length - 1, i + after); n++) told.Add(n);
        return new JsonObject { ["lines"] = all.Length, ["hits"] = hits, ["some"] = new JsonArray([.. told.Take(MostLines).Select(n => (JsonNode?)$"{n + 1}: {(all[n].Length > 1000 ? all[n][..1000] : all[n].TrimEnd())}")]) };
    }

    /// <summary>The raw cells of the height map around a place, see <see cref="HeightMap.Raw"/>, row by row from the smallest x and y on.</summary>
    static JsonNode GroundAround(string folder, double x, double y, double far, Func<string, byte[]?>? read)
    {
        const int Cell = 25;
        if (read?.Invoke(folder + "info.block") is not { } info) return "no heights for this map";
        var heights = new HeightMap(info, name => read(folder + name));
        double left = Math.Floor((x - far) / Cell) * Cell, low = Math.Floor((y - far) / Cell) * Cell;
        var rows = new JsonArray();
        for (double py = low; py <= y + far; py += Cell)
            rows.Add(new JsonArray([.. Enumerable.Range(0, (int)Math.Floor((x + far - left) / Cell) + 1).Select(i => heights.Raw(left + i * Cell + 1, py + 1) is { } raw ? (JsonNode?)string.Join(' ', raw) : null)]));
        return new JsonObject { ["x"] = left, ["y"] = low, ["cell"] = Cell, ["rows"] = rows };
    }

    /// <summary>Whether a row has this text anywhere.</summary>
    static bool HasText(object? v, string text) => v switch
    {
        null or bool or long or double => false,
        Dictionary<object, object?> t => t.Values.Any(x => HasText(x, text)),
        _ => v.ToString()!.Contains(text, StringComparison.OrdinalIgnoreCase),
    };

    static bool IsUnreadable(Exception e) => e is InvalidDataException or ArgumentException or IndexOutOfRangeException or InvalidCastException;

    static JsonNode? Node(object? v) => v switch
    {
        null => null,
        bool b => b,
        long n => n,
        double d => double.IsFinite(d) ? d : d.ToString(System.Globalization.CultureInfo.InvariantCulture),
        string s => s,
        Dictionary<object, object?> t => new JsonObject(t.Select(p => KeyValuePair.Create(p.Key.ToString() ?? "", Node(p.Value))).DistinctBy(p => p.Key)),
        _ => v.ToString(),
    };
}
