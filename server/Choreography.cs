using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace CloudriseReborn;

/// <summary>
/// The course of a boss fight as a file: after how many seconds comes which skill, when does a phase begin, who is called for help.
/// One file for each boss in data/bosses, and those that come with the server in the folder bosses next to data: the own ones come first.
/// They are read again as soon as they change, so the server keeps running while somebody rebuilds a fight.
/// A boss without a file fights as described in <see cref="Fight"/>.
/// </summary>
static class Choreography
{
    /// <summary>Modes: the difficulties this file is for, none for all of them.</summary>
    public sealed record Plan(int Boss, string Name, Phase[] Phases) { public int[] Modes { get; init; } = []; public string Note { get; init; } = "";
        /// <summary>The bodies the boss has in this fight, by name, and the one it begins with. Without any it keeps its own.</summary>
        public Dictionary<string, Form> Forms { get; init; } = [];
        public string Start { get; init; } = "";
        /// <summary>The music of the fight, the name of a sound ("event:/bgm/…"). !music lists the ones the client's files name.</summary>
        public string Music { get; init; } = "";
        /// <summary>The skill it uses between the steps, instead of the one its body usually has, and how far from its target it stands for that. 100 is a metre, 0 close by.</summary>
        public int Basic { get; init; }
        public double Distance { get; init; }
        /// <summary>The usual attacks that follow the first one in turn.</summary>
        public int[] Combo { get; init; } = [];
        /// <summary>It does not leave its place. Far: the skill it uses when nobody is close enough for the usual one.</summary>
        public bool Stays { get; init; }
        public int Far { get; init; }
        /// <summary>What the programs of the client call this boss ("feishou"). The scripts of the original server gave these names, and some skills do nothing until they find it.</summary>
        public string[] Names { get; init; } = [];
        /// <summary>What the scripts of the place had written down about the boss, by its name in the programs. Only for what no program sets itself.</summary>
        public Dictionary<string, double> Values { get; init; } = [];
        /// <summary>How much of its usual damage a skill, buff or projectile of this fight does, by its number. For blows whose remedy the server does not have yet.</summary>
        public Dictionary<int, double> Strengths { get; init; } = [];
    }

    /// <summary>
    /// A body: model, weapon in the right hand, the set of moves (monster_action), a buff the client's scripts look for while it lasts, and the usual attack.
    /// All of it stands in the client's scripts of the skills that change the body.
    /// </summary>
    public sealed record Form(string Model)
    {
        public string Weapon { get; init; } = "";
        public int Moves { get; init; }
        public int Buff { get; init; }
        public int Basic { get; init; }
        public Rider? Rider { get; init; }
    }
    /// <summary>Somebody who sits on it: the NPC, its set of moves and how it sits (model_binds).</summary>
    public sealed record Rider(int Npc, int Bind) { public int Moves { get; init; } public string Model { get; init; } = ""; }

    /// <summary>
    /// A phase ends at a share of health in percent, after some seconds, or when all helpers are defeated, whatever comes first. Then the phase
    /// called Next begins, without a name the following one. Without an end it is the last.
    /// </summary>
    public sealed record Phase(string Name, Step[] Steps)
    {
        public double? UntilHealth { get; init; }
        public double? UntilSeconds { get; init; }
        public bool UntilHelpersGone { get; init; }
        public string Next { get; init; } = "";
        /// <summary>The boss takes no damage in this phase.</summary>
        public bool Immune { get; init; }
        /// <summary>Other music from this phase on, until a later phase names some.</summary>
        public string Music { get; init; } = "";
        /// <summary>The boss stands and watches: it only does its steps, while others fight for it.</summary>
        public bool Waits { get; init; }
        /// <summary>Other usual attacks in this phase.</summary>
        public int Basic { get; init; }
        public int[] Combo { get; init; } = [];
        public string Note { get; init; } = "";
    }

