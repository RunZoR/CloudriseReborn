using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace CloudriseReborn;

using Table = Dictionary<object, object?>;

/// <summary>
/// The cutscenes of the story. The client can play them again later from a list (table cutscene_replay), and that list says which quest each one belongs to.
/// Where one takes place is in its own file. A part of those files is encrypted, those we leave alone: the client plays them all the same, only the place is not known here.
/// </summary>
static partial class Content
{
    const int StoryKind = 1, DungeonKind = 2; // of cutscene_replay, see Content.Biographies.cs for the third kind

    static void WriteStory(Source from)
    {
        Write("story.json", new Story.File(from.Story, DungeonFilms(from)), true);
        int placed = from.Story.Count(s => s.Place is not null);
        Program.Log($"{from.Story.Length} cutscenes of the story, {placed} of them with a known place");
    }

    /// <summary>The names a scene of the list has for each body. Null if the client lacks one of them.</summary>
    static (string Male, string Female, string Small, int Length)? Bodies(Source from, Table row)
    {
        string male = Str(row, "szCSKeyByMale"), female = Str(row, "szCSKeyByFemale"), small = Str(row, "szCSKeyByLuoli");
        if (male == "") male = female;
        if (female == "") female = male;
        if (small == "") small = female;
        string[] all = [male, female, small];
        return all.Any(n => FilmOf(from, n) is not { } f || !from.Listed(f)) ? null : (male, female, small, all.Max(n => Int(Sub(from.Tables["cutscene"], n), "length")));
    }

    /// <summary>The scenes of the dungeons by the name they have without a body. When they play is in Game.Scenes.</summary>
    static SortedDictionary<string, Story.Film> DungeonFilms(Source from)
    {
        var films = new SortedDictionary<string, Story.Film>(StringComparer.Ordinal);
        foreach (var row in from.Tables["cutscene_replay"].Values.OfType<Table>().Where(r => Int(r, "eType") == DungeonKind))
            if (Bodies(from, row) is var (male, female, small, length)) films[Regex.Replace(male, "_(male|m)$", "")] = new(male, female, small, length);
        return films;
    }

    /// <summary>The story scenes whose files the client has, by their number in its list.</summary>
    static Story.Scene[] StoryScenes(Source from)
    {
        var t = from.Tables;
        var scenes = new List<Story.Scene>();
        foreach (var row in t["cutscene_replay"].Values.OfType<Table>().Where(r => Int(r, "eType") == StoryKind).OrderBy(r => Int(r, "ID")))
        {
            int[] quests = [.. Ints(Sub(row, "LimitQuestByAnd")).Concat(Ints(Sub(row, "LimitQuestByOr"))).Where(q => q != 0)];
            if (quests.Length == 0 || quests.Any(q => Travel.Lifts.Any(l => l.Quest == q))) continue;
            if (SceneOf(from, row, quests) is { } scene) scenes.Add(scene);
        }
        return [.. scenes];
    }

    /// <summary>One scene of the list. Null if the client lacks its files or its map.</summary>
    static Story.Scene? SceneOf(Source from, Table row, int[] quests)
    {
        var t = from.Tables;
        // Several maps can have the same land, for example the one of an old event. A cutscene fits all of them.
        string Land(long map) => Str(Sub(t["scene"], map), "map");
        if (Bodies(from, row) is not var (male, female, small, length)) return null;
        long map = Num(Sub(t["cutscene"], male), "mapid") is var m ? (long)m : 0;
        if (Land(map) is not { Length: > 0 } land) return null;
        int[] maps = [.. t["scene"].Keys.OfType<long>().Where(k => k == map || Land(k) == land).Select(k => (int)k).Order()];
        var (start, end) = new[] { male, female, small }.Select(n => Stage(from, n)).FirstOrDefault(s => s.Start is not null);
        // One that begins where nobody can stand and ends on the ground far away brings the player there
        const double Flight = 10000;
        var ground = from.GroundOf((int)map);
        float[]? lands = start is { Length: 4 } && end is not null && ground is not null && Off(start, end) > Flight && !ground.Has(start) && ground.At(end[0], end[1]) is { } floor && Math.Abs(end[2] - floor[2]) < 500
            ? [floor[0], floor[1], floor[2], end[3]] : null;
        return new(Int(row, "ID"), male, female, small, quests, WithHomeless(t, Int(row, "LimitVocation")), maps, length, lands ?? (start is null ? null : [start[0], start[1], start[2], 0]), lands);
    }

