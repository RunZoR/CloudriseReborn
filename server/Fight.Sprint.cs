namespace CloudriseReborn;

/// <summary>
/// Sprinting. In the original the server script of skill 1000001 gives buff 1090002 (70 % faster; slow fall and the higher jumps
/// ask for it), and the buff's own script takes it away when the player stands, is hit or uses another skill.
/// </summary>
sealed partial class Fight
{
    static readonly int[] KeepsSprint = [1000001, 1000002, 1000011, 1000012, 1000018, 1000019, 1000065]; // from the buff's script
    const int StandsAfter = 1000; // milliseconds without moving
    readonly Dictionary<long, (double X, double Y, double Z, long Since)> _sprinting = [];
    readonly Dictionary<long, long> _descending = [];
    const int GlideTime = 3000;

    // Shift sends the dive even in the air. Use the client's separate glide skill for a sprint jump.
    public bool BeginGlide(long pid)
    {
        lock (_lock)
        {
            if (!_sprinting.ContainsKey(pid) || _descending.ContainsKey(pid) || _riding.ContainsKey(pid)
                || _fallen.ContainsKey(pid) || where(pid) is not { } at) return false;
            _descending[pid] = Environment.TickCount64;
            frameToViewers(at.Scene, pid, World.MoveCombat, World.Casting(pid, at, Combat.GlideSkill, pid, at));
            Buffs.Give(pid, Combat.GlideBuff, 1, GlideTime, pid);
            frameToPlayer(pid, World.SyncUpdate, World.GlideGravity(pid, true));
            return true;
        }
    }

    void EndGlide(long pid)
    {
        if (!_descending.Remove(pid)) return;
        Buffs.Remove(pid, Combat.GlideBuff);
        frameToPlayer(pid, World.SyncUpdate, World.GlideGravity(pid, false));
    }

    void EndGlides(long now)
    {
        if (_descending.Count == 0) return;
        foreach (var (pid, start) in _descending.ToArray())
            if (now - start >= GlideTime) EndGlide(pid);
    }

    /// <summary>A skill was used.</summary>
    public void Sprint(long pid, int skill)
    {
        lock (_lock)
        {
            long now = Environment.TickCount64;
            if (skill == 1000011 && where(pid) is { } leaps) _leapt[pid] = (leaps.Z, now);
            if (_descending.ContainsKey(pid))
            {
                EndGlide(pid);
                if (skill == 1000061) Buffs.Give(pid, Combat.LandingBuff, 1, 0, pid);
            }
            // Attacks and heals end it. A dodge does not: the client sends one along with the double tap, and in the air it asks for the buff.
            if (skill != Combat.SprintSkill) { if (!KeepsSprint.Contains(skill) && (Combat.HitsOf(skill) is not null || Combat.GainsOf(skill).Length > 0)) Halt(pid); return; }
            if (where(pid) is not { } at || _riding.ContainsKey(pid) || _fallen.ContainsKey(pid)) return;
            _sprinting[pid] = (at.X, at.Y, at.Z, Environment.TickCount64);
            if (Buffs.Has(pid, Combat.SprintBuff)) return;
            Buffs.Give(pid, Combat.SprintBuff, 1, 0, pid);
            Pace(pid);
        }
    }

    /// <summary>The player reported its position.</summary>
    public void Stepped(long pid, Place at)
    {
        lock (_lock)
        {
            WalkedWhileActing(pid, at);
            Fence(pid, at);
            HoldBack(pid, at);
            Hover(pid, at);
            Tread(pid, at);
            if (!_sprinting.TryGetValue(pid, out var last)) return;
            long now = Environment.TickCount64;
            if (Math.Abs(at.X - last.X) + Math.Abs(at.Y - last.Y) + Math.Abs(at.Z - last.Z) > 30) _sprinting[pid] = (at.X, at.Y, at.Z, now);
            else if (now - last.Since > StandsAfter && !_descending.ContainsKey(pid)) Halt(pid);
        }
    }

    sealed class Legs { public double X, Y; public long Moved, Space; public bool Go; }
    readonly Dictionary<long, Legs> _legs = [];
    const int StandsStill = 400; // milliseconds in the same place

    /// <summary>
    /// Whether a player walks (prop_move_direction) and where (prop_move_space_state: 0 on the ground, 3 in the air). The programs of the client ask for both: that of the
    /// sprint ends it when somebody stands, so without these values it ended at once.
    /// </summary>
    void Tread(long pid, Place at)
    {
        long now = Environment.TickCount64;
        if (!_legs.TryGetValue(pid, out var legs)) _legs[pid] = legs = new() { X = at.X, Y = at.Y };
        if (Math.Abs(at.X - legs.X) + Math.Abs(at.Y - legs.Y) > 1) (legs.X, legs.Y, legs.Moved) = (at.X, at.Y, now);
        var (went, space) = (legs.Go, legs.Space);
        (legs.Go, legs.Space) = (now - legs.Moved < StandsStill, _soaring.GetValueOrDefault(pid) is { Up: true } || !Floor.Holds(at.Z) ? 3 : 0);
        if (went != legs.Go) _stage?.Changes(pid, 1322, went ? 1L : 0L, legs.Go ? 1L : 0L);
        if (space != legs.Space) _stage?.Changes(pid, 1321, space, legs.Space);
    }

    public void StopSprint(long pid) { lock (_lock) Halt(pid); }

    void Halt(long pid)
    {
        EndGlide(pid);
        if (!_sprinting.Remove(pid)) return;
        Buffs.Remove(pid, Combat.SprintBuff);
        Pace(pid);
    }
}
