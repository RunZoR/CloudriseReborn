using System.Text;

namespace CloudriseReborn;

/// <summary>
/// Guilds: founding, invitations, applications, ranks with their rights, the leader. The messages are read from the client's modules/guild and addons/Guild.
/// The database is the truth and is asked each time, only open invitations are kept in memory. Every change of a guild is made under one lock and saved as a whole.
/// `playing` finds the connection that plays a character, also while a map is loading. `keep` saves the bag of a player, false if somebody else plays the character by now.
/// `moved` is called when a player has got another guild (0 and no name for none).
/// </summary>
sealed partial class Guilds(IStorage store, Func<long, Connection?> playing, Func<Connection, bool> keep, Action<long, long, string> moved)
{
    public const int Open = 675, Enter = 683, MemberList = 161, Joined = 350, Gone = 118, Kicked = 332, Changed = 552, Applied = 390, Applicants = 510, Answered = 463, Welcome = 180, Declined = 648,
        InviteDeclined = 26, YouAreOut = 568, Clear = 193, Dissolved = 511, Field = 649, RightsOf = 436, List = 302, FoundList = 175, NewLeader = 481, HandedOver = 782, Error = 270, Box = 656, BoxGone = 569;

    /// <summary>From the client's texts: 10 gold, level 15 to found a guild, level 10 to join one, and 50 places without the abilities that add more.</summary>
    public const long Price = 10_000;
    public const int FounderLevel = Levels.First + 14, MemberLevel = Levels.First + 9, Capacity = 50, Ranks = 10;
    const int MostName = 20, LeastName = 2, MostMemo = 20, MostNotice = 130, MostRecruitment = 100, PerPage = 15; // the client's own limits
    const int MostApplications = 5, MostApplicants = 50, MostBoxes = 5, Patience = 60_000; // our own rules

    /// <summary>The numbers of the rights, as the client has them.</summary>
    const int ChangeRanks = 1, Invite = 2, Remove = 3, Speak = 4, WriteNotice = 5, WriteRecruitment = 6, WriteMemos = 7, MostRight = 10;
    const long AllRights = (1L << MostRight + 1) - 2;

    // Texts the client has in its own language, from its table "errors"
    const long NoRight = -8607542151222925755, MyLevel = -8444085166672698970, TheirLevel = 8162612666248528583, FounderTooLow = 2694226957570071588, TooLittleMoney = -4746857794983958869,
        CreateFailed = -4926910564796980938, NameLength = -7388988100674348736, NameTaken = 3252447508942911810, NameIllegal = 6991423945836850535, NoHobby = -8211391768160872371,
        IamInGuild = -784338509190221403, TheyAreInGuild = -2934499987749706731, NoGuild = -6298873926711528359, NotMyGuild = -5741375533428409547, Unknown = 8295498490870706125, Full = 8457769490467261685,
        NoTarget = -4236917544571818487, InvalidPlayer = 6698454363874636325, AlreadyInvited = -2674947858234891256, TooManyInvitations = 351900720763832391, InvitationOver = -3474562716046588840,
        AlreadyApplied = -4394502503231612153, ManyApplicants = 9064252790538494527, ManyApplications = 187016977350164334, NotApplied = 7550829887659513449, ApplicationSent = -2964246886667824565,
        YouLeft = -6694436055095692905, LeaderStays = 8836223801820629518, LeaderNotDeleted = 240333363180540929, NotDeputy = 7586880217614534725, RankUnusable = -4599206097067492220,
        TwoRanks = -6362476911131427154, RankHasMembers = 761341845978677590, RankNameLength = 4782964324944113897, BadRanks = 8663389837110484944, BadRights = -5167163209946497556,
        LeaderHasAllRights = 1570255535049843324, NoticeLength = 2078393765845342203, RecruitmentLength = -5334666589396460008, MemoLength = 8975880404661385423,
        ChatWithoutGuild = 2457416545797695144, ChatNotAllowed = 6021968497441746949, TooOften = 7910471324988166748;
    public const long TooFarAway = -6720369828281870754;

    /// <summary>What everybody can see over the head of a player.</summary>
    public sealed record Badge(long Id, string Name) { public static readonly Badge None = new(0, ""); }

    public sealed class State
    {
        /// <summary>Read by other threads, so it is replaced and never changed.</summary>
        public volatile Badge Badge = Badge.None;
        // The rest belongs to the lock of Guilds
        public bool IsOpen, Announced, Told, Shown; // Told: the client heard of every change. Shown: it still has a guild, maybe an old one
        public long AtBank; // the guild whose bank its window shows, 0 for none
        public Badge Entered = Badge.None; // what its own figure was built with
    }

    sealed record Invitation(long Box, long Guild, long From, long To, long Until) { public bool Closed; }

    readonly Lock _lock = new(); // may be held while asking the database, a bag or for a connection, never the other way round
    readonly List<Invitation> _invitations = [];
    long _lastBox = 4_000_000; // apart from the boxes of groups, trades, rock-paper-scissors and friends
    long _last;

