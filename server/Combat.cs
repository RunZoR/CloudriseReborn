using System.Text.Json;

namespace CloudriseReborn;

/// <summary>Skills and enemies. The data comes from the client's tables (see <see cref="Content"/>).</summary>
static class Combat
{
    public sealed record Skill(int Id, bool Passive, int Group, int Mastery, int Cooldown, bool Extra = false); // Extra: not in the book itself, so it does not go onto the first action bar
    /// <summary>A choice in the skill book (skill_choice): one of up to three skills. Level is the character level it needs, Adds are learned along with it.</summary>
    public sealed record Choice(int Id, Option[] Options);
    /// <summary>A glyph of the skill book (remnant_page). Mastery is 0 if both ways of fighting can use it.</summary>
    public sealed record Glyph(int Id, int Mastery, int Cost, int[] Classes, int Passive = 0);
    public sealed record Option(Skill Skill, int Level, Skill[] Adds);
    /// <summary>Range is the distance to the target. Shape, A and B: see <see cref="Fight"/>. Ratio is the share of the attack value, Amount comes on top. Pure damage ignores the defence. Unless: who has this buff is not hit again.
    /// Where the area lies (target_require): 1 at a chosen place, 2 around the target, everything else at the attacker.</summary>
    public sealed record SkillHits(int Range, Hit[] Hits);
    public sealed record Hit(int Id, int Time, int Shape, double A, double B, double Ratio, int Max, double Amount = 0, bool Pure = false, int Unless = 0, double? Dent = null, Jolt? Jolt = null, int Where = 0, double Turn = 0, double Ahead = 0, double Beside = 0);
    /// <summary>A hard blow: how long whoever it hits flinches, and to which side, L, M or R.</summary>
    public sealed record Jolt(int Time, string Way)
    {
        /// <summary>To which side a blow from this angle throws somebody (CountHitDirLR in combat/default/heavy_hit_compute). 180 is from the front.</summary>
        public static string From(double angle) => ((angle % 360 + 360) % 360) switch { < 170 => "R", > 190 => "L", _ => "M" };
    }
    /// <summary>An effect of a skill gives buffs: to the enemies in the area, to the player itself or to other players. Unless: not to those who have this buff, below 0 only to those. Where: as for a hit.</summary>
    public sealed record Give(int Id, int Time, bool Enemies, bool Self, int Shape, double A, double B, int Max, int Unless, Given[] Buffs, int Where = 0, double Turn = 0, double Ahead = 0, double Beside = 0);
    /// <summary>Lasts is 0 if the buff has its usual time.</summary>
    public sealed record Given(int Buff, int Stack, int Lasts)
    {
        /// <summary>What the programs of the buff get along, on the server and at the client.</summary>
        [System.Text.Json.Serialization.JsonIgnore] public LuaTable? Values { get; init; }
        /// <summary>Nobody can drive it out.</summary>
        [System.Text.Json.Serialization.JsonIgnore] public bool Stays { get; init; }
    }
    /// <summary>Control: bits, see <see cref="Buffs"/>. Shown: whether the original server told the clients about it. Script: whether the client runs the script of the buff.
    /// Meets is what happens if there is one like it already: 0 those of one giver add up, 1 those of everybody, 2 each stays on its own, 3 the new one replaces it, 4 only if the new one lasts longer.
    /// Grade is how strong the control is. Keeps: a further one does not renew the time. Of a Group there is one at a time: the one with the higher Rank stays, of equal ones the new one, unless it Holds back. Unless: not on somebody who has one of these. Outlives: it is still there after its owner has fallen.
    /// Offline: what happens while the player is away, 0 the time stands still, 1 it goes on, 2 the buff ends.</summary>
    public sealed record Buff(int Time, int Stacks, int Control, bool Shown, Change[] Changes, bool Script = false, Beat[]? Beats = null, int Meets = 0, bool Keeps = false, string? Group = null, int Rank = 0, bool Holds = false, int[]? Unless = null, int Grade = 1, bool Outlives = false, int Offline = 2);
    /// <summary>What a buff does to its owner again and again, in milliseconds. Resource 0 is damage, 1 health, 4 qi, 5 points, -1 only gives buffs.</summary>
    public sealed record Beat(int Id, int First, int Every, int Resource, double Amount, int Property, double Ratio, bool Pure, Given[] Gives);
    /// <summary>What a buff changes. The value counts once per stack, or as often as the step of the stack says.</summary>
    public sealed record Change(string Prop, double Value, double[] Steps);
    /// <summary>A skill that can be used several times in a row. Its group has Most charges and gets one back in Time, a use takes Cost.</summary>
    public sealed record Charge(int Group, int Most, int Time, int Cost)
    {
        /// <summary>Whether a charge comes back by itself. If not (Time -1), only other skills give them: the runes of a Summoner, the shadows of an archer.</summary>
        public bool Returns => Time > 0;
    }
    /// <summary>What a skill of Blade Heart costs: the gold one of the group, which strengthens everybody, or green ones, which raise the fallen (cost LB_DPS_POINT and LB_POINT).</summary>
    public sealed record HeartCost(bool Damage, int Points);
    /// <summary>What a skill costs. Of: the property it is taken from, qi, points or health. Kind: an amount or a share, see <see cref="Resources"/>.</summary>
    public sealed record Cost(int Of, int Kind, double Value);
    /// <summary>What a skill gives. Resource 1 is health, 4 qi, 5, 6 and 8 the kinds of points, 12 a shield that the buff Shield carries. Property says of what the ratio is taken.</summary>
    public sealed record Gain(int Id, int Time, int Resource, bool Self, int Shape, double Radius, double Amount, int Property, double Ratio, int Max, int Shield = 0);
    /// <summary>An attack of an enemy. Kind: basic, heavy, area, combo or ranged. Sing is how long it announces the attack, Lasts how long it takes with that. Strength times the ratios of the hits is what it does in blows.
    /// Only bosses have the rest. Modes: the difficulties it belongs to. Below: only with less than this share of health. Whom: 0 the current target, 1 a random one, 2 everybody. Shared: the damage is split. Rest: until it comes again.</summary>
    public sealed record Attack(int Skill, string Kind, int Sing, int Lasts, double Reach, double Strength, int[]? Modes = null, double Below = 1, int Whom = 0, bool Shared = false, int Rest = 0)
    {
        /// <summary>What the file of a fight makes of its usual damage, already part of Strength.</summary>
        public double Part { get; init; } = 1;
        /// <summary>See <see cref="Choreography.Step.Swings"/>.</summary>
        public int[] Swings { get; init; } = [];
        /// <summary>See <see cref="Choreography.Step.Cools"/>.</summary>
        public int Cools { get; init; }
    }
    /// <summary>
    /// How an enemy behaves. Sight: from how far it attacks somebody on its own, 0 if it only fights back. Range: how far it goes from its place.
    /// Angle, Pause and SkillPause (milliseconds between its actions) are read, but not used yet.
    /// </summary>
    public sealed record Mind(int Sight, int Angle, int Range, int Pause, int SkillPause);
    /// <summary>What a passive changes: properties of the character, and values of a skill or (Effect) one of its effects.</summary>
    public sealed record Passive(Change[] Changes, Mod[] Mods);
    public sealed record Mod(bool Effect, int Id, string Prop, string How, double Value);
    sealed record File(Dictionary<int, Passive> Passives, Dictionary<int, Attack[]> Attacks, Dictionary<int, Skill[]> Skills, Dictionary<int, SkillHits> Hits, Dictionary<int, int> Cooldowns, Dictionary<int, Charge> Charges, Dictionary<int, Cost[]> Costs, Dictionary<int, Gain[]> Gains, Dictionary<int, int[]> Points, Dictionary<int, Give[]> Gives, Dictionary<int, Buff> Buffs, Dictionary<int, Dictionary<string, JsonElement>> Monsters,
        Dictionary<int, Dictionary<int, long>> Equips, Dictionary<int, int> Weapons, Dictionary<int, double[]> Fighters, Dictionary<int, string> Mains, Dictionary<int, Choice[]>? Choices = null, Glyph[]? Glyphs = null, Dictionary<int, int[]>? Times = null, Dictionary<int, Upgrade>? Upgrades = null, Dictionary<int, Upgrade>? PassiveUpgrades = null, Dictionary<int, int[]>? Sets = null, HashSet<int>? Paced = null,
        Dictionary<long, Mind>? Minds = null, HashSet<int>? Still = null, Dictionary<int, int>? Stances = null, Dictionary<int, double[]>? Threats = null, Dictionary<int, HeartCost>? Hearts = null,
        Dictionary<int, Way[]>? Ways = null, Dictionary<string, Dictionary<int, Dictionary<string, double>>>? Meanings = null, Dictionary<int, CommonRest>? Shared = null, Dictionary<int, Attack[]>? Partings = null);
    /// <summary>One of the ways of fighting of a class: its main attribute, and what kind of fighter it is. 1 physical, 2 magical, 3 tank, 4 healer.</summary>
    public sealed record Way(string Main, int Kind);

