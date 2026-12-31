using System.Text;
using System.Text.RegularExpressions;

namespace CloudriseReborn;

using Table = Dictionary<object, object?>;

static partial class Content
{
    /// <summary>What an attack is worth in blows of the enemy, and how strong the skills of this kind usually are in the table.</summary>
    static readonly (string Kind, string[] Names, double Worth, double Usual)[] AttackKinds =
    [
        ("ranged", ["远程普攻", "远程强力"], 1.2, 1.2), // before the basic one, its name contains the other
        ("basic", ["普攻"], 1, 1.1),
        ("heavy", ["近战强力", "重击"], 2, 2),
        ("area", ["近战范围"], 1.6, 1.6),
        ("combo", ["近战连击"], 2.6, 3),
    ];
    const string Elements = "火水冰木金土雷";

    [GeneratedRegex("""action_cache_path="characters/([^/"]+)/actions" action_cache_name="([^"]+)\x22""", RegexOptions.CultureInvariant)]
    private static partial Regex ActionName();

    /// <summary>
    /// Which skills an enemy fights with. No table says so, but the client shows a skill only on a body that has its animation. Those are named after a
    /// style and a kind, such as "A3体术_普攻", with the kind of the weapon behind it (combat/default/skill_default). So everyone gets the skills
    /// of one style that body and weapon have the moves for. How many, and which of several equal ones, is our own choice.
    /// </summary>
    static SortedDictionary<int, Combat.Attack[]> AttackContent(Source from, IEnumerable<int> tids)
    {
        var t = from.Tables;
        var moves = new Dictionary<string, HashSet<string>>(StringComparer.OrdinalIgnoreCase); // the tables write some bodies differently
        foreach (Match m in ActionName().Matches(Encoding.UTF8.GetString(from.Archive.Read("asset/action.act"))))
            (moves.TryGetValue(m.Groups[1].Value, out var set) ? set : moves[m.Groups[1].Value] = []).Add(m.Groups[2].Value);

        var skills = new List<(string Style, string Animation, Combat.Attack Attack, double Off)>();
        foreach (var s in t["skill"].Values.OfType<Table>())
        {
            string animation = Str(s, "animation");
            int cut = animation.IndexOf('_'), sing = Int(s, "sing_time"), launch = Int(s, "launch_time");
            if (Int(s, "class") != 0 || cut <= 0 || launch is <= 0 or > 6000 || sing is < 0 or > 3000 || Str(s, "name").Contains("测试")) continue; // tests of the developers
            var (kind, _, worth, usual) = AttackKinds.FirstOrDefault(k => k.Names.Contains(animation[(cut + 1)..]));
            if (kind is null) continue;
            var hits = Ints(Sub(s, "ie_id")).Select(i => Sub(t["instant_effect"], (long)i)).OfType<Table>()
                .Where(e => Int(e, "effect_type") is >= 1 and <= 4 && Int(e, "IFF") == 1 && Num(e, "ratio1") > 0).ToArray();
            if (hits.Length == 0) continue;
            double total = hits.Sum(e => Num(e, "ratio1"));
            double reach = kind == "ranged" ? 1200 : hits.Any(e => Int(e, "range_type") is 2 or 3 or 4) ? Math.Clamp(hits.Where(e => Int(e, "range_type") is 2 or 3 or 4).Min(e => Num(e, "range_param1")) * 0.8, 150, 400) : 250;
            skills.Add((animation[..cut], animation, new(Int(s, "ID"), kind, sing, sing + launch, reach, worth / total), Math.Abs(total - usual)));
        }
        skills.Sort((a, b) => (a.Off, a.Attack.Skill).CompareTo((b.Off, b.Attack.Skill)));

        var all = new SortedDictionary<int, Combat.Attack[]>();
        // Some have no skeleton in the table: then the model itself, the beginning of its name, or a human.
        string BodyOf(Table npc)
        {
            string model = Str(npc, "prop_base_model_id"), known = Str(Sub(t["model_avatar_configs"], model), "skel_name");
            if (moves.ContainsKey(model)) return model;
            if (known.Length > 0) return known;
            if (model.LastIndexOf('_') is > 3 and var end && moves.ContainsKey(model[..end])) return model[..end];
            bool armed = Str(npc, "prop_npc_weapon_left") + Str(npc, "prop_npc_weapon_right") != ""; // then it is a human
            return model.StartsWith("mj") || armed && model.StartsWith('m') ? "male" : model.StartsWith("fj") || armed && model.StartsWith('f') ? "female" : "";
        }
        // With one weapon in each hand the client asks for the left one.
        string WeaponOf(Table npc) => Str(Sub(t["weapon_avatar_configs"], Str(npc, "prop_npc_weapon_left") is { Length: > 0 } left ? left : Str(npc, "prop_npc_weapon_right")), "weapon_type") is { Length: > 0 } type ? "_" + type : "";
        Func<string, bool>? MovesOf(Table npc)
        {
            if (!moves.TryGetValue(BodyOf(npc), out var has)) return null;
            string weapon = WeaponOf(npc);
            return a => has.Contains(a + "a" + weapon + "_c") || has.Contains(a + weapon + "_a") || has.Contains(a + weapon + "_c") || has.Contains(a + weapon)
                || has.Contains(a + "_a") || has.Contains(a + "_c") || has.Contains(a);
        }
        foreach (int tid in tids.Distinct())
        {
            if (Sub(t["new_npcs"], (long)tid) is not { } npc || MovesOf(npc) is not { } Can) continue;
            string name = Str(npc, "prop_base_name");
            // Styles of the open world first, those made for one boss last. The element in a name decides between equal ones.
            var style = skills.Where(s => Can(s.Animation)).GroupBy(s => s.Style)
                .OrderByDescending(g => g.Any(s => s.Attack.Kind == "basic")).ThenByDescending(g => g.Key.Any(ch => Elements.Contains(ch) && name.Contains(ch)))
                .ThenByDescending(g => g.Key.StartsWith("A3") ? 2 : g.Key.StartsWith("OB") ? 1 : 0).ThenByDescending(g => g.Select(s => s.Attack.Kind).Distinct().Count()).ThenBy(g => g.Key, StringComparer.Ordinal).FirstOrDefault();
            if (style is null) continue;
            var best = style.GroupBy(s => s.Attack.Kind).Select(g => g.First().Attack).OrderBy(a => Array.FindIndex(AttackKinds, k => k.Kind == a.Kind)).ToList();
            var first = best.Find(a => a.Kind == "basic") ?? best[0];
            best.Remove(first);
            int more = Str(npc, "prop_npc_intensity") switch { "BOSS" => best.Count, "精英" => 2, _ => 1 };
            all[tid] = [first, .. Enumerable.Range(0, Math.Min(more, best.Count)).Select(i => best[(tid + i) % best.Count])];
        }
        // The steps have the weapon behind their name or nothing, the other endings belong to skills.
        from.Steps = Optional("The steps of the enemies", from.Steps, () => StepContent(t["new_npcs"], t["monster_action"], tids, npc => moves.TryGetValue(BodyOf(npc), out var has) ? name => has.Contains(name) || WeaponOf(npc) is { Length: > 0 } weapon && has.Contains(name + weapon) : null));
        from.Partings = AddBosses(t, all, (npc, animation) => animation != "" && moves.TryGetValue(BodyOf(npc), out var has) && has.Any(m => m == animation || m.StartsWith(animation + "_", StringComparison.Ordinal)));
        Program.Log($"{all.Count} of {tids.Distinct().Count()} enemies with attacks of their own, {all.Values.SelectMany(a => a).Select(a => a.Skill).Distinct().Count()} different skills");
        return all;
    }
}
