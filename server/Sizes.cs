using System.Text.Json;

namespace CloudriseReborn;

/// <summary>A number for each kind of NPC that somebody has set by hand, in the window of the game master. It counts from then on, also after the next start: a file in the data folder keeps it.</summary>
sealed class OwnNumbers(string fileName, double least, double most, Dictionary<int, double> known)
{
    static readonly JsonSerializerOptions Lines = new() { WriteIndented = true };
    readonly Lock _gate = new();
    string? _file;
    Dictionary<int, double> _own = [];

    public double? Of(int tid) => _own.TryGetValue(tid, out double own) ? own : known.TryGetValue(tid, out double said) ? said : null;

    public void Open(string dataDir)
    {
        lock (_gate)
        {
            (_file, _own) = (Path.Combine(dataDir, fileName), []);
            if (!File.Exists(_file)) return;
            try
            {
                var read = JsonSerializer.Deserialize<Dictionary<int, double>>(File.ReadAllBytes(_file)) ?? [];
                _own = read.Where(s => Fits(s.Value)).ToDictionary(s => s.Key, s => s.Value);
            }
            catch (Exception e) when (e is JsonException or IOException or UnauthorizedAccessException) { Program.Log($"{fileName} is not used: {e.Message}"); }
        }
    }

    public bool Fits(double number) => number >= least && number <= most;

    public void Set(int tid, double number)
    {
        if (!Fits(number)) return;
        lock (_gate)
        {
            _own = new(_own) { [tid] = number };
            if (_file is null) return;
            try { SafeFile.Write(_file, JsonSerializer.SerializeToUtf8Bytes(new SortedDictionary<int, double>(_own), Lines)); }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Program.Log($"{fileName} is not saved: {e.Message}"); }
        }
    }
}

/// <summary>
/// How large an NPC is drawn. The original server told the client (prop_sys_avatar_scale), the client's own tables do not say it: prop_base_scale_range is known by name only. So whoever
/// remembers the original sets it by eye, in the window of the game master, and data/sizes.json keeps it by the number of the NPC.
/// </summary>
static class Sizes
{
    /// <summary>What players of the original have said so far.</summary>
    static readonly OwnNumbers Kept = new("sizes.json", 0.2, 20, new() { [184] = 1.5, [205] = 3, [5665] = 1.5, [6024] = 2, [9007] = 1.5, [9008] = 1.5 }); // Zi Sanqian, Tongpi, Mengdu, Zhi Fengbiao, Huang Chenshui and Gui Langjun, too small when they are as large as their models

    public static double? Of(int tid) => Kept.Of(tid);
    public static void Open(string dataDir) => Kept.Open(dataDir);
    public static bool Fits(double size) => Kept.Fits(size);
    /// <summary>From now on, and after the next start as well.</summary>
    public static void Set(int tid, double size) => Kept.Set(tid, size);
}

/// <summary>How many times its usual health a boss has. Most of the original's numbers are not known, so whoever remembers a fight sets it, and data/bosshealth.json keeps it by the number of the boss.</summary>
static class BossHealth
{
    static readonly OwnNumbers Kept = new("bosshealth.json", 0.05, 100, []);

    public static double Of(int tid) => Kept.Of(tid) ?? 1;
    public static void Open(string dataDir) => Kept.Open(dataDir);
    public static bool Fits(double times) => Kept.Fits(times);
    public static void Set(int tid, double times) => Kept.Set(tid, times);
}
