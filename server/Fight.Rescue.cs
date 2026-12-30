namespace CloudriseReborn;

/// <summary>
/// Raising the fallen, and two healers who bend death. The Fox Mage can lend a life for half a minute (1083506): then the player falls again, and the same skill does nothing for him for ten
/// minutes. A healer of class 5 goes on as a spirit after a deadly blow, nothing hurts him, and falls when the time is over (passive 14, buff 1060052). The programs of these buffs came with the
/// client. What the original server added to them, who gets an offer and when, stands here.
/// </summary>
sealed partial class Fight
{
    /// <summary>A fallen player may be raised: who, by whom, and which death it is.</summary>
    public event Action<long, long, long>? Raised;
    const double RescueStep = 200; // whoever goes further than this while raising somebody has broken it off

    readonly Dictionary<long, (int Skill, long Since)> _raising = []; // by the healer
    readonly Dictionary<long, long> _lent = [];                       // who has only got a life for a while, and from whom

    /// <summary>Whether a skill raises its target now. One of them helps the living in another way, and one helps a spirit in advance.</summary>
    bool RaisesNow(int skill, long target)
    {
        lock (_lock) return _fallen.ContainsKey(target) || skill == Combat.LendsLife && Buffs.Has(target, Combat.Spirit);
    }

    /// <summary>A healer begins to raise somebody. The tables only have what follows the bar of a skill, so its time comes on top.</summary>
    void BeginRaising(long by, Place from, World.Cast cast, int time)
    {
        long since = Environment.TickCount64;
        lock (_lock)
        {
            _raising[by] = (cast.Skill, since);
            time += Lua.Number(_stage?.Library.Row("skill", cast.Skill)?["cast_time"]) is { } bar ? (int)Lua.Real(bar) : 0;
        }
        _ = Later(Math.Clamp(time, 0, 15_000), () => Raise(by, from, cast, since));
    }

    /// <summary>He has let go of it, or something has stopped him. A skill with a bar is as ready as before. Called with the lock held.</summary>
    bool StopRaising(long by)
    {
        if (!_raising.Remove(by, out var it)) return false;
        Cooling.Filled(by, it.Skill, false);
        return true;
    }

    /// <summary>The skill of a healer has raised somebody. It is only an offer, the fallen player decides.</summary>
    void Raise(long by, Place from, World.Cast cast, long since)
    {
        lock (_lock)
        {
            if (!_raising.TryGetValue(by, out var it) || it != (cast.Skill, since)) return; // broken off, or begun anew
            if (_fallen.ContainsKey(by) || where(by) is not { } at || at.Scene != from.Scene || Math.Abs(at.X - from.X) + Math.Abs(at.Y - from.Y) > RescueStep || IsStopped(by, since)) { StopRaising(by); return; }
            _raising.Remove(by);
            Cooling.Filled(by, cast.Skill, true);
            long whom = cast.Target;
            bool lends = cast.Skill == Combat.LendsLife;
            if (where(whom) is not { } there || there.Scene != at.Scene || Buffs.Has(whom, Combat.Rescue) || lends && Buffs.Has(whom, Combat.Overdrawn)) return;
            if (Math.Abs(there.X - at.X) > HelpReach || Math.Abs(there.Y - at.Y) > HelpReach) return;
            if (_fallen.TryGetValue(whom, out long death))
            {
                Buffs.Give(whom, Combat.Rescue, 1, 0, by);
                if (lends) _lent[whom] = by; else _lent.Remove(whom);
                Raised?.Invoke(whom, by, death);
            }
            else if (lends && Buffs.Has(whom, Combat.Spirit)) Bless(whom, by, [new(Combat.LentForLater, 1, 0)]);
        }
    }

    /// <summary>A program raises somebody: a healer of class 5 who was a spirit takes a green heart of the group for himself (passive 1060214). Called with the lock held.</summary>
    void RaisedByProgram(long whom, long by)
    {
        if (!_fallen.TryGetValue(whom, out long death) || where(whom) is not { } at || Buffs.Has(whom, Combat.Rescue) || _hearts.GetValueOrDefault(at.Scene)?.Spend(1) != true) return;
        ShowHearts(at.Scene);
        Buffs.Give(whom, Combat.Rescue, 1, 0, by);
        _lent.Remove(whom);
        Raised?.Invoke(whom, by, death);
    }

    /// <summary>
    /// A program lets a player fall (Kill): a spirit when its time is over, a life that was only lent. No damage does it, so nothing that keeps alive counts. Called with the lock held.
    /// </summary>
    /// <param name="kind">1 an enemy, 2 another player, 3 himself.</param>
    void LetFall(long pid, int kind, long by)
    {
        if (_fallen.ContainsKey(pid) || where(pid) is not { } at) return;
        var p = Fighting(pid, Environment.TickCount64);
        if (_stage?.Saves(pid, kind, by, null) is > 0 and var left) p.Part = Math.Min(1, left / statsOf(pid).Health);
        else if (_kept.TryGetValue(pid, out int times)) (p.Part, _kept[pid]) = (1, times + 1);
        else
        {
            _stage?.Fell(pid, by);
            _fell.Add((pid, MarkFallen(pid, at.Scene, true)));
            return;
        }
        frameToViewers(at.Scene, pid, World.SyncUpdate, World.Health(pid, p.Part, true));
    }
}
