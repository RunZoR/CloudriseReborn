namespace CloudriseReborn;

/// <summary>The window to report a player, and the commands of the administrators for reports and mutes. See <see cref="Moderation"/>.</summary>
sealed partial class Game
{
    /// <summary>What it carries is not for the log, see Connection.HandleFrame.</summary>
    internal const string ComplaintScript = "scripts/common/complaint.lua";
    /// <summary>Texts the client has in its own language, from its table "errors": muted, with {1} the time left (ERR_GM_ACCOUNT_CHAT_FORBIDDEN).</summary>
    public const long ChatForbidden = -3797719970702283149;
    const int MostListed = 10;

    readonly Moderation _moderation;

    async Task RunReports(CancellationToken stop)
    {
        using var clock = new PeriodicTimer(TimeSpan.FromHours(1));
        try { while (await clock.WaitForNextTickAsync(stop)) try { _moderation.Tidy(DateTime.UtcNow); } catch (IOException e) { Program.Log("Reports: " + e.Message); } }
        catch (OperationCanceledException) { }
    }

    /// <summary>Values: reason, pid, name and sometimes the line of the chat. With a text of one's own: "custom", pid, text.</summary>
    async Task<bool> ComplaintButton(Connection c, object?[] values, CancellationToken stop)
    {
        if (values is not [string reason, long target, ..] || !Moderation.Reasons.ContainsKey(reason)) return false;
        var text = values.ElementAtOrDefault(reason == "custom" ? 2 : 3) as string ?? "";
        if (reason == "custom" && text.Trim().Length == 0) return false;
        if (!Allowed(c, c.Watch.Contacts.Take(), "too many reports at once")) return true;
        (Moderation.Filing Result, long Id, string Target) filed;
        try { filed = _moderation.File(Pid(c.Selected!), NameOf(c), c.Account, target, _store.OwnerOf(target), reason, text); }
        catch (IOException e)
        {
            c.Log("Report not saved: " + e.Message);
            await Tell(c, "Your report could not be saved. Please try again later", stop);
            return true;
        }
        await Tell(c, filed.Result switch
        {
            Moderation.Filing.NotFound => "There is no such player",
            Moderation.Filing.Myself => "You cannot report yourself",
            Moderation.Filing.Repeated => $"You have already reported {filed.Target} for this",
            Moderation.Filing.TooMany => "You have sent too many reports today",
            _ => $"Thank you. Your report about {filed.Target} is saved for the administrators",
        }, stop);
        if (filed.Result != Moderation.Filing.Filed) return true;
        foreach (var o in SignedIn().Where(o => o != c && o.InWorld && MayCommand(o)))
            if (o.Selected is { } me) o.Post(World.ScriptFrame, Pickle.Pack(World.ChatMessage, 0L, World.PlayerLink(me), $"Server: New report {filed.Id} about {filed.Target}, {Moderation.Reasons[reason]}. !reports {filed.Id} shows it", null));
        return true;
    }

    /// <summary>Links and colours of the client would work in the answer, so they are shown as plain text.</summary>
    static string Plain(string text) => text.Replace('[', '(').Replace(']', ')').Replace('<', '(').Replace('>', ')');

    async Task ReportsCommand(Connection c, string[] w, string rest, CancellationToken stop)
    {
        Task Say(string text) => Tell(c, text, stop);
        static string Line(Moderation.Report r) => $"{r.Id}: {r.At[..16]} UTC, {r.Target} (account {r.TargetAccount}), {Moderation.Reasons.GetValueOrDefault(r.Reason, r.Reason)}, from {r.By}{(r.ClosedBy is null ? "" : ", closed")}";
        if (w.Length == 3 && w[1].Equals("done", StringComparison.OrdinalIgnoreCase) && long.TryParse(w[2], out long closing))
        {
            await Say(_moderation.Close(closing, c.Account) ? $"Report {closing} is closed" : $"There is no open report {closing}");
            return;
        }
        if (w.Length == 2 && long.TryParse(w[1], out long id))
        {
            if (_moderation.Reports(closedToo: true).FirstOrDefault(r => r.Id == id) is not { } one) { await Say($"There is no report {id}"); return; }
            await Say(Line(one));
            await Say($"Reporter's account: {one.ByAccount}. {(one.ClosedBy is null ? $"!reports done {id} closes it" : $"Closed by {one.ClosedBy}")}");
            if (one.Text.Length > 0) await Say($"Sent along, not checked: {Plain(one.Text)}");
            return;
        }
        bool all = rest.Length > 0;
        var found = _moderation.Reports(closedToo: all);
        if (all)
        {
            var now = Find(rest) is { } online ? Pid(online.Selected!) : 0;
            found.RemoveAll(r => r.TargetId != now && !r.TargetAccount.Equals(rest, StringComparison.OrdinalIgnoreCase) && !NameKey(r.Target).Equals(NameKey(rest), StringComparison.OrdinalIgnoreCase));
        }
        await Say(all ? $"{found.Count} reports about {rest}" : $"{found.Count} open reports{(found.Count > 0 ? ". !reports NUMBER shows one in full" : "")}");
        foreach (var r in found.Take(MostListed)) await Say(Line(r));
        if (found.Count > MostListed) await Say($"{found.Count - MostListed} older ones are not shown");
    }

    async Task MuteCommand(Connection c, bool mute, string[] w, string who, CancellationToken stop)
    {
        Task Say(string text) => Tell(c, text, stop);
        if (accounts is null) { await Say("Mutes need accounts with passwords (start with -Accounts or -Lan)"); return; }
        if (mute && w.Length == 1)
        {
            var muted = _moderation.Muted();
            await Say($"{muted.Length} muted");
            foreach (var some in muted.Take(40).Chunk(4)) await Say(string.Join(", ", some.Select(m => $"{m.Account} ({Moderation.Words(m.Left)})")));
            return;
        }
        var time = mute ? Moderation.Span(w[1]) : TimeSpan.Zero;
        if (time is null || who.Length == 0) { await Say("Use: " + Help.First(h => h.Name == (mute ? "mute" : "unmute")).Text); return; }
        if (await OneAccount(c, who, stop) is not { } account) return;
        if (!mute)
        {
            if (!_moderation.Unmute(account)) { await Say($"Account {account} is not muted"); return; }
            await Say($"Account {account} may write in the chat again");
        }
        else
        {
            if (accounts.Find(account) is { Admin: true }) { await Say($"{account} is an administrator. Remove that role first."); return; }
            _moderation.Mute(account, time.Value, c.Account);
            await Say($"Account {account} is muted for {Moderation.Words(time.Value)}");
        }
        foreach (var o in SignedIn().Where(o => o.InWorld && o.Account.Equals(account, StringComparison.OrdinalIgnoreCase)))
            if (o.Selected is { } me) o.Post(World.ScriptFrame, Pickle.Pack(World.ChatMessage, 0L, World.PlayerLink(me),
                "Server: " + (mute ? $"You may not write in the chat for {Moderation.Words(time.Value)}" : "You may write in the chat again"), null));
    }
}