    static long PidOf(Connection c) => c.Selected?["pid"] is long p ? p : 0;
    static string NameOf(Connection c) => c.Selected?["prop_base_name"] as string ?? "";
    static long LevelOf(Connection c) => c.Items?.Level ?? Levels.First;
    static void Say(Connection c, long error) => _ = c.Send(CancellationToken.None, Error, error);

    /// <summary>A client that is loading a map gets nothing. It gets the whole guild again when it arrives.</summary>
    static void Tell(Connection? c, int msg, params object?[] a)
    {
        if (c is null) return;
        if (c.InWorld) _ = c.Send(CancellationToken.None, msg, a); else c.Guild.Told = false;
    }

    // ---- the player comes and goes

    /// <summary>Before the others can see the player.</summary>
    public void Prepare(Connection c)
    {
        lock (_lock)
        {
            var g = GuildOf(PidOf(c));
            c.Guild.Badge = c.Guild.Entered = g is null ? Badge.None : new(g.Id, g.Name);
            if (c.Guild.IsOpen) return;
            c.Guild.IsOpen = true;
            c.Guild.Told = false;
            c.Guild.AtBank = 0;
        }
    }

    /// <summary>The player has arrived on a map. The first time it gets its guild, and the others hear that it is there.</summary>
    public void Entered(Connection c)
    {
        lock (_lock)
        {
            if (!c.Guild.IsOpen) return;
            long pid = PidOf(c);
            var g = GuildOf(pid);
            if (!c.Guild.Told) SendAll(c, g);
            if (c.Guild.Entered != c.Guild.Badge) moved(pid, c.Guild.Badge.Id, c.Guild.Badge.Name); // changed while its figure was being built
            if (g is not null)
            {
                var news = new LuaTable().Set("pid", pid).Set("lv", LevelOf(c)).Set("scene_tid", (long)c.Place.Map);
                if (!c.Guild.Announced) news.Set("online", true).Set("offline_time", 0L);
                TellAll(g, pid, Changed, g.Id, news);
            }
            c.Guild.Announced = true;
            c.Guild.AtBank = 0; // the window is gone with the old map
            if (g is not null && g.Members.First(m => m.Pid == pid).Seen != Today) Count(g, pid, DailyLogin);
        }
    }

    /// <summary>The player has reached another level. Its own list shows it as well.</summary>
    public void Grown(Connection c)
    {
        lock (_lock)
        {
            if (!c.Guild.Announced || GuildOf(PidOf(c)) is not { } g) return;
            TellAll(g, 0, Changed, g.Id, new LuaTable().Set("pid", PidOf(c)).Set("lv", LevelOf(c)));
            if (IsNew(g, PidOf(c))) Count(g, PidOf(c), NewMemberLevel);
        }
    }

    public void Left(Connection c)
    {
        lock (_lock)
        {
            if (!c.Guild.IsOpen) return;
            c.Guild.IsOpen = c.Guild.Told = c.Guild.Announced = false;
            c.Guild.Badge = Badge.None;
            long pid = PidOf(c);
            _invitations.RemoveAll(i => i.To == pid);
            if (GuildOf(pid) is { } g) TellAll(g, pid, Changed, g.Id, new LuaTable().Set("pid", pid).Set("online", false).Set("offline_time", DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()));
        }
    }

    /// <summary>Deletes a character with the given function, which says whether it did. The leader of a guild stays, as in the client's own text.</summary>
    public bool Forget(Connection c, long pid, Func<bool> delete)
    {
        lock (_lock)
        {
            var g = GuildOf(pid);
            if (g is not null && LeaderOf(g) == pid) { Say(c, LeaderNotDeleted); return false; }
            var asked = store.GuildsAskedBy(pid);
            using (store.Together())
            {
                if (!delete()) return false;
                if (g is not null) store.SaveGuild(Without(g, pid));
                Withdraw(pid, asked);
            }
            if (g is not null) TellAll(g, pid, Gone, g.Id, pid);
            return true;
        }
    }

    /// <summary>Takes away the invitations that are over.</summary>
    public void Tick() { lock (_lock) { _invitations.RemoveAll(i => i.Until <= Environment.TickCount64); Calendar(); } }

    /// <summary>Those who hear a line in the guild chat, or the reason why nobody does.</summary>
    public (List<Connection> To, long Error) Mates(long pid)
    {
        lock (_lock)
        {
            if (GuildOf(pid) is not { } g) return ([], ChatWithoutGuild);
            if (!May(g, pid, Speak)) return ([], ChatNotAllowed);
            return ([.. Online(g).Select(o => o.Conn).Where(o => o.InWorld)], 0);
        }
    }

    // ---- founding and ending

