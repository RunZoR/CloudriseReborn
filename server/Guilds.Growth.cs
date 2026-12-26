namespace CloudriseReborn;

/// <summary>Levels, tokens, abilities and the tasks of the week. The numbers come from the client, see <see cref="GuildRules"/>.</summary>
sealed partial class Guilds
{
    public const int Exp = 127, DayBegins = 787, WeekBegins = 691, AllAbilities = 210, OneAbility = 652, AllVotes = 530, OneVote = 112, AllTasks = 188, TaskCount = 107, ActivityNow = 276, MilestoneReached = 317;
    const int UseAbilities = 8; // the number of the right
    const long NotActivated = 8342059592154831987, TooFewTokens = 5425312826368609882, AlreadyBought = 6696742044901476926, LongestTime = 306128842280613596, NoAbility = 7760992967351606199,
        OnlyWeekly = -2515775521577540076, VotedAlready = 283608959585465995, NotVoted = 601821654764538290;
    static readonly TimeSpan AbilityTime = TimeSpan.FromDays(7), MostAbilityTime = TimeSpan.FromDays(28); // the client's own

    /// <summary>The tasks that something here counts for. The others need dungeons, arenas or events.</summary>
    public const int DailyLogin = 1, QuestDone = 3, NewMemberQuest = 13, NewMemberLevel = 14;

    // ---- time: a day begins at 6 in the morning, a week on Thursday, as the texts of the client say

