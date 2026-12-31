namespace CloudriseReborn;

/// <summary>
/// The fish book of the client (addons/FishBook). It reads from the values of the character what was caught and how heavy it was, and asks the server who has caught
/// the heaviest one of the week. The values lie with the items (<see cref="Bag.BookCatch"/>). What was caught before the server counted is nowhere, so the book starts empty.
/// </summary>
sealed partial class Game
{
    const string FishingScript = "scripts/system_modules/system_utilities/fishing.lua", FishValues = "\0\0FishSystem.";

    /// <summary>All entries of the character, or after a catch only the one of this item, and always how much was caught.</summary>
    static async Task SendFishBook(Connection c, CancellationToken stop, int? only = null)
    {
        if (c.Items is not { } bag) return;
        long week = FishingWeek;
        var values = new LuaTable().Set(FishValues + "PlayerInfo.nTotalFishNum", bag.FishCaught);
        foreach (int tid in only is { } one ? bag.FishBook().Where(t => t == one) : bag.FishBook())
        {
            string name = $"{FishValues}FishBook.{tid & 0xFFFFFF}.";
            values.Set(name + "bHas", true);
            if (Fishing.InBook(tid) != 0) values.Set(name + "nWeight", (long)bag.HeaviestOf(tid, week)).Set(name + "nCurMaxWeight", (long)bag.HeaviestOf(tid));
        }
        await c.Send(stop, CustomValues, Pid(c.Selected!), values, false, new LuaTable());
    }

    /// <summary>The client only marks a rod in its book once an achievement is done, which this server does not count. So the rods the character has are entered.</summary>
    async Task ArriveAtFishBook(Connection c, CancellationToken stop)
    {
        if (c.Items is not { } bag) return;
        bool more = false;
        foreach (int rod in Fishing.Rods.Keys.Where(bag.Owns)) more |= bag.BookRod(rod);
        if (more) Store(c, ItemKey, bag.Save());
        if (bag.FishBook().Any() || bag.FishCaught > 0) await SendFishBook(c, stop);
    }

    // The heaviest catch of the week on this server. Read from the database once for each fish, kept up to date by every catch after that.
    readonly Dictionary<(long Week, int Tid), (long Pid, int Weight, string Name, int Class)> _heaviest = [];

    /// <summary>Who holds the record of the week, after entering what this character has. Weight 0: nobody yet.</summary>
    (long Pid, int Weight, string Name, int Class) Heaviest(int tid, long week, LuaTable actor, Bag bag)
    {
        lock (_heaviest)
        {
            if (!_heaviest.TryGetValue((week, tid), out var best) || best.Pid != 0 && _store.OwnerOf(best.Pid) is null)
                best = _store.BestClaim(Bag.CaughtWeek, tid, week * 1000, (week + 1) * 1000) is { } saved ? (saved.Pid, (int)(saved.Value % 1000), saved.Name, saved.Class) : (0, 0, "", 0);
            if (bag.HeaviestOf(tid, week) is var own && own > best.Weight)
                best = (Pid(actor), own, actor["prop_base_name"] as string ?? "", actor["prop_base_vocation"] is long job ? (int)job : 0);
            return _heaviest[(week, tid)] = best;
        }
    }

    /// <summary>A click on a fish of the book. The answer: weight, name, class and guild of the holder, and the fish it is about.</summary>
    async Task<bool> FishInfoButton(Connection c, object?[] a, CancellationToken stop)
    {
        if (a is not [LuaTable asked, ..] || asked["dwFishTID"] is not (long number and > 0 and <= 0xFFFFFF) || Fishing.FromBook((int)number) is not (not 0 and var tid) || c.Items is not { } bag) return false;
        var best = Heaviest(tid, FishingWeek, c.Selected!, bag);
        // The week may have changed since the values were sent, and the window reads its own line when this answer arrives
        if (bag.InFishBook(tid)) await SendFishBook(c, stop, tid);
        await c.Send(stop, World.InvokeClient, "FishBook", "UpdateInfo", new LuaTable((long)best.Weight, best.Name, (long)best.Class, best.Weight > 0 ? _guilds.NameOfGuildOf(best.Pid) : "", number));
        return true;
    }
}