    static readonly File Data = Content.Load<File>("combat.json");
    public static SkillHits? HitsOf(int skill) => Data.Hits.GetValueOrDefault(skill);
    /// <summary>How long a skill rests after its use, in milliseconds. 0 if it does not.</summary>
    public static int CooldownOf(int skill) => Data.Cooldowns.GetValueOrDefault(skill);
    /// <summary>Skills that rest together: whoever uses one of By has to wait so many milliseconds for all of Skills.</summary>
    public sealed record CommonRest(int Time, int[] Skills, int[] By);
    static readonly ILookup<int, (int Id, int Time)> _sharedBy = (Data.Shared ?? []).SelectMany(s => s.Value.By.Select(by => (by, s.Key, s.Value.Time))).ToLookup(s => s.by, s => (s.Key, s.Time));
    static readonly ILookup<int, int> _sharing = (Data.Shared ?? []).SelectMany(s => s.Value.Skills.Select(with => (with, s.Key))).ToLookup(s => s.with, s => s.Key);
    /// <summary>The shared cooldowns that using a skill starts, and which of them hold it.</summary>
    public static IEnumerable<(int Id, int Time)> SharedBy(int skill) => _sharedBy[skill];
    public static IEnumerable<int> SharingWith(int skill) => _sharing[skill];
    public static Charge? ChargeOf(int skill) => Data.Charges.GetValueOrDefault(skill);
    public static HeartCost? HeartOf(int skill) => Data.Hearts?.GetValueOrDefault(skill);
    public static Cost[] CostsOf(int skill) => Data.Costs.GetValueOrDefault(skill, []);
    public static Gain[] GainsOf(int skill) => Data.Gains.GetValueOrDefault(skill, []);
    public static Give[] GivesOf(int skill) => Data.Gives.GetValueOrDefault(skill, []);
    public static Buff? BuffOf(int tid) => Data.Buffs.GetValueOrDefault(tid) ?? Further.GetValueOrDefault(tid);
    /// <summary>Buffs that only the programs of the skills know, see <see cref="Library.Buff"/>.</summary>
    static readonly System.Collections.Concurrent.ConcurrentDictionary<int, Buff> Further = [];
    public static void Learn(int tid, Buff kind) => Further.TryAdd(tid, kind);
    /// <summary>The buff of a taunt. Its program in the client only counts for enemies.</summary>
    public const int Taunt = 18;
    /// <summary>The buff that raises a fallen player. The five classes who heal have a skill that gives it.</summary>
    public const int Rescue = 1090004;
    /// <summary>The Fox Mage lends a life for half a minute (1083506, buff 1081026). For ten minutes nobody can do that again for the same player (1081028).</summary>
    public const int LendsLife = 1083506, Borrowed = 1081026, Overdrawn = 1081028;
    /// <summary>A healer of class 5 after a deadly blow, and what gives him a lent life as soon as that is over.</summary>
    public const int Spirit = 1060052, LentForLater = 1081006;
    /// <summary>
    /// Blade Heart: a skill that heartens the whole group in a dungeon (cost LB_DPS_POINT), such as Power of Melody. There are no points for it, the client only asks whether somebody
    /// still wears the buff that says it is used up.
    /// </summary>
    public static bool Resonates(int skill) => HeartOf(skill)?.Damage == true;
    internal static int? AnyHeart(bool damage) => Data.Hearts?.Where(h => h.Value.Damage == damage && (damage || RescueOf(h.Key) is not null)).Select(h => (int?)h.Key).Order().FirstOrDefault(); // for the self-test
    public const int Heartened = 1090044, HeartSpent = 1090045, HeartSings = 2450; // the last one is sing_time of these skills
    /// <summary>How long it takes until a skill has raised somebody, in milliseconds. Null if it does not do that.</summary>
    public static int? RescueOf(int skill) => GivesOf(skill).FirstOrDefault(g => g.Buffs.Any(b => b.Buff == Rescue))?.Time;
    internal static int AnyRescue(int vocation) => AllOf(vocation).First(s => RescueOf(s.Id) is not null && CooldownOf(s.Id) == 0).Id; // for the self-test
    /// <summary>How much an effect annoys an enemy: a share of what it does, and a share of the threat the equipment of a tank gives.</summary>
    public static (double Rate, double Own) ThreatOf(int effect) => Data.Threats?.GetValueOrDefault(effect) is [var rate, var own] ? (rate, own) : (1, 0);
    public const int Damager = 0, Tank = 1, Healer = 2;
    /// <summary>What a way of fighting (property 7) is for, as in GetMasteryType of the client: with the first one (0) everybody does damage, with the second some protect and others heal.</summary>
    public static int RoleOf(int vocation, int mastery) => mastery != 1 || vocation == 2 ? Damager : vocation is 0 or 1 or 6 or 9 ? Tank : Healer;
    /// <summary>Whether a way of fighting is for a distance, as in IsRangedMastery of the client (share/design_share).</summary>
    public static bool Shoots(int vocation, int mastery) => vocation is 3 or 4 or 7 or 8 || vocation == 2 && mastery == 0 || vocation == 5 && mastery == 1;
    public static int PointsOf(int vocation, int mastery) => Data.Points.GetValueOrDefault(vocation, [0, 0])[mastery];
    /// <summary>A skill that hits one enemy once and does nothing else, for the self-test.</summary>
    public static int AnyBlow => Data.Hits.First(h => h.Value is { Range: >= 400, Hits: [{ Shape: 1, Ratio: > 0, Time: < 1000, Unless: 0 }] } && !Data.Gives.ContainsKey(h.Key) && !Data.Gains.ContainsKey(h.Key)).Key;
    /// <summary>A skill that heals and has no cooldown, for the self-test.</summary>
    public static int AnyHeal => Data.Gains.First(g => g.Value.Any(x => x is { Resource: 1, Property: 95, Ratio: > 0 }) && CooldownOf(g.Key) == 0 && !Data.Hits.ContainsKey(g.Key)).Key;
    /// <summary>What the enemy fights with, the usual attack first. Empty if its body has no moves for any skill we know.</summary>
    public static Attack[] AttacksOf(int tid) => Data.Attacks.GetValueOrDefault(tid, []);
    /// <summary>The skill somebody uses when he falls, such as a spider that bursts, on this difficulty of a dungeon (0: outside of one). 0 for most.</summary>
    public static int PartingOf(int tid, int mode) => Data.Partings?.GetValueOrDefault(tid)?.FirstOrDefault(a => mode == 0 || a.Modes is not { Length: > 0 } || a.Modes.Contains(mode))?.Skill ?? 0;
    /// <summary>How long a skill of the dungeons is prepared and then lasts, in milliseconds.</summary>
    public static (int Sing, int Launch)? TimeOf(int skill) => Data.Times?.GetValueOrDefault(skill) is [var sing, var launch] ? (sing, launch) : null;
    /// <summary>
    /// How long an enemy prepares a skill at a difficulty: some give half as much time again on the first one, and a third less on the hard ones. Raids do not change
    /// them. The client reckons the same on its own (change_sing_calculate in combat/combat_interface), so the hits have to fit to it.
    /// </summary>
    public static int SingAt(int skill, int sing, int mode, bool raid) => Data.Paced?.Contains(skill) == true ? (int)(sing * PaceOf(mode, raid)) : sing;
    public static double PaceOf(int mode, bool raid) => raid ? 1 : mode switch { 1 or 4 => 1.5, 3 or 6 or 7 => 0.7, _ => 1 };
    /// <summary>As the client looks it up: at this difficulty, at any, the one for all.</summary>
    public static Mind? MindOf(int tid, int mode) => (OtherMinds ?? Data.Minds) is { } all ? all.GetValueOrDefault(((long)mode << 32) + tid) ?? all.GetValueOrDefault(tid) ?? all.GetValueOrDefault(0) : null;
    /// <summary>Only for the self-test.</summary>
    internal static Dictionary<long, Mind>? OtherMinds { get => OwnOtherMinds.Now; set => OwnOtherMinds.Now = value; }
    static readonly Setting<Dictionary<long, Mind>?> OwnOtherMinds = new(null);
    /// <summary>Whether one can see an enemy walk about in peace.</summary>
    public static bool Strolls(int tid) => Data.Still?.Contains(tid) != true;
    /// <summary>The set of moves an enemy fights with, if its own one has no steps. 0 for all others.</summary>
    public static int StanceOf(int tid) => (OtherStances ?? Data.Stances)?.GetValueOrDefault(tid) ?? 0;
    /// <summary>
    /// From how far an enemy attacks on its own, 0 if it only fights back. Few of the client's rows say it (see <see cref="MindOf"/>). For the rest its faction does, they are
    /// named after that: 15 "in general hostile and active", 16 "hostile and passive". The client colours the name by this number (prop_ai_alert_range): red, or yellow with 0.
    /// </summary>
    public static int SightOf(Quests.Npc n) => n.Dummy || n.Meek && !n.Boss ? 0 : Math.Min(5000, MindOf(n.Tid, n.Fights)?.Sight ?? (n.Boss || n.Int("prop_npc_org") is 0 or ActiveFaction ? UsualSight : 0));
    const int UsualSight = 800, ActiveFaction = 15;
    internal static Dictionary<int, int>? OtherStances { get => OwnOtherStances.Now; set => OwnOtherStances.Now = value; }
    static readonly Setting<Dictionary<int, int>?> OwnOtherStances = new(null);
    public static bool IsClass(long vocation) => vocation is >= 0 and < 100 && Of((int)vocation).Length > 0;
    /// <summary>Whether the class has the skill, whatever its number.</summary>
    public static bool Knows(int vocation, int skill) => AllOf(vocation).Any(s => s.Id == skill);
    public static bool KnowsGroup(int vocation, int group) => Has(vocation, group) || (Data.Sets?.Values.Any(set => set.Contains(group) && set.Any(g => Has(vocation, g))) ?? false);
    static bool Has(int vocation, int group) => AllOf(vocation).Any(s => !s.Passive && s.Group == group);
    /// <summary>The groups that stand in the same place one after the other, or only the group itself.</summary>
    public static int[] Together(int group) => Data.Sets?.Values.FirstOrDefault(set => set.Contains(group)) ?? [group];

