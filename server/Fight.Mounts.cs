namespace CloudriseReborn;

/// <summary>Riding. In the original it is a buff too. Fighting and riding exclude each other: whoever fights cannot mount, and a blow of an enemy throws the rider off.</summary>
sealed partial class Fight
{
    readonly Dictionary<long, Mounts.Mount> _riding = [];
    readonly HashSet<long> _pilots = []; // who may fly

    public Mounts.Mount? Ridden(long pid) { lock (_lock) return _riding.GetValueOrDefault(pid); }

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
        if (may) Buffs.Give(pid, Mounts.Flying, 1, 0, pid); else Buffs.Remove(pid, Mounts.Flying);
        frameToViewers(at.Scene, pid, World.SyncUpdate, World.Wings(pid, may));
    }

    public bool Dismount(long pid)
    {
        lock (_lock)
        {
            if (!_riding.Remove(pid, out var mount)) return false;
            Brake(pid);
            bool flew = Buffs.Has(pid, Mounts.Flying);
            foreach (int tid in (int[])[Mounts.Flying, Mounts.Riding, mount.Buff]) Buffs.Remove(pid, tid);
            if (where(pid) is { } at)
            {
                messageToViewers(at.Scene, pid, World.Bind(pid, null, false));
                frameToViewers(at.Scene, pid, World.SyncUpdate, World.Riding(pid, null));
                if (flew) frameToViewers(at.Scene, pid, World.SyncUpdate, World.Wings(pid, false));
            }
            Pace(pid);
            return true;
        }
    }

    // The boost. Its numbers are from the client's scripts combat/buff/1090056 and combat/recovery, only the maximum is not in there.
    public const double MaxBreath = 100;
    const double BreathOut = 2, BreathIn = 0.1; // every half second of a boost, and the share of the maximum that comes back in a second without one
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
            if (skill != Mounts.BoostSkill || Buffs.Has(pid, Mounts.Boost)) return;
            if (!_riding.TryGetValue(pid, out var mount) || !mount.Dash || !Buffs.Has(pid, Mounts.Flying)) return;
            long now = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
            if (_boostRests.TryGetValue(pid, out long until) && now < until - 300) RestBoost(pid, until); // tell the client again
            else if (_breath.GetValueOrDefault(pid, MaxBreath) > 1) Buffs.Give(pid, Mounts.Boost, 1, 0, pid);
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

    /// <summary>The player ends a buff by hand. Only possible for a mount and the boost.</summary>
    public bool EndByHand(long pid, long uid)
    {
        lock (_lock) return _riding.TryGetValue(pid, out var mount) && Buffs.TidOf(pid, uid) is var tid && (tid == mount.Buff ? Dismount(pid) : tid == Mounts.Boost && Brake(pid));
    }
}
