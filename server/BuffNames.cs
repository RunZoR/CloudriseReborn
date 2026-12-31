namespace CloudriseReborn;

/// <summary>What the game calls its buffs and says about them, for the search of an administrator. Read when somebody looks for one, a fight does not need it.</summary>
static class BuffNames
{
    /// <param name="Names">Chinese, English and German, as far as the client has them.</param>
    /// <param name="Says">Its description in English and German.</param>
    /// <param name="Harms">It is a bad one.</param>
    /// <param name="Kind">What it does, for those no skill gives. The others are in <see cref="Combat"/>.</param>
    public sealed record Entry(string[] Names, string[] Says, bool Harms, Combat.Buff? Kind = null)
    {
        public string Name => Names is [var chinese, var english, ..] ? english.Length > 0 ? english : chinese : "";
    }

    static readonly Lazy<Dictionary<int, Entry>> All = new(() => Content.Load<Dictionary<int, Entry>>("buffs.json"));

    public static Entry? Of(int tid) => All.Value.GetValueOrDefault(tid);

    /// <summary>What a buff does, also one no skill gives.</summary>
    public static Combat.Buff? KindOf(int tid) => Buffs.KindOf(tid) ?? Of(tid)?.Kind;

    /// <summary>Buffs with all of these words in one of their names, those that fit best first, or the one with this number. And how many there are.</summary>
    public static (int[] Best, int All) Find(string text, int most) => int.TryParse(text.Trim(), out int tid)
        ? Of(tid) is null ? ([], 0) : ([tid], 1) : Goods.Ranked(All.Value.Select(b => (b.Key, b.Value.Names)), text, most);
}
