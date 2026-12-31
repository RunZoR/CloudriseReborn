namespace CloudriseReborn;

/// <summary>
/// The light of a map. A map holds several sets of lamps, sun and sky side by side (table areagroups), and message 402 says which of them shines. Without it the client shows them as they come out of the file.
/// Some maps have one for the night. The client knows how long a day lasts there and tells it beside the small map (share/design_env, GetDayNightLoopPhaseInfo), so here the same reckoning is used.
/// Copies of dungeons keep their first light: their own scripts changed it on the original server. The clock goes on there all the same, as in recordings of the original.
/// </summary>
static class Daylight
{
    public sealed record Lights(string Day, string? Night)
    {
        /// <summary>The names of all sets of this map, to try them out with !light.</summary>
        public string[] All { get; init; } = [];
    }
    public static Lights? On(int map) => _all.Value.GetValueOrDefault(map);

    static readonly Lazy<Dictionary<int, Lights>> _all = new(() => Content.Bytes("lights.json") is null ? [] : Content.Load<Dictionary<int, Lights>>("lights.json"));
    public const int Shines = 402, Values = 490;
    /// <summary>How long one light goes over into the other. The client passes the number on, nobody has seen yet whether it means seconds.</summary>
    public const long Fades = 5;

    /// <summary>The names the maps use for a set of the night. A few have more of that kind, for one scene each.</summary>
    static readonly string[] Nights = ["night", "yewan", "evcning"];
    /// <summary>For the export. Kind: 1 the usual one, 2 of the night.</summary>
    public static Lights? Of(IEnumerable<(string Name, int Kind)> sets)
    {
        var all = sets.ToArray();
        string? day = all.Any(s => s.Name == "main") ? "main" : all.OrderBy(s => s.Name, StringComparer.Ordinal).FirstOrDefault(s => s.Kind == 1).Name;
        return day is null ? null : new(day, Nights.FirstOrDefault(n => all.Any(s => s.Name == n && s.Kind == 2)));
    }

    // The twelve parts of a day. Those of the night last 20 minutes, the others 100, so it gets dark twice between two mornings. The tenth begins at six in the morning.
    static readonly int[] Minutes = [20, 20, 20, 20, 100, 100, 100, 100, 100, 100, 20, 20];
    const int AtSix = 10;
    public static bool IsNight(int part) => part is >= 11 or <= 4;

    /// <summary>Which part of the day it is, and in how many minutes the next one begins.</summary>
    public static (int Part, double Left) At(DateTime now)
    {
        double minutes = ((now - now.Date).TotalMinutes - 6 * 60 + 24 * 60) % Minutes.Sum();
        for (int i = 0; ; i++)
        {
            int part = (AtSix - 1 + i) % Minutes.Length;
            if (minutes < Minutes[part]) return (part + 1, Minutes[part] - minutes);
            minutes -= Minutes[part];
        }
    }

    /// <summary>In how many minutes it gets light or dark.</summary>
    public static double Turns(DateTime now)
    {
        var (part, left) = At(now);
        for (int next = part % Minutes.Length + 1; IsNight(next) == IsNight(part); next = next % Minutes.Length + 1) left += Minutes[next - 1];
        return left;
    }

    /// <summary>The messages for somebody on this map: which light shines, and what the clock beside the small map tells. Copy: a map of a dungeon, where time stands still.</summary>
    public static IEnumerable<object?[]> Tell(Place at, DateTime now, long fades)
    {
        int part = At(now).Part;
        var lights = On(at.Map);
        string? night = at.Copy is null ? lights?.Night : null;
        if (lights is not null) yield return [Shines, IsNight(part) && night is not null ? night : lights.Day, fades];
        if (lights is null || night is null)
        {
            // Without it the client writes "Specific Time" beside the small map. Recordings show the hour in dungeons as well, by this very reckoning.
            yield return [Values, (long)at.Scene, new LuaTable().Set("Scene.AreaGroup.nDayNightPhase", (long)part)];
            yield break;
        }
        var (current, next) = IsNight(part) ? (night, lights.Day) : (lights.Day, night);
        yield return [Values, (long)at.Scene, new LuaTable().Set("Scene.AreaGroup.nDayNightPhase", (long)part).Set("Scene.AreaGroup.szCurDayNight", current).Set("Scene.AreaGroup.szNextDayNight", next)
            .Set("Scene.AreaGroup.qwDayNightChangeTimestamp", new DateTimeOffset(now.AddMinutes(Turns(now))).ToUnixTimeMilliseconds())];
    }
    public static bool Changes(int map) => _all.Value.GetValueOrDefault(map) is { Night: not null };
}
