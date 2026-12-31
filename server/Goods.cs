namespace CloudriseReborn;

/// <summary>What the search of the auction house needs to know about an item: its names, its quality and its kind.</summary>
static class Goods
{
    /// <summary>Codes: every kind of item there is, as (type &lt;&lt; 8 | class), in order. The client numbers them like this, from 1.</summary>
    public sealed record File(int[] Codes, Dictionary<int, int[]> Items, Dictionary<int, string[]> Names);

    static readonly File Data = Content.Load<File>("auction.json");
    static readonly Dictionary<int, int> Numbers = Data.Codes.Index().ToDictionary(c => c.Item, c => c.Index + 1);

    public static int QualityOf(int tid) => Data.Items.GetValueOrDefault(tid) is [_, var q] ? q : 0;
    /// <summary>Chinese, English and German, as far as the client has them.</summary>
    public static string[] NamesOf(int tid) => Data.Names.GetValueOrDefault(tid, []);
    /// <summary>The English name for letters and sorting.</summary>
    public static string NameOf(int tid) => NamesOf(tid) is [var chinese, var english, ..] ? english.Length > 0 ? english : chinese : $"Item {tid}";

    /// <summary>Items with all of these words in one of their names, those that fit best first, and how many there are.</summary>
    public static (int[] Best, int All) Find(string text, int most) => Ranked(Data.Names.Where(n => Items.Of(n.Key) is not null).Select(n => (n.Key, n.Value)), text, most);

    /// <summary>The same for anything that has a number and names in several languages.</summary>
    public static (int[] Best, int All) Ranked(IEnumerable<(int Id, string[] Names)> all, string text, int most)
    {
        var words = text.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (words.Length == 0) return ([], 0);
        string whole = string.Join(' ', words);
        const StringComparison Alike = StringComparison.OrdinalIgnoreCase;
        var found = all.Select(n => (n.Id, Name: n.Names.Where(name => words.All(w => name.Contains(w, Alike))).OrderBy(name => name.Length).FirstOrDefault())).Where(n => n.Name is not null).ToArray();
        return ([.. found.OrderBy(n => n.Name!.Equals(whole, Alike) ? 0 : n.Name.StartsWith(whole, Alike) ? 1 : n.Name.Contains(whole, Alike) ? 2 : 3).ThenBy(n => n.Name!.Length).ThenBy(n => n.Id).Take(most).Select(n => n.Id)], found.Length);
    }

    /// <summary>
    /// Whether the kind of the item is among the chosen ones. The client sends one bit for each kind, in four numbers of 64 bits; all of them set means everything.
    /// </summary>
    public static bool In(int tid, long[] types)
    {
        if (types.Length == 0 || types.All(t => t == -1)) return true;
        if (Data.Items.GetValueOrDefault(tid) is not [var klass, _] || !Numbers.TryGetValue(tid >> 24 << 8 | klass, out int number)) return false;
        return number / 64 < types.Length && (types[number / 64] & 1L << number % 64) != 0;
    }
}
