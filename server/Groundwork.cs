namespace CloudriseReborn;

/// <summary>
/// The passives everybody has with a way of fighting. The skill book does not show them. The original gave them when the way of fighting was chosen (combat/server/mastery, OnMasteryLoaded):
/// they say how fast the energy comes back, which skills mastery makes stronger, how much more threat a tank makes, and how the last version balanced the classes against each other.
/// Nothing in here reads a file: the export asks for these numbers before there are any.
/// </summary>
static class Groundwork
{
    /// <summary>For everybody: more or less attack outside of PvP by class.</summary>
    const int Everybody = 7;
    /// <summary>What comes with being a tank, a healer or one who does damage. Rovers (class 2, second way) have one of their own.</summary>
    const int Tank = 2, Healer = 3, Fighter = 4, Rover = 6;

    // By class: both ways, the first one, the second one. Left out are those for the client alone (rain on the picture, what the group gets from whom) and for the points of murderers.
    static readonly Dictionary<int, int[][]> ByClass = new()
    {
        [0] = [[19, 1011003], [1011001, Fighter], [1011002, Tank]],
        [1] = [[1021003], [1021001, Fighter], [1021002, Tank]],
        [2] = [[1031003], [1031001, Fighter], [1031002, Rover]],
        [3] = [[1041003], [1041001, Fighter], [1041002, Healer]],
        [4] = [[1051003], [1051001, Fighter], [1051002, Healer]],
        [5] = [[1061003], [1061001, Fighter, 11], [1061002, Healer, 14]],
        [6] = [[1071003], [1071001, Fighter], [1071002, Tank]],
        [7] = [[1081003], [1081001, Fighter], [1081002, Healer]],
        [8] = [[1091013], [1091000, Fighter], [1091000, Fighter]],
        [9] = [[1101043], [1101041, Fighter], [1101042, Tank]],
        [10] = [[1111043], [1111041, Fighter], [1111042, Healer]],
    };

    public static int[] Of(int vocation, bool second) => ByClass.TryGetValue(vocation, out var all) ? [Everybody, .. all[0], .. all[second ? 2 : 1]] : [];

    /// <summary>What does not come along to a way of fighting, taken for good: the runes of a Summoner who heals now, the mark of a Warrior who protected before.</summary>
    public static IEnumerable<int> LeftBehind(int vocation, bool second) => (vocation, second) switch { (4, true) => Enumerable.Range(1051002, 11).Concat(Enumerable.Range(1051014, 15)), (6, false) => [1071042], _ => [] };

    /// <summary>All of them, for the export.</summary>
    public static IEnumerable<int> All => ByClass.Keys.SelectMany(v => Of(v, false).Concat(Of(v, true))).Distinct();
}
