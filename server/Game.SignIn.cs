namespace CloudriseReborn;

/// <summary>
/// The window of the Dragonstar Calendar: signing in once a day, the blessing of the day and the extra rewards of a round.
/// The client reads all of it from values of the character and gets the list of the rewards from the server.
/// </summary>
sealed partial class Game
{
    const string CalendarScript = "scripts/common/shedule/play_somethings_scheduler.lua", RewardScript = "scripts/activities/activity_run.lua";
    internal const string CalendarWindow = "ActivityRun", CalendarIcon = "SignDaily", CalendarNews = "AR_SignUpdate";
    static readonly string RoundName = $"DailySign_{SignIn.Round}", RoundValue = $"\0\0ActivityRun.{RoundName}.";

    static long Clock => DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();

    /// <summary>What the window reads. Shown on arrival, after every change and when a new day begins.</summary>
    static async Task SendCalendar(Connection c, CancellationToken stop)
    {
        if (c.Items is not { } bag) return;
        bool running = bag.SignRound > 0 && Clock < bag.SignRound + SignIn.RoundTime;
        const string signed = "\0\0SignDaily.bTodaySign";
        var values = new LuaTable().Set(signed, bag.SignedOn >= SignIn.Today(DateTime.Now)).Set("\0\0SignDaily.FirstSignTime", running ? bag.SignRound : false)
            .Set("\0\0Almanac.good1.dwBuffTID", (long)bag.Blessing).Set(RoundValue + "Start", true).Set(RoundValue + "State", running ? (long)bag.SignCount : 0L);
        foreach (var x in SignIn.Extras) values.Set(RoundValue + "GetReward." + x.Day, running && bag.HasSignExtra(x.Day));
        await c.Send(stop, CustomValues, Pid(c.Selected!), values, false, new LuaTable().Set(CalendarNews + "|" + signed, true));
    }

    /// <summary>On arrival: the values, the blessing if it still lasts, and once per login the window itself if today is still open.</summary>
    async Task ArriveAtCalendar(Connection c, CancellationToken stop)
    {
        if (c.Items is not { } bag) return;
        await SendCalendar(c, stop);
        if (bag.Level >= SignIn.FirstLevel) await c.Send(stop, World.InvokeClient, Agenda.Icons, "SetIconVisible", CalendarIcon, true); // beside the small map
        long left = bag.BlessedAt + SignIn.LuckTime - Clock;
        _fight.Blessed(Pid(c.Selected!), left > 0 ? bag.Blessing : 0, (int)Math.Clamp(left, 0, SignIn.LuckTime));
        if (c.CalendarShown || c.Place.Copy is not null || bag.Level < SignIn.FirstLevel || bag.SignedOn >= SignIn.Today(DateTime.Now)) return;
        c.CalendarShown = true;
        await SendCalendarList(c, stop);
        await c.Send(stop, World.InvokeClient, CalendarWindow, "OpenUI", 1);
    }

    static Task SendCalendarList(Connection c, CancellationToken stop)
    {
        // Days without a reward carry the number 0, the client leaves their field empty.
        var days = Enumerable.Range(1, SignIn.Days).Select(day => SignIn.Extras.FirstOrDefault(x => x.Day == day)).Select(x => (object?)new LuaTable().Set("tid", (long)(x?.Item ?? 0)).Set("count", (long)(x?.Count ?? 0)));
        var round = new LuaTable().Set("ID", SignIn.Round).Set("szName", "Sign-in rewards").Set("szTitle", "Sign-in rewards").Set("tSignRewards", new LuaTable([.. days]))
            .Set("szSignHelps", $"Sign in on {string.Join(", ", SignIn.Extras.Select(x => x.Day))} days within {SignIn.Days} days for extra rewards. The days need not follow each other. A new round begins with the first sign-in after that.");
        return c.Send(stop, World.InvokeClient, CalendarWindow, "SetSignRewardTables", new LuaTable(round));
    }

    /// <summary>The window asks for its list when the character enters the world.</summary>
    async Task<bool> CalendarListButton(Connection c, object?[] values, CancellationToken stop) { await SendCalendarList(c, stop); return true; }

