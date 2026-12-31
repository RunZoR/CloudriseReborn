namespace CloudriseReborn;

/// <summary>Elixirs, see <see cref="Elixirs"/>. The client uses one with the message for mounts and gestures, with the number of its collection (addons/SkillBook/Medicine, addons/ActionBar).</summary>
sealed partial class Game
{
    async Task<bool> UseElixir(Connection c, object? collection, CancellationToken stop)
    {
        if (collection is not long number || Elixirs.ByCollection(number) is not { } e) return false;
        if (!c.InWorld || c.Items is not { } bag || !Allowed(c, c.Watch.Casts.Take(), "too many skills at once")) return true;
        long pid = Pid(c.Selected!);
        var preferences = c.Selected![IStorage.PreferenceKey] as LuaTable;
        var pause = new Items.Pause(e.Cooldown, e.Together);
        if (!Elixirs.Has(preferences, e)) { c.Log($"Elixir {e.Id} does not belong to the character"); return true; }
        var (left, _) = Elixirs.Of(preferences, e);
        int cost = e.CostAt(bag.Level);
        if (left < cost) { await Tell(c, e.Refills ? "This elixir is empty. It fills up again when you revive at a Dragonstar." : "This elixir is empty. Fill it with the matching item first.", stop); return true; }
        if (_cooldowns.Rests(pid, e.Collection, pause)) return true;
        if (!_fight.Drink(pid, e, Elixirs.Strength(e.Id, bag.Level))) { c.Log($"Elixir {e.Id}: not possible now"); return true; }
        await KeepElixirs(c, Elixirs.With(preferences, e, left - cost), stop);
        foreach (var m in _cooldowns.Used(pid, e.Collection, pause)) await c.Send(stop, (int)m[0]!, m[1..]);
        c.Log($"Used elixir {e.Id}, {left - cost} left");
        return true;
    }

    /// <summary>Whether an item could put anything into the elixirs of the character.</summary>
    static bool FitsElixirs(Connection c, int[][] charges) =>
        charges.Any(g => Elixirs.All.GetValueOrDefault(g[0]) is { } e && Elixirs.Of(c.Selected![IStorage.PreferenceKey] as LuaTable, e) is var (left, most) && left < most);

    async Task FillElixirs(Connection c, int[][] charges, CancellationToken stop)
    {
        var preferences = c.Selected![IStorage.PreferenceKey] as LuaTable;
        foreach (var charge in charges)
            if (Elixirs.All.GetValueOrDefault(charge[0]) is { } e) preferences = Elixirs.With(preferences, e, (int)Math.Min(int.MaxValue, (long)Elixirs.Of(preferences, e).Left + charge[1]));
        await KeepElixirs(c, preferences, stop);
    }

    /// <summary>The character has got up at a Dragonstar. That fills those that say so.</summary>
    async Task RefillElixirs(Connection c, CancellationToken stop)
    {
        var before = c.Selected![IStorage.PreferenceKey] as LuaTable;
        var preferences = before;
        foreach (var e in Elixirs.All.Values.Where(e => e.Refills && Elixirs.Of(before, e) is var (left, most) && left < most)) preferences = Elixirs.With(preferences, e, e.Most);
        if (!ReferenceEquals(before, preferences)) await KeepElixirs(c, preferences, stop);
    }

    async Task KeepElixirs(Connection c, LuaTable? preferences, CancellationToken stop)
    {
        c.Selected = PlayerPreferences.With(c.Selected!, IStorage.PreferenceKey, preferences);
        Store(c, IStorage.PreferenceKey, preferences!);
        if (c.InWorld) await TellElixirs(c, stop); // on the way to another place it comes with the arrival
    }

    static Task TellElixirs(Connection c, CancellationToken stop) =>
        c.SendFrame(World.SyncUpdate, World.Elixirs(Pid(c.Selected!), Elixirs.ForClient(c.Selected![IStorage.PreferenceKey] as LuaTable)), stop);
}
