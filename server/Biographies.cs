namespace CloudriseReborn;

/// <summary>
/// The biographies: side stories a player starts in a window of the client (Ctrl+L), one at a time. The button there also hands out the first quest. Every one can be
/// played again, the reward comes only the first time. What each one needs and gives comes from the client, see Content.Biographies.cs.
/// </summary>
static class Biographies
{
    /// <summary>Steps are all of its quests in order, also those the server does not have. Before are the biographies, Quests the quests one needs first.</summary>
    public sealed record Biography(string Title, int Level, int Vocations, int[] Quests, int[] Before, int[] Steps, long Exp, long Money, Crafting.Need[] Items, Reputations.Gain[] Reputation)
    {
        [System.Text.Json.Serialization.JsonIgnore] public int[] Playable { get; init; } = [];
        /// <summary>The reputation it asks for, levels as the client's tables count them.</summary>
        public Reputations.Need[] Needs { get; init; } = [];
        /// <summary>The collections it asks for, all of them.</summary>
        public int[] Collections { get; init; } = [];
        /// <summary>The achievement it asks for, 0 for none.</summary>
        public int Achievement { get; init; }
    }

    // To the client
    public const int All = 87, Changed = 335, Unlocked = 152, Started = 226, Ended = 488, Stopped = 419, Daily = 730, QuestStopped = 372, QuestDone = 231;
    // From the client
    public const int Start = 490, Stop = 228;

    public static readonly SortedDictionary<int, Biography> List;
    static readonly Dictionary<int, int> ByStep;

    static Biographies()
    {
        List = Content.Load<SortedDictionary<int, Biography>>("biographies.json");
        foreach (var (id, b) in List.ToArray()) List[id] = b with { Playable = [.. b.Steps.Where(CloudriseReborn.Quests.All.ContainsKey)] };
        ByStep = List.SelectMany(b => b.Value.Playable.Select(q => (q, b.Key))).DistinctBy(x => x.q).ToDictionary(x => x.q, x => x.Key);
    }

    /// <summary>The biography a quest belongs to, 0 for none.</summary>
    public static int Of(int quest) => ByStep.GetValueOrDefault(quest);

    // ---- what is open ----

    /// <summary>Level, class, quests and earlier biographies. For the ones of the day the client itself drops everything but level and class. The other conditions are in <see cref="Allows"/>.</summary>
    public static bool IsOpen(Quests.State s, int id, int[] today) => List.TryGetValue(id, out var b) && (id == s.Biography || s.Told.ContainsKey(id)
        || (b.Vocations & 1 << s.Vocation) != 0 && s.Level >= b.Level && (today.Contains(id) || b.Quests.All(q => s.Done.Contains(q) || !s.ForMe(CloudriseReborn.Quests.All[q])) && b.Before.All(p => !List.ContainsKey(p) || s.Told.ContainsKey(p))));

    // Three biographies name a condition in their own words, which the client cannot check. Its text is all there is, so they stand here.
    const int Sword = 35, Mourning = 45, Clouds = 49, Highland = 16; // the map 渭川塬
    const long Hour = 3_600_000;
    static readonly Dictionary<int, long> Waits = new() { [Sword] = 15 * Hour, [Mourning] = 2 * Hour, [Clouds] = 0 };

    /// <summary>
    /// Remembers the steps the own conditions count from: quest 138 handed in, biography 44 told, the map visited. For a step taken before the server noted it,
    /// the wait begins now. Returns whether something is new and has to be saved.
    /// </summary>
    public static bool Note(Quests.State s, int map, long online)
    {
        bool news = false;
        if (s.Done.Contains(138)) news |= s.Marks.TryAdd(Sword, online);
        if (s.Told.ContainsKey(44)) news |= s.Marks.TryAdd(Mourning, online);
        if (map == Highland) news |= s.Marks.TryAdd(Clouds, online);
        return news;
    }

    static bool Waited(Quests.State s, int id, long online) => !Waits.TryGetValue(id, out long wait) || s.Marks.TryGetValue(id, out long since) && online - since >= wait;

    /// <summary>Whether the achievement it asks for is checked: only one that can be earned here, without this biography or one that comes later.</summary>
    public static bool AsksFor(int id, int vocation) => List[id].Achievement is > 0 and var deed && Achievements.CanEarn(deed, vocation, q => Of(q) is var other && (other == 0 || Free(other, id)));

    /// <summary>Whether a biography can be played while another one is still shut. Those with an achievement in front of them do not count, so no two can wait for each other.</summary>
    static bool Free(int id, int shut) => id != shut && List[id].Achievement == 0 && List[id].Before.All(p => !List.ContainsKey(p) || Free(p, shut));

