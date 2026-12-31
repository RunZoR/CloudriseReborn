namespace CloudriseReborn;

/// <summary>
/// One actor carries another one: an enemy hangs on the spear of a Spearmaster, a Reaper hides in the body of his victim, a Fox Mage sits on the head of a friend, a boss holds somebody.
/// The programs say who carries whom and where (SetBindMaster, UnSetBindMaster), the clients show it (message 484 with a row of model_binds, modules/bind). Here the one who is carried
/// goes wherever the other one goes.
/// </summary>
sealed partial class Fight
{
    /// <param name="Seat">A row of model_binds: where on the other one, and how somebody sits or lies there.</param>
    /// <param name="Told">What the clients got.</param>
    sealed record Bond(long Carrier, int Seat, object?[] Told);
    readonly Dictionary<long, Bond> _bonds = [];
    const int LandsWithin = 1500; // milliseconds in which the client may still name the place where it has set its player down

    /// <summary>Who carries somebody, 0 if nobody does.</summary>
    public long CarrierOf(long who) { lock (_lock) return _bonds.GetValueOrDefault(who)?.Carrier ?? 0; }

    /// <summary>Whom somebody carries on this place of his, 0 if nobody is there.</summary>
    long OnSeat(long carrier, int seat) => _bonds.FirstOrDefault(b => b.Value.Carrier == carrier && b.Value.Seat == seat).Key;

    /// <summary>Where a player is who does not walk by himself, null if he does.</summary>
    public Place? RidesTo(long pid) { lock (_lock) return _bonds.TryGetValue(pid, out var bond) && SameScene(pid, bond.Carrier) ? Whereabouts(bond.Carrier) : null; }

    /// <summary>Takes somebody along. Ms: for how long at most, 0 until a program sets him down. The other values place him more exactly and go to the clients as they are.</summary>
    void Tie(long who, long carrier, int seat, double ms, params object?[] exactly)
    {
        if (who == carrier || CarrierOf(carrier) == who || Whereabouts(who) is not { } from || Whereabouts(carrier) is not { } to || !SameScene(who, carrier)) return;
        var e = _enemies.GetValueOrDefault(who);
        // Our own rule: a player lifts nobody whom a blow could not move either, unless it lies there to be carried.
        if (e is { Role: not { Carried: > 0 } } && !_enemies.ContainsKey(carrier) && IsFirm(who)) return;
        object?[] told = [484L, who, carrier, (long)seat, exactly.ElementAtOrDefault(0), true, exactly.ElementAtOrDefault(1), exactly.ElementAtOrDefault(2), null, exactly.ElementAtOrDefault(3)];
        var bond = _bonds[who] = new(carrier, seat, told);
        if (e is not null) Stand(e, Environment.TickCount64); else { Halt(who); StopActing(who); }
        Tell(who, told);
        if (ms > 0) _ = Later((int)Math.Min(ms, int.MaxValue), () => { lock (_lock) if (_bonds.GetValueOrDefault(who) == bond) Untie(who); });
    }

    /// <summary>Sets somebody down where the other one is now.</summary>
    void Untie(long who)
    {
        if (!_bonds.Remove(who, out var bond)) return;
        Tell(who, [484L, who, null, (long)bond.Seat, null, true]);
        if (_enemies.TryGetValue(who, out var e))
        {
            if (e.Dead || Whereabouts(bond.Carrier) is not { } at) return;
            e.NextAct = Math.Max(e.NextAct, Environment.TickCount64 + 300);
            double way = at.Face * Math.PI / 180;
            Slide(e, Along(at, at.X + Math.Cos(way) * 120, at.Y + Math.Sin(way) * 120) with { Face = (at.Face + 180) % 360 }, 1);
        }
        else Carried(who, LandsWithin, 2000);
    }

    void UntieAll(long carrier) { foreach (long who in _bonds.Where(b => b.Value.Carrier == carrier).Select(b => b.Key).ToArray()) Untie(who); }

    /// <summary>Everybody who is carried is where the other one is. If one of the two has gone or fallen it is over.</summary>
    void KeepTies()
    {
        foreach (var (who, bond) in _bonds.ToArray())
        {
            if (Lies(who) || Lies(bond.Carrier) || !SameScene(who, bond.Carrier) || Whereabouts(bond.Carrier) is not { } at) { Untie(who); continue; }
            if (_enemies.TryGetValue(who, out var e)) e.Npc = e.Npc with { X = (float)at.X, Y = (float)at.Y, Z = (float)at.Z, Face = (float)at.Face };
        }
        bool Lies(long one) => _enemies.TryGetValue(one, out var e) ? e.Dead : _fallen.ContainsKey(one) || where(one) is null;
    }

    bool SameScene(long one, long other) => SceneOf(one) is { } scene && scene == SceneOf(other);
    void Tell(long who, object?[] message) { if (SceneOf(who) is { } scene) messageToViewers(scene, who, message); }
}
