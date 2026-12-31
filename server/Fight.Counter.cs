namespace CloudriseReborn;

/// <summary>
/// Breaking off what somebody is preparing (combat_interface of the client, HitByCounterEffect): every class except the healers has a skill whose blow does that, and some enemies do it to players.
/// It works on casts with a bar, on channeled skills, and during the window a skill leaves open (flaw_start_time to flaw_end_time). Some need several blows. A program can forbid it for a while.
/// </summary>
sealed partial class Fight
{
    const int CannotBeStopped = 280, Silence = 1090010, Startled = 500;

    /// <summary>A player has made an enemy stop.</summary>
    public event Action<long, Enemy>? Interrupted;

    sealed partial class Stage
    {
        public sealed partial class SkillAct
        {
            int _countered;
            public bool IsOpen => Number("flaw_start_time") is >= 0 and var from && Number("flaw_end_time") is var to && to > from && Clock - _began is var at && at >= from && at < to;
            public bool CanBeCountered => !Over && (IsOpen || State == 0 && Yes("cast_can_be_counter") && Number("cast_time") > 0 || State == 3 && Yes("is_channeling") && Yes("channeling_can_be_countered"));
            /// <summary>How many blows it takes.</summary>
            public double Bears => Math.Max(1, Number("counter_level"));
            /// <summary>One more blow against it. True if that was the last one it can bear.</summary>
            public bool Counter() => ++_countered >= Bears;
        }

        /// <summary>An effect that breaks off skills has hit somebody. True if his skill is over with that. The result says what the clients are to show, and how much of a golden shell it takes.</summary>
        bool Counters(EffectAct e, Figure target, Lua.Table r)
        {
            if (e.Row["is_counter"] is not (true or 1L)) return false;
            // One that only stands there and sings, in a lesson
            if (target is { Using: null, Enemy: { } singer } && Environment.TickCount64 < singer.SingsUntil) { r["counter_tid"] = (long)Math.Max(1, singer.Sings); return true; }
            if (target.Using is not { CanBeCountered: true } act) return false;
            if (target.Property(CannotBeStopped) is true or > 0L or > 0.0) return false;
            r["counter_tid"] = (long)act.Tid;
            double dent = Math.Ceiling(1000 / act.Bears) / 10; // as much as an attack of a second
            if (target.Enemy is { MostShell: > 0, ShellBroken: false }) r["endure_bar"] = (Lua.Number(r["endure_bar"]) is { } was ? Lua.Real(was) : 0) - dent;
            return act.Counter();
        }

        /// <summary>He stops and flinches, a player cannot use skills for a while.</summary>
        void Countered(Figure by, Figure target)
        {
            F.Stop(target.Uid);
            F.Reel(target.Uid, Flinches, Startled);
            if (target.Enemy is not { } e) { Give(target, Silence, by.Uid, 1, 0); return; }
            e.NextAct = Math.Max(e.NextAct, Environment.TickCount64 + 1000);
            F.Learnt?.Invoke(e, Lessons.Interrupt);
            if (by.IsPlayer) F.Interrupted?.Invoke(by.Uid, e);
        }
    }
}
