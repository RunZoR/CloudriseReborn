using System.Text.Json;
using System.Text.RegularExpressions;

namespace CloudriseReborn;

/// <summary>
/// The spoken lines of the enemies, read from the user's own client: the name of a sound and its words. A file for a boss fight only names the sound,
/// so no text of the game has to be in this project.
/// </summary>
static partial class Voices
{
    static readonly Lazy<Dictionary<string, string>> Lines = new(Load);
    static Dictionary<string, string>? _test;
    static Dictionary<string, string> All => _test ?? Lines.Value;

    public static void Test(Dictionary<string, string>? lines) => _test = lines;

    static Dictionary<string, string> Load()
    {
        try { return Content.Load<Dictionary<string, string>>("voices.json"); }
        catch (Exception e) when (e is IOException or JsonException) { return []; } // then they stay silent
    }

    /// <summary>Words and sound of a line. It may be given by either of them, the words also by their beginning.</summary>
    public static (string Text, string Sound) Of(string line)
    {
        if (line.StartsWith("event:/", StringComparison.Ordinal)) return (All.GetValueOrDefault(line, ""), line);
        var letters = Letters(line);
        if (letters.Length < 8) return (line, "");
        foreach (var (sound, text) in All.OrderBy(l => l.Key, StringComparer.Ordinal))
            if (Letters(text).StartsWith(letters, StringComparison.Ordinal)) return (text, sound);
        return (line, "");
    }

    public static string? Event(string line) => Tag().Match(line) is { Success: true } match ? match.Groups[1].Value : null;

    static string Letters(string text) => new([.. text.Where(char.IsLetterOrDigit).Select(char.ToLowerInvariant)]);

    /// <summary>For !voice: the sounds with this in their name or their words.</summary>
    public static (string Sound, string Text)[] Find(string part) =>
        [.. All.Where(l => l.Key.Contains(part, StringComparison.OrdinalIgnoreCase) || l.Value.Contains(part, StringComparison.OrdinalIgnoreCase)).OrderBy(l => l.Key, StringComparer.Ordinal).Select(l => (l.Key, l.Value))];

    /// <summary>Lines of "number, original, translation". Many end with [q_sound event='…'].</summary>
    public static SortedDictionary<string, string> Read(string locale)
    {
        var r = new SortedDictionary<string, string>(StringComparer.Ordinal);
        foreach (var line in locale.Split('\n'))
            if (line.Contains("q_sound", StringComparison.Ordinal) && line.Split('\t') is [_, var origin, var translation, ..]
                && (Tag().Match(origin) is { Success: true } m || (m = Tag().Match(translation)).Success) && m.Groups[1].Value.StartsWith("event:/", StringComparison.Ordinal))
                r.TryAdd(m.Groups[1].Value, Marks().Replace(translation, "").Trim());
        return r;
    }

    [GeneratedRegex("""\[q_sound[^\]]*event=\\?["']+([^"'\\\]]+)""")] private static partial Regex Tag();
    [GeneratedRegex("""\[(q_sound|q_guid|duration)[^\]]*\]""")] private static partial Regex Marks();
}
