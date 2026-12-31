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
            case 115 when _moderation.MutedFor(c.Account) is { } left: // every channel, whispers too
                await c.Send(stop, Friends.Error, ChatForbidden, Moderation.Words(left));
                break;
            case 115 when c.InWorld && a.Length > 1 && a[0] is long channel && a[1] is string { Length: > 0 and <= 1000 } text:
                await Chat(c, channel, text, a.ElementAtOrDefault(2), stop);
                break;
            default:
                return false;
        }
        return true;
    }

    public const long ReceiverOffline = 2418279538352872837; // ERR_CHAT_RECEIVER_OFFLINE in the client's table "errors"

    /// <summary>
    /// Whom a whisper is meant for: {pid, name} after a click on a player, only {name} when it was typed.
    /// The client writes the name as "Name@Server", with its own word for a server it does not know. Call under _world.
    /// </summary>
    Connection? Receiver(object? target)
    {
        if (target is not LuaTable t) return null;
        if (t["pid"] is long pid) return _online.GetValueOrDefault(pid);
        if (t["name"] is not string name) return null;
        if (name.LastIndexOf('@') is >= 0 and var at) name = name[..at];
        name = NameKey(name);
        return _online.Values.FirstOrDefault(o => o.Selected?["prop_base_name"] is string n && NameKey(n).Equals(name, StringComparison.OrdinalIgnoreCase));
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
                1 when Receiver(target) is { } o => o == c ? [c] : [c, o],
                2 or 6 => mates,
                _ => [],
            };
        if (channel == 1 && to.Count == 0) { await c.Send(stop, Friends.Error, ReceiverOffline); return; }
        long me = Pid(c.Selected!);
        if (channel == 1 && to.Count == 2 && to[1].Ignores(me)) { await c.Send(stop, Friends.Error, Friends.IgnoredByTarget); return; }
        to.RemoveAll(o => o != c && o.Ignores(me)); // the client hides these lines too, but a changed one might not
        if (to.Count == 0) { c.Log($"Chat channel {channel} to {Pickle.Dump(target)} is not passed on yet"); return; }
        var receiver = channel == 1 && to[^1].Selected is { } r ? World.PlayerLink(r, to[^1].Guild.Badge) : null;
        KeepLinked(c, text);
        foreach (var o in to) await o.Send(stop, World.ChatMessage, channel, World.PlayerLink(c.Selected!, c.Guild.Badge), text, receiver);
    }
}
