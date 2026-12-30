namespace CloudriseReborn;

/// <summary>
/// The daily sign-in of the Dragonstar Calendar. Boxes, blessings and the length of a round come from the client (addons/ActivityRun/DailySign) and
/// the days with an extra reward from players. Which rewards those are was decided by the original server, here they are our own choice.
/// </summary>
static class SignIn
{
    public sealed record Extra(int Day, int Item, int Count);

    /// <summary>The client shows its button for the calendar from this level on, 15 on the screen.</summary>
    public const int FirstLevel = 51;
    public const int Round = 1;            // the number of the calendar in the client whose heading counts down to the next round
    public const int Days = 14;            // of a round, from the first sign-in on. Missed days are only missing in the count
    public const long RoundTime = Days * 86_400_000L, LuckTime = 86_400_000L;
    public const int Bell = 16778477;      // draws another blessing
    const int WorkdayBox = 16777226, WeekendBox = 16777227;

    public static readonly Extra[] Extras =
        [new(3, Shops.Attendance, 3), new(5, Bell, 1), new(7, Shops.Attendance, 5), new(10, Bell, 2), new(14, Shops.Attendance, 10)];

    public const int Healing = 6000001, Cook = 6000002, Treasure = 6000003, Fortune = 6000010;
    /// <summary>The blessings this server can give. Those for fishing, friendship, identifying and treasure maps wait until there is something for them to do.</summary>
    public static readonly int[] Blessings = [Healing, Cook, Treasure, Fortune];
    public const string CookMore = "prop_num_add_cook_num_increase_ratio", MoreLoot = "prop_num_eadd_bless";

    public static long Today(DateTime now) => Loot.Period(1, now);
    public static int BoxOf(DateTime now) => DateOnly.FromDayNumber((int)Today(now)).DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday ? WeekendBox : WorkdayBox;
    /// <summary>Another one than before.</summary>
    public static int Draw(int before, Random random) { int[] can = [.. Blessings.Where(b => b != before)]; return can[random.Next(can.Length)]; }
}
