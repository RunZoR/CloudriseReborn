namespace CloudriseReborn;

/// <summary>
/// The auction house. The messages are read from the client's modules/auction and addons/Auction, the deposit, tax and limits are the defaults of its table global_config
/// (see <see cref="Config.Auction"/>). Everything that leaves the house goes by letter (<see cref="Mail"/>), so it reaches players who are offline and never needs room in a bag.
/// Every change is saved together with the bag and the letters it belongs to: after a crash all of it has happened or nothing.
/// The money of the highest bid is held by the lot itself until it is sold or somebody bids more.
/// </summary>
sealed class AuctionHouse(IStorage store, Mail mail, Func<long, Connection?> playing, Func<Connection, bool> keep)
{
    public const int Open = 590, Results = 234, MarketPrice = 456, Changed = 172;
    /// <summary>What the client asks the server for.</summary>
    public const int Search = 404, MySales = 229, MyBids = 357, PlaceBid = 376, Buyout = 308, Put = 310, Cancel = 232, Market = 30;
    const int MySalesList = 88, MyBidsList = 89, Page = 50; // the client's own numbers
    const long MostPrice = 499_999_999; // the client's input fields end here
    const int MostName = 60;

    // Texts the client has in its own language, from its table "errors"
    public const long TooMany = -5217907025411375005, Away = -6453945481894364564, Dead = 399638533393935146, Refused = 2215303201620972597, Unfinished = -2652962390160208932;

    public const string Sender = "Auction house";

    readonly Lock _lock = new(); // may be held while asking the database, the mail or for a connection, never the other way round
    long _last;

    static Config.AuctionRules Rules => Config.Now.Auction;
    static long PidOf(Connection c) => c.Selected?["pid"] is long p ? p : 0;
    static string NameOf(Connection c) => c.Selected?["prop_base_name"] as string ?? "";
    static void Tell(Connection? c, int msg, params object?[] a) { if (c is { InWorld: true }) _ = c.Send(CancellationToken.None, msg, a); }
    static void Say(Connection c, long error) => Tell(c, Mail.Error, error);

    /// <summary>What it costs to offer one lot, the same way the client shows it.</summary>
    public static long DepositFor(long start, long buyout, int count, int hours)
    {
        double rate = hours switch { 12 => Rules.DepositRate12Hours, 24 => Rules.DepositRate24Hours, _ => Rules.DepositRate48Hours };
        return (long)Math.Ceiling(Math.Max(buyout > 0 ? buyout : start, (double)Rules.DepositMin * count) * rate);
    }

    public static long TaxFor(long price) => (long)(price * Rules.TaxRate);

    // ---- offering

    /// <summary>
    /// Offers <paramref name="lots"/> lots of <paramref name="count"/> items each, taken from the stacks of the item with this number.
    /// Start and buyout are for one lot. The caller holds the gate of the player and tells about the bag afterwards.
    /// </summary>
    public void Offer(Connection c, long uid, long lots, long count, long start, long buyout, long time, bool anonymous)
    {
        lock (_lock)
        {
            int hours = time switch { 1 => 12, 2 => 24, 3 => 48, _ => 0 };
            if (hours == 0 || lots is < 1 or > 1000 || count is < 1 or > 100_000 || start is < 1 or > MostPrice || buyout is < 0 or > MostPrice || buyout > 0 && buyout < start
                || c.Items is not { } bag || bag.Sellable(uid) is not { } kind || Items.Of(kind.Tid) is not { } item || count > Math.Max(1, item.Stack)
                || lots * count > kind.Total || start / count < item.Sell) { c.Log("Offer refused"); Say(c, Refused); return; }
            long pid = PidOf(c);
            if (store.Lots().Count(l => l.Seller == pid) + lots > Rules.MostListings) { Say(c, TooMany); return; }
            long deposit = DepositFor(start, buyout, (int)count, hours), all = deposit * lots;
            if (bag.Money < all) { Say(c, Mail.TooLittleMoney); return; }
            var now = DateTime.UtcNow;
            using (store.Together())
            {
                var taken = Enumerable.Range(0, (int)lots).Select(_ => bag.TakeForSale(uid, (int)count)).ToArray();
                bag.Pay(-all);
                if (!keep(c)) return;
                foreach (var parcel in taken)
                    if (parcel is not null)
                        store.SaveLot(new(Next(), pid, NameOf(c), parcel, start, buyout, deposit, 0, "", 0, anonymous, now, now.AddHours(hours)));
            }
            Tell(c, Changed, _last);
        }
    }

    // ---- buying

