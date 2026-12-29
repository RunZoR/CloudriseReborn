namespace CloudriseReborn;

/// <summary>
/// The gestures of the window Skills, Emotion. Which there are and how long they last comes from the client's tables "collection" and "emotion_act".
/// Doing one is a buff on the player, see Fight.Gestures.cs.
/// </summary>
static class Gestures
{
    /// <summary>Act is the movement, Time how long it lasts (0: until something ends it), Stops: walking ends it.</summary>
    public sealed record Gesture(int Act, int Time, bool Stops);

    /// <summary>Own is what every player has, by the number the window sends. Guess are the movements of rock-paper-scissors, by their act. Map is looking at a map.</summary>
    public sealed record File(Dictionary<int, Gesture> Own, Dictionary<int, Gesture> Guess, Gesture? Map = null);

    static readonly Lazy<File> _data = new(() => Content.Load<File>("gestures.json"));
    public static Dictionary<int, Gesture> Own => _data.Value.Own;
    public static Dictionary<int, Gesture> Guess => _data.Value.Guess;

    /// <summary>
    /// The key of the map asks for this one, and once more when the window closes. The character unfolds a map, and the client's script open_map
    /// opens the window with it. Without the gesture the window waits a whole second. It is not in the window of the gestures.
    /// </summary>
    public const int MapId = 2602, Map = 48;

    /// <summary>What the client asks for by this number, null if it is no gesture.</summary>
    public static Gesture? Find(int id) => id == MapId ? _data.Value.Map ?? new(Map, 0, true) : Own.GetValueOrDefault(id);

    /// <summary>What the client's tables call the gestures of the window: kind and group.</summary>
    public const int Kind = 5, Group = 501;
    /// <summary>Rock-paper-scissors: its number in the window, the waiting, and the three choices.</summary>
    public const int GuessId = 1454, Waiting = 23, Paper = 30, Scissors = 31, Rock = 32;
    public static readonly int[] GuessActs = [Waiting, Paper, Scissors, Rock];

    /// <summary>Scissors beat paper, rock beats scissors, paper beats rock.</summary>
    public static bool Beats(int choice, int other) => (choice, other) is (Scissors, Paper) or (Rock, Scissors) or (Paper, Rock);

    /// <summary>The line that tells everybody nearby how a round has ended.</summary>
    public static string Outcome(string name, int choice, string rival, int answer) =>
        $"{name} ({Word(choice)}) - {rival} ({Word(answer)}): " + (Beats(choice, answer) ? $"{name} wins!" : Beats(answer, choice) ? $"{rival} wins!" : "It's a draw!");
    static string Word(int choice) => choice switch { Paper => "Paper", Scissors => "Scissors", _ => "Rock" };

    /// <summary>The buff every gesture is. Its script in the client starts the movement and reads which one from the values sent along.</summary>
    public const int Buff = 30000;
    static readonly Combat.Buff _buff = new(0, 1, 0, true, [], true);
    public static Combat.Buff? BuffOf(int tid) => tid == Buff ? _buff : null;

    /// <summary>As entries for the list of the collections (587). Everybody has all of them.</summary>
    public static IEnumerable<object?> List() => Own.Keys.Order().Select(id =>
        (object?)new LuaTable((long)id, new LuaTable().Set("clv", 1).Set("exp", 0).Set("count", 1).Set("stamp", 0)));
}
