using System.Buffers.Binary;

namespace CloudriseReborn;

/// <summary>A spot in the world. Face is in degrees.</summary>
sealed record Place(int Map, double X, double Y, double Z, double Face)
{
    // Birth place of the first six classes: map 5 (g10). The others are in Travel.BirthOf
    public static readonly Place Birth = new(5, 2366, -71735, 64854, 345);

    /// <summary>The copy of the map the place is on, null for the one map everybody shares. Not saved.</summary>
    [System.Text.Json.Serialization.JsonIgnore] public Instance? Copy { get; init; }
    /// <summary>What has to be the same for two to meet: the number of the copy, or of the map if it is not a copy.</summary>
    [System.Text.Json.Serialization.JsonIgnore] public int Scene => Copy?.Uid ?? Map;

    public static Place From(LuaTable? t)
    {
        double[] v = [.. (t?.Array ?? []).Select(x => x switch { long n => n, double d => d, _ => double.NaN })];
        return v.Length == 5 && v.All(double.IsFinite) && Travel.Maps.ContainsKey((int)v[0]) ? new((int)v[0], v[1], v[2], v[3], v[4]) : Birth;
    }

    public LuaTable Save() => new((long)Map, X, Y, Z, Face);
}

/// <summary>Maps and travel points, from the client's tables scene and traffic (see <see cref="Content"/>).</summary>
static class Travel
{
    public sealed record Station(int Map, string Name, double X, double Y, double Z, double Face, bool Shown)
    {
        [System.Text.Json.Serialization.JsonIgnore] public Place Place => new(Map, X, Y, Z, Face);
    }
    /// <param name="Bottom">Whoever is below this height has fallen out of the world. Null if the client's table does not say it.</param>
    public sealed record MapInfo(string Name, int Type, int Station, double? Bottom = null);

    /// <summary>
    /// The map of a game such as the snowball fight (type 6) or the fight of the ducks (a copy like a dungeon, but none). Some have travel points of their own. The client shows
    /// the windows of the game as long as one is there, after the next login too, so it is no place to be sent to or to stay.
    /// </summary>
    public static bool IsPlayground(int map) => Maps.GetValueOrDefault(map) is { } m && (m.Type == 6 || m.Type == 1 && m.Station != 0 && !Dungeons.All.ContainsKey(map));

    /// <summary>
    /// Below this height nobody lives on: what the table says, but never above somebody who stands on the map or a place a quest leads to (map 25 has such places far below the table).
    /// In a dungeon also far below everything that is known of it. There the sky under it can be something to stand on.
    /// </summary>
    public static double BottomOf(int map) => Bottoms.GetOrAdd(map, id =>
    {
        double said = Maps.GetValueOrDefault(id)?.Bottom ?? double.MinValue;
        if (!Dungeons.All.TryGetValue(id, out var dungeon)) return Math.Min(said, Quests.LowestOn(id) - 3000);
        double known = dungeon.Stops.SelectMany(s => s.Bosses.Select(b => (double)b.Place[2]).Append(s.Arrive[2])).DefaultIfEmpty(double.MaxValue).Min();
        double? ground = Floor.Lowest(id);
        return known == double.MaxValue ? said : Math.Max(said, Math.Min(known, ground ?? known) - (ground is null ? 6000 : 3000));
    });
    static readonly System.Collections.Concurrent.ConcurrentDictionary<int, double> Bottoms = [];

    /// <summary>A spot from which a quest takes the player to a place one cannot walk to.</summary>
    public sealed record Lift(int Quest, Place From, Place To, string Cutscene);

    // Set by hand: the original server's scripts are not part of the client. Quest 2933 ("watch Haocang fly out") plays
    // cutscene cg_g10_01 at the cliff, which ends on the platform above. The cliff is read from that cutscene. The arrival is an open node of the waypoint net
    // next to 昊苍: at the spot where the cutscene ends (12788, -60375) the player was stuck.
    public static readonly Lift[] Lifts = [new(2933, new(5, 15093, -64379, 69163, 0), new(5, 12500, -60700, 76340, 23), "cg_g10_01")];

