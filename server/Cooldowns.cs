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
    /// <summary>Some skills rest together: number of the shared cooldown, from when, until when. The client holds them for 200 ms by itself and then goes by this message.</summary>
    public const int Together = 780;
    /// <summary>
    /// Items rest too: one of them (number, how long, from when), likewise the elixirs, which are collections. And all of it for whoever enters a map: shared cooldowns {[number] = end},
    /// items and collections {[number] = {from when, how long}}.
    /// </summary>
    public const int Item = 450, Collection = 454, AllItems = 281;
    /// <summary>Items have their kind in the highest byte, collections are plain small numbers.</summary>
    static bool IsCollection(int item) => item < 1 << 24;
    const int Tolerance = 300; // the messages do not always travel equally fast

    readonly Dictionary<(long Player, int Skill), long> _ends = [];
    readonly Dictionary<(long Player, int Group), (int Left, long End, Combat.Charge Rule)> _charges = [];
    readonly Dictionary<(long Player, int Shared), long> _together = [];
    readonly Dictionary<(long Player, int Item), (long From, int Time)> _items = [];
    // Skills whose bar is still filling: when the skill was ready before, how long it rests, its charges before.
    readonly Dictionary<(long Player, int Skill), (long Was, int Time, (int Left, long End, Combat.Charge Rule)? Charges, Combat.Charge? Rule)> _filling = [];
    static long Now => DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();

    /// <summary>
    /// Uses the skill. If it still rests or has no charge, changes nothing and returns the message that puts the client right. A skill with a bar only counts as used when the
    /// bar is full, see <see cref="Filled"/>.
    /// </summary>
    public object?[]? Use(long player, int skill, Perks perks, bool bar = false)
    {
        int time = perks.Cooldown(skill);
        var rule = perks.Charge(skill);
        long now = Now;
        lock (_ends)
        {
            if (time > 0 && _ends.TryGetValue((player, skill), out long end) && now < end - Tolerance) return [One, player, skill, end];
            foreach (int shared in Combat.SharingWith(skill)) if (_together.TryGetValue((player, shared), out long until) && now < until - Tolerance) return [One, player, skill, until];
            _filling.Remove((player, skill));
            if (bar) _filling[(player, skill)] = (_ends.GetValueOrDefault((player, skill)), time, rule is not null && _charges.TryGetValue((player, rule.Group), out var were) ? were : null, rule);
            if (rule is not null)
            {
                var (left, next) = Refill(player, rule, now + Tolerance);
                if (left < rule.Cost) return [SomeCharges, new LuaTable().Set(rule.Group, Charges(left, next, rule))];
                _charges[(player, rule.Group)] = (left - rule.Cost, !rule.Returns ? 0 : left == rule.Most ? now + rule.Time : next, rule);
            }
            if (time > 0) _ends[(player, skill)] = now + time;
        }
        return null;
    }

    /// <summary>
    /// The bar of a skill is full, and from now on it rests (on_cast_end in combat/process/base_skill). Or the player has broken it off: then nothing was used, and the skill is
    /// as ready as before.
    /// </summary>
    public void Filled(long player, int skill, bool full)
    {
        lock (_ends)
        {
            if (!_filling.Remove((player, skill), out var it)) return;
            if (full)
            {
                if (it.Time > 0) _ends[(player, skill)] = Now + it.Time;
                if (it.Rule is { Returns: true } rule && it.Charges is null && _charges.TryGetValue((player, rule.Group), out var now)) _charges[(player, rule.Group)] = now with { End = Now + rule.Time };
                return;
            }
            if (it.Time > 0) { if (it.Was > 0) _ends[(player, skill)] = it.Was; else _ends.Remove((player, skill)); }
            if (it.Rule is { } of) { if (it.Charges is { } were) _charges[(player, of.Group)] = were; else _charges.Remove((player, of.Group)); }
        }
    }

    /// <summary>The skills of a shared cooldown rest from now on. Returns the message for the client.</summary>
    public object?[] Share(long player, int shared, int time)
    {
        long now = Now;
        lock (_ends) _together[(player, shared)] = now + time;
        return [Together, shared, now, now + time];
    }

    /// <summary>Whether an item cannot be used yet, because of itself or of another one that shares a cooldown with it.</summary>
    public bool Rests(long player, int item, Items.Pause pause)
    {
        long now = Now;
        lock (_ends) return _items.TryGetValue((player, item), out var it) && now < it.From + it.Time - Tolerance || pause.Together.Any(t => _together.TryGetValue((player, t), out long end) && now < end - Tolerance);
    }

    /// <summary>An item has been used and rests from now on. Returns the messages for the client.</summary>
    public List<object?[]> Used(long player, int item, Items.Pause pause)
    {
        long now = Now;
        var told = pause.Together.Select(t => Share(player, t, Items.SharedPause(t))).ToList();
        if (pause.Time <= 0) return told;
        lock (_ends) _items[(player, item)] = (now, pause.Time);
        told.Add([IsCollection(item) ? Collection : Item, item, pause.Time, now]);
        return told;
    }

    /// <summary>What still rests of the shared cooldowns and of the items, for whoever enters a map. Null if there is nothing.</summary>
    public object?[]? ItemsOf(long player)
    {
        long now = Now;
        var (shared, items, collections) = (new LuaTable(), new LuaTable(), new LuaTable());
        lock (_ends)
        {
            foreach (var (key, end) in _together.ToArray()) if (end <= now) _together.Remove(key); else if (key.Player == player) shared.Set((long)key.Shared, end);
            foreach (var (key, it) in _items.ToArray()) if (it.From + it.Time <= now) _items.Remove(key); else if (key.Player == player) (IsCollection(key.Item) ? collections : items).Set((long)key.Item, new LuaTable(it.From, (long)it.Time));
        }
        return shared.Hash.Count + items.Hash.Count + collections.Hash.Count == 0 ? null : [AllItems, shared, items, collections];
    }

    /// <summary>How long a skill still rests, in milliseconds.</summary>
    public long Left(long player, int skill) { lock (_ends) return _ends.TryGetValue((player, skill), out long end) ? Math.Max(0, end - Now) : 0; }

    /// <summary>A skill rests longer or, below 0, shorter. One that is ready only starts to rest if start is set. Returns the message for the client, null if nothing changes.</summary>
    public object?[]? Shift(long player, int skill, long by, bool start = false)
    {
        long now = Now;
        lock (_ends)
        {
            long end = _ends.GetValueOrDefault((player, skill));
            if (end <= now && !(start && by > 0)) return null;
            _ends[(player, skill)] = end = Math.Max(now, Math.Max(end, now) + by);
            return [One, player, skill, end];
        }
    }

    /// <summary>Gives charges back, or takes some, and lets the next one come sooner (below 0) or later. Returns the message for the client.</summary>
    public object?[] Recharge(long player, Combat.Charge rule, int more, long by = 0)
    {
        long now = Now;
        lock (_ends)
        {
            var (left, end) = Refill(player, rule, now);
            if (!rule.Returns) end = 0; else if (left < rule.Most) end += by; else end = now + rule.Time;
            left = Math.Clamp(left + more, 0, rule.Most);
            _charges[(player, rule.Group)] = (left, end, rule);
            (left, end) = Refill(player, rule, now);
            return [SomeCharges, new LuaTable().Set(rule.Group, left >= rule.Most ? new LuaTable().Set("curr_layer", left).Set("start_time", 0).Set("end_time", 0) : Charges(left, end, rule))];
        }
    }

    /// <summary>How many charges are left and when the next one comes, 0 if none is missing.</summary>
    public (int Left, long End) Charged(long player, Combat.Charge rule) { lock (_ends) return Refill(player, rule, Now); }

    (int Left, long End) Refill(long player, Combat.Charge rule, long now)
    {
        if (!_charges.TryGetValue((player, rule.Group), out var c)) return (rule.Most, 0);
        if (rule.Returns) for (; c.Left < rule.Most && c.End <= now; c.End += rule.Time) c.Left++;
        if (c.Left >= rule.Most) _charges.Remove((player, rule.Group)); else _charges[(player, rule.Group)] = c;
        return (c.Left, c.End);
    }

    static LuaTable Charges(int left, long end, Combat.Charge rule) => !rule.Returns ? new LuaTable().Set("curr_layer", left) : new LuaTable().Set("curr_layer", left).Set("start_time", end - rule.Time).Set("end_time", end);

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
