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
        /// <summary>A buff that has grown as high as it can turns into another one.</summary>
        public Dictionary<int, int> Full { get; init; } = [];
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
        public string Note { get; init; } = "";
    }

    /// <summary>At: seconds after the phase began. Every: again after so many seconds. A skill, helpers, another body, a buff for the boss or a line it says.</summary>
    /// <summary>
    /// A place on the ground where something happens a moment later. In the original only the scripts of the skills knew them. All times are in seconds, At counts from the start of the skill,
    /// distances are in hundredths of a metre.
    /// </summary>
    public sealed record Zone
    {
        /// <summary>Where: under all players, the target, some at random (Count), the boss itself, or Count places spread around the place of the fight, as far away as Within says.</summary>
        public string On { get; init; } = "target";
        public int Count { get; init; } = 1;
        public double[] Within { get; init; } = [0, 1500];
        public double At { get; init; }
        /// <summary>How often this comes, and the time between.</summary>
        public int Times { get; init; } = 1;
        public double Pause { get; init; } = 1;
        /// <summary>The time from the sign to the hit. Follow: the sign is on a player, and it hits where the player is by then.</summary>
        public double After { get; init; }
        public bool Follow { get; init; }
        /// <summary>What the client shows: an effect with its size, one of its ground objects as a warning, and another one from the hit on.</summary>
        public string Sign { get; init; } = "";
        public double Size { get; init; } = 1;
        public int Shows { get; init; }
        public int Thing { get; init; }
        public double Radius { get; init; }
        /// <summary>Safe inside of this: a ring.</summary>
        public double Inner { get; init; }
        /// <summary>It stays for so long and hits again after Every.</summary>
        public double Lasts { get; init; }
        public double Every { get; init; } = 1;
        /// <summary>How hard it hits, in blows of an enemy of this level. Share: those who stand in it divide it among them.</summary>
        public double Ratio { get; init; }
        public bool Share { get; init; }
        /// <summary>The number of the effect in the client's table, for its message of the hit.</summary>
        public int Effect { get; init; }
        public int Buff { get; init; }
        public double BuffLasts { get; init; }
        public int Stacks { get; init; } = 1;
        /// <summary>Whoever is hit loses these buffs: freed.</summary>
        public int[] Frees { get; init; } = [];
        /// <summary>Lanes from the boss instead of a circle: Radius long and so wide, turned by these degrees from where it looks.</summary>
        public double Width { get; init; }
        public double[] Turns { get; init; } = [];
        /// <summary>An NPC that stands there from the sign on: destroyed in time, nothing happens. Leaves: one that appears with the hit and stays.</summary>
        public int Stands { get; init; }
        public int Leaves { get; init; }
        public string Note { get; init; } = "";
    }

    public sealed record Step(double At)
    {
        public double Every { get; init; }
        public int Skill { get; init; }
        /// <summary>tank (whom the boss goes for), random, far or near.</summary>
        public string Target { get; init; } = "tank";
        /// <summary>The NPC to call, how many, and how far from the place of the boss (100 is a metre).</summary>
        public int Spawn { get; init; }
        public int Count { get; init; } = 1;
        public double Distance { get; init; } = 800;
        /// <summary>Helpers only come while not more than so many are left.</summary>
        public int? IfAtMost { get; init; }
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
        /// <summary>How long the buff lasts in seconds, 0 for as long as its table says.</summary>
        public double Lasts { get; init; }
        /// <summary>What the boss says: the name of a sound ("event:/voice/boss/…"), then the client's own files know the words, or the words, then they know the sound.</summary>
        public string Say { get; init; } = "";
        /// <summary>A buff for whoever the skill is meant for, from the moment the boss has prepared it. For what only a script of the original gave: swallowed, held, caught.</summary>
        public int Mark { get; init; }
        /// <summary>How long that lasts in seconds, 0 for as long as its table says.</summary>
        public double MarkLasts { get; init; }
        public int MarkStacks { get; init; } = 1;
        /// <summary>Two buffs, everybody gets one of them when the skill is prepared, half of them each.</summary>
        public int[] Splits { get; init; } = [];
        /// <summary>Two buffs: whoever the skill hits loses 30 of the first, or without it gets 30 more of the second.</summary>
        public int[] Swings { get; init; } = [];
        /// <summary>How long the skill keeps the boss busy in seconds, 0 for as long as its table says.</summary>
        public double Busy { get; init; }
        /// <summary>The helpers of this kind go.</summary>
        public int Dismiss { get; init; }
        /// <summary>The helpers only stand there, to be destroyed.</summary>
        public bool Idle { get; init; }
        /// <summary>Only while a helper of this kind is left. Others who are called come out of it.</summary>
        public int While { get; init; }
        public Zone[] Zones { get; init; } = [];
        /// <summary>Helpers of this kind use the skill together with the boss, or (By) only they do.</summary>
        public int With { get; init; }
        public int By { get; init; }
        /// <summary>Whoever stands behind a helper of this kind, seen from the boss, is not hit. They break with it.</summary>
        public int Cover { get; init; }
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
    static readonly string[] Places = ["all", "target", "random", "boss", "around"];
    static readonly string[] Targets = ["tank", "random", "far", "near"], Colors = ["red", "yellow", "green"];

    /// <summary>Reads a file. What is wrong with it is said in the exception.</summary>
    public static Plan Read(string json)
    {
        var plan = JsonSerializer.Deserialize<Plan>(json, Format) ?? throw new InvalidDataException("the file is empty");
        void Check(bool fine, string wrong) { if (!fine) throw new InvalidDataException(wrong); }
        Check(plan.Phases.Length > 0, "there is no phase");
        Check(plan.Start == "" || plan.Forms.ContainsKey(plan.Start), $"there is no form \"{plan.Start}\" to start with");
        Check(plan.Basic >= 0 && plan.Distance is >= 0 and <= 3000, "basic is the number of a skill, distance at most 3000");
        Check(plan.Forms.Values.All(x => x.Model != "" && x.Rider is null or { Npc: > 0, Bind: > 0 }), "a form needs a model, and its rider an NPC and a bind");
        Check(plan.Phases.Select(p => p.Name).Distinct().Count() == plan.Phases.Length, "two phases have the same name");
        Check(plan.Phases.Select(p => p.Music).Append(plan.Music).All(m => m == "" || IsMusic(m)), "music is the name of a sound, such as \"event:/bgm/…\"");
        foreach (var p in plan.Phases)
        {
            string at = $"phase \"{p.Name}\": ";
            Check(p.Next == "" || plan.Phases.Any(o => o.Name == p.Next), at + $"there is no phase \"{p.Next}\" to go on with");
            Check(p.UntilHealth is null or (> 0 and < 100), at + "untilHealth is a percentage between 0 and 100");
            Check(p.UntilSeconds is null or > 0, at + "untilSeconds has to be more than 0");
            Check(!p.UntilHelpersGone || p.Steps.Any(s => s.Spawn != 0), at + "it waits for helpers, but nobody is called");
            Check(!p.Immune || p.UntilSeconds is not null || p.UntilHelpersGone, at + "it would never end: the boss is immune, so it needs untilSeconds or untilHelpersGone");
            foreach (var s in p.Steps)
            {
                Check(s.At >= 0 && s.Every is 0 or >= 1, at + "a step starts at 0 or later and comes again after 1 second at the earliest");
                Check(s is { Skill: >= 0, Spawn: >= 0, Buff: >= 0 } && !(s.Skill > 0 && s.Spawn > 0) && (s.Skill > 0 || s.Spawn > 0 || s.Buff > 0 || s.Form != "" || s.Say != "" || s.Voice != "" || s.Warn != "" || s.Dismiss > 0) && (s.Voice == "" || s.Voice.StartsWith("event:/")), at + $"the step at {s.At} needs a skill, a spawn, a form, a buff or something to say, and not a skill and a spawn at once");
                Check(s is { Mark: 0, MarkLasts: 0 } || s is { Mark: > 0, Skill: > 0, MarkLasts: >= 0 and <= 600 }, at + "mark is a buff for the target of a skill, markLasts at most 600 seconds");
                Check(s.Splits.Length is 0 or 2 && s.Swings.Length is 0 or 2 && s.Splits.Concat(s.Swings).All(b => b > 0) && (s is { Splits: [], Swings: [], Busy: 0 } || s.Skill > 0) && s.Busy is >= 0 and <= 120 && s.MarkStacks is >= 1 and <= 100,
                    at + "splits and swings are two buffs, they and busy belong to a skill, busy is at most 120 seconds, markStacks at most 100");
                Check(!s.Idle || s.Spawn > 0, at + "only helpers can be idle");
                foreach (int kind in new[] { s.While, s.With, s.By, s.Cover, s.Dismiss })
                    Check(kind == 0 || plan.Phases.Any(o => o.Steps.Any(h => h.Spawn == kind || h.Zones.Any(z => z.Stands == kind || z.Leaves == kind))), at + $"it waits for helper {kind}, which nobody calls");
                Check(s is { With: 0, By: 0, Cover: 0, Zones: [] } || s.Skill > 0 && (s.By == 0 || s is { With: 0, Zones: [], Rush: null, Mark: 0 }), at + "with, by, cover and zones belong to a skill, and by goes with none of the others");
                foreach (var z in s.Zones)
                {
                    string zone = at + $"a zone of the step at {s.At}: ";
                    Check(Places.Contains(z.On), zone + $"\"{z.On}\" is no place, there are {string.Join(", ", Places)}");
                    Check(z.Count is >= 1 and <= 40 && z.Within is [>= 0, <= 4000] && z.Within[0] <= z.Within[1], zone + "at most 40 places, within such as [500, 2500]");
                    Check(z.At is >= 0 and <= 60 && z.Times is >= 1 and <= 40 && z.Pause is >= 0.05 and <= 10 && z.After is >= 0 and <= 30 && z.Lasts is >= 0 and <= 60 && z.Every is >= 0.25 and <= 10, zone + "a time is out of range");
                    Check(z.Radius is > 0 and <= 5000 && z.Inner >= 0 && z.Inner < z.Radius && z.Ratio is >= 0 and <= 20 && z.Size is > 0 and <= 20, zone + "it needs a radius, ratio is at most 20, size at most 20");
                    Check(z.Sign.Length <= 100 && z is { Shows: >= 0, Thing: >= 0, Effect: >= 0, Buff: >= 0, BuffLasts: >= 0 and <= 600, Stands: >= 0, Leaves: >= 0 }, zone + "a number is out of range");
                    Check(z.Stacks is >= 1 and <= 100 && z.Frees.All(b => b > 0) && z.Width is >= 0 and <= 5000 && (z is { Width: 0, Turns: [] } || z is { Width: > 0, Inner: 0, On: "boss" }), zone + "lanes start at the boss and need a width, stacks is at most 100");
                    Check(!z.Follow || z.On is "all" or "target" or "random", zone + "only a place under a player can follow");
                }
                Check(s.Form == "" || plan.Forms.ContainsKey(s.Form), at + $"there is no form \"{s.Form}\"");
                Check(s.Rush is null || s.Skill > 0 && s.Rush is [>= 0, <= 12] && s.Rush[0] < s.Rush[1], at + "rush needs a skill and two times, such as [1.5, 2.8]");
                Check(s.Damage is >= 0 and <= 100 && s.Lasts is >= 0 and <= 3600 && s.Say.Length <= 300 && s.IfAtMost is null or >= 0, at + "damage is between 0 and 100, lasts is at most 3600 seconds, a line at most 300 characters long");
                Check(s.Warn.Length <= 200 && Colors.Contains(s.Color), at + $"a warning is at most 200 characters long, its color is {string.Join(", ", Colors)}");
                Check(Targets.Contains(s.Target), at + $"\"{s.Target}\" is no target, there are {string.Join(", ", Targets)}");
                Check(s.Count is >= 1 and <= 40 && s.Distance is >= 0 and <= 3000, at + "at most 40 helpers, at most 3000 away");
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

    static void Look()
    {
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
                Program.Log($"Boss {plan.Boss} {plan.Name}: {plan.Phases.Length} phases from {Path.GetFileName(file)}");
            }
            catch (Exception e) when (e is JsonException or InvalidDataException or IOException or UnauthorizedAccessException)
            {
                Files[file] = (changed, known.Plan); // what worked before stays
                Program.Log($"{Path.GetFileName(file)} is not used: {e.Message}");
            }
        }
    }

    /// <summary>One fight along a plan. It only decides what is due, <see cref="Fight"/> does it.</summary>
    public sealed class Run(Plan plan, long now)
    {
        public readonly Plan Plan = plan;
        public readonly long Began = now;
        public Phase Phase => Plan.Phases[_phase];
        public string Music { get; private set; } = plan.Phases[0].Music is { Length: > 0 } first ? first : plan.Music;
        int _phase;
        long _since = now;
        bool _called; // helpers have come in this phase
        long[] _due = Begin(plan.Phases[0], now);

        static long[] Begin(Phase p, long now) => [.. p.Steps.Select(s => now + (long)(s.At * 1000))];

        public void Enter(int phase, long now)
        {
            (_phase, _since, _called) = (phase, now, false);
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
