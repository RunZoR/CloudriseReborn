namespace CloudriseReborn;

/// <summary>What the client's tables say about items: where they fit, how many stack, which quest gives them, which enemy drops them.</summary>
static class Items
{
    /// <summary>
    /// Slots and Storage are bit masks (bit n = equipment slot n, or place n of a <see cref="Bag"/>), so is Vocations.
    /// Capacity is the room a bag adds.
    /// </summary>
    public sealed record Template(int Slots, int Storage, int Stack, int Sell, int Vocations, int Level, bool Discard, int Capacity, int Buy)
    {
        public static Template From(int[] v) => new(v[0], v[1], v[2], v[3], v[4], v[5], v[6] != 0, v[7], v[8]);
        public int[] Save() => [Slots, Storage, Stack, Sell, Vocations, Level, Discard ? 1 : 0, Capacity, Buy];
    }

    /// <summary>What using an item does. Consume is how many are used up. Gear: it holds a random piece of equipment of this item level. Any: one of these items. Exterior: clothes for the wardrobe. Portrait: see <see cref="Portraits"/>, Title: <see cref="Titles"/>. Collection: a new one, its next level or experience for it.</summary>
    public sealed record Use(int Consume, long Money, int Heal, int[][] Gives, int Mount = 0, int Pet = 0, int Gear = 0, int[]? Pool = null, int[]? Any = null, int Exterior = 0, int Portrait = 0, int Title = 0, int[][]? Elixirs = null,
        int Collection = 0, int CollectionLevel = 0, int CollectionExperience = 0);

    /// <summary>How long an item cannot be used again, in ms, and the shared cooldowns it starts. Potions of all kinds rest together, for instance.</summary>
    public sealed record Pause(int Time, int[] Together);

    sealed record File(Dictionary<int, int[]> Items, Dictionary<int, Use> Uses, Dictionary<int, int[]> Rewards, Dictionary<int, Dictionary<int, SortedDictionary<int, int[]>>> Drops, int[] Common, Find[] Finds, Dictionary<int, int> Most, Dictionary<int, Pause>? Pauses = null, Dictionary<int, int>? Shared = null);

    /// <summary>What the client lists for all enemies of a map by their rank there (1 ordinary, 2 elite, 3 boss) and level. To 0: at every level.</summary>
    public sealed record Find(int Map, int From, int To, int[] Ranks, int[] Items);

    public static Pause? PauseOf(int tid) => Data.Pauses?.GetValueOrDefault(tid);
    /// <summary>How long a shared cooldown lasts, by its number.</summary>
    public static int SharedPause(int id) => Data.Shared?.GetValueOrDefault(id) ?? 0;
    static readonly Dictionary<int, Template> All;
    static readonly File Data;

    static Items()
    {
        Data = Content.Load<File>("items.json");
        All = Data.Items.ToDictionary(i => i.Key, i => Template.From(i.Value));
    }

    public static int Count => All.Count;
    public static Template? Of(int tid) => All.GetValueOrDefault(tid);
    public static Use? UseOf(int tid) => Data.Uses.GetValueOrDefault(tid);
    /// <summary>What fills an elixir, see <see cref="CloudriseReborn.Elixirs"/>.</summary>
    public static IEnumerable<int> Flasks => Data.Uses.Where(u => u.Value.Elixirs is { Length: > 0 }).Select(u => u.Key).Order();
    /// <summary>What a merchant asks for. Never less than he pays, or selling would make money out of nothing.</summary>
    public static long PriceOf(int tid) => Of(tid) is { } t ? Math.Max(1, Math.Max(t.Buy, t.Sell)) : 0;
    /// <summary>One that gives the bag or the bank more room, for the self-test.</summary>
    public static int Extension => All.First(i => i.Value.Capacity > 0).Key;
    public static bool IsEquip(int tid) => tid >> 24 is 5 or 6 or 7;
    public static bool For(int tid, int vocation) => Of(tid) is { } t && (t.Vocations == 0 || (t.Vocations & 1 << vocation) != 0);

    /// <summary>The items of a quest that the class can use. The client shows up to six.</summary>
    public static int[] RewardsOf(int quest, int vocation) => [.. Data.Rewards.GetValueOrDefault(quest, []).Where(i => For(i, vocation)).Take(6)];
    public static IEnumerable<(int Quest, int Item)> QuestItems => Data.Rewards.SelectMany(r => r.Value.Select(i => (r.Key, i)));
    public static IEnumerable<int> QuestsWith(int tid) => Data.Rewards.Where(r => r.Value.Contains(tid)).Select(r => r.Key);
    /// <summary>All that enemies drop and quests give, for the self-test.</summary>
    public static IEnumerable<int> AllLoot => Data.Drops.Values.SelectMany(m => m.Values).SelectMany(e => e.Values).SelectMany(l => l);
    public static IEnumerable<int> AllRewards => Data.Rewards.Values.SelectMany(l => l);
    public static int QuestsWithRewards => Data.Rewards.Count;

    // These two are our own values, the original ones ran on the server. The loot is in Loot.
    public static long QuestMoney => Config.Now.Money(500);
    public static long EnemyMoney => Config.Now.Money(20);

    /// <summary>Everybody on this map for whom the client lists loot.</summary>
    public static IEnumerable<int> SourcesOf(int map) => Data.Drops.GetValueOrDefault(map)?.Keys ?? Enumerable.Empty<int>();

    /// <summary>What the client lists for a boss or a chest of a dungeon at exactly this difficulty.</summary>
    public static int[] ExactLoot(int map, int source, int mode) =>
        Data.Drops.GetValueOrDefault(LootMap(map, source))?.GetValueOrDefault(source)?.GetValueOrDefault(mode)
        // A raid in two halves: the list of the extreme form stands under the other one.
        ?? (Dungeons.All.TryGetValue(map, out var d) && d.Modes.TryGetValue(mode, out var m) && m.Like != 0
            ? Data.Drops.Where(o => Dungeons.All.ContainsKey(o.Key)).Select(o => o.Value.GetValueOrDefault(source)?.GetValueOrDefault(mode)).FirstOrDefault(l => l is not null) : null) ?? [];

    /// <summary>
    /// What the client lists for this enemy on this map at this difficulty of a dungeon. If it has no list for that one, the
    /// nearest easier one counts, else the easiest. Outside of dungeons (difficulty 0) that is the easiest.
    /// </summary>
    public static int[] LootOf(int map, int enemy, int difficulty = 0)
    {
        if (Data.Drops.GetValueOrDefault(map)?.GetValueOrDefault(enemy) is not { Count: > 0 } lists) return [];
        int best = lists.Keys.LastOrDefault(k => k <= difficulty, lists.Keys.First());
        return lists[best];
    }

    /// <summary>The packages an enemy of the open world can have. Maps without a rule of the client take the one for the level, that is our own.</summary>
    public static int[] PackagesOf(int map, int level, int rank)
    {
        Find[] fitting = [.. Data.Finds.Where(f => f.To > 0 && f.From <= level && level <= f.To && f.Ranks.Contains(rank))];
        Find[] here = [.. fitting.Where(f => f.Map == map)];
        return [.. (here.Length > 0 ? here : fitting).SelectMany(f => f.Items).Distinct()];
    }
    /// <summary>What every enemy of this map can have, such as a material that is only found there.</summary>
    public static int[] SpecialsOf(int map, int rank) => [.. Data.Finds.Where(f => f.To == 0 && f.Map == map && f.Ranks.Contains(rank)).SelectMany(f => f.Items).Distinct()];
    /// <summary>How many of it a character can have, 0 without a limit.</summary>
    public static int MostOf(int tid) => Data.Most.GetValueOrDefault(tid);

    /// <summary>The map whose list counts for a boss. Some dungeons are the harder half of another one, the client lists their loot there.</summary>
    public static int LootMap(int map, int enemy) => Data.Drops.GetValueOrDefault(map)?.ContainsKey(enemy) == true ? map
        : Data.Drops.Where(m => Dungeons.All.ContainsKey(m.Key) && m.Value.ContainsKey(enemy)).Select(m => m.Key).FirstOrDefault(map);

    /// <summary>The healing potions for an enemy of this level: the best ones it reaches.</summary>
    public static int[] CommonLoot(int level)
    {
        var fitting = Data.Common.Where(i => Of(i) is { } t && t.Level <= level).ToArray();
        if (fitting.Length == 0) return [];
        int best = fitting.Max(i => Of(i)!.Level);
        return [.. fitting.Where(i => Of(i)!.Level == best)];
    }
}

/// <summary>
/// The items of one character: bag, bank and equipment. The client keeps the same list and is told every change.
/// Places as in the client: 2 bag, 3 bank, 4 bag extensions, 6 quest items, 7 currency, 8 items of a map, from 9 on the sets of equipment, of which one is worn.
/// </summary>
sealed partial class Bag
{
    public const int Pack = 2, Bank = 3, Extensions = 4, BankExtensions = 5, FirstSet = 9, Sets = 6;
    const int PackSize = 24, BankSize = 16, ExtensionSlots = 4, BankExtensionSlots = 8, SpecialSlots = 128, WornSlots = 22; // the client's own start values
    const int ItemInit = 399, ItemChange = 12, ItemSwap = 611, ItemMerge = 752, ItemSplit = 446, PackResize = 96, BankResize = 646, BankInit = 494, SetSwitch = 35;

