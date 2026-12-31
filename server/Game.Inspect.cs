using System.Text.RegularExpressions;

namespace CloudriseReborn;

/// <summary>
/// Looking at another player. The menu of a player opens a card (addons/AvatarCard) with equipment, chosen skills, glyphs and stars, and an item in a line of the chat shows its hint.
/// The card itself is in <see cref="Cards"/>.
/// The choices are answered in Game.Talents.cs, the stars in Game.Astral.cs.
/// </summary>
sealed partial class Game
{
    /// <summary>Client: the card, the equipment, the glyphs and the configuration in use of a player, and an item of the chat. Server: the answers.</summary>
    internal const int AskCard = 332, AskGear = 230, AskGlyphs = 354, AskConfiguration = 386, AskLinked = 516, TheirCard = 768, TheirGear = 496, TheirGlyphs = 155, TheirConfiguration = 534, Linked = 404;

    async Task<bool> InspectMessage(Connection c, int msg, object?[] a, CancellationToken stop)
    {
        if (msg is not (AskCard or AskGear or AskGlyphs or AskConfiguration or AskLinked or Cards.Open or Cards.Save or Cards.Mood)) return false;
        if (!c.InWorld || !Holds(c)) return true;
        if (msg is Cards.Open or Cards.Save or Cards.Mood) { await OwnCard(c, msg, a, stop); return true; }
        if (msg == AskLinked)
        {
            // From the text of a link, so it may be a number in quotation marks. Without an answer the client shows nothing.
            if (a.ElementAtOrDefault(1) switch { long n => n, string s when long.TryParse(s, out long n) => n, _ => 0 } is not 0 and var uid && LinkedItem(uid) is { } item) await c.Send(stop, Linked, item, uid);
            return true;
        }
        if (At(a, 0) is not { } whom) return true;
        LuaTable? actor;
        World.Outfit outfit;
        lock (_world) (actor, outfit) = _online.GetValueOrDefault(whom) is { InWorld: true } o ? (o.Selected, o.Outfit) : (null, c.Outfit); // both are replaced, never changed
        if (actor is null)
        {
            if (msg == AskCard) await Tell(c, "This player is not in the game right now", stop);
            return true;
        }
        int vocation = actor["prop_base_vocation"] is long v ? (int)v : 0;
        var saved = actor[IStorage.PreferenceKey] as LuaTable;
        await (msg switch
        {
            AskCard => c.Send(stop, TheirCard, Cards.Of(actor, outfit.Level, outfit.Stats.Shown(331) ?? 0)),
            AskGear => c.Send(stop, TheirGear, whom, vocation, outfit.Level, outfit.Gear ?? new()),
            AskGlyphs => c.Send(stop, TheirGlyphs, whom, Combat.Pages(vocation, saved)),
            _ => c.Send(stop, TheirConfiguration, whom, Combat.ConfigurationsOf(saved)),
        });
        return true;
    }

    /// <summary>The own card: opens the window for it, keeps what has been changed there, and the line about oneself that others read as well.</summary>
    async Task OwnCard(Connection c, int msg, object?[] a, CancellationToken stop)
    {
        var actor = c.Selected!;
        var preferences = actor[IStorage.PreferenceKey] as LuaTable;
        void Keep(LuaTable next)
        {
            c.Selected = actor = PlayerPreferences.With(actor, IStorage.PreferenceKey, next);
            Store(c, IStorage.PreferenceKey, next);
        }
        LuaTable Card() => Cards.Of(actor, c.Outfit.Level, c.Outfit.Stats.Shown(331) ?? 0);
        switch (msg)
        {
            case Cards.Open:
                await c.Send(stop, Cards.Mine, Card(), Cards.Owned(actor), false);
                await c.Send(stop, Cards.Window, Card());
                break;
            case Cards.Save when a.ElementAtOrDefault(0) is LuaTable sent:
                Keep(Cards.With(preferences, Cards.Checked(actor, sent)));
                await c.Send(stop, Cards.Mine, Card(), null, true);
                break;
            case Cards.Mood when Cards.MoodFrom(a.ElementAtOrDefault(0)) is { } mood:
                Keep(PlayerPreferences.With(preferences, (long)Cards.MoodOf, mood));
                var said = World.Preference(Pid(actor), Cards.MoodOf, mood);
                lock (_world) foreach (var o in Viewers(Pid(actor))) o.Post(World.SyncUpdate, said);
                break;
        }
    }

    // ---- items in the chat

    const int MostLinked = 1000;
    readonly Dictionary<long, LuaTable> _linked = []; // by the number of the item, as it was when somebody showed it
    readonly Queue<long> _linkedOrder = [];           // both under _linked

    [GeneratedRegex(@"\[link type=""item""[^\]]*? uid=""(\d{1,18})""")] private static partial Regex ItemLink();

    /// <summary>A player shows things of its own in the chat. Whoever clicks on them asks for them only by their number.</summary>
    void KeepLinked(Connection c, string text)
    {
        foreach (Match m in ItemLink().Matches(text).Take(10))
        {
            if (!long.TryParse(m.Groups[1].Value, out long uid) || uid == 0 || c.Items?.RecordOf(uid) is not { } item) continue;
            lock (_linked)
            {
                if (!_linked.ContainsKey(uid)) _linkedOrder.Enqueue(uid);
                _linked[uid] = item;
                while (_linkedOrder.Count > MostLinked) _linked.Remove(_linkedOrder.Dequeue());
            }
        }
    }

    LuaTable? LinkedItem(long uid) { lock (_linked) return _linked.GetValueOrDefault(uid); }
}
