namespace CloudriseReborn;

/// <summary>
/// Skills that take somebody to another place. A Reaper dives under the ground to a travel point of his map (1063004 only opens the map, 1063005 is the way) and brings the fallen to his
/// side (1063012), a Spellsword sets a marker (1033069) and brings whoever stands around him there (1053062). Their programs decide who and where to, the way itself is left to the server.
/// </summary>
sealed partial class Fight
{
    const int Dives = 1063005;
    const double StepAtMost = 10_000; // the client shoves its figure that far, everything else is a journey

    /// <summary>Rows no skill of a class names, for the export.</summary>
    public static readonly (string Kind, int Id)[] OfJourneys = [("skill", Dives)];

    /// <summary>A program has brought somebody to a place far away on his map: who, and where to.</summary>
    public event Action<long, Place>? Lifted;

    /// <summary>Somebody brings a fallen player to another place: who, and where he lies now.</summary>
    public event Action<long, Place>? Dragged;

    /// <summary>A Reaper has chosen a travel point of his map. False without the programs or if he cannot use a skill.</summary>
    public bool Dive(long pid, Place to)
    {
        bool goes;
        lock (_lock) goes = where(pid)?.Scene == to.Scene && _stage?.Dive(pid, to) == true;
        Settle();
        return goes;
    }

    /// <summary>A program puts a player somewhere at once. Dark: with a black picture in between, however near it is. Called with the lock held.</summary>
    void Blink(long pid, double x, double y, double z, bool dark = false)
    {
        if (where(pid) is not { } at) return;
        double way = Math.Sqrt((x - at.X) * (x - at.X) + (y - at.Y) * (y - at.Y) + (z - at.Z) * (z - at.Z));
        var to = at with { X = x, Y = y, Z = Floor.At(at.Map, x, y, z) };
        if (_fallen.ContainsKey(pid)) { if (way <= StepAtMost) Dragged?.Invoke(pid, to); }
        else if (dark || way > StepAtMost) { Halt(pid); Lifted?.Invoke(pid, to); }
        else Carry(pid, x, y, z, way / 0.05);
    }

    sealed partial class Stage
    {
        public bool Dive(long pid, Place to)
        {
            if (Of(pid) is not { IsGone: false } who) return false;
            var with = new Lua.Table { [1L] = to.X, [2L] = to.Y, [3L] = to.Z, [4L] = to.Face };
            return Safely("dive", () => Told(who, Dives, pid, null, with) == 0);
        }
    }
}
