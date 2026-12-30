namespace CloudriseReborn;

/// <summary>What groups can be advertised for: the client's table recruitment, by its tag.</summary>
static class Recruitment
{
    /// <summary>Size: how large the group may become. Fewer: by how much the leader may lower that. Minutes: how long a listing stays.</summary>
    public sealed record Goal(int Size, int Fewer, int Minutes, int LeaderLevel, int MemberLevel);

    public static readonly IReadOnlyDictionary<int, Goal> All = Content.Load<Dictionary<int, Goal>>("recruitment.json");
    public static Goal? Of(long tag) => tag is > 0 and <= int.MaxValue ? All.GetValueOrDefault((int)tag) : null;
}

/// <summary>
/// Groups that look for members. Read from the client's modules/team/recruitment and addons/Recruitment. This is apart from the
/// automatic search in <see cref="Finder"/>: here a leader writes a listing, others apply and the leader decides.
/// </summary>
sealed partial class Teams
{
    const int ListingSync = 654, ListingList = 349;
    // Our own limits. The client allows 40 and 16, but does not count every letter as one.
    const int LongestText = 80, LongestWish = 32, MostListed = 100, MostApplicants = 50, ApplicantPatience = 300_000;
    const int MostGear = 9999;
    const long AllFilters = 15; // four bits: newcomers welcome, asks for help, a challenge, daily quests

    static long Clock => DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
    static string Short(string? text, int most)
    {
        var clean = new string([.. (text ?? "").Where(l => !char.IsControl(l))]).Trim();
        if (clean.Length <= most) return clean;
        return clean[..(char.IsHighSurrogate(clean[most - 1]) ? most - 1 : most)]; // half a letter could not be sent
    }

    /// <summary>
    /// The leader advertises the group or changes the listing. Somebody without a group gets one of its own. Tag null ends the listing.
    /// Returns what to tell the player if it is refused.
    /// </summary>
    public string? List(Connection c, long? tag, long? size, string? text, long filters, bool open, long gear, Func<Connection, int, bool> levelOk)
    {
        lock (_lock)
        {
            long pid = PidOf(c);
            var t = _of.GetValueOrDefault(pid);
            if (t is not null && t.Leader != pid) return "Only the leader can advertise the group";
            if (tag is not { } wanted) { if (t is not null) Unlist(t); return null; }
            if (Recruitment.Of(wanted) is not { } goal) return "Groups cannot be advertised for this";
            if (!levelOk(c, goal.LeaderLevel)) return $"You need level {goal.LeaderLevel - Levels.First + 1} to advertise a group for this";
            int most = (int)Math.Clamp(size ?? goal.Size, Math.Max(1, goal.Size - goal.Fewer), goal.Size);
            if (t?.Members.Count > goal.Size) return $"Your group is too large, this is for up to {goal.Size} players";
            bool made = t is null;
            if (t is null) Seat(t = new(++_lastTeam) { Leader = pid }, c);
            long since = t.Listing is { } old && old.Tag == wanted ? old.Since : Clock; // changing the text neither renews a listing nor lifts it to the top
            t.Listing = new((int)wanted, Math.Max(most, t.Members.Count), Short(text, LongestText), filters & AllFilters, open, (int)Math.Clamp(gear, 0, MostGear), since);
            if (made) Tell(c, Created, t.Detail()); else TellListing(t);
            return null;
        }
    }

    /// <summary>All open listings for one goal, the newest first. The client asks for each goal by itself.</summary>
    public void SendListings(Connection c, long tag)
    {
        lock (_lock)
        {
            var found = _of.Values.Distinct().Where(t => t.Listing?.Tag == tag && IsOpen(t)).OrderByDescending(t => t.Listing!.Since).Take(MostListed);
            Tell(c, ListingList, true, tag, new LuaTable([.. found.Select(t => (object?)Entry(t))]));
        }
    }