    /// <summary>
    /// Reputation, the friendship with the masters, collections, achievements and the own conditions. What runs or was played to the end stays open. Reputation and achievements
    /// count only where the server can give them, otherwise the biography could never open.
    /// </summary>
    public static bool Allows(Quests.State s, Bag? bag, long online, int id, int[] today, Func<int, bool> owns, Func<int, bool> has) => id == s.Biography || s.Told.ContainsKey(id)
        || Waited(s, id, online) && (today.Contains(id) // the client asks for none of these then
            || List[id].Needs.All(n => !Reputations.CanEarn(n) || s.Standing.Meets(n)) && (bag is null ? !Friendship.Data.Needs.ContainsKey(id) : Friendship.Meets(bag, s, id)) && List[id].Collections.All(owns)
                && (!AsksFor(id, s.Vocation) || has(List[id].Achievement)));

    static long Online(Connection c) => c.Online?.At(Environment.TickCount64) ?? 0;

    static bool Open(Connection c, Quests.State s, int id, int[] today) => IsOpen(s, id, today) && Allows(s, c.Items, Online(c), id, today, x => Game.HasCollection(c, x), x => c.Deeds?.Has(x) == true);

    /// <summary>As the client reads it: 1 open, 2 played to the end, and above that how many times.</summary>
    static long StateOf(Connection c, Quests.State s, int id, int[] today) => (Open(c, s, id, today) ? 1L : 0L) | (s.Told.TryGetValue(id, out int times) ? 2L | (long)times << 32 : 0L);

    /// <summary>The client names up to three conditions of its own for each, one bit says that it is met.</summary>
    static long OwnConditions(Connection c, Quests.State s, int id) => id == s.Biography || s.Told.ContainsKey(id) || Waited(s, id, Online(c)) ? 7 : 6;

    /// <summary>Whether a wait the client was told about has ended since.</summary>
    public static bool IsDue(Connection c, Quests.State s) => s.Unmet.Any(id => OwnConditions(c, s, id) == 7);

    // ---- three of the day ----

    // The weekly task 以文入道, by the number of its quest. Each day it is about one of these groups. They stand in the client's script for the window, not in a table.
    static readonly (int Quest, int[] Biographies)[] Groups = [(4700, [56, 55, 22]), (4722, [63, 2, 3]), (4705, [53, 54, 7]), (4709, [52, 5]), (4712, [27, 30, 24]), (4713, [26, 31, 23]), (4717, [106, 29]),
        (6707, [1, 6]), (6708, [57, 59, 62]), (6709, [61, 60]), (6710, [58, 68, 64]), (4702, [33, 77, 78]), (4703, [79, 80, 81]), (6692, [86, 89, 95]), (6693, [90, 85, 87]), (6694, [82, 8, 11])];

    public const int PerWeek = 3;

    /// <summary>The group of this day, a different one every day among those this character can play. The client's own guide names the reward. Which group came when is not known.</summary>
    public static (int Quest, int[] Biographies) Today(Quests.State s, DateTime now)
    {
        var can = Groups.Select(g => (g.Quest, Biographies: g.Biographies.Where(id => List.TryGetValue(id, out var b) && b.Level <= s.Level && (b.Vocations & 1 << s.Vocation) != 0).ToArray()))
            .Where(g => g.Biographies.Length > 0).ToArray();
        return can.Length == 0 || s.Weekly.Week == Loot.Period(2, now) && s.Weekly.Count >= PerWeek || s.Weekly.Day == Loot.Period(1, now) ? (0, []) : can[Loot.Period(1, now) % can.Length];
    }

    const long DailyExp = 9800;
    static readonly Crafting.Need DailyItem = new(1 << 24 | 12022, 15);

    // ---- the run ----

    /// <summary>
    /// What the client has to see as done. While a biography is running it shows its steps by that, so a second run begins with none. A quest the server lacks counts with the one in front of it.
    /// </summary>
    static HashSet<int> Shown(Quests.State s, int id)
    {
        var b = List[id];
        if (s.Biography != id) return [.. b.Steps.Where(q => s.Done.Contains(q) || s.Told.ContainsKey(id))];
        var shown = b.Steps.Where(s.Round.Contains).ToHashSet();
        bool all = true;
        foreach (int step in b.Steps)
            if (ByStep.ContainsKey(step)) all &= shown.Contains(step) || !s.ForMe(CloudriseReborn.Quests.All[step]);
            else if (all) shown.Add(step);
        return shown;
    }

    /// <summary>All finished quests as the client has to know them.</summary>
    public static IEnumerable<int> Done(Quests.State s) => !List.TryGetValue(s.Biography, out var b) ? s.Done : s.Done.Except(b.Steps).Concat(Shown(s, s.Biography));

