namespace CloudriseReborn;

/// <summary>Riding. In the original it is a buff too. Fighting and riding exclude each other: whoever fights cannot mount, and a blow of an enemy throws the rider off.</summary>
sealed partial class Fight
{
    readonly Dictionary<long, Mounts.Mount> _riding = [];
    readonly HashSet<long> _pilots = []; // who may fly

    public Mounts.Mount? Ridden(long pid) { lock (_lock) return _riding.GetValueOrDefault(pid); }

    /// <summary>Alive, free to act and not in a fight.</summary>
    public bool IsCalm(long pid) { lock (_lock) return !_players.ContainsKey(pid) && !_fallen.ContainsKey(pid) && !Buffs.IsHelpless(pid); }

    /// <summary>False in a fight, dead or on a mount already.</summary>
    public bool Mount(long pid, Mounts.Mount mount)
    {
        lock (_lock)
        {
            if (where(pid) is not { } at || _players.ContainsKey(pid) || _fallen.ContainsKey(pid) || Buffs.IsHelpless(pid) || !_riding.TryAdd(pid, mount)) return false;
            frameToViewers(at.Scene, pid, World.SyncUpdate, World.Riding(pid, mount));
            Halt(pid);
            StopActing(pid);
            Buffs.Give(pid, mount.Buff, 1, 0, pid);
            messageToViewers(at.Scene, pid, World.Bind(pid, mount, true));
            Buffs.Give(pid, Mounts.Riding, 1, 0, pid, new LuaTable().Set("buff.dwBindID", mount.Bind)); // the client's scripts ask this one which model it is
            Wings(pid, mount, at);
            Pace(pid);
            return true;
        }
    }

    /// <summary>Whether the player may fly from now on, also on the mount it sits on.</summary>
    public void LetFly(long pid, bool may)
    {
        lock (_lock)
        {
            if (!(may ? _pilots.Add(pid) : _pilots.Remove(pid)) || !_riding.TryGetValue(pid, out var mount) || where(pid) is not { } at) return;
            if (!may) Brake(pid);
            Wings(pid, mount, at);
        }
    }

    public bool HasWings(long pid) { lock (_lock) return Buffs.Has(pid, Mounts.Flying); }

    // Flying begins and ends in the client, this buff only allows it.
    void Wings(long pid, Mounts.Mount mount, Place at)
    {
        bool may = mount.Flies && _pilots.Contains(pid) && Mounts.CanFlyOn(at.Map);
        if (may == Buffs.Has(pid, Mounts.Flying)) return;
        if (may) { Tether(pid, true); Buffs.Give(pid, Mounts.Flying, 1, 0, pid); } else { Touchdown(pid); Buffs.Remove(pid, Mounts.Flying); Tether(pid, false); }
        frameToViewers(at.Scene, pid, World.SyncUpdate, World.Wings(pid, may));
    }

    // The client moves like a flier only while property 232 says that it flies. Its script of the flying buff sets it to a share the server has to turn into the value,
    // as with free movement and gravity. The client does not report when it leaves the ground, so the server concludes it from the height.
    sealed class Soaring
    {
        public Place Last = null!;
        public double From, Rise, SlowRise, Line, LineRise, Slope;
        public bool Up, Down;
        public long Still, Since = Environment.TickCount64;
    }
    readonly Dictionary<long, Soaring> _soaring = [];
    readonly Dictionary<long, (double Z, long At)> _leapt = []; // where the last jump began
    /// <summary>In the air after a jump. The client only tells when one begins, and none takes longer than this.</summary>
    internal bool Leaps(long pid) => _leapt.TryGetValue(pid, out var leap) && Environment.TickCount64 - leap.At < 900;
    const double TakesOff = 60, NearGround = 150; // how far up it is no hill any more, and how much higher than the start it lands at once
    const int Lands = 300, LandsHigh = 3000; // milliseconds without moving after coming down