    /// <summary>
    /// Which of several skills stands in a place: place and number from 1. The passives of the original did this on the server (ChooseSkillGroupInSet in combat/passive),
    /// for example fire or ice for class 3. Those that change it during a fight are not built.
    /// </summary>
    static readonly Dictionary<int, (int Set, int Pick)[]> Places = new()
    {
        [1010041] = [(1013020, 1), (1013022, 1), (1013023, 1)], [1010042] = [(1013020, 2), (1013022, 2), (1013023, 2)], [1010096] = [(1013055, 2)], [1020089] = [(1023024, 2)],
        [1040042] = [(1043101, 2), (1043105, 2)], [1040043] = [(1043101, 1), (1043105, 1)], [1040353] = [(1043056, 2)], [1050044] = [(1053060, 2)],
        [1050104] = [(1053003, 2), (1053014, 2), (1053015, 2), (1052025, 2), (1053001, 3)], [1050105] = [(1053003, 1), (1053014, 1), (1053015, 1), (1052025, 1), (1053001, 1)],
        [1050118] = [(1052028, 2)], [1050119] = [(1052028, 1)], [1050120] = [(1052028, 3)], [1050129] = [(1053022, 2)], [1060078] = [(1063008, 1)], [1060212] = [(1063008, 2)],
        [1080023] = [(1083021, 2), (1083023, 2), (1083020, 2), (1083014, 2)], [1110009] = [(1113006, 2)], [1111042] = [(1114008, 1)],
        [1226] = [(1023022, 2)], [1605] = [(1063001, 2)], [1632] = [(1063037, 2)],
    };

