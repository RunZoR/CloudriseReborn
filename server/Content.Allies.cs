namespace CloudriseReborn;

using Table = Dictionary<object, object?>;

/// <summary>The battle companions: the tables fightnpc_list and fight_npc_prop of the client.</summary>
static partial class Content
{
    static void WriteAllies(Source from)
    {
        var all = AllyContent(from.Tables);
        var words = LocalNames(from, all.Kinds.Where(k => k.Name != "").ToDictionary(k => k.Tid, k => k.Name));
        Write("allies.json", all with { Kinds = [.. all.Kinds.Select(k => words.GetValueOrDefault(k.Tid) is [_, { Length: > 0 } english, ..] ? k with { Name = Readable(english) } : k)] }, true);
        Program.Log($"{all.Kinds.Length} battle companions, {all.Levels.Count} levels");
    }

    public static Allies.Book AllyContent(Dictionary<string, Table> t) => new(
        [
            .. (t.GetValueOrDefault("fightnpc_list") ?? []).Where(r => r.Value is Table && int.TryParse(r.Key.ToString(), out int tid) && tid > 0).Select(r =>
            {
                var row = (Table)r.Value!;
                var skills = Sub(row, "skilllist");
                return new Allies.Kind(int.Parse(r.Key.ToString()!), Int(row, "nGroup"), Int(row, "nMastery"), Int(row, "nVocation"),
                    [.. (skills ?? []).Where(s => int.TryParse(s.Key.ToString(), out _)).OrderBy(s => int.Parse(s.Key.ToString()!)).Select(s => Convert.ToInt32(s.Value)).Where(s => s > 0)],
                    Str(row, "deadAnim").Split('#', StringSplitOptions.RemoveEmptyEntries), Plain(Str(row, "name")));
            }).Where(k => k.Group > 0 && k.Role is >= Allies.Damage and <= Allies.Healer && k.Skills.Length == 3).OrderBy(k => k.Tid),
        ],
        new((t.GetValueOrDefault("fight_npc_prop") ?? []).Where(l => l.Value is Table && int.TryParse(l.Key.ToString(), out _)).ToDictionary(l => int.Parse(l.Key.ToString()!), l => new[] { 0, 1, 2 }
            .Select(role => new[] { "damage", "def", "heal_value", "hp_max" }.Select(what => Num((Table)l.Value!, $"prop_num_fight_npc_{what}_{role}")).ToArray()).ToArray())));
}
