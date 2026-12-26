using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace CloudriseReborn;

/// <summary>
/// What the owner sets on the settings area of the shop management, in data/shop-settings.json. An entry that is there wins over
/// "shop" in server.json, which may have comments of the owner and is therefore never rewritten. A running server reads the file again.
/// </summary>
sealed record ShopSettings
{
    public const string FileName = "shop-settings.json";

    public bool? Enabled { get; init; }
    public int? StartCoins { get; init; }
    public int? QuestCoins { get; init; }
    public int? EnemyCoins { get; init; }
    public bool? TopOff { get; init; }      // the advertising areas of the first page
    public bool? BottomOff { get; init; }

    /// <summary>Off unless the owner switched it on: the pictures are not yet seen to work in the game.</summary>
    public bool Off(int place) => (place == 1 ? TopOff : BottomOff) ?? true;

    public Config.Mall Over(Config.Mall file) => new()
    {
        Enabled = Enabled ?? file.Enabled, StartCoins = StartCoins ?? file.StartCoins,
        QuestCoins = QuestCoins ?? file.QuestCoins, EnemyCoins = EnemyCoins ?? file.EnemyCoins,
    };

    static readonly JsonSerializerOptions Rules = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase, UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow, WriteIndented = true, DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull };

    public static ShopSettings Parse(string text)
    {
        ShopSettings s;
        try { s = JsonSerializer.Deserialize<ShopSettings>(text.TrimStart('\uFEFF'), Rules) ?? throw new JsonException("empty"); }
        catch (JsonException e) { throw new InvalidDataException($"{FileName} cannot be read: {e.Message}"); }
        return new[] { s.StartCoins, s.QuestCoins, s.EnemyCoins }.All(n => n is null or >= 0 and <= 1_000_000) ? s
            : throw new InvalidDataException($"{FileName}: the coins must be between 0 and 1000000");
    }

    public byte[] Write() => Encoding.UTF8.GetBytes(JsonSerializer.Serialize(this, Rules));

    /// <summary>The file as it is now. Without it everything comes from server.json, a file with a mistake changes nothing.</summary>
    public sealed class Live(string dataDir)
    {
        readonly string _file = Path.Combine(dataDir, FileName);
        readonly Lock _gate = new();
        ShopSettings _now = new();
        (DateTime, long) _stamp;

        public ShopSettings Now
        {
            get
            {
                lock (_gate)
                {
                    var stamp = new FileInfo(_file) is { Exists: true } f ? (f.LastWriteTimeUtc, f.Length) : default;
                    if (stamp == _stamp) return _now;
                    try { _now = stamp == default ? new() : Parse(File.ReadAllText(_file)); }
                    catch (InvalidDataException e) { Program.Log("WARNING: the shop settings stay as before. " + e.Message); }
                    catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return _now; } // being written, next time
                    _stamp = stamp;
                    return _now;
                }
            }
        }
    }
}
