namespace CloudriseReborn;

/// <summary>The shop window with the shop coins, and the wardrobe that shows what was bought there. All read from the client's scripts.</summary>
sealed partial class Game
{
    readonly Mall.Live _mall;

    const int MallGoods = 778, MallBalance = 368, MallCounts = 745, MallOrderResult = 306;
    const int ExteriorAll = 102, ExteriorActive = 371, ExteriorReady = 437, ExteriorOn = 263, ExteriorOff = 355;

    async Task<bool> MallMessage(Connection c, int msg, object?[] a, CancellationToken stop)
    {
        switch (msg)
        {
            case 177: // all goods. The value is the version the client already has, it always gets them anew
                if (c.Mall is { } s) await SendGoods(c, s, stop);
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
        int result = !Config.Now.Shop.Enabled || !c.InWorld ? Mall.Closed
            : a.FirstOrDefault() is not 1L || Num(a.ElementAtOrDefault(1)) is not { } pay || Num(a.ElementAtOrDefault(2)) is not { } bound || pay != Math.Floor(pay) || Math.Abs(pay) > Mall.MostCoins ? Mall.Unknown
            : _mall.Now.Check(s, mounts, (long)pay, bound == 0 ? 0 : 1, a.ElementAtOrDefault(3), a.ElementAtOrDefault(4), a.ElementAtOrDefault(5), DateTime.UtcNow, out bought);
        if (result != Mall.Fine)
        {
            c.Log($"Purchase refused ({result})");
            await c.Send(stop, MallOrderResult, result);
            if (result is Mall.NotSold or Mall.WrongPrice) await SendGoods(c, s, stop); // an offer has begun or ended since the client got the list
            return;
        }
        using (_store.Together()) // coins and goods in one piece
        {
            foreach (var (good, price) in bought) if (good.Mount == 0) s.Buy(good.Exterior, price); else s.Pay(-price);
            SaveMall(c);
            foreach (var (good, _) in bought) if (good.Mount != 0) mounts.Unlock(good.Mount);
            if (bought.Any(b => b.Good.Mount != 0)) SaveMounts(c);
        }
        c.Log($"Purchase: {string.Join(", ", bought.Select(b => $"{b.Good.Id} for {b.Price}"))}, {s.Coins} shop coins left");
        foreach (int id in bought.Where(b => b.Good.Mount != 0).Select(b => b.Good.Mount)) await TellMount(c, id, stop);
        foreach (int id in bought.Where(b => b.Good.Mount == 0).Select(b => b.Good.Exterior))
        {
            await c.Send(stop, ExteriorActive, id, Mall.State.Record());
            await c.Send(stop, ExteriorReady, id, Mall.State.Record()); // now the client puts it on, if the player wanted that
        }
        await c.Send(stop, MallCounts, s.Counts(mounts));
        await SendCoins(c, stop);
        await c.Send(stop, MallOrderResult, Mall.Fine);
    }

    async Task SendGoods(Connection c, Mall.State s, CancellationToken stop)
    {
        var goods = Config.Now.Shop.Enabled ? _mall.Now.List(s.Body, DateTime.UtcNow) : new LuaTable();
        c.Log($"→ {MallGoods} ({goods.Hash.Count} goods)"); // the whole list would fill the log
        await c.SendFrame(World.ScriptFrame, Pickle.Pack(MallGoods, goods, s.Counts(c.Mounts!), new LuaTable(), 1, null), stop);
    }

    static async Task SendCoins(Connection c, CancellationToken stop)
    {
        c.Mall!.Changed = false;
        await c.Send(stop, MallBalance, 0, c.Mall.Coins, null, null, 0, 0);
    }

    /// <summary>New coins: tells the client and saves.</summary>
    async Task MallNews(Connection c, CancellationToken stop)
    {
        if (c.Mall is not { Changed: true }) return;
        await SendCoins(c, stop);
        SaveMall(c);
    }

    void SaveMall(Connection c) => Store(c, IStorage.MallKey, c.Mall!.Save());

    /// <summary>Other clothes: for everybody who sees the player, and into the database.</summary>
    void Dress(Connection c)
    {
        SaveMall(c);
        if (c.Items is { } bag && c.InWorld) ShowOutfit(c, bag);
    }

    void ShowOutfit(Connection c, Bag bag)
    {
        long pid = Pid(c.Selected!);
        var outfit = World.Outfit.From(bag, c.Mall);
        var frame = World.Worn(pid, outfit, false);
        lock (_world)
        {
            c.Outfit = outfit;
            foreach (var o in Viewers(pid)) o.Post(World.SyncUpdate, o == c ? World.Worn(pid, outfit, true) : frame);
        }
    }

    static Mall.State MallOf(LuaTable actor) => Mall.State.From(actor[IStorage.MallKey] as LuaTable,
        actor["prop_base_skeleton"] is long body and >= 1 and <= 3 ? (int)body : 1, actor["prop_base_vocation"] is long v and >= 0 and < 31 ? (int)v : 0);
}
