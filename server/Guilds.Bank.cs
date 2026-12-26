namespace CloudriseReborn;

/// <summary>
/// The bank of a guild: pages with 60 slots each, and which rank may store or take on which page. Bag and bank are saved in one step.
/// The client names what it believes to be in a slot. If that is no longer true, it is told what is there and nothing happens.
/// </summary>
sealed partial class Guilds
{
    public const int BankPages = 599, BankChanged = 389, BankAll = 295, BankReset = 285, BankRightsOf = 79;
    const int Slots = 60;
    const long BankTooFar = -5676986602305340672, NoMoving = 2554646496533036242, NoTaking = -1457859855170658174, NoStoring = 3412615320700336326, BankFull = 6055042078559791562;

    static bool MayStore(Guild g, long pid, int page) => LeaderOf(g) == pid || g.BankRights.Any(r => r.Page == page && r.Store && r.Rank == RankOf(g, pid).Number);
    static bool MayTake(Guild g, long pid, int page) => LeaderOf(g) == pid || g.BankRights.Any(r => r.Page == page && r.Take && r.Rank == RankOf(g, pid).Number);
    static bool Exists(Guild g, long page, long slot) => page >= 1 && page <= PagesOf(g) && slot is >= 1 and <= Slots;

    /// <summary>Shows the bank at the chest with this number.</summary>
    public void OpenBank(Connection c, long chest)
    {
        lock (_lock)
        {
            if (GuildOf(PidOf(c)) is not { } g) { Say(c, NoGuild); return; }
            c.Guild.AtBank = g.Id;
            Tell(c, BankReset);
            Tell(c, BankAll, new LuaTable([.. store.GuildBank(g.Id).Where(i => Exists(g, i.Key.Page, i.Key.Slot)).Select(i => (object?)Cell(i.Key, i.Value))]), true, chest);
        }
    }

    public void CloseBank(Connection c) { lock (_lock) c.Guild.AtBank = 0; }
    public void TooFarFromBank(Connection c) => Say(c, BankTooFar);

    /// <summary>From the bag into the bank. A count of 0 means the whole stack. The caller holds the gate of the player and tells about the bag afterwards.</summary>
    public void Store(Connection c, int place, int bagSlot, long page, long slot, long count)
    {
        lock (_lock)
        {
            if (c.Items is not { } bag) return;
            if (!Put()) bag.Refuse(place, bagSlot);

            bool Put()
            {
                long pid = PidOf(c);
                if (GuildOf(pid) is not { } g) { Say(c, NoGuild); return false; }
                if (!Exists(g, page, slot)) { Say(c, BankFull); return false; }
                if (!MayStore(g, pid, (int)page)) { Say(c, NoStoring); return false; }
                if (place != Bag.Pack || bag.Offerable(bagSlot) is not { } offer || Items.Of(bag.At(place, bagSlot)!.Value.Tid) is not { } kind) return false; // bound things stay with their owner
                int tid = bag.At(place, bagSlot)!.Value.Tid;
                if (count == 0) count = offer.Count;
                if (count < 1 || count > offer.Count) return false;
                var bank = store.GuildBank(g.Id);
                var at = ((int)page, (int)slot);
                var there = bank.GetValueOrDefault(at);
                if (there is not null)
                {
                    if (there.Tid != tid || there.Bound || there.Count >= kind.Stack) { TellBank(g, bank, at); return false; }
                    count = Math.Min(count, kind.Stack - there.Count);
                }
                using (store.Together())
                {
                    if (bag.TakeOut(bagSlot, (int)count) is not { } parcel) return false;
                    bank[at] = there is null ? parcel : there with { Count = there.Count + parcel.Count };
                    if (!keep(c)) return false; // somebody else plays the character by now, this bag is not used any more
                    store.SaveGuildBank(g.Id, bank);
                }
                TellBank(g, bank, at);
                return true;
            }
        }
    }

    /// <summary>From the bank into the bag.</summary>
    public void Retrieve(Connection c, long page, long slot, long uid, long seen, long bagSlot, long count)
    {
        lock (_lock)
        {
            long pid = PidOf(c);
            if (c.Items is not { } bag) return;
            if (GuildOf(pid) is not { } g) { Say(c, NoGuild); return; }
            if (!Exists(g, page, slot)) return;
            if (!MayTake(g, pid, (int)page)) { Say(c, NoTaking); return; }
            var bank = store.GuildBank(g.Id);
            var at = ((int)page, (int)slot);
            if (bank.GetValueOrDefault(at) is not { } there || there.Uid != uid || there.Count != seen) { TellBank(g, bank, at); return; }
            if (count == 0) count = there.Count;
            if (count < 1 || count > there.Count) return;
            using (store.Together())
            {
                var part = count == there.Count ? there : there.Part((int)count);
                if (!bag.Receive(part, bagSlot is >= 1 and < 1000 ? (int)bagSlot : 0)) { Say(c, Mail.BagFull); return; }
                if (count == there.Count) bank.Remove(at); else bank[at] = there with { Count = there.Count - (int)count };
                if (!keep(c)) return;
                store.SaveGuildBank(g.Id, bank);
            }
            TellBank(g, bank, at);
        }
    }

