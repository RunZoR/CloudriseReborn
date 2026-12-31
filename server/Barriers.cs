namespace CloudriseReborn;

/// <summary>
/// A gate inside a dungeon that opens once all of its switches are pulled. The client has the pieces, for Chou Prison the switch (NPC 364) and the iron gate (365), but neither where they stood
/// nor what they did. That comes from the owner, who went to both switches on 30 December 2026: they had to be pulled before one got to the boss, they opened a gate or the stairs, and the
/// enemies in front of them were harder than others. Two things of the client agree with him. Three of its patrols walk right beside these places, on floors without anything else, and the
/// round hall of Li Xiaotang has one way in, a stair in the east.
/// </summary>
static class Barriers
{
    /// <param name="Stop">The bosses behind the gate.</param>
    /// <param name="At">Where the gate stands and where it looks: x, y, z and a direction. Nobody gets closer to the bosses while it is shut.</param>
    /// <param name="Arrive">Where the portal after the bosses before leads, on this side of the gate.</param>
    public sealed record Barrier(int Stop, int Gate, float[] At, int Switch, float[][] Switches, float[] Arrive);

    static readonly Dictionary<int, Barrier> Known = new()
    {
        [1003] = new(1, 365, [-11450, 10900, 1030, 0], 364, [[-12700, 14000, 170, 0], [-12200, 8600, 1840, 0]], [-8100, 10700, 825, 180]),
    };

    /// <summary>The switch of the client, for dungeons of somebody's own. Null with an export from before.</summary>
    public static Dictionary<string, System.Text.Json.JsonElement>? Lever => Known.Select(b => Dungeons.All.GetValueOrDefault(b.Key)?.Pieces.GetValueOrDefault(b.Value.Switch)).FirstOrDefault(k => k is not null);

    /// <summary>What the export has to know about: the pieces of this map.</summary>
    public static int[] PiecesOf(int map) => Known.TryGetValue(map, out var b) ? [b.Gate, b.Switch] : [];
    /// <summary>The gate of a dungeon at this difficulty. Null without one, and with an export from before.</summary>
    public static Barrier? Of(int map, int difficulty) => Known.TryGetValue(map, out var b) && Dungeons.All.GetValueOrDefault(map) is { } d && d.Pieces.ContainsKey(b.Gate) && d.Pieces.ContainsKey(b.Switch)
        && b.Stop < d.Stops.Length && d.Stops[b.Stop].Bosses.Any(x => x.Difficulties.Contains(difficulty)) ? b : null;

    /// <summary>Where the way to these bosses begins if there is a gate on it. It does not matter whether this difficulty has it.</summary>
    public static float[]? ArrivalOf(int map, int stop) => Known.TryGetValue(map, out var b) && b.Stop == stop && Dungeons.All.GetValueOrDefault(map)?.Pieces.Count > 0 ? b.Arrive : null;

    const long FirstUid = 4_400_000; // behind the portals, see Dungeons.GateUid
    static long Uid(int map, int piece) => FirstUid + map * 10L + piece;
    public static bool IsPiece(long uid) => uid is >= FirstUid and < 4_500_000;
    /// <summary>The gate is piece 0, the switches follow.</summary>
    public static Quests.Npc Piece(int map, Barrier b, int piece) => (piece == 0 ? (Tid: b.Gate, At: b.At) : (Tid: b.Switch, At: b.Switches[piece - 1])) is var (tid, at)
        ? new(tid, Uid(map, piece), at[0], at[1], at[2], at[3], Dungeons.All[map].Pieces[tid]) : throw new InvalidOperationException();
    public static int PieceOf(int map, Barrier b, long uid) => uid - Uid(map, 0) is >= 0 and var n && n <= b.Switches.Length ? (int)n : -1;

    /// <summary>How close to the bosses somebody gets on this side of the gate.</summary>
    public static double Reach(Barrier b, float[] boss) => Math.Sqrt(Math.Pow(b.At[0] - boss[0], 2) + Math.Pow(b.At[1] - boss[1], 2)) - 60;

    const double Beside = 2500;
    /// <summary>The patrols right beside a switch, where no group stands yet.</summary>
    public static Dungeons.Round[] Guards(int map, int difficulty) => Of(map, difficulty) is not { } b ? [] : [.. Dungeons.All[map].Rounds.Where(r =>
        b.Switches.Any(s => Math.Abs(s[2] - r.Points[0][2]) < 300 && Math.Sqrt(Math.Pow(s[0] - r.Points[0][0], 2) + Math.Pow(s[1] - r.Points[0][1], 2)) < Beside)
        && !Dungeons.All[map].Stops.Any(s => s.Packs.Any(p => r.BeginsAt(p[0]))))];
}
