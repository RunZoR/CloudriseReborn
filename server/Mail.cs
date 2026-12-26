namespace CloudriseReborn;

/// <summary>
/// Letters with items and money. The messages are read from the client's modules/mail and addons/Mail.
/// Every change of a letter is saved together with the bag it belongs to: after a crash both have happened or neither.
/// `free` says whether one player writes to another without postage. Nothing is kept in memory but who has sent how much today. `keep` saves the bag of a player, false if somebody else plays the character by now.
/// </summary>
sealed class Mail(IStorage store, Func<long, Connection?> playing, Func<Connection, bool> keep, Func<long, long, bool> free)
{
    public const int Open = 432, List = 129, New = 220, Detail = 205, Sent = 15, Paid = 23, MoneyTaken = 323, ItemTaken = 740, SentBack = 47, Deleted = 563, Error = 270;
    /// <summary>From the client's settings: postage of a letter, or of each item in it, and how many letters an account may send within a day.</summary>
    public const long Fee = 30;
    public const int MostADay = 30;
    public const int Slots = 8;
    const int MostContent = 1536; // bytes, the client's own limit
    const int MostTitle = 100, MostName = 40, MostInBox = 100, MostListed = 200; // our own rules
    const long MostMoney = 1_000_000_000;
    static readonly TimeSpan Kept = TimeSpan.FromDays(30); // the same
    const long FirstNumber = 1_000_000; // the client numbers its own copies of sent letters from the bottom

    // Texts the client has in its own language, from its table "errors"
    public const long PostmanAway = 3901059379640427709, TooMany = -881655432538494183, BoxFull = 1829018976946652004, TooLittleMoney = -4485664928192537995;
    const long LongTitle = -8612847066955569857, Failed = -8279072550333054035, IgnoredByMe = -8073520312982645207, IgnoredByTarget = 7592236499101229982, MuchPrice = -5281126955005840878,
        LongName = -3766163868176165298, NoRecipient = -2544701165572924110, EmptySlot = -1000989512402999306, NotEmpty = 3660722462817673266,
        MoneyAndPrice = 3926430517285599909, Gone = 4763304420719011787, LongContent = 6286311583786558322, NoReturn = 6733415163406306200, MuchMoney = 8195661421697139645, ToMyself = 8699587472659921218,
        CannotPay = 5529314128347073686;
    public const long BagFull = -1942975372930547621;

    public sealed record Draft(string To, string Title, string Content, long Money, long Price, Bag.Offer[] Items);

    readonly Lock _lock = new(); // may be held while asking the database or for a connection, never the other way round
    readonly Dictionary<string, Queue<DateTime>> _sent = new(StringComparer.OrdinalIgnoreCase); // by account
    long _last = FirstNumber;

    static long PidOf(Connection c) => c.Selected?["pid"] is long p ? p : 0;
    static string NameOf(Connection c) => c.Selected?["prop_base_name"] as string ?? "";
    static void Tell(Connection? c, int msg, params object?[] a) { if (c is { InWorld: true }) _ = c.Send(CancellationToken.None, msg, a); }
    static void Say(Connection c, long error) => Tell(c, Error, error);

    // ---- writing

    /// <summary>The character with this name. Nobody if two old characters share it: things must not go to the wrong one.</summary>
    public Person? Find(string name)
    {
        if (name.IndexOf('@') is >= 0 and var server) name = name[..server]; // name@server
        name = name.Trim().Normalize();
        if (name.Length is 0 or > MostName) return null;
        Person[] all = [.. store.Search(name, 20).Where(p => p.Name.Trim().Normalize().Equals(name, StringComparison.OrdinalIgnoreCase))];
        return all.Length == 1 ? all[0] : all.Count(p => p.Name == name) == 1 ? all.Single(p => p.Name == name) : null;
    }

    /// <summary>Sends a letter of a player. The caller holds the gate of the player and tells about the bag afterwards.</summary>
    public void Send(Connection c, Draft d)
    {
        lock (_lock)
        {
            if (Reason(c, d, out var to) is var error and not 0) { Say(c, error); return; }
            var now = DateTime.UtcNow;
            using (store.Together())
            {
                if (c.Items!.Send(d.Items, d.Money + Postage(d.Items.Length, free(PidOf(c), to!.Pid))) is not { } items) { Say(c, Failed); return; }
                if (!keep(c)) return;
                Add(new(Next(), to!.Pid, PidOf(c), NameOf(c), false, d.Title, d.Content, d.Money, d.Price, false, false, now, now + Kept, Numbered(items)));
            }
            _sent[c.Account].Enqueue(now);
            Tell(c, Sent, d.To, d.Title); // exactly as the client sent them, it looks for them
        }
    }

    public static long Postage(int items, bool free = false) => free ? 0 : Fee * Math.Max(1, items);

