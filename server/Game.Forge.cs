namespace CloudriseReborn;

/// <summary>Strengthening, enchanting, gems, wear and repair of equipment.</summary>
sealed partial class Game
{
    async Task<bool> ForgeMessage(Connection c, int msg, object?[] a, CancellationToken stop)
    {
        if (msg is not (Forge.Strengthen or Forge.Enchanting or Forge.Repair or Gems.Insert or Gems.InsertSenior)) return false;
        if (!c.InWorld || c.Items is not { } bag) return true;
        // Where a piece of equipment is. The client also says 1 for the set that is worn.
        (int Place, int Slot)? Where(int i) => At(a, i) is >= 1 and < 100 and var place && At(a, i + 1) is >= 1 and < 1000 and var slot ? (place == 1 ? bag.Worn : (int)place, (int)slot) : null;
        switch (msg)
        {
            case Forge.Strengthen: // place, slot
            {
                bool there = Allowed(c, Shops.AtSmith(c.Place), "strengthening without a smith");
                var result = there && Where(0) is { } at ? bag.Strengthen(at.Place, at.Slot) : null;
                if (result is null) c.Log("Strengthening refused");
                await ItemNews(c, stop); // money, material and the piece are saved together, before the client hears of it
                await c.Send(stop, result == true ? Forge.Strengthened : Forge.NotStrengthened);
                if (result == true && Where(0) is { } hard && bag.UpgradeAt(hard.Place, hard.Slot) is { } now)
                    for (int level = 1; level <= now.Strength; level++) await Achieve(c, d => d.Reach(Achievements.Strengthened(level), 1), stop);
                break;
            }
            case Forge.Enchanting: // the piece, then the charm, each with place and slot
                if (Where(0) is not { } piece || Where(2) is not { } charm || !bag.Enchant(piece.Place, piece.Slot, charm.Place, charm.Slot)) c.Log("Enchanting refused");
                else c.Happened.Enqueue(Achievements.Enchanted);
                await ItemNews(c, stop);
                break;
            case Gems.Insert: // place, slot, {[socket]={loc=, slot=, ...}}: one gem or several at once
            {
                var gems = new Dictionary<int, (int Place, int Slot)>();
                bool fine = At(a, 2) is null && a.ElementAtOrDefault(2) is LuaTable { Array.Count: <= 8, Hash.Count: <= 8 } t && Read(t);
                bool Read(LuaTable t) => t.Array.Select((v, i) => (Key: (object)(i + 1L), Value: v)).Concat(t.Hash.Select(h => (h.Key, h.Value))).Where(x => x.Value is not null)
                    .All(x => x is { Key: long and >= 1 and <= 8, Value: LuaTable g } && g["loc"] is long and >= 1 and < 100 && g["slot"] is long and >= 1 and < 1000
                        && gems.TryAdd((int)(long)x.Key - 1, ((int)(long)g["loc"]!, (int)(long)g["slot"]!)));
                bool done = fine && Where(0) is { } at && bag.Insert(at.Place, at.Slot, gems);
                if (!done) c.Log("Gems refused");
                await ItemNews(c, stop);
                if (done) await c.Send(stop, Gems.Inserted);
                break;
            }
            case Gems.InsertSenior: // place, slot, socket, gem: what these gems do ran on the original server
                c.Log("Senior gems are not possible yet");
                if (Where(0) is { } senior) bag.Refuse(senior.Place, senior.Slot);
                await ItemNews(c, stop);
                break;
            case Forge.Repair: // merchant, shop, 0 or 1 for everything and 2 for one piece, then its place and slot
            {
                long? kind = At(a, 2);
                var one = Where(3);
                if (Shops.RepairAt(c, At(a, 0), At(a, 1)) is not { } coefficient || kind is not (0 or 1 or 2) || kind == 2 && one is null || !bag.Repair(coefficient, kind == 2 ? one : null, _guilds.Has(Pid(c.Selected!), GuildRules.CheaperRepair) ? 0.9 : 1)) c.Log("Repair refused");
                await ItemNews(c, stop);
                break;
            }
        }
        return true;
    }

    /// <summary>An enemy has defeated the player: the equipment suffers.</summary>
    async Task WearOut(Connection c)
    {
        double part = Config.Now.Gear.WearOnDeath;
        if (part <= 0) return;
        try
        {
            await With(c, CancellationToken.None, async () =>
            {
                if (c.Selected is null || !Holds(c) || c.Items is not { } bag) return;
                bag.WearOut(part);
                await ItemNews(c, CancellationToken.None);
            });
        }
        catch (Exception e) when (e is IOException or ObjectDisposedException or OperationCanceledException) { } // the connection is gone
    }
}