    /// <summary>Founds a guild. The money and the guild are saved in one step. The caller holds the gate of the player and tells about the bag afterwards.</summary>
    public void Create(Connection c, string wish, long hobby)
    {
        lock (_lock)
        {
            long pid = PidOf(c);
            if (c.Items is not { } bag) return;
            if (store.GuildOf(pid) != 0) { Say(c, IamInGuild); return; }
            string name = wish.Trim().Normalize();
            if (Letters(name) is < LeastName or > MostName) { Say(c, NameLength); return; }
            if (name.EnumerateRunes().Any(r => !Rune.IsLetterOrDigit(r) && r.Value is not (' ' or '\'' or '-' or '_' or '.' or '&' or '!'))) { Say(c, NameIllegal); return; }
            if (hobby is < 1 or > 7) { Say(c, NoHobby); return; }
            if (bag.Level < FounderLevel) { Say(c, FounderTooLow); return; }
            if (store.GuildEntries().Exists(e => Same(e.Name, name))) { Say(c, NameTaken); return; }
            if (bag.Money < Price) { Say(c, TooLittleMoney); return; }
            var asked = store.GuildsAskedBy(pid);
            _last = Math.Max(_last, store.LastGuild()) + 1;
            var g = new Guild(_last, name, hobby, "", "", DateTime.UtcNow, FirstRanks, [new(pid, 1, "", DateTime.UtcNow) { Seen = Today }], []) { BankRights = FirstBankRights };
            using (store.Together())
            {
                bag.Pay(-Price);
                if (!keep(c)) { Say(c, CreateFailed); return; }
                store.SaveGuild(g);
                Withdraw(pid, asked);
            }
            Program.Log($"Guild {g.Id} founded by character {pid}");
            Arrive(c, g);
        }
    }

    /// <summary>Ends the guild. The client has no button for it, so this is a command. It answers with a text for the player, null if it worked.</summary>
    public string? Dissolve(Connection c, string name)
    {
        lock (_lock)
        {
            if (GuildOf(PidOf(c)) is not { } g) return "You are not in a guild.";
            if (LeaderOf(g) != PidOf(c)) return "Only the leader can disband the guild.";
            if (!Same(name.Normalize(), g.Name)) return $"To disband your guild for good, type: !guild disband {g.Name}";
            if (store.GuildBank(g.Id).Count > 0) return "There are still items in the guild bank. Take them out first.";
            store.DeleteGuild(g.Id);
            foreach (var i in _invitations.Where(i => i.Guild == g.Id && !i.Closed)) Tell(playing(i.To), BoxGone, i.Box);
            _invitations.RemoveAll(i => i.Guild == g.Id);
            foreach (var (_, o) in Online(g))
            {
                Tell(o, Dissolved, g.Id, g.Name);
                Depart(o);
            }
            Program.Log($"Guild {g.Id} disbanded by its leader {PidOf(c)}");
            return null;
        }
    }

    // ---- invitations

    /// <summary>Somebody who is in the game, by number or by name.</summary>
    public void Ask(Connection c, long target)
    {
        lock (_lock)
        {
            long pid = PidOf(c);
            if (Mine(c, Invite) is not { } g) return;
            if (target == pid || playing(target) is not { Guild.IsOpen: true, InWorld: true } o) { Say(c, NoTarget); return; }
            if (o.Ignores(pid)) { Say(c, Friends.IgnoredByTarget); return; }
            if (store.GuildOf(target) != 0) { Say(c, TheyAreInGuild); return; }
            if (LevelOf(o) < MemberLevel) { Say(c, TheirLevel); return; }
            if (g.Members.Count >= PlacesOf(g)) { Say(c, Full); return; }
            // A refused one stays until its time is over: nobody can ask again and again.
            if (_invitations.Exists(i => i.To == target && i.Guild == g.Id)) { Say(c, AlreadyInvited); return; }
            if (_invitations.Count(i => i.To == target && !i.Closed) >= MostBoxes) { Say(c, TooManyInvitations); return; }
            var made = new Invitation(++_lastBox, g.Id, pid, target, Environment.TickCount64 + Patience);
            _invitations.Add(made);
            Tell(o, Box, new LuaTable(new LuaTable().Set("msg_id", made.Box).Set("tag", "guild").Set("timeout", (long)Patience).Set("func", true).Set("pinfo", new LuaTable(pid, NameOf(c), g.Name, 0L))));
        }
    }

    public void Ask(Connection c, string name)
    {
        if (name.Length > 60) { Say(c, NoTarget); return; }
        if (name.IndexOf('@') is >= 0 and var server) name = name[..server]; // name@server
        name = name.Trim().Normalize();
        // Two old characters may share a name: then nobody is meant.
        var all = name.Length == 0 ? [] : store.Search(name, 20).Where(p => Same(p.Name.Trim().Normalize(), name)).ToArray();
        if (all.Length == 1) Ask(c, all[0].Pid); else Say(c, NoTarget);
    }

    public void Answer(Connection c, long from, long box, bool yes)
    {
        lock (_lock)
        {
            long pid = PidOf(c);
            if (_invitations.Find(i => i.Box == box && i.To == pid && i.From == from && !i.Closed && i.Until > Environment.TickCount64) is not { } i) { Say(c, InvitationOver); return; }
            if (!yes) { Refuse(c, i); return; }
            _invitations.Remove(i);
            Tell(c, BoxGone, box);
            // The one who asked may have left the guild or lost the right to.
            if (Load(i.Guild) is not { } g || !May(g, i.From, Invite)) { Say(c, InvitationOver); return; }
            if (store.GuildOf(pid) != 0) { Say(c, IamInGuild); return; }
            if (LevelOf(c) < MemberLevel) { Say(c, MyLevel); return; }
            if (g.Members.Count >= PlacesOf(g)) { Say(c, Full); return; }
            Join(g, pid);
        }
    }

