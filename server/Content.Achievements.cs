using System.Globalization;
using System.Text.RegularExpressions;

namespace CloudriseReborn;

using Table = Dictionary<object, object?>;

/// <summary>What the achievements of the client wait for, see <see cref="Achievements"/>.</summary>
static partial class Content
{
    /// <summary>
    /// The table names quests, places, enemies, dungeons and other achievements itself. Some more only say in a plain sentence what they want. Whoever asks for more than that sentence ("without being hit by it") waits for a
    /// script of the original server: it stays open, so that nobody gets one he has not earned.
    /// </summary>
    static void WriteAchievements(Source from) => Write(Achievements.FileName, Optional<SortedDictionary<int, Achievements.Deed>>("The achievements", [], () =>
    {
        const int Released = 2119; // the client leaves out what belongs to a later version
        var t = from.Tables;
        var folders = t["achieve_tree"].Values.OfType<Table>().ToLookup(f => (Int(f, "parent_id"), Int(f, "child_id")), f => Unwrapped(Str(f, "name")));
        var maps = t["scene"].Where(s => s is { Key: long, Value: Table }).Select(s => (Map: (int)(long)s.Key, Name: Unwrapped(Str((Table)s.Value!, "name")))).Where(s => s.Name.Length > 1).ToLookup(s => s.Name, s => s.Map);
        // A number of an area counts from one again in every layer of a map
        var areas = (t.GetValueOrDefault("areas")?.Values.OfType<Table>() ?? []).ToLookup(a => (Int(a, "map_id"), Int(a, "layer"), Int(a, "area_id")));
        // A cave with a picture of its own lies apart from the rest of its map
        var pictures = (t.GetValueOrDefault("submaps")?.Values.OfType<Table>() ?? []).Where(s => Int(s, "submap_id") > 0).ToLookup(s => (Int(s, "map_id"), Int(s, "submap_id")), s => PictureOf(Str(s, "mapResoure")));
        var deeds = new SortedDictionary<int, Achievements.Deed>();
        foreach (var a in t["achieve_list"].Values.OfType<Table>())
        {
            if (Int(a, "version_num") > Released || a.GetValueOrDefault("is_extinct") is true) continue;
            int id = Int(a, "ID");
            var keys = new List<string>();
            float[]? place = null, room = null;
            if (Int(a, "finish_quest_tid") is > 0 and var quest) keys.Add(Achievements.Quest(quest));
            if (Int(a, "kill_monster_tid") is > 0 and var enemy) keys.Add(Achievements.Enemy(enemy));
            if (Int(a, "finish_pub_quest_tid") is > 0 and var list) keys.Add(Achievements.Dungeon(list / 10, list % 10)); // Dungeons.Mode.List
            if (Int(a, "enter_scene_tid") is > 0 and var map)
            {
                if (Int(a, "enter_area_id") is > 0 and var number && areas[(map, Int(a, "enter_layer_id"), number)].FirstOrDefault() is { } area)
                {
                    place = MiddleOf(Str(area, "centerPoint"));
                    if (place is null && Int(area, "submap_id") is > 0 and var own) room = pictures[(map, own)].FirstOrDefault(p => p is not null);
                }
                if (place is not null || room is not null || Int(a, "enter_area_id") <= 0) keys.Add(Achievements.Place(map));
            }
            var parts = Ints(Sub(a, "child_achieves"));
            if (Regex.Match(Unwrapped(Str(a, "achieve_desc")), "^完成一次(.+)分类下的制作$") is { Success: true } craft && Array.IndexOf(Kinds, craft.Groups[1].Value) is >= 0 and var kind)
                keys.AddRange(t["recipe"].Values.OfType<Table>().Where(r => Int(r, "klass") == kind + 1).Select(r => Achievements.Made(Int(r, "ID"))));
            if (keys.Count == 0 && parts.Length == 0) keys.AddRange(SaidIn(Unwrapped(Str(a, "achieve_desc")), folders[(Int(a, "class1"), Int(a, "class2"))].FirstOrDefault() ?? "", name => MapsCalled(maps, name)));
            if (Achievements.Counters.TryGetValue(id, out string? counter)) keys = [counter];
            var classes = Ints(Sub(a, "limit_vocation"));
            deeds[id] = new([.. keys.Distinct()], Math.Max(1, (int)Math.Min(int.MaxValue, Num(a, "target_total"))), Int(a, "achieve_point"), classes.Length == 0 ? -1 : classes.Aggregate(0, (all, c) => all | 1 << c), parts,
                Int(a, "child_type") == 2, Int(a, "reward_title"), [.. (Sub(a, "reward_item") ?? []).Values.OfType<Table>().Select(g => (int[])[Int(g, "reward_item_tid"), Math.Max(1, Int(g, "reward_item_count"))]).Where(g => g[0] > 0)],
                place, a.GetValueOrDefault("is_hide") is not true, room);
        }
        // What nothing can ever count only takes room, unless it is a part of something else.
        var used = deeds.Values.SelectMany(d => d.Parts).ToHashSet();
        foreach (int id in deeds.Where(d => d.Value is { Keys: [], Parts: [] } && !used.Contains(d.Key)).Select(d => d.Key).ToArray()) deeds.Remove(id);
        Program.Log($"{deeds.Count} achievements the server can follow, {deeds.Values.Count(d => d is { Shown: true, Keys.Length: > 0 })} of those shown count by themselves");
        return deeds;
    }));

