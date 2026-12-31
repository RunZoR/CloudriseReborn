namespace CloudriseReborn;

/// <summary>
/// What the server does not believe the client: how fast it moves, from how far it talks, which skills it has. Administrators may do it anyway,
/// for testing, but the log says so. That also shows whether a rule is too strict for the real client.
/// </summary>
sealed partial class Game
{
    // Running is 500 units per second. Jumps, dashes and flying are faster, how much is not known: these are guesses with much room.
    const double Running = 500, MostSpeed = 2000, MostDash = 6000;
    const double TalkReach = 1500, TalkHeight = 3000;
    const double WorldSize = 10_000_000; // no map is that large
    const int LostFor = 3000;
    const double Flight = 3; // how much faster than on the ground a mount may be in the air, guessed

    /// <summary>What the rules remember about a player.</summary>
    public sealed class Watch
    {
        public readonly Bucket Steps = new(MostSpeed, MostDash), Casts = new(6, 15), Lines = new(1, 8), Work = new(10, 60), Contacts = new(1, 15), Guild = new(2, 40), Home = new(15, 90), Shouts = new(0.5, 4), Treasure = new(5, 60), Resync = new(0.5, 6), Addons = new(5, 30), Listings = new(40, 600); // Listings: the client asks for over a hundred goals at once
        public long? LostSince; // since when its positions have been impossible
        public string Said = "";
        public long SaidAt;
        public int Refused; // how often a rule has stopped this player, for the window of the game master
    }

    /// <summary>Administrators and, with trustPlayers in server.json outside of internet mode, everybody. A rule is only written into the log for them.</summary>
    static bool Trusted(Connection c) => c.Admin || Config.Now.TrustPlayers && !Config.Now.Internet; // strangers are never trusted

    static bool Allowed(Connection c, bool ok, string what)
    {
        if (ok) return true;
        long now = Environment.TickCount64;
        if (c.Watch.Said != what || now - c.Watch.SaidAt > 5000)
        {
            (c.Watch.Said, c.Watch.SaidAt) = (what, now);
            c.Log($"Rule: {what}{(c.Admin ? " (allowed for an administrator)" : Trusted(c) ? " (allowed, players are trusted)" : ", refused")}");
        }
        if (!Trusted(c)) c.Watch.Refused++;
        return Trusted(c);
    }

    /// <summary>Whether the player can have come there since its last position. Falling is free.</summary>
    bool CanStep(Connection c, double x, double y, double z)
    {
        double dx = x - c.Place.X, dy = y - c.Place.Y, up = Math.Max(0, z - c.Place.Z), way = Math.Sqrt(dx * dx + dy * dy + up * up);
        // Something else moves him, faster than he can run.
        if (_fight.CarriedBy(Pid(c.Selected!), way)) { c.Watch.Steps.Fill(); return true; }
        bool ok = c.Watch.Steps.Take(way, Hurry(c, Pid(c.Selected!)));
        if (!ok && Trusted(c)) c.Watch.Steps.Fill();
        return Allowed(c, ok, "movement too fast or too far");
    }

    /// <summary>How much faster than usual the player may be at the moment.</summary>
    double Hurry(Connection c, long pid) => Math.Max(1, _fight.PaceOf(pid)) * (_fight.HasWings(pid) ? Flight : 1);

    static bool InWorldBounds(double x, double y, double z) => Math.Abs(x) < WorldSize && Math.Abs(y) < WorldSize && Math.Abs(z) < WorldSize;

    static bool IsNear(Place at, Quests.Npc n) => Math.Pow(n.X - at.X, 2) + Math.Pow(n.Y - at.Y, 2) < TalkReach * TalkReach && Math.Abs(n.Z - at.Z) < TalkHeight;

    static bool CanTalk(Connection c, Func<Quests.Npc, bool> to) => Allowed(c, Quests.On(c.Place.Map).Any(n => to(n) && IsNear(c.Place, n)), "NPC too far away");

    /// <summary>Skills of the own class. The others have numbers of their own class or belong to monsters.</summary>
    bool KnowsSkill(Connection c, int skill)
    {
        int vocation = c.Items!.Vocation;
        if (_fight.Lends(Pid(c.Selected!), skill)) return Allowed(c, c.Watch.Casts.Take(), "too many skills at once");
        return Allowed(c, skill / 10000 == 101 + vocation || Combat.Knows(vocation, skill) || Combat.IsShared(skill)
                || Mounts.IsRidersSkill(skill) && _fight.Ridden(Pid(c.Selected!)) is not null, $"skill {skill} does not belong to class {vocation}")
            && Allowed(c, HasTalentFor(c, skill), $"talent for skill {skill} is not chosen")
            && Allowed(c, !Combat.IsStillLocked(vocation, skill, GrowthOf(c)), $"skill {skill} has not been learned yet")
            && Allowed(c, c.Watch.Casts.Take(), "too many skills at once");
    }

    // Who plays a character. Two connections with the same one could double its items.
    readonly Dictionary<long, Connection> _holders = []; // under _lock
    bool Holds(Connection c) { lock (_lock) return c.Selected is { } a && _holders.GetValueOrDefault(Pid(a)) == c; }
    void LetGo(Connection c) { lock (_lock) if (Holds(c)) _holders.Remove(Pid(c.Selected!)); }
}
