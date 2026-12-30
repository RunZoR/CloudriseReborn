namespace CloudriseReborn;

/// <summary>
/// Groups that look for more players (modules/team/recruitment and addons/Recruitment of the client). Whoever has no group begins one alone. The list shows them by activity to everybody, others apply and the leader
/// decides, or they join at once if he wants it so. The client itself lets only grown characters begin a search and ends it when its time is over.
/// </summary>
sealed partial class Teams
{
    const int Searching = 654, Found = 349, MostFound = 60, LongestText = 60, LongestWish = 40;

    /// <summary>What the leader has written. Tag: the activity. Most: how many players it takes. Checks: the marks of what is wanted. Auto: everybody may join. Limit: the least strength of equipment.</summary>
    public sealed record Search(long Tag, long Most, string Text, object? Checks, bool Auto, long Limit, long Since)
    {
        public void Tell(LuaTable t) => t.Set("tag", Tag).Set("max_num", Most).Set("desc", Text).Set("tag_check", Checks).Set("auto_team", Auto).Set("equip_limit", Limit).Set("timestamp", Since);
    }

    /// <summary>Begins or changes the search of a leader, or of somebody who is alone. Without an activity it ends.</summary>
    public void Seek(Connection c, long? tag, long most, string? text, object? checks, bool auto, long limit)
    {
        lock (_lock)
        {
            long pid = PidOf(c);
            var t = _of.GetValueOrDefault(pid);
            if (t is not null && t.Leader != pid) return;
            if (tag is not { } activity) { if (t?.Seeks is not null) EndSearch(t); return; }
            var search = new Search(activity, Math.Clamp(most, 2, Team.Most), Short(text, LongestText), checks is long or bool || checks is LuaTable table && PlayerPreferences.IsSettings(table, 512) ? checks : 0L, auto,
                Math.Clamp(limit, 0, 100_000), t?.Seeks is { } before && before.Tag == activity ? before.Since : Buffs.Now);
            if (t is null)
            {
                t = new(++_lastTeam) { Leader = pid, Seeks = search };
                Seat(t, c);
                Tell(c, Created, t.Detail());
                return;
            }
            t.Seeks = search;
            TellSearch(t);
        }
    }

    /// <summary>The groups that look for players for an activity, the newest first.</summary>
    public void Searches(Connection c, long tag)
    {
        lock (_lock)
            Tell(c, Found, true, tag, new LuaTable([.. _of.Values.Distinct().Where(t => t.Seeks?.Tag == tag && t.Find(t.Leader)?.Conn is not null).OrderByDescending(t => t.Seeks!.Since).Take(MostFound).Select(Entry)]));
    }

    /// <summary>Somebody would like to join a group from the list.</summary>
    public void Apply(Connection c, long team, string? wish)
    {
        lock (_lock)
        {
            long pid = PidOf(c);
            if (_of.ContainsKey(pid) || _of.Values.FirstOrDefault(t => t.Id == team) is not { Seeks: { } search } t || t.Find(t.Leader)?.Conn is not { } leader) return;
            if (leader.Ignores(pid) || t.Members.Count >= search.Most) { Tell(c, Refused, t.Id, t.Leader, NameOf(leader.Selected)); return; }
            if (search.Auto) { Add(t, c); return; }
            bool again = t.Askers.ContainsKey(pid);
            t.Askers[pid] = Now + Patience;
            if (!again) Tell(leader, Asked, t.Id, Card(c).Set("is_recruit", true).Set("msg", Short(wish, LongestWish)));
        }
    }

    static LuaTable Entry(Team t)
    {
        var e = new LuaTable().Set("team_id", t.Id).Set("leader_id", t.Leader).Set("editor", t.Leader).Set("leader_name", NameOf(t.Find(t.Leader)!.Conn!.Selected)).Set("leader_group", 1L).Set("leader_camp", 0L)
            .Set("progress", 0L).Set("disp", t.Settings["disp"]).Set("drop_type", t.Settings["drop_type"]);
        t.Seeks!.Tell(e);
        // One number for each member: the class above, the way of fighting below.
        foreach (var m in t.Members) e.Set(m.Pid, (m.About["voc"] as long? ?? 0) << 32 | (m.About["skill_mastery"] as long? ?? 0));
        return e;
    }

    void EndSearch(Team t)
    {
        t.Seeks = null;
        if (t.Members.Count < 2) Dissolve(t); else TellSearch(t);
    }

    static void TellSearch(Team t)
    {
        var s = t.Seeks;
        TellAll(t, Searching, t.Id, s?.Tag, s?.Most ?? Team.Most, s?.Text ?? "", s?.Checks ?? 0L, s?.Auto ?? false, s?.Limit ?? 0, s?.Since);
    }

    static string Short(string? text, int most) => Guilds.Clean(text ?? "", false) is var clean && clean.Length > most ? clean[..most] : clean;
}
