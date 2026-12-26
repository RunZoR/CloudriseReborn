using System.Text.Json;

namespace CloudriseReborn;

/// <summary>Skills and enemies. The data comes from the client's tables (see <see cref="Content"/>).</summary>
static class Combat
{
    public sealed record Skill(int Id, bool Passive, int Group, int Mastery, int Cooldown, bool Extra = false); // Extra: not in the book itself, so it does not go onto the first action bar
    /// <summary>A choice in the skill book (skill_choice): one of up to three skills. Level is the character level it needs, Adds are learned along with it.</summary>
    public sealed record Choice(int Id, Option[] Options);
    /// <summary>A glyph of the skill book (remnant_page). Mastery is 0 if both ways of fighting can use it.</summary>
    public sealed record Glyph(int Id, int Mastery, int Cost, int[] Classes);
    public sealed record Option(Skill Skill, int Level, Skill[] Adds);
    /// <summary>Range is the distance to the target. Shape, A and B: see <see cref="Fight"/>. Ratio is the share of the attack value, Amount comes on top. Pure damage ignores the defence. Unless: who has this buff is not hit again.</summary>
    public sealed record SkillHits(int Range, Hit[] Hits);
    public sealed record Hit(int Id, int Time, int Shape, double A, double B, double Ratio, int Max, double Amount = 0, bool Pure = false, int Unless = 0);
    /// <summary>An effect of a skill gives buffs: to the enemies in the area, to the player itself or to other players. Unless: not to those who have this buff.</summary>
    public sealed record Give(int Id, int Time, bool Enemies, bool Self, int Shape, double A, double B, int Max, int Unless, Given[] Buffs);
    /// <summary>Lasts is 0 if the buff has its usual time.</summary>
    public sealed record Given(int Buff, int Stack, int Lasts);
    /// <summary>Control: bits, see <see cref="Buffs"/>. Shown: whether the original server told the clients about it. Script: whether the client runs the script of the buff.</summary>
    public sealed record Buff(int Time, int Stacks, int Control, bool Shown, Change[] Changes, bool Script = false);
    /// <summary>What a buff changes. The value counts once per stack, or as often as the step of the stack says.</summary>
    public sealed record Change(string Prop, double Value, double[] Steps);
    /// <summary>A skill that can be used several times in a row. Its group has Most charges and gets one back in Time, a use takes Cost.</summary>
    public sealed record Charge(int Group, int Most, int Time, int Cost);
    /// <summary>What a skill costs: qi or points. Kind: see <see cref="Resources"/>.</summary>
    public sealed record Cost(bool Points, int Kind, double Value);
    /// <summary>What a skill gives. Resource 1 is health, 4 qi, 5 points. Property says of what the ratio is taken.</summary>
    public sealed record Gain(int Id, int Time, int Resource, bool Self, int Shape, double Radius, double Amount, int Property, double Ratio, int Max);
    sealed record File(Dictionary<int, Skill[]> Skills, Dictionary<int, SkillHits> Hits, Dictionary<int, int> Cooldowns, Dictionary<int, Charge> Charges, Dictionary<int, Cost[]> Costs, Dictionary<int, Gain[]> Gains, Dictionary<int, int[]> Points, Dictionary<int, Give[]> Gives, Dictionary<int, Buff> Buffs, Dictionary<int, Dictionary<string, JsonElement>> Monsters,
        Dictionary<int, Dictionary<int, long>> Equips, Dictionary<int, int> Weapons, Dictionary<int, double[]> Fighters, Dictionary<int, string> Mains, Dictionary<int, Choice[]>? Choices = null, Glyph[]? Glyphs = null);

