namespace CloudriseReborn;

/// <summary>Riding. In the original it is a buff too. Fighting and riding exclude each other: whoever fights cannot mount, and a blow of an enemy throws the rider off.</summary>
sealed partial class Fight
{
    readonly Dictionary<long, Mounts.Mount> _riding = [];
    readonly HashSet<long> _fallen = []; // dead until they arrive somewhere again

    public Mounts.Mount? Ridden(long pid) { lock (_lock) return _riding.GetValueOrDefault(pid); }

    /// <summary>False in a fight, dead or on a mount already.</summary>
    public bool Mount(long pid, Mounts.Mount mount)
    {
        lock (_lock)
        {
            if (where(pid) is not { } at || _players.ContainsKey(pid) || _fallen.Contains(pid) || Buffs.IsHelpless(pid) || !_riding.TryAdd(pid, mount)) return false;
            frameToViewers(at.Map, pid, World.SyncUpdate, World.Riding(pid, mount));
            Buffs.Give(pid, mount.Buff, 1, 0, pid);
            messageToViewers(at.Map, pid, World.Bind(pid, mount, true));
            Buffs.Give(pid, Mounts.Riding, 1, 0, pid, new LuaTable().Set("buff.dwBindID", mount.Bind)); // the client's scripts ask this one which model it is
            Wings(pid, mount, at.Map);
            Pace(pid);
            return true;
        }
    }

    // Flying begins and ends in the client, this buff only allows it.
    void Wings(long pid, Mounts.Mount mount, int map)
    {
        bool may = mount.Flies && Mounts.CanFlyOn(map);
        if (may && !Buffs.Has(pid, Mounts.Flying)) Buffs.Give(pid, Mounts.Flying, 1, 0, pid);
        if (!may) Buffs.Remove(pid, Mounts.Flying);
    }

    public bool Dismount(long pid)
    {
        lock (_lock)
        {
            if (!_riding.Remove(pid, out var mount)) return false;
            foreach (int tid in (int[])[Mounts.Flying, Mounts.Riding, mount.Buff]) Buffs.Remove(pid, tid);
            if (where(pid) is { } at)
            {
                messageToViewers(at.Map, pid, World.Bind(pid, null, false));
                frameToViewers(at.Map, pid, World.SyncUpdate, World.Riding(pid, null));
            }
            Pace(pid);
            return true;
        }
    }

    /// <summary>The player ends a buff by hand. Only possible for a mount.</summary>
    public bool EndByHand(long pid, long uid)
    {
        lock (_lock) return _riding.TryGetValue(pid, out var mount) && Buffs.TidOf(pid, uid) == mount.Buff && Dismount(pid);
    }
}
