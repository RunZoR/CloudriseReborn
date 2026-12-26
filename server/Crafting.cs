using System.Text.Json;

namespace CloudriseReborn;

/// <summary>
/// Gathering, pocket materials and recipes. What a recipe needs and gives, what a raw item turns into and which node gives what
/// come from the client's tables (see <see cref="Content"/>). How often a node can be used, how much it gives and where it stands
/// ran on the server of the original game: these are our own rules, the first two can be changed in server.json.
/// </summary>
static class Crafting
{
    /// <summary>Id is an item or a material. Bound only matters for what a recipe makes.</summary>
    public sealed record Need(int Id, int Count, bool Bound = false);

    /// <summary>Station is the NPC the player has to stand at, 0 for none. Level as the client counts it.</summary>
    public sealed record Recipe(int Money, int Chant, int Cd, int Station, Need[] Items, Need[] Materials, Need[] Products,
        int[] Trainers, int[] Quests, int StudyMoney, Need[] StudyItems, int StudyLevel, int[] After, bool Reputation);

    /// <summary>A pocket material. Items and Materials are what one of it is refined from, empty for the basic ones.</summary>
    public sealed record Material(int Capacity, int Chant, Need[] Items, Need[] Materials);

    public sealed record Stand(int Tid, float[] Place, Dictionary<string, JsonElement> Template);

    sealed record File(Dictionary<int, Recipe> Recipes, Dictionary<int, Material> Materials, Dictionary<int, Need[]> Ores, Dictionary<int, int> Scrolls,
        Dictionary<int, Dictionary<int, int[]>> Yields, Dictionary<int, Stand[]> Stands);

    static readonly File Data = Content.Load<File>("crafting.json");

    /// <summary>So many places of a kind of node are made for a map, "nodesPerKind" in server.json says how many of them are used.</summary>
    public const int MostNodes = 6;
    /// <summary>The numbers of our nodes, tables and trainers begin here, away from those of the other NPCs.</summary>
    public const long FirstUid = 3_000_000;

    public static int Count => Data.Recipes.Count;
    public static IEnumerable<KeyValuePair<int, Recipe>> Recipes => Data.Recipes;
    public static Recipe? Of(int id) => Data.Recipes.GetValueOrDefault(id);
    public static Material? MaterialOf(int id) => Data.Materials.GetValueOrDefault(id);
    public static Need[]? OreOf(int item) => Data.Ores.GetValueOrDefault(item);
    public static int ScrollOf(int item) => Data.Scrolls.GetValueOrDefault(item);

    public static bool IsNode(int map, int npc) => Data.Yields.GetValueOrDefault(map)?.ContainsKey(npc) == true;
    public static bool IsStation(int npc) => Data.Recipes.Values.Any(r => r.Station == npc);
    public static bool IsTrainer(int npc) => Data.Recipes.Values.Any(r => r.Trainers.Contains(npc));
    public static IReadOnlyDictionary<int, int[]> NodesOf(int map) => Data.Yields.GetValueOrDefault(map) ?? [];

    /// <summary>What stands on each map for the professions, with the nodes cut down to the number of the server.</summary>
    public static IEnumerable<(int Map, Stand[] Stands)> Stands => Data.Stands.Select(m => (m.Key,
        m.Value.GroupBy(s => s.Tid).SelectMany(g => IsNode(m.Key, g.Key) ? g.Take(Config.Now.Crafting.NodesPerKind) : g.Take(1)).ToArray()));

    /// <summary>
    /// What one visit of a node gives. The raw item of the lowest grade is the usual find, everything else the client lists for the
    /// node (finer raw items, other goods, recipes) is the rare one. This split and its chance are our own rule.
    /// </summary>
    public static int Yield(int map, int node, Random random, double rarePercent)
    {
        int[] all = NodesOf(map).GetValueOrDefault(node) ?? [];
        if (all.Length == 0) return 0;
        int[] usual = [.. all.Where(i => OreOf(i) is [var first, ..] && first.Id % 10 == 1)];
        int[] rare = [.. all.Except(usual)];
        var pool = usual.Length == 0 || rare.Length > 0 && random.NextDouble() * 100 < rarePercent ? rare : usual;
        return pool.Length == 0 ? 0 : pool[random.Next(pool.Length)];
    }

    /// <summary>The recipes and pocket materials of one character.</summary>
    public sealed class State
    {
        public readonly SortedDictionary<int, (long Crafted, long Next)> Learned = []; // Next: not before this time, in seconds
        public readonly SortedDictionary<int, int> Materials = [];
        public int Has(int material) => Materials.GetValueOrDefault(material);

        public static State From(LuaTable? t)
        {
            var s = new State();
            static long N(object? v) => v is long n ? n : 0;
            foreach (var x in (t?["recipes"] as LuaTable)?.Array ?? [])
                if (x is LuaTable { Array: [var id, var crafted, var next] } && Of((int)N(id)) is not null) s.Learned[(int)N(id)] = (N(crafted), N(next));
            foreach (var x in (t?["materials"] as LuaTable)?.Array ?? [])
                if (x is LuaTable { Array: [var id, var count] } && MaterialOf((int)N(id)) is not null && N(count) > 0) s.Materials[(int)N(id)] = (int)Math.Min(N(count), 1_000_000);
            return s;
        }

