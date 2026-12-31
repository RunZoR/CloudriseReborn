using System.Collections.Concurrent;

namespace CloudriseReborn;

/// <summary>
/// Lines a player says by himself when he uses a skill or something happens to him. The window beside the skills (addons/TeamShout) only saves what is wanted. Who speaks are programs of the
/// client, buffs that wait for a skill, a fall or a victory (combat/buff/450223 to 450242). What they took from a script of the original server is here and in Game.Shouts.cs.
/// </summary>
static class Shouts
{
    public const string Script = "scripts/common/teamshout.lua", Key = "shouts"; // among the settings of the character
    /// <summary>Lines with it can be hidden in the settings of the chat.</summary>
    public const string Mark = "[teamshout]";
    const string Value = "\0\0TeamShout.", Tid = "SkillTid"; // the last one is only for the server: the skill behind a number of the list
    public const int Plans = 6, Longest = 60;

    /// <summary>The moments in the order of the window.</summary>
    public enum Moment { None, Arrives, Falls, Leaves, Defeats, JoinsGuild, GuildGrows, JoinsGroup, GroupGrows }

    /// <summary>Who speaks for each of the six plans for a skill, and who for falling and for defeating somebody.</summary>
    static readonly int[] OfPlans = [450223, 450224, 450225, 450226, 450241, 450242];
    const int OfFalls = 450234, OfDefeats = 450235;
    public static readonly int[] Speakers = [.. OfPlans, OfFalls, OfDefeats];
    public static readonly (string Kind, int Id)[] Programs = [.. Speakers.Select(b => ("buff", b))];

    static readonly (string Word, int Channel)[] Channels = [("teamchannel", 2), ("normalchannel", 0), ("guildchannel", 6)];

    /// <summary>Lists: the skills the window offers to each class, in its order. Words: the English names of skills and enemies by the original ones.</summary>
    public sealed record File(Dictionary<int, int[]> Lists, Dictionary<string, string> Words);
    static readonly Lazy<File> _file = new(() => Content.Bytes("shouts.json") is null ? new([], []) : Content.Load<File>("shouts.json"));
    static readonly ConcurrentDictionary<(int Vocation, int Number), int> _learned = [];

    static LuaTable Of(LuaTable? preferences) => preferences?[Key] as LuaTable ?? new();
    static bool IsMoments(LuaTable saved) => saved["SelectType"] is 2L;

    /// <summary>What the window reads, by the names of the client. TransCV: the texts are no longer in the oldest form, it need not convert them.</summary>
    public static LuaTable Values(LuaTable? preferences)
    {
        var saved = Of(preferences);
        var values = new LuaTable().Set(Value + "TransCV", true);
        foreach (var name in new[] { "SelectType", "Plan" }) if (saved[name] is null) values.Set(Value + name, 1L);
        foreach (var (name, value) in saved.Hash) if (name is string n && !n.StartsWith(Tid, StringComparison.Ordinal)) values.Set(Value + n, value);
        return values;
    }

    /// <summary>One message of the window. Null if it makes no sense, otherwise the settings with it and what the client has to know.</summary>
    public static (LuaTable Next, LuaTable Changed)? Do(LuaTable? preferences, string what, object?[] a)
    {
        var saved = Of(preferences);
        bool moments = IsMoments(saved);
        (string Name, object? Value)[]? news = (what, a) switch
        {
            ("SetShoutType", [long type and (1 or 2), ..]) => [("SelectType", type)],
            ("SelectPlan", [long plan and >= 1 and <= Plans, ..]) => [("Plan", plan)],
            ("SelectSkill", [long plan and >= 1 and <= Plans, long number and >= 1 and <= 200, false, ..]) => [("OSTSel" + plan, number)],
            ("SelectSkill", [long plan and >= 1 and <= Plans, long number and >= 1 and <= 200, ..]) => [("SkillSel" + plan, number)],
            ("SavePlan", [long plan and >= 1 and <= Plans, long number and >= 1 and <= 200, long skill and > 0 and < int.MaxValue, _, string text, ..]) when !moments && Clean(text) is { } line =>
                [("SkillSave" + plan, number), (Tid + plan, skill), ("SkillShoutText" + plan, line)],
            ("SavePlan", [long plan and >= 1 and <= Plans, long moment and >= 1 and <= (long)Moment.GroupGrows, null, string channels, string text, ..]) when moments && Clean(text) is { } line && Known(channels) is { Length: > 0 } where =>
                [("OSTSave" + plan, moment), ("OSCSave" + plan, where), ("OtherShoutText" + plan, line)],
            ("OnEnablePlan", [long plan and >= 1 and <= Plans, ..]) when saved[(moments ? "OSTSave" : "SkillSave") + plan] is long => [((moments ? "OSTEnable" : "Enable") + plan, saved[(moments ? "OSTEnable" : "Enable") + plan] is not true)],
            ("TransformCVValue", _) => [("TransCV", true)],
            _ => null,
        };
        if (news is null) return null;
        var changed = new LuaTable();
        foreach (var (name, value) in news)
        {
            saved = PlayerPreferences.With(saved, name, value);
            if (!name.StartsWith(Tid, StringComparison.Ordinal)) changed.Set(Value + name, value);
        }
        return (PlayerPreferences.With(preferences, Key, saved), changed);
    }

