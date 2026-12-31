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
            case RollDice when !Allowed(c, c.Watch.Lines.Take(), "too many chat lines"):
                break;
            case RollDice when c.InWorld && a is [long lowest, long highest, ..] && lowest > 0 && highest >= lowest && highest <= 1_000_000:
                Roll(c, lowest, highest);
                break;
            default:
                return false;
        }
        return true;
    }

    const int RollDice = 105;

    /// <summary>/roll or /roll 1 50: everybody in the group reads the number, without a group everybody near.</summary>
    void Roll(Connection c, long lowest, long highest)
    {
        long me = Pid(c.Selected!);
        var to = _teams.Mates(me);
        if (to.Count == 0) lock (_world) to = [.. Viewers(me)];
        string line = $"{c.Selected!["prop_base_name"]} rolls {Random.Shared.NextInt64(lowest, highest + 1)} ({lowest}-{highest})";
        foreach (var o in to) if (o == c || !o.Ignores(me)) o.Post(World.ScriptFrame, Pickle.Pack(World.ChatMessage, 64L, "", line, null));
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

    /// <summary>The window for talking to one player, which the client opens from a name, writes on this channel and hears of its lines with a message of its own (chat_friend_private).</summary>
    const int PrivateChannel = 9;
    public const int PrivateLine = 169;

    /// <summary>One line of that window for both of them: who wrote it to whom. The second value would tell that it only arrives with the next login, but nothing is kept here.</summary>
    static LuaTable PrivateLineOf(Connection from, Connection to, string text)
    {
        var line = new LuaTable().Set("content", text);
        foreach (var (side, o) in new[] { ("send", from), ("rec", to) })
            line.Set(side + "_id", Pid(o.Selected!)).Set(side + "_name", o.Selected!["prop_base_name"]).Set(side + "_vocation", o.Selected["prop_base_vocation"] ?? 0L).Set(side + "_group_id", (long)ServerId);
        return line;
    }

    /// <summary>Channels: 0 nearby, 1 whisper, 2 group, 3 dungeon, 4 map, 5 world, 6 guild, 9 the window for one player, 11 the own class, 13 beginners, 15 to 17 German, French and Russian.</summary>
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
                5 or 13 or 15 or 16 or 17 => [.. _online.Values],
                11 => [.. _online.Values.Where(o => o == c || Equals(o.Selected?["prop_base_vocation"], c.Selected!["prop_base_vocation"]))],
                1 or PrivateChannel when Receiver(target) is { } o => o == c ? [c] : [c, o],
                2 or 6 => mates,
                _ => [],
            };
        if (channel is 1 or PrivateChannel && to.Count == 0) { await c.Send(stop, Friends.Error, ReceiverOffline); return; }
        long me = Pid(c.Selected!);
        if (channel is 1 or PrivateChannel && to.Count == 2 && to[1].Ignores(me)) { await c.Send(stop, Friends.Error, Friends.IgnoredByTarget); return; }
        to.RemoveAll(o => o != c && o.Ignores(me)); // the client hides these lines too, but a changed one might not
        if (to.Count == 0) { c.Log($"Chat channel {channel} to {Pickle.Dump(target)} is not passed on yet"); return; }
        var receiver = channel == 1 && to[^1].Selected is { } r ? World.PlayerLink(r, to[^1].Guild.Badge) : null;
        KeepLinked(c, text);
        if (channel == PrivateChannel)
        {
            var line = PrivateLineOf(c, to[^1], text);
            foreach (var o in to) await o.Send(stop, PrivateLine, null, line); // the client takes the second value, the first one it never looks at
            return;
        }
        foreach (var o in to) await o.Send(stop, World.ChatMessage, channel, World.PlayerLink(c.Selected!, c.Guild.Badge), text, receiver);
        if (channel == 5) await Achieve(c, d => d.Reach(Achievements.WorldChannel, 1), stop);
    }
}
