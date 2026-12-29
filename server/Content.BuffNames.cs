using System.Text.RegularExpressions;
using Table = System.Collections.Generic.Dictionary<object, object?>;

namespace CloudriseReborn;

static partial class Content
{
    /// <summary>What the game calls its buffs and says about them, for whoever wants to give one by hand. A fight does not need this file.</summary>
    static void WriteBuffNames(Source from)
    {
        var rows = from.Tables["buff"].Values.OfType<Table>().Where(b => Int(b, "ID") > 0 && Str(b, "name") != "").DistinctBy(b => Int(b, "ID")).ToDictionary(b => Int(b, "ID"));
        // The words of both kinds at once, reading the file of a language takes a while. The descriptions have the numbers below 0.
        var words = LocalNames(from, rows.Select(b => (b.Key, Text: Plain(Str(b.Value, "name")))).Concat(rows.Select(b => (Key: -b.Key, Text: Plain(Str(b.Value, "description"))))).Where(w => w.Text != "").ToDictionary(w => w.Key, w => w.Text));
        Write("buffs.json", new SortedDictionary<int, BuffNames.Entry>(rows.ToDictionary(b => b.Key, b => new BuffNames.Entry([.. words[b.Key].Select(Readable)], [.. words.GetValueOrDefault(-b.Key, []).Skip(1).Select(Readable)],
            Int(b.Value, "logic_buff_or_debuff") == 2, from.OtherBuffs.GetValueOrDefault(b.Key)))), true);
        Program.Log($"Names of buffs: {rows.Count}, {from.OtherBuffs.Count} of them no skill gives");
    }

    /// <summary>A text of the client without the marks for colours and pictures.</summary>
    static string Readable(string text) => Spaces().Replace(Marks().Replace(text, " "), " ").Trim();
    [GeneratedRegex(@"\[/?[a-z_]+[^\]]*\]|<[^>]*>|\\n|\\")] private static partial Regex Marks();
    [GeneratedRegex(@"\s+")] private static partial Regex Spaces();
}
