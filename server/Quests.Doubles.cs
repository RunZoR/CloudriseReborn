namespace CloudriseReborn;

/// <summary>
/// The same person under several numbers. The client has a number of its own for somebody in almost every chapter, and the cutscenes put all of them on nearly the same spot. The
/// original probably showed each only in its chapter. Here a player sees the one that is needed for a quest, and otherwise only the one with the most quests.
/// </summary>
static partial class Quests
{
    /// <summary>So close together a player would see the same person twice, so the second one has to wait. Farther apart both can be needed at the same time.</summary>
    const double SideBySide = 5000;
    /// <summary>From so many others around them on, people only gathered for a scene. Whoever also stands somewhere else usually is there,
    /// unless he has far more quests in the gathering.</summary>
    const int Gathering = 5, Elsewhere = 5;
    const double GatheringRadius = 600;

    static readonly Dictionary<int, Npc[][]> Doubles; // by map, the one that usually stands there first
    static readonly HashSet<(int Map, long Uid)> Lasting; // those with a service, who always have to be there

    static bool HasService(int map, int tid) => Shops.Sells(map, tid) || Crafting.IsTrainer(tid) || tid is Cooking.Kitchen or Game.RespawnPoint or HomeRules.Administrator or HomeRules.WorldPortal;

    static double Apart(Npc a, Npc b) => Math.Sqrt(Math.Pow(a.X - b.X, 2) + Math.Pow(a.Y - b.Y, 2) + Math.Pow(a.Z - b.Z, 2));

    /// <summary>The people of a map with more than one number, the usual one first.</summary>
    static Npc[][] DoublesAmong(int map, Npc[] here, ILookup<(int Map, int Tid), int> uses)
    {
        var people = here.Where(n => n.Uid < Crafting.FirstUid && n.Text("prop_base_name") != "" && !Things.Contains(n.Tid)).ToArray();
        bool Gathered(Npc n) => people.Where(o => o.Text("prop_base_name") != n.Text("prop_base_name") && Apart(o, n) < GatheringRadius).DistinctBy(o => o.Text("prop_base_name")).Count() >= Gathering;
        return [.. people.GroupBy(n => n.Text("prop_base_name")).Where(g => g.Count() > 1)
            .Select(g => g.OrderBy(n => !HasService(map, n.Tid)).ThenByDescending(n => uses[(map, n.Tid)].Count() * (Gathered(n) ? 1 : Elsewhere)).ThenBy(n => n.Tid).ToArray())];
    }

    /// <summary>How urgently a quest needs somebody, 0 for not at all: to hand it in, to go on with it, to begin it.</summary>
    static int NeedOf(State s, int map, int tid) => (SignOf(s, map, tid) & 15) switch
    {
        4 => 4,
        Asked => 3,
        var sign => s.Active.Any(a => a.Value == Accepted && All[a.Key].Goals.Index().Any(g => g.Item.Kind != "TargetMonster" && g.Item.Map == map && g.Item.Tids.Contains(tid) && !s.Has(a.Key, g.Index))) ? 2 : sign == 3 ? 1 : 0,
    };

    /// <summary>Who has more than one number on this map, and whether the player should see them now.</summary>
    /// <param name="sees">Whom the player sees already. As long as no quest needs another one, that one stays.</param>
    /// <param name="there">Some people of a dungeon only come when a boss has fallen. They do not count before, and afterwards they are the ones to see.</param>
    public static IEnumerable<(Npc Npc, bool Shown)> DoublesFor(State s, int map, Func<long, bool> sees, Func<Npc, bool>? there = null) => Cast(map, tid => NeedOf(s, map, tid), sees, there);

    internal static IEnumerable<(Npc Npc, bool Shown)> Cast(int map, Func<int, int> need, Func<long, bool> sees, Func<Npc, bool>? there = null)
    {
        bool dungeon = there is not null && Dungeons.All.ContainsKey(map);
        foreach (var all in Doubles.GetValueOrDefault(map, []))
        {
            var one = there is null ? all : [.. all.Where(there)];
            if (one.Length == 0) continue;
            var shown = one.Where(n => Lasting.Contains((map, n.Uid)) || dungeon && Dungeons.ComesAfter(map, n) >= 0).ToList();
            int lasting = shown.Count;
            foreach (var n in one.Except(shown).Select(n => (Npc: n, Need: need(n.Tid))).Where(x => x.Need > 0).OrderByDescending(x => x.Need).Select(x => x.Npc).ToArray())
                if (shown.Skip(lasting).All(o => Apart(o, n) > SideBySide)) shown.Add(n);
            if (shown.Count == 0) shown.Add(one.FirstOrDefault(n => sees(n.Uid)) ?? one[0]);
            foreach (var n in one) yield return (n, shown.Contains(n));
        }
    }
}
