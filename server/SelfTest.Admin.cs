using System.Net;
using System.Net.Sockets;

namespace CloudriseReborn;

/// <summary>The commands of the administrators, with one administrator and one ordinary player.</summary>
static partial class SelfTest
{
    static async Task Commands(IPEndPoint game, Accounts accounts, CancellationToken stop)
    {
        accounts.SetPassword("Meister", "ein gutes Wort", true);
        accounts.SetPassword("Opfer", "ein gutes Wort", false);

        async Task<(Peer P, TcpClient Tcp, long Pid)> Join(string account, string name)
        {
            var (p, tcp, _) = await Enter(game, accounts.Issue(accounts.Find(account)!, IPAddress.Loopback), account, stop);
            await p.Send(0xFF, Pickle.Pack(304, new LuaTable().Set("prop_base_name", name).Set("prop_base_vocation", 1)));
            var made = await Get(p, 628);
            long pid = (long)((LuaTable)made[1]!)["pid"]!;
            await p.Send(0xFF, Pickle.Pack(10, pid));
            await Get(p, 772);
            await p.Send(3, new byte[21]);
            await Get(p, 546);
            return (p, tcp, pid);
        }
        async Task<object?[]> Get(Peer p, long id) { while (true) if (await p.Next() is var f && p.LastType == 0 && Pickle.Unpack(f) is var m && Equals(m[0], id)) return m; }
        async Task<List<object?[]>> Until(Peer p) // the script messages up to the answer to a clock message
        {
            var all = new List<object?[]>();
            await p.Send(2, new byte[13]);
            while (true) { var f = await p.Next(); if (p.LastType == World.TimeSync) return all; if (p.LastType == 0) all.Add(Pickle.Unpack(f)); }
        }

        var (boss, tcpBoss, _) = await Join("Meister", "Spielleiter");
        using var closingBoss = tcpBoss;
        var (guest, tcpGuest, guestPid) = await Join("Opfer", "Mit Leerzeichen");
        using var closingGuest = tcpGuest;
        await Until(boss);
        await Until(guest);

        Task Type(Peer p, string line) => p.Send(0xFF, Pickle.Pack(115, 0, line));
        async Task<string> Answer(string line) { await Type(boss, line); return (string)(await Get(boss, 378))[3]!; }

        foreach (var line in new[] { "!help", "!who", "!level 50", "!money 1000", "!coins 5", "!item 17077317", "!heal", "!summon Spielleiter", "!tp Spielleiter", "!announce Hallo",
            "!kick Spielleiter", "!ban Spielleiter", "!unban Opfer", "!map 3", "!enemy", "!buff 1034052" }) await Type(guest, line);
        Expect((await Until(guest)).Count == 0 && (await Until(boss)).Count == 0 && accounts.Find("Meister") is { Banned: false }, "ein gewöhnlicher Spieler darf keinen Befehl");

        await Type(boss, "!help");
        var lines = (await Until(boss)).Where(m => Equals(m[0], 378L)).Select(m => (string)m[3]!).ToArray();
        Expect(lines.Length > 10 && lines.Any(l => l.Contains("!summon")) && !lines.Any(l => l.Contains('<') || l.Contains('[')), "!help listet die Befehle");
        Expect((await Until(guest)).Count == 0, "die Antworten sieht nur der Verwalter");
        Expect((await Answer("!unsinn")).Contains("Unknown") && (await Answer("!level 500")).Contains("Use:") && (await Answer("!item 1")).Contains("no item")
            && (await Answer("!money 5 Niemand")).Contains("online"), "falsche Befehle werden erklärt");

        Expect((await Answer("!money 1234 mit leerzeichen")).Contains("has 1234 silver"), "Geld für einen anderen Spieler, Name mit Leerzeichen");
        Expect((await Until(guest)).All(m => !Equals(m[0], 378L)), "Geld kommt ohne Chatzeile an");
        Expect((await Answer("!money -5000 Mit Leerzeichen")).Contains("has 0 silver"), "Geld nie unter null");
        Expect((await Answer("!level 20 Mit Leerzeichen")).Contains("level 20"), "Stufe für einen anderen");
        Expect((await Answer("!who")).StartsWith("Server: 2 online") && (await Get(boss, 378))[3] is string who && who.Contains("Mit Leerzeichen (level 20, map"), "!who zeigt alle mit ihrer Stufe");
        await Until(boss);
        await Until(guest);
        Expect((await Answer("!heal Mit Leerzeichen")).Contains("healed"), "heilen");

        await Type(boss, "!map 3");
        await Get(boss, 772);
        await boss.Send(3, new byte[21]);
        await Get(boss, 546);
        await Type(boss, "!summon Mit Leerzeichen");
        var load = await Get(guest, 772);
        Expect((long)((LuaTable)load[2]!)["scene_tid"]! == 3, "!summon holt den Spieler auf die eigene Karte");
        await guest.Send(3, new byte[21]);
        await Get(guest, 546);
        await Until(boss);
        await Type(boss, "!tp Mit Leerzeichen");
        Expect((long)((LuaTable)(await Get(boss, 772))[2]!)["scene_tid"]! == 3, "!tp reist zum Spieler");
        await boss.Send(3, new byte[21]);
        await Get(boss, 546);
        await Until(guest);

        await Type(boss, "!announce Neustart in 5 Minuten");
        var said = await Get(guest, 378);
        Expect((long)said[1]! == 5 && (string)said[3]! == "Server: Neustart in 5 Minuten", "Servernachricht an alle");
        await Until(boss);

        // The role is looked up for every command, also while the administrator stays online.
        accounts.SetPassword("Ersatz", "ein gutes Wort", true);
        accounts.SetAdmin("Meister", false);
        await Type(boss, "!who");
        Expect((await Until(boss)).Count == 0, "wem die Rolle entzogen wurde, der darf sofort nichts mehr");
        accounts.SetAdmin("Meister", true);

        Expect((await Answer("!ban Spielleiter")).Contains("administrator"), "Verwalter lassen sich nicht sperren");
        var ticket = accounts.Issue(accounts.Find("Opfer")!, IPAddress.Loopback);
        Expect((await Answer("!ban Mit Leerzeichen")).Contains("banned") && await IsClosed(guest) && accounts.Find("Opfer") is { Banned: true }, "!ban sperrt das Konto und trennt den Spieler");
        var (refused, tcpRefused, answer) = await Enter(game, ticket, "Opfer", stop);
        using (tcpRefused) Expect(answer == "error auth-failed" && await IsClosed(refused), "gesperrt kommt niemand mehr hinein");
        Expect((await Answer("!unban Opfer")).Contains("unlocked") && accounts.Find("Opfer") is { Banned: false }, "!unban hebt die Sperre auf");

        var (again, tcpAgain, _) = await Enter(game, accounts.Issue(accounts.Find("Opfer")!, IPAddress.Loopback), "Opfer", stop);
        using var closingAgain = tcpAgain;
        await again.Send(0xFF, Pickle.Pack(10, guestPid));
        await Get(again, 772);
        Expect((await Answer("!kick Mit Leerzeichen")).Contains("disconnected") && await IsClosed(again), "!kick trennt, auch beim Kartenladen");
    }
}
