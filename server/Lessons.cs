using System.Text.Json;

namespace CloudriseReborn;

/// <summary>
/// The lessons of the classes, opened from the skill book (addon SkillTrain). Goals, conditions and rewards come from the client's table "lesson". How a goal is
/// counted was only on the original server: the export reads the kind of a goal from its text, see Content.Lessons.cs and docs/03-Systems/Practice.md.
/// </summary>
static class Lessons
{
    /// <summary>The client's own map for teaching. The place on it is the middle of the terrace, our own choice.</summary>
    public const int Map = 9999;
    public const float X = 0, Y = 0, Z = 5200;

    /// <summary>The kinds of goals: use a skill, interrupt, break the golden shell, withstand a blow, change to the second mastery, heal in a fight.</summary>
    public const string Use = "use", Interrupt = "interrupt", Shell = "shell", Guard = "guard", Mastery = "mastery", Rescue = "rescue";

    /// <summary>Who is there: Pengpeng, Kunkun whom one helps, a post to hit, one to heal and the big one.</summary>
    public const int Foe = 9094, Friend = 9095, Post = 1218, HealingPost = 1219, BigPost = 13960;

    /// <summary>Skills are groups of the same name, for example the parts of a combo. Every: one of each group counts as one. No skills: any skill counts.</summary>
    public sealed record Step(int Count, string Kind, int[][] Skills, bool Every, int Figure, int Figures);
    public sealed record Gift(int Item, int Count);
    public sealed record Lesson(int Id, int Vocation, int Group, int Level, int After, Step[] Steps, Gift[] Rewards);
    /// <summary>For so many finished lessons of a group: 1 for everybody of the class, 2 first mastery, 3 second mastery.</summary>
    public sealed record Prize(int Vocation, int Group, int Count, Gift[] Rewards);
    public sealed record File(Lesson[] Lessons, Prize[] Prizes, Dictionary<int, Dictionary<string, JsonElement>> Figures);

    static readonly Lazy<File> Data = new(() => Content.Load<File>("lessons.json"));
    static readonly Lazy<Dictionary<int, Lesson>> ById = new(() => Data.Value.Lessons.ToDictionary(l => l.Id));
    public static IReadOnlyCollection<Lesson> All => Data.Value.Lessons;
    public static Lesson? Of(int id) => ById.Value.GetValueOrDefault(id);
    public static Prize? PrizeOf(int vocation, int group) => Data.Value.Prizes.FirstOrDefault(p => p.Vocation == vocation && p.Group == group);

    public const int RescueHeals = 8; // so many heals save Kunkun, then Pengpeng is defeated. Our own number

    public static Place Entry => new(Map, X - 700, Y, Floor.At(Map, X - 700, Y, Z), 0);

    /// <summary>A figure for a step. Several stand side by side.</summary>
    public static Quests.Npc? Figure(int tid, int level, int index, int of) => !Data.Value.Figures.TryGetValue(tid, out var template) ? null
        : new(tid, Combat.NextUid(), X, Y + (index - (of - 1) / 2f) * 250, (float)Floor.At(Map, X, Y, Z), 180, template, level);

    /// <summary>How far one is with a goal.</summary>
    public sealed class Course(Lesson lesson)
    {
        public Lesson Lesson => lesson;
        public int Number { get; private set; } = 1;       // of the step, as the client counts
        public int Count { get; private set; }
        public bool Done => Number > lesson.Steps.Length;
        public Step Step => lesson.Steps[Number - 1];
        readonly HashSet<int> _used = [];
        long _guarded;                                      // when the last skill that protects was used

        /// <summary>Everything that happens. True: it counted.</summary>
        public bool Used(int skill, long now)
        {
            if (Done) return false;
            int group = Array.FindIndex(Step.Skills, g => g.Contains(skill));
            if (group < 0 && Step.Skills.Length > 0) return false;
            if (Step.Kind == Guard) { _guarded = now; return false; }
            if (Step.Kind is not (Use or Rescue)) return false;
            if (!Step.Every) return Add();
            _used.Add(group);
            if (_used.Count < Step.Skills.Length) return false;
            _used.Clear();
            return Add();
        }

        public const int Protects = 8000; // so long after such a skill a blow counts as withstood
        public bool Struck(long now) => !Done && Step.Kind == Guard && _guarded > 0 && now - _guarded <= Protects && Add();
        public bool Happened(string kind) => !Done && Step.Kind == kind && Add();

        bool Add()
        {
            if (Count >= Step.Count) return false;
            Count++;
            return true;
        }

        public bool Complete => !Done && Count >= Step.Count;
        public void Next() { Number++; Count = 0; _used.Clear(); _guarded = 0; }
    }
}
