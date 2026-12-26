namespace CloudriseReborn;

/// <summary>
/// What the server does not believe the client: how fast it moves, from how far it talks, which skills it has. Administrators may do it anyway,
/// for testing, but the log says so. That also shows whether a rule is too strict for the real client.
/// </summary>
sealed partial class Game
{
    // Running is 500 units per second. Jumps, dashes and flying are faster, how much is not known: these are guesses with much room.
    const double MostSpeed = 2000, MostDash = 6000;
    const double TalkReach = 1500, TalkHeight = 3000;
    const double WorldSize = 10_000_000; // no map is that large
    const int LostFor = 3000;
    const double Flight = 3; // how much faster than on the ground a mount may be in the air, guessed

    /// <summary>What the rules remember about a player.</summary>
    public sealed class Watch
    {
        public readonly Bucket Steps = new(MostSpeed, MostDash), Casts = new(6, 15), Lines = new(1, 8), Work = new(10, 60);
        public long? LostSince; // since when its positions have been impossible
        public string Said = "";
        public long SaidAt;
    }

    static bool Allowed(Connection c, bool ok, string what)
    {
        if (ok) return true;
        long now = Environment.TickCount64;
        if (c.Watch.Said != what || now - c.Watch.SaidAt > 5000)
        {
            (c.Watch.Said, c.Watch.SaidAt) = (what, now);
            c.Log($"Regel: {what}{(c.Admin ? " (erlaubt, weil Verwalter)" : ", abgelehnt")}");
        }
        return c.Admin;
    }

    /// <summary>Whether the player can have come there since its last position. Falling is free.</summary>
    bool CanStep(Connection c, double x, double y, double z)
    {
        double dx = x - c.Place.X, dy = y - c.Place.Y, up = Math.Max(0, z - c.Place.Z), way = Math.Sqrt(dx * dx + dy * dy + up * up);
        bool ok = c.Watch.Steps.Take(way, Hurry(c, Pid(c.Selected!)));
        if (!ok && c.Admin) c.Watch.Steps.Fill();
        return Allowed(c, ok, "Bewegung zu schnell oder zu weit");
    }

    /// <summary>How much faster than usual the player may be at the moment.</summary>
    double Hurry(Connection c, long pid) => Math.Max(1, _fight.PaceOf(pid)) * (_fight.Ridden(pid) is { Flies: true } && Mounts.CanFlyOn(c.Place.Map) ? Flight : 1);

    static bool InWorldBounds(double x, double y, double z) => Math.Abs(x) < WorldSize && Math.Abs(y) < WorldSize && Math.Abs(z) < WorldSize;

    static bool IsNear(Place at, Quests.Npc n) => Math.Pow(n.X - at.X, 2) + Math.Pow(n.Y - at.Y, 2) < TalkReach * TalkReach && Math.Abs(n.Z - at.Z) < TalkHeight;

    static bool CanTalk(Connection c, Func<Quests.Npc, bool> to) => Allowed(c, Quests.On(c.Place.Map).Any(n => to(n) && IsNear(c.Place, n)), "NPC zu weit weg");

    /// <summary>Skills of the own class. The others have numbers of their own class or belong to monsters.</summary>
    bool KnowsSkill(Connection c, int skill)
    {
        int vocation = c.Items!.Vocation;
        return Allowed(c, skill / 10000 == 101 + vocation || Combat.Knows(vocation, skill) || Combat.IsShared(skill)
                || Mounts.IsRidersSkill(skill) && _fight.Ridden(Pid(c.Selected!)) is not null, $"Fähigkeit {skill} gehört nicht zur Klasse {vocation}")
            && Allowed(c, c.Watch.Casts.Take(), "zu viele Fähigkeiten auf einmal");
    }

    // Who plays a character. Two connections with the same one could double its items.
    readonly Dictionary<long, Connection> _holders = []; // under _lock
    bool Holds(Connection c) { lock (_lock) return c.Selected is { } a && _holders.GetValueOrDefault(Pid(a)) == c; }
    void LetGo(Connection c) { lock (_lock) if (Holds(c)) _holders.Remove(Pid(c.Selected!)); }
}
