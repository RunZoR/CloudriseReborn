using System.Text.RegularExpressions;

namespace CloudriseReborn;

using Table = Dictionary<object, object?>;

/// <summary>The lessons of the classes, from the client's table "lesson".</summary>
static partial class Content
{
    static void WriteLessons(Source from) => Write("lessons.json", LessonContent(from), true);

    // Words of the goals that tell how a step is counted
    const string Interrupts = "打断", BreaksShell = "击破.*金身", SecondMastery = "切换至第二专精", UntilDefeat = "直到击败", Withstands = "抵挡|承受|格挡|免疫蓬蓬|闪避蓬蓬",
        InOrder = "依次", OneOf = "或", After = "过程中|后，", During = @"\[skill:\d+\](状态下|蓄力过程中|后，)", FoeName = "蓬蓬", FriendName = "昆昆", BigName = "呱大桩", PostName = "木桩", Healing = "治疗", Several = "多个|分身|小怪|扩散|小木桩|其他";

    /// <summary>
    /// Which skills count was only on the original server. The goal names them by number or by name, otherwise all count that the lesson leaves on the bar. Lessons for everybody
    /// (vocation -1) need a group played by the server and are left out.
    /// </summary>
    static object LessonContent(Source from)
    {
        var t = from.Tables;
        string NameOf(int skill) => Unwrapped(Str(Sub(t["skill"], (long)skill), "name"));
        var named = t["skill"].Where(s => s.Key is long id && id / 1_000_000 == 1 && s.Value is Table).Select(s => (Id: (int)(long)s.Key, Name: Unwrapped(Str((Table)s.Value!, "name"))))
            .Where(s => s.Name != "").ToLookup(s => (s.Id / 10_000, s.Name), s => s.Id); // class and name
        // A skill has several numbers: the parts of a combo and what the talents make of it. The first three digits after the 1 begin with the class.
        int[] Same(int skill) => [.. Enumerable.Range(skill / 10_000 - skill / 10_000 % 10, 10).SelectMany(c => named[(c, NameOf(skill))]).Append(skill).Distinct().Order()];
        static int Item(string code) => code.Split('_') is [var g, var n] && int.TryParse(g, out int a) && int.TryParse(n, out int b) ? a << 24 | b : 0;
        Lessons.Gift[] Gifts(Table? r) => [.. (r?.Values.OfType<Table>() ?? []).Select(g => new Lessons.Gift(Item(Str(g, 1L)), (int)Num(g, 2L))).Where(g => g.Item != 0 && g.Count > 0)];
        static IEnumerable<Table> InTurn(Table? list) => (list ?? []).Where(e => e.Key is long && e.Value is Table).OrderBy(e => (long)e.Key).Select(e => (Table)e.Value!);

        var lessons = new SortedDictionary<int, Lessons.Lesson>();
        var prizes = new List<Lessons.Prize>();
        foreach (var (key, value) in t["lesson"])
        {
            if (key is not long index || index < 1 || value is not Table groups) continue;
            int vocation = (int)index - 1;
            foreach (var (which, content) in groups)
            {
                if (which is not long group || content is not Table list) continue;
                if (Sub(list, "tClassReward") is { } prize && Int(prize, "nTargetCount") > 0) prizes.Add(new(vocation, (int)group, Int(prize, "nTargetCount"), Gifts(Sub(prize, "tRewards"))));
                foreach (var l in InTurn(list))
                {
                    int id = Int(l, "dwLessonTID");
                    var taught = InTurn(Sub(l, "tSkill")).Select(s => Str(s, "szSkillTID") is { Length: > 0 } text ? text : Num(s, "szSkillTID").ToString("0")).Where(s => int.TryParse(s, out _)).Select(int.Parse).Where(s => s > 0).ToArray();
                    bool heals = group == 3 && Unwrapped(Str(l, "szName")).Contains(Healing, StringComparison.Ordinal);
                    var steps = InTurn(Sub(l, "tStep")).Select(s => StepOf(s, taught, heals)).ToArray();
                    if (id > 0 && steps.Length > 0) lessons[id] = new(id, vocation, (int)group, Int(l, "nLimitLv"), Int(l, "nLimitLesson"), steps, Gifts(Sub(l, "tRewards")));
                }
            }
        }

        Lessons.Step StepOf(Table s, int[] taught, bool heals)
        {
            string goal = Unwrapped(Str(s, "szTargetDescription"));
            bool Says(string words) => Regex.IsMatch(goal, words);
            string kind = Says(BreaksShell) ? Lessons.Shell : Says(Interrupts) ? Lessons.Interrupt : Says(SecondMastery) ? Lessons.Mastery
                : Says(UntilDefeat) ? Lessons.Rescue : Says(Withstands) ? Lessons.Guard : Lessons.Use;
            var white = Ints(Sub(s, "tSkillWhiteList")).Where(n => n > 0).ToArray();
            int[] linked = [.. Regex.Matches(goal, @"\[skill:(\d+)\]").Select(m => int.Parse(m.Groups[1].Value))];
            // Up to the point of a name: the goal says "X", the skill is called "X·Y".
            int[] Named(int[] those) => [.. those.Where(n => NameOf(n).Split('·')[0] is { Length: > 1 } name && goal.Contains(name, StringComparison.Ordinal))];
            int[] skills = kind is Lessons.Shell or Lessons.Interrupt or Lessons.Mastery || Says(BigName) ? []
                : kind == Lessons.Rescue ? white
                : linked.Length == 1 && Says(During) && white.Except(linked).ToArray() is { Length: > 0 } others ? others // while that one lasts another is used
                : linked.Length > 0 ? Says(OneOf) ? linked : [Says(After) ? linked[^1] : linked[0]]
                : Named(white) is { Length: > 0 } a ? a : white.Length > 0 ? white : Named(taught) is { Length: > 0 } b ? b : taught;
            int count = kind == Lessons.Rescue ? Lessons.RescueHeals : Math.Max(1, Int(s, "nTargetCount"));
            int figure = kind is Lessons.Shell or Lessons.Interrupt or Lessons.Guard || Says(FoeName) || Says(Several) && !Says(PostName) ? Lessons.Foe
                : Says(FriendName) ? Lessons.Friend : Says(BigName) ? Lessons.BigPost : heals ? Lessons.HealingPost : Lessons.Post;
            return new(count, kind, [.. skills.Select(Same).DistinctBy(g => g[0])], Says(InOrder), kind == Lessons.Rescue ? Lessons.Friend : figure, Says(Several) ? 3 : 1);
        }

        var figures = new SortedDictionary<int, Dictionary<string, object?>>();
        foreach (int tid in (int[])[Lessons.Foe, Lessons.Friend, Lessons.Post, Lessons.HealingPost, Lessons.BigPost])
            if (Sub(t["new_npcs"], (long)tid) is { } n)
                figures[tid] = new() { ["prop_base_model_id"] = Str(n, "prop_base_model_id"), ["prop_npc_race"] = Int(n, "prop_npc_race"), ["prop_npc_org"] = Int(n, "prop_npc_org"),
                    ["prop_base_name"] = Str(n, "prop_base_name"), ["prop_npc_title"] = Str(n, "prop_npc_title") };
        Program.Log($"{lessons.Count} lessons of the classes, {lessons.Values.Sum(l => l.Steps.Length)} steps");
        return new { Lessons = lessons.Values, Prizes = prizes.OrderBy(p => (p.Vocation, p.Group)), Figures = figures };
    }
}