    /// <summary>The property for it (287): {[place] = number}. A choice between skills has a place of its own.</summary>
    public const int Variant = 287;
    const long ChoicePlace = 2_000_000_000;
    public static LuaTable Variants(int vocation, LuaTable? preferences, Growth? growth = null)
    {
        var t = new LuaTable();
        foreach (int passive in PassivesOf(vocation, preferences, growth)) foreach (var (set, pick) in Places.GetValueOrDefault(passive, [])) t.Set((long)set, (long)pick);
        int mastery = (int)MasteryOf(preferences) + 1;
        foreach (var pick in Page(preferences?[(long)Chosen] as LuaTable, mastery, ConfigurationOf(preferences, mastery))?.Hash ?? [])
            if (pick is { Key: long choice, Value: long number } && OptionOf(vocation, choice, number) is { Skill.Passive: false }) t.Set(ChoicePlace + choice, number);
        return t;
    }
    /// <summary>Skills of every class, such as 1000011, which the client sends with each jump. Only as long as they do nothing on the server.</summary>
    public static bool IsShared(int skill) => skill == PlacesMark || skill / 10000 == 100 && HeartOf(skill) is null && HitsOf(skill) is null && GainsOf(skill).Length == 0 && GivesOf(skill).Length == 0;
    public static Passive? PassiveOf(int id) => Data.Passives.GetValueOrDefault(id);
    /// <summary>Whether the skill is one of a choice in the skill book and not in the book itself.</summary>
    public static bool IsChoice(int vocation, int skill) => Of(vocation).All(s => s.Id != skill) && ChoicesOf(vocation).Any(c => c.Options.Any(o => o.Adds.Prepend(o.Skill).Any(s => !s.Passive && s.Id == skill)));
    /// <summary>What counts in a fight now: the passives of the class and of the way of fighting in use, those chosen for it and those of its glyphs.</summary>
    public static int[] PassivesOf(int vocation, LuaTable? preferences, Growth? growth = null) => [.. Of(vocation).Where(s => s.Passive).Select(s => s.Id).Concat(Unlocked(vocation, preferences, growth))
        .Concat(Groundwork.Of(vocation, MasteryOf(preferences) == 1).Where(Data.Passives.ContainsKey))
        .Concat(Picked(vocation, preferences, (int)MasteryOf(preferences) + 1).Where(o => o.Skill.Passive).Select(o => o.Skill.Id)).Concat(GlyphsOn(vocation, preferences).Select(g => g.Passive).Where(p => p != 0)).Distinct()];
    /// <summary>The glyphs that are switched on for the way of fighting and the configuration in use.</summary>
    public static IEnumerable<Glyph> GlyphsOn(int vocation, LuaTable? preferences)
    {
        int mastery = (int)MasteryOf(preferences) + 1;
        var page = Page(preferences?[(long)GlyphPages] as LuaTable, mastery, ConfigurationOf(preferences, mastery));
        return GlyphsOf(vocation).Where(g => page?[(long)g.Id] is true);
    }
    static Skill[] Of(int vocation) => Data.Skills.GetValueOrDefault(vocation, []);
    // The skill book lists both pages. Casts use only the current page, including skills granted by a choice.
    public static bool HasTalentFor(int vocation, int skill, LuaTable? preferences) =>
        !IsChoice(vocation, skill) || Picked(vocation, preferences, (int)MasteryOf(preferences) + 1)
            .Any(o => o.Adds.Prepend(o.Skill).Any(s => !s.Passive && s.Id == skill));