    sealed class Item(long uid, int tid, int count, bool bound)
    {
        public long Uid = uid;
        public readonly int Tid = tid;
        public int Count = count;
        public bool Bound = bound;
        public bool Locked; // the player has put a lock on it, so that he does not sell or throw it away by mistake
        public Equips.Value[] Basic = [], Random = []; // the values of equipment
        public Upgrade Up = Upgrade.None;

        public Item Drawn() { if (Items.IsEquip(Tid)) (Basic, Random) = Equips.Draw(Tid); return this; }
    }

    readonly SortedDictionary<(int Place, int Slot), Item> _items = [];
    readonly Queue<(int Tid, int Count, bool Bound)> _waiting = []; // there was no room for these yet
    /// <summary>How many stacks wait for room.</summary>
    public int Waiting => _waiting.Count;
    public const int MostWaiting = 20; // what comes on top is lost, or farming with a full bag would grow without end

    /// <summary>Loot: true if it is in the bag, false if it waits for room, null if it is lost.</summary>
    public bool? Loot(int tid, int count, bool bound = false)
    {
        if (Waiting >= MostWaiting) return null;
        int before = Waiting;
        Await(tid, count, bound);
        return Waiting == before;
    }
    // Saved together with the items. One entry per source, replaced at the next reset.
    // The equipment that a raid has shared is claimed under the negative number of its source.
    // Map 0 counts the raid bosses of a level of equipment that had none for the character.
    readonly System.Collections.Concurrent.ConcurrentDictionary<(int Map, int Mode, int Source), long> _claims = []; // a boss may fall while something else is saved
    public long Misses(int tier) => _claims.GetValueOrDefault((0, tier, 0));
    // And under numbers below 0 the bounties: which week had how many of each kind, and the experience of the seal.
    const int BountyWeek = -10, SealPlace = -20;
    public int BountiesOf(int kind, long week) => ClaimsSince(week, (map, mode, _) => map == 0 && mode == BountyWeek - kind);
    public void CountBounty(int kind, long week) { if (BountiesOf(kind, week) is var n && n < CloudriseReborn.Loot.MostBounties(kind)) _claims[(0, BountyWeek - kind, n)] = week; }
    public long SealExperience { get => _claims.GetValueOrDefault((0, SealPlace, 0)); set => Claim(0, SealPlace, 0, Math.Min(value, WorldBosses.MostExperience)); }
    // The lantern: how often a spirit gave its full and its small reward in a week, the spirits of the half week (until the activities counted them), the experience and whether it was given without the quest.
    const int SpiritCore = -30, SpiritAgain = -31, SpiritsLed = -32, LanternPlace = -33, LanternGiven = -34;
    const long PerPeriod = 1000; // the period and the count in one number
    int Counted((int, int, int) key, long period) => _claims.GetValueOrDefault(key) is var v && v / PerPeriod == period ? (int)(v % PerPeriod) : 0;
    int CountOne((int, int, int) key, long period) { int n = Math.Min(Counted(key, period) + 1, (int)PerPeriod - 1); _claims[key] = period * PerPeriod + n; return n; }
    public int SpiritsOf(int map, int tid, bool full, long week) => Counted((map, full ? SpiritCore : SpiritAgain, tid), week);
    public int CountSpirit(int map, int tid, bool full, long week) => CountOne((map, full ? SpiritCore : SpiritAgain, tid), week);
    public int LedAway(long half) => Counted((0, SpiritsLed, 0), half);
    /// <summary>A lesson of the class, or below 0 a group of them: 1 finished, 2 with its reward taken.</summary>
    const int LessonPlace = -50;
    public int LessonOf(int id) => (int)_claims.GetValueOrDefault((0, LessonPlace, id));
    public void SetLesson(int id, int state) => Claim(0, LessonPlace, id, state);
    /// <summary>The daily and weekly activities by the number of the client: the period, the choice and what is done in one number.</summary>
    const int ActivityPlace = -40;
    public const int EventPlace = -110; // the events of the open world, by the day of the last reward
    public Activities.State ActivityOf(int scheme) => _claims.GetValueOrDefault((0, ActivityPlace, scheme)) is var v ? new(v / PerPeriod, (int)(v % PerPeriod) / 16, (int)(v % PerPeriod) % 16) : default;
    public void SetActivity(int scheme, Activities.State s) => _claims[(0, ActivityPlace, scheme)] = s.Period * PerPeriod + s.Choice * 16 + s.Bits;
    // Treasure maps: one claim each with everything about it, the last number given out, the resets of the day and the experience of the compass.
    const int MapPlace = -70, MapNumber = -71, MapReset = -72, CompassPlace = -73;
    /// <summary>The places of new maps the client has not heard of yet.</summary>
    public readonly List<int> NewMaps = [];
    public Treasures.Map[] Maps() => [.. _claims.Where(x => x.Key.Mode == MapPlace).Select(x => Treasures.Map.From(x.Key.Source, x.Key.Map, x.Value)).OrderBy(m => m.Uid)];
    public void PutMap(Treasures.Map m) => _claims[(m.Scene, MapPlace, m.Uid)] = m.Pack();
    public void DropMap(Treasures.Map m) => _claims.TryRemove((m.Scene, MapPlace, m.Uid), out _);
    public Treasures.Map AddMap(int scene, int number)
    {
        int uid = (int)_claims.GetValueOrDefault((0, MapNumber, 0)) % Treasures.LastNumber + 1;
        Claim(0, MapNumber, 0, uid);
        var m = new Treasures.Map(uid, scene, number, Random.Shared.Next(Math.Max(1, Treasures.PlacesOn(scene).Length)), Bonus: Treasures.RollBonus(Random.Shared));
        PutMap(m);
        NewMaps.Add(scene);
        return m;
    }
    // The gleaming spots in the water: which one was emptied in which week.
    const int GleamPlace = -100;
    public bool HasEmptied(int map, int spot, long week) => Claimed(map, GleamPlace, spot, week);
    public void Empties(int map, int spot, long week) => Claim(map, GleamPlace, spot, week);
    // The fish book: how much was ever caught, the heaviest one of each fish (a rod has 1, it only was had) and the heaviest of the week, the week and the weight in one number.
    const int CaughtTotal = -101, CaughtBest = -102;
    public const int CaughtWeek = -103;
    public long FishCaught => _claims.GetValueOrDefault((0, CaughtTotal, 0));
    public int HeaviestOf(int tid) => (int)_claims.GetValueOrDefault((0, CaughtBest, tid));
    public int HeaviestOf(int tid, long week) => _claims.GetValueOrDefault((0, CaughtWeek, tid)) is var v && v / PerPeriod == week ? (int)(v % PerPeriod) : 0;
    public bool InFishBook(int tid) => _claims.ContainsKey((0, CaughtBest, tid));
    public IEnumerable<int> FishBook() => _claims.Keys.Where(k => k is { Map: 0, Mode: CaughtBest }).Select(k => k.Source).Order();
    /// <summary>A rod the character has had. False if the book has it already.</summary>
    public bool BookRod(int tid) => !InFishBook(tid) && _claims.TryAdd((0, CaughtBest, tid), 1);
    /// <summary>One thing that came out of the water. Weight: 0 for what the book does not list as a fish.</summary>
    public void BookCatch(int tid, int weight, long week)
    {
        Claim(0, CaughtTotal, 0, FishCaught + 1);
        if (weight <= 0) return;
        Claim(0, CaughtBest, tid, Math.Max(HeaviestOf(tid), weight));
        Claim(0, CaughtWeek, tid, week * PerPeriod + Math.Max(HeaviestOf(tid, week), weight));
    }
    public int MapResets(long day) => Counted((0, MapReset, 0), day);
    public void CountMapReset(long day) => CountOne((0, MapReset, 0), day);
    public long CompassExperience { get => _claims.GetValueOrDefault((0, CompassPlace, 0)); set => Claim(0, CompassPlace, 0, Math.Min(value, Treasures.MostExperience)); }
    public long LanternExperience { get => _claims.GetValueOrDefault((0, LanternPlace, 0)); set => Claim(0, LanternPlace, 0, Math.Min(value, Spirits.MostExperience)); }
    public bool LanternGift { get => _claims.ContainsKey((0, LanternGiven, 0)); set { if (value) _claims[(0, LanternGiven, 0)] = 1; else _claims.TryRemove((0, LanternGiven, 0), out _); } }
    // The calendar: the day of the last sign-in, when the round began, how many days it has, the blessing and since when, and the extra rewards that were taken.
    const int SignPlace = -60, SignExtra = -61;
    long OfSign(int which) => _claims.GetValueOrDefault((0, SignPlace, which));
    public long SignedOn => OfSign(0);
    public long SignRound => OfSign(1);
    public int SignCount => (int)OfSign(2);
    public int Blessing => (int)OfSign(3);
    public long BlessedAt => OfSign(4);
    public void BeginSignRound(long at)
    {
        _claims[(0, SignPlace, 1)] = at;
        _claims.TryRemove((0, SignPlace, 2), out _);
    }
    public void Sign(long day) { _claims[(0, SignPlace, 0)] = day; _claims[(0, SignPlace, 2)] = SignCount + 1; }
    public void Bless(int buff, long at) { _claims[(0, SignPlace, 3)] = buff; _claims[(0, SignPlace, 4)] = at; }
    public bool HasSignExtra(int day) => SignRound > 0 && _claims.GetValueOrDefault((0, SignExtra, day)) == SignRound;
    public void TakeSignExtra(int day) => _claims[(0, SignExtra, day)] = SignRound;
    // The titles: until when each lasts, in milliseconds, and which one is worn at each place.
    // Book of Aeons. Keep the gift and its cost in one inventory save.
    public const int Favour = -90, GiftDay = -91, GiftCount = -92, ReturnedGift = -93, Portrait = -94;
    public (int Place, int Slot, int Tid)? GiftStack(long uid) =>
        _items.FirstOrDefault(x => x.Value.Uid == uid) is { Value: { } i } stack && !Held.Contains(uid) && i.Count > 0
            && stack.Key.Place == PlaceOf(Items.Of(i.Tid)!) ? (stack.Key.Place, stack.Key.Slot, i.Tid) : null;

