namespace CloudriseReborn;

/// <summary>
/// Trading between two players. The messages are read from the client's modules/trade/trade and addons/Trade.
/// Nothing changes hands until both have locked and confirmed, then <see cref="Bag.Trade"/> swaps everything in one step.
/// Any change needs an unlock first, and an unlock takes back both confirmations. Trades are not saved.
/// `online` finds a player in the world.
/// </summary>
sealed class Trades(Func<long, Connection?> online)
{
    const int Asked = 384, Refused = 512, Begun = 51, TheirItem = 204, TheirTaken = 167, TheirMoney = 443, TheirLock = 497, TheirUnlock = 20,
        TheirConfirm = 706, MyItem = 207, MyTaken = 647, MyMoney = 16, MyLock = 486, MyUnlock = 198, Cancelled = 685, Done = 29, Failed = 774;
    /// <summary>A box with an invitation opens or goes away. The window for it is the same for all kinds, "tag" says which.</summary>
    public const int Box = 656, BoxGone = 569;
    const int Slots = 6, Patience = 30_000, MostBoxes = 5;
    const double AskRange = 1000, KeepRange = 2000; // 10 and 20 meters, our own rule. The client offers trading within 5.

    sealed record Request(int Id, Connection From, Connection To, long Until);

    public sealed class Side(Connection conn)
    {
        public readonly Connection Conn = conn;
        public readonly SortedDictionary<int, Bag.Offer> Items = []; // by place in the trade window, 1 to 6
        public long Money;
        public bool Locked, Confirmed;
    }

    public sealed class Trade(Side a, Side b)
    {
        public readonly Side A = a, B = b;
        public Side Of(Connection c) => A.Conn == c ? A : B;
        public Side Other(Connection c) => A.Conn == c ? B : A;
    }

    readonly Lock _lock = new(); // taken after the gate of a player, never before
    readonly Dictionary<Connection, Trade> _of = [];
    readonly List<Request> _requests = [];
    int _lastBox = 1_000_000; // apart from the boxes of the groups

    static long Now => Environment.TickCount64;
    static long PidOf(Connection c) => c.Selected?["pid"] is long p ? p : 0;
    static string NameOf(Connection c) => c.Selected?["prop_base_name"] as string ?? "";
    static void Tell(Connection c, int msg, params object?[] a) { if (c.InWorld) _ = c.Send(CancellationToken.None, msg, a); }

    static bool Near(Connection a, Connection b, double range) =>
        a.InWorld && b.InWorld && a.Place.Scene == b.Place.Scene && Math.Pow(a.Place.X - b.Place.X, 2) + Math.Pow(a.Place.Y - b.Place.Y, 2) <= range * range;

    /// <summary>"Trade" in the menu of another player.</summary>
    public void Ask(Connection c, long pid)
    {
        lock (_lock)
        {
            if (online(pid) is not { } target || target == c || !c.InWorld) return;
            if (_requests.Exists(r => r.From == c && r.To == target)) return; // still open
            if (_of.ContainsKey(c) || _of.ContainsKey(target) || !Near(c, target, AskRange) || target.Ignores(PidOf(c)) || _requests.Count(r => r.To == target) >= MostBoxes)
            {
                Tell(c, Refused, pid, NameOf(target));
                return;
            }
            var request = new Request(++_lastBox, c, target, Now + Patience);
            _requests.Add(request);
            Tell(target, Asked, PidOf(c), NameOf(c)); // only for the sound, the box below carries the answer
            Tell(target, Box, new LuaTable(new LuaTable().Set("msg_id", request.Id).Set("tag", "trade").Set("timeout", Patience).Set("func", true).Set("pinfo", Teams.Card(c))));
        }
    }

    public void Accept(Connection c, long pid)
    {
        lock (_lock)
        {
            if (_requests.Find(r => r.To == c && PidOf(r.From) == pid) is not { } request) return;
            var from = request.From;
            if (_of.ContainsKey(c) || _of.ContainsKey(from) || from.Items is null || c.Items is null || !Near(c, from, AskRange)) { Refuse(request); return; }
            Close(request);
            var trade = new Trade(new(from), new(c));
            _of[from] = _of[c] = trade;
            foreach (var other in _requests.Where(r => r.To == c || r.To == from || r.From == c || r.From == from).ToList()) Refuse(other);
            Tell(from, Begun, PidOf(c), NameOf(c));
            Tell(c, Begun, PidOf(from), NameOf(from));
        }
    }

    public void Reject(Connection c, long pid)
    {
        lock (_lock) if (_requests.Find(r => r.To == c && PidOf(r.From) == pid) is { } request) Refuse(request);
    }

    /// <summary>Puts an item of the bag into one of the six places of the trade window.</summary>
    public void Push(Connection c, int place, int slot, long at)
    {
        lock (_lock)
        {
            if (Changeable(c) is not { } t || at is < 1 or > Slots || place != Bag.Pack || c.Items is not { } bag) return;
            var mine = t.Of(c);
            if (bag.Offerable(slot) is not { } item || mine.Items.Values.Any(o => o.Uid == item.Uid)) return;
            if (mine.Items.ContainsKey((int)at)) Take(t, c, (int)at);
            mine.Items[(int)at] = item;
            Hold(mine);
            Changed(t);
            Tell(c, MyItem, at, (long)Bag.Pack, (long)slot);
            Tell(t.Other(c).Conn, TheirItem, at, bag.RecordAt(Bag.Pack, slot), (long)Bag.Pack, (long)slot);
        }
    }

    public void Pull(Connection c, long at)
    {
        lock (_lock)
            if (Changeable(c) is { } t && at is >= 1 and <= Slots && t.Of(c).Items.ContainsKey((int)at))
            {
                Take(t, c, (int)at);
                Changed(t);
            }
    }