    /// <summary>The client is done with a box. If it is an invitation without an answer, that was a no.</summary>
    public void Read(Connection c, long box) { lock (_lock) if (_invitations.Find(i => i.Box == box && i.To == PidOf(c) && !i.Closed) is { } i) Refuse(c, i); }

    void Refuse(Connection c, Invitation i)
    {
        i.Closed = true;
        Tell(playing(i.From), InviteDeclined, i.Guild, NameOf(c));
    }

    // ---- applications

    public void Apply(Connection c, long guild)
    {
        lock (_lock)
        {
            long pid = PidOf(c);
            if (store.GuildOf(pid) != 0) { Say(c, IamInGuild); return; }
            if (Load(guild) is not { } g) { Say(c, Unknown); return; }
            if (LevelOf(c) < MemberLevel) { Say(c, MyLevel); return; }
            if (g.Askers.Any(a => a.Pid == pid)) { Say(c, AlreadyApplied); return; }
            if (g.Members.Count >= PlacesOf(g)) { Say(c, Full); return; }
            if (g.Askers.Count >= MostApplicants) { Say(c, ManyApplicants); return; }
            if (store.GuildsAskedBy(pid).Count >= MostApplications) { Say(c, ManyApplications); return; }
            store.SaveGuild(g with { Askers = [.. g.Askers, new(pid, DateTime.UtcNow)] });
            foreach (var o in Recruiters(g)) Tell(o, Applied, g.Id, new LuaTable(pid, NameOf(c), LevelOf(c), c.Selected?["prop_base_vocation"] ?? 0L, c.Selected?["prop_sys_portrait"] ?? 0L, 0L, 0L, 0L));
            Say(c, ApplicationSent);
        }
    }

    public void AnswerApplicant(Connection c, long who, bool yes)
    {
        lock (_lock)
        {
            if (Mine(c, Invite) is not { } g) return;
            if (!g.Askers.Any(a => a.Pid == who)) { Tell(c, Answered, g.Id, who); Say(c, NotApplied); return; }
            if (yes && store.GuildOf(who) == 0 && store.People([who]).ContainsKey(who))
            {
                if (g.Members.Count >= PlacesOf(g)) { Say(c, Full); return; }
                Join(g, who);
                return;
            }
            store.SaveGuild(g with { Askers = [.. g.Askers.Where(a => a.Pid != who)] });
            foreach (var o in Recruiters(g)) Tell(o, Answered, g.Id, who);
            if (yes) Say(c, TheyAreInGuild); else Tell(playing(who), Declined, g.Id, new LuaTable(NameOf(c), g.Name));
        }
    }

    // ---- members

    public void Leave(Connection c)
    {
        lock (_lock)
        {
            long pid = PidOf(c);
            if (GuildOf(pid) is not { } g) { Say(c, NoGuild); return; }
            if (LeaderOf(g) == pid) { Say(c, LeaderStays); return; }
            store.SaveGuild(Without(g, pid));
            TellAll(g, pid, Gone, g.Id, pid);
            Tell(c, Clear, g.Id);
            Depart(c);
            Say(c, YouLeft);
        }
    }

    public void Kick(Connection c, long who)
    {
        lock (_lock)
        {
            if (Mine(c, Remove) is not { } g || Below(c, g, who) is null) return;
            store.SaveGuild(Without(g, who));
            string name = store.People([who]).GetValueOrDefault(who)?.Name ?? "";
            TellAll(g, who, Kicked, g.Id, new LuaTable(PidOf(c), NameOf(c)), new LuaTable(who, name));
            if (playing(who) is not { } o) return;
            Tell(o, YouAreOut, NameOf(c));
            Tell(o, Clear, g.Id);
            Depart(o);
        }
    }

    /// <summary>Gives somebody another rank. Both the old and the new one must be below the own one.</summary>
    public void SetRank(Connection c, long who, long rank)
    {
        lock (_lock)
        {
            if (Mine(c, ChangeRanks) is not { } g || Below(c, g, who) is not { } m) return;
            if (g.Ranks.FirstOrDefault(r => r.Number == rank) is not { Usable: true } wanted) { Say(c, RankUnusable); return; }
            if (wanted.Number == 1 || wanted.Position <= RankOf(g, PidOf(c)).Position) { Say(c, NoRight); return; }
            if (m.Rank == rank) return;
            Update(g, m with { Rank = wanted.Number }, "title", (long)wanted.Number);
            if (Has(wanted, Invite)) SendApplicants(playing(who), g);
        }
    }

