namespace CloudriseReborn;

/// <summary>What the choices and glyphs of the skill book do, see <see cref="Talents"/>. Choosing them is in Game.Preferences.cs.</summary>
sealed partial class Game
{
    async Task<bool> TalentMessage(Connection c, int msg, object?[] a, CancellationToken stop)
    {
        if (msg != Talents.Look) return false;
        if (!c.InWorld || a is not [long whom, ..]) return true;
        LuaTable? theirs;
        lock (_world) theirs = _online.GetValueOrDefault(whom) is { InWorld: true } o ? o.Selected : null;
        if (theirs is not null) await c.Send(stop, Talents.Theirs, whom, Combat.Choices((theirs[IStorage.PreferenceKey] as LuaTable)?[(long)Combat.Chosen] as LuaTable));
        return true;
    }

    static readonly HashSet<int> NoQuests = [];
    /// <summary>What decides about the levels of its skills. `!unlock` stands in for the quests.</summary>
    static Combat.Growth GrowthOf(Connection c) => new(c.Items?.Level ?? Levels.First, c.Mounts?.Gift ?? false, c.Quests?.Done ?? (IReadOnlySet<int>)NoQuests, Config.Now.SkillsByLevel, c.Taught);

    /// <summary>In short how far its skills are, to see whether something has changed and for the log.</summary>
    static string SkillLevels(Connection c)
    {
        var all = Combat.LevelsOf(c.Items!.Vocation, GrowthOf(c));
        return $"{all.Count(s => !s.Key.Passive)} with {all.Where(s => !s.Key.Passive).Sum(s => s.Value)} levels, {all.Count(s => s.Key.Passive)} passives with {all.Where(s => s.Key.Passive).Sum(s => s.Value)}, {c.Passives.Length} passives count";
    }

    /// <summary>After a new level or a quest: skills may have a higher level, and passives and skills may be new.</summary>
    async Task SkillNews(Connection c, CancellationToken stop)
    {
        if (c.Items is not { } bag || c.Selected is not { } actor || c.Skills == "") return;
        await Relearn(c, stop);
        if (SkillLevels(c) is var now && now == c.Skills) return;
        c.Skills = now;
        var (growth, preferences) = (GrowthOf(c), actor[IStorage.PreferenceKey] as LuaTable);
        var levels = Combat.LevelsOf(bag.Vocation, growth);
        // The client shows its light, its sound and the icon of a new skill only if it hears of the level before the list changes. After a jump over many levels that would be too much.
        var risen = levels.Where(l => l.Value > c.SkillLevels.GetValueOrDefault(l.Key) && Combat.IsInBook(bag.Vocation, l.Key.Id, l.Key.Passive)).OrderBy(l => l.Key.Id).ToArray();
        c.SkillLevels = levels;
        if (risen.Length <= MostNews) foreach (var ((id, passive), level) in risen) await c.Send(stop, passive ? Talents.PassiveRisen : Talents.SkillRisen, id, level);
        await c.SendFrame(World.SyncUpdate, World.Learned(Pid(actor), bag.Vocation, preferences, growth), stop);
        // Who has never arranged the bars finds a new skill on them.
        if (growth.Strict && preferences?[(long)PlayerPreferences.Bars] is null) await c.SendFrame(World.SyncUpdate, World.Bars(Pid(actor), bag.Vocation, preferences, growth), stop);
        c.Log($"Skills: {now}{(risen.Length is > 0 and <= MostNews ? ", new: " + string.Join(", ", risen.Select(r => $"{r.Key.Id} level {r.Value}")) : "")}");
    }
    const int MostNews = 8;

    /// <summary>The client only looks up which skill stands in a place when it builds the bars.</summary>
    async Task RenewBars(long pid)
    {
        Connection? c;
        lock (_world) c = _online.GetValueOrDefault(pid);
        if (c is not { InWorld: true, Items: { } bag }) return;
        await c.Gate.WaitAsync(); // the settings may be changing
        try { if (c.Selected is { } actor && Pid(actor) == pid) c.Post(World.SyncUpdate, World.Bars(pid, bag.Vocation, actor[IStorage.PreferenceKey] as LuaTable, GrowthOf(c))); }
        catch (Exception e) when (e is InvalidOperationException or ArgumentException) { c.Log("Bars: " + e.Message); }
        finally { c.Gate.Release(); }
    }

    /// <summary>A passive teaches a skill for as long as it is there, or takes it away again. The client only lets the player use what is among his skills.</summary>
    void Teach(long pid, int skill, bool knows)
    {
        lock (_world)
        {
            if (_online.GetValueOrDefault(pid) is not { } c || c.Taught.Contains(skill) == knows) return;
            c.Taught = knows ? [.. c.Taught, skill] : [.. c.Taught.Where(s => s != skill)];
        }
        _ = Task.Run(() => RenewSkills(pid));
    }

