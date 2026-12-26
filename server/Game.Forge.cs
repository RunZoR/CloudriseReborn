namespace CloudriseReborn;

/// <summary>Strengthening, enchanting, wear and repair of equipment.</summary>
sealed partial class Game
{
    async Task<bool> ForgeMessage(Connection c, int msg, object?[] a, CancellationToken stop)
    {
        if (msg is not (Forge.Strengthen or Forge.Enchanting or Forge.Repair)) return false;
        if (!c.InWorld || c.Items is not { } bag) return true;
        // Where a piece of equipment is. The client also says 1 for the set that is worn.
        (int Place, int Slot)? Where(int i) => At(a, i) is >= 1 and < 100 and var place && At(a, i + 1) is >= 1 and < 1000 and var slot ? (place == 1 ? bag.Worn : (int)place, (int)slot) : null;
        switch (msg)
        {
            case Forge.Strengthen: // place, slot
            {
                var result = Where(0) is { } at ? bag.Strengthen(at.Place, at.Slot) : null;
                if (result is null) c.Log("Strengthening refused");
                await ItemNews(c, stop); // money, material and the piece are saved together, before the client hears of it
                await c.Send(stop, result == true ? Forge.Strengthened : Forge.NotStrengthened);
                break;
            }
            case Forge.Enchanting: // the piece, then the charm, each with place and slot
                if (Where(0) is not { } piece || Where(2) is not { } charm || !bag.Enchant(piece.Place, piece.Slot, charm.Place, charm.Slot)) c.Log("Enchanting refused");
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
