namespace CloudriseReborn;

/// <summary>The window with the bosses of the week and the goals of the season, see <see cref="Agenda"/>.</summary>
sealed partial class Game
{
    /// <summary>The icon beside the small map for everybody who can enter the dungeons of the highest level, and once what its window has to know.</summary>
    async Task ShowAgenda(Connection c, CancellationToken stop)
    {
        if (c.Selected is not { } actor || c.Items is not { } bag || bag.Level < Levels.Last || Agenda.All.Lines.Count == 0) return;
        if (!c.AgendaTold) await c.Send(stop, Agenda.Values, Pid(actor), Agenda.Whole(actor[IStorage.PreferenceKey] as LuaTable));
        c.AgendaTold = true;
        await c.Send(stop, World.InvokeClient, Agenda.Icons, "SetIconVisible", Agenda.Window, true);
    }

    /// <summary>118: an icon beside the small map. The window opens, or closes if it is open.</summary>
    async Task<bool> AgendaMessage(Connection c, int msg, object?[] a, CancellationToken stop)
    {
        if (msg != Agenda.Icon) return false;
        if (!c.InWorld || a.FirstOrDefault() is not string icon) return true;
        if (icon == Agenda.Window && c.AgendaTold) await c.Send(stop, World.InvokeClient, Agenda.Window, "Open");
        else if (icon == Almanac.Icon) await c.Send(stop, World.InvokeClient, Almanac.Window, "OpenUI"); // opens or closes it
        else c.Log($"The icon {Pickle.Dump(icon)} is not answered yet");
        return true;
    }

    /// <summary>A boss of a dungeon has fallen.</summary>
    async Task AgendaVictory(Connection c, int tid, CancellationToken stop)
    {
        if (c.Place.Copy is not { } copy || !Dungeons.All.TryGetValue(copy.Map, out var dungeon)) return;
        bool Here(Dungeons.Stop s) => s.Bosses.Any(b => b.Tid == tid);
        if ((Dungeons.StopsOf(copy.Map, copy.Difficulty).FirstOrDefault(Here) ?? (dungeon.Finale(copy.Difficulty) is { } secret && Here(secret) ? secret : null)) is not { } fight) return;
        await LineDone(c, copy, Agenda.LineOf(copy.Map, copy.Difficulty, fight), stop);
    }

    /// <summary>A dungeon is at 100 percent: that is the line of the ordinary enemies.</summary>
    Task AgendaCleared(Connection c, Instance copy, CancellationToken stop) => LineDone(c, copy, Agenda.RestOf(copy.Map, copy.Difficulty), stop);

    async Task LineDone(Connection c, Instance copy, int line, CancellationToken stop)
    {
        if (line == 0 || c.Items is not { } bag || c.Selected is not { } actor || !Holds(c)) return;
        if (Agenda.Done(bag, copy.Map, copy.Difficulty, line))
        {
            Store(c, ItemKey, bag.Save());
            await c.SendFrame(World.SyncUpdate, World.BeatenNow(Pid(actor), Agenda.BeatenBy(bag)), stop);
        }
        if (Agenda.Reached(actor[IStorage.PreferenceKey] as LuaTable, copy.Map, copy.Difficulty, line) is not var (next, goals)) return;
        KeepAgenda(c, next);
        c.Log($"Reached {goals.Length} goals of the season: {string.Join(", ", goals)}");
        if (c.AgendaTold) await Told(c, Agenda.News(Pid(actor), next, goals), stop);
    }

    static Task Told(Connection c, object?[] message, CancellationToken stop) => c.Send(stop, (int)message[0]!, message[1..]);

    void KeepAgenda(Connection c, LuaTable next)
    {
        c.Selected = PlayerPreferences.With(c.Selected!, IStorage.PreferenceKey, next);
        Store(c, IStorage.PreferenceKey, next);
    }

    /// <summary>The window opens its list of activities.</summary>
    async Task<bool> ActivitiesOfTheDay(Connection c, object?[] values, CancellationToken stop)
    {
        await c.Send(stop, World.InvokeClient, Agenda.Window, "SetActivitiesTables", Agenda.QuestsOfTheDay());
        return true;
    }

    /// <summary>The gift beside a goal that has been reached.</summary>
    async Task<bool> GoalButton(Connection c, object?[] values, CancellationToken stop)
    {
        if (values is not [long goal, ..]) return false;
        if (Agenda.Claim(c.Selected![IStorage.PreferenceKey] as LuaTable, (int)Math.Clamp(goal, 0, int.MaxValue)) is not var (next, gifts)) return true;
        await Hand(c, next, gifts, [(int)goal], 0, stop);
        return true;
    }

    /// <summary>One of the three prizes for enough goals.</summary>
    async Task<bool> PrizeButton(Connection c, object?[] values, CancellationToken stop)
    {
        if (values is not [long tier, ..]) return false;
        if (Agenda.ClaimPrize(c.Selected![IStorage.PreferenceKey] as LuaTable, c.Items!.Vocation, (int)Math.Clamp(tier, 0, 99)) is not var (next, gifts)) return true;
        await Hand(c, next, gifts, [], (int)tier, stop);
        return true;
    }

    async Task Hand(Connection c, LuaTable next, int[][] gifts, int[] goals, int tier, CancellationToken stop)
    {
        var bag = c.Items!;
        foreach (var gift in gifts) if (gift is [var item, var count]) bag.Await(item, count, true); // what does not fit into the bag waits for room
        KeepAgenda(c, next);
        Store(c, ItemKey, bag.Save());
        c.Log($"Takes a reward of the season: {string.Join(", ", gifts.Select(g => string.Join("x", g)))}");
        await Told(c, Agenda.News(Pid(c.Selected!), next, goals, tier), stop);
        await ItemNews(c, stop);
    }
}
