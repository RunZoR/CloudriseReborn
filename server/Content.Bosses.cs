using System.Text.Json;
using System.Text.RegularExpressions;

namespace CloudriseReborn;

using Table = Dictionary<object, object?>;

static partial class Content
{
    [GeneratedRegex(@"(?:生命值|血量)[^，。]{0,8}(?:低于|降低至|降至|降到|下降至)(?:(\d+)%|(一半)|(一定))", RegexOptions.CultureInvariant)]
    private static partial Regex Threshold();
    [GeneratedRegex("随机|远程目标|远距离", RegexOptions.CultureInvariant)]
    private static partial Regex Anybody();
    [GeneratedRegex("所有目标|所有玩家|全体|全场|全屏|全团", RegexOptions.CultureInvariant)]
    private static partial Regex Everybody();
    [GeneratedRegex("脚下|扔|投|跳向|跳扑向|头顶|位置|落点", RegexOptions.CultureInvariant)]
    private static partial Regex Afar();
    [GeneratedRegex("普通攻击|普攻", RegexOptions.CultureInvariant)]
    private static partial Regex Ordinary();
    [GeneratedRegex("(死亡|阵亡|击破)(时|后|前)", RegexOptions.CultureInvariant)]
    private static partial Regex AtTheEnd();

    /// <summary>
    /// What the bosses of the dungeon book fight with. The book names their skills and describes them for the players, the numbers are in the skill table.
    /// Both are joined by the name. Many skills share one, those of a boss were made together: so the number closest to its other skills counts.
    /// The first attack of <paramref name="usual"/> stays the usual one, how strong and how often the others come is our own choice.
    /// "Somebody: skill" is for a helper of the boss or an ordinary enemy of the dungeon, who has that name and stands in the same folder of the table npcs. For those the book also
    /// says which one is their usual attack. What they do when they fall is returned.
    /// </summary>
    internal static SortedDictionary<int, Combat.Attack[]> AddBosses(Dictionary<string, Table> t, SortedDictionary<int, Combat.Attack[]> usual, Func<Table, string, bool> can)
    {
        const int Near = 150, Shared = 15; // Shared: the book's sign for damage that is split between everybody hit
        var named = t["skill"].Values.OfType<Table>().Where(s => Int(s, "class") == 0 && Str(s, "name") != "").ToLookup(s => Str(s, "name"), s => Int(s, "ID"));
        var found = new SortedDictionary<int, SortedDictionary<int, Combat.Attack>>();
        var partings = new SortedDictionary<int, SortedDictionary<int, Combat.Attack>>();
        var lesser = new HashSet<int>();
        string HomeOf(int tid) => string.Join('\\', Str(Sub(t.GetValueOrDefault("npcs"), (long)tid), "category").Split('\\').Take(2));
        var there = (t.GetValueOrDefault("npcs") ?? []).Keys.OfType<long>().Select(n => (int)n).Where(n => Int(Sub(t["new_npcs"], (long)n), "prop_npc_org") is 15 or 16)
            .ToLookup(n => (Home: HomeOf(n), Name: Plain(Str(Sub(t["new_npcs"], (long)n), "prop_base_name"))));
        static string[] Words(string name) => Plain(name).Split(['：', '·', '—', '-', '、', '&'], StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        // "Somebody: skill" stands in the book, but the table of the skills mostly has the skill alone.
        int[] Meant(string name) => named[name].ToArray() is { Length: > 0 } whole ? whole : Words(name) is { Length: > 1 } words ? words.Reverse().Select(w => named[$"L(\"{w}\")"].ToArray()).FirstOrDefault(l => l.Length > 0) ?? [] : [];
        foreach (var boss in t["catalog_boss_list"].Values.OfType<Table>().OrderBy(b => Int(b, "ID")))
        {
            var book = Ints(Sub(boss, "skills")).Distinct().Select(k => Sub(t["catalog_skill_list"], (long)k)).OfType<Table>().ToArray();
            var lists = book.Select(k => Meant(Str(k, "name"))).Where(l => l.Length > 0).ToArray();
            if (lists.Length == 0) continue;
            int middle = lists.SelectMany(l => l).Distinct().MaxBy(x => (lists.Sum(l => l.Any(y => Math.Abs(y - x) <= Near) ? l.Length == 1 ? 3 : 2 : 0), -x));

            // "phase: skill" belongs to the phase that another entry announces.
            var phases = new Dictionary<string, double>();
            foreach (var k in book)
                if (Str(k, "name") is var n && n.IndexOf("【阶段转换】", StringComparison.Ordinal) is >= 0 and var i) phases[Plain(n[(i + 6)..])] = Below(Str(k, "desc")) is < 1 and var part ? part : 0.5;
            var tids = Ints(Sub(boss, "npcID")).Where(n => Sub(t["new_npcs"], (long)n) is not null).Distinct().ToArray();
            foreach (var k in book)
            {
                string name = Str(k, "name"), text = Str(k, "desc");
                string before = Plain(name).Split('：') is { Length: > 1 } parts ? parts[0] : "";
                double below = Math.Min(Below(text), phases.Where(p => p.Key.Length > 1 && (before == p.Key || text.Contains(p.Key + "阶段"))).Select(p => p.Value).DefaultIfEmpty(1).Min());
                var modes = Ints(Sub(k, "difficulty")).Where(m => m != 0).ToArray();
                bool shared = Ints(Sub(k, "feature")).Contains(Shared);
                int whom = Everybody().IsMatch(text) ? 2 : Anybody().IsMatch(text) ? 1 : 0;
                // Several bosses in one entry: the name says whose skill it is, before or behind it.
                string[] words = Words(name);
                var own = tids.Where(n => words.Length > 1 && Plain(Str(Sub(t["new_npcs"], (long)n), "prop_base_name")) is var full && (full == before || words.Contains(full))).ToArray();
                int[] helpers = own.Length > 0 || words.Length < 2 || tids.Length == 0 || HomeOf(tids[0]) is not { Length: > 0 } home ? [] : [.. words.SelectMany(w => there[(home, w)]).Distinct()];
                bool plain = helpers.Length > 0 && Ordinary().IsMatch(text), parting = helpers.Length > 0 && AtTheEnd().IsMatch(text);
                foreach (int id in (own.Length > 0 || helpers.Length > 0 ? Meant(name) : named[name]).Where(x => Math.Abs(x - middle) <= Near).Order())
                {
                    var s = Sub(t["skill"], (long)id)!;
                    int sing = Int(s, "sing_time"), launch = Int(s, "launch_time");
                    if (launch is <= 0 or > 8000 || sing is < 0 or > 5000) continue; // the longest ones are held up by a script of the original server
                    var effects = Ints(Sub(s, "ie_id")).Select(i => Sub(t["instant_effect"], (long)i)).OfType<Table>().ToArray();
                    var hits = effects.Where(e => Int(e, "effect_type") is >= 1 and <= 4 && Int(e, "IFF") == 1 && Num(e, "ratio1") > 0).ToArray();
                    double total = hits.Sum(e => Num(e, "ratio1"));
                    bool buffs = effects.Any(e => Enumerable.Range(1, 4).Any(i => Int(e, "addition_result" + i) == 2));
                    if (total <= 0 && !buffs) continue;
                    var areas = hits.Where(e => Int(e, "range_type") is 2 or 3 or 4 or 6).ToArray();
                    bool afar = whom == 1 && (areas.Length == 0 || Afar().IsMatch(text));
                    bool thrown = helpers.Length > 0 && hits.Any(e => Int(e, "effect_type") == 3 || Num(e, "fly_speed") is > 0 and < 20000); // 2 is a blow, 20000 stands for at once
                    double reach = whom > 0 || total <= 0 ? 2500 : areas.Length > 0 ? Math.Clamp(areas.Min(e => Num(e, "range_param1")) * 0.8, 150, 1200) : thrown ? 1200 : 300;
                    double worth = plain ? 1 : Math.Clamp(total, 0.6, helpers.Length > 0 ? 2 : 3.5);
                    double times = total <= 0 ? 0 : helpers.Length > 0 ? Math.Min(2, worth / total) : worth / total; // one with small shares may hit several times
                    var attack = new Combat.Attack(id, afar ? "ranged" : areas.Length > 0 ? "area" : "heavy", sing, sing + launch, reach, times, modes, below, whom, shared, 8000 + (int)(worth * 4000));
                    if (plain) attack = attack with { Kind = "basic", Rest = 0, Whom = 0, Reach = areas.Length > 0 || whom == 0 ? reach : thrown ? 1200 : 300 };
                    foreach (int tid in own.Length > 0 ? own : helpers.Length > 0 ? helpers : tids)
                    {
                        if (!can(Sub(t["new_npcs"], (long)tid)!, Str(s, "animation"))) continue;
                        if (helpers.Length > 0) lesser.Add(tid);
                        var of = parting ? partings : found;
                        var mine = of.TryGetValue(tid, out var m) ? m : of[tid] = [];
                        // The book has a line for each difficulty if the skill gets stronger.
                        mine[id] = mine.TryGetValue(id, out var same) ? same with { Modes = [.. same.Modes!.Union(modes)], Below = Math.Max(same.Below, below) } : attack;
                    }
                }
            }
        }
        foreach (var (tid, skills) in found)
        {
            // The book rarely says when a phase begins. Then the strongest skills are kept for the second half, our own rule.
            if (skills.Count >= 5 && skills.Values.All(a => a.Below == 1))
                foreach (var late in skills.Values.Where(a => a.Strength > 0).OrderByDescending(a => a.Rest).ThenBy(a => a.Skill).Take(skills.Count / 5).ToArray()) skills[late.Skill] = late with { Below = 0.5 };
            var first = usual.TryGetValue(tid, out var has) ? has[0] : null;
            if (skills.Values.FirstOrDefault(a => a.Kind == "basic") is { } normal) first = normal with { Modes = null };
            foreach (int other in skills.Values.Where(a => a.Kind == "basic").Select(a => a.Skill).ToArray()) skills.Remove(other);
            // A body without the usual moves takes its weakest skill for the current target.
            if (first is null && skills.Values.Where(a => a is { Whom: 0, Strength: > 0, Below: 1 }).OrderBy(a => a.Rest).FirstOrDefault() is { } weak) first = weak with { Kind = "basic", Rest = 0, Modes = null };
            // Too few skills of its own: the ones that fit its body stay.
            usual[tid] = [.. first is null ? Array.Empty<Combat.Attack>() : [first], .. skills.Values.Where(a => a.Skill != first?.Skill), .. skills.Count < 3 && has is not null ? has[1..] : []];
            if (first is null) usual.Remove(tid); // the plain attack does it
        }
        Program.Log($"{found.Count} bosses, helpers and enemies of dungeons with {found.Values.Sum(f => f.Count)} skills of the book, {found.Values.SelectMany(f => f.Values).Count(a => a.Below < 1)} of them for a later phase, {lesser.Count} helpers and enemies, {partings.Count} do something when they fall");
        return new(partings.ToDictionary(p => p.Key, p => p.Value.Values.ToArray()));

        static string Plain(string text) => text.Replace("L(\"", "").Replace("\")", "").Trim();
        static double Below(string text) => Threshold().Match(text) is { Success: true } m ? m.Groups[1].Success ? Math.Clamp(int.Parse(m.Groups[1].Value) / 100.0, 0.05, 0.95) : 0.5 : 1;
    }

    static void WriteBosses(Source from) => Write("bosses.json", BossContent(from), true);

    /// <summary>The bosses of the open world: which map, where and what they leave.</summary>
    static WorldBosses.File BossContent(Source from)
    {
        var npcs = from.Tables["new_npcs"];
        var all = new List<WorldBosses.Boss>();
        foreach (var b in from.Tables["world_boss"].Values.OfType<Table>().OrderBy(b => Int(b, "dwIndexTID")))
        {
            int map = Int(b, "dwSceneTID"), tid = Int(b, "dwNpcTID");
            if (!from.Maps.ContainsKey(map) || Sub(npcs, (long)tid) is not { } npc || Str(npc, "prop_base_name") is var name && name.Contains("废弃")) continue; // given up by the developers
            if (Str(b, "szMapLocation").Split('#') is not [var x, var y] || !float.TryParse(x, out float atX) || !float.TryParse(y, out float atY) || atX == 0 && atY == 0) continue;
            if (from.GroundOf(map)?.At(atX, atY) is not { } at) continue;
            // Two at one place took turns, only the first stands there.
            if (all.Exists(o => o.Map == map && Math.Abs(o.Place[0] - at[0]) + Math.Abs(o.Place[1] - at[1]) < 1500)) continue;
            var template = LookOf(npc).ToDictionary(f => f.Key, f => JsonSerializer.SerializeToElement(f.Value));
            all.Add(new(Int(b, "dwIndexTID"), tid, map, [at[0], at[1], at[2], 0], template, [.. GiftsIn(b).Where(g => !g.Rare).Select(g => g.Gift)],
                [.. GiftsIn(b).Where(g => g.Rare).Select(g => g.Gift)], Int(b, "dwMoney"),
                Int(b, "dwSchemeTID"), Int(npc, "prop_npc_progress"), Str(npc, "prop_base_name").Replace("L(\"", "").Replace("\")", "")));
        }
        var names = LocalNames(from, all.ToDictionary(b => b.Number, b => b.Name));
        all = [.. all.Select(b => b with { Name = names[b.Number] is [_, { Length: > 0 } english, ..] ? english : b.Name })];
        var wanted = Bounties(from.Tables).ToArray();
        Program.Log($"{all.Count} bosses in the open world, {wanted.Length} with a bounty");
        return new([.. all], wanted, [.. (Sub(Sub(from.Tables["collection"], (long)WorldBosses.Seal), "hierarchy") ?? []).OrderBy(l => Convert.ToInt32(l.Key)).Select(l => Int((Table)l.Value!, "exp_demand"))]);
    }

    /// <summary>
    /// The bosses the map of the client marks. It knows them by the name they have in its table. The table also has a list of what they give when defeated again,
    /// but it is the same for all of them.
    /// </summary>
    static IEnumerable<WorldBosses.Bounty> Bounties(Dictionary<string, Table> t) =>
        from map in t["chiyujinling_bosses"]
        from boss in (map.Value as Table) ?? []
        let b = boss.Value as Table
        where b is not null
        orderby Int(b, "dwBossTID")
        let at = Sub(b, "posBoss")
        select new WorldBosses.Bounty(int.Parse(map.Key.ToString()!), Int(b, "dwBossTID"), Int(b, "nBossType"), boss.Key.ToString()!, (int)Num(Sub(b, "tBossLevel"), 1L),
            [(float)Num(at, 1L), (float)Num(at, 2L), (float)Num(at, 3L), (float)((Num(at, 4L) + 360) % 360)],
            [.. (Sub(Sub(b, "tCoreRewardItems"), 1L) ?? []).Values.OfType<Table>().Select(i => new WorldBosses.Gift(Int(i, "nItemType") << 24 | Int(i, "dwItemPID"), Int(i, "nItemNum")))],
            (int)Num(Sub(b, "tCoreRewardRepuExp"), 1L), (int)Num(Sub(b, "tCoreRewardChiyuExp"), 1L));

    /// <summary>"class_item;count;..." separated by #. The first list is for everybody, the second one the client shows apart: the rare finds.</summary>
    static IEnumerable<(WorldBosses.Gift Gift, bool Rare)> GiftsIn(Table boss) => new[] { "tRewardItem1", "tRewardItem2" }.SelectMany(f => Str(boss, f).Split('#', StringSplitOptions.RemoveEmptyEntries)
        .Select(g => g.Split('_', ';')).Where(g => g.Length >= 3).Select(g => (new WorldBosses.Gift(int.Parse(g[0]) << 24 | int.Parse(g[1]), int.Parse(g[2])), f == "tRewardItem2")));
}
