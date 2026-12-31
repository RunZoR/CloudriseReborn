namespace CloudriseReborn;

/// <summary>The shop window with the shop coins, and the wardrobe that shows what was bought there. All read from the client's scripts.</summary>
sealed partial class Game
{
    readonly Mall.Live _mall;
    readonly Banners _banners;
    readonly ShopSettings.Live _settings;
    Config.Mall ShopRules => _settings.Now.Over(Config.Now.Shop);

    const int MallBanners = 140, MallPicture = 411, MallGoods = 778, MallBalance = 368, MallCounts = 745;
    /// <summary>The answer to order 34. 306 ends an exchange (468) instead: it says success too, but leaves the window of the purchase locked until the next login.</summary>
    const int MallOrderResult = 667;
    const int ExteriorAll = 102, ExteriorActive = 371, ExteriorReady = 437, ExteriorOn = 263, ExteriorOff = 355;

    async Task<bool> MallMessage(Connection c, int msg, object?[] a, CancellationToken stop)
    {
        switch (msg)
        {
            case 177: // all goods. The value is the version the client already has, it always gets them anew
                if (c.Mall is { } s)
                {
                    await SendGoods(c, s, stop);
                    await c.Send(stop, MallBanners, ShopRules.Enabled ? _banners.List(_mall.Now, s.Body, DateTime.UtcNow, _settings.Now) : new LuaTable());
                }
                break;
            case 341 when c.Mall is not null && a.ElementAtOrDefault(0) is string picture && At(a, 1) is { } index: // a piece of an advertising picture
                if (_banners.Part(picture, index) is not { } part) break;
                await c.SendFrame(World.ScriptFrame, Pickle.Pack(MallPicture, picture, part.Data, index, part.Last), stop);
                break;
            case 266 or 268: // the balance, on entering and every 30 seconds while the window is open
                if (c.Mall is not null) await SendCoins(c, stop);
                break;
            case 28 or 31 or 90 or 317 or 339: // coupons, banners, statistics and other shops we do not have. The window works without an answer
                break;
            case 34:
                await Order(c, a, stop);
                break;
            case 429 when c.Mall is { } mine && At(a, 0) is { } slot && At(a, 1) is { } id: // wear
                if (!mine.Wear((int)Math.Min(slot, 255), (int)Math.Min(id, int.MaxValue))) { c.Log($"Clothing {id} does not go into slot {slot} or does not belong to the character"); break; }
                await c.Send(stop, ExteriorOn, slot, id);
                Dress(c);
                break;
            case 322 when c.Mall is { } mine && At(a, 0) is { } slot: // take off
                if (!mine.TakeOff((int)Math.Min(slot, 255))) break;
                await c.Send(stop, ExteriorOff, slot);
                Dress(c);
                break;
            default:
                return false;
        }
        return true;
    }

    async Task Order(Connection c, object?[] a, CancellationToken stop)
    {
        if (c.Mall is not { } s || c.Mounts is not { } mounts) return;
        List<(Mall.Good Good, int Price)> bought = [];
        int result;
        lock (s.Wallet.Gate) // another character of the account may be buying at the same moment
        {
            result = !ShopRules.Enabled || !c.InWorld ? Mall.Closed
                : a.FirstOrDefault() is not 1L || Num(a.ElementAtOrDefault(1)) is not { } pay || Num(a.ElementAtOrDefault(2)) is not { } bound || pay != Math.Floor(pay) || Math.Abs(pay) > Mall.MostCoins ? Mall.Unknown
                : _mall.Now.Check(s, mounts, (long)pay, bound == 0 ? 0 : 1, a.ElementAtOrDefault(3), a.ElementAtOrDefault(4), a.ElementAtOrDefault(5), DateTime.UtcNow, out bought);
            if (result == Mall.Fine)
                using (_store.Together()) // coins and goods in one piece
                {
                    foreach (var (good, price) in bought) if (good.Mount == 0) s.Wallet.Buy(good.Exterior, price); else s.Pay(-price);
                    foreach (var (good, _) in bought) if (good.Mount != 0) mounts.Unlock(good.Mount);
                    SaveWallet(c);
                    if (bought.Any(b => b.Good.Mount != 0)) SaveMounts(c);
                }
        }
        if (result != Mall.Fine)
        {
            c.Log($"Purchase refused ({result})");
            await c.Send(stop, MallOrderResult, result);
            if (result is Mall.NotSold or Mall.WrongPrice) await SendGoods(c, s, stop); // an offer has begun or ended since the client got the list
            return;
        }
        c.Log($"Purchase: {string.Join(", ", bought.Select(b => $"{b.Good.Id} for {b.Price}"))}, {s.Coins} shop coins left");
        foreach (int id in bought.Where(b => b.Good.Mount != 0).Select(b => b.Good.Mount)) await TellMount(c, id, stop);
        foreach (int id in bought.Where(b => b.Good.Mount == 0).Select(b => b.Good.Exterior))
        {
            await c.Send(stop, ExteriorActive, id, Mall.State.Record());
            await c.Send(stop, ExteriorReady, id, Mall.State.Record()); // now the client puts it on, if the player wanted that
        }
        TellSiblings(c, [.. bought.Where(b => b.Good.Mount == 0).Select(b => b.Good.Exterior)], [.. bought.Where(b => b.Good.Mount != 0).Select(b => b.Good.Mount)]);
        await c.Send(stop, MallCounts, s.Counts());
        await SendCoins(c, stop);
        await c.Send(stop, MallOrderResult, Mall.Fine);
    }