    public long MasterValue(int kind, int npc) => _claims.GetValueOrDefault((0, kind, npc));

    const int TitlePlace = -80, TitleWorn = -81;
    internal const int PortraitChoice = -82;
    public long? ChosenPortrait => _claims.TryGetValue((0, PortraitChoice, 0), out long saved) ? saved - 1 : null;
    public void ChoosePortrait(long packed) => Claim(0, PortraitChoice, 0, packed + 1);
    public const long ForGood = 1;
    public IEnumerable<(int Title, long Ends)> Titles() => _claims.Where(c => c.Key is { Map: 0, Mode: TitlePlace }).Select(c => (c.Key.Source, c.Value));
    /// <summary>Until when the character has this title, 0 if it has none.</summary>
    public long TitleEnds(int title) => _claims.GetValueOrDefault((0, TitlePlace, title));
    public void AddTitle(int title, long ends) => _claims[(0, TitlePlace, title)] = ends;
    public void LoseTitle(int title)
    {
        _claims.TryRemove((0, TitlePlace, title), out _);
        foreach (var worn in _claims.Where(c => c.Key is { Map: 0, Mode: TitleWorn } && c.Value == title)) _claims.TryRemove(worn);
    }
    public int TitleAt(int place) => (int)_claims.GetValueOrDefault((0, TitleWorn, place));
    public void WearTitle(int place, int title) { if (title != 0) _claims[(0, TitleWorn, place)] = title; else _claims.TryRemove((0, TitleWorn, place), out _); }
    public void Miss(int tier, long count) { if (count > 0) _claims[(0, tier, 0)] = count; else _claims.TryRemove((0, tier, 0), out _); }
    /// <summary>How many claims are at least as new as the given period.</summary>
    public int ClaimsSince(long period, Func<int, int, int, bool> which) => _claims.Count(c => c.Value >= period && which(c.Key.Map, c.Key.Mode, c.Key.Source));
    /// <summary>Whether one waits for room in the bag.</summary>
    public bool Awaits(int tid) => _waiting.Any(w => w.Tid == tid);
    public bool Owns(int tid) => _items.Values.Any(i => i.Tid == tid);
    public bool Claimed(int map, int mode, int source, long period) =>
        period > 0 && _claims.GetValueOrDefault((map, mode, source)) >= period;
    public void Claim(int map, int mode, int source, long period)
    {
        if (period > 0) _claims[(map, mode, source)] = period;
    }

    readonly int _vocation;
    public int Vocation => _vocation;
    readonly List<object?[]> _news = [];
    public long Money { get; private set; }
    public int Level { get; private set; } = Levels.First;
    public long Exp { get; private set; } // since the last level
    bool _oldSave; // from before there were levels
    public bool MoneyChanged, WornChanged, SetsChanged, ExpChanged, LevelChanged;
    /// <summary>The place of the set of equipment that is worn.</summary>
    public int Worn { get; private set; } = FirstSet;
    readonly (string Name, string Short)[] _sets = [.. Enumerable.Range(1, Sets).Select(n => ($"Set {n}", n.ToString()))];
    static bool IsSet(int place) => place is >= FirstSet and < FirstSet + Sets;

    Bag(int vocation) => _vocation = vocation;

    /// <summary>Items that are offered in a trade. They stay where they are. Replaced as a whole, never changed: the trade may do that from another thread.</summary>
    public HashSet<long> Held = [];
    bool IsHeld(int place, int slot) => _items.TryGetValue((place, slot), out var i) && Held.Contains(i.Uid);

    static long _lastUid = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() * 1000; // unique over restarts
    static long NextUid() => Interlocked.Increment(ref _lastUid);

    /// <summary>The bag as the database keeps it, and what it has no column for (<see cref="Rest"/>).</summary>
    public static Bag From(LuaTable? t, int vocation, LuaTable? rest = null)
    {
        var bag = new Bag(vocation) { _oldSave = true };
        if (t is null)
        {
            foreach (var (slot, tid) in Combat.StartEquips(vocation)) bag._items[(FirstSet, slot)] = new Item(NextUid(), (int)tid, 1, true).Drawn();
            return bag;
        }
        static long N(object? v) => v is long n ? n : 0;
        foreach (var claim in (t["claims"] as LuaTable)?.Array ?? [])
            if (claim is LuaTable { Array: [long map, long mode, long source, long period] })
                bag.Claim((int)map, (int)mode, (int)source, period);
        bag.Money = N(t["money"]);
        bag.Level = (int)Math.Clamp(N(t["level"]), Levels.First, Levels.Last);
        bag.Exp = N(t["exp"]);
        bag._oldSave = t["level"] is null;
        if (N(t["set"]) is var set && IsSet((int)set)) bag.Worn = (int)set;
        foreach (var (i, x) in ((t["sets"] as LuaTable)?.Array ?? []).Take(Sets).Index())
            if (x is LuaTable { Array: [string name, string brief] }) bag._sets[i] = (name, brief);
        var uids = new HashSet<long>();
        foreach (var x in (t["items"] as LuaTable)?.Array ?? [])
            if (x is LuaTable { Array: [var place, var slot, var uid, var tid, var count, var bound, .. var values] } && Items.Of((int)N(tid)) is not null)
            {
                var i = bag._items[((int)N(place), (int)N(slot))] = new(N(uid) is > 0 and var own && uids.Add(own) ? own : NextUid(), (int)N(tid), (int)N(count), N(bound) != 0);
                static Equips.Value[] Values(object? v) => [.. ((v as LuaTable)?.Array ?? []).Select(Equips.Value.From).OfType<Equips.Value>()];
                if (values is [var basic, var random, .. var more])
                {
                    (i.Basic, i.Random) = (Values(basic), Values(random));
                    if (more is [var up, ..] && Items.IsEquip(i.Tid)) i.Up = Upgrade.From(up);
                    if (basic is null && random is null) i.Drawn();
                }
                else i.Drawn(); // from before equipment had values
            }
        foreach (var x in (t["waiting"] as LuaTable)?.Array ?? [])
            if (x is LuaTable { Array: [var tid, var count, ..] } w) bag._waiting.Enqueue(((int)N(tid), (int)N(count), w.Array.ElementAtOrDefault(2) is 1L)); // older saves do not say whether it is bound
        if (rest is not null) bag.TakeRest(rest);
        return bag;
    }

    public LuaTable Save() => new LuaTable().Set("money", Money).Set("level", (long)Level).Set("exp", Exp).Set("set", (long)Worn).Set("sets", new LuaTable([.. _sets.Select(s => (object?)new LuaTable(s.Name, s.Short))]))
        .Set("claims", new LuaTable([.. _claims.Select(x => (object?)new LuaTable((long)x.Key.Map, (long)x.Key.Mode, (long)x.Key.Source, x.Value))]))
        .Set("items", new LuaTable([.. _items.Select(i => (object?)Saved(i.Key.Place, i.Key.Slot, i.Value))]))
        .Set("waiting", new LuaTable([.. _waiting.Select(w => (object?)new LuaTable((long)w.Tid, (long)w.Count, w.Bound ? 1L : 0L))]));

    static LuaTable Saved(int place, int slot, Item i)
    {
        var t = new LuaTable((long)place, (long)slot, i.Uid, (long)i.Tid, (long)i.Count, i.Bound ? 1L : 0L, Saved(i.Basic), Saved(i.Random));
        if (i.Up != Upgrade.None) t.Array.Add(i.Up.Save());
        return t;
    }

    static LuaTable Saved(Equips.Value[] values) => new([.. values.Select(v => (object?)v.Save())]);