    /// <summary>Without the marks a text of the client can carry, such as pictures and links. Null if nothing is left or it is too long.</summary>
    static string? Clean(string text)
    {
        string line = string.Concat(text.Where(ch => ch is not ('[' or ']') && !char.IsControl(ch))).Trim();
        return line.Length is > 0 and <= Longest * 2 ? line : null; // the client counts to 60 before it puts its own words in
    }

    static string Known(string channels) => string.Concat(Channels.Where(c => channels.Contains(c.Word, StringComparison.Ordinal)).Select(c => "/" + c.Word));

    /// <summary>Everything the programs ask the player for, and which of them have to be there now.</summary>
    public static (Dictionary<string, object?> Notes, HashSet<int> Speaking) ForPrograms(LuaTable? preferences, int vocation)
    {
        var saved = Of(preferences);
        var notes = new Dictionary<string, object?>();
        var speaking = new HashSet<int>();
        int? Plan(Moment moment) => Enumerable.Range(1, Plans).Where(p => saved["OSTEnable" + p] is true && saved["OSTSave" + p] is long m && m == (long)moment).Select(p => (int?)p).FirstOrDefault();
        for (int p = 1; p <= Plans; p++)
        {
            foreach (var name in new[] { "SkillSave", "SkillShoutText", "OSTEnable", "OSCSave", "OtherShoutText" }) notes["TeamShout." + name + p] = saved[name + p];
            if (saved["Enable" + p] is not true || saved["SkillSave" + p] is not long number) continue;
            speaking.Add(OfPlans[p - 1]);
            if (saved[Tid + p] is long skill && !_file.Value.Lists.ContainsKey(vocation)) _learned[(vocation, (int)number)] = (int)skill;
        }
        if ((notes["TeamShout.KilledIndex"] = (long?)Plan(Moment.Falls)) is not null) speaking.Add(OfFalls);
        if ((notes["TeamShout.KillIndex"] = (long?)Plan(Moment.Defeats)) is not null) speaking.Add(OfDefeats);
        return (notes, speaking);
    }

    /// <summary>The skill behind a number of the window (GetVocationTeamShoutSkill of the original server).</summary>
    public static int SkillOf(int vocation, int number) => _file.Value.Lists.TryGetValue(vocation, out var list) ? list.ElementAtOrDefault(number - 1) : _learned.GetValueOrDefault((vocation, number));

    /// <summary>What is said at a moment no program waits for, and where.</summary>
    public static (string Text, int[] Channels)[] At(LuaTable? preferences, Moment moment, string me, string other)
    {
        var saved = Of(preferences);
        return [.. Enumerable.Range(1, Plans).Where(p => saved["OSTEnable" + p] is true && saved["OSTSave" + p] is long m && m == (long)moment && saved["OtherShoutText" + p] is string && saved["OSCSave" + p] is string)
            .Select(p => (((string)saved["OtherShoutText" + p]!).Replace("targetname", other).Replace("myname", me).Replace("skillname", ""),
                Channels.Where(c => ((string)saved["OSCSave" + p]!).Contains(c.Word, StringComparison.Ordinal)).Select(c => c.Channel).ToArray()))];
    }

    /// <summary>A name of the client's tables in English, like everything else this server says. The original server had its own language too (LocaleServerTraversal).</summary>
    public static string Say(string text)
    {
        string origin = text.StartsWith("L(\"", StringComparison.Ordinal) && text.EndsWith("\")", StringComparison.Ordinal) ? text[3..^2] : text;
        return _file.Value.Words.TryGetValue(origin, out var word) && word != "" ? word : origin;
    }
}
