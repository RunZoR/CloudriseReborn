namespace CloudriseReborn;

/// <summary>The auction house: who asks for what. The rules are in <see cref="AuctionHouse"/>.</summary>
sealed partial class Game
{
    async Task<bool> AuctionMessage(Connection c, int msg, object?[] a, CancellationToken stop)
    {
        if (msg is not (AuctionHouse.Search or AuctionHouse.MySales or AuctionHouse.MyBids or AuctionHouse.PlaceBid or AuctionHouse.Buyout
            or AuctionHouse.Put or AuctionHouse.Cancel or AuctionHouse.Market)) return false;
        if (!c.InWorld || c.Items is null) return true;
        if (!Config.Now.Auction.Enabled) { await c.Send(stop, Mail.Error, AuctionHouse.Refused); return true; }
        if (!Allowed(c, Shops.AtAuction(c.Place), "auction house without an auctioneer")) { await c.Send(stop, Mail.Error, AuctionHouse.Away); return true; }
        if (_fight.LifeOf(Pid(c.Selected!)) <= 0) { await c.Send(stop, Mail.Error, AuctionHouse.Dead); return true; }
        static long? Whole(object? v) => Num(v) is { } n && Math.Abs(n) < 1e15 && n == Math.Floor(n) ? (long)n : null;
        long? Arg(int i) => Whole(a.ElementAtOrDefault(i));
        switch (msg)
        {
            case AuctionHouse.Search:
            {
                // version, name, sort, first line, lowest and highest level, quality, kinds, only what I can use
                var types = a.ElementAtOrDefault(7) is LuaTable t ? t.Array.Take(4).Select(x => Whole(x) ?? -1).ToArray() : [];
                _auction.Find(c, new(a.ElementAtOrDefault(1) as string ?? "", Arg(4), Arg(5), Arg(6), types, a.ElementAtOrDefault(8) is true, Arg(2) ?? 10, Arg(3) ?? 1));
                return true;
            }
            case AuctionHouse.MySales or AuctionHouse.MyBids: _auction.Own(c, msg == AuctionHouse.MyBids); return true;
            case AuctionHouse.Market: if (Arg(0) is { } tid and > 0 and <= int.MaxValue) _auction.Price(c, tid); return true;
            case AuctionHouse.PlaceBid: if (Arg(0) is { } id && Arg(1) is { } amount) _auction.Bid(c, id, amount); break;
            case AuctionHouse.Buyout: if (Arg(0) is { } lot && Arg(1) is { } price) _auction.BuyNow(c, lot, price); break;
            case AuctionHouse.Cancel: if (Arg(0) is { } gone) _auction.Withdraw(c, gone); break;
            case AuctionHouse.Put:
                // {uid}, how many lots, items in each, where bidding starts, buyout price, duration 1 to 3, anonymous
                if (a.ElementAtOrDefault(0) is LuaTable { Array: [long uid, ..] } && Arg(1) is { } lots && Arg(2) is { } count && Arg(3) is { } start && Arg(5) is { } time)
                    _auction.Offer(c, uid, lots, count, start, Arg(4) ?? 0, time, a.ElementAtOrDefault(6) is true);
                else c.Log("Offer refused, it is not complete");
                break;
        }
        await ItemNews(c, stop);
        return true;
    }

    async Task RunAuction(CancellationToken stop)
    {
        using var clock = new PeriodicTimer(TimeSpan.FromSeconds(5));
        try { do try { _auction.Tick(); } catch (Exception e) { Program.Log("Auction: " + e); } while (await clock.WaitForNextTickAsync(stop)); }
        catch (OperationCanceledException) { }
    }
}