    /// <summary>The attributes the worn equipment gives. What is completely worn out gives nothing.</summary>
    public Stats Stats() => new(_vocation, Level, _items.Where(i => i.Key.Place == Worn && !i.Value.Up.Broken).Select(i => (i.Key.Slot, i.Value.Tid, Worth(i.Value).Concat(OfGems(i.Value)))),
        Stars.Concat(Meal).Concat(OfSuites()).GroupBy(p => p.Key).ToDictionary(g => g.Key, g => g.Sum(p => p.Value)), Vigour, Way, Most);
    /// <summary>What the worn pieces give because they belong together, see <see cref="Suites"/>. What is completely worn out does not count.</summary>
    public Dictionary<string, double> OfSuites() => Suites.Gains(_items.Where(i => i.Key.Place == Worn && !i.Value.Up.Broken).Select(i => i.Value.Tid), Most);
    /// <summary>The passives that come with it.</summary>
    public int[] SuitePassives() => Suites.PassivesOf(OfSuites(), Level);
    /// <summary>The highest level of equipment that counts where the character is, 0 for no limit.</summary>
    public int Most { get; set; }
    /// <summary>The way of fighting of the character, 0 or 1. Some values of the equipment go by it.</summary>
    public int Way { get; set; }
    /// <summary>How much health buffs leave or add, 1 is normal.</summary>
    public double Vigour { get; set; } = 1;
    /// <summary>What the dish eaten last gives, as long as its buff lasts.</summary>
    public IReadOnlyDictionary<string, double> Meal { get; set; } = new Dictionary<string, double>();

    IEnumerable<Equips.Value> OfGems(Item i) => i.Up.Gems == "" ? [] : Gems.Parse(i.Up.Gems).Where((gem, socket) => Gems.Fits(gem, i.Tid, socket)).SelectMany(gem => Gems.ValuesOf(gem, i.Tid, _vocation, Level));
    /// <summary>What the stars of the character add to its values, by the name of the property. Nothing of the bag itself, but it counts at the same place.</summary>
    public IReadOnlyDictionary<string, double> Stars { get; set; } = new Dictionary<string, double>();

    static IEnumerable<Equips.Value> Worth(Item i)
    {
        var all = i.Basic.Concat(i.Random).Select(v => v with { Amount = v.Amount * (1 + Forge.BonusOf(v.Prop, i.Up.Strength)) });
        return Forge.EnchantOf(i.Up.Enchant) is { } e ? all.Append(new(e.Prop, e.Amount, 1, "", "", "", 0, 0)) : all;
    }

    // How much each place counts for the level of the whole equipment, from the client's share/item_logic/equipment_evaluate. Together 16.4.
    static readonly Dictionary<int, double> Shares = new() { [1] = 1.25, [2] = 1.4, [3] = 1.1, [4] = 1.1, [5] = 1.4, [6] = 1.25, [7] = 1, [8] = 0.8, [9] = 0.8, [11] = 2.1, [17] = 0.9, [18] = 0.8, [19] = 0.8, [20] = 0.8, [21] = 0.9 };

    /// <summary>The average item level of what is worn, for fights against enemies and against players. Equipment for the other one counts 70 percent, as in the client.</summary>
    public (int Pve, int Pvp) GearLevels()
    {
        double pve = 0, pvp = 0;
        foreach (var ((place, slot), i) in _items)
        {
            if (place != Worn || !Shares.TryGetValue(slot, out double share) || Equips.Of(i.Tid) is not { } kind) continue;
            pve += kind.Level * share * (kind.Pvp ? 0.7 : 1);
            pvp += kind.Level * share * (kind.Pvp ? 1 : 0.7);
        }
        double all = Shares.Values.Sum();
        return ((int)(pve / all), (int)(pvp / all));
    }

    /// <summary>For prop_sys_equips, which shows the equipment to everybody: {[slot]=item template}.</summary>
    public LuaTable Shown()
    {
        var t = new LuaTable();
        foreach (var ((place, slot), i) in _items) if (place == Worn) t.Set(slot, i.Tid);
        return t;
    }

    /// <summary>The same with everything about each piece, for whoever looks at the player: {[slot]=item}.</summary>
    public LuaTable Gear()
    {
        var t = new LuaTable();
        foreach (var ((place, slot), i) in _items) if (place == Worn) t.Set(slot, Record(i));
        return t;
    }

    /// <summary>A thing of the player by its own number, wherever it lies.</summary>
    public LuaTable? RecordOf(long uid) => _items.Values.FirstOrDefault(i => i.Uid == uid) is { } i ? Record(i) : null;

    /// <summary>For prop_sys_container_lock_mask: one bit for each set that can be used.</summary>
    public const int OpenSets = ((1 << Sets) - 1) << FirstSet;

    static LuaTable Record(Item i)
    {
        var t = new LuaTable().Set("ver", 1).Set("uid", i.Uid).Set("tid", i.Tid).Set("count", i.Count).Set("level", Equips.Of(i.Tid)?.Level ?? 1).Set("bind", i.Bound ? 2 : 1);
        if (i.Locked) t.Set("mplock", true);
        if (Equips.Of(i.Tid) is not { } kind) return t;
        return t.Set("equip_prop", EquipRecord(i));
    }

    static LuaTable EquipRecord(Item i)
    {
        // The client adds the third number of a value to it: what strengthening gives
        LuaTable Values(Equips.Value[] all) => new([.. all.Select(v => (object?)v.ToLua(v.Amount * Forge.BonusOf(v.Prop, i.Up.Strength)))]);
        var t = new LuaTable().Set("strengthen_level", i.Up.Strength).Set("basic_prop", Values(i.Basic)).Set("hyper_prop", Values(i.Random));
        // Jewelry and the like never wears. With a number here the client divides it by a maximum it does not have, and the hints of everything worn stay empty.
        if (Forge.Wears(i.Tid)) t.Set("durability", Forge.Whole - i.Up.Wear);
        if (Forge.EnchantOf(i.Up.Enchant) is { } e)
            t.Set("enchant_prop", new LuaTable(new LuaTable(e.Prop, e.Amount)).Set("enchant_id", e.Id).Set("enchant_level", e.Level).Set("material_id", i.Up.Enchant));
        if (Gems.SocketsOf(i.Tid) is { Length: > 0 } sockets)
        {
            var gems = Gems.Parse(i.Up.Gems);
            t.Set("socket_prop", new LuaTable([.. sockets.Select((mask, n) => (object?)(Gems.Of(gems.ElementAtOrDefault(n)) is { } g
                ? new LuaTable().Set("sock_mask", mask).Set("gem_id", g.Id).Set("gem_lv", g.Level).Set("item_id", gems[n]) : new LuaTable().Set("sock_mask", mask)))]));
        }
        return t;
    }

    /// <summary>The lock in the bag. The client neither sells nor mails, trades, strengthens or throws away what has one.</summary>
    public void Lock(int place, int slot, bool on)
    {
        if (_items.GetValueOrDefault((place, slot)) is not { } i || i.Locked == on) return;
        i.Locked = on;
        _news.Add([Forge.Update, i.Uid, new LuaTable(new LuaTable("mplock", on))]);
    }

    /// <summary>Tells the client that a piece of equipment is not as it was.</summary>
    void Changed(int place, Item i)
    {
        _news.Add([Forge.Update, i.Uid, new LuaTable(new LuaTable("equip_prop", EquipRecord(i)), new LuaTable("bind", i.Bound ? 2 : 1))]);
        if (place == Worn) WornChanged = true;
    }

    /// <summary>A piece of equipment that can be worked on: in the bag or in one of the sets, and not offered in a trade.</summary>
    Item? Workpiece(int place, int slot) => (place == Pack || IsSet(place)) && !IsHeld(place, slot) && _items.GetValueOrDefault((place, slot)) is { } i && Equips.Of(i.Tid) is not null ? i : null;

    /// <summary>One level more, for money and material. True if it worked, false if both are used up for nothing, null if it is not possible and nothing has changed.</summary>
    public bool? Strengthen(int place, int slot)
    {
        if (Workpiece(place, slot) is not { } i || Forge.NextOf(i.Tid, i.Up.Strength) is not { } price || Money < price.Money || !Remove(price.Material, price.Count)) { Unlock(place, slot); return null; }
        Pay(-price.Money);
        bool done = Random.Shared.NextDouble() * 100 < Config.Now.Gear.StrengthenChance;
        if (done)
        {
            i.Up = i.Up with { Strength = i.Up.Strength + 1 };
            i.Bound |= Config.Now.Gear.BindOnUpgrade;
            Changed(place, i);
        }
        Deliver();
        return done;
    }

    /// <summary>Uses up a charm for a piece of equipment. An earlier one is replaced, the client asks before.</summary>
    public bool Enchant(int place, int slot, int charmPlace, int charmSlot)
    {
        if (Workpiece(place, slot) is not { } i || charmPlace != Pack || IsHeld(charmPlace, charmSlot) || _items.GetValueOrDefault((charmPlace, charmSlot)) is not { } charm
            || i.Basic.Length == 0 || !Forge.Fits(charm.Tid, i.Tid, _vocation, Level)) { Unlock(place, slot); Unlock(charmPlace, charmSlot); return false; }
        Take(charmPlace, charmSlot, charm, 1);
        i.Up = i.Up with { Enchant = charm.Tid };
        i.Bound |= Config.Now.Gear.BindOnUpgrade;
        Changed(place, i);
        Deliver();
        return true;
    }