    public void SetMoney(Connection c, long money)
    {
        lock (_lock)
        {
            if (!_of.TryGetValue(c, out var t) || c.Items is not { } bag) return;
            var mine = t.Of(c);
            if (!mine.Locked)
            {
                mine.Money = Math.Clamp(money, 0, bag.Money);
                Changed(t);
                Tell(t.Other(c).Conn, TheirMoney, mine.Money);
            }
            Tell(c, MyMoney, mine.Money);
        }
    }

    public void SetLock(Connection c, bool locked)
    {
        lock (_lock)
        {
            if (!_of.TryGetValue(c, out var t) || t.Of(c) is var mine && mine.Locked == locked) return;
            mine.Locked = locked;
            if (!locked) Changed(t);
            Tell(c, locked ? MyLock : MyUnlock);
            Tell(t.Other(c).Conn, locked ? TheirLock : TheirUnlock);
        }
    }

    /// <summary>
    /// The client sends along what it believes the other one offers: {[place in the window]={uid, loc, slot, count}} and the money.
    /// Returns the trade when both have confirmed, the caller then calls <see cref="Finish"/>.
    /// </summary>
    public Trade? Confirm(Connection c, LuaTable? seen, long money)
    {
        lock (_lock)
        {
            if (!_of.TryGetValue(c, out var t) || !t.A.Locked || !t.B.Locked) return null;
            var mine = t.Of(c);
            var theirs = t.Other(c);
            if (!Matches(seen, theirs) || money != theirs.Money)
            {
                c.Log("Trade: the client confirmed a different state, both are unlocked");
                foreach (var side in (Side[])[t.A, t.B])
                {
                    side.Locked = false;
                    Tell(side.Conn, MyUnlock);
                    Tell(side.Conn, TheirUnlock);
                }
                Changed(t);
                return null;
            }
            if (mine.Confirmed) return null;
            mine.Confirmed = true;
            Tell(theirs.Conn, TheirConfirm);
            return theirs.Confirmed ? t : null;
        }
    }

    /// <summary>The swap. The caller holds the gates of both players, so nothing else touches their bags.</summary>
    public bool Finish(Trade t)
    {
        lock (_lock)
        {
            if (_of.GetValueOrDefault(t.A.Conn) != t || !t.A.Confirmed || !t.B.Confirmed) return false;
            End(t);
            bool done = Near(t.A.Conn, t.B.Conn, KeepRange) && t.A.Conn.Items is { } a && t.B.Conn.Items is { } b
                && Bag.Trade(a, [.. t.A.Items.Values], t.A.Money, b, [.. t.B.Items.Values], t.B.Money);
            foreach (var side in (Side[])[t.A, t.B]) Tell(side.Conn, done ? Done : Failed);
            return done;
        }
    }

    public void Cancel(Connection c)
    {
        lock (_lock)
        {
            if (_of.TryGetValue(c, out var t)) Stop(t);
            foreach (var request in _requests.Where(r => r.From == c).ToList()) Close(request);
        }
    }

    /// <summary>The player leaves its map, by travelling or by logging out.</summary>
    public void Left(Connection c)
    {
        lock (_lock)
        {
            foreach (var request in _requests.Where(r => r.To == c).ToList()) Refuse(request);
            Cancel(c);
        }
    }

    /// <summary>Once a second.</summary>
    public void Tick()
    {
        lock (_lock)
        {
            foreach (var request in _requests.Where(r => r.Until < Now).ToList()) Refuse(request);
            foreach (var t in _of.Values.Distinct().Where(t => !Near(t.A.Conn, t.B.Conn, KeepRange)).ToList()) Stop(t);
        }
    }

    // ---- inside the lock

    Trade? Changeable(Connection c) => _of.TryGetValue(c, out var t) && !t.Of(c).Locked ? t : null;

    static void Changed(Trade t) => t.A.Confirmed = t.B.Confirmed = false;

    static void Hold(Side s) { if (s.Conn.Items is { } bag) bag.Held = [.. s.Items.Values.Select(o => o.Uid)]; }

    static void Take(Trade t, Connection c, int at)
    {
        var mine = t.Of(c);
        mine.Items.Remove(at);
        Hold(mine);
        Tell(c, MyTaken, (long)at);
        Tell(t.Other(c).Conn, TheirTaken, (long)at);
    }

    static bool Matches(LuaTable? seen, Side other)
    {
        if (seen is null) return false;
        var entries = seen.Array.Select((v, i) => (Key: (object)(long)(i + 1), Value: v)).Concat(seen.Hash.Select(kv => (kv.Key, kv.Value))).Where(e => e.Value is not null).ToList();
        return entries.Count == other.Items.Count && entries.All(e => e.Key is long at && other.Items.TryGetValue((int)at, out var o)
            && e.Value is LuaTable item && item["uid"] is long uid && uid == o.Uid && item["count"] is long count && count == o.Count);
    }

    void End(Trade t)
    {
        foreach (var side in (Side[])[t.A, t.B])
        {
            _of.Remove(side.Conn);
            if (side.Conn.Items is { } bag) bag.Held = [];
        }
    }

    void Stop(Trade t)
    {
        End(t);
        Tell(t.A.Conn, Cancelled);
        Tell(t.B.Conn, Cancelled);
    }

    void Close(Request r) { _requests.Remove(r); Tell(r.To, BoxGone, r.Id); }

    void Refuse(Request r)
    {
        Close(r);
        Tell(r.From, Refused, PidOf(r.To), NameOf(r.To));
    }
}