    /// <summary>Somebody wants to join an advertised group. Role: 0 damage, 1 the other one of the class, null as the character fights now.</summary>
    public string? Apply(Connection c, long team, string? wish, long? role, Func<Connection, int, bool> levelOk)
    {
        lock (_lock)
        {
            long pid = PidOf(c);
            if (_of.ContainsKey(pid)) return "You are in a group already";
            if (_of.Values.FirstOrDefault(o => o.Id == team) is not { } t || !IsOpen(t) || t.Find(t.Leader)!.Conn!.Ignores(pid))
            {
                Tell(c, Refused, team, 0L, "The group"); // the client says that it is full or for another reason, and lets the player ask again at once
                return null;
            }
            if (!levelOk(c, Recruitment.Of(t.Listing!.Tag)!.MemberLevel)) return $"You need level {Recruitment.Of(t.Listing.Tag)!.MemberLevel - Levels.First + 1} for this group";
            if (Game.BestGear(c.Selected![IStorage.PreferenceKey] as LuaTable).Pve < t.Listing.Gear) return $"This group wants equipment of level {t.Listing.Gear}"; // the client locks its button then
            if (t.Listing.Open) { Add(t, c, role); return null; }
            bool again = t.Askers.ContainsKey(pid);
            if (!again && t.Askers.Count >= MostApplicants) return "Too many players want to join this group at the moment";
            var card = Card(c);
            card.Array[7] = role ?? Combat.MasteryOf(c.Selected![IStorage.PreferenceKey] as LuaTable);
            var (pve, pvp) = c.Items?.GearLevels() ?? (0, 0);
            card.Array[8] = $"{pve}#{pvp}";
            t.Askers[pid] = new(Now + ApplicantPatience, card.Set("is_recruit", true).Set("msg", Short(wish, LongestWish)), role);
            if (again) Tell(t.Find(t.Leader)!.Conn, AskerGone, t.Id, pid); // the client would keep the old words
            Tell(t.Find(t.Leader)!.Conn, Asked, t.Id, t.Askers[pid].Card);
            return null;
        }
    }

    // ---- inside the lock

    static bool HasRoom(Team t) => !t.Full && (t.Listing is null || t.Members.Count < t.Listing.Size);

    /// <summary>A full group keeps its listing. It shows again if somebody leaves in time.</summary>
    static bool IsOpen(Team t) => t.Listing is not null && HasRoom(t) && t.Settings["is_locked"] is not true && t.Find(t.Leader)?.Conn is { InWorld: true };

    static bool Expired(Team.Advert l) => Clock - l.Since >= (Recruitment.Of(l.Tag)?.Minutes ?? 60) * 60_000L;

    /// <summary>One line of the list. The members are the numeric keys, the client counts them and draws their roles.</summary>
    static LuaTable Entry(Team t)
    {
        var leader = t.Find(t.Leader)!;
        var e = new LuaTable().Set("team_id", t.Id).Set("leader_id", t.Leader).Set("leader_name", leader.About["name"]).Set("leader_group", 1L).Set("leader_camp", 0L);
        foreach (var key in (string[])["disp", "drop_type"]) e.Set(key, t.Settings[key]);
        foreach (var m in t.Members)
            e.Set(m.Pid, new LuaTable().Set("voc", m.About["voc"]).Set("team_mastery", m.About["team_mastery"]).Set("skill_mastery", m.About["skill_mastery"]));
        return t.Listing!.Into(e);
    }

    static void TellListing(Team t)
    {
        var l = t.Listing;
        TellAll(t, ListingSync, t.Id, (long?)l?.Tag, (long?)l?.Size, l?.Text, l?.Filters, l?.Open ?? false, (long?)l?.Gear, l?.Since);
    }

    /// <summary>Ends the listing. A group of one was only there for it.</summary>
    void Unlist(Team t)
    {
        if (t.Listing is null) return;
        t.Listing = null;
        foreach (long pid in t.Askers.Where(a => a.Value.Applied).Select(a => a.Key).ToList()) TurnDown(t, pid);
        TellListing(t);
        if (t.Members.Count < 2) Dissolve(t, true);
    }

    /// <summary>The wish to join is over, and the one who had it hears about it.</summary>
    void TurnDown(Team t, long pid)
    {
        DropAsker(t, pid);
        if (online(pid) is { } o) Tell(o, Refused, t.Id, t.Leader, t.Find(t.Leader)?.About["name"] as string ?? "");
    }
}