    // A single-mastery book puts most attacks in the shared section. Keep the order of the book.
    static IEnumerable<Skill> Defaults(int vocation, int mastery)
    {
        bool shared = mastery == 1 && !HasMastery(vocation, 2);
        return Of(vocation).Where(s => !s.Passive && !s.Extra && s.Group != 0 && (s.Mastery == mastery || shared && s.Mastery == 0));
    }

    public static Choice[] ChoicesOf(int vocation) => Data.Choices?.GetValueOrDefault(vocation) ?? [];
    internal static IEnumerable<Skill> AllOf(int vocation) => Of(vocation).Concat(ChoicesOf(vocation).SelectMany(c => c.Options).SelectMany(o => o.Adds.Prepend(o.Skill)))
        .Concat(Of(vocation).SelectMany(s => UpgradeOf(s.Id, s.Passive)?.Steps ?? []).SelectMany(s => s.Adds));

    // prop_combat_skill_choice: [mastery][configuration] = {[choice] = 1 to 3}. Message 35 chooses, 326 is the answer.
    public const int Chosen = 494, Choose = 35, ChoiceMade = 326, Configurations = 5;
    // prop_base_skill_mastery (0 or 1), prop_combat_config_index, prop_combat_remnant_pages and _point, prop_switch_mastery
    public const int Mastery = 7, Configuration = 1386, GlyphPages = 491, GlyphPoints = 492, MayChangeMastery = 1015;
    // Client to server: other way of fighting (1 or 2), other configuration (answer 479), glyph on or off
    public const int ChangeMastery = 492, ChangeConfiguration = 378, ConfigurationChanged = 479, ConfigurationSync = 187, SwitchGlyph = 294;
    /// <summary>Our own rule: the skill book has room for seven glyphs. How many points there were at which level is not in the client.</summary>
    public const int MostGlyphPoints = 7;

    public static long MasteryOf(LuaTable? preferences) => preferences?[(long)Mastery] is 1L ? 1 : 0;
    /// <summary>The configuration in use, 1 to 5, for the first or second way of fighting (1 or 2).</summary>
    public static int ConfigurationOf(LuaTable? preferences, int mastery) =>
        (preferences?[(long)Configuration] as LuaTable)?.Array.ElementAtOrDefault(mastery - 1) is long n and >= 1 and <= Configurations ? (int)n : 1;
    public static LuaTable ConfigurationsOf(LuaTable? preferences) => new((long)ConfigurationOf(preferences, 1), (long)ConfigurationOf(preferences, 2));
    public static bool HasMastery(int vocation, int mastery) => Of(vocation).Any(s => !s.Passive && s.Mastery == mastery);

    public static IEnumerable<Glyph> GlyphsOf(int vocation) => (Data.Glyphs ?? []).Where(g => g.Classes.Contains(vocation));
    /// <summary>The glyphs that are switched on, in the form they are saved: [mastery][configuration] = {[glyph] = true}. Null if the switch is not possible.</summary>
    public static LuaTable? WithGlyph(LuaTable? preferences, int vocation, long id, bool on, int mastery, int configuration)
    {
        if (GlyphsOf(vocation).FirstOrDefault(g => g.Id == id) is not { } glyph || glyph.Mastery != 0 && glyph.Mastery != mastery) return null;
        var saved = preferences?[(long)GlyphPages] as LuaTable;
        var all = new LuaTable();
        for (int m = 1; m <= 2; m++)
        {
            var pages = new LuaTable();
            for (int c = 1; c <= Configurations; c++)
            {
                var page = new LuaTable();
                bool here = m == mastery && c == configuration;
                foreach (var (key, _) in Page(saved, m, c)?.Hash ?? []) if (!here || !Equals(key, id)) page.Set(key, true);
                if (here && on) page.Set(id, true);
                if (here && on && Points(vocation, page) > MostGlyphPoints) return null;
                pages.Array.Add(page);
            }
            all.Array.Add(pages);
        }
        return all;
    }
    static int Points(int vocation, LuaTable? page) => GlyphsOf(vocation).Where(g => page?[(long)g.Id] is true).Sum(g => g.Cost);

    /// <summary>The property for the client: every glyph of the class is learned, and what is switched on with the points it takes.</summary>
    public static LuaTable Pages(int vocation, LuaTable? preferences)
    {
        var study = new LuaTable();
        foreach (var g in GlyphsOf(vocation)) study.Set((long)g.Id, true);
        var all = new LuaTable().Set("study", study);
        for (int m = 1; m <= 2; m++)
        {
            var pages = new LuaTable();
            for (int c = 1; c <= Configurations; c++)
            {
                var saved = Page(preferences?[(long)GlyphPages] as LuaTable, m, c);
                var page = new LuaTable().Set("point_used", (long)Points(vocation, saved));
                foreach (var g in GlyphsOf(vocation)) if (saved?[(long)g.Id] is true) page.Set((long)g.Id, true);
                pages.Array.Add(page);
            }
            all.Array.Add(pages);
        }
        return all;
    }

