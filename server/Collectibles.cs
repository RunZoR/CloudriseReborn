using System.Globalization;
using System.Text.Json;

namespace CloudriseReborn;

/// <summary>
/// The collections of the client's window (藏品): curios, toys, books and a few tools. The client keeps them in one table with mounts and gestures, which have files of
/// their own here. Most come from an item, some lie hidden in the world, a few come with a quest. What the client shows for each is its own, the server only says who has it.
/// </summary>
static class Collectibles
{
    /// <summary>Demand is the experience each level takes, from the first one on. Shared: for all characters of the account. Grows: the levels come by themselves.</summary>
    public sealed record Entry(string Name, int Kind, int[] Demand, int Vocations, bool Shared = false, bool Grows = false)
    {
        public bool Fits(int vocation) => (Vocations >> vocation & 1) == 1;
        public int LevelAt(long experience) => Math.Max(1, Demand.Count(d => d <= experience));
    }

    /// <summary>One that lies hidden in the world, and what it looks like.</summary>
    public sealed record Find(int Map, float[] Place, int Tid, Dictionary<string, JsonElement> Template);
    /// <summary>Taught: the quests that give one without an item, any of them does.</summary>
    public sealed record File(SortedDictionary<int, Entry> All, SortedDictionary<int, Find> Hidden, SortedDictionary<int, int[]> Taught);

    static readonly Lazy<File> Data = new(() => Content.Load<File>("collections.json"));
    public static IReadOnlyDictionary<int, Entry> All => Data.Value.All;
    public static IReadOnlyDictionary<int, Find> Hidden => Data.Value.Hidden;
    public static IReadOnlyDictionary<int, int[]> Taught => Data.Value.Taught;

    /// <summary>Curios, toys, books, tools. The others of the client are music, cards, mounts, gestures and the like.</summary>
    public const int Curio = 1, Toy = 2, Book = 3, Tool = 7;
    /// <summary>The mirror that shows memories, and the brush, which the client gives at this level.</summary>
    public const int Mirror = 95, Brush = 2001, BrushLevel = 73;
    /// <summary>
    /// The pearl of the companion (修影灵珠). Version 2.0.5 took the skills of companions away and put what five of them gave at their highest level into this one, see docs/03-Systems/Companions.md.
    /// It comes with the quest about companions, one for each group of classes, as the client's own change of that version says (PetChangeVersion), and the Bard has a
    /// quest of the same name. Class 10 came later and has none: it gets the pearl with the level the notes of that version name, 15 on the screen. That is our choice.
    /// </summary>
    public const int Pearl = 1796, PearlLevel = 51;
    public static readonly int[] PearlQuests = [1123, 940, 626, 5567];
    /// <summary>What the pearl adds: chance of loot, and speed while sprinting and while walking to a travel point by oneself. 1 is the normal speed.</summary>
    public const double PearlFortune = 0.05, PearlSpeed = 0.05;
    public const string Sprinting = "pearl sprint", Travelling = "pearl travel";
    public static readonly Combat.Change[] PearlGives = [new(Sprinting, PearlSpeed, []), new(Travelling, PearlSpeed, [])];

    /// <summary>The three with a file of their own: compass, seal and lantern.</summary>
    public static bool IsApart(int id) => id is Treasures.Compass or WorldBosses.Seal or Spirits.Lantern;

    // The one who can take a hidden thing is the only one who is told of it.
    const long FirstUid = 8_950_000;
    /// <summary>How the client knows what the compass points at: 1 is something hidden.</summary>
    public const string Mark = "compass#1";
    public static int HiddenOf(long uid) => uid is > FirstUid and < FirstUid + 50_000 && Hidden.ContainsKey((int)(uid - FirstUid)) ? (int)(uid - FirstUid) : 0;
    public static Quests.Npc ThingOf(int id) => Hidden[id] is var f ? new(f.Tid, FirstUid + id, f.Place[0], f.Place[1], f.Place[2], 0, f.Template) { Mark = Mark } : throw new InvalidOperationException();

    /// <summary>The items a quest gives that hold a collection, by collection.</summary>
    static readonly Lazy<ILookup<int, (int Quest, int Item)>> Gifts = new(() =>
        Items.QuestItems.Where(g => Items.UseOf(g.Item) is { Collection: > 0, CollectionLevel: 0, CollectionExperience: 0 })
            .ToLookup(g => Items.UseOf(g.Item)!.Collection));

