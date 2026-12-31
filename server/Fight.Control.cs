namespace CloudriseReborn;

/// <summary>
/// What moves, hides or protects somebody. The rules come from the client's combat/default/instant_effect_result_addition (pushing), compute_result_system and module/buff (immunity)
/// and the programs of the buffs (stealth). See docs/03-Systems/Programs.md.
/// </summary>
sealed partial class Fight
{
    const double LeastPush = 50;   // the client's tables also nudge by 10 or 20 units with many blows. That is not worth a message, each puts the figure where the server has it
    const double PushStep = 25, SlowestPush = 100;
    const int Vanished = 1060001, Faded = 1060097; // stealth that ends with an own attack, the first one also with a step
    const int SettleHidden = 300;  // somebody who hides while running may come to a stop first, as in the program of the buff

    // ---- Immunity ----

    /// <summary>Whether attacks do nothing at the moment. Some get through protection up to a level.</summary>
    bool Shielded(long uid, int through = 0) => Buffs.Most(uid, Buffs.Invincible) > through;

    /// <summary>Everybody sees that an attack did nothing.</summary>
    void TellImmune(long from, long to, int source, int effect, bool buff)
    {
        int? scene = _enemies.TryGetValue(to, out var e) ? e.Scene : where(to)?.Scene;
        if (scene is { } here) messageToViewers(here, to, World.HitMessage(from, to, 0, source, effect, buff: buff, immune: true));
    }

    /// <summary>A buff that comes from the other side and does not take hold.</summary>
    bool Withstands(long owner, long from, int buff) =>
        from != owner && (_enemies.ContainsKey(owner) != _enemies.ContainsKey(from) || Foes(owner, from)) && (Shielded(owner) || Buffs.Resists(owner, buff));

    // ---- Pushing and pulling ----

    /// <summary>How somebody is moved: how far (below 0 towards the caster), units in a second or up to 10 the seconds it takes, whether the distance counts from the caster,
    /// 1 straight away from the caster, 2 where it looks, 3 and 4 to its sides, and what does not help against it.</summary>
    internal readonly record struct Push(double Far, double Speed, bool Relative, int Way, bool ThroughShell = false, bool ThroughFirm = false, bool EvenStunned = false);

    /// <summary>Where a push would end on open ground, null if it moves nobody.</summary>
    internal static (double X, double Y)? Pushed(Place from, double x, double y, Push push)
    {
        double dx = x - from.X, dy = y - from.Y, off = Math.Sqrt(dx * dx + dy * dy), turned = (from.Face + (push.Way == 3 ? 90 : push.Way == 4 ? -90 : 0)) * Math.PI / 180;
        bool straight = push.Way is not (2 or 3 or 4) && off > 0.1;
        double ux = straight ? dx / off : Math.Cos(turned), uy = straight ? dy / off : Math.Sin(turned), along = dx * ux + dy * uy, far = push.Far;
        // Relative: it ends at that distance from the caster, unless it is there already. A pull never goes past the caster.
        if (push.Relative) far = far > 0 ? Math.Max(0, far - along) : Math.Min(0, -far - along);
        else if (far < 0) far = Math.Min(0, Math.Max(far, -along));
        return Math.Abs(far) < LeastPush ? null : (x + ux * far, y + uy * far);
    }

    /// <summary>As far as there is ground to stand on: neither into a wall nor over an edge.</summary>
    internal static Place Reachable(Place at, double x, double y)
    {
        var ways = Walkways.On(at.Map) is { } known && known.Has(at.X, at.Y, at.Z) ? known : null;
        double way = Math.Sqrt((x - at.X) * (x - at.X) + (y - at.Y) * (y - at.Y));
        int steps = Math.Max(1, (int)Math.Ceiling(way / PushStep));
        var last = at;
        for (int i = 1; i <= steps; i++)
        {
            double nx = at.X + (x - at.X) * i / steps, ny = at.Y + (y - at.Y) * i / steps;
            if (ways is not null && !(ways.Has(nx, ny, last.Z) && ways.IsStraight(last.X, last.Y, last.Z, nx, ny))) break;
            double nz = Floor.At(at.Map, nx, ny, last.Z);
            if (Math.Abs(nz - last.Z) > 60) break;
            last = last with { X = nx, Y = ny, Z = nz };
        }
        return last;
    }