    public void SetMemo(Connection c, long who, string memo)
    {
        lock (_lock)
        {
            if (GuildOf(PidOf(c)) is not { } g) { Say(c, NoGuild); return; }
            memo = Clean(memo, false);
            if (Letters(memo) > MostMemo) { Say(c, MemoLength); return; }
            var m = who == PidOf(c) ? g.Members.First(x => x.Pid == who) : Mine(c, WriteMemos) is null ? null : Below(c, g, who);
            if (m is not null) Update(g, m with { Memo = memo }, "memo", memo);
        }
    }

    /// <summary>Makes a deputy the leader, at once. The old leader takes the place of the deputy.</summary>
    public void HandOver(Connection c, long who)
    {
        lock (_lock)
        {
            long pid = PidOf(c);
            if (GuildOf(pid) is not { } g) { Say(c, NoGuild); return; }
            if (LeaderOf(g) != pid) { Say(c, NoRight); return; }
            if (g.Members.FirstOrDefault(m => m.Pid == who) is not { } next || who == pid) { Say(c, NotMyGuild); return; }
            if (RankOf(g, who).Position != 2) { Say(c, NotDeputy); return; } // the client's own rule
            store.SaveGuild(g with { Members = [.. g.Members.Select(m => m.Pid == who ? m with { Rank = 1 } : m.Pid == pid ? m with { Rank = next.Rank } : m)] });
            TellAll(g, 0, NewLeader, g.Id, pid, who, (long)next.Rank);
            TellAll(g, 0, HandedOver, g.Id, pid, who);
            SendApplicants(playing(who), g);
        }
    }

    // ---- ranks and rights, only for the leader

    /// <summary>What a rank may do. Rights that are not named stay.</summary>
    public void SetRights(Connection c, long rank, LuaTable wish)
    {
        lock (_lock)
        {
            if (Led(c) is not { } g) return;
            if (rank == 1) { Say(c, LeaderHasAllRights); return; }
            if (g.Ranks.FirstOrDefault(r => r.Number == rank) is not { } old) { Say(c, BadRights); return; }
            long rights = old.Rights;
            foreach (var (n, v) in Entries(wish))
            {
                if (n is < 1 or > MostRight || v is not bool yes) { Say(c, BadRights); return; }
                rights = yes ? rights | 1L << (int)n : rights & ~(1L << (int)n);
            }
            var fresh = old with { Rights = rights };
            var now = g with { Ranks = [.. g.Ranks.Select(r => r == old ? fresh : r)] };
            store.SaveGuild(now);
            TellAll(now, 0, RightsOf, g.Id, rank, RightsTable(fresh));
            if (Has(fresh, Invite) && !Has(old, Invite)) foreach (var (m, o) in Online(now)) if (m.Rank == rank) SendApplicants(o, now);
        }
    }

    /// <summary>Which ranks there are, their names and their order.</summary>
    public void SetRanks(Connection c, LuaTable usable, LuaTable names, LuaTable positions)
    {
        lock (_lock)
        {
            if (Led(c) is not { } g) return;
            Dictionary<long, object?> use = Entries(usable), name = Entries(names), position = Entries(positions);
            if (use.GetValueOrDefault(1) is not true || position.GetValueOrDefault(1) is not 1L) { Say(c, BadRanks); return; }
            if (use.Count(u => u.Key is >= 1 and <= Ranks && u.Value is true) < 2) { Say(c, TwoRanks); return; }
            var ranks = new List<Guild.Rank>();
            foreach (var old in g.Ranks)
            {
                if (use.GetValueOrDefault(old.Number) is not bool used || name.GetValueOrDefault(old.Number) is not string text || position.GetValueOrDefault(old.Number) is not long place || place is < 1 or > Ranks)
                { Say(c, BadRanks); return; }
                text = Clean(text, false);
                if (Letters(text) is < LeastName or > MostName) { Say(c, RankNameLength); return; }
                if (!used && g.Members.Any(m => m.Rank == old.Number)) { Say(c, RankHasMembers); return; }
                ranks.Add(old with { Name = text, Position = (int)place, Usable = used });
            }
            if (ranks.Select(r => r.Position).Distinct().Count() != Ranks) { Say(c, BadRanks); return; }
            var now = g with { Ranks = ranks };
            store.SaveGuild(now);
            TellAll(now, 0, Field, g.Id, "title_info", RankTable(now));
        }
    }

    // ---- texts

    public void SetNotice(Connection c, string text) => SetText(c, WriteNotice, text, MostNotice, NoticeLength, "notice", (g, t) => g with { Notice = t });
    public void SetRecruitment(Connection c, string text) => SetText(c, WriteRecruitment, text, MostRecruitment, RecruitmentLength, "recruit", (g, t) => g with { Recruitment = t });

    void SetText(Connection c, int right, string text, int most, long tooLong, string field, Func<Guild, string, Guild> with)
    {
        lock (_lock)
        {
            if (Mine(c, right) is not { } g) return;
            text = Clean(text, true);
            if (Letters(text) > most) { Say(c, tooLong); return; }
            store.SaveGuild(with(g, text));
            TellAll(g, 0, Field, g.Id, field, text);
        }
    }

