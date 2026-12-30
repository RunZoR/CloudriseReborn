namespace CloudriseReborn;

/// <summary>
/// Trying out the skills of a class (!tryout, see Game.Tryout.cs). As long as it lasts the server writes down what each skill of a player has done, never lets him run out of energy, and keeps him wounded so that
/// healing has something to do. What a buff, a thing on the ground or a passive does counts for the skill used last.
/// </summary>
sealed partial class Fight
{
    public sealed class Tryout
    {
        public sealed class Tried
        {
            /// <summary>Pressed: how often the client sent it. Begun: how often the server let it happen.</summary>
            public int Pressed, Begun, Hits, Heals;
            public double Damage, Healing, Shield, Energy, Points;
            public readonly HashSet<int> Buffs = [];
            /// <summary>Holds: it knocks down or holds an enemy. Ends: it only ends a state of the player. Beast: it tells his animal something.</summary>
            public bool Things, Moves, Holds, Ends, Beast, Told;
            public long Since;
            public bool Works => Hits > 0 || Heals > 0 || Shield > 0 || Energy > 0 || Points > 0 || Buffs.Count > 0 || Things || Moves || Holds || Ends || Beast;
        }
        public readonly Dictionary<int, Tried> Skills = [];
        public readonly DateTime Start = DateTime.Now;
        internal long Written = Environment.TickCount64;
        public int Last;
        public Tried Of(int skill) => Skills.TryGetValue(skill, out var t) ? t : Skills[skill] = new();
        public Tried? Now => Last == 0 ? null : Of(Last);
    }

    readonly Dictionary<long, Tryout> _tryouts = [];
    const double Wounded = 0.6, Healthy = 0.85, LeastQi = 0.4;
    const int Looks = 5000; // after so long a skill has done what it does

    /// <summary>A skill has been used and nothing has come of it.</summary>
    public event Action<long, int>? DidNothing;
    /// <summary>There is something new to write down. Raised with the lock held.</summary>
    public event Action<long>? HasTried;
    const int Often = 10_000;

    public void TryOut(long pid, bool on) { lock (_lock) if (on) _tryouts[pid] = new(); else _tryouts.Remove(pid); }
    /// <summary>What has been written down so far, null if nobody tries anything out.</summary>
    public T? Tries<T>(long pid, Func<Tryout, T> read) where T : class { lock (_lock) return _tryouts.TryGetValue(pid, out var t) ? read(t) : null; }
    public void Pressed(long pid, int skill) { lock (_lock) if (_tryouts.TryGetValue(pid, out var t)) t.Of(skill).Pressed++; }

    /// <summary>Once a second. Called with the lock held.</summary>
    void WatchTryout(long pid, long now)
    {
        if (!_tryouts.TryGetValue(pid, out var t)) return;
        foreach (var (skill, tried) in t.Skills)
            if (tried is { Begun: > 0, Told: false } && now - tried.Since > Looks && (tried.Told = true) && !tried.Works) DidNothing?.Invoke(pid, skill);
        if (now - t.Written > Often && t.Skills.Values.Any(s => s.Since + Looks > t.Written)) { t.Written = now; HasTried?.Invoke(pid); }
        if (_fallen.ContainsKey(pid)) return;
        if (_players.TryGetValue(pid, out var p) && p.Part > Healthy && where(pid) is { } at)
        {
            p.Part = Wounded;
            frameToViewers(at.Scene, pid, World.SyncUpdate, World.Health(pid, p.Part, true));
        }
        if (resourcesOf(pid) is { } r && r.Qi < r.MaxQi * LeastQi) { r.Put(Resources.OfQi, r.MaxQi); frameToPlayer(pid, World.SyncUpdate, World.Resource(pid, r)); }
    }

    sealed partial class Stage
    {
        Tryout? Watched(long pid) => F._tryouts.GetValueOrDefault(pid);

        void Begins(SkillAct act)
        {
            if (!act.Owner.IsPlayer || Watched(act.Owner.Uid) is not { } t) return;
            var tried = t.Of(t.Last = act.Tid);
            tried.Begun++;
            tried.Since = Environment.TickCount64;
            // The client carries the way of a roll out by itself.
            if ((act.Row["anim_move_path1"] as Lua.Table)?[1L] is not null) tried.Moves = true;
        }

        void Achieves(EffectAct e, Lua.Table results)
        {
            if (Watched(e.Owner.Real.Uid) is not { } t || (e.Root is SkillAct skill ? t.Of(skill.Tid) : t.Now) is not { } tried) return;
            foreach (var (_, one) in results.Pairs())
            {
                if (one is not Lua.Table r) continue;
                if (Lua.Number(e.Row["action_state"]) is { } state && Lua.Real(state) > 0) tried.Holds = true;
                double Of(string name) => Lua.Number(r[name]) is { } n ? Lua.Real(n) : 0;
                double hp = Of("hp");
                if (hp < 0) { tried.Hits++; tried.Damage -= hp; } else if (hp > 0) { tried.Heals++; tried.Healing += hp; }
                tried.Shield += Of("add_shield");
                tried.Energy += Math.Max(0, Of("mp"));
                tried.Points += Math.Max(0, Of("kp") + Of("kp2") + Of("kp3"));
            }
        }
    }
}