    /// <summary>Within the bank: moves, swaps, or puts on one stack.</summary>
    public void MoveInBank(Connection c, long page, long slot, long uid, long seen, long toPage, long toSlot, long count)
    {
        lock (_lock)
        {
            long pid = PidOf(c);
            if (GuildOf(pid) is not { } g) { Say(c, NoGuild); return; }
            if (!Exists(g, page, slot) || !Exists(g, toPage, toSlot) || (page, slot) == (toPage, toSlot)) return;
            int from = (int)page, to = (int)toPage;
            if (from == to ? !MayTake(g, pid, from) && !MayStore(g, pid, from) : !MayTake(g, pid, from) || !MayStore(g, pid, to)) { Say(c, NoMoving); return; }
            var bank = store.GuildBank(g.Id);
            (int, int) a = (from, (int)slot), b = (to, (int)toSlot);
            if (bank.GetValueOrDefault(a) is not { } item || item.Uid != uid || item.Count != seen || Items.Of(item.Tid) is not { } kind) { TellBank(g, bank, a, b); return; }
            if (count == 0) count = item.Count;
            if (count < 1 || count > item.Count) return;
            var other = bank.GetValueOrDefault(b);
            if (other is not null && other.Tid == item.Tid && other.Count < kind.Stack)
            {
                int part = (int)Math.Min(count, kind.Stack - other.Count);
                bank[b] = other with { Count = other.Count + part };
                if (part == item.Count) bank.Remove(a); else bank[a] = item with { Count = item.Count - part };
            }
            else if (other is null && count < item.Count)
            {
                bank[b] = item.Part((int)count);
                bank[a] = item with { Count = item.Count - (int)count };
            }
            else
            {
                if (other is not null && (count < item.Count || from != to && (!MayTake(g, pid, to) || !MayStore(g, pid, from)))) { if (count == item.Count) Say(c, NoMoving); TellBank(g, bank, a, b); return; }
                bank[b] = item;
                if (other is null) bank.Remove(a); else bank[a] = other;
            }
            store.SaveGuildBank(g.Id, bank);
            TellBank(g, bank, a, b);
        }
    }

    /// <summary>What a rank may do with each page: 1 store, 2 take, 3 both. Pages that are not named stay.</summary>
    public void SetBankRights(Connection c, long rank, LuaTable wish)
    {
        lock (_lock)
        {
            if (Led(c) is not { } g) return;
            if (rank == 1) { Say(c, LeaderHasAllRights); return; }
            if (rank is < 1 or > Ranks) { Say(c, BadRights); return; }
            var rights = g.BankRights.Where(r => r.Rank == rank).ToDictionary(r => r.Page);
            foreach (var (page, v) in Entries(wish))
            {
                if (page < 1 || page > PagesOf(g) || v is not (>= 0L and <= 3L)) { Say(c, BadRights); return; }
                rights[(int)page] = new((int)rank, (int)page, ((long)v & 1) != 0, ((long)v & 2) != 0);
            }
            var now = g with { BankRights = [.. g.BankRights.Where(r => r.Rank != rank), .. rights.Values] };
            store.SaveGuild(now);
            TellAll(now, 0, BankRightsOf, g.Id, new LuaTable().Set(rank, BankBits(now, (int)rank)));
        }
    }

    /// <summary>All pages that can ever be, so that a new one has its rights as well.</summary>
    static LuaTable BankBits(Guild g, int rank)
    {
        var t = new LuaTable();
        for (int page = 1; page <= 1 + GuildRules.Abilities.Values.Sum(a => a.Pages); page++)
            t.Set(page, rank == 1 ? 3L : g.BankRights.FirstOrDefault(r => r.Rank == rank && r.Page == page) is { } r ? (r.Store ? 1L : 0) + (r.Take ? 2L : 0) : 0L);
        return t;
    }

    static LuaTable AllBankBits(Guild g)
    {
        var t = new LuaTable();
        for (int rank = 1; rank <= Ranks; rank++) t.Set(rank, BankBits(g, rank));
        return t;
    }

    static LuaTable Cell((int Page, int Slot) at, Bag.Parcel? item)
    {
        var t = new LuaTable((long)at.Page, (long)at.Slot);
        if (item is not null && Items.Of(item.Tid) is not null) t.Array.Add(item.Shown());
        return t;
    }

    /// <summary>Everybody who has the window open sees what is in these slots now.</summary>
    void TellBank(Guild g, Dictionary<(int Page, int Slot), Bag.Parcel> bank, params (int Page, int Slot)[] slots)
    {
        foreach (var (_, o) in Online(g))
            if (o.Guild.AtBank == g.Id) Tell(o, BankChanged, new LuaTable([.. slots.Select(s => (object?)Cell(s, bank.GetValueOrDefault(s)))]));
    }

    /// <summary>What a founder starts with, our own choice: deputies and officers may take, everybody may give.</summary>
    static Guild.BankRight[] FirstBankRights => [.. Enumerable.Range(2, 4).Select(rank => new Guild.BankRight(rank, 1, true, rank < 4))];
}