    /// <summary>Changes something and tells the client which steps count as done now.</summary>
    static async Task Change(Connection c, Quests.State s, int id, Action change, CancellationToken stop)
    {
        var before = Shown(s, id);
        change();
        var now = Shown(s, id);
        foreach (int q in List[id].Steps) if (before.Contains(q) != now.Contains(q)) await c.Send(stop, QuestDone, q, now.Contains(q));
    }

    /// <summary>A quest of the running biography is handed in.</summary>
    public static Task StepDone(Connection c, Quests.State s, int quest, CancellationToken stop) => Change(c, s, s.Biography, () => s.Round.Add(quest), stop);

    /// <summary>A first run goes on after what was done already, also from before there were biographies. Another one begins anew and shows its cutscenes again.</summary>
    public static void Begin(Quests.State s, int id)
    {
        s.Biography = id;
        s.Round.Clear();
        if (!s.Told.ContainsKey(id)) { s.Round.UnionWith(List[id].Playable.Where(s.Done.Contains)); return; }
        foreach (int q in List[id].Playable) foreach (var scene in Story.Of(q)) s.Seen.Remove(scene.Id);
    }

    /// <summary>Nothing left to do. Some quests are for one class only, or shut each other out.</summary>
    public static bool IsOver(Quests.State s) => List.TryGetValue(s.Biography, out var b) && !b.Playable.Any(q => s.Active.ContainsKey(q) || s.CanAccept(q));

    /// <summary>When the player has entered the world, and when a new day has begun.</summary>
    public static Task Send(Connection c, Quests.State s, CancellationToken stop)
    {
        var (quest, today) = Today(s, DateTime.Now);
        Note(s, c.Place.Map, Online(c));
        (s.Open, s.Day, s.DayQuest) = ([.. List.Keys.Where(id => Open(c, s, id, today))], (int)Loot.Period(1, DateTime.Now), quest);
        s.Unmet = [.. Waits.Keys.Where(id => List.ContainsKey(id) && OwnConditions(c, s, id) != 7)];
        var (states, limits) = (new LuaTable(), new LuaTable());
        foreach (int id in List.Keys) { states.Set((long)id, StateOf(c, s, id, today)); limits.Set((long)id, OwnConditions(c, s, id)); }
        return c.Send(stop, All, s.Biography, states, limits, quest, new LuaTable([.. today.Select(id => (object?)(long)id)]));
    }

    /// <summary>After anything that can open one: a level, a quest, another biography.</summary>
    public static async Task Refresh(Connection c, Quests.State s, CancellationToken stop)
    {
        if (s.Open is not { } open) return; // not told anything yet
        var (quest, today) = Today(s, DateTime.Now);
        if (quest != s.DayQuest) await c.Send(stop, Daily, s.DayQuest = quest, new LuaTable([.. today.Select(id => (object?)(long)id)]));
        Note(s, c.Place.Map, Online(c));
        foreach (int id in List.Keys)
            if (Open(c, s, id, today) is var now && now != open.Contains(id))
            {
                if (now) open.Add(id); else open.Remove(id);
                if (now) await c.Send(stop, Unlocked, id, StateOf(c, s, id, today));
                else await c.Send(stop, Changed, id, StateOf(c, s, id, today), OwnConditions(c, s, id));
            }
        foreach (int id in s.Unmet.Where(id => OwnConditions(c, s, id) == 7).ToArray())
        {
            s.Unmet.Remove(id);
            await c.Send(stop, Changed, id, StateOf(c, s, id, today), 7L);
        }
        await Check(c, s, stop);
    }

    public static async Task Play(Connection c, Quests.State s, int id, CancellationToken stop)
    {
        var today = Today(s, DateTime.Now).Biographies;
        if (id == s.Biography || !Open(c, s, id, today)) { c.Log($"Biography {id} cannot be started now"); return; }
        if (s.Biography != 0) await Leave(c, s, stop);
        await Change(c, s, id, () => Begin(s, id), stop);
        await c.Send(stop, Started, id, StateOf(c, s, id, today));
        c.Log($"→ Biography {id} begins");
        await Quests.Begin(c, s, stop);
        await Check(c, s, stop);
    }

    /// <summary>Given up, or another one is started instead. Quests of a first run stay done, so it goes on there. Whether the original kept them is not known.</summary>
    public static async Task Leave(Connection c, Quests.State s, CancellationToken stop)
    {
        if (!List.TryGetValue(s.Biography, out var b)) return;
        int id = s.Biography;
        foreach (int q in b.Playable)
            if (s.Active.Remove(q)) { s.Got.Remove(q); await c.Send(stop, QuestStopped, q); }
        await Change(c, s, id, () => { s.Biography = 0; s.Round.Clear(); }, stop);
        await c.Send(stop, Stopped, id, StateOf(c, s, id, Today(s, DateTime.Now).Biographies));
        await Quests.SendAcceptable(c, s, stop);
    }

