using System.Buffers.Binary;
using System.Net;
using System.Net.Sockets;

namespace CloudriseReborn;

static partial class SelfTest
{
    /// <summary>A healer raises somebody who has fallen: the offer, the button, and everything that has to do nothing.</summary>
    static async Task Rescued(IPEndPoint server, Accounts accounts, CancellationToken stop)
    {
        const int Class = 3;
        const string Healer = "Heilerin", Patient = "Gefallener";
        static Task Say(Peer p, params object?[] m) => p.Send(0xFF, Pickle.Pack(m));
        // Everything up to the answer to a clock message
        static async Task<(List<object?[]> Said, List<byte[]> Frames)> Until(Peer p)
        {
            var (said, frames) = (new List<object?[]>(), new List<byte[]>());
            await p.Send(World.ClientTimeSync, new byte[13]);
            while (true)
            {
                var f = await p.Next();
                if (p.LastType == World.TimeSync) return (said, frames);
                if (p.LastType is 0 or World.ScriptFrame) said.Add(Pickle.Unpack(f)); else if (p.LastType is World.SyncUpdate or World.SyncEnter or World.SyncLeave) frames.Add(f);
            }
        }
        async Task<(Peer, TcpClient, long, List<byte[]>)> Player(string name, bool admin = false)
        {
            accounts.SetPassword(name, "ein gutes Wort", admin);
            var (p, tcp, _) = await Enter(server, accounts.Issue(accounts.Find(name)!, IPAddress.Loopback), name, stop);
            async Task<object?[]> Get(long id) { while (true) if (await p.Next() is var f && p.LastType == 0 && Pickle.Unpack(f) is var m && Equals(m[0], id)) return m; }
            await Say(p, 304, new LuaTable().Set("prop_base_name", name).Set("prop_base_vocation", Class).Set("prop_base_skeleton", 1));
            long pid = (long)((LuaTable)(await Get(628))[1]!)["pid"]!;
            await Say(p, 10, pid);
            await Get(772);
            await p.Send(World.ClientEnter, new byte[21]);
            return (p, tcp, pid, (await Until(p)).Frames);
        }
        int skill = Combat.AnyRescue(Class), wait = Combat.RescueOf(skill)!.Value;
        int after = Game.OfferAfter;
        Game.OfferAfter = 100; // nobody else uses it in the self-test
        try
        {
            var (a, tcpA, pidA, entered) = await Player(Healer, true);
            using var closeA = tcpA;
            var (b, tcpB, pidB, _) = await Player(Patient);
            using var closeB = tcpB;
            static bool Within(List<byte[]> frames, Action<Props> what) { var p = new Props(); what(p); var part = p.ToArray(); return frames.Any(f => f.AsSpan().IndexOf(part) >= 0); }
            static bool Has(List<byte[]> frames, byte[] wanted) => frames.Any(f => f.AsSpan().SequenceEqual(wanted));
            Expect(Within(entered, p => { p.Add(World.Rescues, World.MostRescues); p.Add(248, World.MostRescues); }), "Aufhelfen: der Client weiß beim Betreten der Welt, dass es noch geht");
            Expect(Within(entered, p => { p.Add(245, false); p.Add(246, false); }), "Aufhelfen: draußen zeigt er nicht an, wie oft noch");
            await Say(a, 195, pidB);
            LuaTable? box = null;
            while (box is null) box = (await Until(b)).Said.Find(m => m[0] is 656L) is [_, LuaTable { Array: [LuaTable asked, ..] }] ? asked : null;
            await Say(b, 24, box["msg_id"], 0);
            await Until(b);
            await Until(a);

            async Task Cast(Peer by, long target)
            {
                var body = new byte[233];
                BinaryPrimitives.WriteInt32LittleEndian(body.AsSpan(165), skill);
                BinaryPrimitives.WriteInt64LittleEndian(body.AsSpan(169), target);
                await by.Send(World.ClientCast, body);
            }
            Task Click(int kind) => Say(b, 467, "scripts/common/player.lua", "OnPlayerClickReviveButton", new LuaTable().Set("nReviveType", kind));
            static object?[]? Window(List<object?[]> said, string function) => said.Find(m => m is [714L, "RevivePanel", string f, ..] && f == function);
            // Collects what a player gets until something has come, at most three seconds
            async Task<(List<object?[]> Said, List<byte[]> Frames)> Wait(Peer p, Func<List<object?[]>, List<byte[]>, bool> done, int most = 3000)
            {
                var (said, frames) = await Until(p);
                for (int i = 0; i < most / 50 && !done(said, frames); i++)
                {
                    await Task.Delay(50, stop);
                    var (more, others) = await Until(p);
                    said.AddRange(more);
                    frames.AddRange(others);
                }
                return (said, frames);
            }
            async Task Fall()
            {
                await b.Send(World.ClientScript, Pickle.Pack(World.Unstuck));
                var (said, frames) = await Wait(b, (s, _) => Window(s, "Open") is not null);
                Expect(Window(said, "Open") is not null && (Has(frames, World.Health(pidB, 0, false)) || Has(frames, World.Health(pidB, 0, true))), "Aufhelfen: der andere ist gefallen");
            }
            int longest = wait + Game.OfferAfter + 3000;

            await Cast(a, pidB);
            await Task.Delay(wait + 400, stop);
            var (heard, _) = await Until(b);
            Expect(Window(heard, "ActiveHelpRevive") is null && heard.All(m => m[0] is not 62L) && !heard.Any(m => m.Contains((long)Combat.Rescue)), "Aufhelfen: wer noch steht, bekommt kein Angebot");
            await Click(4);
            Expect(!Has((await Until(b)).Frames, World.Risen(pidB)), "Aufhelfen: der Knopf bewirkt nichts, solange man steht");

            await Fall();
            await Click(4);
            Expect(!Has((await Until(b)).Frames, World.Risen(pidB)), "Aufhelfen: ohne Angebot bewirkt der Knopf nichts");
            await Cast(a, pidB);
            await Cast(a, pidB); // a second healer, or an impatient one
            (heard, var frames) = await Wait(b, (s, _) => Window(s, "ActiveHelpRevive") is not null, longest);
            Expect(Window(heard, "ActiveHelpRevive") is [_, _, _, LuaTable offer] && offer["szText"] is Healer && offer["dwCD"] is 30L, "Aufhelfen: das Fenster zeigt, wer hilft (714)");
            Expect(heard.Any(m => m is [(long)World.ChatMessage, 62L, ..] && m[3] is string line && line == $"{Healer} is raising {Patient}"), "Aufhelfen: die Gruppe sieht, wer wem hilft");
            Expect(heard.Any(m => m.Contains((long)Combat.Rescue)), "Aufhelfen: das Zeichen erscheint am Gefallenen");
            (heard, frames) = await Wait(b, (_, _) => false, 400);
            Expect(heard.All(m => Window([m], "ActiveHelpRevive") is null), "Aufhelfen: zwei zugleich machen nur ein Angebot");
            await Until(a);
            await Click(4);
            (heard, frames) = await Wait(b, (s, _) => Window(s, "Close") is not null);
            Expect(Has(frames, World.Risen(pidB)) && Has(frames, World.Health(pidB, 0.35, true)) && Window(heard, "Close") is not null, "Aufhelfen: er steht auf, mit einem Teil des Lebens, und das Fenster geht zu");
            Expect(Has((await Until(a)).Frames, World.Risen(pidB)), "Aufhelfen: die anderen sehen ihn aufstehen");

            // The offer was for another death
            await Fall();
            await Click(1);
            await Wait(b, (s, _) => Window(s, "Close") is not null);
            await Fall();
            await Click(4);
            Expect(!Has((await Until(b)).Frames, World.Risen(pidB)), "Aufhelfen: ein altes Angebot gilt nicht für den nächsten Tod");
            // Whoever goes away while raising somebody has broken it off
            await Cast(a, pidB);
            var at = Travel.BirthOf(Class);
            await Say(a, 97, new LuaTable().Set("x", at.X + 1500).Set("y", at.Y).Set("z", at.Z));
            await Task.Delay(wait + 500, stop);
            Expect(Window((await Until(b)).Said, "ActiveHelpRevive") is null, "Aufhelfen: wer dabei weggeht, hat es abgebrochen");

            // By command. The button on the spot has been used above, so its wait is running
            static bool Told(List<object?[]> said, string part) => said.Any(m => m[0] is 378L && m[3] is string s && s.Contains(part, StringComparison.Ordinal));
            async Task<List<object?[]>> Command(Peer p, string line) { await Say(p, 115, 0, line); return (await Until(p)).Said; }
            await Until(a);
            await Click(1);
            Expect(!Has((await Until(b)).Frames, World.Risen(pidB)), "!revive: der Knopf am Ort ist noch gesperrt");
            await Command(b, "!revive");
            await Command(b, $"!revive {Patient}");
            Expect(!Has((await Until(b)).Frames, World.Risen(pidB)), "!revive: nur für Verwalter");
            Expect(Told(await Command(a, $"!revive {Patient.ToLowerInvariant()}"), "back on their feet"), "!revive: der Verwalter bekommt eine Antwort");
            (heard, frames) = await Wait(b, (s, _) => Window(s, "Close") is not null);
            Expect(Has(frames, World.Risen(pidB)) && Window(heard, "Close") is not null && heard.All(m => m[0] is not 772L), "!revive: er steht trotz der Sperre am Ort auf, und das Fenster geht zu");
            Expect(Told(await Command(a, $"!revive {Patient}"), "has not fallen") && Told(await Command(a, "!revive"), "has not fallen") && Told(await Command(a, "!revive all"), "Nobody"), "!revive: wer steht, bleibt stehen");
            for (int i = 0; i < 2; i++) // twice in a row, by the fallen administrator
            {
                await a.Send(World.ClientScript, Pickle.Pack(World.Unstuck));
                await Wait(a, (s, _) => Window(s, "Open") is not null);
                await Say(a, 115, 0, "!revive");
                (heard, frames) = await Wait(a, (s, _) => Window(s, "Close") is not null);
                Expect(Has(frames, World.Risen(pidA)) && Window(heard, "Close") is not null, "!revive: ein gefallener Verwalter steht selbst auf, auch mehrmals");
            }
            await Fall();
            await Command(a, $"!heal {Patient}");
            (heard, frames) = await Wait(b, (s, _) => Window(s, "Close") is not null);
            Expect(Has(frames, World.Risen(pidB)), "!heal: wer gefallen ist, steht auch damit wieder auf");
            await Fall();
            await a.Send(World.ClientScript, Pickle.Pack(World.Unstuck));
            await Wait(a, (s, _) => Window(s, "Open") is not null);
            await Until(b);
            await Say(a, 115, 0, "!revive all");
            (heard, frames) = await Wait(a, (s, _) => Told(s, "back on") || Told(s, "Back on"));
            Expect(Has(frames, World.Risen(pidA)) && Told(heard, Healer) && Told(heard, Patient) && Has((await Wait(b, (s, _) => Window(s, "Close") is not null)).Frames, World.Risen(pidB)), "!revive all: die ganze Gruppe steht auf");

            // Respawn points: only for the fallen and for a quest
            foreach (int map in new[] { 2, 14 })
            {
                var point = Quests.On(map).Single(n => n.Tid == Game.RespawnPoint);
                var (comes, goes) = (World.EnterNpc(point), World.Leave([point.Uid]));
                async Task<List<byte[]>> Load(Func<Task> leave)
                {
                    await leave();
                    while (true) if (await a.Next() is var f && a.LastType == 0 && Id(f) == World.LoadSceneMessage) break;
                    await a.Send(World.ClientEnter, new byte[21]);
                    return (await Until(a)).Frames;
                }
                async Task<List<byte[]>> FallThere()
                {
                    await a.Send(World.ClientScript, Pickle.Pack(World.Unstuck));
                    return (await Wait(a, (s, _) => Window(s, "Open") is not null)).Frames;
                }
                frames = await Load(() => Say(a, 115, 0, $"!map {map}"));
                Expect(frames.Count > 2 && !Has(frames, comes), $"Wiederbelebungspunkt: auf Karte {map} unsichtbar, solange man lebt");
                Expect(!Has(frames, World.Risen(pidA)), "Revival: whoever travels alive is not raised");
                Expect(Has(await FallThere(), comes), "Wiederbelebungspunkt: erscheint nach dem Fall");
                await Say(a, 115, 0, "!revive");
                Expect(Has((await Wait(a, (s, _) => Window(s, "Close") is not null)).Frames, goes), "Wiederbelebungspunkt: verschwindet nach dem Aufstehen am Ort");
                Expect(Has(await FallThere(), comes), "Wiederbelebungspunkt: erscheint beim nächsten Fall wieder");
                frames = await Load(() => Say(a, 467, "scripts/common/player.lua", "OnPlayerClickReviveButton", new LuaTable().Set("nReviveType", 3)));
                Expect(frames.Count > 2 && !Has(frames, comes), "Wiederbelebungspunkt: nach der Rückkehr zum Reisepunkt nicht mehr da");
                Expect(Has(frames, World.Risen(pidA)), "Revival: the own figure stands up after the return to the travel point");
            }
        }
        finally { Game.OfferAfter = after; }
    }

