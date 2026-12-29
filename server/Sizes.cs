using System.Text.Json;

namespace CloudriseReborn;

/// <summary>
/// How large an NPC is drawn. The original server told the client (prop_sys_avatar_scale), the client's own tables do not say it: prop_base_scale_range is known by name only. So whoever
/// remembers the original sets it by eye, in the window of the game master, and data/sizes.json keeps it by the number of the NPC.
/// </summary>
static class Sizes
{
    public const double Least = 0.2, Most = 20;
    const string FileName = "sizes.json";
    static readonly JsonSerializerOptions Lines = new() { WriteIndented = true };

    /// <summary>What players of the original have said so far.</summary>
    static readonly Dictionary<int, double> Known = new() { [205] = 2.5, [6024] = 2 }; // Tongpi and Zhi Fengbiao, much too small when they are as large as their models
    static readonly Lock Gate = new();
    static string? _file;
    static Dictionary<int, double> _own = [];

    public static double? Of(int tid) => _own.TryGetValue(tid, out double own) ? own : Known.TryGetValue(tid, out double known) ? known : null;

    public static void Open(string dataDir)
    {
        lock (Gate)
        {
            (_file, _own) = (Path.Combine(dataDir, FileName), []);
            if (!File.Exists(_file)) return;
            try
            {
                var read = JsonSerializer.Deserialize<Dictionary<int, double>>(File.ReadAllBytes(_file)) ?? [];
                _own = read.Where(s => Fits(s.Value)).ToDictionary(s => s.Key, s => s.Value);
            }
            catch (Exception e) when (e is JsonException or IOException or UnauthorizedAccessException) { Program.Log($"{FileName} is not used: {e.Message}"); }
        }
    }

    public static bool Fits(double size) => size is >= Least and <= Most;

    /// <summary>From now on, and after the next start as well.</summary>
    public static void Set(int tid, double size)
    {
        if (!Fits(size)) return;
        lock (Gate)
        {
            _own = new(_own) { [tid] = size };
            if (_file is null) return;
            try { SafeFile.Write(_file, JsonSerializer.SerializeToUtf8Bytes(new SortedDictionary<int, double>(_own), Lines)); }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Program.Log($"{FileName} is not saved: {e.Message}"); }
        }
    }
}
