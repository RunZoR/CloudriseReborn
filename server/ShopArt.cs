using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace CloudriseReborn;

/// <summary>
/// Names and pictures for the management page, from the owner's own client. Without a client (a server on Linux) there are no pictures,
/// and the names are the ones kept in data/content/shopnames.json, else the original Chinese ones.
/// </summary>
sealed partial class ShopArt
{
    const string Images = "asset/interface/Resource/image/", NamesFile = "shopnames.json";

    public sealed record Sprite(int Atlas, int X, int Y, int W, int H);
    sealed record Names(Dictionary<string, string[]> Translated, SortedDictionary<int, string[]> Vocations);

    readonly string _cache;
    readonly ClientArchive? _archive;
    readonly List<string> _atlases = [];
    Names _names = new([], []);

    public Dictionary<string, Sprite> Sprites { get; } = [];
    /// <summary>Number of the class to its English and German name.</summary>
    public SortedDictionary<int, string[]> Vocations => _names.Vocations;

    public ShopArt(string data, string? client)
    {
        _cache = Path.Combine(data, "content", NamesFile);
        if (client is not null) _archive = new(client);
    }

    /// <summary>The text inside L("…"), as the client's translation tables know it.</summary>
    static string Plain(string raw) => raw.StartsWith("L(\"", StringComparison.Ordinal) && raw.EndsWith("\")", StringComparison.Ordinal) ? raw[3..^2].Replace("\\\"", "\"") : raw;

    public (string Zh, string En, string De) Name(string raw)
    {
        var zh = Plain(raw);
        return _names.Translated.TryGetValue(zh, out var t) ? (zh, t[0], t[1]) : (zh, "", "");
    }

    public void Prepare()
    {
        var wanted = Mall.All.Values.Select(x => Plain(x.Name)).Concat(Mounts.All.Values.Select(m => Plain(m.Name))).ToHashSet();
        try { if (File.Exists(_cache)) _names = JsonSerializer.Deserialize<Names>(File.ReadAllBytes(_cache)) ?? _names; }
        catch (JsonException) { } // made again below
        if (_archive is null) return;
        try
        {
            var source = _archive;
            if (_names.Vocations.Count == 0 || !File.Exists(_cache))
            {
                Console.WriteLine("Lese die Namen aus dem Client ... / reading the names from the client ...");
                _names = ReadNames(source, wanted);
                SafeFile.Write(_cache, JsonSerializer.SerializeToUtf8Bytes(_names));
            }
            IndexPictures(source);
        }
        catch (Exception e) when (e is InvalidDataException or IOException or UnauthorizedAccessException)
        {
            Console.WriteLine("Namen oder Bilder fehlen / names or pictures are missing: " + e.Message);
        }
    }

    static Names ReadNames(ClientArchive archive, HashSet<string> wanted)
    {
        var vocations = new Dictionary<int, string>();
        Exception? error = null;
        var reading = new Thread(() =>
        {
            try
            {
                var table = new ClientTables(archive.Read("data/caches/all_tables.new_cache")).Load(new() { ["vocation_templ"] = 3 })["vocation_templ"];
                foreach (var (key, value) in table)
                    if (int.TryParse(key.ToString(), out int id) && value is Dictionary<object, object?> row && row.GetValueOrDefault("Name") is string name) vocations[id] = Plain(name);
            }
            catch (Exception e) { error = e; }
        }, 256 << 20); // the tables are nested deeply
        reading.Start();
        reading.Join();
        if (error is not null) throw new InvalidDataException(error.Message, error);

        foreach (var name in vocations.Values) wanted.Add(name);
        var translated = wanted.ToDictionary(n => n, _ => new[] { "", "" });
        foreach (var (language, at) in new[] { ("en", 0), ("de", 1) })
        {
            foreach (var line in Encoding.UTF8.GetString(archive.Read($"data/tables/locale/{language}.tab")).Split('\n'))
                if (line.Split('\t') is [_, var origin, var translation, ..] && translated.TryGetValue(origin, out var t)) t[at] = translation.Trim();
        }
        return new(translated, new(vocations.ToDictionary(v => v.Key, v => translated[v.Value] is [{ Length: > 0 } en, var de] ? new[] { en, de.Length > 0 ? de : en } : [v.Value, v.Value])));
    }

    /// <summary>The pictures lie in large sheets with a list beside each. Only what the shop can show is kept.</summary>
    void IndexPictures(ClientArchive archive)
    {
        var wanted = Mall.All.Values.SelectMany(x => new[] { x.Icon, x.Male, x.Female, x.Small }).Concat(Mounts.All.Values.Select(m => (string?)m.Icon))
            .OfType<string>().Where(n => n.Length > 0).ToHashSet(StringComparer.Ordinal);
        // The large pictures first, they win over small symbols of the same name.
        foreach (var list in archive.Files.Where(f => f.StartsWith(Images, StringComparison.Ordinal) && f.EndsWith(".xml", StringComparison.Ordinal))
            .OrderBy(f => f.StartsWith(Images + "bigicon_", StringComparison.Ordinal) ? 0 : 1).ThenBy(f => f, StringComparer.Ordinal))
        {
            var sheet = list[..^4] + ".dds";
            if (!archive.Has(list) || !archive.Has(sheet)) continue;
            int number = -1;
            foreach (Match m in SpriteLine().Matches(Encoding.UTF8.GetString(archive.Read(list))))
            {
                var name = Path.GetFileNameWithoutExtension(m.Groups[1].Value);
                if (!wanted.Contains(name) || Sprites.ContainsKey(name)) continue;
                if (number < 0) { number = _atlases.Count; _atlases.Add(sheet); }
                Sprites[name] = new(number, int.Parse(m.Groups[2].Value), int.Parse(m.Groups[3].Value), int.Parse(m.Groups[4].Value), int.Parse(m.Groups[5].Value));
            }
        }
        Console.WriteLine($"{Sprites.Count} von {wanted.Count} Bildern gefunden / pictures found");
    }

    /// <summary>A sheet as it is in the client. The browser can show this format itself.</summary>
    public byte[]? Atlas(int number) => _archive is not null && number >= 0 && number < _atlases.Count ? _archive.Read(_atlases[number]) : null;

    [GeneratedRegex("<sprite n=\"([^\"]+)\" x=\"(\\d+)\" y=\"(\\d+)\" w=\"(\\d+)\" h=\"(\\d+)\"")] private static partial Regex SpriteLine();
}