    long Reason(Connection c, Draft d, out Person? to)
    {
        to = null;
        long pid = PidOf(c);
        if (d.To.Length > MostName * 2) return LongName;
        if (d.Title.Length > MostTitle) return LongTitle;
        if (System.Text.Encoding.UTF8.GetByteCount(d.Content) > MostContent) return LongContent;
        if (d.Money is < 0 or > MostMoney) return MuchMoney;
        if (d.Price is < 0 or > MostMoney) return MuchPrice;
        if (d.Money > 0 && d.Price > 0) return MoneyAndPrice;
        if (string.IsNullOrWhiteSpace(d.Title) || d.Items.Length > Slots || d.Price > 0 && d.Items.Length == 0 || string.IsNullOrWhiteSpace(d.Content) && d.Items.Length == 0 && d.Money == 0) return Failed;
        var there = Find(d.To);
        if (c.Items is not { } bag || bag.Money < d.Money + Postage(d.Items.Length, there is not null && free(pid, there.Pid))) return TooLittleMoney;
        if (there is not { } found) return NoRecipient;
        if (found.Pid == pid) return ToMyself;
        var contacts = store.Contacts(pid);
        if (contacts.Exists(k => k.Pid == pid && k.Other == found.Pid && k.Relation == Contact.Ignored)) return IgnoredByMe;
        if (contacts.Exists(k => k.Pid == found.Pid && k.Other == pid && k.Relation == Contact.Ignored)) return IgnoredByTarget;
        if (!_sent.TryGetValue(c.Account, out var today)) _sent[c.Account] = today = [];
        while (today.TryPeek(out var first) && first < DateTime.UtcNow.AddDays(-1)) today.Dequeue();
        if (today.Count >= MostADay) return TooMany;
        if (store.Letters(found.Pid).Count(l => !l.System) >= MostInBox) return BoxFull;
        to = found;
        return 0;
    }

    /// <summary>
    /// A letter of the server itself, for example with what somebody has won or sold. It always arrives, also with a full box, and becomes several if there are more than eight items.
    /// To save it together with something else, call this inside of <see cref="IStorage.Together"/>. False if there is no such character. The text is in the client's own notation.
    /// </summary>
    public bool FromServer(long to, string sender, string title, string content, long money = 0, params Bag.Parcel[] items) => FromServer(to, sender, title, content, money, Kept, items);

    /// <summary>The same with a time of its own for taking what is inside.</summary>
    public bool FromServer(long to, string sender, string title, string content, long money, TimeSpan kept, params Bag.Parcel[] items)
    {
        lock (_lock)
        {
            if (!store.People([to]).ContainsKey(to)) return false;
            var now = DateTime.UtcNow;
            using (store.Together())
                foreach (var some in items.Length == 0 ? [[]] : items.Chunk(Slots))
                {
                    Add(new(Next(), to, 0, sender, true, title, content, money, 0, false, false, now, now + kept, Numbered(some)));
                    money = 0;
                }
            return true;
        }
    }

    // ---- reading and taking

    /// <summary>The player has come into the world: a new letter is announced once.</summary>
    public void Entered(Connection c)
    {
        lock (_lock)
        {
            if (c.MailTold) return;
            c.MailTold = true;
            if (Box(PidOf(c)).Find(l => !l.Read) is { } letter) Tell(c, New, Entry(letter));
        }
    }

    public void ShowList(Connection c) { lock (_lock) Tell(c, List, new LuaTable([.. Box(PidOf(c)).Take(MostListed).Select(l => (object?)Entry(l))])); }

    public void Read(Connection c, long id)
    {
        lock (_lock)
        {
            if (Mine(c, id) is not { } letter) return;
            if (!letter.Read) store.SaveLetter(letter = letter with { Read = true });
            var items = new LuaTable();
            foreach (var (slot, i) in letter.Items) items.Set(slot, i.Shown());
            Tell(c, Detail, Entry(letter, items).Set("content", letter.Content), Ends(letter));
        }
    }

    public void Pay(Connection c, long id)
    {
        lock (_lock)
        {
            if (Mine(c, id) is not { } letter || !letter.Owes) return;
            if (c.Items!.Money < letter.Price) { Say(c, CannotPay); return; }
            using (store.Together())
            {
                c.Items.Pay(-letter.Price);
                if (!keep(c)) return;
                store.SaveLetter(letter with { Paid = true, Read = true, Until = DateTime.UtcNow + Kept });
                if (letter.From == 0 || !FromServer(letter.From, NameOf(c), Short("Paid: " + letter.Title), "The recipient has paid for your items. The money is in this letter.", letter.Price))
                    c.Log($"Letter {id}: the sender does not exist any more and gets no money");
            }
            Tell(c, Paid, id);
        }
    }

    public void TakeMoney(Connection c, long id)
    {
        lock (_lock)
        {
            if (Mine(c, id) is not { } letter || letter.Money == 0) return;
            using (store.Together())
            {
                c.Items!.Pay(letter.Money);
                if (!keep(c)) return;
                store.SaveLetter(letter with { Money = 0, Read = true });
            }
            Tell(c, MoneyTaken, id, Ends(letter));
        }
    }

