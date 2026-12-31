namespace CloudriseReborn;

/// <summary>The way to those places of the main story that have no travel point: visions, memories, realms behind a gate.</summary>
sealed partial class Game
{
    /// <summary>What was known about the hidden steps of a player when the server looked last. Due: where to take them as soon as they are free, and on which map that came up.</summary>
    public sealed class StoryWay
    {
        public HashSet<(int Quest, int Map)>? Known;
        public int Done, Level;
        public (int Quest, int Map, int From)? Due;
    }

    internal const string StoryWaits = "Your story goes on in a place without a travel point. !story brings you there";

    /// <summary>
    /// When something about the quests has changed, and while the player walks. Whoever gets such a step by playing is taken there once. After signing in or with a new level there is only a hint,
    /// since the player may be busy with something else.
    /// </summary>
    async Task WatchWay(Connection c, CancellationToken stop)
    {
        if (c.Quests is not { } s || !c.InWorld) return;
        var steps = Story.Hidden(s);
        var way = c.Way;
        var fresh = steps.Where(x => way.Known?.Contains((x.Quest, x.At.Map)) != true).ToArray();
        bool played = way.Known is not null && (s.Done.Count != way.Done || s.Level == way.Level);
        (way.Known, way.Done, way.Level) = ([.. steps.Select(x => (x.Quest, x.At.Map))], s.Done.Count, s.Level);
        if (fresh.Length > 0 && fresh.All(x => x.At.Map != c.Place.Map))
        {
            if (played) way.Due = (fresh[0].Quest, fresh[0].At.Map, (c.Outside ?? c.Body ?? c.Place).Map);
            else if (steps.All(x => x.At.Map != c.Place.Map)) await Tell(c, StoryWaits, stop);
        }
        if (way.Due is not var (quest, map, from)) return;
        var step = steps.FirstOrDefault(x => x.Quest == quest && x.At.Map == map);
        if (step.Quest == 0 || map == c.Place.Map) { way.Due = null; return; }
        if (c.Place.Copy is null && c.Body is null && c.Place.Map != from) // gone elsewhere in the meantime, so they have other plans
        {
            way.Due = null;
            await Tell(c, StoryWaits, stop);
            return;
        }
        if (WhyNotNow(c) is not null || Story.Due(s, c.Place) is not null) return; // a scene comes first, it may be a journey itself
        way.Due = null;
        c.Log($"→ Quest {quest} goes on on map {map}");
        await Tell(c, "Your story goes on in a place without a travel point. You can leave with the map, !story brings you back", stop);
        await GoTo(c, Biographies.Beside(step.At, step.Off), stop);
    }

    /// <summary>What keeps a player from being taken elsewhere. Null if nothing does.</summary>
    string? WhyNotNow(Connection c)
    {
        long pid = Pid(c.Selected!);
        return c.Place.Copy is not null || c.Body is not null ? "Leave this place first" : c.Watching is not null || c.Lifting is not null ? "Wait for the end of the cutscene"
            : _fight.DeathOf(pid) is not null ? "You have fallen" : _fight.IsFighting(pid) ? "Not during a fight" : null;
    }

    /// <summary>A click on what leads back to a hidden map. False if it is none, or if the story does not go on there.</summary>
    async Task<bool> WayTalk(Connection c, long uid, CancellationToken stop)
    {
        if (c.Quests is not { } s || Quests.On(c.Place.Map).FirstOrDefault(n => n.Uid == uid) is not { } npc || !Story.Gates.TryGetValue((c.Place.Map, npc.Tid), out int map)) return false;
        var step = Story.Hidden(s).FirstOrDefault(x => x.At.Map == map);
        if (step.Quest == 0) return false;
        if (WhyNotNow(c) is { } why) await Tell(c, why, stop);
        else await GoTo(c, Biographies.Beside(step.At, step.Off), stop);
        return true;
    }

    /// <summary>"!story" and "!story 2", for every player: to a hidden place where the main story goes on.</summary>
    async Task<bool> StoryCommand(Connection c, string line, CancellationToken stop)
    {
        var words = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (words.Length is 0 or > 2 || !words[0].Equals("!story", StringComparison.OrdinalIgnoreCase)) return false;
        if (!Allowed(c, c.Watch.Lines.Take(), "too many chat lines")) return true;
        int number = 1;
        if (words.Length == 2 && !int.TryParse(words[1], out number)) return false;
        await With(c, stop, () => BackToStory(c, number, stop));
        return true;
    }

    async Task BackToStory(Connection c, int number, CancellationToken stop)
    {
        if (!c.InWorld || c.Quests is not { } s) return;
        var steps = Story.Hidden(s);
        var away = steps.Where(x => x.At.Map != c.Place.Map).DistinctBy(x => x.At.Map).ToArray();
        if (away.Length == 0) await Tell(c, steps.Length > 0 ? "The next step of your story is on this map. Follow the quest list" : "The next step of your story is not in a hidden place. Click the quest in the list to see it", stop);
        else if (number < 1 || number > away.Length) await Tell(c, $"Your story goes on in {away.Length} hidden places. Use a number from 1 to {away.Length}", stop);
        else if (WhyNotNow(c) is { } why) await Tell(c, why, stop);
        else
        {
            var (_, at, off) = away[number - 1];
            if (away.Length > 1) await Tell(c, $"Your story goes on in {away.Length} hidden places. !story 1 to !story {away.Length} choose one", stop);
            await GoTo(c, Biographies.Beside(at, off), stop);
        }
    }
}