    /// <summary>
    /// Puts gems from the bag into sockets (from 0), all of them or none. What was in a socket before is gone, the client asks before.
    /// </summary>
    public bool Insert(int place, int slot, IReadOnlyDictionary<int, (int Place, int Slot)> gems)
    {
        Item? GemAt((int Place, int Slot) at) => at.Place == Pack && !IsHeld(at.Place, at.Slot) ? _items.GetValueOrDefault(at) : null;
        if (Workpiece(place, slot) is not { } i || gems.Count == 0 || !gems.All(g => GemAt(g.Value) is { } gem && Gems.Fits(gem.Tid, i.Tid, g.Key))
            || gems.GroupBy(g => g.Value).Any(g => GemAt(g.Key)!.Count < g.Count()))
        {
            Unlock(place, slot);
            foreach (var at in gems.Values.Distinct()) Unlock(at.Place, at.Slot);
            return false;
        }
        var all = Gems.Parse(i.Up.Gems);
        Array.Resize(ref all, Gems.SocketsOf(i.Tid).Length);
        foreach (var (socket, at) in gems)
        {
            var gem = GemAt(at)!;
            all[socket] = gem.Tid;
            Take(at.Place, at.Slot, gem, 1);
        }
        i.Up = i.Up with { Gems = Gems.Text(all) };
        i.Bound |= Config.Now.Gear.BindOnUpgrade;
        Changed(place, i);
        Deliver();
        return true;
    }

    /// <summary>Repairs one piece, or without a place everything in all sets, as the client shows the price. All or nothing.</summary>
    public bool Repair(double coefficient, (int Place, int Slot)? one, double part = 1)
    {
        var all = one is { } at ? Workpiece(at.Place, at.Slot) is { } i ? [(at.Place, at.Slot, Item: i)] : []
            : _items.Where(x => IsSet(x.Key.Place)).Select(x => (x.Key.Place, x.Key.Slot, Item: x.Value)).ToArray();
        all = [.. all.Where(x => x.Item.Up.Wear > 0)];
        long price = (long)Math.Ceiling(all.Sum(x => Forge.RepairPrice(x.Item.Tid, x.Item.Up.Wear, coefficient)) * part);
        if (all.Length == 0 || coefficient <= 0 || Money < price) return false;
        Pay(-price);
        foreach (var x in all) SetWear(x.Place, x.Slot, x.Item, 0);
        return true;
    }

    /// <summary>Everything worn loses this part of its durability, in percent.</summary>
    public void WearOut(double percent)
    {
        foreach (var ((place, slot), i) in _items)
            if (place == Worn && Forge.Wears(i.Tid) && !i.Up.Broken) SetWear(place, slot, i, (int)Math.Clamp(i.Up.Wear + Forge.Whole * percent / 100, 0, Forge.Whole));
    }

    void SetWear(int place, int slot, Item i, int wear)
    {
        bool was = i.Up.Broken;
        i.Up = i.Up with { Wear = wear };
        if (place != Worn) { Changed(place, i); return; }
        _news.Add([Forge.Durability, slot, Forge.Whole - wear]); // the client only knows this one for what is worn
        if (i.Up.Broken != was) WornChanged = true;
    }

    /// <summary>
    /// For testing: silver and material for every level the worn weapon still can get, and the best charm for it. If it cannot be strengthened, a better weapon comes along.
    /// Returns what the administrator reads, null if there is no such weapon.
    /// </summary>
    public string? GiveKit()
    {
        const int Hand = 11;
        var worn = _items.GetValueOrDefault((Worn, Hand));
        int tid = worn?.Tid ?? 0, strength = worn?.Up.Strength ?? 0;
        bool other = Forge.MostOf(tid) == 0;
        if (other)
        {
            strength = 0;
            tid = Equips.All.Where(k => k >> 24 == 5 && !Equips.Of(k)!.Pvp && Items.For(k, _vocation) && Items.Of(k) is { } t && (t.Slots & 1 << Hand) != 0 && t.Level <= Level && Forge.NextOf(k, 0) is not null && Equips.Draw(k).Basic.Length > 0)
                .OrderByDescending(k => Items.Of(k)!.Level).ThenBy(k => k).FirstOrDefault();
            if (tid == 0) return null;
            Give(tid, 1);
        }
        var needs = new Dictionary<int, int>();
        long money = 0;
        for (; Forge.NextOf(tid, strength) is { } price; strength++) { money += price.Money; needs[price.Material] = needs.GetValueOrDefault(price.Material) + price.Count; }
        // And for everything else it wears a few steps, so the smith can be tried with any of it.
        const int Steps = 3;
        foreach (var ((place, slot), i) in _items.ToArray())
            if (place == Worn && slot != Hand)
                for (int s = i.Up.Strength; s < i.Up.Strength + Steps && Forge.NextOf(i.Tid, s) is { } price; s++) { money += price.Money; needs[price.Material] = needs.GetValueOrDefault(price.Material) + price.Count; }
        Pay(money);
        foreach (var (material, count) in needs) Give(material, count);
        int charm = Forge.Charms.Where(e => Forge.Fits(e.Key, tid, _vocation, Level)).OrderByDescending(e => e.Value.Level).ThenBy(e => e.Key).FirstOrDefault().Key;
        if (charm != 0) Give(charm, 1);
        return $"{(other ? "New weapon" : "For the weapon")} {tid}: {needs.Values.Sum()} material, {money} silver{(charm == 0 ? ", there is no enchantment for it" : $", enchantment {charm}")}";
    }

    /// <summary>The level of the worn equipment on average, empty places count as nothing.</summary>
    public int GearLevel => (int)Math.Round(_items.Where(i => i.Key.Place == Worn).Sum(i => Equips.Of(i.Value.Tid)?.Level ?? 0) / (double)Outfits.Places);

    /// <summary>
    /// For testing: a complete outfit, put on at once. What was worn goes into the bag. Each piece comes into the bag first, as the client is used to.
    /// Returns how many are missing because the bag was full.
    /// </summary>
    public int PutOn(IReadOnlyDictionary<int, int> outfit, bool strong)
    {
        int missing = 0;
        foreach (var (slot, tid) in outfit)
        {
            int most = strong ? Forge.MostOf(tid) : 0;
            if (_items.GetValueOrDefault((Worn, slot)) is not { } worn || worn.Tid != tid)
            {
                if (Free(Pack) is not (> 0 and var free) || IsHeld(Worn, slot)) { missing++; continue; }
                Created(Pack, free, _items[(Pack, free)] = new Item(NextUid(), tid, 1, true) { Up = Upgrade.None with { Strength = most } }.Drawn());
                if (!Move(Pack, free, Worn, slot)) missing++;
            }
            else if (worn.Up.Strength < most)
            {
                worn.Up = worn.Up with { Strength = most };
                Changed(Worn, worn);
            }
        }
        return missing;
    }

    /// <summary>
    /// For testing: the best gems for the worn pieces with sockets. If there is none, the best piece with the most sockets comes along.
    /// Returns what the administrator reads, null if there is nothing for this level.
    /// </summary>
    public string? GiveGems()
    {
        int[] Best(int tid) => [.. Enumerable.Range(0, Gems.SocketsOf(tid).Length).Select(n => Gems.All.Where(g => Gems.Fits(g, tid, n) && Gems.ValuesOf(g, tid, _vocation, Level).Any(v => Equips.Stats(v.Prop)))
            .OrderByDescending(g => Gems.Of(g)!.Value.Level).ThenBy(g => g).FirstOrDefault()).Where(g => g != 0)];
        int[] pieces = [.. _items.Where(i => i.Key.Place == Worn && Best(i.Value.Tid).Length > 0).Select(i => i.Value.Tid)];
        bool other = pieces.Length == 0;
        if (other)
        {
            pieces = [.. Gems.Pieces.Where(p => !Equips.Of(p)!.Pvp && Items.For(p, _vocation) && Items.Of(p)!.Level <= Level).OrderByDescending(p => Gems.SocketsOf(p).Length).ThenByDescending(p => Equips.Of(p)!.Level).ThenBy(p => p)
                .Where(p => Best(p).Length > 0).Take(1)];
            if (pieces.Length == 0) return null;
            Give(pieces[0], 1);
        }
        int[] gems = [.. pieces.SelectMany(Best)];
        foreach (int gem in gems) Give(gem, 1);
        return $"{(other ? "New piece with sockets" : "For what is worn")} {string.Join(", ", pieces)}: gems {string.Join(", ", gems)}";
    }

    /// <summary>For testing: the strength, wear, charm and gems of an item.</summary>
    public Upgrade? UpgradeAt(int place, int slot) => _items.GetValueOrDefault((place, slot))?.Up;

