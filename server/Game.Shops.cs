namespace CloudriseReborn;

/// <summary>Merchants.</summary>
sealed partial class Game
{
    async Task<bool> ShopMessage(Connection c, int msg, object?[] a, CancellationToken stop)
    {
        switch (msg)
        {
            case 29 when c.InWorld && c.Items is not null: // buy: merchant, shop, goods, how many, where to, price as the client shows it
                if (Shops.Buy(c, At(a, 0), At(a, 1), At(a, 2), At(a, 3)) is { } why) await Tell(c, why, stop);
                await ItemNews(c, stop);
                await NewTreasures(c, stop);
                break;
            case 158 when c.InWorld && c.Items is not null: // sell: merchant, shop, item, its slot
                var (friend, points) = Shops.Sell(c, At(a, 0), At(a, 1), At(a, 2), At(a, 3));
                using (_store.Together())
                {
                    await ItemNews(c, stop);
                    await GainReputation(c, friend, points, 0, stop);
                }
                break;
            case 287 when c.InWorld && c.Items is not null: // buy back: merchant, shop, number in the list, where to
                Shops.BuyBack(c, At(a, 0), At(a, 1), At(a, 2), At(a, 3));
                await ItemNews(c, stop);
                break;
            case 219 when At(a, 0) is { } map: // merchants on the map
                await Shops.Places(c, (int)map, stop);
                break;
            case 141 when c.InWorld && At(a, 0) is { } faction: // the goods of a faction, and its shops
                await Shops.ShowFaction(c, faction, stop);
                break;
            case 361 when At(a, 0) is { } map:
                await Shops.Rest(c, (int)map, stop);
                break;
            default:
                return false;
        }
        return true;
    }
}
