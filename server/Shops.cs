namespace CloudriseReborn;

/// <summary>
/// Merchants. Which shop sells what, and the prices, come from the client's tables. Where ordinary merchants stood is not in the client,
/// so <see cref="Content"/> puts them around the travel point of each map. All others stand where its guide says.
/// </summary>
static class Shops
{
    /// <summary>Type is the client's number for the icon: 1 weapons, 2 armour, 3 food, 4 groceries. Repair: the factor for the price of repairs, 0 for none. Currency: the item it takes instead of money. Faction: whose window of reputation lists it. Without a currency it also asks for reputation with it.</summary>
    public sealed record Shop(string Name, int Type, int[] Goods, double Repair = 0, int Currency = 0, int Faction = 0)
    {
        public bool ForFriends => Faction != 0 && Currency == 0;
    }

    sealed record File(Dictionary<int, Shop> Shops, Dictionary<int, Dictionary<int, int>> Merchants, int[] Reputation, int[] Supplies);
    static readonly File Data = Content.Load<File>("shops.json");
    public static int Count => Data.Shops.Count;
    public static int[] GoodsOf(int shop) => Find(shop).Goods;
    public static int CurrencyOf(int shop) => Find(shop).Currency;
    public static int FactionOf(int shop) => Find(shop).Faction;
    /// <summary>The scrolls the original sold for reputation.</summary>
    public static int[] ReputationScrolls => Data.Reputation;
    static Shop Selling(Shop shop) => Config.Now.Crafting.ReputationRecipes || shop.ForFriends ? shop : shop with { Goods = [.. shop.Goods.Except(Data.Reputation)] };

    /// <summary>The shop that also has <see cref="Supplies"/>: the groceries.</summary>
    public const int SupplyShop = 3;
    /// <summary>Simple gems and stones for strengthening for which the client knows no other source. That merchants sell them is our own rule (gear.sellSupplies), the prices are the client's.</summary>
    public static int[] Supplies => Data.Supplies;

    /// <summary>
    /// The crystals of the hard dungeons and the box with equipment that each is exchanged for. The client says so at the crystal and names the shop of the Arcane Codex,
    /// a window this server does not have yet. With gear.sellSupplies the groceries take them. The place and one for one are our own rule.
    /// </summary>
    public static readonly IReadOnlyDictionary<int, int> Exchanges = new Dictionary<int, int> { [16789248] = 16789551, [16789249] = 16789552 };
    static (int Currency, int Count) CoinsFor(Shop shop, int tid) => Exchanges.TryGetValue(tid, out int crystal) ? (crystal, 1) : shop.Currency == 0 ? (0, 0) : (shop.Currency, CoinPrice(tid, shop.Currency));

    /// <summary>Stands for the bank in the list of merchants.</summary>
    public const int Bank = 0;
    /// <summary>The same for the mail carrier.</summary>
    public const int Post = -1;
    /// <summary>The same for the auctioneer.</summary>
    public const int Auction = -2;
    /// <summary>The same for the guild administrator.</summary>
    public const int Guild = -3;
    /// <summary>The same for the chest of the guild bank.</summary>
    public const int GuildBank = -4;
    /// <summary>The same for the smith. Only he can open the window for strengthening equipment, the client has no other way there.</summary>
    public const int Smith = -5;
    // The client names no price in these currencies, so they are our own. Worth of one Dew coin, of which the bounties give 5 to 20 each,
    // against 80 to 700 of the others for one world boss.
    static double Worth(int currency) => currency switch { DreamSand => 20, Token => 2, SandalNote => 1.3, Attendance => 0.2, _ => 1 };
    public const int DewCoin = 33554449, SandalNote = 33554450, Token = 33554490, DreamSand = 33554511;
    /// <summary>From the boxes of the calendar.</summary>
    public const int Attendance = 33554533;

    /// <summary>Which level of reputation something needs. The client names none, only that it needs some: our own estimate, as the client counts it.</summary>
    static Reputations.Need? NeedOf(Shop shop, int tid) => !shop.ForFriends ? null : new(shop.Faction, Reputations.Hidden
        + (Items.UseOf(tid) is { Exterior: > 0 and var look } ? Mall.All.GetValueOrDefault(look)?.Tab == 3 ? 4 : 2 : Items.Of(tid)?.Capacity > 0 ? 3 : 1));

    /// <summary>The price in money. For clothes the client only has a number that stands for none, so theirs is our own.</summary>
    static long MoneyPrice(Shop shop, int tid) => !shop.ForFriends ? Items.PriceOf(tid)
        : Math.Max(Items.PriceOf(tid), (long)((Items.UseOf(tid) is { Exterior: > 0 and var look } ? Mall.All.GetValueOrDefault(look)?.Tab == 3 ? 50_000 : 20_000 : Items.PriceOf(tid)) * Config.Now.Merchants.Prices));

