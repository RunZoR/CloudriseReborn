using System.Text.Json;

namespace CloudriseReborn;

/// <summary>
/// The portals between the parts of a dungeon, where somebody who remembers the original has put them (!portal, and buttons of the game master). The client has their shapes but not their
/// places, so the others open beside the fallen boss. data/portals.json keeps them by dungeon and by the number of the bosses, beginning with 0.
/// </summary>
static class OwnPortals
{
    /// <summary>Opens: where the portal stands after these bosses. Begins: where one arrives on the way to them. Each is x, y, z and a direction, null as usual.</summary>
    public sealed record Pair(float[]? Opens = null, float[]? Begins = null);

    static readonly JsonSerializerOptions Lines = new() { WriteIndented = true, PropertyNamingPolicy = JsonNamingPolicy.CamelCase, PropertyNameCaseInsensitive = true, DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull };
    static readonly Lock Gate = new();
    static string? _file;
    static Dictionary<int, Dictionary<int, Pair>> _own = [];

    public static Pair? Of(int map, int stop) => _own.GetValueOrDefault(map)?.GetValueOrDefault(stop);

    public static void Open(string dataDir)
    {
        lock (Gate)
        {
            (_file, _own) = (Path.Combine(dataDir, "portals.json"), []);
            if (!File.Exists(_file)) return;
            static float[]? Fine(float[]? at) => at is { Length: 4 } && at.All(float.IsFinite) ? at : null;
            try
            {
                var read = JsonSerializer.Deserialize<Dictionary<int, Dictionary<int, Pair>>>(File.ReadAllBytes(_file), Lines) ?? [];
                _own = read.ToDictionary(m => m.Key, m => m.Value.Where(s => s.Value is not null).ToDictionary(s => s.Key, s => new Pair(Fine(s.Value.Opens), Fine(s.Value.Begins))));
            }
            catch (Exception e) when (e is JsonException or IOException or UnauthorizedAccessException) { Program.Log($"portals.json is not used: {e.Message}"); }
        }
    }

    /// <summary>From now on, and after the next start as well. Null takes it away again.</summary>
    public static void Set(int map, int stop, Pair? pair)
    {
        lock (Gate)
        {
            var stops = new Dictionary<int, Pair>(_own.GetValueOrDefault(map, []));
            if (pair is null or { Opens: null, Begins: null }) stops.Remove(stop); else stops[stop] = pair;
            _own = new(_own) { [map] = stops };
            if (_file is null) return;
            try { SafeFile.Write(_file, JsonSerializer.SerializeToUtf8Bytes(_own.Where(m => m.Value.Count > 0).OrderBy(m => m.Key).ToDictionary(m => m.Key, m => m.Value.OrderBy(s => s.Key).ToDictionary()), Lines)); }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Program.Log($"portals.json is not saved: {e.Message}"); }
        }
    }
}
