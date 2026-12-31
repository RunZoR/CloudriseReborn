namespace CloudriseReborn;

using Table = Dictionary<object, object?>;

static partial class Content
{
    /// <summary>For shouts: the skills their window lists for each class (GetVocationSkillList), and the names of skills and enemies in English.</summary>
    static void WriteShouts(Source from) => Write("shouts.json", Optional<Shouts.File>("The names for shouts", new([], []), () =>
    {
        const int ClassSkills = 1_000_000, OtherSkills = 1_200_000;
        var t = from.Tables;
        var lists = new Dictionary<int, int[]>();
        foreach (var (key, value) in t.GetValueOrDefault("vocation_skill_templ") ?? [])
            if (value is Table row && int.TryParse(key.ToString(), out int vocation) && Sub(row, "skill_list") is { Count: > 0 } list)
                lists[vocation] = [.. list.Where(e => e is { Key: long, Value: long }).OrderBy(e => (long)e.Key).Select(e => (int)(long)e.Value!)];
        var origins = t["skill"].Values.OfType<Table>().Where(s => Int(s, "ID") is > ClassSkills and < OtherSkills).Select(s => Str(s, "name"))
            .Concat(t["new_npcs"].Values.OfType<Table>().Where(n => Int(n, "prop_npc_org") == Hostile).Select(n => Str(n, "prop_base_name")))
            .Where(n => n.StartsWith("L(\"", StringComparison.Ordinal) && n.Length > 5).Select(n => n[3..^2]).Distinct().Index().ToDictionary(n => n.Index, n => n.Item);
        return new(lists, LocalNames(from, origins).Values.Where(n => n[1] != "").ToDictionary(n => n[0], n => n[1]));
    }), true);
}
