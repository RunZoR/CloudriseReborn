namespace CloudriseReborn;

/// <summary>
/// Which skills a player has to wait for. The client starts the cooldown of its own figure itself, with the same tables. The server keeps
/// its own account, turns down what comes too early and restores the cooldowns when the player enters a map.
/// </summary>
sealed class Cooldowns
{
    /// <summary>Client messages: all cooldowns of the own figure as { [skill] = end }, and a single one (player, skill, end). Ends are server times in ms.</summary>
    public const int All = 336, One = 548;
    /// <summary>All charges, and some of them: { [group] = { curr_layer, start_time, end_time } }. The end is when the next one comes back.</summary>
    public const int AllCharges = 149, SomeCharges = 460;
    const int Tolerance = 300; // the messages do not always travel equally fast

    readonly Dictionary<(long Player, int Skill), long> _ends = [];
    readonly Dictionary<(long Player, int Group), (int Left, long End, Combat.Charge Rule)> _charges = [];
    static long Now => DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();

    /// <summary>Uses the skill. If it still rests or has no charge, changes nothing and returns the message that puts the client right.</summary>
    public object?[]? Use(long player, int skill)
    {
        int time = Combat.CooldownOf(skill);
        var rule = Combat.ChargeOf(skill);
        long now = Now;
        lock (_ends)
        {
            if (time > 0 && _ends.TryGetValue((player, skill), out long end) && now < end - Tolerance) return [One, player, skill, end];
            if (rule is not null)
            {
                var (left, next) = Refill(player, rule, now + Tolerance);
                if (left < rule.Cost) return [SomeCharges, new LuaTable().Set(rule.Group, Charges(left, next, rule))];
                _charges[(player, rule.Group)] = (left - rule.Cost, left == rule.Most ? now + rule.Time : next, rule);
            }
            if (time > 0) _ends[(player, skill)] = now + time;
        }
        return null;
    }

    (int Left, long End) Refill(long player, Combat.Charge rule, long now)
    {
        if (!_charges.TryGetValue((player, rule.Group), out var c)) return (rule.Most, 0);
        for (; c.Left < rule.Most && c.End <= now; c.End += rule.Time) c.Left++;
        if (c.Left >= rule.Most) _charges.Remove((player, rule.Group)); else _charges[(player, rule.Group)] = c;
        return (c.Left, c.End);
    }

    static LuaTable Charges(int left, long end, Combat.Charge rule) => new LuaTable().Set("curr_layer", left).Set("start_time", end - rule.Time).Set("end_time", end);

    /// <summary>The groups that miss a charge, for the client.</summary>
    public LuaTable ChargesOf(long player)
    {
        var t = new LuaTable();
        lock (_ends)
            foreach (var (key, c) in _charges.ToArray())
                if (key.Player == player && Refill(player, c.Rule, Now) is var (left, end) && left < c.Rule.Most) t.Set(key.Group, Charges(left, end, c.Rule));
        return t;
    }

    /// <summary>What still rests, for the client. Forgets the rest.</summary>
    public LuaTable Of(long player)
    {
        var t = new LuaTable();
        long now = Now;
        lock (_ends)
            foreach (var (key, end) in _ends.ToArray())
                if (end <= now) _ends.Remove(key);
                else if (key.Player == player) t.Set(key.Skill, end);
        return t;
    }
}
