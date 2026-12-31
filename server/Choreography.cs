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
        public Cold? Cold { get; init; }
        public Moods? Moods { get; init; }
        public Guard? Guard { get; init; }
        public Rifts? Rifts { get; init; }
        public Jail? Jail { get; init; }
        public Near? Near { get; init; }
        /// <summary>As long as it has this buff nobody can stop its skills.</summary>
        public int Steady { get; init; }
        /// <summary>Buffs one can shake off: so many stacks go while somebody is in the air, twice a second at most.</summary>
        public Dictionary<int, int> Shakes { get; init; } = [];
        /// <summary>Wounds that do not close by themselves: they lose one stack each time their bearer is in full health.</summary>
        public int[] Wounds { get; init; } = [];
        /// <summary>It never leaves its place.</summary>
        public bool Rooted { get; init; }
        /// <summary>With its shell broken the boss does this instead of falling: it lies there as long as the skill is prepared, then its hits come.</summary>
        public int Rises { get; init; }
    }

    /// <summary>The boss fights on several places, each [x, y, z, face], the first is where it begins. A step with Rift takes it to another one. Doors are the rifts, "0_1" stands on place 0 and leads to 1. Npc is what such a rift looks like.</summary>
    public sealed record Rifts(int Npc, double[][] Places, Dictionary<string, double[]> Doors)
    {
        /// <summary>What going through costs, and its effect and buffs with their milliseconds.</summary>
        public double Hurt { get; init; } = 0.2;
        public int Effect { get; init; }
        public Dictionary<int, int> Shocks { get; init; } = [];
        /// <summary>What comes out of a rift if somebody stays beside it, and the buff that counts the seconds.</summary>
        public int Lures { get; init; }
        public int Lured { get; init; }
    }

    /// <summary>It is cold here. Buff counts the warmth of everybody, Frozen is for those without any. Fire is the helper to warm oneself at, as long as it has the buff Burning. Shatters: a hit kills whoever is frozen.</summary>
    public sealed record Cold(int Buff, int Frozen) { public int Fire { get; init; } public int Burning { get; init; } public bool Shatters { get; init; } }

    /// <summary>Buffs for what players feel. A step with Drains takes them all, and Others too, and the boss gets Strength for it.</summary>
    public sealed record Moods(int Joy, int Worry, int Strength) { public int[] Others { get; init; } = []; internal int[] All => [Joy, Worry, .. Others]; }

    /// <summary>A step with Jails locks up everybody who has the buff From times: Holds is what they have in there, Npc the prison somebody has to destroy.</summary>
    public sealed record Jail(int Buff, int From, int Holds, int Npc);

    /// <summary>Those it fights along with. The boss gets the buff each second one of them is so close, and what mends it mends them too.</summary>
    public sealed record Near(int[] Npcs, int Buff) { public double Reach { get; init; } = 400; }

    /// <summary>The boss prepares this skill once its golden shell is gone, behind a shield of so many percent of its health. Broken in time it falls, otherwise the skill hits and the shell is whole again.</summary>
    public sealed record Guard(int Skill, int Buff, double Health) { public double Damage { get; init; } = 1; public int Cools { get; init; } public string Warn { get; init; } = ""; }

    /// <summary>While it prepares a skill the boss waits for a blow: from when on, for how many seconds, the buff it has meanwhile and the one it gets when a player strikes it. Steps with AfterBlow follow then.</summary>
    public sealed record Parry(int Buff, double From, double Lasts) { public int Struck { get; init; } }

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
    /// <summary>The boss hides. The phase ends when a helper of this kind falls so close to it, wherever it falls it does Blast.</summary>
    public sealed record Found(int Npc, double Reach) { public Zone? Blast { get; init; } }

    /// <summary>It is dark: each second everybody gets one more of the buff, except close to one of these helpers or to where one of Souls was set free. There it goes, and with the phase as well. Sign is the light at such a place.</summary>
    public sealed record Gloom(int Buff, int[] Npcs) { public int Souls { get; init; } public double Reach { get; init; } = 500; public string Sign { get; init; } = ""; }

    /// <summary>What is left of these helpers goes around the boss: so far away, so many degrees in a second and for so long. Each keeps off attacks from an eighth of the circle, and Wind is what it does to those out there. Then they go.</summary>
    public sealed record Ring(int Npc, double Far, double Speed, double Lasts, Zone Wind) { public int Buff { get; init; } }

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
        public Found? Found { get; init; }
        public Gloom? Gloom { get; init; }
        /// <summary>Buffs of the boss that last as long as the phase.</summary>
        public int[] Wears { get; init; } = [];
        /// <summary>The boss stands still and only does its steps.</summary>
        public bool Quiet { get; init; }
        /// <summary>How much of the damage it takes in this phase, 1 is all of it.</summary>
        public double Taken { get; init; } = 1;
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
        /// <summary>Where: under all players, the target, some at random (Count), the boss itself, between a pair of players (a lane through both, as long as Radius), or Count places spread around the place of the fight, as far away as Within says.</summary>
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
        /// <summary>Whoever stands there is taken to another platform, see Rifts.</summary>
        public bool Sends { get; init; }
        /// <summary>The thing goes ahead of the boss, so far in a second, and hurts whoever it touches.</summary>
        public double Drifts { get; init; }
        /// <summary>The things go around the place of the fight, each as far away as it stands, so far in a second. Below 0 clockwise.</summary>
        public double Circles { get; init; }
        /// <summary>The thing goes after the target, so far in a second, and is gone once it has caught somebody. Each stack of the buff Scent makes it a tenth faster, and those with most of it are its targets.</summary>
        public double Chases { get; init; }
        public int Scent { get; init; }
        /// <summary>Things fly straight away from the boss, one for each of Turns, so far in a second. Below 0 they come back to it from as far as Ahead.</summary>
        public double Shoots { get; init; }
        /// <summary>The thing appears so far in front of the boss.</summary>
        public double Ahead { get; init; }
        /// <summary>Four of the things around each place, so far away, like walls. What hurts is still Radius and Inner.</summary>
        public double Box { get; init; }
        /// <summary>A wall that starts at a place around the fight, faces the boss and grows so far in a second, up to Radius.</summary>
        public double Grows { get; init; }
        /// <summary>A wave: it runs outwards from Radius to here within Lasts and hits everybody once.</summary>
        public double Swells { get; init; }
        /// <summary>A pair is linked by this buff until the lane comes.</summary>
        public int Binds { get; init; }
        /// <summary>How hard a thing that reacts hits when it lands, Ratio is what it does while it stays.</summary>
        public double First { get; init; }
        /// <summary>From how far a thing reacts, 0 for when they touch.</summary>
        public double Meets { get; init; }
        /// <summary>What it meets is set off as well and does its own Into. The same happens to it when a place with Wakes hits so close.</summary>
        public bool Bursts { get; init; }
        public double Wakes { get; init; }
        /// <summary>The boss gets this buff while it stands in the thing.</summary>
        public int Feeds { get; init; }
        /// <summary>For things that shoot: so many side by side, a metre apart.</summary>
        public int Row { get; init; } = 1;
        /// <summary>Only for those who have this buff, also when it lies under all or some players.</summary>
        public int Has { get; init; }
        /// <summary>Whoever jumps is not hit.</summary>
        public bool Low { get; init; }
        /// <summary>It meets one of these things: both are gone, and Into comes in their place.</summary>
        public int[] Reacts { get; init; } = [];
        public Zone[] Into { get; init; } = [];
        /// <summary>It goes with the phase, however long it could last.</summary>
        public bool Bound { get; init; }
        /// <summary>Whoever is hit is pushed away: how far, and in how many seconds. Below 0 towards the boss.</summary>
        public double[] Push { get; init; } = [];
        /// <summary>It goes on when somebody stops the boss, as long as the fight lasts.</summary>
        public bool Stays { get; init; }
        /// <summary>An effect the moving thing wears, as large as Size, for things the client draws nothing for.</summary>
        public string Carries { get; init; } = "";
        /// <summary>It hits as many times as hard as players stand so close to each other.</summary>
        public bool Crowded { get; init; }
        /// <summary>A buff and a share: it hits so much harder for each stack somebody has.</summary>
        public double[] Worse { get; init; } = [];
        /// <summary>An egg: the thing goes when somebody steps on it, otherwise one of these comes out in the end.</summary>
        public int[] Hatches { get; init; } = [];
        /// <summary>Or a sector of so many degrees.</summary>
        public double Angle { get; init; }
        /// <summary>What stands there goes as soon as somebody is so close, and becomes a real enemy if nobody came in time.</summary>
        public double Melts { get; init; }
        /// <summary>An NPC that stands there from the sign on: destroyed in time, nothing happens. Leaves: one that appears with the hit and stays.</summary>
        public int Stands { get; init; }
        public int Leaves { get; init; }
        /// <summary>One that appears with the hit and fights.</summary>
        public int Calls { get; init; }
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
        /// <summary>One of these comes instead of Spawn, or Spawn itself, by chance.</summary>
        public int[] Or { get; init; } = [];
        /// <summary>Only if everybody there has as much of this buff as there can be.</summary>
        public int IfAll { get; init; }
        /// <summary>Only if nobody is so close to the boss.</summary>
        public double Alone { get; init; }
        /// <summary>For a breakable skill: it takes half of the players to stop it.</summary>
        public bool Together { get; init; }
        /// <summary>Zones can come without a skill, while the boss goes on. This is the skill the client names for their hits.</summary>
        public int As { get; init; }
        public Ring? Ring { get; init; }
        /// <summary>Helpers and skills only come while not more than so many helpers are left.</summary>
        public int? IfAtMost { get; init; }
        /// <summary>From when to when after the start of the skill the boss rushes to its target, in seconds.</summary>
        public double[]? Rush { get; init; }
        /// <summary>It leaps away from the target instead.</summary>
        public bool Away { get; init; }
        /// <summary>The boss flies in a spiral once the skill is prepared: units in a second, degrees it turns in a tenth of a second, how much less each tenth, and for how many seconds. Its first zone is what it does on the way.</summary>
        public double[] Spiral { get; init; } = [];
        /// <summary>The boss runs after its target once the skill is prepared: units in a second and for how many seconds. Its first zone is what it does on the way, a second one what it leaves behind, a third one what comes at the end.</summary>
        public double[] Hunts { get; init; } = [];
        /// <summary>Everybody who has enough of the buff is locked up, see Jail. Does not come if nobody has.</summary>
        public bool Jails { get; init; }
        /// <summary>The helper named by While rolls to the target and beyond once the skill is prepared: how far and in how many seconds. The first zone is what it does on the way.</summary>
        public double[] Rolls { get; init; } = [];
        /// <summary>These things on the ground go.</summary>
        public int[] Clears { get; init; } = [];
        /// <summary>The helpers give the boss so many percent of its health, unless somebody stands in between.</summary>
        public double Mends { get; init; }
        /// <summary>Whoever stuns or silences the boss while it prepares the skill stops it.</summary>
        public bool Breakable { get; init; }
        /// <summary>For a breakable skill: how many seconds longer it can be stopped, while it already hurts.</summary>
        public double Channels { get; init; }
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
        /// <summary>How long the skill keeps the boss busy in seconds, 0 for as long as its table says. After a stop also without a skill: it lies there.</summary>
        public double Busy { get; init; }
        /// <summary>For a breakable skill: how many seconds it is prepared, times Quicker for each time it was stopped before, and a buff the boss gets when that happens.</summary>
        public double Prepares { get; init; }
        public double Quicker { get; init; } = 1;
        public int Stopped { get; init; }
        /// <summary>Only comes when somebody has stopped a skill, At counts from there.</summary>
        public bool AfterStop { get; init; }
        /// <summary>A breakable skill nobody has stopped takes the fight to this phase, and the boss loses the buff it had from stops.</summary>
        public string Shifts { get; init; } = "";
        public Parry? Parry { get; init; }
        /// <summary>Only comes when somebody has struck the boss while it waited for that, see Parry. At counts from there.</summary>
        public bool AfterBlow { get; init; }
        /// <summary>And only if it was this skill.</summary>
        public int Of { get; init; }
        /// <summary>The skill goes for the place of this helper instead of a player.</summary>
        public int To { get; init; }
        /// <summary>How much warmth each hit takes, see Cold.</summary>
        public int Cools { get; init; }
        /// <summary>The boss feeds on the moods of everybody, see Moods.</summary>
        public bool Drains { get; init; }
        /// <summary>The boss leaves for another place, see Rifts.</summary>
        public bool Rift { get; init; }
        /// <summary>The helpers of this kind go.</summary>
        public int Dismiss { get; init; }
        /// <summary>The helpers only stand there, to be destroyed.</summary>
        public bool Idle { get; init; }
        /// <summary>And nobody can hurt them.</summary>
        public bool Safe { get; init; }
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
    static readonly string[] Places = ["all", "target", "random", "boss", "around", "pair"];
    static readonly string[] Targets = ["tank", "random", "far", "near"], Colors = ["red", "yellow", "green"];

    /// <summary>Reads a file. What is wrong with it is said in the exception.</summary>
    public static Plan Read(string json)
    {
        var plan = JsonSerializer.Deserialize<Plan>(json, Format) ?? throw new InvalidDataException("the file is empty");
        void Check(bool fine, string wrong) { if (!fine) throw new InvalidDataException(wrong); }
        Check(plan.Phases.Length > 0, "there is no phase");
        Check(plan.Start == "" || plan.Forms.ContainsKey(plan.Start), $"there is no form \"{plan.Start}\" to start with");
        Check(plan.Basic >= 0 && plan.Distance is >= 0 and <= 3000, "basic is the number of a skill, distance at most 3000");
        Check(plan.Cold is null or { Buff: > 0, Frozen: > 0, Fire: >= 0, Burning: >= 0 }, "cold needs two buffs");
        Check(plan.Moods is null or { Joy: > 0, Worry: > 0, Strength: > 0 }, "moods need three buffs");
        Check(plan.Rises >= 0 && plan.Wounds.All(b => b > 0) && plan.Steady >= 0, "rises is a skill, wounds and steady are buffs");
        Check(plan.Shakes.All(s => s is { Key: > 0, Value: > 0 and <= 100 }), "shakes needs buffs and how many stacks go, at most 100");
        Check(plan.Jail is null or { Buff: > 0, From: > 0 and <= 100, Holds: > 0, Npc: > 0 }, "a jail needs two buffs, from how many on and an NPC");
        Check(plan.Near is null or { Npcs.Length: > 0, Buff: >= 0, Reach: > 0 and <= 3000 }, "near needs NPCs and a reach of at most 3000");
        Check(plan.Rifts is null or { Npc: > 0, Places.Length: >= 2 and <= 9, Hurt: >= 0 and <= 5, Lures: >= 0 } && plan.Rifts?.Places.Concat(plan.Rifts.Doors.Values).All(p => p.Length == 4) != false && (plan.Rifts is not { Lures: > 0 } || plan.Rifts.Lured > 0)
            && plan.Rifts?.Doors.Keys.All(k => k.Length == 3 && k[1] == '_' && k[0] - '0' is var a && k[2] - '0' is var b && a != b && a >= 0 && b >= 0 && a < plan.Rifts.Places.Length && b < plan.Rifts.Places.Length) != false, "rifts need an NPC, places and doors such as \"0_1\", each with four numbers, and lures a buff");
        Check(plan.Guard is null or { Skill: > 0, Buff: > 0, Health: > 0 and <= 50, Damage: >= 0 and <= 20, Cools: >= 0 }, "a guard needs a skill, a buff and at most 50 percent of the health");
        Check(plan.Forms.Values.All(x => x.Model != "" && x.Rider is null or { Npc: > 0, Bind: > 0 }), "a form needs a model, and its rider an NPC and a bind");
        Check(plan.Phases.Select(p => p.Name).Distinct().Count() == plan.Phases.Length, "two phases have the same name");
        Check(plan.Phases.Select(p => p.Music).Append(plan.Music).All(m => m == "" || IsMusic(m)), "music is the name of a sound, such as \"event:/bgm/…\"");
        foreach (var p in plan.Phases)
        {
            string at = $"phase \"{p.Name}\": ";
            Check(p.Next == "" || plan.Phases.Any(o => o.Name == p.Next), at + $"there is no phase \"{p.Next}\" to go on with");
            Check(p.UntilHealth is null or (> 0 and < 100), at + "untilHealth is a percentage between 0 and 100");
            Check(p.Taken is >= 0.05 and <= 1, at + "taken is a share of the damage from 0.05 to 1, for less there is immune");
            Check(p.UntilSeconds is null or > 0, at + "untilSeconds has to be more than 0");
            Check(!p.UntilHelpersGone || p.Steps.Any(s => s.Spawn != 0), at + "it waits for helpers, but nobody is called");
            Check(p.Found is null || p.Found is { Npc: > 0, Reach: > 0 and <= 3000 } && p.UntilSeconds is not null && plan.Phases.Any(o => o.Steps.Any(h => h.Spawn == p.Found.Npc || h.Zones.Any(z => z.Calls == p.Found.Npc))), at + "found needs a helper somebody calls, a reach and untilSeconds, in case nobody finds it");
            Check(p.Gloom is null or { Buff: > 0, Reach: > 0 and <= 3000, Souls: >= 0 } && p.Wears.All(b => b > 0), at + "gloom needs a buff and a reach, wears are buffs");
            Check(!p.Immune || p.UntilSeconds is not null || p.UntilHelpersGone, at + "it would never end: the boss is immune, so it needs untilSeconds or untilHelpersGone");
            foreach (var s in p.Steps)
            {
                Check(s.At >= 0 && s.Every is 0 or >= 1, at + "a step starts at 0 or later and comes again after 1 second at the earliest");
                Check(s is { Skill: >= 0, Spawn: >= 0, Buff: >= 0 } && !(s.Skill > 0 && s.Spawn > 0) && (s.Skill > 0 || s.Spawn > 0 || s.Buff > 0 || s.Form != "" || s.Say != "" || s.Voice != "" || s.Warn != "" || s.Dismiss > 0 || s.Zones.Length > 0) && (s.Voice == "" || s.Voice.StartsWith("event:/")), at + $"the step at {s.At} needs a skill, a spawn, a form, a buff or something to say, and not a skill and a spawn at once");
                Check(s is { Mark: 0, MarkLasts: 0 } || s is { Mark: > 0, Skill: > 0, MarkLasts: >= 0 and <= 600 }, at + "mark is a buff for the target of a skill, markLasts at most 600 seconds");
                Check(s.Splits.Length is 0 or 2 && s.Swings.Length is 0 or 2 && s.Splits.Concat(s.Swings).All(b => b > 0) && (s is { Splits: [], Swings: [] } || s.Skill > 0) && (s.Busy == 0 || s.Skill > 0 || s.AfterStop) && s.Busy is >= 0 and <= 120 && s.MarkStacks is >= 1 and <= 100,
                    at + "splits and swings are two buffs, they belong to a skill, busy to one or to what comes after a stop, busy is at most 120 seconds, markStacks at most 100");
                Check(s is { Prepares: 0, Quicker: 1, Stopped: 0 } or { Breakable: true, Prepares: 0, Quicker: 1, Stopped: > 0 } || s is { Breakable: true, Prepares: > 0 and <= 60, Quicker: > 0 and <= 1, Stopped: >= 0 }, at + "prepares, quicker and stopped belong to a breakable skill");
                Check(s.Shifts == "" || s is { Breakable: true, Skill: > 0 } && plan.Phases.Any(o => o.Name == s.Shifts), at + "shifts names a phase and belongs to a breakable skill");
                Check(s.Parry is null || s is { Skill: > 0, Parry: { Buff: > 0, From: >= 0 and <= 60, Lasts: > 0 and <= 60, Struck: >= 0 } }, at + "a parry belongs to a skill and needs a buff, from when on and for how long");
                Check(!s.AfterBlow || s is { Every: 0, AfterStop: false } && p.Steps.Any(o => o.Parry is not null), at + "afterBlow needs a parry in the same phase and does not repeat");
                Check(!s.AfterStop || s.Every == 0 && p.Steps.Any(o => o.Breakable), at + "afterStop needs a breakable skill in the same phase and does not repeat");
                Check(s is { Cools: 0 } || s is { Cools: > 0 and <= 100, Skill: > 0 } && plan.Cold is not null, at + "cools needs a skill and cold");
                Check(!s.Rift || s.Skill > 0 && plan.Rifts is not null, at + "rift needs a skill and rifts");
                Check(!s.Drains || s.Skill > 0 && plan.Moods is not null, at + "drains needs a skill and moods");
                Check(!s.Idle || s.Spawn > 0, at + "only helpers can be idle");
                Check(!s.Safe || s.Spawn > 0, at + "only helpers can be safe");
                Check((s.Or.Length == 0 || s.Spawn > 0) && s.Or.All(o => o > 0) && s.IfAll >= 0, at + "or names other helpers beside spawn, ifAll a buff");
                Check(s.Spiral is [] || s is { Skill: > 0, Rush: null, Zones.Length: 1, Spiral: [> 0 and <= 1500, > 0 and <= 60, >= 0 and <= 1, > 0 and <= 30] } && s.Zones[0].On == "boss" && s.Spiral[1] - s.Spiral[2] * s.Spiral[3] * 10 > 0, at + "spiral needs a skill, one zone at the boss and four numbers, such as [500, 18, 0.1, 15], and may never turn the other way");
                foreach (int kind in new[] { s.While, s.With, s.By, s.Cover, s.Dismiss, s.To, s.Ring?.Npc ?? 0 })
                    Check(kind == 0 || plan.Phases.Any(o => o.Steps.Any(h => h.Spawn == kind || h.Or.Contains(kind) || h.Zones.Any(z => z.Stands == kind || z.Leaves == kind || z.Calls == kind))), at + $"it waits for helper {kind}, which nobody calls");
                Check(s.Alone is >= 0 and <= 5000 && s.As >= 0 && (s.As == 0 || s.Skill == 0 && s.Zones.Length > 0) && (!s.Together || s.Breakable), at + "alone is at most 5000, as belongs to zones without a skill, together to a breakable skill");
                Check(s.Ring is null || s is { Skill: > 0, Ring: { Far: >= 100 and <= 2500, Speed: >= -90 and <= 90, Lasts: > 0 and <= 60, Wind: { On: "boss", Angle: > 0 } } }, at + "ring needs a skill, and its wind is a sector at the boss");
                Check(s is { With: 0, By: 0, Cover: 0 } && (s.Skill > 0 || s.Zones.Length == 0 || s.As > 0 && s.Zones.All(z => z.On != "boss" || z.Stays)) || s.Skill > 0 && (s.By == 0 || s is { With: 0, Rush: null, Mark: 0 }), at + "with, by and cover belong to a skill, zones to a skill or with as to none, but those at the boss only if they stay, and by goes with zones, but none of the others");
                Check(!s.Jails || s.Skill > 0 && plan.Jail is not null, at + "jails needs a skill and a jail");
                Check(s.Hunts is [] || s is { Skill: > 0, Rush: null, Spiral: [], Zones.Length: 1 or 2 or 3, Hunts: [> 0 and <= 1500, > 0 and <= 30] } && s.Zones[0].On == "boss", at + "hunts needs a skill, one to three zones, the first at the boss, and two numbers, such as [500, 16]");
                Check(s.Rolls is [] || s is { Skill: > 0, While: > 0, Rush: null, Spiral: [], Hunts: [], By: 0, Zones.Length: 1, Rolls: [> 0 and <= 4000, >= 0.5 and <= 10] } && s.Zones[0].On == "boss", at + "rolls needs a skill, while, one zone at the boss and two numbers, such as [2200, 2]");
                Check(s.Channels == 0 || s is { Breakable: true, Channels: > 0 and <= 60 }, at + "channels belongs to a breakable skill, at most 60 seconds");
                Check(s.Of == 0 || s.AfterStop && p.Steps.Any(o => o.Breakable && o.Skill == s.Of), at + "of names a breakable skill of the same phase and belongs to afterStop");
                Check(s.Mends is >= 0 and <= 20 && (s.Mends == 0 || s.By > 0) && s.Clears.All(c => c > 0), at + "mends belongs to by and is at most 20 percent, clears are things on the ground");
                foreach (var z in s.Zones.Concat(s.Zones.SelectMany(z => z.Into)).Concat(s.Ring is null ? [] : [s.Ring.Wind]).Concat(p.Found?.Blast is { } blast ? [blast] : []))
                {
                    string zone = at + $"a zone of the step at {s.At}: ";
                    Check(Places.Contains(z.On), zone + $"\"{z.On}\" is no place, there are {string.Join(", ", Places)}");
                    Check(z.Count is >= 1 and <= 40 && z.Within is [>= 0, <= 4000] && z.Within[0] <= z.Within[1], zone + "at most 40 places, within such as [500, 2500]");
                    Check(z.At is >= 0 and <= 60 && z.Times is >= 1 and <= 40 && z.Pause is >= 0.05 and <= 10 && z.After is >= 0 and <= 30 && z.Lasts is >= 0 and <= 240 && z.Every is >= 0.25 and <= 10, zone + "a time is out of range");
                    Check(z.Radius is > 0 and <= 5000 && z.Inner >= 0 && z.Inner < z.Radius && z.Ratio is >= 0 and <= 20 && z.Size is > 0 and <= 20, zone + "it needs a radius, ratio is at most 20, size at most 20");
                    Check(z.Sign.Length <= 100 && z is { Has: >= 0, Shows: >= 0, Thing: >= 0, Effect: >= 0, Buff: >= 0, BuffLasts: >= 0 and <= 600, Stands: >= 0, Leaves: >= 0, Calls: >= 0, Binds: >= 0, Feeds: >= 0 }, zone + "a number is out of range");
                    Check(z.Stacks is >= 1 and <= 100 && z.Frees.All(b => b > 0) && z.Width is >= 0 and <= 5000 && (z is { Width: 0, Angle: 0, Turns: [] } || z is { Width: 0, Angle: 0 } && (z.Shoots != 0 || z.Ahead > 0) || z is { Inner: 0, On: "boss" } && z.Width > 0 != z.Angle > 0 || z is { Inner: 0, Angle: 0, Turns: [], Width: > 0 } && (z.On == "pair" || z.Grows > 0)) && z.Angle is >= 0 and <= 360 && z.Melts is >= 0 and <= 2000 && (z.Melts == 0 || z.Stands > 0), zone + "lanes and sectors start at the boss and need a width or an angle, stacks is at most 100, melts needs stands");
                    Check((!z.Sends || plan.Rifts is not null) && (z.Drifts == 0 || z is { Drifts: > 0 and <= 1000, On: "boss", Thing: > 0, Width: 0, Angle: 0, Times: 1 }), zone + "sends needs rifts, drifts is for a thing at the boss");
                    Check(z.On != "pair" || z is { Width: > 0, Thing: > 0, Lasts: > 0, Times: 1 }, zone + "a pair needs a lane of things that last");
                    Check((z.Grows == 0 || z is { Grows: >= 50 and <= 2000, On: "around", Width: > 0, Thing: > 0, Lasts: > 0 }) && (z.Swells == 0 || z is { Width: 0, Angle: 0, Inner: 0, Lasts: > 0, Swells: <= 5000 } && z.Swells > z.Radius), zone + "grows is for a wall around the place of the fight, swells for a circle that lasts");
                    Check(z is { First: 0, Meets: 0, Bursts: false, Feeds: 0 } || z is { Reacts.Length: > 0, First: >= 0 and <= 20, Meets: >= 0 and <= 3000 }, zone + "first, meets, bursts and feeds are for a thing that reacts");
                    Check(z.Wakes is >= 0 and <= 3000, zone + "wakes is at most 3000");
                    Check(z.Circles == 0 || z is { Circles: >= -1000 and <= 1000, On: "around", Thing: > 0, Drifts: 0, Chases: 0, Times: 1, Lasts: > 0 }, zone + "circles is for things around the place of the fight that last");
                    Check(z is { Chases: 0, Scent: 0 } || z is { Chases: > 0 and <= 1000, Scent: >= 0, On: "boss", Thing: > 0, Drifts: 0, Width: 0, Angle: 0, Times: 1, Lasts: > 0 }, zone + "chases is for a thing at the boss that lasts, scent belongs to it");
                    Check(z.Shoots == 0 || z is { Shoots: >= -2000 and <= 2000, On: "boss", Thing: > 0, Drifts: 0, Chases: 0, Lasts: > 0, Turns.Length: > 0 and <= 40 } && (z.Shoots > 0 || z.Ahead > 0), zone + "shoots is for things from the boss that last, with turns, and those that come back need ahead");
                    Check(z.Ahead == 0 || z is { Ahead: > 0 and <= 4000, On: "boss" } && (z.Thing > 0 || z.Sign != ""), zone + "ahead is for a thing or a sign at the boss");
                    Check(z.Carries == "" || z.Carries.Length <= 100 && z.Thing > 0 && (z.Circles != 0 || z.Chases > 0 || z.Shoots != 0 || z.Bound || z.Hatches.Length > 0), zone + "carries is for a thing that moves, is bound or hatches");
                    Check(z.Worse is [] or [> 0, > 0 and <= 10], zone + "worse is a buff and a share, such as [4109160, 0.15]");
                    Check(!z.Crowded || !z.Share, zone + "crowded and share are opposites");
                    Check(z.Hatches.All(n => n > 0) && (z.Hatches.Length == 0 || z is { Thing: > 0, Lasts: > 0, Circles: 0, Chases: 0, Shoots: 0, Drifts: 0, Box: 0 }), zone + "hatches is for a thing that stands there and lasts");
                    Check(z.Box is >= 0 and <= 2000 && (z.Box == 0 || z is { Thing: > 0, Shoots: 0, Circles: 0, Chases: 0, Drifts: 0, Bound: false, Reacts: [] }) && z.Row is >= 1 and <= 30 && (z.Row == 1 || z.Shoots != 0), zone + "box is for things that stand there, row for those that shoot, at most 30");
                    Check(z.Reacts.All(t => t > 0) && (z is { Reacts: [], Into: [] } || z is { Thing: > 0, Lasts: > 0, Reacts.Length: > 0, Into.Length: > 0 and <= 4, Drifts: 0 }) && z.Into.All(i => i is { Into: [], At: 0 }), zone + "reacts is for a thing that lasts and needs into, which has none of its own and no time to begin");
                    Check(!z.Bound || z is { Thing: > 0, Lasts: > 0, Drifts: 0 }, zone + "bound is for a thing that lasts");
                    Check(z.Push is [] or [>= -3000 and <= 3000 and not 0, > 0 and <= 5], zone + "push is a distance and seconds, such as [300, 0.5]");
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

        static long[] Begin(Phase p, long now) => [.. p.Steps.Select(s => s.AfterStop || s.AfterBlow ? long.MaxValue : now + (long)(s.At * 1000))];

        /// <summary>For cold and moods, see Fight.Senses.cs: who has been frozen since when, which fire is out until when, how somebody has felt for how many seconds.</summary>
        internal long SensesAt;
        internal int Senses;
        internal readonly Dictionary<long, long> Frozen = [], Dark = [];
        internal readonly Dictionary<long, (bool Well, int Seconds)> Felt = [];

        /// <summary>For rifts, see Fight.Rifts.cs: where it is, which are open, when it may fetch somebody, who has just gone through until when and who stayed behind since when.</summary>
        internal int Platform;
        internal long FetchAt, LureAt;
        internal readonly Dictionary<string, Enemy> Open = [];
        internal readonly Dictionary<long, long> Passed = [], Behind = [];

        /// <summary>What lies on the ground or moves there, and who is locked up in which prison.</summary>
        internal sealed class Cloud(int thing, double radius, bool bursts) { public readonly int Thing = thing; public readonly double Radius = radius; public readonly bool Bursts = bursts; public Place? At; public bool Gone, SetOff; }
        internal readonly List<Cloud> Clouds = [];
        internal readonly Dictionary<long, Enemy> Held = [];

        /// <summary>See Fight.Firestone.cs: it was found, what it wears, whether it is dark, where it is light, and what goes around it.</summary>
        internal bool Seen, Dim;
        internal int[] Worn = [];
        internal readonly List<Place> Lights = [];
        internal Enemy[] Walls = [];

        /// <summary>How often somebody has stopped a skill.</summary>
        public int Stopped { get; private set; }

        /// <summary>Somebody has stopped it. Returns the buff the boss gets for that.</summary>
        public int Break(long now, int skill)
        {
            Stopped++;
            for (int i = 0; i < _due.Length; i++) if (Phase.Steps[i] is { AfterStop: true } s && (s.Of == 0 || s.Of == skill)) _due[i] = now + (long)(Phase.Steps[i].At * 1000);
            return Phase.Steps.FirstOrDefault(o => o.Stopped > 0)?.Stopped ?? 0;
        }

        /// <summary>Somebody has struck it while it waited for that.</summary>
        public void Answer(long now)
        {
            for (int i = 0; i < _due.Length; i++) if (Phase.Steps[i].AfterBlow) _due[i] = now + (long)(Phase.Steps[i].At * 1000);
        }

        public bool Enter(string phase, long now)
        {
            int to = Array.FindIndex(Plan.Phases, p => p.Name == phase);
            if (to >= 0) Enter(to, now);
            return to >= 0;
        }

        public void Enter(int phase, long now)
        {
            (_phase, _since, _called, Seen) = (phase, now, false, false);
            Lights.Clear();
            _due = Begin(Phase, now);
            if (Phase.Music != "") Music = Phase.Music;
        }

        /// <summary>Goes on to the next phase if this one is over.</summary>
        public bool Advance(double part, bool helpers, long now)
        {
            var p = Phase;
            if (!(p.UntilHealth is { } health && part * 100 <= health || p.UntilSeconds is { } seconds && now - _since >= seconds * 1000 || p.UntilHelpersGone && _called && !helpers || p.Found is not null && Seen)) return false;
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