    /// <summary>What this costs at a merchant who takes this currency.</summary>
    public static int CoinPrice(int tid, int currency)
    {
        double price = Items.UseOf(tid) is { Mount: > 0 } ? 700
            : Items.UseOf(tid) is { Exterior: > 0 and var look } ? Mall.All.GetValueOrDefault(look)?.Tab == 3 ? 250 : 100
            : Items.Of(tid)?.Capacity > 0 ? 300
            : Crafting.ScrollOf(tid) != 0 ? 60
            : Forge.EnchantOf(tid) is not null ? 20 : 10;
        return Math.Max(1, (int)Math.Round(price * Worth(currency) * Config.Now.Merchants.Prices));
    }

    static bool Sells(int id) => Config.Now.Merchants.Enabled || Data.Shops.GetValueOrDefault(id) is not ({ Currency: > 0 } or { Faction: > 0 });

    const int BankType = 7, PostType = 8, GuildType = 22;
    public const int OpenBank = 1;
    const int Open = 606, MerchantList = 53, OtherPlaces = 82, FactionGoods = 550;
    const double Reach = 1500; // how far away the merchant may be

    static readonly Shop NoShop = new("", BankType, []), PostOffice = new("", PostType, []), Hall = new("", 4, []), GuildOffice = new("", GuildType, []);
    static Shop Find(int id) => id == Post ? PostOffice : id == Auction ? Hall : id == Guild ? GuildOffice : id == GuildBank ? NoShop
        : id == SupplyShop && Data.Shops.TryGetValue(id, out var s) ? s with { Goods = [.. s.Goods, .. Config.Now.Gear.SellSupplies ? Data.Supplies.Except(s.Goods).Concat(Exchanges.Keys) : []] } : Selling(Data.Shops.GetValueOrDefault(id, NoShop));
    static (Quests.Npc Npc, int Id, Shop Shop)? Of(Place at, long uid) =>
        Quests.On(at.Map).FirstOrDefault(n => n.Uid == uid) is { } npc && Data.Merchants.GetValueOrDefault(at.Map)?.TryGetValue(npc.Tid, out int id) == true && Sells(id)
            ? (npc, id, Find(id)) : null;

    public static bool Sells(int map, int tid) => Data.Merchants.GetValueOrDefault(map)?.TryGetValue(tid, out int id) == true && Sells(id);

    /// <summary>The merchants of a map: NPC, shop.</summary>
    public static IEnumerable<(Quests.Npc Npc, int Shop)> On(int map) =>
        Quests.On(map).Where(n => Sells(map, n.Tid)).Select(n => (n, Data.Merchants[map][n.Tid]));

    /// <summary>Shows the goods of a merchant. False if the NPC sells nothing.</summary>
    public static async Task<bool> Show(Connection c, long uid, CancellationToken stop)
    {
        if (Of(c.Place, uid) is not { } m || c.Items is not { } bag) return false;
        if (m.Id == Bank) { await SharedBank.Ask(c, uid, stop); return true; }
        if (m.Id == Post) { await c.Send(stop, Mail.Open, uid); return true; }
        if (m.Id == Guild) { await c.Send(stop, Guilds.Open, uid); return true; }
        if (m.Id == Smith) { await c.Send(stop, Forge.Open, uid); return true; }
        if (m.Id == GuildBank) return false; // Game opens it, it needs to know the guild
        if (m.Id == Auction) { if (Config.Now.Auction.Enabled) await c.Send(stop, AuctionHouse.Open, uid); return true; }
        await c.Send(stop, Open, new LuaTable().Set("name", new LText(m.Shop.Name)).Set("type", m.Shop.Type).Set("repair_coef", m.Shop.Repair)
            .Set("purchase_restrictions_info", new LuaTable()).Set("repurchase_items", bag.Sold()).Set("is_debris_shop", false).Set("goods", Rows(m.Id, m.Shop)), uid, m.Id);
        return true;
    }

    static LuaTable Rows(int id, Shop shop) => new([.. shop.Goods.Select((tid, i) =>
    {
        var (currency, count) = CoinsFor(shop, tid);
        var row = new LuaTable().Set("id", i + 1).Set("tid", tid).Set("price", currency == 0 ? MoneyPrice(shop, tid) : 0).Set("shop_id", id).Set("bundle", 1);
        if (currency != 0) row.Set("currency1_tid", currency).Set("currency1_count", count);
        // A list of ways to be allowed, each with a level for every faction in it
        if (NeedOf(shop, tid) is { } need) row.Set("rep_restriction", new LuaTable(new LuaTable().Set((long)need.Faction, (long)need.Level)));
        return (object?)row;
    })]);

    /// <summary>The window of reputation shows what a faction sells, without going there.</summary>
    public static Task ShowFaction(Connection c, long faction, CancellationToken stop) =>
        c.Send(stop, FactionGoods, faction, Data.Shops.Where(s => s.Value.Faction == faction && faction != 0 && Sells(s.Key)).Select(s => Rows(s.Key, Find(s.Key))).FirstOrDefault() ?? new LuaTable());

    /// <summary>Whether the player stands at a warehouse keeper.</summary>
    public static bool AtBank(Place at) => On(at.Map).Any(m => m.Shop == Bank && Near(at, m.Npc));

