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
    static (int Currency, int Count) CoinsFor(Shop shop, int tid) => Exchanges.TryGetValue(tid, out int crystal) ? (crystal, 1) : Treasures.Boxes.TryGetValue(tid, out var box) ? (box.Price, 1) : shop.Currency == 0 || Fishing.ForMoney(tid) ? (0, 0) : (shop.Currency, CoinPrice(tid, shop.Currency));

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
    static double Worth(int currency) => currency switch { DreamSand => 20, Writ => 10, Token => 2, SandalNote => 1.3, Attendance => 0.2, _ => 1 };
    public const int DewCoin = 33554449, SandalNote = 33554450, Token = 33554490, DreamSand = 33554511;
    /// <summary>From the boxes of the calendar.</summary>
    public const int Attendance = 33554533;
    /// <summary>Writ of the Continents, which the original gave for fights against players. The one the activities of version 2.1 name.</summary>
    public const int Writ = 33554600;

    static int[] Arena => ArenaShops.All;
    static readonly string[] ArenaNames = ["Equipment for money (item level 235)", "Equipment for writs (240 to 245)", "Advanced equipment for writs (255)", "Jewellery for writs (245 to 255)"];
    static bool IsArena(int shop) => Array.IndexOf(Arena, shop) >= 0;
    // Our own prices, no source names any. The original let somebody earn a few thousand writs a week.
    static bool ForDuels(int tid) => Equips.Of(tid) is { Pvp: true };
    static int EquipmentWrits(int tid) => (tid >> 24 == 5 ? 2400 : 1200) * (Equips.Of(tid)!.Level >= 255 ? 2 : 1);
    static long EquipmentMoney(int tid) => (long)((tid >> 24 == 5 ? 30_000 : 15_000) * Config.Now.Merchants.Prices);

    /// <summary>Which level of reputation something needs. The client names none, only that it needs some: our own estimate, as the client counts it.</summary>
    static Reputations.Need? NeedOf(Shop shop, int tid) => !shop.ForFriends ? null : new(shop.Faction, Reputations.Hidden
        + (Items.UseOf(tid) is { Exterior: > 0 and var look } ? Mall.All.GetValueOrDefault(look)?.Tab == 3 ? 4 : 2 : Titles.Of(tid) != 0 ? 4 : Items.Of(tid)?.Capacity > 0 ? 3 : 1));

    /// <summary>The price in money. For clothes the client only has a number that stands for none, so theirs is our own.</summary>
    static long MoneyPrice(Shop shop, int tid) => ForDuels(tid) ? EquipmentMoney(tid) : Fishing.ForMoney(tid) ? Math.Max(Items.PriceOf(tid), (long)(Fishing.MoneyFor(tid) * Config.Now.Merchants.Prices)) : !shop.ForFriends ? Items.PriceOf(tid)
        : Math.Max(Items.PriceOf(tid), (long)((Items.UseOf(tid) is { Exterior: > 0 and var look } ? Mall.All.GetValueOrDefault(look)?.Tab == 3 ? 50_000 : 20_000 : Titles.Of(tid) != 0 ? 20_000 : Items.PriceOf(tid)) * Config.Now.Merchants.Prices));

    /// <summary>What this costs at a merchant who takes this currency.</summary>
    public static int CoinPrice(int tid, int currency)
    {
        if (ForDuels(tid)) return Math.Max(1, (int)Math.Round(EquipmentWrits(tid) * Config.Now.Merchants.Prices));
        double price = Fishing.PriceOfRod(tid) is > 0 and var rod ? rod
            : Items.UseOf(tid) is { Mount: > 0 } ? 700
            : Items.UseOf(tid) is { Exterior: > 0 and var look } ? Mall.All.GetValueOrDefault(look)?.Tab == 3 ? 250 : 100
            : Titles.Of(tid) != 0 ? 150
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
        : id == SupplyShop && Data.Shops.TryGetValue(id, out var s) ? s with { Goods = [.. s.Goods, .. Config.Now.Gear.SellSupplies ? Data.Supplies.Except(s.Goods) : [], .. Exchanges.Keys] } : Selling(Data.Shops.GetValueOrDefault(id, NoShop));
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
        if (IsArena(m.Id)) { await AskArena(c, uid, stop); return true; }
        if (m.Id == Auction) { if (Config.Now.Auction.Enabled) await c.Send(stop, AuctionHouse.Open, uid); return true; }
        await Present(c, bag, uid, m.Id, m.Shop, stop);
        return true;
    }

    static Task Present(Connection c, Bag bag, long uid, int id, Shop shop, CancellationToken stop) =>
        c.Send(stop, Open, new LuaTable().Set("name", new LText(shop.Name)).Set("type", shop.Type).Set("repair_coef", shop.Repair)
            .Set("purchase_restrictions_info", new LuaTable()).Set("repurchase_items", bag.Sold()).Set("is_debris_shop", false).Set("goods", Rows(id, shop)), uid, id);

    /// <summary>
    /// One trader with several shops asks which it shall be, like the warehouse keeper. How the original led there is not in the client.
    /// Whoever clicks again without an answer gets one shop after the other, so that nobody is kept from any of them.
    /// </summary>
    static async Task AskArena(Connection c, long trader, CancellationToken stop)
    {
        if (c.Keeper is { } asked && asked.Uid == trader && Environment.TickCount64 - asked.At < SharedBank.Patience)
        {
            int next = c.ArenaTurn++ % Arena.Length;
            await ShowArena(c, trader, Arena[next], stop);
            c.Keeper = (trader, Environment.TickCount64); // the next click goes on
            return;
        }
        (c.Keeper, c.ArenaTurn) = ((trader, Environment.TickCount64), 0);
        await c.Send(stop, SharedBank.Choice, "What would you like to see?", new LuaTable(),
            new LuaTable([.. Arena.Select((shop, i) => (object?)new LuaTable().Set("text", ArenaNames[i]).Set("data", (long)shop))]), "npc", trader);
    }

    /// <summary>True if this answer was for a trader with several shops.</summary>
    public static async Task<bool> AnswerArena(Connection c, long trader, long answer, CancellationToken stop)
    {
        if (Of(c.Place, trader) is not { } m || !IsArena(m.Id)) return false;
        c.Keeper = null;
        if (answer is > 0 and <= int.MaxValue && IsArena((int)answer)) await ShowArena(c, trader, (int)answer, stop);
        return true;
    }

    static Task ShowArena(Connection c, long trader, int shop, CancellationToken stop) => c.Items is { } bag ? Present(c, bag, trader, shop, Find(shop), stop) : Task.CompletedTask;

    static LuaTable Rows(int id, Shop shop) => new([.. shop.Goods.Select((tid, i) =>
    {
        if (Treasures.Kinds.FirstOrDefault(k => k.Item == tid) is { } map) return MapRow(id, i + 1, map);
        var (currency, count) = CoinsFor(shop, tid);
        var row = new LuaTable().Set("id", i + 1).Set("tid", tid).Set("price", currency == 0 ? MoneyPrice(shop, tid) : 0).Set("shop_id", id).Set("bundle", 1);
        if (currency != 0) row.Set("currency1_tid", currency).Set("currency1_count", count);
        // A list of ways to be allowed, each with a level for every faction in it
        if (NeedOf(shop, tid) is { } need) row.Set("rep_restriction", new LuaTable(new LuaTable().Set((long)need.Faction, (long)need.Level)));
        return (object?)row;
    })]);

    /// <summary>Treasure maps cost money, or a token and coins.</summary>
    static LuaTable MapRow(int shop, int number, Treasures.Kind map)
    {
        var (money, coins, token) = Treasures.CostOf(map);
        var row = new LuaTable().Set("id", number).Set("tid", map.Item).Set("price", money).Set("shop_id", shop).Set("bundle", 1);
        return token == 0 ? row : row.Set("currency1_tid", token).Set("currency1_count", 1).Set("currency2_tid", Treasures.Coin).Set("currency2_count", coins);
    }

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
    static Shop? Visited(Connection c, long? uid, long? shop) => uid is { } u && Of(c.Place, u) is { } m && Near(c.Place, m.Npc)
        ? m.Id == shop ? m.Shop : IsArena(m.Id) && shop is > 0 and <= int.MaxValue && IsArena((int)shop) ? Find((int)shop) : null : null;

    /// <summary>The factor for the price of repairs at this merchant, null if the player is not there or it repairs nothing.</summary>
    public static double? RepairAt(Connection c, long? uid, long? shop) => Visited(c, uid, shop) is { Repair: > 0 } s ? s.Repair : null;

    /// <summary>Returns what the player has to know if nothing was bought. The client itself checks money and room.</summary>
    public static string? Buy(Connection c, long? uid, long? shop, long? id, long? count)
    {
        if (Visited(c, uid, shop) is not { } s || id is not { } n || n < 1 || n > s.Goods.Length || count is not (> 0 and <= 999)) { c.Log("Purchase refused"); return null; }
        int tid = s.Goods[n - 1];
        if (Treasures.Kinds.Any(k => k.Item == tid))
        {
            string? refused = Treasures.Buy(c.Items!, tid, (int)count, c.Place.Map);
            c.Log(refused is null ? $"Bought {count} treasure maps {tid}" : $"Treasure map {tid}: {refused}");
            return refused;
        }
        var (currency, each) = CoinsFor(s, tid);
        if (NeedOf(s, tid) is { } need && c.Quests?.Standing.Meets(need) != true) return $"This needs level {need.Level - Reputations.Hidden} of the reputation with this faction.";
        if (Items.UseOf(tid) is { Collection: > 0, CollectionExperience: 0 } collects) // for good, a second one would be lost
        {
            if (c.Collected?.Takes(collects) != true) return "You already have this collection or your character cannot use it yet.";
            if (count != 1 || c.Items!.Count(tid) > 0) return "One of these is enough.";
        }
        if (Items.UseOf(tid)?.Portrait is > 0 and var portrait)
        {
            if (!Game.MayGetPortrait(c, portrait)) return "You already have this portrait or your character cannot use it.";
            if (count != 1 || c.Items!.Count(tid) > 0) return "One of these is enough.";
        }
        if (currency != 0 || s.ForFriends)
        {
            // These are for good, a second one would be lost
            if (Items.UseOf(tid) is { } use && (use.Mount != 0 || use.Exterior != 0 || use.Pet != 0 || use.Title != 0))
            {
                if (use.Title != 0 && !Game.MayGetTitle(c, use.Title)) return "You already have this title or your character cannot wear it.";
                if (use.Pet != 0 && Pets.Of(c.Selected?[IStorage.PreferenceKey] as LuaTable).Contains(use.Pet)) return "You already have this or your character cannot use it.";
                if (use.Pet == 0 && use.Title == 0 && (use.Mount != 0 ? c.Mounts?.CanUnlock(use.Mount) is not true : c.Mall is not { } own || own.Has(use.Exterior) || !own.Fits(use.Exterior))) return "You already have this or your character cannot use it.";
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

    /// <summary>Returns the reputation this gives: a faction and its points.</summary>
    public static (int Faction, int Points) Sell(Connection c, long? uid, long? shop, long? item, long? slot)
    {
        if (Visited(c, uid, shop) is null || item is null || slot is not (> 0 and < 1000) || c.Items!.At(Bag.Pack, (int)slot) is not var (tid, count) || !c.Items.Sell(item.Value, (int)slot)) { c.Log("Sale refused"); return default; }
        return Treasures.SaleOf(tid) is { } sale ? (sale.Faction, sale.Points * count) : default;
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

/// <summary>
/// The shops of the Writ of the Continents Trader. The client marks them as those of version 2.1. The first takes money, as the original did since
/// December 2018, the others writs. Apart from <see cref="Shops"/>, because the export needs them before there are any shops to load.
/// </summary>
static class ArenaShops
{
    public const int ForMoney = 1316, ForWrits = 1317;
    public static readonly int[] All = [ForMoney, ForWrits, 1318, 1319];
}