        public LuaTable Save() => new LuaTable()
            .Set("recipes", new LuaTable([.. Learned.Select(r => (object?)new LuaTable((long)r.Key, r.Value.Crafted, r.Value.Next))]))
            .Set("materials", new LuaTable([.. Materials.Select(m => (object?)new LuaTable((long)m.Key, (long)m.Value))]));

        /// <summary>Why the recipe cannot be learned, null if it can. The level and the price are the client's.</summary>
        public string? CannotLearn(int id, Bag bag)
        {
            if (Of(id) is not { } r) return "there is no such recipe";
            if (Learned.ContainsKey(id)) return "it is learned already";
            if (r.Reputation) return "it needs a reputation, which the server does not have yet";
            if (bag.Level < r.StudyLevel) return "the level is too low";
            if (r.After.Any(a => !Learned.ContainsKey(a))) return "another recipe comes first";
            if (bag.Money < r.StudyMoney) return "not enough money";
            return r.StudyItems.Any(n => bag.Count(n.Id) < n.Count) ? "items are missing" : null;
        }

        public bool Study(int id, Bag bag)
        {
            if (CannotLearn(id, bag) is not null) return false;
            var r = Of(id)!;
            foreach (var n in r.StudyItems) bag.Remove(n.Id, n.Count);
            bag.Pay(-r.StudyMoney);
            Learned[id] = (0, 0);
            return true;
        }

        /// <summary>Why the recipe cannot be made now, null if it can.</summary>
        public string? CannotMake(int id, Bag bag, long now)
        {
            if (Of(id) is not { } r || !Learned.TryGetValue(id, out var known)) return "the recipe is not learned";
            if (now < known.Next) return "the recipe still rests";
            if (bag.Money < r.Money) return "not enough money";
            if (r.Items.Any(n => bag.Count(n.Id) < n.Count)) return "items are missing";
            if (r.Materials.Any(n => Has(n.Id) < n.Count)) return "materials are missing";
            return bag.CanHold(r.Products) ? null : "no room in the bag";
        }

        /// <summary>Takes what the recipe needs and gives what it makes, everything or nothing.</summary>
        public bool Make(int id, Bag bag, long now)
        {
            if (CannotMake(id, bag, now) is not null) return false;
            var r = Of(id)!;
            foreach (var n in r.Items) bag.Remove(n.Id, n.Count);
            foreach (var n in r.Materials) Take(n.Id, n.Count);
            bag.Pay(-r.Money);
            foreach (var n in r.Products) bag.Give(n.Id, n.Count, n.Bound);
            Learned[id] = (Learned[id].Crafted + 1, r.Cd > 0 ? now + r.Cd / 1000 : 0);
            return true;
        }

        void Take(int material, int count)
        {
            int left = Has(material) - count;
            if (left > 0) Materials[material] = left; else Materials.Remove(material);
        }

        /// <summary>Why raw items of the bag cannot go into the pocket, null if they can.</summary>
        public string? CannotExtract(int item, int count, Bag bag)
        {
            if (count is < 1 or > 9999 || OreOf(item) is not { } gives) return "this item holds no material";
            if (bag.Count(item) < count) return "not that many items";
            return gives.Any(g => Has(g.Id) + (long)g.Count * count > MaterialOf(g.Id)!.Capacity) ? "the pocket is full" : null;
        }

        /// <summary>Turns raw items into pocket materials. The place and slot say which stack goes first.</summary>
        public bool Extract(int item, int count, Bag bag, (int Place, int Slot)? stack = null)
        {
            if (CannotExtract(item, count, bag) is not null) return false;
            bag.Remove(item, count, stack);
            foreach (var g in OreOf(item)!) Materials[g.Id] = Has(g.Id) + g.Count * count;
            return true;
        }

        /// <summary>Why a material cannot be refined so many times, null if it can.</summary>
        public string? CannotRefine(int material, int times, Bag bag)
        {
            if (times is < 1 or > 999 || MaterialOf(material) is not { } m || m.Items.Length + m.Materials.Length == 0) return "this material is not refined from others";
            if (m.Items.Any(n => bag.Count(n.Id) < (long)n.Count * times)) return "items are missing";
            if (m.Materials.Any(n => Has(n.Id) < (long)n.Count * times)) return "materials are missing";
            return Has(material) + times > m.Capacity ? "the pocket is full" : null;
        }

        public bool Refine(int material, int times, Bag bag)
        {
            if (CannotRefine(material, times, bag) is not null) return false;
            var m = MaterialOf(material)!;
            foreach (var n in m.Items) bag.Remove(n.Id, n.Count * times);
            foreach (var n in m.Materials) Take(n.Id, n.Count * times);
            Materials[material] = Has(material) + times;
            return true;
        }
    }
}
