namespace CloudriseReborn;

/// <summary>
/// Levels of the characters. How much experience a level needs and from which level on a quest can be done comes from the client.
/// How much quests and enemies give is our own rule, that was only on the server.
/// </summary>
static class Levels
{
    public const int First = 37, Last = 109; // the client counts like this and calls the first one "1"

    static readonly Dictionary<int, long> Table = Content.Load<Dictionary<int, long>>("levels.json");
    /// <summary>What it takes from this level to the next one.</summary>
    public static long Need(int level) => Table[Math.Clamp(level, First, Last)];

    // Of the same level as the character. Something of a higher level counts like one of its own, so that nobody jumps over many levels.
    const int QuestsPerLevel = 3, EnemiesPerLevel = 25;
    public static long OfQuest(int level, int own) => (long)Math.Ceiling(Need(Math.Min(level, own)) / (double)QuestsPerLevel * Config.Now.Rates.Experience);
    public static long OfEnemy(int level, int own) => (long)Math.Ceiling(Need(Math.Min(level, own)) / (double)EnemiesPerLevel * Config.Now.Rates.Experience);
}