    static readonly File Data = Content.Load<File>("combat.json");
    public static SkillHits? HitsOf(int skill) => Data.Hits.GetValueOrDefault(skill);
    /// <summary>How long a skill rests after its use, in milliseconds. 0 if it does not.</summary>
    public static int CooldownOf(int skill) => Data.Cooldowns.GetValueOrDefault(skill);
    public static Charge? ChargeOf(int skill) => Data.Charges.GetValueOrDefault(skill);
    public static Cost[] CostsOf(int skill) => Data.Costs.GetValueOrDefault(skill, []);
    public static Gain[] GainsOf(int skill) => Data.Gains.GetValueOrDefault(skill, []);
    public static Give[] GivesOf(int skill) => Data.Gives.GetValueOrDefault(skill, []);
    public static Buff? BuffOf(int tid) => Data.Buffs.GetValueOrDefault(tid);
    public static int PointsOf(int vocation, int mastery) => Data.Points.GetValueOrDefault(vocation, [0, 0])[mastery];
    /// <summary>A skill that heals and has no cooldown, for the self-test.</summary>
    public static int AnyHeal => Data.Gains.First(g => g.Value.Any(x => x is { Resource: 1, Property: 95, Ratio: > 0 }) && CooldownOf(g.Key) == 0 && !Data.Hits.ContainsKey(g.Key)).Key;
    public static bool IsClass(long vocation) => vocation is >= 0 and < 100 && Of((int)vocation).Length > 0;
    /// <summary>Whether the class has the skill, whatever its number.</summary>
    public static bool Knows(int vocation, int skill) => AllOf(vocation).Any(s => s.Id == skill);
    public static bool KnowsGroup(int vocation, int group) => AllOf(vocation).Any(s => !s.Passive && s.Group == group);
    /// <summary>Skills of every class, such as 1000011, which the client sends with each jump. Only as long as they do nothing on the server.</summary>
    public static bool IsShared(int skill) => skill / 10000 == 100 && HitsOf(skill) is null && GainsOf(skill).Length == 0 && GivesOf(skill).Length == 0;
    static Skill[] Of(int vocation) => Data.Skills.GetValueOrDefault(vocation, []);
    public static Choice[] ChoicesOf(int vocation) => Data.Choices?.GetValueOrDefault(vocation) ?? [];
    static IEnumerable<Skill> AllOf(int vocation) => Of(vocation).Concat(ChoicesOf(vocation).SelectMany(c => c.Options).SelectMany(o => o.Adds.Prepend(o.Skill)));

    // prop_combat_skill_choice: [mastery][configuration] = {[choice] = 1 to 3}. Message 35 chooses, 326 is the answer.
    public const int Chosen = 494, Choose = 35, ChoiceMade = 326, Configurations = 5;
    // prop_base_skill_mastery (0 or 1), prop_combat_config_index, prop_combat_remnant_pages and _point, prop_switch_mastery
    public const int Mastery = 7, Configuration = 1386, GlyphPages = 491, GlyphPoints = 492, MayChangeMastery = 1015;
    // Client to server: other way of fighting (1 or 2), other configuration (answer 479), glyph on or off
    public const int ChangeMastery = 492, ChangeConfiguration = 378, ConfigurationChanged = 479, SwitchGlyph = 294;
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

    /// <summary>Skills for the two mouse buttons as long as the player has not chosen any: the first two of each way of fighting that never rest.</summary>
    public static LuaTable MouseSkills(int vocation)
    {
        var all = new LuaTable();
        for (int m = 1; m <= 2; m++)
        {
            long[] two = [.. Of(vocation).Where(s => !s.Passive && !s.Extra && s.Mastery == m && s.Group != 0).OrderBy(s => s.Cooldown > 0).Take(2).Select(s => (long)s.Group)];
            all.Array.Add(new LuaTable([.. Enumerable.Range(0, Configurations).Select(_ => (object?)new LuaTable([.. two.Select(g => (object?)g)]))]));
        }
        return all;
    }
    public static Option? OptionOf(int vocation, long choice, long pick) =>
        ChoicesOf(vocation).FirstOrDefault(c => c.Id == choice)?.Options is { } options && pick >= 1 && pick <= options.Length ? options[pick - 1] : null;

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
    static IEnumerable<Option> Picked(int vocation, LuaTable? preferences) =>
        from mastery in Enumerable.Range(1, 2)
        from pick in Page(preferences?[(long)Chosen] as LuaTable, mastery, ConfigurationOf(preferences, mastery))?.Hash ?? []
        let option = pick is { Key: long choice, Value: long number } ? OptionOf(vocation, choice, number) : null
        where option is not null
        select option;