    /// <summary>Clothes from an item. They belong to the account like those of the shop window.</summary>
    async Task UnlockClothes(Connection c, int id, CancellationToken stop)
    {
        if (c.Mall is not { } s) return;
        lock (s.Wallet.Gate)
        {
            if (s.Has(id)) return;
            s.Wallet.Buy(id, 0);
            SaveWallet(c);
        }
        c.Log($"Clothes {id} unlocked");
        await c.Send(stop, ExteriorActive, id, Mall.State.Record());
        await c.Send(stop, ExteriorReady, id, Mall.State.Record());
        TellSiblings(c, [id], []);
        await c.Send(stop, MallCounts, s.Counts());
    }

    async Task SendGoods(Connection c, Mall.State s, CancellationToken stop)
    {
        var goods = ShopRules.Enabled ? _mall.Now.List(s.Body, DateTime.UtcNow) : new LuaTable();
        c.Log($"→ {MallGoods} ({goods.Hash.Count} goods)"); // the whole list would fill the log
        await c.SendFrame(World.ScriptFrame, Pickle.Pack(MallGoods, goods, s.Counts(), new LuaTable(), 1, null), stop);
    }

    static async Task SendCoins(Connection c, CancellationToken stop)
    {
        await c.Send(stop, MallBalance, 0, c.Mall!.Tell(), null, null, 0, 0);
    }

    /// <summary>The other characters of the account that are in the game have the new things too, and the coins of today.</summary>
    void TellSiblings(Connection c, int[] clothes, int[] mounts)
    {
        if (c.Mall is not { Wallet: var wallet }) return;
        foreach (var o in SignedIn())
        {
            if (o == c || !o.InWorld || o.Mall is not { } s || s.Wallet != wallet || o.Mounts is not { } own || o.Selected is not { } actor) continue;
            void Say(params object?[] m) => o.Post(World.ScriptFrame, Pickle.Pack(m));
            foreach (int id in clothes.Where(s.Fits))
            {
                Say(ExteriorActive, id, Mall.State.Record());
                Say(ExteriorReady, id, Mall.State.Record());
            }
            foreach (int id in mounts.Where(own.Fits)) Say(CollectionNew, id, own.Record(id), 0);
            if (clothes.Length + mounts.Length > 0) Say(MallCounts, s.Counts());
            Say(MallBalance, 0, wallet.Coins, null, null, 0, 0);
        }
    }

    /// <summary>New coins: tells the client and saves.</summary>
    async Task MallNews(Connection c, CancellationToken stop)
    {
        if (c.Mall is not { Changed: true }) return;
        SaveWallet(c);
        await SendCoins(c, stop);
        TellSiblings(c, [], []);
    }

    readonly Lock _wallets = new();

    /// <summary>
    /// Gives the character the things of its account. All characters of an account that are in the game get the same object, it stays as long as one of them does.
    /// </summary>
    void OpenWallet(Connection c, LuaTable actor)
    {
        if (c.Mall is not null) return;
        lock (_wallets)
        {
            var wallet = SignedIn().Where(o => o != c && o.Account == c.Account).Select(o => o.Mall?.Wallet).FirstOrDefault(w => w is not null) ?? Wallet.From(_store.LoadAccount(c.Account), ShopRules.StartCoins);
            c.Mounts = MountsOf(wallet, actor);
            c.Collected = CollectionsOf(wallet, actor);
            c.Mall = MallOf(wallet, actor);
            c.Mall.Rules = () => ShopRules;
            if (wallet.IsNew) SaveWallet(c); // the starting coins, once
        }
    }

    /// <summary>In the order of the changes, so nothing older can overwrite something newer.</summary>
    void SaveWallet(Connection c)
    {
        var wallet = c.Mall!.Wallet;
        lock (wallet.Gate) _store.SaveAccount(c.Account, wallet.Save());
    }

    void SaveMall(Connection c) => Store(c, IStorage.MallKey, c.Mall!.Save());

    /// <summary>Other clothes: for everybody who sees the player, and into the database.</summary>
    void Dress(Connection c)
    {
        SaveMall(c);
        if (c.Items is { } bag && c.InWorld) ShowOutfit(c, bag);
    }

    static int MostGear(Connection c) => c.Place.Copy is { } copy ? Dungeons.MostGear(copy.Book, copy.Difficulty) : 0;

    void ShowOutfit(Connection c, Bag bag)
    {
        long pid = Pid(c.Selected!);
        var outfit = World.Outfit.From(bag, c.Mall, c.Selected?[IStorage.PreferenceKey] as LuaTable);
        var frame = World.Worn(pid, outfit, false);
        lock (_world)
        {
            c.Outfit = outfit;
            foreach (var o in Viewers(pid)) o.Post(World.SyncUpdate, o == c ? World.Worn(pid, outfit, true) : frame);
        }
    }

    static Mall.State MallOf(Wallet wallet, LuaTable actor) => Mall.State.From(wallet, actor[IStorage.MallKey] as LuaTable,
        actor["prop_base_skeleton"] is long body and >= 1 and <= 3 ? (int)body : 1, actor["prop_base_vocation"] is long v and >= 0 and < 31 ? (int)v : 0);
}