    /// <summary>
    /// What lies on the two mouse buttons as long as the player has not chosen it: the attack of the class, whose number goes on with 1, and the heavy one with 2. A way of fighting
    /// without them in the book begins with its first skills that never rest. Skills of Blade Heart have the number of no class: a click would use them up for the whole group.
    /// </summary>
    public static LuaTable MouseSkills(int vocation) => OnButtons(way =>
    {
        var book = Of(vocation).Where(s => !s.Passive && !s.Extra && s.Group != 0 && s.Id / 10_000 == 101 + vocation && (s.Mastery == way || s.Mastery == 0) && RescueOf(s.Id) is null).ToArray();
        long? Attack(int button) => book.Where(s => s.Id / 1000 % 10 == button && s.Cooldown < 10_000).OrderBy(s => s.Mastery == 0).FirstOrDefault()?.Group;
        long?[] two = [Attack(1), Attack(2)];
        foreach (long other in book.Where(s => s.Mastery == way).OrderBy(s => s.Cooldown > 0).Select(s => (long)s.Group))
            if (!two.Contains(other) && Array.IndexOf(two, null) is >= 0 and var free) two[free] = other;
        return two;
    });
    /// <summary>What it was until December 2026: for some classes Blade Heart, or nothing but skills that rest. Characters who have used a second configuration have it saved.</summary>
    public static LuaTable FormerMouseSkills(int vocation) => OnButtons(way =>
        [.. Of(vocation).Where(s => !s.Passive && !s.Extra && s.Mastery == way && s.Group != 0).OrderBy(s => s.Cooldown > 0).Take(2).Select(s => (long?)s.Group)]);
    static LuaTable OnButtons(Func<int, long?[]> of) => new([.. Enumerable.Range(1, 2).Select(way => (object?)new LuaTable([.. Enumerable.Range(0, Configurations)
        .Select(_ => (object?)new LuaTable([.. of(way).Select(g => (object?)g)]))]))]);
    public static Option? OptionOf(int vocation, long choice, long pick) =>
        ChoicesOf(vocation).FirstOrDefault(c => c.Id == choice)?.Options is { } options && pick >= 1 && pick <= options.Length ? options[pick - 1] : null;

    /// <summary>Which option of each choice is chosen, for the way of fighting and the configuration in use.</summary>
    public static Dictionary<long, int> PicksOf(LuaTable? preferences)
    {
        int mastery = (int)MasteryOf(preferences) + 1;
        var picks = new Dictionary<long, int>();
        foreach (var (key, value) in Page(preferences?[(long)Chosen] as LuaTable, mastery, ConfigurationOf(preferences, mastery))?.Hash ?? []) if (key is long choice && value is long pick) picks[choice] = (int)pick;
        return picks;
    }

    static LuaTable? Page(LuaTable? chosen, int mastery, int configuration) =>
        (chosen?.Array.ElementAtOrDefault(mastery - 1) as LuaTable)?.Array.ElementAtOrDefault(configuration - 1) as LuaTable;

    /// <summary>All choices of a character in the form the client expects, with one more if it is given. Always a new table.</summary>
    public static LuaTable Choices(LuaTable? chosen, long mastery = 0, long configuration = 0, long choice = 0, long pick = 0)
    {
        var all = new LuaTable();
        for (int m = 1; m <= 2; m++)
        {
            var pages = new LuaTable();
            for (int c = 1; c <= Configurations; c++)
            {
                var page = new LuaTable();
                bool here = m == mastery && c == configuration;
                foreach (var (key, value) in Page(chosen, m, c)?.Hash ?? []) if (!here || !Equals(key, choice)) page.Set(key, value);
                pages.Array.Add(here ? page.Set(choice, pick) : page);
            }
            all.Array.Add(pages);
        }
        return all;
    }

    /// <summary>The chosen options that count now: of both masteries, each in the configuration in use.</summary>
    static IEnumerable<Option> Picked(int vocation, LuaTable? preferences, int only = 0) =>
        from mastery in Enumerable.Range(1, 2)
        where only == 0 || mastery == only
        from pick in Page(preferences?[(long)Chosen] as LuaTable, mastery, ConfigurationOf(preferences, mastery))?.Hash ?? []
        let option = pick is { Key: long choice, Value: long number } ? OptionOf(vocation, choice, number) : null
        where option is not null
        select option;

    /// <summary>Sprint (1000001, 1000002, 1000019), sitting down and getting up (1000003, 1000004), jumps (1000011, 1000012), slow fall (1000060 to 1000062),
    /// on a mount the jump from a standstill, which is also how flying starts (1000036), and touching down (1000040). The other flying skills need no entry: seen in the game, the boost works without.</summary>
    static readonly int[] Movement = [1000001, 1000002, 1000003, 1000004, 1000011, 1000012, 1000019, 1000036, 1000040, 1000060, 1000061, 1000062, GlideSkill, PlacesMark];
    /// <summary>With this skill the leader of a group chooses the place of a mark on the ground (modules/team/team_mark, SetTeamMark). The mark itself comes with message 331.</summary>
    public const int PlacesMark = 8;
    public const int GlideSkill = 1000065, GlideBuff = 1090017;
    public const int LandingBuff = 1090040;
    public const int SprintSkill = 1000001, SprintBuff = 1090002;