    public static Lift? LiftAt(Place at) => Array.Find(Lifts, l => l.From.Map == at.Map && Math.Abs(at.Z - l.From.Z) < 1000
        && Math.Pow(at.X - l.From.X, 2) + Math.Pow(at.Y - l.From.Y, 2) < 1500 * 1500);
    sealed record File(Dictionary<int, Station> Stations, Dictionary<int, MapInfo> Maps, Dictionary<int, Place> Births, Dictionary<int, string[]> Names,
        Dictionary<int, string[]>? Titles = null, Dictionary<int, string[]>? Spots = null);
    static readonly ILookup<string, int> Destinations;
    static string Key(string name) => string.Concat(name.Where(char.IsLetterOrDigit)).ToUpperInvariant();
    public static int[] Named(string name) => Destinations[Key(name)].Distinct().Order().ToArray();

    static readonly Dictionary<int, Place> Births;

    static readonly Dictionary<int, string[]> Titles, Spots;
    /// <summary>The names of a map or of a travel point in Chinese, English and German, as far as the client has them.</summary>
    public static string[] TitleOf(int map) => Titles.GetValueOrDefault(map) ?? [Plain(Maps.GetValueOrDefault(map)?.Name), "", ""];
    public static string[] SpotOf(int station) => Spots.GetValueOrDefault(station) ?? [Plain(Stations.GetValueOrDefault(station)?.Name), "", ""];
    static string Plain(string? name) => name is null ? "" : name.StartsWith("L(\"", StringComparison.Ordinal) && name.EndsWith("\")", StringComparison.Ordinal) ? name[3..^2] : name;

    /// <summary>Where a new character of this class appears. The newer classes have a first map of their own.</summary>
    public static Place BirthOf(int vocation) => Births.GetValueOrDefault(vocation, Place.Birth);

    public static readonly Dictionary<int, Station> Stations;
    public static readonly Dictionary<int, MapInfo> Maps;

    static Travel()
    {
        var c = Content.Load<File>("travel.json");
        Stations = c.Stations;
        Maps = c.Maps;
        Births = c.Births;
        Titles = c.Titles ?? c.Names;
        Spots = c.Spots ?? [];
        Destinations = c.Names.SelectMany(m => m.Value.Select(n => (Name: Key(n), Id: m.Key)))
            .Where(m => m.Name.Length > 0).ToLookup(m => m.Name, m => m.Id);
    }

    /// <summary>All travel points count as discovered.</summary>
    public static LuaTable Unlocked()
    {
        var t = new LuaTable();
        foreach (int id in Stations.Keys) t.Set(id, true);
        return t;
    }

    /// <summary>Chat commands of this server: "!karte 6" or "!map 6" travels to a map, "!start" to the birth place, "!npc 5597" to an NPC.</summary>
    public static Place? Command(string text, int map, int vocation = 0)
    {
        var w = text.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (w.Length > 0) w[0] = w[0].ToLowerInvariant();
        if (w is ["!start"]) return BirthOf(vocation);
        if (w is ["!npc", var tid] && int.TryParse(tid, out int npc)) return Quests.Near(npc, map);
        if (w is ["!karte" or "!map", var n] && int.TryParse(n, out int id))
            return id == Place.Birth.Map ? Place.Birth : Maps.TryGetValue(id, out var m) && Stations.TryGetValue(m.Station, out var s) ? s.Place : null;
        return null;
    }

    /// <summary>
    /// Movement frame 8: i64 time, i32 x, y, z, five bytes, i16 direction in degrees. The layout is
    /// read from recorded frames; the positions match message 97, the direction is an assumption.
    /// </summary>
    public static double? Face(byte[] frame) =>
        frame.Length >= 27 && BinaryPrimitives.ReadInt16LittleEndian(frame.AsSpan(25)) is var f and >= -360 and <= 360 ? f : null;
}
