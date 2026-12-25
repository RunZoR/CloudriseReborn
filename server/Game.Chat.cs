namespace CloudriseReborn;

/// <summary>The chat line, and the commands for testing that are typed there.</summary>
sealed partial class Game
{
    async Task<bool> ChatMessage(Connection c, int msg, object?[] a, CancellationToken stop)
    {
        switch (msg)
        {
            case 115 when !c.Admin && a.Length > 1 && a[1] is string command && command.StartsWith('!'):
                c.Log("Testbefehl abgelehnt, das Konto ist kein Verwalter");
                break;
            case 115 when !Allowed(c, c.Watch.Lines.Take(), "zu viele Chatzeilen"):
                break;
            case 115 when c.Items is { } bag && a.Length > 1 && a[1] is string text && text.StartsWith("!item "): // an item, for testing: number and count
            {
                var words = text.Split(' ', StringSplitOptions.RemoveEmptyEntries);
                if (int.TryParse(words[1], out int kind)) bag.Give(kind, words.Length > 2 && int.TryParse(words[2], out int n) ? Math.Clamp(n, 1, 1000) : 1);
                await ItemNews(c, stop);
                break;
            }
            case 115 when c.Items is { } bag && a.Length > 1 && a[1] is string text && text.StartsWith("!stufe ") && int.TryParse(text[7..], out int level): // for testing, 1 is the first level as in the client
                bag.SetLevel(Levels.First - 1 + Math.Clamp(level, 1, 1000));
                await ItemNews(c, stop);
                break;
            case 115 when c.InWorld && a.Length > 1 && a[1] is string text && text.StartsWith("!gegner"): // an enemy, for testing
                if (Combat.Create(int.TryParse(text[7..], out int tid) ? tid : 615, c.Place) is { } enemy)
                {
                    var added = _fight.Add(enemy, c.Place.Map);
                    foreach (var o in OnMap(added.Map)) Present(o, added);
                }
                break;
            case 115 when c.InWorld && a.Length > 1 && a[1] is string text && text.StartsWith("!buff "): // a buff on the player, for testing
                if (int.TryParse(text[6..], out int buff)) _fight.Give(Pid(c.Selected!), buff);
                break;
            case 115 when c.InWorld && a.Length > 1 && a[1] is string text && text.StartsWith('!'): // chat line, used for commands
                if (Travel.Command(text, c.Place.Map) is { } goal) await GoTo(c, goal, stop);
                else c.Log("Unbekannter Befehl oder Karte ohne Reisepunkt");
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
