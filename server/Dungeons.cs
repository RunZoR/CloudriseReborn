using System.Text.Json;

namespace CloudriseReborn;

/// <summary>
/// The dungeons: difficulties, levels, group sizes, entrances and places of the bosses, all from the client's tables (see <see cref="Content"/>).
/// Where one arrives and the portals from boss to boss are our own, the original's are not in the client.
/// </summary>
static class Dungeons
{
    /// <summary>Level as the client counts it, and the size of the group.</summary>
    public sealed record Mode(int Level, int Min, int Most);
    public sealed record Stand(int Map, float[] Place, Dictionary<string, JsonElement> Template);
    public sealed record Boss(int Tid, float[] Place, int[] Difficulties, Dictionary<string, JsonElement> Template);
    /// <summary>One or more bosses who stand together, where one arrives and the portal that leads on.</summary>
    public sealed record Stop(float[] Arrive, float[] Gate, Boss[] Bosses);
    public sealed record Dungeon(string Name, SortedDictionary<int, Mode> Modes, Stand? Door, Stop[] Stops);
    public sealed record File(SortedDictionary<int, Dungeon> Dungeons, Dictionary<string, JsonElement> Gate, Dictionary<string, JsonElement> Exit);

    static readonly File Data = Content.Load<File>("dungeons.json");
    public static IReadOnlyDictionary<int, Dungeon> All => Data.Dungeons;

    const long FirstDoor = 4_000_000, FirstGate = 4_100_000;
    /// <summary>The number of the way out in the list of the gates of a dungeon, the others are the stops.</summary>
    const int Out = 99;

    static long GateUid(int map, int stop) => FirstGate + map * 100L + stop;

    /// <summary>The portals that stand on the maps: entrances in the open world, then gates and the way out in the dungeons.</summary>
    public static IEnumerable<(int Map, Quests.Npc Npc)> Portals
    {
        get
        {
            foreach (var (id, d) in All)
            {
                if (d.Door is { } door) yield return (door.Map, At(FirstDoor + id, door.Place, door.Template));
                foreach (var (i, stop) in d.Stops.Index()) yield return (id, At(GateUid(id, i), stop.Gate, Data.Gate));
                float[] exit = [.. d.Stops[0].Arrive];
                yield return (id, At(GateUid(id, Out), exit, Data.Exit));
            }
        }
    }

    static Quests.Npc At(long uid, float[] at, Dictionary<string, JsonElement> template) =>
        new(template.TryGetValue("tid", out var tid) ? tid.GetInt32() : 0, uid, at[0], at[1], at[2], at[3], template, From: "guess");

    /// <summary>The dungeon behind an entrance, 0 if it is none.</summary>
    public static int Behind(long uid) => uid is > FirstDoor and < FirstGate && All.ContainsKey((int)(uid - FirstDoor)) ? (int)(uid - FirstDoor) : 0;
    public static bool IsExit(int map, long uid) => uid == GateUid(map, Out);
    /// <summary>Which stop a gate belongs to, -1 if it is none.</summary>
    public static int StopOf(int map, long uid) => All.TryGetValue(map, out var d) && uid - GateUid(map, 0) is >= 0 and var i && i < d.Stops.Length ? (int)i : -1;

    public static Place Arrival(int map, int stop) => All[map].Stops[stop].Arrive is var p ? new(map, p[0], p[1], p[2], p[3]) : throw new InvalidOperationException();

    static long _nextUid = 6_000_000;

    /// <summary>Everybody to fight on a new copy: the bosses of this difficulty and the enemies the quests ask for there.</summary>
    public static IEnumerable<Quests.Npc> Enemies(int map, int difficulty)
    {
        var d = All[map];
        int level = d.Modes[difficulty].Level;
        var bosses = d.Stops.SelectMany(s => s.Bosses).Where(b => b.Difficulties.Contains(difficulty)).ToArray();
        foreach (var b in bosses) yield return new(b.Tid, Interlocked.Increment(ref _nextUid), b.Place[0], b.Place[1], b.Place[2], b.Place[3], b.Template, level);
        foreach (var n in Quests.Enemies.GetValueOrDefault(map, []))
            if (bosses.All(b => b.Tid != n.Tid)) yield return n with { Uid = Interlocked.Increment(ref _nextUid) };
    }
}
