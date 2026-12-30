namespace CloudriseReborn;

/// <summary>The sign-in of the day, see <see cref="Almanac"/>.</summary>
sealed partial class Game
{
    /// <summary>The icon beside the small map, and once what the window has to know. After a login it opens by itself if the character has not signed in today.</summary>
    async Task ShowAlmanac(Connection c, CancellationToken stop)
    {
        if (c.Selected is not { } actor || c.Items is not { } bag || bag.Level < Almanac.From) return;
        await c.Send(stop, World.InvokeClient, Agenda.Icons, "SetIconVisible", Almanac.Icon, true);
        if (c.AlmanacTold) return;
        c.AlmanacTold = true;
        var mine = actor[IStorage.PreferenceKey] as LuaTable;
        await Told(c, Almanac.Values(Pid(actor), mine, DateTimeOffset.Now), stop);
        await SignList(c, [], stop);
        if (!Almanac.SignedToday(mine, DateTimeOffset.Now) && c.Place.Copy is null) await c.Send(stop, World.InvokeClient, Almanac.Window, "OpenUI", 1);
    }

    async Task<bool> SignList(Connection c, object?[] values, CancellationToken stop)
    {
        await c.Send(stop, World.InvokeClient, Almanac.Window, "SetSignRewardTables", Almanac.List());
        return true;
    }

    async Task KeepAlmanac(Connection c, LuaTable next, CancellationToken stop)
    {
        c.Selected = PlayerPreferences.With(c.Selected!, IStorage.PreferenceKey, next);
        Store(c, IStorage.PreferenceKey, next);
        Store(c, ItemKey, c.Items!.Save());
        await Told(c, Almanac.Values(Pid(c.Selected), next, DateTimeOffset.Now), stop);
        await ItemNews(c, stop);
    }

    /// <summary>The fortune of the day, for as long as it still holds.</summary>
    void HoldFortune(Connection c)
    {
        if (c.Selected is { } actor && Almanac.FortuneOf(actor[IStorage.PreferenceKey] as LuaTable, DateTimeOffset.Now) is var (fortune, left) && _fight.StacksOf(Pid(actor), fortune) == 0)
            _fight.Endow(Pid(actor), fortune, 1, left);
    }

    /// <summary>The button of the day.</summary>
    async Task<bool> SignButton(Connection c, object?[] values, CancellationToken stop)
    {
        if (c.Selected is not { } actor || c.Items is not { } bag || bag.Level < Almanac.From || !Holds(c)) return true;
        if (Almanac.Sign(actor[IStorage.PreferenceKey] as LuaTable, DateTimeOffset.Now, Random.Shared) is not var (next, fortune)) return true;
        bag.Await(Almanac.Token, 1, true);
        bag.Pay(Almanac.Pay);
        await KeepAlmanac(c, next, stop);
        HoldFortune(c);
        c.Log($"Signs in for today, fortune {fortune}");
        if (fortune == Almanac.Lucky) await Achieve(c, d => d.Reach(Achievements.Fortune, 1), stop);
        return true;
    }

    /// <summary>One of the gifts for several days.</summary>
    async Task<bool> SignGiftButton(Connection c, object?[] values, CancellationToken stop)
    {
        if (values is not [Almanac.GiftList, long day, ..]) return false;
        if (c.Selected is not { } actor || c.Items is not { } bag || !Holds(c)) return true;
        if (Almanac.Claim(actor[IStorage.PreferenceKey] as LuaTable, day, DateTimeOffset.Now) is not var (next, item, count)) return true;
        bag.Await(item, count, true);
        await KeepAlmanac(c, next, stop);
        c.Log($"Takes the gift for {day} days of signing in");
        return true;
    }

    /// <summary>A bell of the bag gives the day another fortune. False if the item is none.</summary>
    async Task<bool> TurnFortune(Connection c, int place, int slot, CancellationToken stop)
    {
        if (c.Items is not { } bag || c.Selected is not { } actor || bag.At(place, slot)?.Tid != Almanac.Bell) return false;
        if (Almanac.Turn(actor[IStorage.PreferenceKey] as LuaTable, DateTimeOffset.Now, Random.Shared) is not var (next, fortune) || !bag.Consume(place, slot, 1))
        {
            bag.Refuse(place, slot);
            await Tell(c, "Sign in first. Then a bell can change your fortune.", stop);
            await ItemNews(c, stop);
            return true;
        }
        await KeepAlmanac(c, next, stop);
        HoldFortune(c);
        c.Log($"Turns the fortune of the day into {fortune}");
        return true;
    }
}
