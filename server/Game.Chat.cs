namespace CloudriseReborn;

/// <summary>The chat line. Lines that begin with ! are commands, see Game.Commands.cs.</summary>
sealed partial class Game
{
    async Task<bool> ChatMessage(Connection c, int msg, object?[] a, CancellationToken stop)
    {
        switch (msg)
        {
            case 115 when !Allowed(c, c.Watch.Lines.Take(), "zu viele Chatzeilen"):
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
        List<Connection> to;
        lock (_world)
            to = channel switch
            {
                0 => [.. Viewers(Pid(c.Selected!))],
                4 => [.. _online.Values.Where(o => o.Place.Map == c.Place.Map)],
                5 => [.. _online.Values],
                1 when target is long pid && _online.TryGetValue(pid, out var o) => o == c ? [c] : [c, o],
                2 => mates,
                _ => [],
            };
        if (to.Count == 0) { c.Log($"Chatkanal {channel} an {Pickle.Dump(target)} wird noch nicht weitergegeben"); return; }
        var receiver = channel == 1 && to[^1].Selected is { } r ? World.PlayerLink(r) : null;
        foreach (var o in to) await o.Send(stop, World.ChatMessage, channel, World.PlayerLink(c.Selected!), text, receiver);
    }
}
