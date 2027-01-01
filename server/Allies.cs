namespace CloudriseReborn;

/// <summary>
/// The battle companions: figures of the story who go along into a dungeon as damage dealer, tank or healer. Who they are, what they can do and how strong they are at each level comes from the
/// tables fightnpc_list and fight_npc_prop of the client. How they fight is in Fight.Allies.cs, how they come and go in Game.Allies.cs. See docs/03-Systems/Battle-Companions.md.
/// </summary>
static class Allies
{
    public const int Damage = 0, Tank = 1, Healer = 2;

    /// <summary>One figure in one role. Group: the person, who can be here only once. Skills: the first is what they strike or heal with all the time. Falls: how the client shows somebody lying there.</summary>
    public sealed record Kind(int Tid, int Group, int Role, int Vocation, int[] Skills, string[] Falls, string Name);
    /// <summary>What a level gives to each role, in the order of the roles: damage, defence, healing, health.</summary>
    public sealed record Book(Kind[] Kinds, SortedDictionary<int, double[][]> Levels);

    /// <summary>The dungeons for which the window of the Western client offers them, on every difficulty (addons/EntranceToDungeonsNew).</summary>
    public static readonly int[] Maps = [1001, 1002, 1003, 1028, 1011, 1012, 1022, 1040, 1041, 2525];
    /// <summary>So many fit into the two places of that window (addons/FightNpc).</summary>
    public const int Most = 2;
    /// <summary>Lying on the ground, until somebody helps them up (combat/assistnpc/base).</summary>
    public const int Down = 3002044;
    /// <summary>Buffs which those figures use without any skill that names them.</summary>
    public static readonly (string Kind, int Id)[] Programs = [("buff", Down), ("buff", 3002035), ("buff", 3002037), ("buff", 3002045), ("buff", 3002050), ("buff", 3002063), ("buff", 3002122)];

    static Lazy<Book> _book = new(() => Content.Load<Book>("allies.json"));
    public static Book All => _book.Value;
    /// <summary>For the self-test.</summary>
    public static void Use(Book book) => _book = new(() => book);

    public static Kind? Of(long tid) => All.Kinds.FirstOrDefault(k => k.Tid == tid);

    /// <summary>Damage, defence, healing and health of a role at a level. Levels between two rows do not exist in the table, the next lower one counts.</summary>
    public static double[] At(int level, int role) => All.Levels.LastOrDefault(l => l.Key <= level).Value is { } row ? row[role] : All.Levels.First().Value[role];
}
