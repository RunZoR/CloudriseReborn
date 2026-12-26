namespace CloudriseReborn;

/// <summary>The chat line. Lines that begin with ! are commands, see Game.Commands.cs.</summary>
sealed partial class Game
{
    async Task<bool> ChatMessage(Connection c, int msg, object?[] a, CancellationToken stop)
    {
        switch (msg)
        {
            case 115 when !Allowed(c, c.Watch.Lines.Take(), "too many chat lines"):
                break;
            case 115 when c.InWorld && a.Length > 1 && a[0] is long channel && a[1] is string { Length: > 0 and <= 1000 } text:
                await Chat(c, channel, text, a.ElementAtOrDefault(2), stop);
                break;
            default:
                return false;
        }
        return true;
    }

    /// <summary>Channels: 0 nearby, 1 whisper, 2 group, 3 dungeon, 4 map, 5 world, 6 guild.</summary>
    async Task Chat(Connection c, long channel, string text, object? target, CancellationToken stop)
    {
        var mates = channel == 2 ? _teams.Mates(Pid(c.Selected!)) : []; // before the lock below, see Teams
        if (channel == 6)
        {
            (mates, long error) = _guilds.Mates(Pid(c.Selected!));
            if (error != 0) { await c.Send(stop, Guilds.Error, error); return; }
        }
        List<Connection> to;
        lock (_world)
            to = channel switch
            {
                0 => [.. Viewers(Pid(c.Selected!))],
                3 when c.Place.Copy is not null => [.. _online.Values.Where(o => o.Place.Scene == c.Place.Scene)],
                4 => [.. _online.Values.Where(o => o.Place.Scene == c.Place.Scene)],
                5 => [.. _online.Values],
                1 when target is long pid && _online.TryGetValue(pid, out var o) => o == c ? [c] : [c, o],
                2 or 6 => mates,
                _ => [],
            };
        long me = Pid(c.Selected!);
        if (channel == 1 && to.Count == 2 && to[1].Ignores(me)) { await c.Send(stop, Friends.Error, Friends.IgnoredByTarget); return; }
        to.RemoveAll(o => o != c && o.Ignores(me)); // the client hides these lines too, but a changed one might not
        if (to.Count == 0) { c.Log($"Chat channel {channel} to {Pickle.Dump(target)} is not passed on yet"); return; }
        var receiver = channel == 1 && to[^1].Selected is { } r ? World.PlayerLink(r) : null;
        foreach (var o in to) await o.Send(stop, World.ChatMessage, channel, World.PlayerLink(c.Selected!), text, receiver);
    }
}
