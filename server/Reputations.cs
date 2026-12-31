namespace CloudriseReborn;

/// <summary>
/// What the factions think of a character. Factions, levels, the points for chapters, biographies and bounties and the list of what else gives some come from the client,
/// see Content.Reputations.cs. How many points a boss of a dungeon gives is our own estimate.
/// </summary>
static class Reputations
{
    /// <summary>Points is where the level begins, Shown the number the client writes, Versus -1 hostile, 0 neutral, 1 friendly.</summary>
    public sealed record Level(int Points, int Shown, int Versus);
    /// <summary>Most is the highest level, Vocations the classes whose own faction it is, one bit each, 0 for all others. Open: listed from the start, the rest only once there is something to show.</summary>
    public sealed record Faction(int Start, int Most, int Vocations, bool Open)
    {
        public bool IsFor(int vocation) => Vocations == 0 || (Vocations & 1 << vocation) != 0;
    }
    /// <summary>Vocation: only for this class, -1 for everybody.</summary>
    public sealed record Gain(int Faction, int Points, int Vocation = -1);
    /// <summary>The level as the client's tables count it, three above the one it shows.</summary>
    public sealed record Need(int Faction, int Level);
    /// <summary>A chapter of the main story: over once all of these quests and, if there are any, one of the others are done.</summary>
    public sealed record Chapter(int Number, int Vocations, int[] All, int[] Any, Gain[] Gains);
    /// <summary>The bosses of which dungeons count for a faction. No names: all of this size. Below is the level from which these no longer give anything, 0 for none.</summary>
    public sealed record Rule(int Faction, string[] Names, bool? Raid, int[] Grades, int Below);
    public sealed record File(Level[] Levels, SortedDictionary<int, Faction> Factions, Chapter[] Chapters, Rule[] Rules);

    static readonly File Data = Content.Load<File>("reputations.json");
    public static IReadOnlyList<Level> Levels => Data.Levels;
    public static IReadOnlyDictionary<int, Faction> Factions => Data.Factions;
    public static IReadOnlyList<Chapter> Chapters => Data.Chapters;
    public static IReadOnlyList<Rule> Rules => Data.Rules;

    /// <summary>One faction has changed. The first number is the client's list, see <see cref="World.Reputations"/>, the last one the points it writes into the chat.</summary>
    public const int Changed = 186;
    /// <summary>prop_switch: the page with the factions in the window of the collections and its entry in the menu stay away while this is not above 0.</summary>
    public const int Open = 1057;
    /// <summary>So many levels, up to the start, the client does not show as a number.</summary>
    public const int Hidden = 3;
    /// <summary>Who pays for the bounties. The client only says so in the text about this faction.</summary>
    public const int Bounties = 44;
    /// <summary>Added to the difficulty where the character remembers which bosses have counted in this period.</summary>
    public const int Remembered = 1000;

    // Estimated after the bosses of bounties (15 to 25) and of the lantern hunt (10 to 60 by difficulty), whose points the client names.
    const int PerGrade = 10, ForRaid = 10;

    /// <summary>What defeating a boss of this dungeon gives, and the level from which it no longer does.</summary>
    public static IEnumerable<(int Faction, int Points, int Below)> OfBoss(int map, int mode, int vocation)
    {
        if (!Dungeons.All.TryGetValue(map, out var dungeon) || !dungeon.Modes.TryGetValue(mode, out var m) || m.Grade == 0) yield break;
        foreach (var rules in Data.Rules.Where(r => r.Grades.Contains(m.Grade) && (r.Raid is null || r.Raid == dungeon.Raid) && (r.Names.Length == 0 || r.Names.Any(dungeon.Name.Contains))
            && Data.Factions[r.Faction].IsFor(vocation)).GroupBy(r => r.Faction))
            yield return (rules.Key, m.Grade * PerGrade + (dungeon.Raid ? ForRaid : 0), rules.Any(r => r.Below == 0) ? 0 : rules.Max(r => r.Below));
    }

