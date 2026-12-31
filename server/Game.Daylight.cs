namespace CloudriseReborn;

/// <summary>Day and night on the maps that know both, see <see cref="Daylight"/>.</summary>
sealed partial class Game
{
    async Task ShowDaylight(Connection c, CancellationToken stop)
    {
        foreach (var m in Daylight.Tell(c.Place, DateTime.Now, 0)) await c.Send(stop, Convert.ToInt32(m[0]), m[1..]);
    }

    /// <summary>The next part of the day has begun: the clock beside the small map goes on, and if it gets light or dark everybody sees it.</summary>
    async Task RunDaylight(CancellationToken stop)
    {
        using var clock = new PeriodicTimer(TimeSpan.FromSeconds(10));
        int before = Daylight.At(DateTime.Now).Part;
        try
        {
            while (await clock.WaitForNextTickAsync(stop))
            {
                var now = DateTime.Now;
                int part = Daylight.At(now).Part;
                if (part == before) continue;
                bool turns = Daylight.IsNight(part) != Daylight.IsNight(before);
                before = part;
                Connection[] all;
                lock (_world) all = [.. _online.Values.Where(o => o.InWorld)];
                foreach (var c in all)
                    foreach (var m in Daylight.Tell(c.Place, now, Daylight.Fades))
                        if (turns && c.Place.Copy is null && Daylight.Changes(c.Place.Map) || !Equals(m[0], Daylight.Shines)) c.Post(World.ScriptFrame, Pickle.Pack(m));
            }
        }
        catch (OperationCanceledException) { }
    }
}
