using System.Text.RegularExpressions;

namespace CloudriseReborn;

/// <summary>
/// The acted talks of a quest, played by the client line by line without a window (modules/dialog/sequence). A line of type 1 belongs to a figure on the map, which the client
/// finds by its nickname. Which figure had which nickname is lost with the original server, so here it is the one with the name the line gives.
/// </summary>
static partial class Quests
{
    /// <summary>To the client: a talk, one text with all of its lines.</summary>
    public const int Act = 643;
    const int Between = 500; // milliseconds from the end of one talk to the next, our own choice

    /// <summary>What a player still has to hear. Two talks at once would run into each other, the client plays each as soon as it comes.</summary>
    public sealed class Talks
    {
        public readonly Queue<(int Quest, string Text, int Map)> Waiting = [];
        public long Until; // when the last one is over, in ticks
        public readonly Dictionary<long, string> Nicks = []; // the nicknames of the figures as the client knows them
    }

    /// <summary>Length is how long it takes in milliseconds. A voice that lasts longer than its line is not counted, the server does not know it.</summary>
    public sealed record Talk(int Length, (string Name, string Nick)[] Speakers);

    [GeneratedRegex("""\[d_perform (?<how>[^\]]*)\]""")] private static partial Regex Performs();
    [GeneratedRegex("""\b(?<key>type|time|interval|name|nickname)=\\?"(?<value>[^"\\]*)""")] private static partial Regex Attributes();
    [GeneratedRegex("""\[d_npc (?<who>[^\]]*)\]""")] private static partial Regex Figures();

    static Dictionary<string, string> Read(string tag)
    {
        var all = new Dictionary<string, string>();
        foreach (Match m in Attributes().Matches(tag)) all[m.Groups["key"].Value] = m.Groups["value"].Value;
        return all;
    }

    public static Talk TalkOf(string text)
    {
        int length = 0;
        var speakers = new List<(string, string)>();
        foreach (var line in text.Split('\n'))
        {
            var how = Read(Performs().Match(line).Groups["how"].Value);
            foreach (var part in new[] { "time", "interval" }) if (int.TryParse(how.GetValueOrDefault(part), out int ms)) length += Math.Clamp(ms, 0, 60_000);
            if (how.GetValueOrDefault("type") != "1") continue;
            var who = Read(Figures().Match(line).Groups["who"].Value);
            if (who.GetValueOrDefault("name") is { Length: > 0 } name && who.GetValueOrDefault("nickname") is { Length: > 0 } nick && !speakers.Contains((name, nick))) speakers.Add((name, nick));
        }
        return new(length, [.. speakers]);
    }

    static string NameOf(Npc n) => n.Text("prop_base_name") is var s && s.StartsWith("L(\"") && s.EndsWith("\")") ? s[3..^2] : s;

    /// <summary>By map and name: who is called what in which quest, the first quest first.</summary>
    static readonly Lazy<ILookup<(int Map, string Name), (int Quest, string Nick)>> Roles = new(() => All!.OrderBy(q => q.Key).SelectMany(q =>
        new[] { (Text: q.Value.Acts?.Accepted, Maps: new[] { q.Value.Map }), (q.Value.Acts?.Finished, [.. q.Value.Goals.Select(g => g.Map), q.Value.SubmitMap]), (q.Value.Acts?.Submitted, [q.Value.SubmitMap]) }
            .Where(t => t.Text is not null).SelectMany(t => TalkOf(t.Text!).Speakers.SelectMany(s => t.Maps.Distinct().Select(map => (Map: map, s.Name, Quest: q.Key, s.Nick)))))
        .ToLookup(r => (r.Map, r.Name), r => (r.Quest, r.Nick)));

    /// <summary>The nickname somebody gets when the player sees them: the one of a quest that is running, otherwise of the next one that is not done. Empty for most.</summary>
    public static string Nickname(Connection c, Npc n)
    {
        string nick = "";
        if (c.Quests is { } s && Roles.Value[(c.Place.Map, NameOf(n))] is var roles && roles.Any())
        {
            nick = roles.FirstOrDefault(r => s.Active.ContainsKey(r.Quest)).Nick
                ?? roles.FirstOrDefault(r => !s.Done.Contains(r.Quest) && s.ForMe(All[r.Quest])).Nick ?? "";
            if (nick != "" && c.Talks.Nicks.Any(o => o.Value == nick && o.Key != n.Uid && c.Sees(o.Key))) nick = ""; // the client knows only one by it
        }
        if (nick == "") c.Talks.Nicks.Remove(n.Uid); else c.Talks.Nicks[n.Uid] = nick;
        return nick;
    }

    /// <summary>Puts a talk behind those that wait. It begins with the next look around, when a scene of the same quest had its turn to begin first.</summary>
    static void Tell(Connection c, int id, string? text) { if (text is not null) c.Talks.Waiting.Enqueue((id, text, c.Place.Map)); }

    /// <summary>Called while the player walks. The next talk begins once the one before and any scene are over. Whoever left the map misses what waited there.</summary>
    public static async Task WatchTalks(Connection c, CancellationToken stop)
    {
        var talks = c.Talks;
        while (talks.Waiting.TryPeek(out var next) && next.Map != c.Place.Map) talks.Waiting.Dequeue();
        if (!c.InWorld || c.Watching is not null || c.Lifting is not null || Environment.TickCount64 < talks.Until || !talks.Waiting.TryDequeue(out var now)) return;
        var talk = TalkOf(now.Text);
        var named = new HashSet<long>();
        foreach (var (name, nick) in talk.Speakers)
        {
            var q = All[now.Quest];
            var here = On(c.Place.Map).Where(n => c.Sees(n.Uid) && NameOf(n) == name && !named.Contains(n.Uid))
                .OrderByDescending(n => n.Tid == q.SubmitNpc || n.Tid == q.AcceptNpc).ThenBy(n => Math.Pow(n.X - c.Place.X, 2) + Math.Pow(n.Y - c.Place.Y, 2)).FirstOrDefault();
            if (here is null) continue; // the client leaves the line out
            named.Add(here.Uid);
            if (talks.Nicks.GetValueOrDefault(here.Uid) == nick) continue;
            foreach (var other in On(c.Place.Map).Where(n => n.Uid != here.Uid && talks.Nicks.GetValueOrDefault(n.Uid) == nick).ToArray())
                if (talks.Nicks.Remove(other.Uid) && c.Sees(other.Uid)) ShowAgain(c, other, "");
            talks.Nicks[here.Uid] = nick;
            ShowAgain(c, here, nick);
        }
        talks.Until = Environment.TickCount64 + talk.Length + Between;
        await c.Send(stop, Act, new LText(now.Text));
    }

    /// <summary>It is not known whether the client would find somebody by a nickname that changes later, so the figure comes once more with it.</summary>
    static void ShowAgain(Connection c, Npc n, string nick)
    {
        c.Post(World.SyncLeave, World.Leave([n.Uid]));
        c.Post(World.SyncEnter, World.EnterNpc(n, nick: nick));
        c.Post(World.SyncEnterFinish, World.EnterFinish(n.Uid));
    }
}