    public bool IsGliding(long pid) { lock (_lock) return Buffs.Has(pid, Combat.GlideBuff); }
    public bool IsSoaring(long pid) { lock (_lock) return _soaring.GetValueOrDefault(pid) is { Up: true }; }

    void Hover(long pid, Place at)
    {
        if (!Buffs.Has(pid, Mounts.Flying)) return;
        long now = Environment.TickCount64;
        if (!_soaring.TryGetValue(pid, out var s))
        {
            // Many mount in the middle of a jump: without gravity it stays up there.
            _soaring[pid] = new() { Last = at, From = _leapt.TryGetValue(pid, out var leap) && now - leap.At < 3000 ? leap.Z : at.Z };
            return;
        }
        double up = at.Z - s.Last.Z, flat = Math.Sqrt(Math.Pow(at.X - s.Last.X, 2) + Math.Pow(at.Y - s.Last.Y, 2));
        s.Last = at;
        if (!s.Up)
        {
            if (Math.Abs(up) < 0.5 && flat < 0.5)
            {
                if (now - s.Since is > 300 and < 3000 && at.Z > s.From + TakesOff) Soar(pid, at, s, true);
                return;
            }
            // Straight up, or steeper for longer than a hill, or on a perfectly straight line, which no ground has for that long.
            s.Rise = up > flat * 1.2 ? s.Rise + up : 0;
            s.SlowRise = up > flat * 0.7 ? s.SlowRise + up : 0;
            double slope = flat < 0.5 ? 99 : up / flat;
            (s.Line, s.LineRise) = slope > 0.15 && Math.Abs(slope - s.Slope) < 0.02 ? (s.Line + flat, s.LineRise + up) : (0, 0);
            s.Slope = slope;
            if (s.Rise >= TakesOff || s.SlowRise >= 200 || s.Line >= 500 && s.LineRise >= TakesOff)
            {
                s.From = at.Z - Math.Max(s.SlowRise, s.LineRise);
                Soar(pid, at, s, true);
            }
            return;
        }
        if (up > 0.5) s.Down = false;
        else if (up < -0.5 && -up > flat * 0.3) s.Down = true;
        if (Math.Abs(up) > 0.5 || flat > 0.5) s.Still = now;
        else if (s.Down && now - s.Still > (at.Z < s.From + NearGround ? Lands : LandsHigh) && !Buffs.Has(pid, Mounts.Boost)) Soar(pid, at, s, false);
    }

    void Soar(long pid, Place at, Soaring s, bool up)
    {
        if (s.Up == up) return;
        (s.Up, s.Down, s.Rise, s.SlowRise, s.Line, s.LineRise, s.Still) = (up, false, 0, 0, 0, 0, Environment.TickCount64);
        frameToViewers(at.Scene, pid, World.SyncUpdate, World.Soars(pid, up));
        Program.Log($"[{pid}] {(up ? "flies" : "has landed")}, {at.Z - s.From:0} above where it took off");
    }

    void Touchdown(long pid) { if (_soaring.Remove(pid, out var s) && s.Up && where(pid) is { } at) Soar(pid, at, s, false); }

    public bool Dismount(long pid)
    {
        lock (_lock)
        {
            if (!_riding.Remove(pid, out var mount)) return false;
            Brake(pid);
            Touchdown(pid);
            bool flew = Buffs.Has(pid, Mounts.Flying);
            foreach (int tid in (int[])[Mounts.Flying, Mounts.Riding, mount.Buff]) Buffs.Remove(pid, tid);
            if (where(pid) is { } at)
            {
                messageToViewers(at.Scene, pid, World.Bind(pid, null, false));
                frameToViewers(at.Scene, pid, World.SyncUpdate, World.Riding(pid, null));
                if (flew) frameToViewers(at.Scene, pid, World.SyncUpdate, World.Wings(pid, false));
            }
            if (flew) Tether(pid, false);
            Pace(pid);
            return true;
        }
    }

