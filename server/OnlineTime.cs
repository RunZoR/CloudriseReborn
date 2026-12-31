namespace CloudriseReborn;

/// <summary>
/// How long a character has been in the world, map loads included. Kept apart from the quests: a second sign-in ends it from another connection,
/// which must not touch what the first one is still changing.
/// </summary>
sealed class OnlineTime(long milliseconds = 0)
{
    readonly object _gate = new();
    long _milliseconds = Math.Max(0, milliseconds);
    long? _since; // on the clock of the server, null while nobody plays

    public long Milliseconds { get { lock (_gate) return _milliseconds; } }

    /// <summary>Counted so far, also what is not saved yet.</summary>
    public long At(long now) { lock (_gate) return _milliseconds + (_since is long since ? Math.Max(0, now - since) : 0); }

    public static OnlineTime From(LuaTable? t) => new(t?["ms"] is long ms ? ms : 0);

    /// <summary>Entering the world. Does nothing if it runs already.</summary>
    public void Begin(long now) { lock (_gate) _since ??= now; }

    /// <summary>Adds what has passed since the last time. Returns what to save, null if it does not run.</summary>
    public LuaTable? Count(long now, bool end)
    {
        lock (_gate)
        {
            if (_since is not long since) return null;
            _milliseconds += Math.Max(0, now - since);
            _since = end ? null : now;
            return new LuaTable().Set("ms", _milliseconds);
        }
    }
}