    /// <summary>The levels of a skill or passive, from the first on (skill_upgrade). Mastery is 0 if it counts for both ways of fighting.</summary>
    public sealed record Upgrade(int Mastery, Step[] Steps);
    /// <summary>
    /// A level comes on its own with the level of the character or with a quest, whatever is first, but not before the skill in Before has its level.
    /// It brings passives, More only while the way of fighting is the one of the skill, and skills that get the same level as this one.
    /// </summary>
    public sealed record Step(int Level, int Quest, int[]? Before, int Passive, int PassiveMastery, int[] More, Skill[] Adds);
    /// <summary>What decides about the levels of skills. Free: everything a quest unlocks counts as unlocked. Strict: a skill only comes with its first level, as in the original.</summary>
    /// <param name="Taught">Skills that a passive in use has taught (StudySkill), such as the second step of a glyph.</param>
    public sealed record Growth(int Level, bool Free, IReadOnlySet<int> Done, bool Strict = false, IReadOnlyCollection<int>? Taught = null);

    static Upgrade? UpgradeOf(int id, bool passive) => (passive ? Data.PassiveUpgrades : Data.Upgrades)?.GetValueOrDefault(id);

    /// <summary>
    /// The level of every skill of the class, by the rules of combat/combat_skill_upgrade (check_auto_learn). Without <see cref="Growth.Strict"/> everything has at least level 1:
    /// our own rule for servers that want it (skillsByLevel false), and the levels cost no money. With it those that have not come yet are not in the list.
    /// </summary>
    public static Dictionary<(int Id, bool Passive), int> LevelsOf(int vocation, Growth? growth) => LevelsOf(Of(vocation), UpgradeOf, growth);

    public static Dictionary<(int Id, bool Passive), int> LevelsOf(Skill[] skills, Func<int, bool, Upgrade?> upgradeOf, Growth? growth)
    {
        var levels = skills.Select(s => (s.Id, s.Passive)).Distinct().ToDictionary(s => s, _ => 1);
        if (growth is null) return levels;
        if (growth.Strict)
        {
            // Those that belong to another skill come along with it.
            var own = skills.Where(s => !s.Extra && upgradeOf(s.Id, s.Passive) is { Steps.Length: > 0 }).Select(s => (s.Id, s.Passive)).ToHashSet();
            foreach (var s in own.Concat(own.SelectMany(s => upgradeOf(s.Id, s.Passive)!.Steps.SelectMany(x => x.Adds).Select(a => (a.Id, a.Passive)))).Where(levels.ContainsKey).ToArray()) levels[s] = 0;
            // Two classes begin at level 10 in the original. Whoever plays one earlier here has what they begin with.
            int first = own.Where(s => !s.Passive).Select(s => upgradeOf(s.Id, false)!.Steps[0].Level).DefaultIfEmpty(0).Min();
            if (growth.Level < first) growth = growth with { Level = first };
        }
        bool Open(Step s) => (growth.Free && s.Quest != 0 || s.Quest != 0 && growth.Done.Contains(s.Quest) || growth.Level >= s.Level)
            && (s.Before is not [var kind, var id, var least] || levels.GetValueOrDefault((id, kind == 2)) >= least);
        var book = skills.Where(s => !s.Extra).DistinctBy(s => (s.Id, s.Passive)).ToArray();
        for (bool more = true; more;)
        {
            more = false;
            foreach (var s in book)
            {
                if (upgradeOf(s.Id, s.Passive) is not { } up) continue;
                int had = levels[(s.Id, s.Passive)], has = had;
                while (has < up.Steps.Length && Open(up.Steps[has])) has++;
                if (has > had) { levels[(s.Id, s.Passive)] = has; more = true; }
                foreach (var add in up.Steps.Take(has).SelectMany(x => x.Adds))
                {
                    int most = Math.Min(has, Math.Max(1, upgradeOf(add.Id, add.Passive)?.Steps.Length ?? 1));
                    if (levels.GetValueOrDefault((add.Id, add.Passive)) < most) { levels[(add.Id, add.Passive)] = most; more = true; }
                }
            }
        }
        if (growth.Strict) foreach (var none in levels.Where(l => l.Value == 0).Select(l => l.Key).ToArray()) levels.Remove(none);
        return levels;
    }

    public static bool IsInBook(int vocation, int skill, bool passive) => Of(vocation).Any(s => s.Id == skill && s.Passive == passive && !s.Extra);

    /// <summary>Whether a skill of the book has not come yet. About one that is not in the book itself nothing is known, it belongs to another.</summary>
    public static bool IsStillLocked(int vocation, int skill, Growth growth) => growth.Strict && Of(vocation).Any(s => s.Id == skill && !s.Passive && !s.Extra) && !LevelsOf(vocation, growth).ContainsKey((skill, false));

    /// <summary>The passives that come with the levels of the skills, for the way of fighting in use. Those of a choice come with its first level.</summary>
    static IEnumerable<int> Unlocked(int vocation, LuaTable? preferences, Growth? growth)
    {
        if (growth is null) return [];
        int mastery = (int)MasteryOf(preferences) + 1;
        IEnumerable<int> With(Upgrade up, int level) => up.Steps.Take(level).SelectMany(s =>
            (up.Mastery == 0 || up.Mastery == mastery ? s.More : []).Concat(s.PassiveMastery == 0 || s.PassiveMastery == mastery ? [s.Passive] : []));
        return LevelsOf(vocation, growth).Select(l => (Up: UpgradeOf(l.Key.Id, l.Key.Passive), Level: l.Value))
            .Concat(Picked(vocation, preferences, mastery).Select(o => (Up: UpgradeOf(o.Skill.Id, o.Skill.Passive), Level: 1)))
            .Where(l => l.Up is not null).SelectMany(l => With(l.Up!, l.Level)).Where(id => id != 0);
    }

