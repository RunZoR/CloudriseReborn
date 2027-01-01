namespace CloudriseReborn;

/// <summary>
/// Duels. One player asks another (Game.Duel.cs). Then a flag stands between them, and ten seconds later each may hit the other until one would fall: it keeps the last bit of its health
/// and has lost. The messages are read from the client's modules/duel and addons/Duel, the rules are our own. The client calls somebody an enemy whose prop_sys_target_duel is its own
/// character, and leaves two who duel alone if it is somebody else's (modules/repute/repute_relation).
/// </summary>
sealed partial class Fight
{
    public const int DuelOff = 491;
    const int DuelPrepared = 316, DuelBegun = 483, DuelDone = 347;
    internal static int Countdown { get => OwnCountdown.Now; set => OwnCountdown.Now = value; }  // the window of the client counts that long
    static readonly Setting<int> OwnCountdown = new(10_000);
    const int FlagFirst = 200;               // the client looks for the flag as soon as it hears of the duel
    const int DuelLasts = 300_000;           // that long it draws the circle around the flag
    const int MayStray = 5_000;              // outside of the circle, before it counts as lost
    const double DuelRange = 3500, AskRange = 3000;
    /// <summary>Skills are made for enemies, who have little health. This much of damage, healing and shields is left between two players, so a duel takes about half a minute.</summary>
    const double DuelStrength = 0.4, MostAtOnce = 0.12; // and one hit takes at most this share of the health
    static readonly int[] Flags = [13120, 13121, 13122, 13123]; // banners of the client. Which one the original had is not known

    sealed class Duel((long Pid, string Name) a, (long Pid, string Name) b, Quests.Npc flag, int scene, long starts)
    {
        public readonly (long Pid, string Name)[] Both = [a, b];
        public readonly Quests.Npc Flag = flag;
        public readonly int Scene = scene;
        public readonly long Starts = starts;
        public bool Runs;
        public readonly Dictionary<long, long> Strayed = []; // since when somebody is outside
        public (long Pid, string Name) Other(long pid) => Both[0].Pid == pid ? Both[1] : Both[0];
    }

    readonly Dictionary<long, Duel> _duels = []; // by each of the two

    /// <summary>A flag is put up or taken away: the map or copy, the flag, and whether it stands.</summary>
    public event Action<int, Quests.Npc, bool>? Flagged;
    /// <summary>Somebody leaves the circle and has a few seconds to come back.</summary>
    public event Action<long, int>? Strays;

    long? FoeOf(long pid) => _duels.TryGetValue(pid, out var d) && d.Runs ? d.Other(pid).Pid : null;
    bool Foes(long a, long b) => FoeOf(a) == b;
    /// <summary>Whether somebody fights against players at the moment (property 24). Many skills and passives have other numbers then.</summary>
    bool IsRival(long pid) => FoeOf(pid) is not null;
    public bool IsFoe(long a, long b) { lock (_lock) return Foes(a, b); }
    double StrengthOn(long pid) => FoeOf(pid) is null ? 1 : DuelStrength;
    /// <summary>Whether a player has nothing to do with another one, because that one duels: neither helps it nor hits it.</summary>
    bool Apart(long pid, long other) => pid != other && FoeOf(other) is not null;

    /// <summary>The other one in a duel, if a skill reaches it.</summary>
    long? ReachedFoe(long pid, Place at, World.Cast cast, double range, Combat.Hit hit)
    {
        if (FoeOf(pid) is not { } foe || where(foe) is not { } p || !Buffs.Allows(foe, hit.Unless)) return null;
        if (Aimed(at, cast, range, hit) is not { } aimed) return null;
        (at, hit) = aimed;
        return (IsArea(hit.Shape) ? Covers(at, p.X, p.Y, p.Z, hit.Shape, hit.A, hit.B, body: PlayerBody) : cast.Target != 0 ? cast.Target == foe && Covers(at, p.X, p.Y, p.Z, 2, range, 0) : Covers(at, p.X, p.Y, p.Z, 3, range, 60)) ? foe : null;
    }

    public Quests.Npc[] FlagsOn(int scene) { lock (_lock) return [.. _duels.Values.Where(d => d.Scene == scene).Distinct().Select(d => d.Flag)]; }

    /// <summary>Whether two players could begin a duel now: near each other, on their feet, and neither of them in another fight.</summary>
    public bool MayDuel(long a, long b)
    {
        lock (_lock)
            return a != b && where(a) is { } p && where(b) is { } q && p.Scene == q.Scene && Covers(p, q.X, q.Y, q.Z, 2, AskRange, 0)
                && !new[] { a, b }.Any(o => _fallen.ContainsKey(o) || _players.ContainsKey(o) || _duels.ContainsKey(o));
    }

