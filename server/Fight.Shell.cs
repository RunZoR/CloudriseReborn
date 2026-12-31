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

    const int MostPlayers = 25;

    /// <summary>
    /// The original had dungeons for 5 to 10 players and raids for 10 to 20, and a boss had as much health as their number needed. Here it counts from one player on: everybody on
    /// the copy, the fallen too. Once a boss has lost health its strength only grows, and what it has lost stays lost.
    /// </summary>
    void Fit(Enemy e)
    {
        if (!e.Npc.Boss || e.Npc.Dummy || e.Returns || e.CalledBy != 0 || e.Dead) return;
        int players = Math.Clamp(playersOn(e.Scene).Length, 1, MostPlayers);
        if (players == e.For || players < e.For && e.Hp < e.MaxHp) return;
        double part = e.Hp / e.MaxHp;
        e.For = players;
        e.Hp = e.MaxHp * part;
        frameToViewers(e.Scene, e.Npc.Uid, World.SyncUpdate, World.Vigour(e.Npc.Uid, e.MaxHp, part));
        if (e.Run is not null) Note(e, Environment.TickCount64, $"health for {players} players from here on");
    }

    /// <summary>All bosses of a kind have so many times their usual health from now on, also in the middle of a fight. The share they have lost stays lost.</summary>
    public void Toughen(int tid, double times)
    {
        lock (_lock)
            foreach (var e in _enemies.Values.Where(e => e.Npc.Boss && e.Npc.Tid == tid && !e.Dead))
            {
                double part = e.Hp / e.MaxHp;
                e.Times = times;
                e.Hp = e.MaxHp * part;
                frameToViewers(e.Scene, e.Npc.Uid, World.SyncUpdate, World.Vigour(e.Npc.Uid, e.MaxHp, part));
            }
    }

    /// <summary>With more players the shell is stronger. What is broken already stays broken.</summary>
    void Harden(Enemy e)
    {
        if (e.MostShell <= 0 || e.Npc.Dummy || e.ShellBroken) return;
        double most = ShellEach * Math.Clamp(e.Scene != e.Map ? playersOn(e.Scene).Length : e.Attackers.Count, 1, MostPlayers);
        if (most <= e.MostShell) return;
        (e.Shell, e.MostShell) = (e.Shell * most / e.MostShell, most);
        TellShell(e);
    }

    void TellShell(Enemy e) => frameToViewers(e.Scene, e.Npc.Uid, World.SyncUpdate, World.Shell(e.Npc.Uid, e.Shell, e.MostShell, !e.ShellBroken));

    /// <summary>A blow wears the shell down.</summary>
    void Dent(Enemy e, double by)
    {
        if (e.MostShell <= 0 || e.ShellBroken || e.Guard > 0 || e.Dead || by <= 0 || IsGuarded(e) || Buffs.Any(e.Npc.Uid, Buffs.Locked) || Buffs.Any(e.Npc.Uid, Buffs.Invincible)) return;
        double was = e.Shell;
        e.Shell = Math.Max(0, e.Shell - by);
        _stage?.Changes(e.Npc.Uid, 284, Math.Round(was), Math.Round(e.Shell));
        if (e.ShellBroken) return; // a program has done something about it
        if (e.Shell > 0) TellShell(e); else if (!Guards(e)) Shatter(e);
    }

    /// <summary>A program says how much of its shell an enemy has (284), or whether it has one at all (282).</summary>
    void Shells(Enemy e, double left, bool whole)
    {
        if (e.MostShell <= 0 || e.Dead) return;
        left = Math.Clamp(left, 0, e.MostShell);
        if (e.ShellBroken) { if (whole && left > 0) Restore(e); return; }
        if (left > 0 && (whole || left == e.Shell)) return;
        double was = e.Shell;
        e.Shell = left;
        _stage?.Changes(e.Npc.Uid, 284, Math.Round(was), Math.Round(left));
        if (e.ShellBroken) return;
        if (left > 0) TellShell(e); else Shatter(e);
    }

    void Shatter(Enemy e)
    {
        long now = Environment.TickCount64;
        // Some have a skill for it, whose program shows how the boss lies there and what it does at the end.
        int own = e.Run?.Plan.Breaks ?? 0, lies = own > 0 ? Scripted([], own).Lasts : ShellReturns;
        e.ShellBroken = true;
        Learnt?.Invoke(e, Lessons.Shell);
        TellShell(e);
        _stage?.Changes(e.Npc.Uid, 282, true, false);
        LightUp(e, true);
        _ = Later(lies + 500, () => { lock (_lock) LightUp(e, false); }); // also when it dies or goes home meanwhile
        Stand(e, now);
        e.Life++; // what it has begun does not land any more
        _stage?.Interrupt(e.Npc.Uid, 3);
        e.SingsUntil = 0;
        e.NextAct = own > 0 ? now : now + ShellReturns + GetsUp;
        e.NextSpecial = Math.Max(e.NextSpecial, now + lies + GetsUp + 1000);
        if (e.Run is { } run) { run.Hold(lies + GetsUp); Note(e, now, "the shell breaks"); if (own > 0) run.Soon(own); }
        if (own == 0) Pose(e, 5);
        // Not e.Life: whoever stuns or interrupts it while it lies there would keep it from ever getting a new shell.
        long turn = ++e.ShellTurn;
        void Then(int ms, Action does) => _ = Later(ms, () => { lock (_lock) if (e.ShellTurn == turn && !e.Dead && e.ShellBroken) does(); });
        for (int i = 1; i < 8; i++)
        {
            double part = i / 8.0;
            Then(i * lies / 8, () => { e.Shell = e.MostShell * part; TellShell(e); });
        }
        Then(lies, () => Restore(e));
    }

    /// <summary>
    /// Each class has a skill that calls its sword when it meets an enemy whose shell is broken: "Yin and Yang" of the Bard becomes 1043119 then (combat/effect/6630093). As long as one lies there that skill
    /// has a mark on the bars of those who fight it, the same the client puts on a skill that is ready (Recommend of its ActionBar). The numbers by class stand in the program of buff 4190. The buff itself
    /// belongs to the Emperor's Sword: it shakes the screen and shows the skill in the middle of it, and the owner remembers the mark on the bar alone.
    /// </summary>
    const int Opening = 4190;
    public static readonly (string Kind, int Id)[] OfShells = [("buff", Opening)];
    static readonly int[][] CallsSword = [[1013050], [1023025], [1033024, 1033067], [1043118], [1053058], [1063039], [1073014], [1083028], [1093014], [1103007], [1113017]]; // two: one for each way of fighting
    void LightUp(Enemy e, bool on)
    {
        long[] who = on ? [.. e.Attackers.Where(pid => !_fallen.ContainsKey(pid) && !_enemies.ContainsKey(pid))] : [.. e.Lit];
        if (on) e.Lit.UnionWith(who); else e.Lit.Clear();
        foreach (long pid in who)
            if (_people.GetValueOrDefault(pid) is { } p && p.Vocation >= 0 && p.Vocation < CallsSword.Length && CallsSword[p.Vocation] is var own)
                frameToPlayer(pid, World.ScriptFrame, Pickle.Pack(World.InvokeClient, "ActionBar", "Recommend", (long)own[Math.Clamp(p.Mastery, 0, own.Length - 1)], on));
    }

    /// <summary>The shell is whole again, and a boss gets up.</summary>
    void Restore(Enemy e)
    {
        bool lay = e.ShellBroken && !e.Dead;
        if (!e.ShellBroken && e.Shell == e.MostShell) return;
        (e.Shell, e.ShellBroken) = (e.MostShell, false);
        TellShell(e);
        _stage?.Changes(e.Npc.Uid, 282, false, true);
        LightUp(e, false);
        if (!lay) return;
        e.Run?.Rose();
        Pose(e, 6);
        long turn = ++e.ShellTurn;
        _ = Later(GetsUp, () => { lock (_lock) if (e.ShellTurn == turn && !e.Dead && !e.ShellBroken) Pose(e, 0); });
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