    /// <summary>At: seconds after the phase began. Every: again after so many seconds. A skill, helpers, another body, a buff for the boss or a line it says.</summary>
    public sealed record Step(double At)
    {
        public double Every { get; init; }
        public int Skill { get; init; }
        /// <summary>The skill runs beside what the boss does, without a move of its own: something appears on the ground, or falls from the sky.</summary>
        public bool Aside { get; init; }
        /// <summary>A single effect of the client's tables, for those the skills do not start themselves.</summary>
        public int Effect { get; init; }
        /// <summary>tank (whom the boss goes for), random, far or near.</summary>
        public string Target { get; init; } = "tank";
        /// <summary>The NPC to call, how many, and how far from the place of the boss (100 is a metre).</summary>
        public int Spawn { get; init; }
        public int Count { get; init; } = 1;
        public double Distance { get; init; } = 800;
        /// <summary>How much health each of them has, in percent of the boss, for those who fight in his place. They hit a good half as hard as he does. 0: they are ordinary enemies.</summary>
        public double Health { get; init; }
        /// <summary>What the programs call the helpers. A # in it stands for the number of each: "shitouren#" is shitouren1, shitouren2 and so on.</summary>
        public string Named { get; init; } = "";
        /// <summary>Helpers only come while not more than so many are left.</summary>
        public int? IfAtMost { get; init; }
        /// <summary>The skill whose own program calls them. Then the step only counts as long as the programs of the enemies do not run.</summary>
        public int By { get; init; }
        /// <summary>From when to when after the start of the skill the boss rushes to its target, in seconds.</summary>
        public double[]? Rush { get; init; }
        /// <summary>It leaps away from the target instead.</summary>
        public bool Away { get; init; }
        /// <summary>Whoever stuns or silences the boss while it prepares the skill stops it.</summary>
        public bool Breakable { get; init; }
        /// <summary>How much of its usual damage the skill does, 0 if it is only seen.</summary>
        public double Damage { get; init; } = 1;
        public string Form { get; init; } = "";
        public int Buff { get; init; }
        /// <summary>A buff for every player of the fight, such as one that gives them a button of its own. It lasts as long as Lasts says.</summary>
        public int Gives { get; init; }
        /// <summary>Buffs of the boss that end now. Some skills begin a part of the fight with one that has no end of its own.</summary>
        public int[] Ends { get; init; } = [];
        /// <summary>How long the buff lasts in seconds, or how long the boss is busy with the skill once it is prepared. 0 for as long as the table says, with a skill at most 8.</summary>
        public double Lasts { get; init; }
        /// <summary>What the boss says: the name of a sound ("event:/voice/boss/…"), then the client's own files know the words, or the words, then they know the sound.</summary>
        public string Say { get; init; } = "";
        /// <summary>The sound for a line whose words the client does not connect with one.</summary>
        public string Voice { get; init; } = "";
        /// <summary>A large line in the middle of the screen for everybody there, in words of your own. Color: red, yellow or green.</summary>
        public string Warn { get; init; } = "";
        public string Color { get; init; } = "red";
        public string Note { get; init; } = "";
    }