    /// <summary>Every skill of the class with its level, and of the choices what the player has chosen.</summary>
    public static LuaTable Learned(int vocation, bool passive, LuaTable? preferences = null, Growth? growth = null)
    {
        var t = new LuaTable();
        foreach (var (s, level) in LevelsOf(vocation, growth)) if (s.Passive == passive) t.Set(s.Id, level);
        foreach (var s in Picked(vocation, preferences).SelectMany(o => o.Adds.Prepend(o.Skill))) if (s.Passive == passive && t[s.Id] is null) t.Set(s.Id, 1);
        // Movement skills of every class are in no vocation table. The client looks for the sprint among the learned ones.
        if (!passive) foreach (int id in Movement) t.Set(id, 1);
        if (!passive) foreach (int id in growth?.Taught ?? []) if (t[id] is null) t.Set(id, 1);
        return t;
    }

    /// <summary>What a new character wears: slot and item template.</summary>
    public static Dictionary<int, long> StartEquips(int vocation) => Data.Equips.GetValueOrDefault(vocation, []);

    /// <summary>By level: damage and health of a simple fighter, health of a tough one, share of the damage a simple one keeps off.</summary>
    public static double[] Fighter(int level) => Data.Fighters[level];
    /// <summary>The attribute that makes the class strong, such as prop_num_add_str.</summary>
    public static string MainOf(int vocation) => Data.Mains.GetValueOrDefault(vocation, "prop_num_add_str");
    /// <summary>The same for one of its ways of fighting, by the number of the mastery.</summary>
    public static Way WayOf(int vocation, int mastery) => Data.Ways?.GetValueOrDefault(vocation) is { Length: > 0 } all ? all[Math.Clamp(mastery, 0, all.Length - 1)] : new(MainOf(vocation), 0);
    public static bool HasMeaning(string prop) => Data.Meanings?.ContainsKey(prop) == true;
    /// <summary>What a value of equipment gives a kind of fighter: usually itself, but some are critical hits for one and health for another (prop_mastery). The hints of the client say so too.</summary>
    public static IEnumerable<(string Prop, double Share)> MeaningOf(string prop, int kind) => Data.Meanings?.GetValueOrDefault(prop) is { } all ? all.GetValueOrDefault(kind, []).Select(p => (p.Key, p.Value)) : [(prop, 1)];

    public static int WeaponType(int vocation) => Data.Weapons.GetValueOrDefault(vocation);

    /// <summary>The names of the skill configurations: [mastery + 1][configuration].</summary>
    public static LuaTable ConfigNames(LuaTable? names = null)
    {
        // Only nil lets the selector use its localized label. Older saves have a blank first label.
        LuaTable PageNames(int index)
        {
            var page = new LuaTable();
            if (names?.Array.ElementAtOrDefault(index) is LuaTable saved)
                foreach (var name in saved.Array.Take(Configurations))
                    page.Array.Add(name is string { Length: > 0 } ? name : null);
            return page;
        }
        return new(PageNames(0), PageNames(1));
    }

    /// <summary>
    /// The action bars: [mastery][configuration][bar][slot] = { type, id }, type 1 is a skill. The skills fill the eight places of the first bar that are to be seen, then those of
    /// the second: first those of the way of fighting, then those that both ways share, without the two on the mouse. If they only come with the levels, those that are there
    /// stand in the order in which they came, so that a new one never moves the others.
    /// </summary>
    public static LuaTable Bars(int vocation, Growth? growth = null)
    {
        const int Seen = 8;
        var has = growth is { Strict: true } ? LevelsOf(vocation, growth) : null;
        IEnumerable<Skill> book = Of(vocation).Where(s => !s.Passive && !s.Extra);
        if (has is not null) book = book.Where(s => has.ContainsKey((s.Id, false))).OrderBy(s => UpgradeOf(s.Id, false) is { Steps: [var one, ..] } ? one.Level : 0);
        else book = book.OrderBy(s => s.Mastery == 0);
        var bars = new LuaTable().Set("singleBars", new LuaTable());
        var mouse = MouseSkills(vocation);
        for (int mastery = 0; mastery < 2; mastery++)
        {
            var clicks = ((LuaTable)((LuaTable)mouse.Array[mastery]!).Array[0]!).Array;
            var all = book.Where(s => (s.Mastery == mastery + 1 || s.Mastery == 0) && !clicks.Contains((long)s.Group)).Take(2 * Seen).Select(s => (object?)new LuaTable().Set("type", 1).Set("id", s.Group)).ToArray();
            bars.Set((long)mastery, new LuaTable(new LuaTable(new LuaTable([.. all.Take(Seen)]), new LuaTable([.. all.Skip(Seen)]))));
        }
        return bars;
    }

    const long FirstCreated = 5_000_000, LastCreated = 5_999_999;
    static long _nextUid = FirstCreated;
    public static long NextUid() => Interlocked.Increment(ref _nextUid);
    /// <summary>Whether it did not come from the client's data but was put there while the server runs.</summary>
    public static bool IsCreated(long uid) => uid is > FirstCreated and <= LastCreated;

    /// <summary>The posts the classes practise on in the original. The first one the client has is taken.</summary>
    static readonly int[] Posts = [20695, 11406, 20953, 1220, 1];
    /// <summary>One to practise on in front of the player, as strong as an enemy of this level and with very much health.</summary>
    public static Quests.Npc? Post(int level, Place at) => Posts.Append(615).Select(tid => Create(tid, at)).FirstOrDefault(n => n is not null) is { } post ? post with { Level = level, Size = 1000, Dummy = true } : null;

    /// <summary>An enemy in front of the player, for testing.</summary>
    public static Quests.Npc? Create(int tid, Place at) => Data.Monsters.TryGetValue(tid, out var template)
        ? new(tid, Interlocked.Increment(ref _nextUid), (float)(at.X + 300 * Math.Cos(at.Face * Math.PI / 180)), (float)(at.Y + 300 * Math.Sin(at.Face * Math.PI / 180)), (float)at.Z, (float)at.Face + 180, template) : null;
}
