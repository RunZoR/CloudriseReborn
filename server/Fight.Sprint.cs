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

    /// <summary>A skill was used.</summary>
    public void Sprint(long pid, int skill)
    {
        lock (_lock)
        {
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
            if (!_sprinting.TryGetValue(pid, out var last)) return;
            long now = Environment.TickCount64;
            if (Math.Abs(at.X - last.X) + Math.Abs(at.Y - last.Y) + Math.Abs(at.Z - last.Z) > 30) _sprinting[pid] = (at.X, at.Y, at.Z, now);
            else if (now - last.Since > StandsAfter) Halt(pid);
        }
    }

    public void StopSprint(long pid) { lock (_lock) Halt(pid); }

    void Halt(long pid)
    {
        if (!_sprinting.Remove(pid)) return;
        Buffs.Remove(pid, Combat.SprintBuff);
        Pace(pid);
    }
}