    LuaTable Records(int place)
    {
        var t = new LuaTable();
        foreach (var ((p, slot), i) in _items) if (p == place) t.Set(slot, Record(i));
        return t;
    }

    int Added(int place) => _items.Where(i => i.Key.Place == place).Sum(i => Items.Of(i.Value.Tid)!.Capacity);
    int SizeOf(int place) => place switch
    {
        Pack => PackSize + Added(Extensions),
        Bank => BankSize + Added(BankExtensions),
        Extensions => ExtensionSlots,
        BankExtensions => BankExtensionSlots,
        6 or 7 or 8 => SpecialSlots,
        _ when IsSet(place) => WornSlots,
        _ => 0,
    };

    /// <summary>Everything, after the player has entered a map: the client starts with an empty list each time.</summary>
    public object?[][] All()
    {
        var t = new LuaTable().Set("size", SizeOf(Pack)).Set("bonus_size", 0).Set("real_bonus_size", 0).Set("cur_loc", Worn)
            .Set("pack", Records(Pack)).Set("packupgrade", Records(Extensions)).Set("packbonus", new LuaTable()).Set("questbag", Records(6))
            .Set("currencybag", Records(7)).Set("scenespecified", Records(8)).Set("equipscene", new LuaTable()).Set("virequip", new LuaTable());
        for (int place = FirstSet; place <= 18; place++) t.Set(place, Records(place));
        return [[ItemInit, t], [BankInit, new LuaTable().Set("bank_size", SizeOf(Bank)).Set("bank", Records(Bank)).Set("bankupgrade", Records(BankExtensions))]];
    }

    /// <summary>The messages about what has changed since the last call.</summary>
    public object?[][] News() { object?[][] all = [.. _news]; _news.Clear(); return all; }

    void Tell(int place, int slot, LuaTable what) => _news.Add([ItemChange, new LuaTable(what.Set("loc", place).Set("slot", slot))]);
    void Created(int place, int slot, Item i) => Tell(place, slot, new LuaTable().Set("ins", 0).Set("crt", Record(i)));
    /// <summary>The client locks an item while it waits for an answer. An unknown instruction only unlocks it.</summary>
    /// <summary>The client waits for an answer before the item can be used again.</summary>
    public void Refuse(int place, int slot) => Unlock(place, slot);
    void Unlock(int place, int slot) { if (SizeOf(place) >= slot && slot > 0) Tell(place, slot, new LuaTable().Set("ins", 9)); }

    public void Pay(long amount)
    {
        if (amount == 0) return;
        Money = Math.Max(0, Money + amount);
        MoneyChanged = true;
    }

    public void Gain(long exp)
    {
        if (exp <= 0 || Level >= Levels.Last) return;
        Exp += exp;
        ExpChanged = true;
        while (Level < Levels.Last && Exp >= Levels.Need(Level)) { Exp -= Levels.Need(Level); SetLevel(Level + 1); }
        if (Level == Levels.Last) Exp = 0;
    }

    /// <summary>Characters from before there were levels get the experience of the quests they have done, once.</summary>
    public void CatchUp(IEnumerable<int> questLevels)
    {
        if (!_oldSave) return;
        _oldSave = false;
        foreach (int level in questLevels.Order()) Gain(Levels.OfQuest(level, Level));
    }

    /// <summary>Directly only for testing.</summary>
    public void SetLevel(int level)
    {
        Level = Math.Clamp(level, Levels.First, Levels.Last);
        ExpChanged = LevelChanged = WornChanged = true; // health and attack depend on it
    }

    /// <summary>New items. What finds no room waits and comes when there is some.</summary>
    public void Give(int tid, int count) => Await(tid, count, false);

    /// <summary>The same. What is bound cannot be passed on.</summary>
    public void Await(int tid, int count, bool bound)
    {
        if (count <= 0 || Items.Of(tid) is null) return;
        _waiting.Enqueue((tid, count, bound));
        Deliver();
    }

    static int PlaceOf(Items.Template t) => Enumerable.Range(Pack, 7).FirstOrDefault(p => p is Pack or 6 or 7 or 8 && (t.Storage & 1 << p) != 0, Pack);

    void Deliver()
    {
        for (int n = _waiting.Count; n > 0; n--)
        {
            var (tid, count, bound) = _waiting.Dequeue();
            if (Items.Of(tid) is not { } t) continue;
            int place = PlaceOf(t), stack = Math.Max(1, t.Stack);
            foreach (var ((p, slot), i) in _items)
                if (count > 0 && p == place && i.Tid == tid && i.Bound == bound && i.Count < stack && !Held.Contains(i.Uid))
                {
                    int add = Math.Min(count, stack - i.Count);
                    i.Count += add;
                    count -= add;
                    Tell(p, slot, new LuaTable().Set("ins", 1).Set("add", add));
                }
            while (count > 0 && Free(place) is var slot and > 0)
            {
                var i = _items[(place, slot)] = new Item(NextUid(), tid, Math.Min(count, stack), bound).Drawn();
                count -= i.Count;
                Created(place, slot, i);
            }
            if (count > 0) _waiting.Enqueue((tid, count, bound));
        }
    }

    int Free(int place) { for (int s = 1; s <= SizeOf(place); s++) if (!_items.ContainsKey((place, s))) return s; return 0; }

    bool Fits(Item? i, int place, int slot) => i is null || Items.Of(i.Tid) is { } t && slot >= 1 && slot <= SizeOf(place)
        && (IsSet(place) ? (t.Slots & 1 << slot) != 0 && (t.Vocations == 0 || (t.Vocations & 1 << _vocation) != 0) && t.Level <= Level : (t.Storage & 1 << place) != 0);

    /// <summary>Whether the player stands at a warehouse. Only there the bank can be used.</summary>
    public bool AtBank;
    bool Closed(int place) => place is Bank or BankExtensions && !AtBank;

    /// <summary>Moves an item, swaps it with the one that is there or puts both on one stack. Also puts equipment on and off.</summary>
    public bool Move(int from, int slot, int to, int toSlot)
    {
        if (Closed(from) || Closed(to) || IsHeld(from, slot) || IsHeld(to, toSlot)) { Unlock(from, slot); return false; }
        if (toSlot < 1) toSlot = Free(to); // the client leaves the choice to us
        var a = _items.GetValueOrDefault((from, slot));
        var b = _items.GetValueOrDefault((to, toSlot));
        if (IsHeld(to, toSlot)) { Unlock(from, slot); return false; } // the chosen slot may be one we picked ourselves
        int before = SizeOf(Pack), bankBefore = SizeOf(Bank);
        if (a is null || (from, slot) == (to, toSlot) || !Fits(a, to, toSlot) || !Fits(b, from, slot)) { Unlock(from, slot); Unlock(to, toSlot); return false; }
        if (b is not null && a.Tid == b.Tid && a.Bound == b.Bound && Items.Of(a.Tid)!.Stack is var stack && b.Count < stack)
        {
            int n = Math.Min(a.Count, stack - b.Count);
            a.Count -= n;
            b.Count += n;
            if (a.Count == 0) _items.Remove((from, slot));
            _news.Add([ItemMerge, from, slot, to, toSlot, n, b.Bound ? 2 : 1, null, null]);
        }
        else
        {
            _items.Remove((from, slot));
            _items[(to, toSlot)] = a;
            if (b is not null) _items[(from, slot)] = b;
            // Taking an extension off must not leave items in slots that are gone.
            int size = SizeOf(Pack), bank = SizeOf(Bank);
            if ((size < before || bank < bankBefore) && _items.Keys.Any(k => k.Place == Pack && k.Slot > size || k.Place == Bank && k.Slot > bank))
            {
                _items.Remove((to, toSlot));
                if (b is not null) _items[(to, toSlot)] = b;
                _items[(from, slot)] = a;
                Unlock(from, slot); Unlock(to, toSlot);
                return false;
            }
            _news.Add([ItemSwap, from, slot, to, toSlot]);
            if (from == Worn || to == Worn) WornChanged = true;
            if (size != before) _news.Add([PackResize, size]);
            if (bank != bankBefore) _news.Add([BankResize, bank]);
        }
        Deliver();
        return true;
    }

    /// <summary>Takes a piece of equipment off, to the given slot or the first free one.</summary>
    public bool TakeOff(int slot, int to, int? toSlot) => Move(Worn, slot, to, toSlot ?? Free(to));

    public bool Split(int place, int slot, int count, int? toSlot)
    {
        int free = toSlot ?? Free(place);
        if (Closed(place) || IsHeld(place, slot) || _items.GetValueOrDefault((place, slot)) is not { } i || count <= 0 || count >= i.Count || !Fits(i, place, free) || _items.ContainsKey((place, free))) { Unlock(place, slot); return false; }
        i.Count -= count;
        var part = _items[(place, free)] = new(NextUid(), i.Tid, count, i.Bound);
        _news.Add([ItemSplit, place, slot, place, free, count, part.Uid]);
        return true;
    }

    public bool Discard(int place, int slot)
    {
        if (place is not (Pack or Bank) || Closed(place) || IsHeld(place, slot) || _items.GetValueOrDefault((place, slot)) is not { Locked: false } i || !Items.Of(i.Tid)!.Discard) { Unlock(place, slot); return false; }
        Take(place, slot, i, i.Count);
        Deliver();
        return true;
    }

