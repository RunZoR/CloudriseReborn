namespace CloudriseReborn;

using Table = Dictionary<object, object?>;

/// <summary>The biographies: side stories one starts in a window of their own. The client knows their quests in order, their conditions and their rewards.</summary>
static partial class Content
{
    const int BiographyKind = 3; // of cutscene_replay
    const int Unreleased = 3000; // the version of those that were never opened. The client hides them, their quests stay ordinary ones

    /// <summary>The biographies the client shows, by their number.</summary>
    static SortedDictionary<int, Table> OpenBiographies(Dictionary<string, Table> t) => new(t["biography"].Where(b => b.Key is long && b.Value is Table x && x.GetValueOrDefault("Visible") is true
        && Int(x, "VersionNum") < Unreleased).ToDictionary(b => (int)(long)b.Key, b => (Table)b.Value!));

    static int[] StepsOf(Table biography) => [.. (Sub(biography, "step_texts") ?? []).Where(s => s.Key is long && s.Value is Table).OrderBy(s => (long)s.Key).Select(s => (int)Num((Table)s.Value!, 1L)).Where(id => id > 0)];

    /// <summary>For each quest of a biography: the quests in the same one, in order, and the level it takes.</summary>
    static Dictionary<int, (int[] All, int Level)> BiographySteps(Dictionary<string, Table> t) =>
        OpenBiographies(t).Values.SelectMany(b => StepsOf(b) is var all ? all.Distinct().Select(id => (id, all, level: Int(b, "LimitLvMin"))) : []).DistinctBy(s => s.id).ToDictionary(s => s.id, s => (s.all, s.level));

    static void WriteBiographies(Source from, SortedDictionary<int, Quests.Quest> quests)
    {
        var all = new SortedDictionary<int, Biographies.Biography>();
        foreach (var (id, b) in OpenBiographies(from.Tables))
        {
            int[] steps = StepsOf(b);
            if (!steps.Any(quests.ContainsKey)) continue;
            // An item stands there as "group_number"
            var items = Enumerable.Range(1, 4).Select(i => Str(b, "RewardItemIDs" + i).Split('_') is [var g, var n] && int.TryParse(g, out int group) && int.TryParse(n, out int number)
                ? new Crafting.Need(group << 24 | number, Math.Max(1, Int(b, "RewardItemNum" + i)), Int(b, "RewardItemBind" + i) != 0) : null).OfType<Crafting.Need>().ToArray();
            all[id] = new(Str(b, "Title"), Int(b, "LimitLvMin"), Int(b, "LimitVocation"), [.. Ints(Sub(b, "LimitQuestIDs")).Where(quests.ContainsKey)], [.. Ints(Sub(b, "LimitBiographyIDs")).Where(x => x > 0)],
                steps, Int(b, "RewardExp"), Int(b, "RewardMoney"), items,
                [.. Enumerable.Range(1, 2).SelectMany(i => GainsOf(from.Tables, b.GetValueOrDefault("RewardRepuID" + i), Int(b, "RewardRepuXP" + i)))])
            {
                Needs = [.. Enumerable.Range(1, 2).Select(i => new Reputations.Need(Int(b, "LimitRepuID" + i), Int(b, "LimitRepuLv" + i))).Where(n => n.Faction > 0)],
                Collections = [.. Ints(Sub(b, "LimitCollection")).Where(x => x > 0)],
                Achievement = Int(b, "LimitAchieve"),
            };
        }
        Write("biographies.json", all, true);
        Program.Log($"{all.Count} biographies, {all.Values.Sum(b => b.Steps.Count(quests.ContainsKey))} of their {all.Values.Sum(b => b.Steps.Length)} quests");
    }

    /// <summary>
    /// The cutscenes of the biographies. The client only says which biography each one belongs to. Our estimate: the scenes keep their order, and each one goes to the
    /// quest that leads closest to where it happens. A few files carry the number of the quest in their name.
    /// </summary>
    static Story.Scene[] BiographyScenes(Source from, SortedDictionary<int, Quests.Quest> quests)
    {
        var biographies = OpenBiographies(from.Tables);
        var found = new SortedDictionary<int, (Story.Scene Scene, SortedSet<int> Quests)>();
        var rows = from.Tables["cutscene_replay"].Values.OfType<Table>().Where(r => Int(r, "eType") == BiographyKind).OrderBy(r => Int(r, "ID"))
            .Select(r => (Of: Ints(Sub(r, "LimitBiographyByAnd")).Concat(Ints(Sub(r, "LimitBiographyByOr"))).ToHashSet(), Scene: SceneOf(from, r, []))).Where(r => r.Scene is not null).ToArray();
        foreach (var (id, b) in biographies)
        {
            int[] steps = [.. StepsOf(b).Where(quests.ContainsKey)];
            var scenes = rows.Where(r => r.Of.Contains(id)).Select(r => r.Scene!).Where(s => steps.Any(q => Cost(s, q) < Impossible)).ToArray();
            if (scenes.Length == 0) continue;
            // The cheapest way to give every scene a quest without changing the order of either
            const double Shared = 1, Order = 4;
            var best = new double[scenes.Length, steps.Length];
            var came = new int[scenes.Length, steps.Length];
            for (int i = 0; i < scenes.Length; i++)
                for (int k = 0; k < steps.Length; k++)
                {
                    double own = Cost(scenes[i], steps[k]) + Order * Math.Abs((i + 0.5) / scenes.Length - (k + 0.5) / steps.Length);
                    if (i == 0) { best[i, k] = own; continue; }
                    int before = Enumerable.Range(0, k + 1).MinBy(p => best[i - 1, p] + (p == k ? Shared : 0));
                    best[i, k] = own + best[i - 1, before] + (before == k ? Shared : 0);
                    came[i, k] = before;
                }
            int at = Enumerable.Range(0, steps.Length).MinBy(k => best[scenes.Length - 1, k]);
            for (int i = scenes.Length - 1; i >= 0; at = came[i, at], i--)
                if (Cost(scenes[i], steps[at]) < Impossible)
                    (found.TryGetValue(scenes[i].Id, out var known) ? known : found[scenes[i].Id] = (scenes[i], [])).Quests.Add(steps[at]);
        }
        Program.Log($"{found.Count} of {rows.Length} cutscenes of biographies have a quest");
        return [.. found.Values.Select(f => f.Scene with { Quests = [.. f.Quests], Lands = null })];

        double Cost(Story.Scene scene, int quest)
        {
            var q = quests[quest];
            if ((scene.Vocations & q.Vocations) == 0) return Impossible;
            if (FilmOf(from, scene.Male) is { } film && System.Text.RegularExpressions.Regex.Matches(Path.GetFileNameWithoutExtension(film), "\\d{3,}").Any(n => n.Value == quest.ToString())) return -100;
            float[][] places = [.. q.Goals.Where(g => scene.Maps.Contains(g.Map) && g.Place is not null).Select(g => g.Place!)];
            const double Unknown = 5, Farthest = 20;
            if (places.Length == 0) return scene.Maps.Contains(q.SubmitMap) ? Unknown : Impossible;
            return scene.Place is { } there ? Math.Min(Farthest, places.Min(p => Off(p, there)) / 1000) : Unknown;
        }
    }

    const double Impossible = 1000;
}