    /// <summary>Bids this much for a lot. From the buyout price on it is a purchase.</summary>
    public void Bid(Connection c, long id, long amount)
    {
        lock (_lock)
        {
            if (Wanted(c, id) is not { } lot) return;
            if (lot.Buyout > 0 && amount >= lot.Buyout) { Sell(c, lot, lot.Buyout); return; }
            long pid = PidOf(c);
            if (lot.Bidder == pid || amount > MostPrice || amount < (lot.Bidder == 0 ? lot.Start : lot.Bid + 1)) { Say(c, Refused); Tell(c, Changed, id); return; }
            if (c.Items!.Money < amount) { Say(c, Mail.TooLittleMoney); return; }
            var soon = DateTime.UtcNow.AddMinutes(Rules.ExtendMinutes);
            using (store.Together())
            {
                c.Items.Pay(-amount);
                if (!keep(c)) return;
                Refund(lot);
                // A bid at the last moment leaves the others time to answer.
                store.SaveLot(lot with { Bidder = pid, BidderName = NameOf(c), Bid = amount, Ends = lot.Ends < soon ? soon : lot.Ends });
            }
            Tell(c, Changed, id);
            Tell(playing(lot.Bidder), Changed, id);
        }
    }

    /// <summary>Buys a lot at once. The client sends the price it showed: with another one the lot is left alone.</summary>
    public void BuyNow(Connection c, long id, long price)
    {
        lock (_lock)
        {
            if (Wanted(c, id) is not { } lot) return;
            if (lot.Buyout == 0 || price != lot.Buyout) { Say(c, Refused); Tell(c, Changed, id); return; }
            Sell(c, lot, lot.Buyout);
        }
    }

    /// <summary>Takes a lot back that nobody has bid for yet. The deposit stays with the house.</summary>
    public void Withdraw(Connection c, long id)
    {
        lock (_lock)
        {
            if (store.Lot(id) is not { } lot || lot.Seller != PidOf(c) || lot.Bidder != 0 || lot.Ends <= DateTime.UtcNow) { Say(c, Refused); return; }
            using (store.Together())
                Back(lot, "Offer withdrawn: ", "You have withdrawn your offer. The deposit is not returned.");
            Tell(c, Changed, id);
        }
    }

    // ---- looking

    public sealed record Filter(string Name, long? MinLevel, long? MaxLevel, long? Quality, long[] Types, bool OnlyUsable, long Sort, long From);

    public void Find(Connection c, Filter f)
    {
        lock (_lock)
        {
            var name = f.Name.Trim();
            if (name.Length > MostName) name = name[..MostName];
            var bag = c.Items!;
            var now = DateTime.UtcNow;
            var found = store.Lots().Where(l => l.Ends > now && Matches(l, name, f, bag));
            Func<Lot, IComparable> by = (f.Sort / 2) switch
            {
                1 => l => Goods.NameOf(l.Item.Tid),
                3 => l => Items.Of(l.Item.Tid)?.Level ?? 0,
                4 => l => (double)l.Price / l.Item.Count,
                5 => l => l.Buyout == 0 ? double.MaxValue : (double)l.Buyout / l.Item.Count,
                _ => l => l.Ends,
            };
            var sorted = (f.Sort % 2 == 0 ? found.OrderBy(by) : found.OrderByDescending(by)).ThenBy(l => l.Id).ToArray();
            int from = (int)Math.Clamp(f.From, 1, int.MaxValue - Page);
            Answer(c, sorted.Skip(from - 1).Take(Page), sorted.Length, from, null);
        }
    }

