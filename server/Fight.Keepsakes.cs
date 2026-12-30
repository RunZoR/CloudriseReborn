namespace CloudriseReborn;

/// <summary>
/// Long effects stay with a character while the player is away: a meal, a potion for half an hour, the fortune of the day, the wait for the next Blade Heart. The original saved nearly
/// everything (combat/server/combat_system, combat_save_buffs): of some the time stood still meanwhile (time_type 0), of others it went on (1), the rest ended (2). Here only what lasts
/// a minute or longer is kept, the rest belongs to a fight that is over by then.
/// </summary>
sealed partial class Fight
{
    const int KeptFrom = 60_000, WorthIt = 5_000;
    /// <summary>The creature of a Fox Mage comes with a skill, not by itself.</summary>
    const int SpiritCalled = 1080007;

    /// <summary>What a player takes along when he leaves: each with its stacks and how much of it is left, or when it ends.</summary>
    public LuaTable Carried(long pid)
    {
        long now = Buffs.Now;
        var t = new LuaTable();
        lock (_lock)
            foreach (var b in Buffs.AllOf(pid))
                if (b.Tid != SpiritCalled && b.Ends - now >= WorthIt && b.Time >= KeptFrom && Buffs.KindOf(b.Tid) is { Offline: 0 or 1 } kind)
                    t.Array.Add(new LuaTable((long)b.Tid, (long)b.Stack, kind.Offline == 0 ? b.Ends - now : 0L, kind.Offline == 1 ? b.Ends : 0L));
        return t;
    }

    /// <summary>And what of it he still has when he comes back.</summary>
    public void CarryBack(long pid, LuaTable? kept)
    {
        long now = Buffs.Now;
        foreach (var x in kept?.Array ?? [])
            if (x is LuaTable { Array: [long tid, long stacks, long left, long end] } && (left > 0 ? left : end - now) is >= WorthIt and var time)
                Endow(pid, (int)tid, (int)Math.Clamp(stacks, 1, 999), (int)Math.Min(time, int.MaxValue));
    }
}