    /// <summary>"x#y", null for an area whose middle the client leaves at zero.</summary>
    internal static float[]? MiddleOf(string point) => point.Split('#') is [var x, var y] && float.TryParse(x, CultureInfo.InvariantCulture, out float at) && float.TryParse(y, CultureInfo.InvariantCulture, out float to)
        && (at != 0 || to != 0) ? [at, to] : null;

    /// <summary>Left, top, width and height of a picture of a map, which its name carries: "m60_-153972_-35333_49302_27732_01".</summary>
    internal static float[]? PictureOf(string name)
    {
        float[] at = [.. name.Split('_').Skip(1).Take(4).Select(n => float.TryParse(n, CultureInfo.InvariantCulture, out float v) ? v : float.NaN)];
        return at.Length == 4 && !at.Any(float.IsNaN) && at[2] > 0 && at[3] > 0 ? at : null;
    }

    /// <summary>The maps a sentence means. It calls three of them shorter than their own table does ("长安城" for "长安城区"). What follows a dot, a dash or a bracket is another version of a map.</summary>
    internal static IEnumerable<int> MapsCalled(ILookup<string, int> maps, string name) => maps.Contains(name) ? maps[name]
        : maps.Where(m => m.Key.StartsWith(name, StringComparison.Ordinal) && m.Key.IndexOfAny(['·', '-', '（', '('], name.Length) < 0).ToArray() is [var only] ? only : [];

    /// <summary>The kinds of recipes in the order of the client (addons/ItemBase/ItemTipsEffect).</summary>
    static readonly string[] Kinds = ["铸造", "制衣", "炼器", "炼符", "炼丹", "百工", "归元灵气", "凝练灵石", "残卷", "食谱"];

    /// <summary>The sentences the server understands. The difficulties are those of <see cref="Dungeons.Mode.Names"/>.</summary>
    static IEnumerable<string> SaidIn(string text, string folder, Func<string, IEnumerable<int>> mapsCalled)
    {
        text = text.Trim().TrimEnd('。', '！', '!');
        if (Regex.Match(text, "^第一次(?:到达|达到|到)(.+)$") is { Success: true } first) return mapsCalled(first.Groups[1].Value).Select(Achievements.Place);
        if (Regex.Match(text, "^(?:在)?(体验|历程|普通|困难|豪侠)(?:难度|模式)(?:下|中)?[，,]?(?:在(.+?)(?:下|中)?)?(?:击败|战胜|消灭)([^，,、的]+)$") is { Success: true } fight)
            return [Achievements.Fight(Array.IndexOf(Dungeons.Mode.Names, fight.Groups[1].Value), fight.Groups[2].Success ? fight.Groups[2].Value : folder, fight.Groups[3].Value)];
        if (Regex.Match(text, "^将一件装备强化到(\\d+)级$") is { Success: true } hard) return [Achievements.Strengthened(int.Parse(hard.Groups[1].Value))];
        if (Regex.Match(text, "^仙府达到等级(\\d+)$") is { Success: true } home) return [Achievements.Home(int.Parse(home.Groups[1].Value))];
        if (Regex.IsMatch(text, "^采集\\d+次$")) return [Achievements.Gathering];
        if (Regex.Match(text, "^采集(\\D+?)\\d+次$") is { Success: true } picked) return [Achievements.Gathered(picked.Groups[1].Value)];
        if (Regex.Match(text, "^累计通过采集获得\\d+个(.+)$") is { Success: true } won) return [Achievements.Harvest(won.Groups[1].Value)];
        return text switch
        {
            "获得一种坐骑" or "获得至少三种坐骑" or "获得至少八种坐骑" => [Achievements.Mounts],
            "拥有仙府" => [Achievements.Home(1)],
            "第一次使用世界频道" => [Achievements.WorldChannel],
            "第一次结识一个玩家" => [Achievements.Friend],
            "每日签到获得“吉运”" => [Achievements.Fortune],
            _ => [],
        };
    }
}
