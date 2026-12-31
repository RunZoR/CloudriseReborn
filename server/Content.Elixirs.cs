namespace CloudriseReborn;

using Table = Dictionary<object, object?>;

/// <summary>The elixirs of the skill window: the table medicine of the client, with what the table collection says about the use of each.</summary>
static partial class Content
{
    const string RefillsAtStar = "复活时自动补充"; // in the text of an elixir that is full again after getting up at a Dragonstar

    static void WriteElixirs(Source from)
    {
        var all = ElixirContent(from.Tables);
        // The name below 0, the text above.
        var words = LocalNames(from, all.SelectMany(e => new[] { (Key: -e.Id, e.Name), (Key: e.Id, Name: e.Text) }).Where(w => w.Name != "").ToDictionary(w => w.Key, w => w.Name));
        string English(int key, string own) => words.GetValueOrDefault(key) is [_, { Length: > 0 } english, ..] ? Readable(english) : own;
        Write("elixirs.json", all.Select(e => e with { Name = English(-e.Id, e.Name), Text = English(e.Id, e.Text) }).ToArray(), true);
        Program.Log($"{all.Length} elixirs");
    }

    public static Elixirs.Elixir[] ElixirContent(Dictionary<string, Table> t) =>
    [
        .. (t.GetValueOrDefault("medicine") ?? []).Where(m => m.Value is Table && int.TryParse(m.Key.ToString(), out int id) && id > 0).Select(m =>
        {
            var row = (Table)m.Value!;
            var use = Sub(t.GetValueOrDefault("collection"), (long)Int(row, "collection_id"));
            var costs = new List<int[]>();
            foreach (var (level, cost) in (Sub(row, "level_cost") ?? []).Where(c => int.TryParse(c.Key.ToString(), out _)).Select(c => (int.Parse(c.Key.ToString()!), (int)Num(Sub(row, "level_cost"), c.Key))).OrderBy(c => c.Item1))
                if (costs.Count == 0 || costs[^1][1] != cost) costs.Add([level, cost]);
            string text = Plain(Str(row, "description"));
            return new Elixirs.Elixir(int.Parse(m.Key.ToString()!), Int(row, "collection_id"), Int(row, "buff_effect"), Num(row, "effect_value"), Int(row, "init_max"), Int(row, "player_level"), [.. costs],
                Int(Sub(Sub(use, "hierarchy"), 1L), "cd"), [.. Ints(Sub(use, "pub_cd")).Where(n => Num(t.GetValueOrDefault("public_cd"), (long)n) > 0)], text.Contains(RefillsAtStar, StringComparison.Ordinal),
                Plain(Str(use, "name")), text);
        }).Where(e => e.Collection > 0 && e.Buff > 0 && e.Most > 0).OrderBy(e => e.Id),
    ];

    /// <summary>What an item puts into elixirs: "number;amount#number;amount".</summary>
    static int[][] ChargesOf(Dictionary<string, Table> t, Table? effects) =>
        [.. Str(effects, "Effect_medicine_charge").Split('#').Select(g => g.Split(';')).Where(g => g.Length == 2 && int.TryParse(g[0], out _) && int.TryParse(g[1], out int n) && n > 0)
            .Select(g => new[] { int.Parse(g[0]), int.Parse(g[1]) }).Where(g => Sub(t.GetValueOrDefault("medicine"), (long)g[0]) is not null)];
}
