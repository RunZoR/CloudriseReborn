namespace CloudriseReborn;

/// <summary>
/// Pieces of equipment that belong together: whoever wears enough of a set gets something more. Not to be confused with the sets a player puts together (<see cref="Bag.WearSet"/>).
/// The client counts them with share/item_logic/equip_common and modules/item/equip and shows the result in the hint of each piece, this follows the same rules.
/// </summary>
static class Suites
{
    /// <summary>What a number of pieces gives: for each property its size from each level of equipment on, as pairs in rising order.</summary>
    public sealed record Bonus(int Pieces, Dictionary<string, double[][]> Gives);
    /// <summary>Pieces: which set each one belongs to. Passives: whose program does what a special property says.</summary>
    public sealed record File(Dictionary<int, int> Pieces, Dictionary<int, Bonus[]> Sets, Dictionary<string, int> Passives);

    public const string FileName = "suites.json", Special = "prop_num_suite_";
    /// <summary>The hint of every special property says that it does nothing from the last great step of the levels on, level 73 in the client.</summary>
    public const int FadesAt = 109;

    static readonly Lazy<File> _file = new(() => Content.Load<File>(FileName));
    public static File Data => _file.Value;
    public static int Of(int tid) => Data.Pieces.GetValueOrDefault(tid);

    /// <summary>The size at a level of equipment.</summary>
    public static double At(double[][] steps, int level) => steps.LastOrDefault(s => s[0] <= level)?[1] ?? 0;

    /// <summary>
    /// What the worn pieces give together, by the name of the property. The size goes by their average level, rounded down. The same piece twice counts twice, as in the client.
    /// Most: no piece counts for more than one of this level, 0 for no limit.
    /// </summary>
    public static Dictionary<string, double> Gains(IEnumerable<int> worn, int most = 0)
    {
        var sum = new Dictionary<string, double>();
        foreach (var set in worn.Where(t => Of(t) != 0).GroupBy(Of))
        {
            int count = set.Count(), level = set.Sum(t => Math.Min(Equips.Of(t)?.Level ?? 0, most > 0 ? most : int.MaxValue)) / count;
            foreach (var bonus in Data.Sets.GetValueOrDefault(set.Key, []).Where(b => b.Pieces <= count))
                foreach (var (prop, steps) in bonus.Gives)
                    if (At(steps, level) is not 0 and var value) sum[prop] = sum.GetValueOrDefault(prop) + value;
        }
        return sum;
    }

    /// <summary>The passives behind the special properties, for a character of this level.</summary>
    public static int[] PassivesOf(IReadOnlyDictionary<string, double> gains, int level) =>
        level >= FadesAt ? [] : [.. gains.Keys.Select(p => Data.Passives.GetValueOrDefault(p)).Where(p => p != 0).Order()];
}
