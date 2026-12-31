namespace CloudriseReborn;

/// <summary>
/// The golden shell of a boss (jinshen, "endure" in the client's programs): a bar below its health. Nobody can stun or hold the boss, but that wears its shell down the
/// most. Every other blow does so as much as its table says. When the shell breaks the boss falls and lies there until it has a new one.
/// How much a boss has was only on the original server. Here it is as much as each player who fights it breaks in about half a minute. Posts to practise on have one too.
/// </summary>
sealed partial class Fight
{
    const double ShellEach = 3000;    // for each player who fights it. An attack that takes a second breaks about 100
    const double UsualDent = 40;      // a blow whose table does not say how much it breaks
    internal int ShellReturns { get; init; } = 8000; // shorter in the self-test
    const int GetsUp = 1000;

    /// <summary>With more players the shell is stronger. What is broken already stays broken.</summary>
    void Harden(Enemy e)
    {
        if (e.MostShell <= 0 || e.Npc.Dummy || e.ShellBroken) return;
        double most = ShellEach * Math.Clamp(e.Scene != e.Map ? playersOn(e.Scene).Length : e.Attackers.Count, 1, 25);
        if (most <= e.MostShell) return;
        (e.Shell, e.MostShell) = (e.Shell * most / e.MostShell, most);
        TellShell(e);
    }

    void TellShell(Enemy e) => frameToViewers(e.Scene, e.Npc.Uid, World.SyncUpdate, World.Shell(e.Npc.Uid, e.Shell, e.MostShell, !e.ShellBroken));

    /// <summary>A blow wears the shell down.</summary>
    void Dent(Enemy e, double by)
    {
        if (e.MostShell <= 0 || e.ShellBroken || e.Guard > 0 || e.Dead || by <= 0 || e.Run is { Phase.Immune: true }) return;
        e.Shell = Math.Max(0, e.Shell - by);
        if (e.Shell > 0) TellShell(e); else if (!Guards(e)) Shatter(e);
    }

    void Shatter(Enemy e)
    {
        long now = Environment.TickCount64;
        int lies = ShellReturns;
        e.ShellBroken = true;
        Taught?.Invoke(e, Lessons.Shell);
        TellShell(e);
        _stage?.Changes(e.Npc.Uid, 282, true, false);
        if (!e.Npc.Dummy)
        {
            Stand(e, now);
            e.Life++; // what it has begun does not land any more
            e.SingsUntil = 0;
            e.NextAct = now + ShellReturns + GetsUp;
            e.NextSpecial = Math.Max(e.NextSpecial, e.NextAct + 1000);
            if (e.Run is { } run) { if (run.Plan.Rises == 0) run.Hold(ShellReturns + GetsUp); Note(e, now, "the shell breaks"); }
            if (e.Run?.Plan.Rises is > 0 and var rises) lies = Collapse(e, rises); else Pose(e, 5);
        }
        long life = e.Life;
        void Then(int ms, Action does) => _ = Later(ms, () => { lock (_lock) if (e.Life == life && !e.Dead && e.ShellBroken) does(); });
        for (int i = 1; i < 8; i++)
        {
            double part = i / 8.0;
            Then(i * lies / 8, () => { e.Shell = e.MostShell * part; TellShell(e); });
        }
        Then(lies, () => Restore(e));
    }

    /// <summary>The shell is whole again, and a boss gets up.</summary>
    void Restore(Enemy e)
    {
        bool lay = e.ShellBroken && !e.Npc.Dummy && !e.Dead;
        if (!e.ShellBroken && e.Shell == e.MostShell) return;
        (e.Shell, e.ShellBroken) = (e.MostShell, false);
        TellShell(e);
        _stage?.Changes(e.Npc.Uid, 282, false, true);
        if (!lay || e.Run is { Plan.Rises: > 0 }) return; // its skill gets it up
        Pose(e, 6);
        long life = e.Life;
        _ = Later(GetsUp, () => { lock (_lock) if (e.Life == life && !e.Dead && !e.ShellBroken) Pose(e, 0); });
    }

    /// <summary>
    /// Message 726, what the client calls the action state (modules/combat, OnActionStateChanged): 5 it lies on the ground, 6 it gets up, 0 it stands. 694 before that ends
    /// the skill it uses.
    /// </summary>
    void Pose(Enemy e, int how)
    {
        var at = Feet(e);
        if (how == 5) messageToViewers(e.Scene, e.Npc.Uid, [694L, e.Npc.Uid, 3L]);
        messageToViewers(e.Scene, e.Npc.Uid, [726L, e.Npc.Uid, (long)how, new Float4(at.X, at.Y, at.Z, at.Face)]);
    }
}
