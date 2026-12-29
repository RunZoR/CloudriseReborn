namespace CloudriseReborn;

/// <summary>
/// A click on a travel point of the map. On the original server the player walked or rode there by himself: he got the buff "Navigation" and the server led him along the way, as its
/// program (combat/buff/10201 of the client) still says. Any key for walking ends it, and Alt+G begins again. Here the client looks for the way, as it does for every walk that asks it
/// to (frame 14, way 1). Travel points on other maps are reached at once: which one leads from map to map stood in a script only the original server had.
/// </summary>
sealed partial class Game
{
    const double AtGoal = 300;                  // from the travel point
    const int LooksEvery = 500, RemindAt = 3, GiveUpAt = 8; // milliseconds between two looks. After so many of them without a step he is sent on his way again, or set down there

    /// <summary>Somebody who walks to a travel point by himself.</summary>
    public sealed class Trip(Place goal, Place from)
    {
        public readonly Place Goal = goal;
        public Place Last = from;
        public int Stands; // looks without a step
        public double Way; // how far he has come
    }

    /// <summary>The way to a travel point: on foot or on the mount if it is on this map, otherwise at once.</summary>
    async Task TravelTo(Connection c, Travel.Station station, bool leaps, CancellationToken stop)
    {
        long pid = Pid(c.Selected!);
        bool walks = Config.Now.WalkToTravelPoints && !leaps && station.Map == c.Place.Map && c.Place.Copy is null && Flat(c.Place, station.Place) > AtGoal
            && !_fight.HasWings(pid) && _fight.DeathOf(pid) is null && _fight.Endow(pid, Mounts.Navigation);
        if (!walks) { EndTrip(c); await GoTo(c, station.Place, stop); return; }
        var trip = c.Trip = new(station.Place, c.Place);
        SetOut(c, trip);
        c.Log($"Walks to the travel point {station.Name}, {Flat(c.Place, trip.Goal):0} away");
        _ = Accompany(c, trip, stop);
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
}
