namespace CloudriseReborn;

/// <summary>The gates inside dungeons and their switches, see <see cref="Barriers"/>. A copy remembers in what it has seen which switches are pulled and whether its gate is open.</summary>
sealed partial class Game
{
    const string BarrierOpen = "barrier/open";
    const int PullTime = 2000;

    static Barriers.Barrier? ShutOn(Instance copy) => copy.HasSeen(BarrierOpen) ? null : Barriers.Of(copy.Book, copy.Difficulty);

    /// <summary>The gate as long as it is shut, and the switches.</summary>
    void PresentBarrier(Connection c)
    {
        if (c.Place.Copy is not { } copy || Barriers.Of(copy.Book, copy.Difficulty) is not { } b) return;
        for (int piece = copy.HasSeen(BarrierOpen) ? 1 : 0; piece <= b.Switches.Length; piece++) Present(c, Barriers.Piece(copy.Book, b, piece));
    }

    /// <summary>The bosses behind a gate wait: nobody can hit them over it, and they do not notice anybody.</summary>
    void LockUp(Instance copy)
    {
        if (ShutOn(copy) is { } b) _fight.Shut(copy.Uid, [.. Dungeons.All[copy.Book].Stops[b.Stop].Bosses.Select(x => x.Tid)], true);
    }

    void OpenBarrier(Instance copy)
    {
        if (ShutOn(copy) is not { } b || !copy.See(BarrierOpen)) return;
        _fight.Shut(copy.Uid, [.. Dungeons.All[copy.Book].Stops[b.Stop].Bosses.Select(x => x.Tid)], false);
        long gate = Barriers.Piece(copy.Book, b, 0).Uid;
        foreach (var o in OnScene(copy.Uid)) if (o.Hide(gate)) o.Post(World.SyncLeave, World.Leave([gate]));
    }

    /// <summary>A click on a switch or on the gate. False if it is neither.</summary>
    async Task<bool> BarrierTalk(Connection c, long uid, CancellationToken stop)
    {
        if (!Barriers.IsPiece(uid)) return false;
        if (c.Place.Copy is not { } copy || Barriers.Of(copy.Book, copy.Difficulty) is not { } b || Barriers.PieceOf(copy.Book, b, uid) is not (>= 0 and var piece)) return true;
        int Left() => Enumerable.Range(1, b.Switches.Length).Count(n => !copy.HasSeen($"switch/{n}"));
        if (piece == 0) { await Tell(c, $"The gate is locked. {(Left() == 1 ? "One more switch opens" : $"{Left()} switches open")} it", stop); return true; }
        var lever = Barriers.Piece(copy.Book, b, piece);
        if (!Allowed(c, IsNear(c.Place, lever), "switch too far away")) return true;
        if (copy.HasSeen($"switch/{piece}")) { await Tell(c, "Somebody has pulled this switch already", stop); return true; }
        await Cast(c, PullTime, "Pulling the switch", () =>
        {
            if (c.Place.Copy != copy || !Allowed(c, IsNear(c.Place, lever), "switch too far away") || !copy.See($"switch/{piece}")) return Task.FromResult(false);
            Program.Log($"Switch {piece} of map {copy.Map} pulled on copy {copy.Uid}");
            if (Left() is > 0 and var more) TellCopy(copy, more == 1 ? "The switch gives way. One more, and the gate opens" : $"The switch gives way. {more} more, and the gate opens");
            else { OpenBarrier(copy); TellCopy(copy, "Something heavy moves: the gate to the next boss is open"); }
            return Task.FromResult(true);
        }, stop);
        return true;
    }

    /// <summary>While the gate is shut nobody gets past it.</summary>
    async Task HoldAtGate(Connection c, CancellationToken stop)
    {
        if (c.Place.Copy is not { } copy || ShutOn(copy) is not { } b) return;
        var boss = Dungeons.All[copy.Book].Stops[b.Stop].Bosses[0].Place;
        double dx = c.Place.X - boss[0], dy = c.Place.Y - boss[1];
        if (Math.Abs(c.Place.Z - boss[2]) > 500 || Math.Sqrt(dx * dx + dy * dy) >= Barriers.Reach(b, boss)) return;
        double gx = b.At[0] - boss[0], gy = b.At[1] - boss[1], far = Math.Sqrt(gx * gx + gy * gy);
        double x = b.At[0] + gx / far * 250, y = b.At[1] + gy / far * 250;
        await LiftTo(c, c.Place with { X = x, Y = y, Z = Floor.At(copy.Map, x, y, b.At[2]), Face = c.Place.Face }, stop);
        await Tell(c, "The gate is locked. Somewhere there are switches for it", stop);
    }

    /// <summary>Right in front of a boss, for whoever looks at a single fight. A gate on the way there is no longer in the way.</summary>
    Place Visiting(Place now, Quests.Npc boss)
    {
        if (now.Copy is { } copy && ShutOn(copy) is { } b && Dungeons.All[copy.Book].Stops[b.Stop].Bosses.Any(x => x.Tid == boss.Tid)) OpenBarrier(copy);
        return BeforeIt(now, boss);
    }
}