    async Task<bool> SignInButton(Connection c, object?[] values, CancellationToken stop)
    {
        if (c.Items is not { } bag) return true;
        var now = DateTime.Now;
        if (bag.SignedOn >= SignIn.Today(now)) { await SendCalendar(c, stop); return true; } // a second click
        if (bag.Level < SignIn.FirstLevel) { await Tell(c, $"You can sign in from level {SignIn.FirstLevel - Levels.First + 1} on.", stop); return true; }
        if (bag.Waiting > 0) { await Tell(c, "Make room in your bag before you sign in.", stop); return true; }
        if (bag.SignRound == 0 || Clock >= bag.SignRound + SignIn.RoundTime)
        {
            foreach (var x in SignIn.Extras.Where(x => x.Day <= bag.SignCount && !bag.HasSignExtra(x.Day))) bag.Give(x.Item, x.Count); // nobody took them
            bag.BeginSignRound(Clock);
        }
        bag.Sign(SignIn.Today(now));
        bag.Bless(SignIn.Draw(0, Random.Shared), Clock);
        bag.Give(SignIn.BoxOf(now), 1);
        Store(c, ItemKey, bag.Save()); // the day and its box are saved as one
        _fight.Blessed(Pid(c.Selected!), bag.Blessing, (int)SignIn.LuckTime);
        await SendCalendar(c, stop);
        await ItemNews(c, stop);
        c.Log($"Signed in, day {bag.SignCount} of the round, blessing {bag.Blessing}");
        if (bag.Blessing == SignIn.Fortune) await Achieve(c, d => d.Reach(Achievements.Fortune, 1), stop);
        return true;
    }

    /// <summary>A click on one of the days with an extra reward.</summary>
    async Task<bool> SignExtraButton(Connection c, object?[] values, CancellationToken stop)
    {
        if (values is not [string round, long day, ..] || round != RoundName || c.Items is not { } bag) return false;
        if (SignIn.Extras.FirstOrDefault(x => x.Day == day) is not { } extra) return false;
        if (Clock < bag.SignRound + SignIn.RoundTime && bag.SignCount >= extra.Day && !bag.HasSignExtra(extra.Day))
        {
            if (bag.Waiting > 0) { await Tell(c, "Make room in your bag first.", stop); return true; }
            bag.TakeSignExtra(extra.Day);
            bag.Give(extra.Item, extra.Count);
            Store(c, ItemKey, bag.Save());
            await ItemNews(c, stop);
        }
        await SendCalendar(c, stop);
        return true;
    }

    /// <summary>The bell of the calendar: another blessing for the rest of the time. False if the item is none.</summary>
    async Task<bool> RingBell(Connection c, int place, int slot, CancellationToken stop)
    {
        if (c.Items is not { } bag || c.Selected is null || bag.At(place, slot)?.Tid != SignIn.Bell) return false;
        long left = bag.BlessedAt + SignIn.LuckTime - Clock;
        bool possible = bag.Blessing != 0 && left > 0 && bag.SignedOn >= SignIn.Today(DateTime.Now);
        if (!possible || !bag.Consume(place, slot, 1))
        {
            if (!possible) await Tell(c, "Sign in at the calendar first.", stop);
            bag.Refuse(place, slot);
            await ItemNews(c, stop);
            return true;
        }
        bag.Bless(SignIn.Draw(bag.Blessing, Random.Shared), bag.BlessedAt);
        Store(c, ItemKey, bag.Save());
        _fight.Blessed(Pid(c.Selected), bag.Blessing, (int)Math.Min(left, SignIn.LuckTime));
        await SendCalendar(c, stop);
        await ItemNews(c, stop);
        return true;
    }

    /// <summary>The chance of personal loot, with the blessing for more of it and the pearl of the companion.</summary>
    internal double DropsFor(Connection c) => Config.Now.Rates.Drops * (1 + _fight.Bonus(Pid(c.Selected!), SignIn.MoreLoot) + (c.Collected?.Has(Collectibles.Pearl) == true ? Collectibles.PearlFortune : 0));
}