    /// <summary>Whether this level can always be reached: a boss of some dungeon gives points with the faction up to it.</summary>
    public static bool CanEarn(Need need) => Data.Factions.TryGetValue(need.Faction, out var f) && need.Level <= f.Most
        && Data.Rules.Any(r => r.Faction == need.Faction && (r.Below == 0 || r.Below >= need.Level) && Dungeons.All.Values.Any(d => (r.Raid is null || r.Raid == d.Raid)
            && (r.Names.Length == 0 || r.Names.Any(d.Name.Contains)) && d.Modes.Values.Any(m => r.Grades.Contains(m.Grade))));

    public sealed class State(int vocation)
    {
        const int OfChapter = 0, OfBiography = 1;
        readonly SortedDictionary<int, int> _points = [];
        readonly SortedSet<(int Kind, int Id)> _paid = [];
        /// <summary>Whether the client has its list already. Before that it cannot take a change. Not saved.</summary>
        public bool Told;

        public int PointsOf(int faction) => _points.TryGetValue(faction, out int p) ? p : Data.Factions.GetValueOrDefault(faction)?.Start ?? 0;
        /// <summary>The level as the client's tables count it: 3 at the start.</summary>
        public int LevelOf(int faction) => PointsOf(faction) is var p ? Data.Levels.Count(l => l.Points <= p) : 0;
        public bool Meets(Need need) => LevelOf(need.Faction) >= need.Level;

        /// <summary>Returns how much was really added.</summary>
        public int Add(int faction, int points, int below = 0)
        {
            if (points == 0 || !Data.Factions.TryGetValue(faction, out var f) || points > 0 && below > 0 && LevelOf(faction) >= below) return 0;
            int before = PointsOf(faction), after = (int)Math.Clamp((long)before + points, f.Start, Math.Max(f.Start, Data.Levels[f.Most - 1].Points));
            if (after != before) _points[faction] = after;
            return after - before;
        }

        /// <summary>Pays for chapters and biographies that are over, each one once. That also reaches what was done before there was any reputation.</summary>
        public List<(int Faction, int Points)> Settle(Quests.State s)
        {
            var won = new List<(int, int)>();
            foreach (var c in Data.Chapters)
                if ((c.Vocations & 1 << vocation) != 0 && !_paid.Contains((OfChapter, c.Number)) && c.All.All(s.Done.Contains) && (c.Any.Length == 0 || c.Any.Any(s.Done.Contains))) Pay(OfChapter, c.Number, c.Gains);
            foreach (int id in s.Told.Keys)
                if (!_paid.Contains((OfBiography, id)) && Biographies.List.TryGetValue(id, out var b)) Pay(OfBiography, id, b.Reputation);
            return won;

            void Pay(int kind, int id, Gain[] gains)
            {
                _paid.Add((kind, id));
                foreach (var g in gains)
                    if ((g.Vocation < 0 || g.Vocation == vocation) && Add(g.Faction, g.Points) is not 0 and var added) won.Add((g.Faction, added));
            }
        }

        LuaTable Row(int id, Faction f) => new LuaTable().Set("orgid", (long)id).Set("repute_val", (long)PointsOf(id)).Set("versus_val", (long)Data.Levels[Math.Max(1, LevelOf(id)) - 1].Versus)
            .Set("show", true).Set("unlock", f.IsFor(vocation) && (f.Open || PointsOf(id) != f.Start));
        public LuaTable Of(int faction) => Row(faction, Data.Factions[faction]);
        public IEnumerable<LuaTable> All() => Data.Factions.Select(f => Row(f.Key, f.Value));

        public void Load(LuaTable? t)
        {
            foreach (var x in (t?["reputations"] as LuaTable)?.Array ?? [])
                if (x is LuaTable { Array: [long id, long points] } && Data.Factions.ContainsKey((int)id)) _points[(int)id] = (int)Math.Clamp(points, 0, int.MaxValue);
            foreach (var x in (t?["reputation_paid"] as LuaTable)?.Array ?? [])
                if (x is LuaTable { Array: [long kind, long id] }) _paid.Add(((int)kind, (int)id));
        }

        public LuaTable Save(LuaTable t) => t
            .Set("reputations", new LuaTable([.. _points.Select(p => (object?)new LuaTable((long)p.Key, (long)p.Value))]))
            .Set("reputation_paid", new LuaTable([.. _paid.Select(p => (object?)new LuaTable((long)p.Kind, (long)p.Id))]));
    }
}