    async Task RenewSkills(long pid)
    {
        Connection? c;
        lock (_world) c = _online.GetValueOrDefault(pid);
        if (c is not { InWorld: true, Items: { } bag }) return; // he hears it when he arrives
        await c.Gate.WaitAsync(); // the settings may be changing
        try { if (c.Selected is { } actor && Pid(actor) == pid) c.Post(World.SyncUpdate, World.Learned(pid, bag.Vocation, actor[IStorage.PreferenceKey] as LuaTable, GrowthOf(c))); }
        catch (Exception e) when (e is InvalidOperationException or ArgumentException) { c.Log("Skills: " + e.Message); }
        finally { c.Gate.Release(); }
    }

    const string SpiritKey = "spirit"; // among the settings of the character
    /// <summary>A Fox Mage keeps the creature she has caught, so that she can still call it after the next login.</summary>
    async Task KeepSpirit(long pid, int tid)
    {
        Connection? c;
        lock (_world) c = _online.GetValueOrDefault(pid);
        if (c is null) return;
        await c.Gate.WaitAsync();
        try
        {
            if (c.Selected is not { } actor || Pid(actor) != pid || !Holds(c)) return;
            var next = PlayerPreferences.With(actor[IStorage.PreferenceKey] as LuaTable, SpiritKey, (long)tid);
            c.Selected = PlayerPreferences.With(actor, IStorage.PreferenceKey, next);
            Store(c, IStorage.PreferenceKey, next);
        }
        finally { c.Gate.Release(); }
    }

    /// <summary>The passives of the character count from now on. Returns them.</summary>
    int[] Learn(Connection c)
    {
        var preferences = c.Selected![IStorage.PreferenceKey] as LuaTable;
        c.OfSuites = c.Items!.SuitePassives();
        c.Passives = [.. Combat.PassivesOf(c.Items.Vocation, preferences, GrowthOf(c)).Union(c.OfSuites)];
        // The passives of the stars only exist here, the client is not told of them.
        var stars = Astral.Gains(c.Items.Vocation, preferences);
        var special = Astral.Specials(stars).ToArray();
        _fight.Know(Pid(c.Selected), new(NameOf(c), c.Items.Vocation, (int)Combat.MasteryOf(preferences), c.Items.Level, c.Selected["prop_base_skeleton"] is null or 1L ? 0 : 1,
            Combat.PicksOf(preferences), Combat.Variants(c.Items.Vocation, preferences, GrowthOf(c)), Combat.LevelsOf(c.Items.Vocation, GrowthOf(c)), special.ToDictionary(s => s.Property, s => s.Value)) { Body = c.Selected["prop_base_skeleton"] is long and >= 1 and <= 3 and var body ? (int)body : 1, Caught = preferences?[SpiritKey] is long and > 0 and <= int.MaxValue and var caught ? (int)caught : 0 });
        _fight.Learn(Pid(c.Selected), c.Perks = new([.. c.Passives, .. special.SelectMany(s => s.Passives).Distinct()], [.. stars.Select(s => new Combat.Change(s.Key, s.Value, [])), .. c.Collected?.Has(Collectibles.Pearl) == true ? Collectibles.PearlGives : []]));
        return c.Passives;
    }

    /// <summary>After a change in the skill book: the client hears which passives are gone and which are new.</summary>
    async Task Relearn(Connection c, CancellationToken stop)
    {
        foreach (int id in await Unlearn(c, stop)) await c.Send(stop, Talents.Add, Pid(c.Selected!), id, 1);
    }

    /// <summary>The first half of it: the client loses the passives that are gone. Returns the new ones it still has to hear of.</summary>
    async Task<int[]> Unlearn(Connection c, CancellationToken stop)
    {
        int[] had = c.Passives, has = Learn(c);
        foreach (int id in had.Except(has)) await c.Send(stop, Talents.Remove, Pid(c.Selected!), id);
        return [.. has.Except(had)];
    }

    /// <summary>After other equipment: some sets bring passives or let a treasure map show more exactly where to dig.</summary>
    async Task SuiteNews(Connection c, CancellationToken stop)
    {
        if (c.Items is not { } bag || c.Selected is null || c.Skills == "") return; // on arrival he hears everything at once
        if (!bag.SuitePassives().SequenceEqual(c.OfSuites)) await Relearn(c, stop);
        if (AccuracyOf(bag) != c.Accuracy && bag.Maps().Length > 0) await SendTreasures(c, stop);
    }

    /// <summary>A skill from a choice has to be chosen.</summary>
    static bool HasTalentFor(Connection c, int skill) =>
        Combat.HasTalentFor(c.Items!.Vocation, skill, c.Selected![IStorage.PreferenceKey] as LuaTable);
}