    /// <summary>Sprint (1000001, 1000002, 1000019), sitting down and getting up (1000003, 1000004), jumps (1000011, 1000012), slow fall (1000060 to 1000062),
    /// on a mount the jump from a standstill, which is also how flying starts (1000036), and touching down (1000040). The other flying skills need no entry.</summary>
    static readonly int[] Movement = [1000001, 1000002, 1000003, 1000004, 1000011, 1000012, 1000019, 1000036, 1000040, 1000060, 1000061, 1000062];
    public const int SprintSkill = 1000001, SprintBuff = 1090002;

    /// <summary>Every skill of the class at level 1, and of the choices what the player has chosen. Higher levels are not built yet.</summary>
    public static LuaTable Learned(int vocation, bool passive, LuaTable? preferences = null)
    {
        var t = new LuaTable();
        foreach (var s in Of(vocation)) if (s.Passive == passive && t[s.Id] is null) t.Set(s.Id, 1);
        foreach (var s in Picked(vocation, preferences).SelectMany(o => o.Adds.Prepend(o.Skill))) if (s.Passive == passive && t[s.Id] is null) t.Set(s.Id, 1);
        // Movement skills of every class are in no vocation table. The client looks for the sprint among the learned ones.
        if (!passive) foreach (int id in Movement) t.Set(id, 1);
        return t;
    }

    /// <summary>What a new character wears: slot and item template.</summary>
    public static Dictionary<int, long> StartEquips(int vocation) => Data.Equips.GetValueOrDefault(vocation, []);

    /// <summary>By level: damage and health of a simple fighter, health of a tough one, share of the damage a simple one keeps off.</summary>
    public static double[] Fighter(int level) => Data.Fighters[level];
    /// <summary>The attribute that makes the class strong, such as prop_num_add_str.</summary>
    public static string MainOf(int vocation) => Data.Mains.GetValueOrDefault(vocation, "prop_num_add_str");

    public static int WeaponType(int vocation) => Data.Weapons.GetValueOrDefault(vocation);

    /// <summary>The names of the skill configurations: [mastery + 1][configuration].</summary>
    public static LuaTable ConfigNames() => new(new LuaTable(""), new LuaTable(""));

    /// <summary>The action bars: [mastery][configuration][bar][slot] = { type, id }, type 1 is a skill. The skills fill the first bar.</summary>
    public static LuaTable Bars(int vocation)
    {
        var bars = new LuaTable().Set("singleBars", new LuaTable());
        for (int mastery = 0; mastery < 2; mastery++)
            bars.Set((long)mastery, new LuaTable(new LuaTable(new LuaTable([.. Of(vocation).Where(s => !s.Passive && !s.Extra && s.Mastery == mastery + 1).Take(12)
                .Select(s => (object?)new LuaTable().Set("type", 1).Set("id", s.Group))]))));
        return bars;
    }

    static long _nextUid = 5_000_000;

    /// <summary>An enemy in front of the player, for testing.</summary>
    public static Quests.Npc? Create(int tid, Place at) => Data.Monsters.TryGetValue(tid, out var template)
        ? new(tid, Interlocked.Increment(ref _nextUid), (float)(at.X + 300 * Math.Cos(at.Face * Math.PI / 180)), (float)(at.Y + 300 * Math.Sin(at.Face * Math.PI / 180)), (float)at.Z, (float)at.Face + 180, template) : null;
}