    /// <summary>Where an item is that may be taken apart: in the bag, or in the bank at a warehouse. Nothing worn, and nothing offered in a trade.</summary>
    public (int Place, int Slot, int Tid)? Spare(long uid) => _items.FirstOrDefault(i => i.Value.Uid == uid) is { Value: not null } x && x.Key.Place is Pack or Bank && !Closed(x.Key.Place) && !Held.Contains(uid)
        ? (x.Key.Place, x.Key.Slot, x.Value.Tid) : null;

    /// <summary>Takes a piece of equipment apart. What was put into it comes back, bound if the piece was. Null if there is no room for all of it, then nothing has changed.</summary>
    public IReadOnlyDictionary<int, int>? TakeApart(long uid)
    {
        if (Spare(uid) is not { } at || !Pets.ComesApart(at.Tid)) return null;
        var i = _items[(at.Place, at.Slot)];
        var back = Forge.Recovered(i.Tid, i.Up);
        _items.Remove((at.Place, at.Slot)); // its own slot counts as free
        bool fits = CanHold([.. back.Select(b => new Crafting.Need(b.Key, b.Value, i.Bound))]);
        _items[(at.Place, at.Slot)] = i;
        if (!fits) return null;
        Take(at.Place, at.Slot, i, i.Count);
        foreach (var (tid, count) in back) Give(tid, count, i.Bound);
        Deliver();
        return back;
    }

    void Take(int place, int slot, Item i, int count)
    {
        i.Count -= count;
        if (i.Count > 0) { Tell(place, slot, new LuaTable().Set("ins", 1).Set("add", -count)); return; }
        _items.Remove((place, slot));
        Tell(place, slot, new LuaTable().Set("ins", 2));
    }

    /// <summary>Uses an item: money, healing or a box with other items. Returns how much it heals, null if it does nothing yet.</summary>
    /// <param name="mastery">The way of fighting, for a box with equipment. -1: any.</param>
    public int? UseItem(int place, int slot, int mastery = -1)
    {
        if (place != Pack || IsHeld(place, slot) || _items.GetValueOrDefault((place, slot)) is not { } i || Items.UseOf(i.Tid) is not { } use || i.Count < use.Consume) { Unlock(place, slot); return null; }
        int Piece(Func<int, bool> fits) => use.Pool is { } pool ? Equips.FromPool(pool.Where(fits), _vocation, use.Gear) : Equips.Piece(use.Gear, _vocation, Level, true, fits);
        int piece = use.Gear > 0 ? CloudriseReborn.Loot.Choose(Piece, CloudriseReborn.Loot.Now.WantsNew ? Owns : null, mastery < 0 ? null : id => Equips.Suits(id, _vocation, mastery)) : 0;
        if (use.Gear > 0 && piece == 0) { Unlock(place, slot); return null; }
        if (use.Consume > 0) Take(place, slot, i, use.Consume); else Unlock(place, slot);
        Pay(use.Money);
        foreach (var g in use.Gives) Give(g[0], g[1]);
        if (piece != 0) Await(piece, 1, i.Bound);
        if (use.Any is { Length: > 0 } any) Await(any[Random.Shared.Next(any.Length)], 1, i.Bound);
        Deliver();
        return use.Heal;
    }

    /// <summary>How many of an item can be used up: those where new ones would go, without what is offered in a trade.</summary>
    public int Count(int tid)
    {
        if (Items.Of(tid) is not { } t) return 0;
        int place = PlaceOf(t);
        return (int)Math.Min(int.MaxValue, _items.Where(i => i.Key.Place == place && i.Value.Tid == tid && !Held.Contains(i.Value.Uid)).Sum(i => (long)i.Value.Count));
    }

    /// <summary>Uses up items, everything or nothing. Bound ones first, the given stack before all others.</summary>
    public bool Remove(int tid, int count, (int Place, int Slot)? first = null)
    {
        if (count < 1 || Count(tid) < count) return false;
        int place = PlaceOf(Items.Of(tid)!);
        foreach (var (key, i) in _items.Where(i => i.Key.Place == place && i.Value.Tid == tid && !Held.Contains(i.Value.Uid))
            .OrderByDescending(i => i.Key == first).ThenByDescending(i => i.Value.Bound).ThenBy(i => i.Key.Slot).ToArray())
        {
            if (count == 0) break;
            int n = Math.Min(count, i.Count);
            Take(key.Place, key.Slot, i, n);
            count -= n;
        }
        return true;
    }

    /// <summary>Uses up some of one stack of the bag.</summary>
    public bool Consume(int place, int slot, int count)
    {
        if (place != Pack || count < 1 || IsHeld(place, slot) || _items.GetValueOrDefault((place, slot)) is not { } i || i.Count < count) return false;
        Take(place, slot, i, count);
        Deliver();
        return true;
    }

    /// <summary>Whether all of this finds room, without counting what would be used up for it.</summary>
    public bool CanHold(IReadOnlyCollection<Crafting.Need> all)
    {
        var slots = new Dictionary<int, int>(); // new stacks needed, by place
        foreach (var g in all.GroupBy(n => (n.Id, n.Bound)))
        {
            if (Items.Of(g.Key.Id) is not { } t) return false;
            int place = PlaceOf(t), stack = Math.Max(1, t.Stack);
            long left = g.Sum(n => (long)n.Count) - _items.Where(i => i.Key.Place == place && i.Value.Tid == g.Key.Id && i.Value.Bound == g.Key.Bound && !Held.Contains(i.Value.Uid)).Sum(i => (long)(stack - i.Value.Count));
            if (left > 0) slots[place] = slots.GetValueOrDefault(place) + (int)Math.Min(100_000, (left + stack - 1) / stack);
        }
        return slots.All(s => SizeOf(s.Key) - _items.Keys.Count(k => k.Place == s.Key && k.Slot <= SizeOf(s.Key)) >= s.Value);
    }

    /// <summary>Whether the bag has a free slot.</summary>
    public bool HasRoom => Free(Pack) > 0;

    /// <summary>Puts new bound items into the bag. Ask <see cref="CanHold"/> first.</summary>
    public void Give(int tid, int count, bool bound)
    {
        if (!bound) { Give(tid, count); return; }
        if (count <= 0 || Items.Of(tid) is not { } t) return;
        int place = PlaceOf(t), stack = Math.Max(1, t.Stack);
        foreach (var ((p, slot), i) in _items)
            if (count > 0 && p == place && i.Tid == tid && i.Bound && i.Count < stack && !Held.Contains(i.Uid))
            {
                int add = Math.Min(count, stack - i.Count);
                i.Count += add;
                count -= add;
                Tell(p, slot, new LuaTable().Set("ins", 1).Set("add", add));
            }
        while (count > 0 && Free(place) is var free and > 0)
        {
            var i = _items[(place, free)] = new Item(NextUid(), tid, Math.Min(count, stack), true).Drawn();
            count -= i.Count;
            Created(place, free, i);
        }
    }

    int Room(int tid)
    {
        if (Items.Of(tid) is not { } t) return 0;
        int place = PlaceOf(t), stack = Math.Max(1, t.Stack), size = SizeOf(place);
        return _items.Where(i => i.Key.Place == place && i.Value.Tid == tid && !i.Value.Bound).Sum(i => stack - i.Value.Count)
            + (int)Math.Min(100_000, (long)stack * (size - _items.Keys.Count(k => k.Place == place && k.Slot <= size)));
    }

    public bool Buy(int tid, int count, long price)
    {
        if (count < 1 || price < 0 || Money < price || Room(tid) < count) return false;
        Pay(-price);
        Give(tid, count);
        return true;
    }

    /// <summary>The same for items that serve as money, such as Dew coins. Everything or nothing.</summary>
    public bool Buy(int tid, int count, int coin, long price)
    {
        if (count < 1 || price is < 1 or > int.MaxValue || Room(tid) < count || !Remove(coin, (int)price)) return false;
        Give(tid, count);
        return true;
    }

    // What was sold can be bought back until the player leaves the game. The client shows the newest first, 20 at most.
    readonly List<Item> _sold = [];
    const int SoldAdd = 340, SoldRemove = 219, SoldMost = 20;
    public LuaTable Sold() => new([.. _sold.Select(i => (object?)Record(i))]);

    /// <summary>The whole stack.</summary>
    public bool Sell(long uid, int slot)
    {
        if (IsHeld(Pack, slot) || _items.GetValueOrDefault((Pack, slot)) is not { Locked: false } i || i.Uid != uid || Items.Of(i.Tid)!.Sell <= 0 && Treasures.SaleOf(i.Tid) is null) { Unlock(Pack, slot); return false; }
        int count = i.Count;
        if (Treasures.SaleOf(i.Tid) is { } sale) // for another item, and for good
        {
            Take(Pack, slot, i, count);
            Give(sale.Item, sale.Count * count);
            return true;
        }
        var sold = new Item(i.Uid, i.Tid, count, i.Bound) { Basic = i.Basic, Random = i.Random, Up = i.Up };
        Take(Pack, slot, i, count);
        if (_sold.Count >= SoldMost) _sold.RemoveAt(_sold.Count - 1);
        _sold.Insert(0, sold);
        _news.Add([SoldAdd, Record(sold)]);
        Pay((long)Items.Of(sold.Tid)!.Sell * count);
        Deliver();
        return true;
    }