    static double Off(float[] a, float[] b) => Math.Sqrt((a[0] - b[0]) * (a[0] - b[0]) + (a[1] - b[1]) * (a[1] - b[1]));

    static string? FilmOf(Source from, string name) => Str(Sub(from.Tables["cutscene"], name), "filepath") is { Length: > 0 } path ? "asset/cutscene/" + path.Replace('\\', '/') : null;

    static readonly Regex Move = new("<KeyFrame [^>]*>\\s*(?:<KeyFrameInfo[^>]*>\\s*)?<\\w+ pos=\"([^\"]+)\" ori=\"([^\"]+)\"");
    static readonly Regex Hero = new("^(pc|player|玩家|主角)|avatar=\"[^\"]*(PC_|player)", RegexOptions.IgnoreCase);

    /// <summary>Where the player stands at the beginning and at the end (x, y, z, direction). Without the player: the first place of the camera, x, y and z only.</summary>
    static (float[]? Start, float[]? End) Stage(Source from, string name)
    {
        if (FilmOf(from, name) is not { } path || Path.GetExtension(path) is ".bk2" or ".bik" || !from.Archive.Has(path)) return default; // a video has no figures
        return Optional<(float[]?, float[]?)>($"Cutscene {name}", default, () =>
        {
            float[]? camera = null;
            foreach (var group in Regex.Split(Encoding.UTF8.GetString(from.Archive.Read(path)), "<(?=TrackGroup |DirectorGroup )"))
            {
                bool actor = group.Contains("type=\"GROUP_CHAR\"");
                if (!actor && (camera is not null || !group.Contains("type=\"GROUP_CAMERA\""))) continue;
                if (group.IndexOf("type=\"TRACK_MOVE\"", StringComparison.Ordinal) is not (>= 0 and var at)) continue;
                var track = group[at..];
                if (track.IndexOf("</Track>", StringComparison.Ordinal) is >= 0 and var stop) track = track[..stop];
                var places = Move.Matches(track).Select(m => (float[])[.. Numbers(m.Groups[1].Value).Take(3), (Numbers(m.Groups[2].Value)[0] % 360 + 360) % 360]).ToArray();
                if (places.Length == 0) continue;
                if (!actor) { camera = places[0][..3]; continue; }
                string title = Regex.Match(group, " name=\"([^\"]*)\"").Groups[1].Value, avatar = Regex.Match(group, "avatar=\"[^\"]*\"").Value;
                if (Hero.IsMatch(title) || Hero.IsMatch(avatar)) return (places[0], places[^1]);
            }
            return (camera, null);
        });
        static float[] Numbers(string text) => [.. text.Split(',').Select(n => float.Parse(n, CultureInfo.InvariantCulture))];
    }

    /// <summary>A name of the client without the wrapping for its translation.</summary>
    static string Bare(string text) => text.StartsWith("L(\"") && text.EndsWith("\")") ? text[3..^2] : text;

    /// <summary>The middle of the part of a map whose name appears in a text, the longest name first.</summary>
    static float[]? NamedArea(Dictionary<string, Table> t, int map, string text, Func<int, Ground?> groundOf)
    {
        foreach (var area in t["areas"].Values.OfType<Table>().Where(a => Int(a, "map_id") == map && Bare(Str(a, "name")) is { Length: > 1 } name && text.Contains(name)).OrderByDescending(a => Str(a, "name").Length))
            if (Str(area, "centerPoint").Split('#') is [var x, var y, ..] && float.TryParse(x, CultureInfo.InvariantCulture, out float ax) && float.TryParse(y, CultureInfo.InvariantCulture, out float ay)
                && (ax != 0 || ay != 0) && groundOf(map)?.At(ax, ay) is { } at) return at;
        return null;
    }
}
