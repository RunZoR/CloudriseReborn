namespace CloudriseReborn;

/// <summary>
/// The storage all characters of an account share, 16 slots. The window, the messages and the rule that nothing bound goes in are the client's (modules/item/account_bank).
/// It has a second bank for all regions of the original, which one server has no use for. The database is the truth and is asked each time.
/// `keep` saves the bag of a player, false if somebody else plays the character by now. `playing` finds everybody who is signed in with an account.
/// </summary>
sealed class SharedBank(IStorage store, Func<Connection, bool> keep, Func<string, IEnumerable<Connection>> playing)
{
    public const int All = 45, Open = 536, Changed = 98, Put = 546, Take = 421, Move = 17;
    public const int Choice = 748, Chosen = 411; // the client's window for talking to people
    public const int Slots = 16;
    public const long Own = 1, Shared = 2; // our own names for the two answers
    const long Zone = 0; // the bank of this server. 1 is the one for all regions
    const long IsBound = 1699746178299897401, NotThere = -3531986097323846841;
    public const int Patience = 10_000;

    readonly Lock _lock = new(); // may be held while asking the database or a bag, never the other way round

    /// <summary>
    /// A warehouse keeper asks which storage it shall be. How the original led there is not in the client, so this is our own way.
    /// Whoever clicks again without an answer gets the own storage, so that nobody is ever kept from it.
    /// </summary>
    public static async Task Ask(Connection c, long keeper, CancellationToken stop)
    {
        if (c.Keeper is { } asked && asked.Uid == keeper && Environment.TickCount64 - asked.At < Patience) { await Answer(c, Own, stop); return; }
        c.Keeper = (keeper, Environment.TickCount64);
        static LuaTable Entry(string text, long data) => new LuaTable().Set("text", text).Set("data", data);
        await c.Send(stop, Choice, "Which storage would you like to open?", new LuaTable(), new LuaTable(Entry("My own storage", Own), Entry("Shared storage of all my characters", Shared)), "npc", keeper);
    }

    /// <summary>True if the shared storage is wanted. The own one opens here.</summary>
    public static async Task<bool> Answer(Connection c, long answer, CancellationToken stop)
    {
        if (c.Keeper is not { } asked || answer is not (Own or Shared)) return false;
        c.Keeper = null;
        if (answer == Shared) return true;
        await c.Send(stop, Shops.OpenBank, asked.Uid);
        return false;
    }

    public async Task Show(Connection c, long keeper, CancellationToken stop)
    {
        var bank = new LuaTable();
        foreach (var (slot, item) in store.AccountBank(c.Account)) if (Items.Of(item.Tid) is not null) bank.Set((long)slot, item.Shown());
        await c.Send(stop, All, new LuaTable().Set("zone_bank", bank).Set("global_bank", new LuaTable()));
        await c.Send(stop, Open, keeper);
    }

    static bool Exists(long slot) => slot is >= 1 and <= Slots;
    static void Say(Connection c, long error) => _ = c.Send(CancellationToken.None, Guilds.Error, error);

    /// <summary>From the bag into the storage, always the whole stack. Without a slot the first free one. The caller holds the gate of the player and tells about the bag afterwards.</summary>
    public void Store(Connection c, long which, long place, long bagSlot, long slot)
    {
        if (c.Items is not { } bag || bagSlot is < 1 or > 1000) return;
        bool done = false;
        var changed = new List<(int, Bag.Parcel?)>();
        lock (_lock)
        {
            var bank = store.AccountBank(c.Account);
            if (slot < 1) slot = Enumerable.Range(1, Slots).FirstOrDefault(s => !bank.ContainsKey(s));
            if (which != Zone || place != Bag.Pack || bag.At(Bag.Pack, (int)bagSlot) is not { } own || Items.Of(own.Tid) is not { } kind) { }
            else if (bag.Offerable((int)bagSlot) is not { } offer) Say(c, IsBound);
            else if (!Exists(slot) || (kind.Storage & 1 << Bag.Bank) == 0) Say(c, NotThere);
            else
            {
                var there = bank.GetValueOrDefault((int)slot);
                int count = there is null ? offer.Count : there.Tid == own.Tid && !there.Bound ? Math.Min(offer.Count, kind.Stack - there.Count) : 0;
                if (count < 1) Say(c, NotThere);
                else
                    using (store.Together())
                        if (bag.TakeOut((int)bagSlot, count) is { } parcel)
                        {
                            bank[(int)slot] = there is null ? parcel : there with { Count = there.Count + count };
                            if (!keep(c)) return; // this bag is not used any more
                            store.SaveAccountBank(c.Account, bank);
                            done = true;
                        }
            }
            if (Exists(slot)) changed.Add(((int)slot, bank.GetValueOrDefault((int)slot)));
            Tell(c, changed);
        }
        if (!done && place == Bag.Pack) bag.Refuse(Bag.Pack, (int)bagSlot);
    }

    /// <summary>From the storage into the bag, always the whole stack. A slot that is taken or missing means any free one.</summary>
    public void Retrieve(Connection c, long which, long slot, long place, long bagSlot)
    {
        if (c.Items is not { } bag || which != Zone || slot is < 1 or > 1000) return; // more slots than there are can only be emptied
        lock (_lock)
        {
            var bank = store.AccountBank(c.Account);
            if (bank.GetValueOrDefault((int)slot) is { } there)
                using (store.Together())
                {
                    if (!bag.Receive(there, place == Bag.Pack && bagSlot is >= 1 and < 1000 ? (int)bagSlot : 0)) Say(c, Mail.BagFull);
                    else
                    {
                        bank.Remove((int)slot);
                        if (!keep(c)) return;
                        store.SaveAccountBank(c.Account, bank);
                    }
                }
            Tell(c, [((int)slot, bank.GetValueOrDefault((int)slot))]);
        }
    }

    /// <summary>Within the storage: moves, swaps, or puts on one stack.</summary>
    public void Shift(Connection c, long which, long from, long to)
    {
        if (which != Zone || !Exists(from) || !Exists(to) || from == to) return;
        lock (_lock)
        {
            var bank = store.AccountBank(c.Account);
            int a = (int)from, b = (int)to;
            if (bank.GetValueOrDefault(a) is { } item && Items.Of(item.Tid) is { } kind)
            {
                var other = bank.GetValueOrDefault(b);
                if (other is not null && other.Tid == item.Tid && other.Bound == item.Bound && other.Count < kind.Stack)
                {
                    int part = Math.Min(item.Count, kind.Stack - other.Count);
                    bank[b] = other with { Count = other.Count + part };
                    if (part == item.Count) bank.Remove(a); else bank[a] = item with { Count = item.Count - part };
                }
                else
                {
                    bank[b] = item;
                    if (other is null) bank.Remove(a); else bank[a] = other;
                }
                store.SaveAccountBank(c.Account, bank);
            }
            Tell(c, [(a, bank.GetValueOrDefault(a)), (b, bank.GetValueOrDefault(b))]);
        }
    }

    /// <summary>Two characters of an account can play at the same time, both see what is there now.</summary>
    void Tell(Connection c, IEnumerable<(int Slot, Bag.Parcel? Item)> slots)
    {
        foreach (var o in playing(c.Account).Append(c).Distinct().Where(o => o.InWorld))
            foreach (var (slot, item) in slots)
                _ = o.Send(CancellationToken.None, Changed, Zone, (long)slot, item is not null && Items.Of(item.Tid) is not null ? item.Shown() : null);
    }
}