    /// <summary>For the price it was sold at. Number counts from 1.</summary>
    public bool BuyBack(int number, int? toSlot)
    {
        if (number < 1 || number > _sold.Count || _sold[number - 1] is not { } i || (long)Items.Of(i.Tid)!.Sell * i.Count is var price && Money < price) return false;
        int slot = toSlot is { } s && s <= SizeOf(Pack) && !_items.ContainsKey((Pack, s)) ? s : Free(Pack);
        if (slot == 0) return false;
        _sold.RemoveAt(number - 1);
        _items[(Pack, slot)] = i;
        Created(Pack, slot, i);
        _news.Add([SoldRemove, number]);
        Pay(-price);
        return true;
    }

    /// <summary>An item of the bag as it is offered in a trade.</summary>
    public sealed record Offer(int Slot, long Uid, int Count);

    /// <summary>What can be traded in this slot of the bag: everything that is not bound.</summary>
    public Offer? Offerable(int slot) => _items.GetValueOrDefault((Pack, slot)) is { Bound: false } i ? new(slot, i.Uid, i.Count) : null;

    public LuaTable? RecordAt(int place, int slot) => _items.GetValueOrDefault((place, slot)) is { } i ? Record(i) : null;

    /// <summary>
    /// Swaps items and money of two players, everything or nothing: it fails if something offered is not as it was,
    /// or if one of the two has no room. The items keep their id.
    /// </summary>
    public static bool Trade(Bag a, Offer[] fromA, long moneyA, Bag b, Offer[] fromB, long moneyB)
    {
        bool Has(Bag bag, Offer[] offers, long money) => money >= 0 && bag.Money >= money && offers.Select(o => o.Uid).Distinct().Count() == offers.Length
            && offers.All(o => bag.Offerable(o.Slot) == o);
        bool Room(Bag bag, int leaving, int coming) => bag.SizeOf(Pack) - bag._items.Keys.Count(k => k.Place == Pack && k.Slot <= bag.SizeOf(Pack)) + leaving >= coming;
        if (a == b || !Has(a, fromA, moneyA) || !Has(b, fromB, moneyB) || !Room(a, fromA.Length, fromB.Length) || !Room(b, fromB.Length, fromA.Length)) return false;
        Item[] Remove(Bag bag, Offer[] offers) => [.. offers.Select(o =>
        {
            var i = bag._items[(Pack, o.Slot)];
            bag._items.Remove((Pack, o.Slot)); // the item itself goes to the other one, so not Take, which empties it
            bag.Tell(Pack, o.Slot, new LuaTable().Set("ins", 2));
            return i;
        })];
        void Add(Bag bag, Item[] items)
        {
            foreach (var i in items)
            {
                int slot = bag.Free(Pack);
                bag._items[(Pack, slot)] = i;
                bag.Created(Pack, slot, i);
            }
        }
        Item[] givenA = Remove(a, fromA), givenB = Remove(b, fromB);
        Add(a, givenB);
        Add(b, givenA);
        a.Pay(moneyB - moneyA);
        b.Pay(moneyA - moneyB);
        a.Deliver();
        b.Deliver();
        return true;
    }

    /// <summary>An item on its way in a letter, with everything it needs to be the same one afterwards. Without values equipment gets new ones.</summary>
    public sealed record Parcel(long Uid, int Tid, int Count, bool Bound, LuaTable? Basic, LuaTable? Random, Upgrade? Up = null)
    {
        public static Parcel New(int tid, int count) => Of(new Item(NextUid(), tid, count, false).Drawn());
        /// <summary>Some of a stack, as a stack of its own.</summary>
        public Parcel Part(int count) => this with { Uid = NextUid(), Count = count };
        static Parcel Of(Item i) => new(i.Uid, i.Tid, i.Count, i.Bound, Saved(i.Basic), Saved(i.Random), i.Up);
        internal static Parcel From(Bag bag, Offer o) => Of(bag._items[(Pack, o.Slot)]);
        Item Open()
        {
            var i = new Item(Uid > 0 ? Uid : NextUid(), Tid, Count, Bound) { Up = Up ?? Upgrade.None };
            static Equips.Value[] Values(LuaTable? t) => [.. (t?.Array ?? []).Select(Equips.Value.From).OfType<Equips.Value>()];
            (i.Basic, i.Random) = (Values(Basic), Values(Random));
            return i.Basic.Length + i.Random.Length == 0 ? i.Drawn() : i;
        }
        public LuaTable Shown() => Record(Open());
        internal void Into(Bag bag, int place, int slot) => bag.Created(place, slot, bag._items[(place, slot)] = Open());
    }

    /// <summary>Takes items and money out for a letter, everything or nothing.</summary>
    public Parcel[]? Send(Offer[] offers, long money)
    {
        if (money < 0 || Money < money || offers.Select(o => o.Uid).Distinct().Count() != offers.Length || offers.Any(o => Offerable(o.Slot) != o || Held.Contains(o.Uid))) return null;
        Parcel[] all = [.. offers.Select(o => Parcel.From(this, o))];
        foreach (var o in offers) Take(Pack, o.Slot, _items[(Pack, o.Slot)], o.Count);
        Pay(-money);
        Deliver();
        return all;
    }

    /// <summary>Takes a whole stack or a part of it out. The rest stays where it is.</summary>
    public Parcel? TakeOut(int slot, int count)
    {
        if (Offerable(slot) is not { } o || Held.Contains(o.Uid) || count < 1 || count > o.Count) return null;
        var all = Parcel.From(this, o);
        Take(Pack, slot, _items[(Pack, slot)], count);
        if (count < o.Count) Unlock(Pack, slot);
        Deliver();
        return count == o.Count ? all : all.Part(count);
    }

    /// <summary>The kind of the item with this number and how many of them in the bag can be sold together with it. Null if it cannot be sold.</summary>
    public (int Tid, int Total)? Sellable(long uid) => ForSale(uid) is { Length: > 0 } s ? (_items[(Pack, s[0])].Tid, s.Sum(slot => _items[(Pack, slot)].Count)) : null;

    /// <summary>The slots of all stacks like this one, this one first. Equipment only as itself.</summary>
    int[] ForSale(long uid)
    {
        bool Loose(Item i) => !i.Bound && !Held.Contains(i.Uid);
        var first = _items.FirstOrDefault(i => i.Key.Place == Pack && i.Value.Uid == uid && Loose(i.Value));
        if (first.Value is not { } wanted || Items.Of(wanted.Tid) is not { } t) return [];
        if (t.Stack <= 1) return [first.Key.Slot];
        return [first.Key.Slot, .. _items.Where(i => i.Key.Place == Pack && i.Key.Slot != first.Key.Slot && i.Value.Tid == wanted.Tid && Loose(i.Value)).Select(i => i.Key.Slot)];
    }

    /// <summary>Takes this many of them out as one lot. A whole single item stays the same one, with its values.</summary>
    public Parcel? TakeForSale(long uid, int count)
    {
        var slots = ForSale(uid);
        if (count < 1 || slots.Sum(slot => _items[(Pack, slot)].Count) < count) return null;
        var first = _items[(Pack, slots[0])];
        var parcel = first.Count == count ? Parcel.From(this, new(slots[0], first.Uid, count)) : Parcel.New(first.Tid, count);
        foreach (var slot in slots)
        {
            var i = _items[(Pack, slot)];
            int part = Math.Min(count, i.Count);
            count -= part;
            Take(Pack, slot, i, part);
            if (count == 0) break;
        }
        Deliver();
        return parcel;
    }

    /// <summary>Puts the content of a letter into the bag. False if there is no room for all of it.</summary>
    public bool Receive(Parcel p, int wish = 0)
    {
        if (Items.Of(p.Tid) is not { } t || p.Count < 1) return false;
        if (wish > 0 && wish <= SizeOf(Pack) && PlaceOf(t) == Pack && !_items.ContainsKey((Pack, wish)))
        {
            p.Into(this, Pack, wish);
            return true;
        }
        if (!p.Bound && (t.Stack > 1 || p.Count > 1)) // may join others
        {
            if (Room(p.Tid) < p.Count) return false;
            Give(p.Tid, p.Count);
            return true;
        }
        int place = PlaceOf(t), slot = Free(place);
        if (slot == 0) return false;
        p.Into(this, place, slot);
        return true;
    }

    /// <summary>For testing: finds an item by its place.</summary>
    public (int Tid, int Count)? At(int place, int slot) => _items.GetValueOrDefault((place, slot)) is { } i ? (i.Tid, i.Count) : null;
    public bool Is(int place, int slot, long uid) => _items.GetValueOrDefault((place, slot))?.Uid == uid;
}
