namespace CloudriseReborn;

/// <summary>Fishing in the game: the rod in the hand, the answer to the ring, the gleaming spots only their finder sees, and the catch. How the cast runs is in Fight.Fishing.cs.</summary>
sealed partial class Game
{
    /// <summary>When the ring began and when the player has stopped it, by the clock of the client.</summary>
    const int RingStopped = 524;

    internal static long FishingWeek => Loot.Period(3, DateTime.Now);

    /// <summary>The cast runs under the lock of the fight and cannot wait for the bag, so it goes by what was in there last. What counts in the end is the bag itself, see <see cref="Land"/>.</summary>
    static void PackTackle(Connection c) => c.Tackle = c.Items is { } bag ? new(Fishing.Baits.ToDictionary(b => b.Item, b => bag.Count(b.Item)), bag.HasRoom) : null;

    bool FishingMessage(Connection c, int msg, object?[] a)
    {
        if (msg != RingStopped || !c.InWorld) return false;
        static double? Moment(object? v) => Lua.Number(v) is { } n ? Lua.Real(n) : null;
        if (Moment(a.ElementAtOrDefault(0)) is not { } start || Moment(a.ElementAtOrDefault(1)) is not { } finish || !_fight.Reel(Pid(c.Selected!), start, finish)) c.Log("There is no bite to answer, or not in this time");
        return true;
    }

    /// <summary>Takes the rod into the hand or puts it away. False if the item is none.</summary>
    async Task<bool> UseRod(Connection c, int place, int slot, CancellationToken stop)
    {
        if (c.Items is not { } bag || bag.At(place, slot) is not { } item || !Fishing.Rods.TryGetValue(item.Tid, out int buff)) return false;
        long pid = Pid(c.Selected!);
        bag.Refuse(place, slot); // it is not used up
        if (place != Bag.Pack || !_fight.IsCalm(pid) || c.Watching is not null || _fight.Ridden(pid) is not null) await Tell(c, "The rod cannot be used now.", stop);
        else
        {
            PackTackle(c);
            if (_fight.TakeRod(pid, buff) is null) await Tell(c, "Fishing needs the skill programs of the client, which this server does not use.", stop);
        }
        return true;
    }

    /// <summary>The spots this player has not emptied this week, on arrival.</summary>
    void PresentGleaming(Connection c)
    {
        c.Gleaming = [];
        if (c.Place.Copy is not null || c.Items is not { } bag) return;
        long week = FishingWeek;
        c.Gleaming = [.. Fishing.SpotsOn(c.Place.Map).Select((s, i) => (i, s)).Where(s => !bag.HasEmptied(c.Place.Map, s.i, week))];
        foreach (var (index, spot) in c.Gleaming) Present(c, Fishing.FigureOf(index, spot));
    }

    /// <summary>The end of a cast. Bait, catch and spot change together or not at all, and nothing is lost to a full bag.</summary>
    async Task Land(long pid, Fight.Catch it)
    {
        Connection? c;
        lock (_world) c = _online.GetValueOrDefault(pid);
        if (c is null) return;
        await With(c, CancellationToken.None, async () =>
        {
            if (c.Items is not { } bag || c.Selected is not { } me || Pid(me) != pid || !Holds(c) || !c.InWorld || c.Place.Map != it.Map || _fight.DeathOf(pid) is not null) return;
            long week = FishingWeek;
            if (it.Spot >= 0 && bag.HasEmptied(it.Map, it.Spot, week)) return;
            if (bag.Count(it.Bait) < 1) { await Tell(c, "The bait is gone, and so is the fish.", CancellationToken.None); return; }
            if (!bag.CanHold([new(it.Item, 1)])) { await Tell(c, "Your bag is full. The fish got away, your bait is still there.", CancellationToken.None); return; }
            if (!bag.Remove(it.Bait, 1)) return;
            bag.Give(it.Item, 1);
            if (it.Spot >= 0)
            {
                bag.Empties(it.Map, it.Spot, week);
                c.Gleaming = [.. c.Gleaming.Where(s => s.Index != it.Spot)];
                if (c.Hide(Fishing.UidOf(it.Spot))) c.Post(World.SyncLeave, World.Leave([Fishing.UidOf(it.Spot)]));
            }
            c.Log($"Caught {it.Item} with {it.Bait}{(it.Spot >= 0 ? $" at spot {it.Spot}" : "")}, ring {it.How}");
            await ItemNews(c, CancellationToken.None);
            PackTackle(c);
            _fight.Baited(pid, it.Hooks, bag.Count(it.Bait));
        });
    }
}
