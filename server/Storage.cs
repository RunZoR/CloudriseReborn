namespace CloudriseReborn;

/// <summary>
/// Where the characters are kept. The game knows only this and no SQL, so that another database can take the place of <see cref="Database"/>.
/// A character is a table as the client knows it, plus one part for each of the keys below in the form their classes save and read.
/// </summary>
interface IStorage : IDisposable
{
    /// <summary>Parts of a character that are never sent to the client.</summary>
    const string QuestKey = "server_quests", PlaceKey = "server_place", ItemKey = "server_items", MallKey = "server_mall", MountKey = "server_mounts";
    const string PreferenceKey = "server_preferences", CraftKey = "server_crafting";
    static readonly string[] Parts = [QuestKey, PlaceKey, ItemKey, MallKey, MountKey, PreferenceKey, CraftKey];

    /// <summary>The names of all characters, a name can be there more than once.</summary>
    List<string> Names();
    /// <summary>The highest id of a character, 0 if there is none.</summary>
    long LastId();
    bool HasCharacters(string account);
    /// <summary>In the order they were made. Contains everything that was handed over before, also what is not written yet. The tables belong to the caller.</summary>
    List<LuaTable> Load(string account);
    /// <summary>What was saved for the account last. Without "coins" if there was nothing yet.</summary>
    LuaTable LoadAccount(string account);

    // These only hand the change over and return at once. The tables must not be changed afterwards.
    void Add(string account, LuaTable actor);
    /// <summary>What belongs to all characters of an account, see <see cref="Wallet"/>.</summary>
    void SaveAccount(string account, LuaTable value);
    void Save(long pid, string part, LuaTable value);
    void Delete(long pid);

    // ---- friends and ignored players. Read anew each time, so changes by hand count at once.

    /// <summary>What this character has to do with others, and others with it. In both directions, also what is not written yet.</summary>
    List<Contact> Contacts(long pid);
    /// <summary>Replaces what the first character has to do with the second one, null for nothing.</summary>
    void SaveContact(long pid, long other, string? relation);
    /// <summary>The characters that exist among these.</summary>
    Dictionary<long, Person> People(IEnumerable<long> pids);
    /// <summary>All characters whose name contains the text, best ones first.</summary>
    List<Person> Search(string name, int most);

    // ---- letters, see <see cref="Mail"/>. Read anew each time, also what is not written yet.

    /// <summary>All letters somebody has received, expired ones too.</summary>
    List<Letter> Letters(long recipient);
    Letter? Letter(long id);
    /// <summary>The highest number of a letter, 0 if there is none.</summary>
    long LastLetter();
    List<long> ExpiredLetters(DateTime now);
    /// <summary>Adds the letter or replaces the one with this number.</summary>
    void SaveLetter(Letter letter);
    void DeleteLetter(long id);

    // ---- guilds, see <see cref="Guilds"/>. Read anew each time, also what is not written yet.

    Guild? Guild(long id);
    /// <summary>The guild somebody belongs to, 0 for none.</summary>
    long GuildOf(long pid);
    /// <summary>The guilds somebody has applied to.</summary>
    List<long> GuildsAskedBy(long pid);
    /// <summary>What the list of guilds shows, in the order they were founded.</summary>
    List<GuildEntry> GuildEntries();
    /// <summary>The highest number of a guild, 0 if there is none.</summary>
    long LastGuild();
    /// <summary>Adds the guild or replaces the one with this number, with all of its members, ranks and applications.</summary>
    void SaveGuild(Guild guild);
    void DeleteGuild(long id);

    // ---- the auction house, see <see cref="AuctionHouse"/>. Read anew each time, also what is not written yet.

    List<Lot> Lots();
    Lot? Lot(long id);
    /// <summary>The highest number of a lot, 0 if there is none.</summary>
    long LastLot();
    /// <summary>Adds the lot or replaces the one with this number.</summary>
    void SaveLot(Lot lot);
    void DeleteLot(long id);

    /// <summary>Until this is disposed nothing is written. What is handed over in the meantime is then written as a whole or not at all.</summary>
    IDisposable Together();
    /// <summary>Waits until everything is really on the disk. False if that took too long.</summary>
    bool Flush(TimeSpan patience);
}

/// <summary>One direction between two characters. A friendship has one row for each side, a request only that of the one who asks.</summary>
sealed record Contact(long Pid, long Other, string Relation)
{
    public const string Friend = "friend", Requested = "requested", Ignored = "ignored";
}

/// <summary>
/// A letter in the box of its recipient. Money is a gift inside, Price is what the recipient has to pay for the items (never both).
/// From is 0 for letters of the server, and for a sender who does not exist any more. Items: number of the slot, 1 to 8.
/// </summary>
sealed record Letter(long Id, long To, long From, string Sender, bool System, string Title, string Content, long Money, long Price, bool Paid, bool Read, DateTime Sent, DateTime Until,
    IReadOnlyDictionary<int, Bag.Parcel> Items)
{
    public bool Owes => Price > 0 && !Paid;
    public bool Empty => Money == 0 && Items.Count == 0;
}

/// <summary>A guild with everything that belongs to it. Hobby: 1 PvE, 2 PvP, 4 both, added up. It never changes, a changed copy is saved instead.</summary>
sealed record Guild(long Id, string Name, long Hobby, string Recruitment, string Notice, DateTime Founded,
    IReadOnlyList<Guild.Rank> Ranks, IReadOnlyList<Guild.Member> Members, IReadOnlyList<Guild.Asker> Askers)
{
    /// <summary>Number 1 belongs to the leader. Position is the order, 1 is the highest. Rights has the bit 1 &lt;&lt; n for each right n of the client.</summary>
    public sealed record Rank(int Number, string Name, int Position, bool Usable, long Rights);
    public sealed record Member(long Pid, int Rank, string Memo, DateTime Joined);
    public sealed record Asker(long Pid, DateTime At);
}

sealed record GuildEntry(long Id, string Name, long Hobby, string Recruitment, string Leader, long Members);

/// <summary>What others may know about a character that is not in the game. Level as the client counts it.</summary>
sealed record Person(long Pid, string Name, long Vocation, long Level, long Portrait, DateTime Seen);

/// <summary>
/// Items offered in the auction house. Start and Buyout (0: none) are for the whole lot. Bidder is 0 while nobody has bid; else Bid is the money of that character, which the lot holds.
/// </summary>
sealed record Lot(long Id, long Seller, string SellerName, Bag.Parcel Item, long Start, long Buyout, long Deposit, long Bidder, string BidderName, long Bid, bool Anonymous, DateTime Created, DateTime Ends)
{
    /// <summary>The highest bid, or where the bidding starts.</summary>
    public long Price => Bidder == 0 ? Start : Bid;
}
