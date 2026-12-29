namespace CloudriseReborn;

/// <summary>
/// Maps no road leads to: memories, visions and hidden caves, where parts of the story take place. They have no travel point and are no dungeon with an entrance. On the original
/// server the script of a quest set the player down there. Those scripts are gone, but the quest still says where its next step is, and that is where one arrives.
/// </summary>
static class Secluded
{
    static readonly HashSet<int> Roads = [.. Travel.Stations.Values.Select(s => s.Map).Where(m => !Travel.IsPlayground(m)), .. Dungeons.All.Keys, HomeRules.Map];
    /// <summary>The maps of the games count as well: no road leads there, and one has to get out again.</summary>
    public static bool Is(int map) => Travel.Maps.ContainsKey(map) && !Roads.Contains(map);

    /// <summary>One thing a quest still wants: people, things or enemies on a map, or a place.</summary>
    public sealed record Step(int Map, int[] Tids, float[]? Place, bool Fight);

    /// <summary>Its open goals, or whoever takes it when they are all reached.</summary>
    public static IEnumerable<Step> Steps(Quests.State s, int id)
    {
        if (!Quests.All.TryGetValue(id, out var q) || !s.Active.TryGetValue(id, out int status)) return [];
        if (status == Quests.Ready) return q.SubmitNpc == 0 ? [] : [new(q.SubmitMap, [q.SubmitNpc], null, false)];
        return q.Goals.Index().Where(g => !s.Has(id, g.Index)).Select(g => new Step(g.Item.Map, g.Item.Tids, g.Item.Place, g.Item.Kind == "TargetMonster"));
    }

    /// <summary>Whom the quests of a player want to fight on this map right now.</summary>
    public static IEnumerable<int> Foes(Quests.State s, int map) => s.Active.Keys.SelectMany(id => Steps(s, id)).Where(p => p.Fight && p.Map == map).SelectMany(p => p.Tids);

    static bool Busy(Quests.State s, int map) => s.Active.Keys.Any(id => Steps(s, id).Any(p => p.Map == map));

    /// <summary>
    /// Where this quest has to take its player, null if one gets there without help or has something left to do here. On a secluded map that is also the way out. For a quest
    /// that can be accepted it is the way to whoever gives it.
    /// </summary>
    /// <param name="before">Where the player was before the last quest took him somewhere.</param>
    public static Place? WayOf(Quests.State s, int id, int here, Place? before)
    {
        if (!s.Active.ContainsKey(id)) return IsNew(s, id, here) ? Arrival(new(Quests.All[id].Map, [Quests.All[id].AcceptNpc], null, false)) : null;
        var steps = Steps(s, id).ToArray();
        if (steps.Length == 0 || steps.Any(p => p.Map == here)) return null;
        if (steps.FirstOrDefault(p => Is(p.Map)) is { } there) return Arrival(there);
        return Is(here) && !Busy(s, here) ? WayOut(before, steps[0]) : null;
    }

    static bool IsNew(Quests.State s, int id, int here) => Quests.All.TryGetValue(id, out var q) && q.AcceptNpc != 0 && q.Map != here && Is(q.Map) && s.CanAccept(id);

    /// <summary>The quests that go on with a finished one, if their giver stands on another secluded map.</summary>
    public static IEnumerable<int> After(Quests.State s, int done, int here) => Quests.All.Where(q => q.Value.Pre.Contains(done) && IsNew(s, q.Key, here)).Select(q => q.Key);

    /// <summary>Every quest that needs a way: first those the player has, then the ones that wait for him, the lowest first.</summary>
    public static IEnumerable<int> Waiting(Quests.State s, int here) =>
        s.Active.Keys.Order().Concat(Quests.All.Where(q => !s.Active.ContainsKey(q.Key) && IsNew(s, q.Key, here)).OrderBy(q => q.Value.Level).ThenBy(q => q.Key).Select(q => q.Key));

    /// <summary>Nothing is left on a secluded map: no step of a quest, and nobody has a new one.</summary>
    public static bool IsOver(Quests.State s, int here) => Is(here) && !Busy(s, here) && !Quests.All.Any(q => q.Value.Map == here && q.Value.AcceptNpc != 0 && s.CanAccept(q.Key));