    /// <summary>Somebody is pushed away or pulled close. Bosses and posts stay where they are, our own rule. Returns whether it moves.</summary>
    internal bool Shove(Place from, long uid, Push push)
    {
        lock (_lock)
        {
            var e = _enemies.GetValueOrDefault(uid);
            if (e is null ? _fallen.ContainsKey(uid) : e.Dead || e.Npc.Boss || e.Npc.Dummy) return false;
            long now = Environment.TickCount64;
            if (e is not null) Stride(e, now);
            var at = e is not null ? new Place(e.Map, e.Npc.X, e.Npc.Y, e.Npc.Z, e.Npc.Face) : where(uid);
            if (at is null || push.Speed <= 0) return false;
            if (!push.ThroughFirm && Buffs.Most(uid, Buffs.Unstoppable) > 0) return false;
            if (!push.ThroughShell && (e is { MostShell: > 0, ShellBroken: false } || Buffs.Most(uid, Buffs.Enduring) > 0)) return false;
            if (!push.EvenStunned && Buffs.IsStunned(uid)) return false;
            if (Pushed(from, at.X, at.Y, push) is not { } goal) return false;
            var to = Reachable(at, goal.X, goal.Y);
            double way = Math.Sqrt((to.X - at.X) * (to.X - at.X) + (to.Y - at.Y) * (to.Y - at.Y));
            if (way < 1) return false;
            double speed = Math.Clamp(push.Speed <= 10 ? way / push.Speed : push.Speed, SlowestPush, short.MaxValue);
            if (e is not null)
            {
                (e.Then, e.Goal, e.WalkedAt, e.ToldAt) = (null, (to.X, to.Y, to.Z, speed), now, now);
                e.NextAct = Math.Max(e.NextAct, now + (long)(way / speed * 1000) + 100);
                frameToViewers(e.Scene, uid, World.MoveToPosition, World.MoveTo(uid, Feet(e), Feet(e) with { X = to.X, Y = to.Y, Z = to.Z - 12 }, speed));
            }
            else
            {
                Halt(uid);
                // The client of the player moves its own figure and reports where it is, like after every step.
                frameToViewers(at.Scene, uid, World.MoveToPosition, World.MoveTo(uid, at, to, speed));
            }
            return true;
        }
    }

    // ---- Taking somebody to a place ----

    // The player's client moves its own figure with everything it starts itself. These are started only by the programs of the server: a sword thrown
    // before (1033019), and a target that cannot be pulled (1083018).
    internal static readonly HashSet<int> OnlyHere = [630705, 12340090];
    internal const int Fetched = 12340085; // 1083018 brings its target instead
    const double FarthestCarry = 6000;

    /// <summary>A player is taken to a place in that many seconds. Its client moves the figure and reports where it is, like after every step.</summary>
    internal bool Carry(long pid, Place to, double seconds, double farthest = FarthestCarry)
    {
        lock (_lock)
        {
            if (_fallen.ContainsKey(pid) || where(pid) is not { } at || at.Map != to.Map) return false;
            double way = Math.Sqrt((to.X - at.X) * (to.X - at.X) + (to.Y - at.Y) * (to.Y - at.Y) + (to.Z - at.Z) * (to.Z - at.Z));
            if (way < 1 || way > farthest) return false;
            Halt(pid);
            frameToViewers(at.Scene, pid, World.MoveToPosition, World.MoveTo(pid, at, at with { X = to.X, Y = to.Y, Z = to.Z }, Math.Clamp(way / Math.Max(0.05, seconds), SlowestPush, short.MaxValue)));
            return true;
        }
    }

    // ---- Stealth ----

    readonly Dictionary<long, (double X, double Y, long Since)> _hidden = [];
    public bool IsHidden(long pid) { lock (_lock) return _hidden.ContainsKey(pid); }

    /// <summary>Tells everybody when a player hides or shows itself. How it looks to whom is up to the clients (modules/hide).</summary>
    void Conceal(long pid)
    {
        bool now = Buffs.Most(pid, Buffs.Hidden) > 0;
        if (now == _hidden.ContainsKey(pid)) return;
        var at = where(pid);
        if (now) _hidden[pid] = (at?.X ?? 0, at?.Y ?? 0, Environment.TickCount64); else _hidden.Remove(pid);
        if (at is not null) frameToViewers(at.Scene, pid, World.SyncUpdate, World.Stealth(pid, now));
        _stage?.Changes(pid, 20, now ? 0L : 1L, now ? 1L : 0L);
    }

    /// <summary>A hidden player has taken a step.</summary>
    void Sneak(long pid, Place at)
    {
        if (!_hidden.TryGetValue(pid, out var from)) return;
        if (Environment.TickCount64 - from.Since < SettleHidden) { _hidden[pid] = (at.X, at.Y, from.Since); return; }
        if (Math.Abs(at.X - from.X) + Math.Abs(at.Y - from.Y) < 30) return;
        _hidden[pid] = (at.X, at.Y, from.Since);
        if (_stage is null) Reveal(pid, Vanished); else _stage.Changes(pid, 1322, 0L, 1L); // its program decides
    }

    void Reveal(long pid, params int[] buffs)
    {
        if (!_hidden.ContainsKey(pid)) return;
        foreach (int b in buffs) Buffs.Remove(pid, b);
        Pace(pid);
    }

    /// <summary>The enemies lose sight of a player. A boss that others still fight does not.</summary>
    void Forget(long pid)
    {
        foreach (var e in _enemies.Values)
        {
            if (!e.Attackers.Contains(pid) || e.Npc.Boss && e.Attackers.Count > 1) continue;
            e.Attackers.Remove(pid);
            e.Threat.Remove(pid);
            if (e.Provoked.By == pid) e.Provoked = default;
        }
    }
}