    public void SetHobby(Connection c, long hobby)
    {
        lock (_lock)
        {
            if (Mine(c, WriteRecruitment) is not { } g) return;
            if (hobby is < 1 or > 7) { Say(c, NoHobby); return; }
            store.SaveGuild(g with { Hobby = hobby });
            TellAll(g, 0, Field, g.Id, "hobby", hobby);
        }
    }

    // ---- the list of guilds

    public void ShowList(Connection c, long page, long hobby)
    {
        GuildEntry[] all = [.. store.GuildEntries().Where(e => (e.Hobby & hobby) != 0).OrderByDescending(e => e.Members).ThenBy(e => e.Id)];
        long pages = Math.Max(1, (all.Length + PerPage - 1) / PerPage);
        page = Math.Clamp(page, 1, pages);
        Tell(c, List, Entries(all.Skip((int)(page - 1) * PerPage).Take(PerPage)), page, pages);
    }

    public void Search(Connection c, string name)
    {
        string wanted = name.Trim().Normalize();
        var found = Letters(wanted) is < LeastName or > MostName ? [] : store.GuildEntries().Where(e => e.Name.Contains(wanted, StringComparison.OrdinalIgnoreCase)).OrderBy(e => e.Name.Length).ThenBy(e => e.Id).Take(PerPage);
        Tell(c, FoundList, Entries(found), 0L, name, true);
    }

    static LuaTable Entries(IEnumerable<GuildEntry> some) => new([.. some.Select(e => (object?)new LuaTable().Set("id", e.Id).Set("name", e.Name).Set("lv", e.Level).Set("camp", 0L).Set("recruit", e.Recruitment)
        .Set("leader_name", e.Leader).Set("member_sum", e.Members).Set("member_capacity", PlacesOf(e.Abilities ?? [])).Set("hobby", e.Hobby))]);

    public void TooFast(Connection c) => Say(c, TooOften);

    // ---- inside the lock: what a guild is

    /// <summary>English, like everything the server says. The leader can change them.</summary>
    static readonly Guild.Rank[] FirstRanks = [.. Enumerable.Range(1, Ranks).Select(FirstRank)];
    static Guild.Rank FirstRank(int n)
    {
        static long Bits(params int[] rights) => rights.Sum(r => 1L << r);
        return n switch
        {
            1 => new(n, "Leader", n, true, AllRights),
            2 => new(n, "Deputy", n, true, Bits(ChangeRanks, Invite, Remove, Speak, WriteNotice, WriteRecruitment, WriteMemos, UseAbilities)),
            3 => new(n, "Officer", n, true, Bits(Invite, Speak, WriteMemos)),
            4 => new(n, "Member", n, true, Bits(Speak)),
            5 => new(n, "Recruit", n, true, Bits(Speak)),
            _ => new(n, $"Rank {n}", n, false, Bits(Speak)),
        };
    }

    Guild? GuildOf(long pid) => store.GuildOf(pid) is > 0 and var id ? Load(id) : null;
    public string NameOfGuildOf(long pid) { lock (_lock) return GuildOf(pid)?.Name ?? ""; }

    /// <summary>
    /// The guild as it is saved. People can change the file by hand, so missing ranks are filled in, and there is always exactly one leader:
    /// the one with the highest rank who has been there longest.
    /// </summary>
    Guild? Load(long id)
    {
        if (store.Guild(id) is not { Members.Count: > 0 } g) return null;
        var ranks = Enumerable.Range(1, Ranks).Select(n => g.Ranks.FirstOrDefault(r => r.Number == n) ?? FirstRank(n)).ToArray();
        ranks[0] = ranks[0] with { Position = 1, Usable = true, Rights = AllRights };
        if (ranks.Select(r => r.Position).Distinct().Count() != Ranks) ranks = [.. ranks.Select(r => r with { Position = r.Number })];
        g = g with { Ranks = ranks };
        long leader = g.Members.OrderBy(m => ranks[m.Rank - 1].Position).ThenBy(m => m.Joined).ThenBy(m => m.Pid).First().Pid;
        int lowest = Lowest(g).Number;
        if (g.Members.Any(m => (m.Rank == 1) != (m.Pid == leader))) g = g with { Members = [.. g.Members.Select(m => m.Pid == leader ? m with { Rank = 1 } : m.Rank == 1 ? m with { Rank = lowest } : m)] };
        return Fresh(g);
    }

    static Guild.Rank Lowest(Guild g) => g.Ranks.Where(r => r.Usable && r.Number != 1).OrderByDescending(r => r.Position).FirstOrDefault() ?? g.Ranks[^1];
    static long LeaderOf(Guild g) => g.Members.First(m => m.Rank == 1).Pid;
    static Guild.Rank RankOf(Guild g, long pid) => g.Ranks[g.Members.First(m => m.Pid == pid).Rank - 1];
    static bool Has(Guild.Rank r, int right) => (r.Rights >> right & 1) != 0;
    static bool May(Guild g, long pid, int right) => g.Members.Any(m => m.Pid == pid) && Has(RankOf(g, pid), right);
    static Guild Without(Guild g, long pid) => g with { Members = [.. g.Members.Where(m => m.Pid != pid)], Votes = [.. g.Votes.Where(v => v.Pid != pid)] };

