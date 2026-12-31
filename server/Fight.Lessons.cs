namespace CloudriseReborn;

/// <summary>What the lessons of the classes need from a fight, see Game.Lessons.cs.</summary>
sealed partial class Fight
{
    /// <summary>Somebody has interrupted an enemy, broken its shell or been attacked by it: the enemy and the kind of goal. Called with the lock held.</summary>
    public event Action<Enemy, string>? Learnt;

    /// <summary>An enemy that only stands there begins a skill that can be interrupted.</summary>
    public void Sing(Enemy e, int skill, int time, long pid)
    {
        lock (_lock)
        {
            long now = Environment.TickCount64;
            if (e.Dead || e.ShellBroken || now < e.SingsUntil || where(pid) is not { } at) return;
            (e.SingsUntil, e.Sings) = (now + time, skill);
            frameToViewers(e.Scene, pid, World.MoveCombat, World.Casting(e.Npc.Uid, Feet(e), skill, pid, at));
        }
    }
}