    static bool Matches(Lot l, string name, Filter f, Bag bag)
    {
        int tid = l.Item.Tid;
        if (Items.Of(tid) is not { } item) return false;
        if (f.MinLevel is { } low && item.Level < low || f.MaxLevel is > 0 and var high && item.Level > high) return false;
        if (f.Quality is >= 0 and var quality && Goods.QualityOf(tid) != quality) return false;
        if (!Goods.In(tid, f.Types)) return false;
        if (f.OnlyUsable && (item.Level > bag.Level || !Items.For(tid, bag.Vocation))) return false;
        return name.Length == 0 || Goods.NamesOf(tid).Any(n => n.Contains(name, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>The own lots, or those the player is the highest bidder of.</summary>
    public void Own(Connection c, bool bids)
    {
        lock (_lock)
        {
            long pid = PidOf(c);
            var mine = store.Lots().Where(l => l.Ends > DateTime.UtcNow && (bids ? l.Bidder : l.Seller) == pid).OrderBy(l => l.Ends).ThenBy(l => l.Id).ToArray();
            Answer(c, mine, mine.Length, 1, bids ? MyBidsList : MySalesList);
        }
    }

    /// <summary>The lowest price of one piece of this item right now. The client warns from five times as much on.</summary>
    public void Price(Connection c, long tid)
    {
        lock (_lock)
        {
            var prices = store.Lots().Where(l => l.Ends > DateTime.UtcNow && l.Item.Tid == tid).Select(l => (l.Buyout > 0 ? l.Buyout : l.Price) / l.Item.Count).ToArray();
            Tell(c, MarketPrice, tid, prices.Length == 0 ? 0L : prices.Min());
        }
    }

    void Answer(Connection c, IEnumerable<Lot> lots, int total, int from, int? kind)
    {
        long pid = PidOf(c);
        var list = new LuaTable([.. lots.Select(l => (object?)Entry(l, pid))]);
        var reply = new LuaTable().Set("total", total).Set("from", from).Set("auction_list", list);
        if (kind is { } k) reply.Set("qob", k);
        Tell(c, Results, reply);
    }

    /// <summary>One line of the client's lists. "price" is the highest bid, or where the bidding starts. No buyout price is told as none at all.</summary>
    static LuaTable Entry(Lot l, long reader)
    {
        var t = new LuaTable().Set("id", l.Id).Set("item", l.Item.Shown()).Set("price", l.Price).Set("bid_price", l.Price)
            .Set("deadline", new DateTimeOffset(l.Ends).ToUnixTimeMilliseconds()).Set("anony", l.Anonymous)
            .Set("owner_name", l.Anonymous && l.Seller != reader ? "" : l.SellerName).Set("bidder_name", l.BidderName);
        if (l.Buyout > 0) t.Set("buyout", l.Buyout);
        return t;
    }

    // ---- what happens by itself

    /// <summary>Lots whose time is over go to the highest bidder, or back to the seller.</summary>
    public void Tick()
    {
        lock (_lock)
        {
            var now = DateTime.UtcNow;
            foreach (var lot in store.Lots().Where(l => l.Ends <= now).Take(200))
                using (store.Together())
                {
                    if (lot.Bidder != 0 && store.People([lot.Bidder]).ContainsKey(lot.Bidder)) Deliver(lot, lot.Bidder, lot.Bid);
                    else Back(lot, "Not sold: ", "Nobody has bought your offer in time. The deposit is not returned.");
                    Tell(playing(lot.Seller), Changed, lot.Id);
                    Tell(playing(lot.Bidder), Changed, lot.Id);
                }
        }
    }

    /// <summary>
    /// Deletes a character with the given function, which says whether it did. Not while it offers something or holds the highest bid:
    /// items and money of others are bound to that.
    /// </summary>
    public bool Delete(long pid, Func<bool> delete)
    {
        lock (_lock) return !store.Lots().Any(l => l.Seller == pid || l.Bidder == pid) && delete();
    }

    public bool Trades(long pid) { lock (_lock) return store.Lots().Any(l => l.Seller == pid || l.Bidder == pid); }

    // ---- inside the lock

    long Next() => _last = Math.Max(_last, store.LastLot()) + 1;

    Lot? Wanted(Connection c, long id)
    {
        if (store.Lot(id) is { } lot && lot.Ends > DateTime.UtcNow && lot.Seller != PidOf(c)) return lot;
        Say(c, Refused);
        Tell(c, Changed, id);
        return null;
    }

    /// <summary>The buyer pays now. If it is the highest bidder, the bid comes back by letter like for anybody else.</summary>
    void Sell(Connection c, Lot lot, long price)
    {
        if (c.Items!.Money < price) { Say(c, Mail.TooLittleMoney); return; }
        using (store.Together())
        {
            c.Items.Pay(-price);
            if (!keep(c)) return;
            Refund(lot);
            Deliver(lot, PidOf(c), price);
        }
        Tell(c, Changed, lot.Id);
        Tell(playing(lot.Seller), Changed, lot.Id);
    }

    void Refund(Lot lot)
    {
        if (lot.Bidder != 0) Send(lot.Bidder, "Outbid: ", lot, "Somebody else has offered more. Your bid is in this letter.", lot.Bid);
    }

    void Deliver(Lot lot, long buyer, long price)
    {
        long tax = TaxFor(price);
        Send(buyer, "Bought: ", lot, $"Your purchase for {price} silver is in this letter.", 0, lot.Item);
        Send(lot.Seller, "Sold: ", lot, $"Sold for {price} silver. Tax: {tax} silver. Your deposit of {lot.Deposit} silver is returned.", price - tax + lot.Deposit);
        store.DeleteLot(lot.Id);
    }

    void Back(Lot lot, string title, string text)
    {
        Send(lot.Seller, title, lot, text, 0, lot.Item);
        store.DeleteLot(lot.Id);
    }

    void Send(long to, string title, Lot lot, string text, long money, params Bag.Parcel[] items)
    {
        var name = Goods.NameOf(lot.Item.Tid);
        var line = title + (lot.Item.Count > 1 ? $"{lot.Item.Count}x " : "") + name;
        if (!mail.FromServer(to, Sender, line.Length > 100 ? line[..100] : line, text, money, TimeSpan.FromDays(Rules.LetterDays), items))
            Program.Log($"Auction {lot.Id}: character {to} does not exist any more, its letter with {money} silver is not sent");
    }
}
