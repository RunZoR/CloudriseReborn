namespace CloudriseReborn;

/// <summary>
/// A click on a travel point of the map. On the original server the player walked or rode there by himself: he got the buff "Navigation" and the server led him along the way, as its
/// program (combat/buff/10201 of the client) still says. Any key for walking ends it, and Alt+G begins again. Here the client looks for the way, as it does for every walk that asks it
/// to (frame 14, way 1). Travel points on other maps are reached at once: which one leads from map to map stood in a script only the original server had.
/// </summary>
sealed partial class Game
{
    const double AtGoal = 300;                  // from the travel point
    const int Reaper = 5;
    const int LooksEvery = 500, RemindAt = 3, GiveUpAt = 8; // milliseconds between two looks. After so many of them without a step he is sent on his way again, or set down there

    /// <summary>Somebody who walks to a travel point by himself.</summary>
    public sealed class Trip(Place goal, Place from)
    {
        public readonly Place Goal = goal;
        public Place Last = from;
        public int Stands; // looks without a step
        public double Way; // how far he has come
    }

    /// <summary>The way to a travel point: on foot or on the mount if it is on this map, otherwise at once. A Reaper may dive there under the ground, the client asks him first.</summary>
    async Task TravelTo(Connection c, Travel.Station station, bool dives, CancellationToken stop)
    {
        long pid = Pid(c.Selected!);
        dives &= c.Items!.Vocation == Reaper && station.Map == c.Place.Map && c.Place.Copy is null;
        if (dives && _fight.Dive(pid, c.Place with { X = station.Place.X, Y = station.Place.Y, Z = station.Place.Z, Face = station.Place.Face })) { EndTrip(c); return; }
        bool walks = Config.Now.WalkToTravelPoints && !dives && station.Map == c.Place.Map && c.Place.Copy is null && Flat(c.Place, station.Place) > AtGoal
            && !_fight.HasWings(pid) && _fight.DeathOf(pid) is null && _fight.Endow(pid, Mounts.Navigation);
        if (!walks) { EndTrip(c); await GoTo(c, station.Place, stop); return; }
        var trip = c.Trip = new(station.Place, c.Place);
        SetOut(c, trip);
        c.Log($"Walks to the travel point {station.Name}, {Flat(c.Place, trip.Goal):0} away");
        _ = Accompany(c, trip, stop);
    }

    /// <summary>A skill has brought a player to a place far away on his map (<see cref="Fight.Lifted"/>).</summary>
    async Task Lift(long pid, Place to)
    {
        Connection? c;
        lock (_world) c = _online.GetValueOrDefault(pid);
        if (c is null) return;
        await With(c, CancellationToken.None, () => c.InWorld && c.Place.Scene == to.Scene && _fight.DeathOf(pid) is null ? LiftTo(c, to, CancellationToken.None) : Task.CompletedTask);
    }

    static double Flat(Place a, Place b) => Math.Sqrt(Math.Pow(a.X - b.X, 2) + Math.Pow(a.Y - b.Y, 2));

    void SetOut(Connection c, Trip trip) => c.Post(World.MoveToPosition, World.Lead(Pid(c.Selected!), c.Place, trip.Goal, Running * Math.Max(1, _fight.PaceOf(Pid(c.Selected!)))));

    /// <summary>Looks after him until he is there, goes his own way or gets no further.</summary>
    async Task Accompany(Connection c, Trip trip, CancellationToken stop)
    {
        try
        {
            while (c.Trip == trip)
            {
                await Task.Delay(LooksEvery, stop);
                await With(c, stop, () => c.Trip == trip ? Look(c, trip, stop) : Task.CompletedTask);
            }
        }
        catch (Exception e) when (e is OperationCanceledException or IOException or ObjectDisposedException) { }
    }

    async Task Look(Connection c, Trip trip, CancellationToken stop)
    {
        if (!c.InWorld || c.Selected is not { } me || c.Place.Map != trip.Goal.Map || c.Place.Copy is not null) { EndTrip(c); return; }
        long pid = Pid(me);
        // A key for walking has ended the buff, or a blow, or something else that takes buffs away. He stops where he is.
        if (!_fight.Carries(pid, Mounts.Navigation)) { c.Trip = null; if (_fight.DeathOf(pid) is null) c.Post(World.MoveStop, World.Halt(pid, c.Place)); return; }
        if (Flat(c.Place, trip.Goal) <= AtGoal) { c.Log("Has arrived at the travel point"); EndTrip(c); return; }
        double step = Flat(c.Place, trip.Last);
        trip.Way += step;
        trip.Last = c.Place;
        trip.Stands = step > 20 ? 0 : trip.Stands + 1;
        if (trip.Stands > 0 && _fight.IsFighting(pid)) EndTrip(c); // somebody has stopped him
        else if (trip.Stands >= GiveUpAt)
        {
            // The client knows no way, or does not go it. Nobody shall stand around because of that.
            c.Log($"Got no further on the way to the travel point after {trip.Way:0}, set down there");
            EndTrip(c);
            await GoTo(c, trip.Goal, stop);
        }
        else if (trip.Stands > 0 && trip.Stands % RemindAt == 0) SetOut(c, trip);
    }