    public static bool AtSmith(Place at) => On(at.Map).Any(m => m.Shop == Smith && Near(at, m.Npc));

    public static bool AtPost(Place at) => On(at.Map).Any(m => m.Shop == Post && Near(at, m.Npc));

    public static bool AtAuction(Place at) => On(at.Map).Any(m => m.Shop == Auction && Near(at, m.Npc));

    public static bool AtGuildOffice(Place at) => On(at.Map).Any(m => m.Shop == Guild && Near(at, m.Npc));

    public static bool AtGuildBank(Place at) => On(at.Map).Any(m => m.Shop == GuildBank && Near(at, m.Npc));
    public static bool IsGuildBank(Place at, long uid) => Of(at, uid)?.Id == GuildBank;

    static bool Near(Place at, Quests.Npc n) => Math.Pow(n.X - at.X, 2) + Math.Pow(n.Y - at.Y, 2) + Math.Pow(n.Z - at.Z, 2) < Reach * Reach;

    /// <summary>Whether the player stands at this merchant. The client sends NPC and shop with everything it does there.</summary>
    static Shop? Visited(Connection c, long? uid, long? shop) => uid is { } u && Of(c.Place, u) is { } m && m.Id == shop && Near(c.Place, m.Npc) ? m.Shop : null;

    /// <summary>The factor for the price of repairs at this merchant, null if the player is not there or it repairs nothing.</summary>
    public static double? RepairAt(Connection c, long? uid, long? shop) => Visited(c, uid, shop) is { Repair: > 0 } s ? s.Repair : null;

    /// <summary>Returns what the player has to know if nothing was bought. The client itself checks money and room.</summary>
    public static string? Buy(Connection c, long? uid, long? shop, long? id, long? count)
    {
        if (Visited(c, uid, shop) is not { } s || id is not { } n || n < 1 || n > s.Goods.Length || count is not (> 0 and <= 999)) { c.Log("Purchase refused"); return null; }
        int tid = s.Goods[n - 1];
        var (currency, each) = CoinsFor(s, tid);
        if (NeedOf(s, tid) is { } need && c.Quests?.Standing.Meets(need) != true) return $"This needs level {need.Level - Reputations.Hidden} of the reputation with this faction.";
        if (currency != 0 || s.ForFriends)
        {
            // These are for good, a second one would be lost
            if (Items.UseOf(tid) is { } use && (use.Mount != 0 || use.Exterior != 0 || use.Pet != 0))
            {
                if (use.Pet != 0 && Pets.Of(c.Selected?[IStorage.PreferenceKey] as LuaTable).Contains(use.Pet)) return "You already have this or your character cannot use it.";
                if (use.Pet == 0 && (use.Mount != 0 ? c.Mounts?.CanUnlock(use.Mount) is not true : c.Mall is not { } own || own.Has(use.Exterior) || !own.Fits(use.Exterior))) return "You already have this or your character cannot use it.";
                if (count != 1 || c.Items!.Count(tid) > 0) return "One of these is enough.";
            }
        }
        if (currency != 0)
        {
            if (c.Items!.Buy(tid, (int)count, currency, each * count.Value)) { c.Log($"Bought {count} of {tid} for {each * count} of {currency}"); return null; }
            c.Log($"Buying {tid} is not possible: not enough of {currency} or no room");
            return "You do not have enough of this currency or your bag is full.";
        }
        if (!c.Items!.Buy(tid, (int)count, MoneyPrice(s, tid) * count.Value)) c.Log($"Buying {tid} is not possible: not enough money or room");
        return null;
    }

    public static void Sell(Connection c, long? uid, long? shop, long? item, long? slot)
    {
        if (Visited(c, uid, shop) is null || item is null || slot is not (> 0 and < 1000) || !c.Items!.Sell(item.Value, (int)slot)) c.Log("Sale refused");
    }

    public static void BuyBack(Connection c, long? uid, long? shop, long? number, long? slot)
    {
        if (Visited(c, uid, shop) is null || number is not (> 0 and < 100) || !c.Items!.BuyBack((int)number, slot is > 0 and < 1000 ? (int)slot : null)) c.Log("Buyback refused");
    }

    /// <summary>The client asks for the merchants of a map to draw them there.</summary>
    public static Task Places(Connection c, int map, CancellationToken stop) => c.Send(stop, MerchantList, map, new LuaTable([.. On(map).Select(m => (object?)new LuaTable()
        .Set("tid", m.Npc.Tid).Set("uuid", m.Npc.Uid).Set("map_type", Find(m.Shop).Type).Set("area", 0)
        .Set("pos", new LuaTable().Set("fX", (double)m.Npc.X).Set("fY", (double)m.Npc.Y).Set("fZ", (double)m.Npc.Z)))]));
    /// <summary>The other places of a map, none so far. Without an answer the client asks again and again.</summary>
    public static Task Rest(Connection c, int map, CancellationToken stop) => c.Send(stop, OtherPlaces, map, new LuaTable());
}