    public void TakeItem(Connection c, long id, long slot)
    {
        lock (_lock)
        {
            if (Mine(c, id) is not { } letter) return;
            if (slot is < 1 or > Slots || !letter.Items.TryGetValue((int)slot, out var item)) { Say(c, EmptySlot); return; }
            if (letter.Owes) { Say(c, CannotPay); return; }
            using (store.Together())
            {
                if (!c.Items!.Receive(item)) { Say(c, BagFull); return; }
                if (!keep(c)) return;
                store.SaveLetter(letter with { Items = letter.Items.Where(i => i.Key != slot).ToDictionary(), Read = true });
            }
            Tell(c, ItemTaken, id, slot, Ends(letter));
        }
    }

    public void SendBack(Connection c, long id)
    {
        lock (_lock)
        {
            if (Mine(c, id) is not { } letter) return;
            if (letter.System || letter.Paid || letter.Empty || !Return(letter, NameOf(c), "The recipient has sent this letter back.")) { Say(c, NoReturn); return; }
            Tell(c, SentBack, id);
        }
    }

    public void Delete(Connection c, long id)
    {
        lock (_lock)
        {
            if (Mine(c, id) is not { } letter) return;
            if (!letter.Empty) { Say(c, NotEmpty); return; }
            store.DeleteLetter(id);
            Tell(c, Deleted, id);
        }
    }

    // ---- what happens by itself

    /// <summary>Once a minute: what nobody took goes back to the player who sent it, everything else is thrown away.</summary>
    public void Tick()
    {
        lock (_lock)
        {
            var now = DateTime.UtcNow;
            foreach (long id in store.ExpiredLetters(now))
            {
                if (store.Letter(id) is not { } letter || letter.Until > now) continue;
                if (!Return(letter, letter.Sender, "Nobody has taken what was in this letter in time.")) store.DeleteLetter(id);
                Tell(playing(letter.To), Deleted, id);
            }
        }
    }

    /// <summary>Deletes a character with the given function, which says whether it did. What it has not taken from other players goes back to them in the same step.</summary>
    public bool Forget(long pid, Func<bool> delete)
    {
        lock (_lock)
            using (store.Together())
            {
                var letters = store.Letters(pid);
                if (!delete()) return false;
                foreach (var letter in letters)
                    if (!Return(letter, letter.Sender, "The recipient does not exist any more.")) store.DeleteLetter(letter.Id);
                return true;
            }
    }

    // ---- inside the lock

    long Next() => _last = Math.Max(_last, store.LastLetter()) + 1;

    static Dictionary<int, Bag.Parcel> Numbered(Bag.Parcel[] items) => items.Index().ToDictionary(i => i.Index + 1, i => i.Item);

    void Add(Letter letter)
    {
        store.SaveLetter(letter);
        Tell(playing(letter.To), New, Entry(letter));
    }

    /// <summary>What the player can see, the newest first.</summary>
    List<Letter> Box(long pid) => [.. store.Letters(pid).Where(l => l.Until > DateTime.UtcNow).OrderByDescending(l => l.Sent).ThenByDescending(l => l.Id)];

    Letter? Mine(Connection c, long id)
    {
        if (store.Letter(id) is { } letter && letter.To == PidOf(c) && letter.Until > DateTime.UtcNow) return letter;
        Say(c, Gone);
        return null;
    }

    /// <summary>Everything inside goes to the sender in a letter of the server, which cannot come back once more.</summary>
    bool Return(Letter letter, string from, string why)
    {
        if (letter.System || letter.Paid || letter.Empty || letter.From == 0) return false;
        using (store.Together())
        {
            if (!FromServer(letter.From, from, Short("Returned: " + letter.Title), why, letter.Money, [.. letter.Items.OrderBy(i => i.Key).Select(i => i.Value)])) return false;
            store.DeleteLetter(letter.Id);
        }
        return true;
    }

    static string Short(string title) => title.Length > MostTitle ? title[..MostTitle] : title;
    static long Ends(Letter letter) => new DateTimeOffset(letter.Until).ToUnixTimeMilliseconds();

    /// <summary>As in the list, or with the full items for the open letter. Type 1 is a letter of a player, whose text the client shows as it is. Paper 1 is for players, 2 for the server.</summary>
    static LuaTable Entry(Letter letter, LuaTable? items = null)
    {
        if (items is null)
        {
            items = new();
            foreach (var (slot, i) in letter.Items) items.Set(slot, new LuaTable((long)i.Tid, (long)i.Count));
        }
        // The title also appears in a line of the client that may read markup.
        return new LuaTable().Set("mail_id", letter.Id).Set("type", letter.System ? 2L : 1L).Set("status", letter.Read ? "read" : "free").Set("title", letter.Title.Replace('<', '‹').Replace('>', '›'))
            .Set("sender_name", letter.Sender).Set("remit", letter.Money).Set("charge", letter.Paid ? -1L : letter.Price).Set("stationery", letter.System ? 2L : 1L)
            .Set("timestamp", new DateTimeOffset(letter.Sent).ToUnixTimeMilliseconds()).Set("deadline", Ends(letter)).Set("appendixes", items);
    }
}
