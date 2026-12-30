namespace CloudriseReborn;

/// <summary>
/// The hints for beginners (modules/tutorial and addons/GameGuide of the client). The client brings their texts and knows when one is due.
/// It asks the server to start it, and the server counts how often a player has seen it: the client asks no more when that is often enough.
/// </summary>
static class Hints
{
    public const int Start = 78, End = 284;            // from the client: hint, value for it / hint, broken off
    public const int Started = 278, Ended = 690;       // to the client: hint, how often seen, value / hint, how often seen
    public const int Seen = 445;                       // prop_sys_tutorial: {[hint] = how often}
    public const long Off = 1_000_000 + Seen;          // ours, kept beside the count: the player wants no hints. No property of the client has such a number
    public const int Last = 10_000, Most = 1_000;      // the client's highest number is below 400

    /// <summary>Count: how often it comes, below 0 without end. Close: from this level on no more.</summary>
    public sealed record Rule(int Count, int Close);
    public static readonly IReadOnlyDictionary<int, Rule> All = Content.Load<Dictionary<int, Rule>>("hints.json");

    // About 165 hints are never asked for by the client, so its server began them. These have a moment the server knows:
    public const int Walk = 3, Accept = 8, Submit = 9, QuestList = 15, Ride = 21, Threat = 35, RedNames = 50, Revival = 135;
    public const int WalkEnough = 500, QuestListLasts = 10_000, RedNamesNear = 2500;

    public static bool IsDue(LuaTable? preferences, int hint, int level) => preferences?[Off] is not true && All.TryGetValue(hint, out var r) && level < r.Close && (r.Count < 0 || CountOf(preferences, hint) < r.Count);

    public static long CountOf(LuaTable? preferences, long hint) => (preferences?[(long)Seen] as LuaTable)?[hint] as long? ?? 0;

    /// <summary>Null if nothing changes: a wrong number, or already more hints than there can be.</summary>
    public static LuaTable? Counted(LuaTable? preferences, long hint)
    {
        var seen = preferences?[(long)Seen] as LuaTable;
        long count = CountOf(preferences, hint);
        return hint is < 1 or > Last || count >= Last || count == 0 && seen?.Hash.Count >= Most ? null : PlayerPreferences.With(seen, hint, count + 1);
    }
}

sealed partial class Game
{
    async Task<bool> HintMessage(Connection c, int msg, object?[] a, CancellationToken stop)
    {
        if (msg is not (Hints.Start or Hints.End)) return false;
        if (!c.InWorld || c.Selected is not { } actor || !Holds(c) || a.FirstOrDefault() is not (long hint and >= 1 and <= Hints.Last)) return true;
        var saved = actor[IStorage.PreferenceKey] as LuaTable;
        if (msg == Hints.Start)
        {
            if (saved?[Hints.Off] is true) return true;
            c.HintsShown.Add(hint); // the client asks again while it is still shown, for example at each red mark on the ground, and ignores the answer then
            await c.Send(stop, Hints.Started, hint, Hints.CountOf(saved, hint), a.ElementAtOrDefault(1) is long value ? value : null);
            return true;
        }
        await EndHint(c, hint, a.ElementAtOrDefault(1) is true, stop);
        return true;
    }

    /// <summary>Begins a hint the client does not ask for. Whoever leaves before its end gets it again next time.</summary>
    static async Task ShowHint(Connection c, int hint, CancellationToken stop)
    {
        var saved = c.Selected?[IStorage.PreferenceKey] as LuaTable;
        if (c.Items is not { } bag || !Hints.IsDue(saved, hint, bag.Level) || !c.HintsShown.Add(hint)) return;
        await c.Send(stop, Hints.Started, (long)hint, Hints.CountOf(saved, hint), null);
    }

    Task EndShownHint(Connection c, int hint, CancellationToken stop) => c.HintsShown.Contains(hint) ? EndHint(c, hint, false, stop) : Task.CompletedTask;

    async Task EnterHints(Connection c, CancellationToken stop)
    {
        (c.HintFrom, c.HintUntil) = (c.Place, 0);
        // The two about quests only show while somebody speaks, and end with the first quest
        foreach (int hint in (int[])[Hints.Walk, Hints.Accept, Hints.Submit]) await ShowHint(c, hint, stop);
    }

