using System.Text.RegularExpressions;

namespace CloudriseReborn;

using Table = Dictionary<object, object?>;

/// <summary>The factions of the client, their levels, and what gives reputation with them.</summary>
static partial class Content
{
    const string ClassFaction = "职业";
    // The four difficulties in the texts about the factions, by their grade. Story runs have none.
    static int GradeOf(string difficulty) => difficulty.Contains("体验") ? 1 : difficulty.Contains("普通") ? 2 : difficulty.Contains("困难") ? 3 : difficulty.Contains("豪侠") ? 4 : 0;

    /// <summary>The classes a faction belongs to, one bit each. The client names both alike, and a later class has the faction its first chapters pay for.</summary>
    static int VocationsOf(Dictionary<string, Table> t, int id, string faction) => Vocations(t).Where(v => Str(v.Value, "Name") == faction).Select(v => 1 << v.Key)
        .Concat(t["quest_chapter"].Values.OfType<Table>().Select(g => g.GetValueOrDefault(1L)).OfType<Table>().Where(c => Ints(Sub(c, "RewardRepuID")).Contains(id)).Select(c => Int(c, "Vocation"))).Aggregate(0, (a, b) => a | b);

    static Reputations.Gain[] GainsOf(Dictionary<string, Table> t, object? faction, int points)
    {
        if (points <= 0) return [];
        // Instead of a number there can be one for each class, counted from 1. Those for the two camps are left out, the server has none.
        if (faction is Table list)
            return list.GetValueOrDefault("type") is "vocation" ? [.. list.Where(x => x.Key is long && x.Value is long and > 0).Select(x => new Reputations.Gain((int)(long)x.Value!, points, (int)(long)x.Key - 1))] : [];
        return faction is long and > 0 and var id ? [new((int)id, points)] : [];
    }

    static void WriteReputations(Source from, IReadOnlySet<int> quests)
    {
        var t = from.Tables;
        var levels = t["repute_levelup"].Values.OfType<Table>().OrderBy(l => Int(l, "repute_lv")).Select(l => new Reputations.Level(Int(l, "repute_val"), Int(l, "show_lv"), Int(l, "versus_val"))).ToArray();
        var npcs = t["npcorg"].Values.OfType<Table>().DistinctBy(o => Int(o, "orgid")).ToDictionary(o => Int(o, "orgid"));
        var factions = new SortedDictionary<int, Reputations.Faction>();
        var rules = new List<Reputations.Rule>();
        foreach (var r in t["reputation"].Values.OfType<Table>().OrderBy(r => Int(r, "ID")))
        {
            int id = Int(r, "ID");
            bool own = Str(r, "klass2").Contains(ClassFaction);
            if (r.GetValueOrDefault("show") is not true || Str(r, "klass2") == "" || Int(r, "version_num") >= Unreleased && !own || !npcs.TryGetValue(id, out var o)) continue;
            factions[id] = new(Int(o, "repute_def"), Math.Min(levels.Length, Int(o, "max_lv")), own ? VocationsOf(t, id, Str(r, "Name")) : 0, o.GetValueOrDefault("unlock") is true);
            foreach (string line in Unwrapped(Str(r, "repute_source")).Split('\n')) rules.AddRange(RulesOf(id, line));
        }

        var chapters = new Dictionary<(int Number, int Vocations), Reputations.Chapter>();
        foreach (var c in t["quest_chapter"].Values.OfType<Table>().SelectMany(g => g).Where(c => c.Key is long && c.Value is Table).Select(c => (Number: (int)(long)c.Key, Row: (Table)c.Value!)))
        {
            var points = Ints(Sub(c.Row, "RewardRepuXP")).ToArray();
            var gains = (Sub(c.Row, "RewardRepuID") ?? []).OrderBy(x => x.Key.ToString()).Select((x, i) => GainsOf(t, x.Value, points.ElementAtOrDefault(i))).SelectMany(g => g).ToArray();
            int[] all = [.. Ints(Sub(c.Row, "QuestByAnd")).Where(q => q > 0)], any = [.. Ints(Sub(c.Row, "QuestByOr")).Where(quests.Contains)];
            if (gains.Length > 0 && all.Length + any.Length > 0 && all.All(quests.Contains)) chapters.TryAdd((c.Number, Int(c.Row, "Vocation")), new(c.Number, Int(c.Row, "Vocation"), all, any, gains));
        }
        Write("reputations.json", new Reputations.File(levels, factions, [.. chapters.Values], [.. rules]), true);
        Program.Log($"{factions.Count} factions, {rules.Count} kinds of dungeon bosses and {chapters.Count} chapters give reputation");
    }

    /// <summary>A line like "击败普通小队秘境首领（上限：2级）": defeat the bosses of these difficulties and dungeons, up to that level.</summary>
    static IEnumerable<Reputations.Rule> RulesOf(int faction, string line)
    {
        const string TimeWar = "梦与时空版本团队"; // the raids of version 2.1. That these are the ones is our reading
        if (Regex.Match(line, "^击败(.+)首领(?:（上限：(\\d+)级）)?") is not { Success: true } m || m.Groups[1].Value.StartsWith("合道境界", StringComparison.Ordinal)) yield break; // that realm is of a later version
        int below = m.Groups[2].Success ? int.Parse(m.Groups[2].Value) + 3 : 0;
        int[] grades = [2, 3, 4];
        foreach (string part in m.Groups[1].Value.Split('、')) // "普通天荒魔渚、鼎湖": the difficulties hold until others are named
        {
            string own = Regex.Match(part, "^(?:体验|普通|困难|豪侠)*").Value, where = part[own.Length..];
            if (own != "") grades = [.. new[] { "体验", "普通", "困难", "豪侠" }.Where(own.Contains).Select(GradeOf)];
            bool? raid = where.Contains("小队") ? false : where.Contains("团队") ? true : null;
            string[] names = where.StartsWith(TimeWar, StringComparison.Ordinal) ? ["战争位面"] : raid is not null || where.StartsWith("开光通灵", StringComparison.Ordinal) ? [] : [where.EndsWith("秘境", StringComparison.Ordinal) ? where[..^2] : where];
            yield return new(faction, names, raid, grades, below);
        }
    }
}