    /// <summary>Both have agreed. False if it cannot be at the moment.</summary>
    public bool Prepare((long Pid, string Name) a, (long Pid, string Name) b)
    {
        lock (_lock)
        {
            if (!MayDuel(a.Pid, b.Pid) || where(a.Pid) is not { } p || where(b.Pid) is not { } q) return false;
            if (Flags.Select(tid => Combat.Create(tid, p)).FirstOrDefault(n => n is not null) is not { } flag) { Program.Log("Duel: the client has none of the flags"); return false; }
            double x = (p.X + q.X) / 2, y = (p.Y + q.Y) / 2;
            flag = flag with { X = (float)x, Y = (float)y, Z = (float)Floor.At(p.Map, x, y, (p.Z + q.Z) / 2) };
            var d = _duels[a.Pid] = _duels[b.Pid] = new(a, b, flag, p.Scene, Environment.TickCount64 + FlagFirst + Countdown);
            Flagged?.Invoke(d.Scene, flag, true);
            _ = Later(FlagFirst, () =>
            {
                lock (_lock)
                {
                    if (_duels.GetValueOrDefault(a.Pid) != d) return;
                    long starts = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() + Countdown;
                    // The other one, when it starts (guessed), the flag, unknown, the own character
                    foreach (var me in d.Both) TellDuelist(me.Pid, DuelPrepared, d.Other(me.Pid).Pid, d.Other(me.Pid).Name, starts, flag.Uid, 0, me.Pid, me.Name);
                }
            });
            return true;
        }
    }

    void TellDuelist(long pid, params object?[] message) => frameToPlayer(pid, World.ScriptFrame, Pickle.Pack(message));

    /// <summary>Begins the duels whose time has come and ends those somebody has run away from.</summary>
    void Judge(long now)
    {
        foreach (var d in _duels.Values.Distinct().ToArray())
        {
            var gone = d.Both.Where(o => _fallen.ContainsKey(o.Pid) || where(o.Pid)?.Scene != d.Scene).ToArray();
            if (gone.Length > 0) { Decide(d, d.Runs && gone.Length == 1 ? d.Other(gone[0].Pid).Pid : 0); continue; }
            if (!d.Runs) { if (now >= d.Starts) Begin(d, now); continue; }
            if (now - d.Starts > DuelLasts) { Decide(d, 0); continue; }
            foreach (var (pid, _) in d.Both)
            {
                Fighting(pid, now); // nobody recovers by waiting
                if (where(pid) is { } at && Way(d.Flag, at.X, at.Y) <= DuelRange) d.Strayed.Remove(pid);
                else if (!d.Strayed.TryGetValue(pid, out long since)) { d.Strayed[pid] = now; Strays?.Invoke(pid, MayStray / 1000); }
                else if (now - since > MayStray) { Decide(d, d.Other(pid).Pid); break; }
            }
        }
    }

    void Begin(Duel d, long now)
    {
        d.Runs = true;
        foreach (var (pid, _) in d.Both)
        {
            frameToViewers(d.Scene, pid, World.SyncUpdate, World.Health(pid, Fighting(pid, now).Part, true));
            frameToViewers(d.Scene, pid, World.SyncUpdate, World.Duels(pid, d.Other(pid).Pid));
        }
        // The other one comes first: the client makes that actor an enemy and takes away the ghost it has shown of it
        foreach (var (pid, _) in d.Both) TellDuelist(pid, DuelBegun, d.Other(pid).Pid, d.Flag.Uid);
        foreach (var (pid, _) in d.Both) _stage?.Changes(pid, 24, 0L, 1L);
    }

    /// <summary>Whoever has won a duel.</summary>
    public Action<long>? Victor { get; set; }

    /// <summary>It is over. Without a winner it does not count, for example if somebody goes before it has begun.</summary>
    void Decide(Duel d, long winner)
    {
        foreach (var (pid, _) in d.Both)
        {
            long other = d.Other(pid).Pid;
            _duels.Remove(pid);
            if (d.Runs) _stage?.Changes(pid, 24, 1L, 0L);
            foreach (var b in Buffs.AllOf(pid)) if (b.From == other) Buffs.Alter(pid, b.Uid, stack: 0);
            if (where(pid) is not { } at) continue;
            Pace(pid);
            if (d.Runs) frameToViewers(at.Scene, pid, World.SyncUpdate, World.Duels(pid, 0));
            if (winner != 0) TellDuelist(pid, DuelDone, other, pid == winner ? 1 : 0); else TellDuelist(pid, DuelOff, other, d.Other(pid).Name);
        }
        Flagged?.Invoke(d.Scene, d.Flag, false);
        if (winner != 0) Victor?.Invoke(winner);
        Program.Log($"Duel of {d.Both[0].Pid} and {d.Both[1].Pid}: {(winner == 0 ? "nobody has won" : $"{winner} has won")}");
    }
}
