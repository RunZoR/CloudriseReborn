namespace CloudriseReborn;

/// <summary>The cutscenes that belong to quests, see Content.Scenes.cs for where they come from.</summary>
static class Story
{
    /// <summary>One cutscene with its name for each body. It belongs to any one of these quests. Place: where it happens, if known. Lands: where the player comes down who arrives in it.</summary>
    public sealed record Scene(int Id, string Male, string Female, string Small, int[] Quests, int Vocations, int[] Maps, int Length, float[]? Place, float[]? Lands)
    {
        public string For(long body) => body == 3 ? Small : body == 2 ? Female : Male;
    }

    /// <summary>A cutscene of a dungeon: its name for each body, and its length in milliseconds.</summary>
    public sealed record Film(string Male, string Female, string Small, int Length)
    {
        public string For(long body) => body == 3 ? Small : body == 2 ? Female : Male;
    }

    public sealed record File(Scene[] Scenes, SortedDictionary<string, Film> Films);

    static readonly File Read = Content.Load<File>("story.json");
    public static readonly Scene[] All = Read.Scenes;
    public static readonly SortedDictionary<string, Film> Films = Read.Films;
    static readonly ILookup<int, Scene> ByQuest = All.SelectMany(s => s.Quests.Select(q => (q, s))).ToLookup(x => x.q, x => x.s);

    public static IEnumerable<Scene> Of(int quest) => ByQuest[quest];

    /// <summary>Quests that end with a journey, and the map it leads to. Their cutscene shows the departure, so it only plays when the quest is handed in.</summary>
    public static readonly Dictionary<int, int> Journeys = new() { [2956] = 1, [943] = 14 };

    /// <summary>Where the journey after a quest ends: where the next scene sets the player down, or at the travel point of the map. Map 1 has none.</summary>
    public static Place? JourneyOf(int quest) => !Journeys.TryGetValue(quest, out int map) ? null
        : All.FirstOrDefault(s => s.Lands is not null && s.Maps.Contains(map))?.Lands is { } at ? new(map, at[0], at[1], at[2], at[3]) : Travel.Command($"!map {map}", 0);

    static readonly int[] HiddenGivers = [.. Quests.All.Where(q => IsMain(q.Key) && q.Value.AcceptNpc != 0 && Biographies.IsHidden(q.Value.Map)).Select(q => q.Key)];

    static bool IsMain(int quest) => Quests.All.TryGetValue(quest, out var q) && q.Main && Biographies.Of(quest) == 0;

    /// <summary>The next steps of the main story that are on maps without a travel point. A script of the original brought the player there. What comes last in the story is first.</summary>
    public static (int Quest, Place At, double Off)[] Hidden(Quests.State s) =>
        [.. s.Active.Keys.Where(IsMain).Concat(HiddenGivers.Where(s.CanAccept)).Distinct()
            .Select(id => (Quest: id, Step: Biographies.StepOf(s, id))).Where(x => x.Step is var (at, _) && Biographies.IsHidden(at.Map))
            .OrderByDescending(x => Quests.All[x.Quest].Level).ThenByDescending(x => x.Quest).Select(x => (x.Quest, x.Step!.Value.At, x.Step.Value.Off))];

    /// <summary>
    /// What leads back to such a map after the player has left it, by map and number. The texts of the quests name them: three cores one touches, a stone to meditate at, and the master one plays for.
    /// </summary>
    public static readonly Dictionary<(int Map, int Tid), int> Gates = new() { [(17, 4262)] = 1019, [(17, 4274)] = 1030, [(17, 4280)] = 1031, [(3002, 4705)] = 2001, [(3003, 3343)] = 2001 };

    const double Reach = 4000; // how close one has to be to what happens

    /// <summary>
    /// The scene whose turn it is, and the quest it is for. The client does not say when each one played. Our rule: as soon as everything the quest asks for is done
    /// and the player is where it happens, for a quest that leads to that place on arriving there, and at the latest when the quest is handed in.
    /// </summary>
    public static (Scene Scene, int Quest)? Due(Quests.State s, Place at)
    {
        foreach (int id in s.Finished) if (Of(id).FirstOrDefault() is { } last) return (last, id);
        // Whoever left during the scene of a journey, or was here before there was one, still has to get to the next map. Not once the story has gone on there.
        foreach (int id in Journeys.Keys)
            if (s.Done.Contains(id) && !Quests.All.Any(q => q.Value.Pre.Contains(id) && s.Done.Contains(q.Key)) && Of(id).FirstOrDefault() is { } missed) return (missed, id);
        foreach (int id in s.Active.Keys)
            if (!Journeys.ContainsKey(id) && Quests.All.TryGetValue(id, out var q))
                foreach (var scene in Of(id))
                {
                    bool ready = s.Active[id] == Quests.Ready;
                    if (scene.Lands is not null) return (scene, id);
                    if (scene.Place is not { } place) { if (ready && (q.Goals.Length > 0 || q.AcceptNpc == q.SubmitNpc && q.AcceptNpc != 0)) return (scene, id); continue; }
                    if (Far(place, at) <= Reach && (ready || q.Goals.Index().Any(g => g.Item.Tids.Length == 0 && s.Has(id, g.Index) && g.Item.Place is { } goal && g.Item.Map == at.Map && Far(goal, at) <= Reach))) return (scene, id);
                }
        return null;

        IEnumerable<Scene> Of(int id) => ByQuest[id].Where(x => !s.Seen.Contains(x.Id) && x.Maps.Contains(at.Map) && (x.Vocations & 1 << s.Vocation) != 0);
    }

    static double Far(float[] a, Place b) => Math.Sqrt(Math.Pow(a[0] - b.X, 2) + Math.Pow(a[1] - b.Y, 2) + Math.Pow(a[2] - b.Z, 2));
}
