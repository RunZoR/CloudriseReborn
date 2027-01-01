namespace CloudriseReborn;

/// <summary>
/// What is only there to be used for a quest: a chest, a footprint, somebody lying on the ground. A player sees it while a quest of his asks for it. Before that it would give the
/// story away, and afterwards it is used up. The list of them comes from the quests, the moments are our own reading: the scripts of the original server are lost. The client
/// looks at the running quests when somebody appears, so what comes late shines as well (modules/quest_effect, EVENT_ACTOR_ENTER).
/// </summary>
static partial class Quests
{
    static readonly Lazy<Dictionary<int, Npc[]>> Props = new(() => Npcs.Where(m => m.Key != HomeRules.Map)
        .ToDictionary(m => m.Key, m => m.Value.Where(n => Things.Contains(n.Tid) && !IsAlwaysThere(m.Key, n)).ToArray()));

    /// <summary>Those with another use stay: what leads to another map, what offers something, and who speaks in an acted talk, which can come after the step.</summary>
    static bool IsAlwaysThere(int map, Npc n) => n.Uid != 100_000 + n.Tid || Story.Gates.ContainsKey((map, n.Tid)) || HasService(map, n.Tid) || Roles.Value.Contains((map, NameOf(n)));

    /// <summary>The things of a map that come and go with the quests, and whether the player needs them now.</summary>
    public static IEnumerable<(Npc Npc, bool Needed)> PropsFor(State s, int map) => Props.Value.GetValueOrDefault(map, []).Select(n => (n, NeedOf(s, map, n.Tid) > 0));

    /// <summary>Whether somebody is such a thing and no quest of the player asks for it.</summary>
    public static bool IsIdle(State s, int map, Npc n) => Props.Value.GetValueOrDefault(map, []).Any(p => p.Uid == n.Uid) && NeedOf(s, map, n.Tid) == 0;
}
