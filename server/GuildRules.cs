namespace CloudriseReborn;

/// <summary>What the client knows about levels, abilities and tasks of guilds. Made by <see cref="Content"/> as guilds.json.</summary>
static class GuildRules
{
    /// <summary>Weekly: paid for a week, not for good. Needs: another ability that comes first. Prop and Value: what the members get, for example 0.05.</summary>
    public sealed record Ability(bool Weekly, int Price, int Level, int Needs, int Pages, int Places, string Prop, double Value);
    /// <summary>Total: how often it has to be done in a week for the reward of the guild. Pve and Pvp: how much each time adds to the activity, the other two what it adds to the member.</summary>
    public sealed record Task(int Total, int Exp, int Tokens, int Pve, int Pvp, int MemberPve, int MemberPvp);
    /// <summary>Reward of the guild when the activity of the week reaches this value.</summary>
    public sealed record Milestone(int At, int Exp, int Tokens);
    public sealed record File(SortedDictionary<int, long> Levels, SortedDictionary<int, Ability> Abilities, SortedDictionary<int, Task> Tasks, Milestone[] Milestones);

    static File? _data;
    static File Data => _data ??= Content.Load<File>("guilds.json");

    public static IReadOnlyDictionary<int, Ability> Abilities => Data.Abilities;
    public static IReadOnlyDictionary<int, Task> Tasks => Data.Tasks;
    public static IReadOnlyList<Milestone> Milestones => Data.Milestones;
    public static int HighestLevel => Data.Levels.Keys.Max() + 1;
    /// <summary>What it takes from this level to the next, 0 at the highest one.</summary>
    public static long ExpFor(int level) => Data.Levels.GetValueOrDefault(level);

    /// <summary>The numbers of abilities that have a rule of their own.</summary>
    public const int FreeLetters = 11, MoreGathering = 101, FasterRevival = 105, CheaperRepair = 113;
    const string KillExp = "prop_num_rat_kill_exp";

    /// <summary>Whether the ability does something on this server. The others cannot be bought: nobody should pay for nothing.</summary>
    public static bool Works(int id) => id is FreeLetters or MoreGathering or FasterRevival or CheaperRepair || Abilities.GetValueOrDefault(id) is { } a && (a.Pages > 0 || a.Places > 0 || a.Prop == KillExp);
    public static double KillBonus(int id) => Abilities.GetValueOrDefault(id) is { Prop: KillExp } a ? a.Value : 0;
}