    /// <summary>Back to where the player came from, or else to the travel point closest to what comes next.</summary>
    public static Place WayOut(Place? before, Step? next)
    {
        if (before is not null && (next is null || before.Map == next.Map || !Travel.Stations.Values.Any(s => s.Map == next.Map))) return before;
        int map = next is null || Dungeons.All.ContainsKey(next.Map) && Dungeons.All[next.Map].Door is null ? 0 : Dungeons.All.TryGetValue(next.Map, out var d) ? d.Door!.Map : next.Map;
        var at = next is null || map != next.Map ? null : next.Place ?? (Quests.On(map).FirstOrDefault(n => next.Tids.Contains(n.Tid)) is { } n ? [n.X, n.Y, n.Z] : null);
        var near = Travel.Stations.Values.Where(s => s.Map == map).OrderBy(s => at is null ? 0 : Math.Pow(s.X - at[0], 2) + Math.Pow(s.Y - at[1], 2)).FirstOrDefault();
        return near?.Place ?? before ?? Travel.Command($"!map {City}", 0) ?? Place.Birth;
    }
    const int City = 3; // Chang'an, from where all roads begin

    const double Talking = 220, Safe = 900, Farthest = 2500; // from somebody to talk to, and from enemies

    /// <summary>In front of somebody one has to talk to, some way off from enemies, or right at the place that has to be reached.</summary>
    public static Place Arrival(Step step)
    {
        int map = step.Map;
        Quests.Npc? Who(IEnumerable<Quests.Npc> all) => all.FirstOrDefault(n => step.Tids.Contains(n.Tid));
        if (Who(Quests.On(map)) is { } npc) return InFront(map, npc);
        if ((Who(Quests.Enemies.GetValueOrDefault(map, [])) is { } enemy ? new double[] { enemy.X, enemy.Y, enemy.Z } : step.Place is { } p ? [p[0], p[1], p[2]] : null) is not { } at) return WayOut(null, step);
        if (!step.Fight) return On(map, at[0], at[1], at[2], step.Place is { Length: > 3 } l ? l[3] : 0);
        var enemies = Quests.Enemies.GetValueOrDefault(map, []);
        foreach (var (x, y, z) in Floor.Around(map, at[0], at[1], at[2], Farthest))
            if (Way(x - at[0], y - at[1]) >= Safe && enemies.All(e => Way(x - e.X, y - e.Y) >= Safe)) return On(map, x, y, z, Towards(at[0] - x, at[1] - y));
        return On(map, at[0], at[1], at[2], 0);
    }

    static double Way(double x, double y) => Math.Sqrt(x * x + y * y);
    static double Towards(double x, double y) => (Math.Atan2(y, x) * 180 / Math.PI + 360) % 360;
    static Place On(int map, double x, double y, double z, double face) => new(map, x, y, Floor.At(map, x, y, z) + 20, face);

    static Place InFront(int map, Quests.Npc npc)
    {
        var ways = Walkways.On(map) is { } known && known.Has(npc.X, npc.Y, npc.Z) ? known : null; // most of them only know the ground around the enemies
        bool ground = ways is not null || Floor.Around(map, npc.X, npc.Y, npc.Z, 500).Any();
        double facing = npc.Face * Math.PI / 180;
        bool Stands(double x, double y) => ways?.Has(x, y, npc.Z) ?? Math.Abs(Floor.At(map, x, y, npc.Z) - npc.Z) < 60;
        foreach (double far in ground ? new[] { Talking, Talking / 2 } : [Talking / 2])
            foreach (int turn in new[] { 0, 45, -45, 90, -90, 180 })
                if (npc.X + Math.Cos(facing + turn * Math.PI / 180) * far is var x && npc.Y + Math.Sin(facing + turn * Math.PI / 180) * far is var y && Stands(x, y))
                    return On(map, x, y, npc.Z, Towards(npc.X - x, npc.Y - y));
        var near = Floor.Around(map, npc.X, npc.Y, npc.Z, 800).Where(s => Way(s.X - npc.X, s.Y - npc.Y) > 80).Cast<(int X, int Y, int Z)?>().FirstOrDefault();
        return near is { } n ? On(map, n.X, n.Y, n.Z, Towards(npc.X - n.X, npc.Y - n.Y)) : On(map, npc.X + Math.Cos(facing) * Talking / 2, npc.Y + Math.Sin(facing) * Talking / 2, npc.Z, (npc.Face + 180) % 360);
    }
}