    /// <summary>The own guild if the player has this right there. Otherwise it hears why not.</summary>
    Guild? Mine(Connection c, int right)
    {
        if (GuildOf(PidOf(c)) is not { } g) { Say(c, NoGuild); return null; }
        if (May(g, PidOf(c), right)) return g;
        Say(c, NoRight);
        return null;
    }

    Guild? Led(Connection c)
    {
        if (GuildOf(PidOf(c)) is not { } g) { Say(c, NoGuild); return null; }
        if (LeaderOf(g) == PidOf(c)) return g;
        Say(c, NoRight);
        return null;
    }

    /// <summary>A member with a lower rank than the player. Otherwise it hears why not.</summary>
    static Guild.Member? Below(Connection c, Guild g, long who)
    {
        if (g.Members.FirstOrDefault(m => m.Pid == who) is not { } m) { Say(c, NotMyGuild); return null; }
        if (RankOf(g, who).Position > RankOf(g, PidOf(c)).Position) return m;
        Say(c, NoRight);
        return null;
    }

    static bool Same(string a, string b) => a.Equals(b, StringComparison.OrdinalIgnoreCase);
    static int Letters(string s) => s.EnumerateRunes().Count(); // the client counts like this

    /// <summary>A text other clients show: nothing they could read as markup or a link, and no control characters.</summary>
    static string Clean(string s, bool lines)
    {
        var t = new StringBuilder();
        foreach (var r in s.EnumerateRunes())
            if (r.Value == '\n' && lines) t.Append('\n');
            else if (Rune.GetUnicodeCategory(r) is not (System.Globalization.UnicodeCategory.Control or System.Globalization.UnicodeCategory.Format or System.Globalization.UnicodeCategory.LineSeparator or System.Globalization.UnicodeCategory.ParagraphSeparator))
                t.Append(r.Value switch { '<' => "‹", '>' => "›", '[' => "(", ']' => ")", _ => r.ToString() });
        return t.ToString().Trim().Normalize();
    }

    /// <summary>A table of the client, whether it came as a list or with numbers as keys.</summary>
    static Dictionary<long, object?> Entries(LuaTable t)
    {
        var all = new Dictionary<long, object?>();
        foreach (var (i, v) in t.Array.Index()) all[i + 1] = v;
        foreach (var (k, v) in t.Hash) all[k is long n ? n : 0] = v; // 0 is refused where it matters
        return all;
    }

    // ---- inside the lock: who hears what

    IEnumerable<(Guild.Member Member, Connection Conn)> Online(Guild g)
    {
        foreach (var m in g.Members) if (playing(m.Pid) is { Guild.IsOpen: true } o) yield return (m, o);
    }

    void TellAll(Guild g, long except, int msg, params object?[] a) { foreach (var (m, o) in Online(g)) if (m.Pid != except) Tell(o, msg, a); }
    IEnumerable<Connection> Recruiters(Guild g) => Online(g).Where(o => Has(g.Ranks[o.Member.Rank - 1], Invite)).Select(o => o.Conn);

    void Update(Guild g, Guild.Member m, string field, object value)
    {
        store.SaveGuild(g with { Members = [.. g.Members.Select(x => x.Pid == m.Pid ? m : x)] });
        TellAll(g, 0, Changed, g.Id, new LuaTable().Set("pid", m.Pid).Set(field, value));
    }

    /// <summary>Takes back the applications to other guilds.</summary>
    void Withdraw(long pid, List<long> asked)
    {
        foreach (long id in asked)
            if (Load(id) is { } g && g.Askers.Any(a => a.Pid == pid))
            {
                store.SaveGuild(g with { Askers = [.. g.Askers.Where(a => a.Pid != pid)] });
                foreach (var o in Recruiters(g)) Tell(o, Answered, g.Id, pid);
            }
    }

    /// <summary>Somebody has come into a guild and is playing: who, and who of the others is.</summary>
    public event Action<Connection, Connection[]>? Grew;

    void Join(Guild g, long pid)
    {
        var m = new Guild.Member(pid, Lowest(g).Number, "", DateTime.UtcNow);
        var now = g with { Members = [.. g.Members, m], Askers = [.. g.Askers.Where(a => a.Pid != pid)] };
        using (store.Together())
        {
            store.SaveGuild(now);
            Withdraw(pid, store.GuildsAskedBy(pid));
        }
        var there = playing(pid) is { Guild.IsOpen: true } o ? o : null;
        if (store.People([pid]).GetValueOrDefault(pid) is { } person) TellAll(now, pid, Joined, g.Id, About(m, person, there)); // takes the application off the list too
        if (there is null) return;
        Arrive(there, now);
        Grew?.Invoke(there, [.. g.Members.Select(o => playing(o.Pid)).OfType<Connection>().Where(o => o != there && o.InWorld)]);
    }

    void Arrive(Connection c, Guild g)
    {
        SetBadge(c, new(g.Id, g.Name));
        SendAll(c, g);
        Tell(c, Welcome, g.Name);
    }

