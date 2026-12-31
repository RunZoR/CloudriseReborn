namespace CloudriseReborn;

/// <summary>Lines a player says by himself, see <see cref="Shouts"/>.</summary>
sealed partial class Game
{
    /// <summary>What the window saves (addons/TeamShout). It shows nothing by itself, it reads what the server sends back.</summary>
    async Task<bool> ShoutButton(Connection c, string what, object?[] values, CancellationToken stop)
    {
        if (!Allowed(c, c.Watch.Work.Take(), "too many changes of shouts")) return true;
        if (Shouts.Do(c.Selected![IStorage.PreferenceKey] as LuaTable, what, values) is not var (next, changed)) return false;
        c.Selected = PlayerPreferences.With(c.Selected!, IStorage.PreferenceKey, next);
        Store(c, IStorage.PreferenceKey, next);
        await c.Send(stop, CustomValues, Pid(c.Selected!), changed, false, new LuaTable());
        Speak(c);
        return true;
    }

    /// <summary>Somebody has entered a map: his window knows what is saved, and the programs wait again.</summary>
    async Task ShowShouts(Connection c, CancellationToken stop)
    {
        await c.Send(stop, CustomValues, Pid(c.Selected!), Shouts.Values(c.Selected![IStorage.PreferenceKey] as LuaTable), false, new LuaTable());
        Speak(c);
        if (!c.Greeted) { c.Greeted = true; ShoutAt(c, Shouts.Moment.Arrives); }
    }

    void Speak(Connection c)
    {
        var (notes, speaking) = Shouts.ForPrograms(c.Selected![IStorage.PreferenceKey] as LuaTable, c.Items!.Vocation);
        _fight.Speak(Pid(c.Selected!), notes, speaking);
    }

    /// <summary>A moment no program waits for. Other: whoever has come, for the word of the window that stands for the target.</summary>
    void ShoutAt(Connection c, Shouts.Moment moment, string other = "")
    {
        if (c.Selected is not { } me) return;
        foreach (var (text, channels) in Shouts.At(me[IStorage.PreferenceKey] as LuaTable, moment, NameOf(c), other))
            foreach (int channel in channels) _ = Shout(c, channel, text);
    }

    /// <summary>Somebody has come into a group or a guild. Not in the middle of it, the line has to reach him as well.</summary>
    void Welcomed(Connection who, Connection[] others, Shouts.Moment comes, Shouts.Moment grows) => _ = Task.Run(() =>
    {
        ShoutAt(who, comes);
        foreach (var o in others) ShoutAt(o, grows, NameOf(who));
    });

    Task Shout(long pid, int channel, string text)
    {
        Connection? c;
        lock (_world) c = _online.GetValueOrDefault(pid);
        return c is null ? Task.CompletedTask : Shout(c, channel, text);
    }

    /// <summary>It goes out like a line the player has typed, with the mark by which everybody can hide such lines. Never more than one in two seconds for long.</summary>
    async Task Shout(Connection c, int channel, string text)
    {
        if (!c.InWorld || c.Selected is null || text == "" || channel is not (0 or 2 or 6) || channel == 2 && c.Team == 0 || channel == 6 && c.Guild.Badge.Id == 0 || !c.Watch.Shouts.Take()) return;
        try { await Chat(c, channel, Shouts.Mark + text, null, CancellationToken.None); }
        catch (Exception e) when (e is IOException or OperationCanceledException or ObjectDisposedException) { } // whoever leaves hears nothing any more
    }
}