    void EndTrip(Connection c)
    {
        if (c.Trip is null) return;
        c.Trip = null;
        if (c.Selected is { } me) _fight.Strip(Pid(me), Mounts.Navigation);
    }

    // ---- After another player ----

    // From how near somebody can begin, when he has lost the other one, from where on he goes and how near he comes (combat/buff/2015)
    const double FollowsFrom = 1000, LosesAt = 3000, SetsOut = 150, Behind = 100;
    const int FollowEvery = 500;

    /// <summary>Somebody who goes after another player by himself.</summary>
    public sealed class Heels(long whom, string name)
    {
        public readonly long Whom = whom;
        public readonly string Name = name;
        public Place? Told; // where he has been sent last
    }

    /// <summary>
    /// "Follow" in the menu of a player. He gets a buff and is led after the other one, a little behind him. Any key for walking ends it: the client gives the buff back
    /// (modules/control/logic_move). It leaves the way to the client like every other walk.
    /// </summary>
    async Task<bool> FollowButton(Connection c, object?[] values, CancellationToken stop)
    {
        if (values is not [long whom, ..]) return false;
        long me = Pid(c.Selected!);
        Connection? other;
        lock (_world) other = _online.GetValueOrDefault(whom);
        if (other is not { InWorld: true, Selected: { } they } || whom == me) { await Hint(c, "只能跟随玩家", stop); return true; }
        if (_fight.IsFoe(me, whom)) { await Hint(c, "不能跟随敌对玩家", stop); return true; }
        if (other.Place.Scene != c.Place.Scene || Flat(c.Place, other.Place) > FollowsFrom) { await Hint(c, "需要靠近目标", stop); return true; }
        if (_fight.DeathOf(me) is not null || !_fight.Endow(me, Mounts.Following)) return true;
        EndTrip(c);
        var heels = c.Heels = new(whom, NameOf(other));
        c.Log($"Follows {heels.Name}");
        _ = KeepUp(c, heels, stop);
        return true;
    }

    /// <summary>A line of the original in the middle of the screen, in the language of the client.</summary>
    static Task Hint(Connection c, string text, CancellationToken stop, params string[] names)
    {
        static string Quoted(string t) => "\"" + t.Replace("\\", "\\\\").Replace("\"", "\\\"") + "\"";
        string line = $"L({Quoted(text)})";
        return c.Send(stop, World.ChatMessage, 62, "", new LText(names.Length == 0 ? line : $"B({line},{string.Join(',', names.Select(Quoted))})"), null);
    }

    async Task KeepUp(Connection c, Heels heels, CancellationToken stop)
    {
        try
        {
            while (c.Heels == heels)
            {
                await With(c, stop, () => c.Heels == heels ? StepAfter(c, heels, stop) : Task.CompletedTask);
                await Task.Delay(FollowEvery, stop);
            }
        }
        catch (Exception e) when (e is OperationCanceledException or IOException or ObjectDisposedException) { }
    }

    async Task StepAfter(Connection c, Heels heels, CancellationToken stop)
    {
        Connection? other;
        lock (_world) other = _online.GetValueOrDefault(heels.Whom);
        long me = c.Selected is { } actor ? Pid(actor) : 0;
        async Task End(string text, params string[] names)
        {
            c.Heels = null;
            if (me == 0) return;
            _fight.Strip(me, Mounts.Following);
            if (!c.InWorld) return;
            if (_fight.DeathOf(me) is null) c.Post(World.MoveStop, World.Halt(me, c.Place));
            await Hint(c, text, stop, names);
        }
        if (me == 0 || !c.InWorld || c.Trip is not null || _fight.DeathOf(me) is not null || !_fight.Carries(me, Mounts.Following)) await End("你停止了对{1}的跟随", heels.Name);
        else if (other is not { InWorld: true } || other.Place.Scene != c.Place.Scene) await End("找不到目标");
        else if (_fight.IsFoe(me, heels.Whom)) await End("不能跟随敌对玩家");
        else if (Flat(c.Place, other.Place) is var way && way > LosesAt) await End("与跟随目标距离过远");
        else if (way > SetsOut)
        {
            double turn = Math.Atan2(c.Place.Y - other.Place.Y, c.Place.X - other.Place.X);
            var to = other.Place with { X = other.Place.X + Math.Cos(turn) * Behind, Y = other.Place.Y + Math.Sin(turn) * Behind };
            if (heels.Told is { } told && Flat(told, to) < 50) return;
            heels.Told = to;
            c.Post(World.MoveToPosition, World.Lead(me, c.Place, to, Running * Math.Max(1, _fight.PaceOf(me))));
        }
        else heels.Told = null;
    }
}