    void Depart(Connection c)
    {
        c.Guild.AtBank = 0;
        if (c.InWorld) c.Guild.Shown = false; // it was told to forget the guild
        SetBadge(c, Badge.None);
    }

    void SetBadge(Connection c, Badge b) { c.Guild.Badge = b; moved(PidOf(c), b.Id, b.Name); }

    /// <summary>What a guild can own besides its tokens, 5 is money for repairs. We have none of that, but the client calculates with every single number.</summary>
    const int Stocks = 7;
    static LuaTable Zeros(int count) => new([.. Enumerable.Repeat((object?)0L, count)]);

    /// <summary>
    /// The whole guild. A client that may still have an old one forgets that first. The last table is how much of the money for repairs each rank may use:
    /// without it the client stopped with an error in the middle, and the window for founding a guild stayed open.
    /// </summary>
    void SendAll(Connection c, Guild? g)
    {
        c.Guild.Told = true;
        if (c.Guild.Shown) Tell(c, Clear, 0L);
        c.Guild.Shown = g is not null;
        if (g is null) return;
        long pid = PidOf(c), leader = LeaderOf(g);
        var people = store.People(g.Members.Select(m => m.Pid));
        var rights = new LuaTable();
        foreach (var r in g.Ranks) rights.Set(r.Number, r.Rights);
        // The client changes a field later only if it was there from the start.
        var info = new LuaTable().Set("name", g.Name).Set("lv", (long)g.Level).Set("exp", g.Exp).Set("daily_exp", LeftToday(g)).Set("camp", 0L).Set("hobby", g.Hobby).Set("vitality", g.Tokens).Set("achieve_point", 0L)
            .Set("leader_id", leader).Set("leader_name", people.GetValueOrDefault(leader)?.Name ?? "").Set("recruit", g.Recruitment).Set("notice", g.Notice).Set("end_time", 0L)
            .Set("member_capacity", PlacesOf(g)).Set("bank_page", PagesOf(g)).Set("title_info", RankTable(g)).Set("force_rename", false).Set("rename_count", 0L).Set("rename_time", 0L).Set("resource", Zeros(Stocks))
            .Set("pvp_point", 0L).Set("last_pvp_point", 0L).Set("quest_progress_type", (long)g.Kind).Set("quest_progress_ready", (long)g.NextKind)
            .Set("handover_info", new LuaTable().Set("pid", 0L).Set("end_time", 0L)).Set("accuse_info", new LuaTable());
        Tell(c, Enter, info, new LuaTable().Set("id", pid).Set("title", (long)g.Members.First(m => m.Pid == pid).Rank), rights, AllBankBits(g), Zeros(Ranks));
        SendAbilities(c, g);
        SendVotes(c, g);
        SendTasks(c, g);
        var members = new LuaTable();
        foreach (var m in g.Members)
            if (people.TryGetValue(m.Pid, out var p)) members.Set(m.Pid, About(m, p, playing(m.Pid) is { Guild.IsOpen: true } o ? o : null));
        Tell(c, MemberList, members);
        if (May(g, pid, Invite)) SendApplicants(c, g);
    }

    void SendApplicants(Connection? c, Guild g)
    {
        if (c is null || g.Askers.Count == 0) return;
        var people = store.People(g.Askers.Select(a => a.Pid));
        Tell(c, Applicants, new LuaTable([.. g.Askers.Where(a => people.ContainsKey(a.Pid)).Select(a => people[a.Pid]).Select(p => (object?)new LuaTable(p.Pid, p.Name, p.Level, p.Vocation, p.Portrait, 0L, 0L))]));
    }

    /// <summary>What the client keeps about a member. Times in milliseconds.</summary>
    static LuaTable About(Guild.Member m, Person p, Connection? o) => new LuaTable().Set("pid", p.Pid).Set("name", p.Name).Set("vocation", p.Vocation).Set("lv", o is null ? p.Level : LevelOf(o))
        .Set("lv_pve", 0L).Set("lv_pvp", 0L).Set("camp", 0L).Set("title", (long)m.Rank).Set("repute_lv", 0L).Set("round_vitality", Points(m.Points)).Set("online", o is not null).Set("scene_tid", o is null ? 0L : o.Place.Map)
        .Set("memo", m.Memo).Set("offline_time", o is null ? new DateTimeOffset(p.Seen).ToUnixTimeMilliseconds() : 0L).Set("time", new DateTimeOffset(m.Joined).ToUnixTimeMilliseconds())
        .Set("pvp_point", 0L).Set("last_pvp_point", 0L).Set("pvp_equip_max", 0L).Set("pvp_level_name", "").Set("recharge_gold", 0L).Set("recharge_vip_time", 0L).Set("status", 0L);

    static LuaTable RankTable(Guild g)
    {
        var t = new LuaTable();
        foreach (var r in g.Ranks) t.Set(r.Number, new LuaTable().Set("name", r.Name).Set("index", (long)r.Position).Set("usable", r.Usable));
        return t;
    }

    static LuaTable RightsTable(Guild.Rank r)
    {
        var t = new LuaTable();
        for (int n = 1; n <= MostRight; n++) t.Set(n, Has(r, n));
        return t;
    }
}