    static DateTime Morning => DateTime.Now.AddHours(-6).Date;
    static string Text(DateTime day) => day.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);
    static string Today => Text(Morning);
    static string ThisWeek => Text(Morning.AddDays(-(((int)Morning.DayOfWeek - (int)DayOfWeek.Thursday + 7) % 7)));
    string _day = Today, _week = ThisWeek; // what the clients were told

    /// <summary>The points of a member as the client wants them: with the number of its own week above them, otherwise it shows 0.</summary>
    static long Points(long points) => (long)Math.Floor((DateTime.Now - new DateTime(2018, 1, 2, 4, 0, 0)).TotalDays / 7) << 48 | points;

    /// <summary>What belongs to a day or a week that is over does not count any more.</summary>
    static Guild Fresh(Guild g)
    {
        if (g.Day != Today) g = g with { Day = Today, DayExp = 0 };
        if (g.Week != ThisWeek) g = g with { Week = ThisWeek, Activity = 0, Tasks = new Dictionary<int, long>(), Kind = g.NextKind is 1 or 2 ? g.NextKind : g.Kind, NextKind = 0, Members = [.. g.Members.Select(m => m with { Points = 0 })] };
        return g;
    }

    /// <summary>Tells the players when a day or a week begins.</summary>
    void Calendar()
    {
        bool day = _day != Today, week = _week != ThisWeek;
        if (!day && !week) return;
        (_day, _week) = (Today, ThisWeek);
        foreach (var e in store.GuildEntries())
        {
            if (Load(e.Id) is not { } g) continue;
            if (day) TellAll(g, 0, DayBegins, g.Id);
            if (!week) continue;
            TellAll(g, 0, WeekBegins, g.Id);
            foreach (var (_, o) in Online(g)) SendTasks(o, g);
            TellAll(g, 0, Field, g.Id, "quest_progress_type", (long)g.Kind);
            TellAll(g, 0, Field, g.Id, "quest_progress_ready", 0L);
        }
    }

    // ---- experience and tokens

    static int DayLimit => Config.Now.Guild.DailyExperience;
    static long LeftToday(Guild g) => Math.Max(0, DayLimit - g.DayExp);

    /// <summary>The guild with this reward, up to the limit of the day.</summary>
    static Guild Rewarded(Guild g, long exp, long tokens)
    {
        var rule = Config.Now.Guild;
        exp = Math.Min((long)Math.Round(exp * rule.Experience), LeftToday(g));
        return Raised(g with { DayExp = g.DayExp + exp, Tokens = Math.Min(MostTokens, g.Tokens + (long)Math.Round(tokens * rule.Tokens)) }, exp);
    }
    const long MostTokens = 1_000_000;

    static Guild Raised(Guild g, long exp)
    {
        int level = g.Level;
        exp += g.Exp;
        while (GuildRules.ExpFor(level) is > 0 and var need && exp >= need) { exp -= need; level++; }
        return g with { Level = level, Exp = level >= GuildRules.HighestLevel ? 0 : exp };
    }

    /// <summary>Tells all members what is different now.</summary>
    void TellGrowth(Guild old, Guild now)
    {
        if (old.Exp != now.Exp || old.DayExp != now.DayExp || old.Level != now.Level) TellAll(now, 0, Exp, now.Id, now.Exp, LeftToday(now));
        if (old.Tokens != now.Tokens) TellAll(now, 0, Field, now.Id, "vitality", now.Tokens);
        if (old.Level != now.Level)
        {
            TellAll(now, 0, Field, now.Id, "lv", (long)now.Level);
            foreach (var (_, o) in Online(now)) SendAbilities(o, now); // others can be bought
        }
        if (PagesOf(old) != PagesOf(now)) TellAll(now, 0, BankPages, 0L, PagesOf(now));
        if (PlacesOf(old) != PlacesOf(now)) TellAll(now, 0, Field, now.Id, "member_capacity", PlacesOf(now));
    }

    /// <summary>For administrators: experience and tokens without any limit. False if the player has no guild.</summary>
    public bool Give(Connection c, long exp, long tokens)
    {
        lock (_lock)
        {
            if (GuildOf(PidOf(c)) is not { } g) return false;
            var now = Raised(g with { Tokens = Math.Clamp(g.Tokens + tokens, 0, MostTokens) }, exp);
            store.SaveGuild(now);
            TellGrowth(g, now);
            return true;
        }
    }

    // ---- abilities

    static bool Active(Guild g, int id) => g.Abilities.Any(a => a.Id == id && (a.Ends is null || a.Ends > DateTime.UtcNow));
    static bool Activated(Guild g, int id) => GuildRules.Abilities.GetValueOrDefault(id) is { } a && g.Level >= a.Level && (a.Needs == 0 || Active(g, a.Needs));
    static long PagesOf(Guild g) => 1 + g.Abilities.Sum(a => (long)(GuildRules.Abilities.GetValueOrDefault(a.Id)?.Pages ?? 0));
    static long PlacesOf(IEnumerable<int> abilities) => Capacity + abilities.Sum(a => (long)(GuildRules.Abilities.GetValueOrDefault(a)?.Places ?? 0));
    static long PlacesOf(Guild g) => PlacesOf(g.Abilities.Select(a => a.Id));

    /// <summary>Whether the guild of this player has the ability now.</summary>
    public bool Has(long pid, int ability) { lock (_lock) return GuildOf(pid) is { } g && Active(g, ability); }

    /// <summary>Whether two are in the same guild, and it has the ability.</summary>
    public bool Share(long one, long other, int ability) { lock (_lock) return GuildOf(one) is { } g && g.Members.Any(m => m.Pid == other) && Active(g, ability); }

    /// <summary>What experience for enemies is multiplied with.</summary>
    public double KillFactor(long pid) { lock (_lock) return GuildOf(pid) is { } g ? 1 + g.Abilities.Where(a => Active(g, a.Id)).Sum(a => GuildRules.KillBonus(a.Id)) : 1; }

    /// <summary>Buys an ability with the tokens of the guild. Returns a text for the player if it does not exist here.</summary>
    public string? BuyAbility(Connection c, long wish)
    {
        lock (_lock)
        {
            if (Mine(c, UseAbilities) is not { } g) return null;
            if (wish is < 1 or > 100_000 || GuildRules.Abilities.GetValueOrDefault((int)wish) is not { } kind) { Say(c, NoAbility); return null; }
            int id = (int)wish;
            if (!Activated(g, id)) { Say(c, NotActivated); return null; }
            var now = DateTime.UtcNow;
            var have = g.Abilities.FirstOrDefault(a => a.Id == id);
            if (have is not null && !kind.Weekly) { Say(c, AlreadyBought); return null; }
            bool running = have?.Ends > now;
            if (running && have!.Ends + AbilityTime > now + MostAbilityTime) { Say(c, LongestTime); return null; }
            if (!GuildRules.Works(id)) return "This guild ability does nothing on this server yet, so it cannot be bought.";
            if (g.Tokens < kind.Price) { Say(c, TooFewTokens); return null; }
            var bought = new Guild.Ability(id, running ? have!.Bought : now, kind.Weekly ? (running ? have!.Ends!.Value : now) + AbilityTime : null);
            var next = g with { Tokens = g.Tokens - kind.Price, Abilities = [.. g.Abilities.Where(a => a.Id != id), bought] };
            store.SaveGuild(next);
            TellAll(next, 0, OneAbility, g.Id, (long)id, AbilityState(next, id));
            foreach (var (other, k) in GuildRules.Abilities) if (k.Needs == id) TellAll(next, 0, OneAbility, g.Id, (long)other, AbilityState(next, other));
            TellGrowth(g, next);
            return null;
        }
    }

    /// <summary>A member would like to have this weekly ability, or not any more.</summary>
    public void Vote(Connection c, long wish, bool yes)
    {
        lock (_lock)
        {
            long pid = PidOf(c);
            if (GuildOf(pid) is not { } g) { Say(c, NoGuild); return; }
            if (wish is < 1 or > 100_000 || GuildRules.Abilities.GetValueOrDefault((int)wish) is not { } kind) { Say(c, NoAbility); return; }
            if (!kind.Weekly) { Say(c, OnlyWeekly); return; }
            var vote = new Guild.Vote(pid, (int)wish);
            if (g.Votes.Contains(vote) == yes) { Say(c, yes ? VotedAlready : NotVoted); return; }
            var next = g with { Votes = yes ? [.. g.Votes, vote] : [.. g.Votes.Where(v => v != vote)] };
            store.SaveGuild(next);
            TellAll(next, 0, OneVote, g.Id, new LuaTable().Set("ability_id", wish).Set("support_num", (long)next.Votes.Count(v => v.Ability == wish)).Set("pid", pid).Set("is_support", yes));
        }
    }

    static long Ms(DateTime t) => new DateTimeOffset(t).ToUnixTimeMilliseconds();

    /// <summary>What the client keeps about an ability. It reads all three without asking whether they are there.</summary>
    static LuaTable AbilityState(Guild g, int id)
    {
        var a = g.Abilities.FirstOrDefault(x => x.Id == id);
        return new LuaTable().Set("activate_time", Activated(g, id) ? Ms(g.Founded) : 0L).Set("buy_time", a is null ? 0L : Ms(a.Bought)).Set("usable_time", a?.Ends is { } end ? (long)(end - a.Bought).TotalMilliseconds : 0L);
    }

    void SendAbilities(Connection c, Guild g)
    {
        var all = new LuaTable();
        foreach (int id in GuildRules.Abilities.Keys) all.Set(id, AbilityState(g, id));
        Tell(c, AllAbilities, all);
    }

    void SendVotes(Connection c, Guild g)
    {
        long pid = PidOf(c);
        var all = new LuaTable();
        foreach (var (id, kind) in GuildRules.Abilities)
            if (kind.Weekly) all.Set(id, new LuaTable().Set("support_num", (long)g.Votes.Count(v => v.Ability == id)).Set("is_support", g.Votes.Contains(new(pid, id))));
        Tell(c, AllVotes, all);
    }

    // ---- tasks

    /// <summary>A member has done something that counts for a task of the guild.</summary>
    public void Contribute(Connection c, int task) { lock (_lock) if (GuildOf(PidOf(c)) is { } g) Count(g, PidOf(c), task); }

    /// <summary>A quest is finished. Those of new members count for a second task.</summary>
    public void QuestFinished(Connection c)
    {
        lock (_lock)
        {
            long pid = PidOf(c);
            if (GuildOf(pid) is not { } g) return;
            g = Count(g, pid, QuestDone);
            if (IsNew(g, pid)) Count(g, pid, NewMemberQuest);
        }
    }

    /// <summary>The client counts a member as new for a week. The founder is not one.</summary>
    static bool IsNew(Guild g, long pid) => g.Members.First(m => m.Pid == pid) is { Rank: not 1 } m && m.Joined > DateTime.UtcNow.AddDays(-7);

    Guild Count(Guild g, long pid, int task)
    {
        if (GuildRules.Tasks.GetValueOrDefault(task) is not { } kind) return g;
        long before = g.Tasks.GetValueOrDefault(task), count = Math.Min(before + 1, kind.Total);
        long top = GuildRules.Milestones.Max(m => m.At), activity = Math.Min(top, g.Activity + (g.Kind == 2 ? kind.Pvp : kind.Pve));
        var m = g.Members.First(x => x.Pid == pid);
        var member = m with { Points = Math.Min(1_000_000, m.Points + (g.Kind == 2 ? kind.MemberPvp : kind.MemberPve)), Seen = task == DailyLogin ? Today : m.Seen };
        var now = g with { Activity = activity, Tasks = new Dictionary<int, long>(g.Tasks) { [task] = count }, Members = [.. g.Members.Select(x => x.Pid == pid ? member : x)] };
        if (before < kind.Total && count == kind.Total) now = Rewarded(now, kind.Exp, kind.Tokens);
        var reached = GuildRules.Milestones.Index().Where(x => g.Activity < x.Item.At && activity >= x.Item.At).ToArray();
        foreach (var (_, stone) in reached) now = Rewarded(now, stone.Exp, stone.Tokens);
        store.SaveGuild(now);
        if (count != before) TellAll(now, 0, TaskCount, g.Id, (long)task, count);
        if (activity != g.Activity) TellAll(now, 0, ActivityNow, g.Id, (long)g.Kind, activity);
        foreach (var (i, _) in reached) TellAll(now, 0, MilestoneReached, (long)i + 1);
        if (member.Points != m.Points) TellAll(now, 0, Changed, g.Id, new LuaTable().Set("pid", pid).Set("round_vitality", Points(member.Points)));
        TellGrowth(g, now);
        return now;
    }

    /// <summary>Which kind of tasks the guild wants from next week on: 1 PvE, 2 PvP, 0 as it is.</summary>
    public void SetNextKind(Connection c, long kind)
    {
        lock (_lock)
        {
            if (Mine(c, WriteNotice) is not { } g || kind is < 0 or > 2) return;
            if (kind == g.Kind) kind = 0;
            store.SaveGuild(g with { NextKind = (int)kind });
            TellAll(g, 0, Field, g.Id, "quest_progress_ready", kind);
        }
    }

    void SendTasks(Connection c, Guild g)
    {
        LuaTable counts = new(), stones = new();
        foreach (var (task, count) in g.Tasks) counts.Set(task, count);
        foreach (var (i, stone) in GuildRules.Milestones.Index()) if (g.Activity >= stone.At) stones.Set(i + 1, true);
        Tell(c, AllTasks, g.Id, g.Kind == 1 ? g.Activity : 0L, g.Kind == 2 ? g.Activity : 0L, counts, stones);
    }
}