    static async Task Check(Connection c, Quests.State s, CancellationToken stop)
    {
        if (!IsOver(s)) return;
        int id = s.Biography;
        var b = List[id];
        var now = DateTime.Now;
        bool daily = Today(s, now).Biographies.Contains(id);
        await Change(c, s, id, () =>
        {
            bool first = !s.Told.ContainsKey(id);
            s.Told[id] = s.Told.GetValueOrDefault(id) + 1;
            s.Biography = 0;
            s.Round.Clear();
            if (c.Items is not { } bag) return;
            if (first)
            {
                bag.Pay(Config.Now.Money(b.Money));
                bag.Gain((long)Math.Ceiling(b.Exp * Config.Now.Rates.Experience));
                foreach (var item in b.Items) bag.Give(item.Id, item.Count, item.Bound);
            }
            if (!daily) return;
            s.Weekly = ((int)Loot.Period(2, now), s.Weekly.Week == Loot.Period(2, now) ? s.Weekly.Count + 1 : 1, (int)Loot.Period(1, now));
            bag.Gain((long)Math.Ceiling(DailyExp * Config.Now.Rates.Experience));
            bag.Give(DailyItem.Id, DailyItem.Count, true);
        }, stop);
        c.Achieved.Enqueue((Activities.Biography, id));
        await c.Send(stop, Ended, id, StateOf(c, s, id, []));
        c.Log($"→ Biography {id} is over{(daily ? ", one of the day" : "")}");
        await Refresh(c, s, stop);
    }

    // ---- places without a travel point ----

    /// <summary>
    /// Some steps happen on maps nobody can travel to: memories, visions, places of the past. A script brought the player there. These have no travel point, and dungeons have a door of their own.
    /// </summary>
    public static bool IsHidden(int map) => Travel.Maps.TryGetValue(map, out var m) && m.Station == 0 && map != HomeRules.Map && !Dungeons.All.ContainsKey(map);

    /// <summary>The next thing to do in the running biography, and where. Null if that is not known.</summary>
    public static (int Quest, Place At, double Off)? Next(Quests.State s)
    {
        if (!List.TryGetValue(s.Biography, out var b)) return null;
        foreach (int id in b.Playable) if (StepOf(s, id) is var (at, off)) return (id, at, off);
        return null;
    }

    /// <summary>The next thing to do for one quest, and where. Null if there is nothing to do or the place is not known.</summary>
    public static (Place At, double Off)? StepOf(Quests.State s, int id)
    {
        const double Foe = 1200, Friend = 300;
        var q = Quests.All[id];
        if (s.Active.TryGetValue(id, out int status))
        {
            if (status == Quests.Ready) return On(Quests.On(q.SubmitMap), q.SubmitMap, [q.SubmitNpc]) is { } end ? (end, Friend) : null;
            foreach (var (i, g) in q.Goals.Index())
            {
                if (s.Has(id, i)) continue;
                if (g.Tids.Length == 0) { if (g.Place is { } p) return (new(g.Map, p[0], p[1], p[2], 0), 0); }
                else if (On(g.Hunt ? Quests.Enemies.GetValueOrDefault(g.Map, []) : Quests.On(g.Map), g.Map, g.Tids) is { } at) return (at, g.Hunt ? Foe : Friend);
            }
        }
        else if (q.AcceptNpc != 0 && s.CanAccept(id) && On(Quests.On(q.Map), q.Map, [q.AcceptNpc]) is { } giver) return (giver, Friend);
        return null;
        static Place? On(Quests.Npc[] all, int map, int[] tids) => all.FirstOrDefault(n => tids.Contains(n.Tid)) is { } n ? new(map, n.X, n.Y, n.Z, 0) : null;
    }

    /// <summary>On known ground, about as far away as it says, and looking there.</summary>
    public static Place Beside(Place at, double off)
    {
        if (off == 0) return at;
        var (x, y, z) = Floor.Around(at.Map, at.X, at.Y, at.Z, off * 1.5).OrderBy(p => Math.Abs(Math.Sqrt(Math.Pow(p.X - at.X, 2) + Math.Pow(p.Y - at.Y, 2)) - off))
            .Select(p => ((double)p.X, (double)p.Y, (double)p.Z)).FirstOrDefault((at.X + 100, at.Y, at.Z));
        return at with { X = x, Y = y, Z = z, Face = (Math.Atan2(at.Y - y, at.X - x) * 180 / Math.PI + 360) % 360 };
    }
}
