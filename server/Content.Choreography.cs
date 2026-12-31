using System.Text;

namespace CloudriseReborn;

using Table = Dictionary<object, object?>;

static partial class Content
{
    /// <summary>The skills of the dungeons have these numbers, those of Flight from the Heart Demon the second ones.</summary>
    static bool Choreographed(int id) => id is >= 4_000_000 and < 5_000_000 or >= 3_007_216 and <= 3_007_310;
    /// <summary>What only their scripts give: caught in a sticky web, swallowed, a shell of needles, held by claws, poison that grows, demonic qi and lost memory, warmth, a burning fire, a shield, a lost head, moods, elements, torn threads and webs, darkness, green water and cracked skin.</summary>
    static readonly int[] ScriptedBuffs = [2407, 2439, 2449, 2450, 2468, 2104, 2105,
        1879, 2028, 2016, 2032, 2008, 2014, 2036, 2045, 2046, 2047, 2048, 2049, 2050, 2051, 2055,
        1724, 1809, 2310,
        1369, 1379, 1380, 1517, 2304,
        1488, 1625, 1630, 1886, 2231,
        1439, 1442, 1445, 1623, 3333118,
        1573, 1574, 1575, 1576, 1577, 1578, 1652, 1658, 1659, 1660, 1661, 1663, 1665,
        3324015, 3333033, 3333040, 3333104, 3333111];

    /// <summary>Stone figures without a name, a fire, a head, a lantern, a rift and a captured soul, which only stand there during a fight.</summary>
    static readonly int[] Figures = [13942, 13944, 13685, 13769, 13755, 13035, 1558];

    /// <summary>What the page for building boss fights shows: names in the original, English and German. The server itself does not read it.</summary>
    static void WriteChoreography(Source from)
    {
        try { Write("choreography.json", ChoreographyContent(from.Tables, language => Encoding.UTF8.GetString(from.Archive.Read($"data/tables/locale/{language}.tab"))), true); }
        catch (Exception e) { Program.Log("The names for the boss fight page could not be read: " + e.Message); } // the game works without them
    }

    /// <summary>What the enemies say, for the files of the boss fights.</summary>
    static void WriteVoices(Source from)
    {
        try
        {
            var lines = Voices.Read(Encoding.UTF8.GetString(from.Archive.Read("data/tables/locale/en.tab")));
            Write("voices.json", lines, true);
            Program.Log($"Spoken lines: {lines.Count}");
        }
        catch (Exception e) { Program.Log("The spoken lines could not be read: " + e.Message); } // the game works without them
    }

    static object ChoreographyContent(Dictionary<string, Table> t, Func<string, string> locale)
    {
        static string Plain(string text) => text.StartsWith("L(\"", StringComparison.Ordinal) && text.EndsWith("\")", StringComparison.Ordinal) ? text[3..^2] : text;
        var words = new Dictionary<string, string[]>();
        string[] Say(string text) { text = Plain(text); return words.TryGetValue(text, out var w) ? w : words[text] = [text, "", ""]; }

        var skills = new SortedDictionary<int, object>();
        var named = new Dictionary<string, List<int>>();
        foreach (var s in t["skill"].Values.OfType<Table>())
        {
            int id = Int(s, "ID");
            if (!Choreographed(id)) continue;
            // The first area that hits players: 2 a circle, 3 a sector (radius, angle), 4 a box (length, width), 6 a ring (outer and inner radius)
            var hit = Ints(Sub(s, "ie_id")).Select(i => Sub(t["instant_effect"], (long)i)).OfType<Table>().Where(e => Int(e, "effect_type") is >= 1 and <= 4 && Int(e, "IFF") == 1)
                .OrderByDescending(e => Int(e, "range_type") is 2 or 3 or 4 or 6).FirstOrDefault();
            string name = Str(s, "name");
            skills[id] = new { name = Say(name), move = Str(s, "animation"), sing = Math.Max(0, Int(s, "sing_time")), launch = Math.Max(0, Int(s, "launch_time")), area = hit is null ? null : new[] { Int(hit, "range_type"), Num(hit, "range_param1"), Num(hit, "range_param2") } };
            if (name != "") (named.TryGetValue(Plain(name), out var all) ? all : named[Plain(name)] = []).Add(id);
        }
        var npcs = new SortedDictionary<int, object>();
        foreach (var n in t["new_npcs"].Values.OfType<Table>())
            if (Int(n, "prop_npc_org") == Hostile && Str(n, "prop_base_name") is { Length: > 0 } name && Str(n, "prop_base_model_id") != "") npcs[Int(n, "ID")] = Say(name);
        var places = t["dungeons"].Values.OfType<Table>().GroupBy(d => Int(d, "ID")).ToDictionary(g => g.Key, g => Say(Str(g.First(), "name")));
        var bosses = new SortedDictionary<int, object>();
        foreach (var b in t["catalog_boss_list"].Values.OfType<Table>().OrderBy(b => Int(b, "ID")))
            foreach (int tid in Ints(Sub(b, "npcID")).Distinct())
                if (Sub(t["new_npcs"], (long)tid) is { } npc)
                    bosses[tid] = new
                    {
                        name = Say(Str(npc, "prop_base_name")), map = Int(b, "sceneID"), model = Str(npc, "prop_base_model_id"),
                        book = Ints(Sub(b, "skills")).Distinct().Select(k => Sub(t["catalog_skill_list"], (long)k)).OfType<Table>()
                            .Select(k => new { name = Say(Str(k, "name")), text = Say(Str(k, "desc")), modes = Ints(Sub(k, "difficulty")).Where(m => m != 0).ToArray(), skills = named.GetValueOrDefault(Plain(Str(k, "name")), []) }).ToArray(),
                    };
        // Lines of "number, original, translation"
        foreach (var (language, at) in new[] { ("en", 1), ("de", 2) })
            foreach (var line in locale(language).Split('\n'))
                if (line.Split('\t') is [_, var origin, var translation, ..] && words.TryGetValue(origin, out var w)) w[at] = translation.Trim();
        Program.Log($"Names for the boss fight page: {skills.Count} skills, {npcs.Count} enemies, {bosses.Count} bosses");
        return new { skills, npcs, places, bosses };
    }

    /// <summary>For the self-test: the names from small tables of its own.</summary>
    public static string ChoreographyNames(Dictionary<string, Table> tables, Func<string, string> locale) => System.Text.Json.JsonSerializer.Serialize(ChoreographyContent(tables, locale), Dense);
}