    // The boost. Its numbers are from the client's scripts combat/buff/1090056 and combat/recovery, only the maximum is not in there.
    public const double MaxBreath = 100;
    const double BreathOut = 2, BreathIn = 0.1; // every half second of a boost, and the share of the maximum that comes back in a second without one
    const double BoostSpeed = 2; // on top of the pace, 1 is running. The client only shows the boost, the speed is up to the server
    const int Rest = 3000, LongRest = 5000;     // until the next boost, longer after using up everything
    readonly Dictionary<long, double> _breath = []; // who does not have all of it
    readonly Dictionary<long, long> _boostRests = []; // until when, server time in ms
    long _breathed = Environment.TickCount64;

    /// <summary>Begins or ends the boost if the skill does that.</summary>
    public void Soar(long pid, int skill)
    {
        lock (_lock)
        {
            if (skill is Mounts.BrakeSkill or Mounts.LandSkill) Brake(pid);
            if (skill is Mounts.LandSkill or Mounts.TouchSkill && _soaring.GetValueOrDefault(pid) is { Up: true } flying && where(pid) is { } there) Soar(pid, there, flying, false);
            if (skill != Mounts.BoostSkill || Buffs.Has(pid, Mounts.Boost)) return;
            if (!_riding.TryGetValue(pid, out var mount) || !mount.Dash || !Buffs.Has(pid, Mounts.Flying)) return;
            long now = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
            if (_boostRests.TryGetValue(pid, out long until) && now < until - 300) RestBoost(pid, until); // tell the client again
            else if (_breath.GetValueOrDefault(pid, MaxBreath) > 1) { Buffs.Give(pid, Mounts.Boost, 1, 0, pid); Pace(pid); }
        }
    }

    void RestBoost(long pid, long until)
    {
        _boostRests[pid] = until;
        frameToPlayer(pid, World.ScriptFrame, Pickle.Pack(Cooldowns.One, pid, Mounts.BoostSkill, until));
    }

    bool Brake(long pid, int rest = Rest)
    {
        if (!Buffs.Has(pid, Mounts.Boost)) return false;
        Buffs.Remove(pid, Mounts.Boost);
        Pace(pid);
        RestBoost(pid, DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() + rest);
        return true;
    }

    void Breathe(long now)
    {
        if (now - _breathed < 500) return;
        double halves = (now - _breathed) / 500.0;
        _breathed = now;
        foreach (long pid in _riding.Keys.Union(_breath.Keys).ToArray())
        {
            bool boost = Buffs.Has(pid, Mounts.Boost);
            if (!boost && !_breath.ContainsKey(pid)) continue;
            double left = Math.Clamp(_breath.GetValueOrDefault(pid, MaxBreath) + halves * (boost ? -BreathOut : MaxBreath * BreathIn / 2), 0, MaxBreath);
            if (left < MaxBreath) _breath[pid] = left; else _breath.Remove(pid);
            frameToPlayer(pid, World.SyncUpdate, World.Breath(pid, left));
            if (boost && left <= 1) Brake(pid, LongRest);
        }
    }

    /// <summary>The player ends a buff by hand. Only possible for a mount, the boost, a meal and what the client's table allows.</summary>
    public bool EndByHand(long pid, long uid)
    {
        lock (_lock)
        {
            int tid = Buffs.TidOf(pid, uid);
            if (tid is Mounts.Navigation or Mounts.Following) { Buffs.Remove(pid, tid); return true; }
            if (_riding.TryGetValue(pid, out var mount) && (tid == mount.Buff || tid == Mounts.Boost)) return tid == mount.Buff ? Dismount(pid) : Brake(pid);
            if (Cooking.BuffOf(tid) is null && _stage?.MayEnd(tid) != true) return false;
            Buffs.Remove(pid, tid, Buffs.ByHand);
            Pace(pid);
            return true;
        }
    }
}
