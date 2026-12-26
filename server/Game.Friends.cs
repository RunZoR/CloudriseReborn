namespace CloudriseReborn;

/// <summary>Friends and ignored players: who sends what. The rules are in <see cref="Friends"/>.</summary>
sealed partial class Game
{
    bool FriendMessage(Connection c, int msg, object?[] a)
    {
        if (msg is not (503 or 401 or 396 or 375 or 7 or 104 or 435)) return false;
        if (!c.InWorld) return true;
        // Closing a box (104) is not counted: a refusal must never get lost.
        if (msg is not (104 or 435) && !Allowed(c, c.Watch.Contacts.Take(), "too many requests about friends")) { _friends.TooFast(c); return true; }
        switch (msg)
        {
            case 503 when At(a, 0) is { } pid: _friends.Ask(c, pid); break; // also the "yes" to a request
            case 401 when At(a, 0) is { } pid: _friends.Remove(c, pid); break;
            case 396 when At(a, 0) is { } pid: _friends.Ignore(c, pid); break;
            case 375 when At(a, 0) is { } pid: _friends.StopIgnoring(c, pid); break;
            case 7 when a.FirstOrDefault() is string name: _friends.Search(c, name, At(a, 1) ?? 0); break;
            case 104 when At(a, 0) is { } box: _friends.Read(c, box); _guilds.Read(c, box); break;
            case 435: break; // the client refused something of an ignored player by itself, the server had not let it through anyway
        }
        return true;
    }
}