    const int RespawnLesson = 4258; // begins by itself and asks the player to use the respawn point in Cloudrise
    const string Learner = "Lernende";

    /// <summary>A character that stands next to the respawn point and has the quest to use it.</summary>
    static void AddLearner(Database db)
    {
        var point = Quests.On(14).Single(n => n.Tid == Game.RespawnPoint);
        db.Add(Learner, new LuaTable().Set("prop_base_name", Learner).Set("prop_base_vocation", 6L).Set("prop_base_skeleton", 1L).Set("pid", 990010L).Set("slot", 1L)
            .Set(IStorage.PlaceKey, new LuaTable(14L, (double)point.X, (double)point.Y, (double)point.Z, 0.0))
            .Set(IStorage.QuestKey, new LuaTable().Set("done", new LuaTable()).Set("active", new LuaTable(new LuaTable((long)RespawnLesson, (long)Quests.Accepted, 0L)))));
        Expect(db.Flush(TimeSpan.FromSeconds(5)), "Wiederbelebungspunkt: Charakter mit der Quest gespeichert");
    }

    /// <summary>The living see a respawn point as long as a quest asks them to use it.</summary>
    static async Task LearningRespawn(IPEndPoint server, Accounts accounts, CancellationToken stop)
    {
        var point = Quests.On(14).Single(n => n.Tid == Game.RespawnPoint);
        foreach (var (quest, map) in new[] { (847, 2), (RespawnLesson, 14) })
        {
            var s = new Quests.State(0);
            s.Active[quest] = Quests.Accepted;
            bool asked = Quests.SignOf(s, map, Game.RespawnPoint) == Quests.Asked;
            s.Active[quest] = Quests.Ready;
            s.Got[quest] = 1;
            Expect(asked && Quests.SignOf(s, map, Game.RespawnPoint) != Quests.Asked, $"Wiederbelebungspunkt: Quest {quest} braucht ihn, bis er benutzt ist");
        }
        accounts.SetPassword(Learner, "ein gutes Wort", false);
        var (p, tcp, _) = await Enter(server, accounts.Issue(accounts.Find(Learner)!, IPAddress.Loopback), Learner, stop);
        using var close = tcp;
        async Task<List<(int Type, byte[] Frame)>> Until()
        {
            var all = new List<(int, byte[])>();
            await p.Send(World.ClientTimeSync, new byte[13]);
            while (true) { var f = await p.Next(); if (p.LastType == World.TimeSync) return all; all.Add((p.LastType, f)); }
        }
        await p.Send(0xFF, Pickle.Pack(10, 990010L));
        while (true) if (await p.Next() is var f && p.LastType == 0 && Id(f) == World.LoadSceneMessage) break;
        await p.Send(World.ClientEnter, new byte[21]);
        static bool Has(List<(int Type, byte[] Frame)> all, int type, byte[] wanted) => all.Any(m => m.Type == type && m.Frame.AsSpan().SequenceEqual(wanted));
        Expect(Has(await Until(), World.SyncEnter, World.EnterNpc(point)), "Wiederbelebungspunkt: mit der Quest auch lebend sichtbar");
        await p.Send(0xFF, Pickle.Pack(11, point.Uid));
        var after = await Until();
        Expect(after.Any(m => m.Type == 0 && Pickle.Unpack(m.Frame) is [100L, LuaTable t] && Equals(t["ID"], (long)RespawnLesson) && Equals(t["status"], (long)Quests.Ready)), "Wiederbelebungspunkt: die Quest lässt sich erfüllen");
        Expect(Has(after, World.SyncLeave, World.Leave([point.Uid])), "Wiederbelebungspunkt: danach verschwindet er");
    }
}
