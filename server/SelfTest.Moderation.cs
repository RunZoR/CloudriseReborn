using System.Net;

namespace CloudriseReborn;

/// <summary>Reports of players and mutes, see <see cref="Moderation"/>.</summary>
static partial class SelfTest
{
    /// <summary>Limits, times and what is still there after a restart.</summary>
    static void Moderating(string dir)
    {
        Expect(Moderation.Span("30") == TimeSpan.FromMinutes(30) && Moderation.Span("45m") == TimeSpan.FromMinutes(45) && Moderation.Span("2H") == TimeSpan.FromHours(2) && Moderation.Span("365d") == TimeSpan.FromDays(365),
            "Mute: times in minutes, hours and days");
        Expect(new[] { "", "0", "0m", "-5", "366d", "999999h", "1w", "1.5h", "abc", "9999999", "５m" }.All(t => Moderation.Span(t) is null), "Mute: other times are refused");
        Expect(Moderation.Words(TimeSpan.FromSeconds(5)) == "1 min" && Moderation.Words(TimeSpan.FromMinutes(60)) == "1 h" && Moderation.Words(TimeSpan.FromMinutes(125)) == "2 h 5 min"
            && Moderation.Words(TimeSpan.FromHours(51)) == "2 d 3 h", "Mute: times are written out");

        using (var db = new Database(dir))
        {
            foreach (var (account, name, pid) in new[] { ("Ada", "Anna", 1001L), ("Ada", "Zweite", 1002L), ("Ben", "Bernd", 1003L) })
                db.Add(account, new LuaTable().Set("prop_base_name", name).Set("prop_base_vocation", 1L).Set("pid", pid).Set("slot", pid - 1000));
            db.Add("Ben", new LuaTable().Set("prop_base_name", "Kurz").Set("prop_base_vocation", 1L).Set("pid", 1004L).Set("slot", 2L));
            Expect(db.OwnerOf(1004) is ("Kurz", "Ben") && db.OwnerOf(1001) is ("Anna", "Ada") && db.OwnerOf(77) is null, "Reports: a character made just now is known before it is written");
            db.Delete(1004);
            Expect(db.OwnerOf(1004) is null, "Reports: a deleted one is not");
            Expect(db.Flush(TimeSpan.FromSeconds(5)), "Reports: characters are saved");
            Expect(db.OwnerOf(1004) is null && db.OwnerOf(1003) is ("Bernd", "Ben"), "Reports: the same after writing");
            var m = new Moderation(dir);
            var now = DateTime.UtcNow;
            Expect(m.File(1001, "Anna", "Ada", 1003, db.OwnerOf(1003), "rude", "Unfug\nund mehr", now) is (Moderation.Filing.Filed, 1, "Bernd")
                && m.Reports() is [{ Id: 1, By: "Anna", ByAccount: "Ada", TargetId: 1003, Target: "Bernd", TargetAccount: "Ben", Reason: "rude", Text: "Unfug und mehr", ClosedBy: null }], "Reports: saved with name and account of the server");
            Expect(m.File(1002, "Zweite", "ADA", 1003, db.OwnerOf(1003), "rude", "Unfug und mehr", now).Result == Moderation.Filing.Repeated, "Reports: the same one of the same account counts once a day");
            Expect(m.File(1001, "Anna", "Ada", 1002, db.OwnerOf(1002), "afk", "", now).Result == Moderation.Filing.Myself && m.File(1001, "Anna", "Ada", 77, db.OwnerOf(77), "afk", "", now).Result == Moderation.Filing.NotFound, "Reports: not about oneself, not about nobody");
            for (int i = 1; i < Moderation.MostADay; i++) Expect(m.File(1001, "Anna", "Ada", 1003, db.OwnerOf(1003), "custom", "Text " + i, now).Result == Moderation.Filing.Filed, "Reports: up to the limit of a day");
            Expect(m.File(1001, "Anna", "Ada", 1003, db.OwnerOf(1003), "custom", "zu viel", now).Result == Moderation.Filing.TooMany && m.File(1003, "Bernd", "Ben", 1001, db.OwnerOf(1001), "afk", new string('x', 5000), now).Result == Moderation.Filing.Filed
                && m.Reports()[0].Text.Length == Moderation.LongestText, "Reports: the limit counts per account, long texts are cut");
            Expect(m.Close(1, "Chef") && !m.Close(1, "Chef") && !m.Close(999, "Chef") && m.Reports().All(r => r.Id != 1) && m.Reports(closedToo: true).Last() is { Id: 1, ClosedBy: "Chef" }, "Reports: closed ones only on request");

            Outside(dir, $"UPDATE player_reports SET reported_at = '{now.AddDays(-Moderation.KeepDays).AddMinutes(5):yyyy-MM-dd HH:mm:ss}' WHERE id = 2");
            Outside(dir, $"UPDATE player_reports SET reported_at = '{now.AddDays(-Moderation.KeepDays).AddMinutes(-5):yyyy-MM-dd HH:mm:ss}' WHERE id IN (1, 3)");
            m.Tidy(now);
            Expect(m.Reports(closedToo: true).Select(r => r.Id).Order().Take(2).SequenceEqual([2L, 4L]), "Reports: gone after 90 days, open or closed, not before");

            m.Mute("Ben", TimeSpan.FromHours(2), "Chef");
            m.Mute("ben", TimeSpan.FromHours(1), "Chef");
            m.Mute("Ada", TimeSpan.FromMinutes(5), "Chef");
            Expect(m.MutedFor("BEN") is { TotalMinutes: > 59 and <= 60 } && m.Muted().Length == 2 && m.MutedFor("Ben", now.AddHours(3)) is null && m.MutedFor("Cora") is null, "Mute: a new time replaces the old one, and it ends by itself");
            Expect(m.Unmute("ADA") && !m.Unmute("Ada") && m.MutedFor("Ada") is null, "Mute: lifted");
        }
        using (var again = new Database(dir))
        {
            Expect(new Moderation(dir) is var m && m.MutedFor("Ben") is { TotalMinutes: > 58 and <= 60 } && m.MutedFor("Ada") is null && m.Reports().Count > 0, "Mute and reports: still there after a restart");
            m.Tidy(DateTime.UtcNow.AddHours(2));
            Expect(new Moderation(dir).MutedFor("Ben") is null, "Mute: one that is over leaves the database");
        }
    }