    async Task QuestListHint(Connection c, CancellationToken stop)
    {
        if (c.HintsShown.Contains(Hints.QuestList)) return;
        await ShowHint(c, Hints.QuestList, stop);
        c.HintUntil = Environment.TickCount64 + Hints.QuestListLasts;
    }

    /// <summary>Called with the clock of the client, every few seconds: what the server has to notice itself.</summary>
    async Task WatchHints(Connection c, CancellationToken stop)
    {
        if (!c.InWorld || c.Selected is not { } actor || !Holds(c)) return;
        long pid = Pid(actor);
        if (c.HintFrom is { } from && c.HintsShown.Contains(Hints.Walk) && (from.Scene != c.Place.Scene || Math.Pow(c.Place.X - from.X, 2) + Math.Pow(c.Place.Y - from.Y, 2) > Math.Pow(Hints.WalkEnough, 2)))
            await EndHint(c, Hints.Walk, false, stop);
        if (Environment.TickCount64 > c.HintUntil) await EndShownHint(c, Hints.QuestList, stop);
        if (_fight.Ridden(pid) is not null) await EndShownHint(c, Hints.Ride, stop);
        else if (c.Mounts?.Ids.Any() == true && c.Place.Copy is null && !_fight.IsFighting(pid)) await ShowHint(c, Hints.Ride, stop);
        if (_fight.IsFighting(pid)) await ShowHint(c, Hints.Threat, stop);
        if (_fight.DeathOf(pid) is null) await EndShownHint(c, Hints.Revival, stop);
        if (!c.HintsShown.Contains(Hints.RedNames) && Hints.IsDue(actor[IStorage.PreferenceKey] as LuaTable, Hints.RedNames, c.Items!.Level)
            && _fight.On(c.Place.Scene).Any(e => Combat.SightOf(e.Npc) > 0 && Math.Pow(e.Npc.X - c.Place.X, 2) + Math.Pow(e.Npc.Y - c.Place.Y, 2) < Math.Pow(Hints.RedNamesNear, 2)))
            await ShowHint(c, Hints.RedNames, stop);
    }

    async Task EndHint(Connection c, long hint, bool broken, CancellationToken stop)
    {
        var saved = c.Selected![IStorage.PreferenceKey] as LuaTable;
        // Broken off, for example because the window was closed: it counts if it was there to see. Done without the hint: nobody needs it any more.
        bool shown = c.HintsShown.Remove(hint);
        if ((shown || !broken) && Hints.Counted(saved, hint) is { } seen)
        {
            saved = Keep(c, Hints.Seen, seen);
            await c.SendFrame(World.SyncUpdate, World.Preference(Pid(c.Selected), Hints.Seen, seen), stop);
        }
        if (shown) await c.Send(stop, Hints.Ended, hint, Hints.CountOf(saved, hint));
    }

    /// <summary>!hints off and !hints on, for every player.</summary>
    async Task<bool> HintCommand(Connection c, string line, CancellationToken stop)
    {
        var w = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (!w[0].Equals("!hints", StringComparison.OrdinalIgnoreCase)) return false;
        if (!Allowed(c, c.Watch.Lines.Take(), "too many chat lines")) return true;
        await With(c, stop, async () =>
        {
            if (!c.InWorld || c.Selected is not { } actor || !Holds(c)) return;
            bool off = w.ElementAtOrDefault(1)?.Equals("off", StringComparison.OrdinalIgnoreCase) == true, on = w.ElementAtOrDefault(1)?.Equals("on", StringComparison.OrdinalIgnoreCase) == true;
            if (off)
            {
                Keep(c, Hints.Off, true);
                foreach (long hint in c.HintsShown) await c.Send(stop, Hints.Ended, hint, Hints.CountOf(actor[IStorage.PreferenceKey] as LuaTable, hint));
                c.HintsShown.Clear();
            }
            else if (on)
            {
                Keep(c, Hints.Off, null);
                Keep(c, Hints.Seen, null);
                await c.SendFrame(World.SyncUpdate, World.Preference(Pid(actor), Hints.Seen, new LuaTable()), stop);
            }
            await Tell(c, off ? "No more hints for beginners" : on ? "All hints for beginners are shown again" : "Use: !hints off or !hints on", stop);
        });
        return true;
    }
}