    static readonly JsonSerializerOptions Format = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase, UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow, RespectRequiredConstructorParameters = true, RespectNullableAnnotations = true,
        ReadCommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };
    static readonly string[] Targets = ["tank", "random", "far", "near"], Colors = ["red", "yellow", "green"];

    /// <summary>Reads a file. What is wrong with it is said in the exception.</summary>
    public static Plan Read(string json)
    {
        var plan = JsonSerializer.Deserialize<Plan>(json, Format) ?? throw new InvalidDataException("the file is empty");
        void Check(bool fine, string wrong) { if (!fine) throw new InvalidDataException(wrong); }
        Check(plan.Phases.Length > 0, "there is no phase");
        Check(plan.Start == "" || plan.Forms.ContainsKey(plan.Start), $"there is no form \"{plan.Start}\" to start with");
        Check(plan is { Basic: >= 0, Far: >= 0, Distance: >= 0 and <= 3000 }, "basic and far are numbers of skills, distance at most 3000");
        Check(plan.Combo.All(c => c > 0) && (plan.Combo.Length == 0 || plan.Basic > 0), "combo names the usual attacks after basic");
        Check(plan.Names.All(n => n is { Length: > 0 and <= 60 }), "names are what the programs call the boss");
        Check(plan.Strengths.All(x => x is { Key: > 0, Value: >= 0 and <= 100 }), "strengths are numbers of skills, buffs or projectiles with a factor between 0 and 100");
        Check(plan.Forms.Values.All(x => x.Model != "" && x.Rider is null or { Npc: > 0, Bind: > 0 }), "a form needs a model, and its rider an NPC and a bind");
        Check(plan.Phases.Select(p => p.Name).Distinct().Count() == plan.Phases.Length, "two phases have the same name");
        Check(plan.Phases.Select(p => p.Music).Append(plan.Music).All(m => m == "" || IsMusic(m)), "music is the name of a sound, such as \"event:/bgm/…\"");
        foreach (var p in plan.Phases)
        {
            string at = $"phase \"{p.Name}\": ";
            Check(p.Next == "" || plan.Phases.Any(o => o.Name == p.Next), at + $"there is no phase \"{p.Next}\" to go on with");
            Check(p.UntilHealth is null or (> 0 and < 100), at + "untilHealth is a percentage between 0 and 100");
            Check(p.UntilSeconds is null or > 0, at + "untilSeconds has to be more than 0");
            Check(p.Basic >= 0 && p.Combo.All(c => c > 0) && (p.Combo.Length == 0 || p.Basic > 0), at + "combo names the usual attacks after basic");
            Check(!p.UntilHelpersGone || p.Steps.Any(s => s.Spawn != 0), at + "it waits for helpers, but nobody is called");
            Check(!p.Immune || p.UntilSeconds is not null || p.UntilHelpersGone, at + "it would never end: the boss is immune, so it needs untilSeconds or untilHelpersGone");
            foreach (var s in p.Steps)
            {
                Check(s.At >= 0 && s.Every is 0 or >= 1, at + "a step starts at 0 or later and comes again after 1 second at the earliest");
                Check(s.By == 0 || s.By > 0 && s.Spawn > 0, at + "by is the skill that calls the helpers, so it needs spawn");
                Check(!s.Aside || s.Skill > 0, at + "aside needs a skill");
                Check(s.Named == "" || s.Spawn > 0 && s.Named.Length <= 60, at + "named is for helpers, so it needs spawn");
                Check(s is { Skill: >= 0, Spawn: >= 0, Buff: >= 0, Effect: >= 0, Gives: >= 0 } && !(s.Skill > 0 && s.Spawn > 0) && (s.Skill > 0 || s.Spawn > 0 || s.Buff > 0 || s.Gives > 0 || s.Ends.Length > 0 || s.Effect > 0 || s.Form != "" || s.Say != "" || s.Voice != "" || s.Warn != "") && (s.Voice == "" || s.Voice.StartsWith("event:/")), at + $"the step at {s.At} needs a skill, a spawn, a form, a buff or something to say, and not a skill and a spawn at once");
                Check(s.Ends.All(b => b > 0), at + "ends lists the numbers of buffs");
                Check(s.Form == "" || plan.Forms.ContainsKey(s.Form), at + $"there is no form \"{s.Form}\"");
                Check(s.Rush is null || s.Skill > 0 && s.Rush is [>= 0, <= 12] && s.Rush[0] < s.Rush[1], at + "rush needs a skill and two times, such as [1.5, 2.8]");
                Check(s.Damage is >= 0 and <= 100 && s.Lasts is >= 0 and <= 3600 && s.Say.Length <= 300 && s.IfAtMost is null or >= 0, at + "damage is between 0 and 100, lasts is at most 3600 seconds, a line at most 300 characters long");
                Check(s.Warn.Length <= 200 && Colors.Contains(s.Color), at + $"a warning is at most 200 characters long, its color is {string.Join(", ", Colors)}");
                Check(Targets.Contains(s.Target), at + $"\"{s.Target}\" is no target, there are {string.Join(", ", Targets)}");
                Check(s.Count is >= 1 and <= 40 && s.Distance is >= 0 and <= 3000 && s.Health is >= 0 and <= 100, at + "at most 40 helpers, at most 3000 away, each with at most 100 percent of the health of the boss");
            }
        }
        return plan;
    }

    public static bool IsMusic(string name) => name.Length is > 7 and <= 200 && name.StartsWith("event:/", StringComparison.Ordinal) && !name.Any(char.IsControl);

    static readonly Lock Gate = new();
    static string _dir = "", _shipped = "";
    static readonly Dictionary<string, (DateTime Changed, Plan? Plan)> Files = [];
    static long _looked = long.MinValue;

    public static void Open(string dataDir)
    {
        lock (Gate)
        {
            _dir = Path.Combine(dataDir, "bosses");
            _shipped = Path.Combine(Path.GetDirectoryName(Path.GetFullPath(dataDir)) ?? "", "bosses");
            Files.Clear();
            _looked = long.MinValue;
        }
    }

    /// <summary>The file for a boss on this difficulty. An own one comes before one that is shipped, and one that names the difficulty before one for all.</summary>
    public static Plan? Of(int tid, int mode)
    {
        lock (Gate)
        {
            long now = Environment.TickCount64;
            if (_looked == long.MinValue || now - _looked > 2000) { _looked = now; Look(); }
            return Files.Where(f => f.Value.Plan is { } p && p.Boss == tid && (p.Modes.Length == 0 || p.Modes.Contains(mode))).OrderByDescending(f => Path.GetDirectoryName(f.Key) == _dir)
                .ThenByDescending(f => f.Value.Plan!.Modes.Length > 0).ThenBy(f => f.Key, StringComparer.Ordinal).Select(f => f.Value.Plan).FirstOrDefault();
        }
    }

    /// <summary>What all the files name, by the kind of the table. Some of it only the lost scripts of the original server used, so the export has to look for it on purpose.</summary>
    public static (string Kind, int Id)[] Named()
    {
        lock (Gate)
        {
            Look();
            var plans = Files.Values.Select(f => f.Plan).OfType<Plan>().ToArray();
            var steps = plans.SelectMany(p => p.Phases).SelectMany(p => p.Steps).ToArray();
            int[] skills = [.. plans.SelectMany(p => (int[])[p.Basic, p.Far, .. p.Combo]), .. plans.SelectMany(p => p.Phases).SelectMany(p => (int[])[p.Basic, .. p.Combo]), .. steps.Select(s => s.Skill)];
            return [.. skills.Select(id => ("skill", id)).Concat(steps.Select(s => ("effect", s.Effect))).Concat(steps.SelectMany(s => (int[])[s.Buff, s.Gives, .. s.Ends]).Select(id => ("buff", id))).Where(n => n.Item2 > 0).Distinct()];
        }
    }

    static void Look()
    {
        bool first = Files.Count == 0;
        string[] there = [.. new[] { _dir, _shipped }.Where(Directory.Exists).SelectMany(d => Directory.GetFiles(d, "*.json"))];
        foreach (var gone in Files.Keys.Except(there).ToArray()) Files.Remove(gone);
        foreach (var file in there)
        {
            var changed = File.GetLastWriteTimeUtc(file);
            if (Files.TryGetValue(file, out var known) && known.Changed == changed || new FileInfo(file).Length == 0) continue; // where nothing can be deleted, empty means gone
            try
            {
                var plan = Read(File.ReadAllText(file));
                Files[file] = (changed, plan);
                if (!first) Program.Log($"Boss {plan.Boss} {plan.Name}: {plan.Phases.Length} phases from {Path.GetFileName(file)}");
            }
            catch (Exception e) when (e is JsonException or InvalidDataException or IOException or UnauthorizedAccessException)
            {
                Files[file] = (changed, known.Plan); // what worked before stays
                Program.Log($"{Path.GetFileName(file)} is not used: {e.Message}");
            }
        }
        if (first && Files.Count > 0) Program.Log($"{Files.Values.Count(f => f.Plan is not null)} boss encounters from files");
    }

    /// <summary>One fight along a plan. It only decides what is due, <see cref="Fight"/> does it.</summary>
    public sealed class Run(Plan plan, long now)
    {
        public readonly Plan Plan = plan;
        public readonly long Began = now;
        public Phase Phase => Plan.Phases[_phase];
        int _blows;
        /// <summary>The usual attack that is next, 0 if the file names none.</summary>
        public int Basic => Phase.Basic > 0 ? InTurn(Phase.Basic, Phase.Combo) : Plan.Basic > 0 ? InTurn(Plan.Basic, Plan.Combo) : 0;
        int InTurn(int first, int[] more) => _blows % (more.Length + 1) is > 0 and var n ? more[n - 1] : first;
        public void Struck() => _blows++;
        public long Number => _phase + 1;
        public string Music { get; private set; } = plan.Phases[0].Music is { Length: > 0 } first ? first : plan.Music;
        int _phase;
        long _since = now;
        bool _called; // helpers have come in this phase
        long[] _due = Begin(plan.Phases[0], now);

        static long[] Begin(Phase p, long now) => [.. p.Steps.Select(s => now + (long)(s.At * 1000))];

        public void Enter(int phase, long now)
        {
            (_phase, _since, _called, _blows) = (phase, now, false, 0);
            _due = Begin(Phase, now);
            if (Phase.Music != "") Music = Phase.Music;
        }

        /// <summary>Goes on to the next phase if this one is over.</summary>
        public bool Advance(double part, bool helpers, long now)
        {
            var p = Phase;
            if (!(p.UntilHealth is { } health && part * 100 <= health || p.UntilSeconds is { } seconds && now - _since >= seconds * 1000 || p.UntilHelpersGone && _called && !helpers)) return false;
            int next = p.Next != "" ? Array.FindIndex(Plan.Phases, o => o.Name == p.Next) : _phase + 1;
            if (next >= Plan.Phases.Length) return false;
            // Once around in a circle at most: a phase whose end by health has passed long ago would be over at once.
            for (int i = 0; i < Plan.Phases.Length && Plan.Phases[next] is { UntilHealth: { } passed } && part * 100 <= passed; i++)
                next = Plan.Phases[next].Next is { Length: > 0 } name ? Array.FindIndex(Plan.Phases, o => o.Name == name) : Math.Min(next + 1, Plan.Phases.Length - 1);
            Enter(next, now);
            return true;
        }

        /// <summary>For a while it cannot do anything: everything comes that much later.</summary>
        public void Hold(int ms)
        {
            _since += ms;
            for (int i = 0; i < _due.Length; i++) if (_due[i] != long.MaxValue) _due[i] += ms;
        }

        /// <summary>When the next step comes.</summary>
        public long NextAt => _due.Length == 0 ? long.MaxValue : _due.Min();

        /// <summary>The step that has waited longest, if one is due. It counts as done.</summary>
        public Step? Take(long now)
        {
            if (NextAt > now) return null;
            int i = Array.IndexOf(_due, NextAt);
            var s = Phase.Steps[i];
            // Counted from when it was due, so the times do not drift. What was missed is not made up for.
            if (s.Every <= 0) _due[i] = long.MaxValue;
            else do _due[i] += (long)(s.Every * 1000); while (_due[i] <= now);
            if (s.Spawn != 0) _called = true;
            return s;
        }
    }
}