    /// <summary>The window of the client and the commands over the connection. Returns the ordinary player after a new login.</summary>
    static async Task<Peer> Moderated(Peer boss, long bossPid, Peer guest, long guestPid, Accounts accounts, IPEndPoint game, Func<string, Task<string>> answer, Func<Peer, Task<List<object?[]>>> until, Func<Peer, long, Task<object?[]>> get, CancellationToken stop)
    {
        const string Script = "scripts/common/complaint.lua";
        async Task<string[]> Press(params object?[] values)
        {
            await guest.Send(0xFF, Pickle.Pack([467, Script, "Complaint", .. values]));
            return [.. (await until(guest)).Where(m => Equals(m[0], 378L)).Select(m => (string)m[3]!)];
        }
        async Task<string[]> Heard() => [.. (await until(boss)).Where(m => Equals(m[0], 378L)).Select(m => (string)m[3]!)];
        await until(guest);
        await until(boss);

        Expect(await Press("rude", bossPid, "Falscher Name", "[c ff1111]Schimpfwort[/c]") is [var thanks] && thanks.Contains("Thank you") && thanks.Contains("Spielleiter"), "Report: the player gets an answer with the real name");
        Expect(await Heard() is [var news] && news.Contains("about Spielleiter, insults") && !news.Contains("Schimpfwort"), "Report: administrators in the game hear of it");
        Expect(await Press("custom", bossPid, "steht im Weg") is [var own] && own.Contains("Thank you"), "Report: with a text of one's own");
        Expect(await Press("negative", bossPid, "Spielleiter") is [var short1] && short1.Contains("Thank you") && await Press("negative", bossPid, "Spielleiter") is [var twice] && twice.Contains("already"), "Report: without a text, and only once");
        Expect(await Press("afk", guestPid, "x") is [var me] && me.Contains("yourself") && await Press("afk", 987654321L, "x") is [var none] && none.Contains("no such player"), "Report: oneself or nobody");
        foreach (object?[] bad in (object?[][])[[], ["rude"], ["rude", "x"], ["unsinn", bossPid, "x"], ["custom", bossPid], ["custom", bossPid, "  "], ["custom", bossPid, 5L], [1L, bossPid]])
            Expect((await Press(bad)).Length == 0, "Report: wrong values are ignored");
        Expect((await Heard()).Length == 2, "Report: each saved one is told once");

        Expect((await answer("!reports")).Contains("3 open reports"), "!reports counts them");
        var list = await Heard();
        Expect(list.Length == 3 && list.All(l => l.Contains("Spielleiter (account Meister)") && l.Contains("from Mit Leerzeichen")), "!reports lists them");
        string number = list.Single(l => l.Contains("insults"))["Server: ".Length..].Split(':')[0];
        await answer("!reports " + number);
        Expect(await Heard() is [var whose, var sent] && whose.Contains("Opfer") && sent.Contains("(c ff1111)Schimpfwort") && !sent.Contains('['), "!reports NUMBER shows the text without markup");
        Expect((await answer("!reports done " + number)).Contains("is closed") && (await answer("!reports done " + number)).Contains("no open report") && (await answer("!reports 99999")).Contains("no report"), "!reports done");
        Expect((await answer("!reports")).Contains("2 open") && (await Heard()).Length == 2 && (await answer("!reports spielleiter")).Contains("3 reports about") && (await Heard()).Any(l => l.EndsWith("closed"))
            && (await answer("!reports mit leerzeichen")).Contains("0 reports"), "!reports with a name also shows closed ones");
        await Heard();

        Expect((await answer("!mute")).Contains("0 muted") && (await answer("!mute 5m")).Contains("Use:") && (await answer("!mute Opfer")).Contains("Use:") && (await answer("!mute 0m Opfer")).Contains("Use:")
            && (await answer("!mute 5m Niemand")).Contains("No matching") && (await answer("!mute 5m Meister")).Contains("administrator"), "!mute explains what is missing");
        Expect((await answer("!mute 2h mit leerzeichen")).Contains("Account Opfer is muted for 2 h"), "!mute by the name of the character");
        await until(boss); // the command tells the muted player after its answer
        Expect((await until(guest)).Any(m => Equals(m[0], 378L) && ((string)m[3]!).Contains("may not write in the chat for 2 h")), "the muted player is told");

        async Task Silent(string when, params long[] channels)
        {
            foreach (long channel in channels)
            {
                await guest.Send(0xFF, Pickle.Pack(115, channel, "hallo", channel == 1 ? new LuaTable().Set("pid", bossPid).Set("name", "Spielleiter") : null));
                var said = await until(guest);
                Expect(said.Any(m => Equals(m[0], 270L) && Equals(m[1], Game.ChatForbidden) && m[2] is string left && left.Contains(" h")) && !said.Any(m => Equals(m[0], 378L)), $"muted on channel {channel}, {when}");
            }
            Expect((await Heard()).Length == 0, "nobody hears a muted player, " + when);
        }
        await Task.Delay(1000, stop); // the limit for chat lines comes first
        await Silent("at once", 0, 1, 2, 3, 4, 5, 6);
        Expect(await Press("afk", bossPid, "x") is [var still] && still.Contains("Thank you"), "a muted player can still report");
        await Heard();

        var (p, _, _) = await Enter(game, accounts.Issue(accounts.Find("Opfer")!, IPAddress.Loopback), "Opfer", stop);
        guest = p;
        await guest.Send(0xFF, Pickle.Pack(10, guestPid));
        await get(guest, 772);
        await guest.Send(3, new byte[21]);
        await get(guest, 546);
        await until(guest);
        await Heard();
        await Silent("after a new login", 0, 1, 2, 3, 4, 5);
        await guest.Send(0xFF, Pickle.Pack(115, 0, "!unmute Opfer"));
        await Task.Delay(1000, stop);
        await Silent("whatever the player types", 5);

        Expect((await answer("!mute")).Contains("1 muted") && await Heard() is [var who] && who.Contains("Opfer ("), "!mute alone lists them");
        Expect((await answer("!unmute account:Opfer")).Contains("may write") && (await answer("!unmute Opfer")).Contains("not muted"), "!unmute");
        await until(guest);
        await Task.Delay(1000, stop);
        await guest.Send(0xFF, Pickle.Pack(115, 5, "wieder da"));
        Expect((await until(guest)).Any(m => Equals(m[0], 378L) && Equals(m[3], "wieder da")) && await Heard() is ["wieder da"], "after that the chat works again");
        return guest;
    }
}