    /// <summary>
    /// What a character should have by its quests and level. Classes without a quest for the mirror have it from the start, that is our choice: their biographies ask for it too.
    /// Back: also what an item would have given for a quest from before there were collections. Whoever still carries the item uses it.
    /// </summary>
    public static IEnumerable<int> Earned(Quests.State s, Bag bag, bool back)
    {
        if (bag.Level >= BrushLevel) yield return Brush;
        if (PearlQuests.Any(s.Done.Contains) || bag.Level >= PearlLevel && !PearlQuests.Any(q => Quests.All.TryGetValue(q, out var x) && s.ForMe(x))) yield return Pearl;
        foreach (var (id, quests) in Taught)
            if (quests.Any(s.Done.Contains) || id == Mirror && !quests.Any(q => Quests.All.TryGetValue(q, out var x) && s.ForMe(x))) yield return id;
        if (back)
            foreach (var g in Gifts.Value)
                if (g.Any(x => s.Done.Contains(x.Quest)) && !g.Any(x => bag.Owns(x.Item) || bag.Awaits(x.Item))) yield return g.Key;
    }

    public readonly record struct Owned(int Level, long Experience, string Since)
    {
        public object?[] Row(int id) => [(long)id, (long)Level, Experience, Since];
        public static (int Id, Owned Owned)? From(object? row) => row is LuaTable { Array: [long id and > 0 and <= int.MaxValue, long level and > 0 and < 1000, long experience and >= 0, string since] } ? ((int)id, new((int)level, experience, since)) : null;
    }

    /// <summary>What one character has, together with the shared ones of its account. Only its own connection changes it, under its gate.</summary>
    public sealed class State(Wallet wallet, int vocation)
    {
        readonly SortedDictionary<int, Owned> _own = [];

        public bool Fits(int id) => All.TryGetValue(id, out var e) && e.Fits(vocation);
        public Owned? Get(int id) => !All.TryGetValue(id, out var e) ? null : e.Shared ? wallet.Collection(id) : _own.TryGetValue(id, out var o) ? o : null;
        public bool Has(int id) => Get(id) is not null;
        void Put(int id, Owned o) { if (All[id].Shared) wallet.PutCollection(id, o); else _own[id] = o; }

        /// <summary>False if it is there already or not for this class.</summary>
        public bool Add(int id)
        {
            lock (wallet.Gate)
            {
                if (!Fits(id) || Has(id)) return false;
                Put(id, new(1, 0, Database.Now));
                return true;
            }
        }

        /// <summary>Whether using such an item would change anything.</summary>
        public bool Takes(Items.Use use) => Fits(use.Collection) && (Get(use.Collection) is not { } o ? use.CollectionLevel == 0
            : use.CollectionLevel > 0 ? use.CollectionLevel == o.Level + 1 && use.CollectionLevel <= All[use.Collection].Demand.Length
            : use.CollectionExperience > 0 && o.Experience < All[use.Collection].Demand[^1]);

        /// <summary>A first item gives the collection, more of them experience, others the next level. True if it is new.</summary>
        public bool Take(Items.Use use)
        {
            using var _ = wallet.Gate.EnterScope(); // another character of the account may do the same
            if (!Takes(use)) return false;
            if (Add(use.Collection)) return true;
            var (e, o) = (All[use.Collection], Get(use.Collection)!.Value);
            if (use.CollectionLevel > 0) o = o with { Level = use.CollectionLevel, Experience = Math.Max(o.Experience, e.Demand[use.CollectionLevel - 1]) };
            else o = o with { Experience = Math.Min(e.Demand[^1], o.Experience + use.CollectionExperience) };
            Put(use.Collection, e.Grows ? o with { Level = Math.Max(o.Level, e.LevelAt(o.Experience)) } : o);
            return false;
        }

        /// <summary>The button of the window, for those that do not grow by themselves.</summary>
        public bool Raise(int id)
        {
            using var _ = wallet.Gate.EnterScope();
            if (Get(id) is not { } o || o.Level >= All[id].Demand.Length || o.Experience < All[id].Demand[o.Level]) return false;
            Put(id, o with { Level = o.Level + 1 });
            return true;
        }

        /// <summary>One as the client keeps it: level, experience, how many, since when.</summary>
        public LuaTable Record(int id) => Get(id) is { } o ? new LuaTable().Set("clv", (long)Math.Min(o.Level, All[id].Demand.Length)).Set("exp", o.Experience).Set("count", 1).Set("stamp", Stamp(o.Since)) : new();
        static long Stamp(string since) => DateTime.TryParse(since, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var t) ? new DateTimeOffset(t).ToUnixTimeSeconds() : 0;

        /// <summary>Everything this character can have. The account can hold others, for another class.</summary>
        public IEnumerable<int> Ids => _own.Keys.Concat(wallet.CollectionIds).Where(Fits).Order();
        public IEnumerable<object?> List() => Ids.Select(id => (object?)new LuaTable((long)id, Record(id)));

        public LuaTable Save() => new([.. _own.Select(o => (object?)new LuaTable(o.Value.Row(o.Key)))]);
        public static State From(Wallet wallet, LuaTable? saved, int vocation)
        {
            var s = new State(wallet, vocation);
            foreach (var row in saved?.Array ?? []) if (Owned.From(row) is var (id, o)) s._own[id] = o;
            return s;
        }
    }
}
