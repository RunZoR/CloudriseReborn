using System.Buffers.Binary;
using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;

namespace CloudriseReborn;

/// <summary>Lines a player says by himself: what the window saves, the programs that speak, and what others hear.</summary>
static partial class SelfTest
{
    static void ShoutsSaved()
    {
        LuaTable? all = null;
        LuaTable? Do(string what, params object?[] a) { if (Shouts.Do(all, what, a) is not var (next, changed)) return null; all = next; return changed; }
        object? Shown(string name) => Shouts.Values(all).Hash.LastOrDefault(v => Equals(v.Key, "\0\0TeamShout." + name)).Value;
        Expect(Shown("TransCV") is true && Shown("Plan") is 1L && Shown("SelectType") is 1L && Do("OnEnablePlan", 1L) is null, "Zurufe: am Anfang ist nichts eingestellt, und ein leerer Platz lässt sich nicht einschalten");
        Expect(Do("SavePlan", 2L, 7L, 1063003L, null, "[img]skillname[/c] now, targetname!") is { Hash.Count: 2 } && Shown("SkillShoutText2") is "imgskillname/c now, targetname!" && Shown("SkillTid2") is null && Shown("SkillSave2") is 7L,
            "Zurufe: ein Platz für eine Fähigkeit, ohne die Zeichen des Clients im Text");
        Expect(Shouts.ForPrograms(all, 5).Speaking.Count == 0 && Do("OnEnablePlan", 2L) is not null && Shown("Enable2") is true && Shouts.ForPrograms(all, 5) is { Speaking: { Count: 1 } speaking, Notes: var notes }
            && speaking.Contains(450224) && notes["TeamShout.SkillSave2"] is 7L, "Zurufe: eingeschaltet spricht das Programm dieses Platzes");
        Expect(Do("SavePlan", 9L, 1L, 1063003L, null, "x") is null && Do("SavePlan", 1L, 1L, 1063003L, null, "  ") is null && Do("SavePlan", 1L, 1L, 1063003L, null, new string('x', 200)) is null && Do("SetShoutType", 3L) is null && Do("Nonsense") is null,
            "Zurufe: Unsinn wird nicht gespeichert");
        Expect(Do("SavePlan", 1L, 2L, null, "/teamchannel", "x") is null && Do("SetShoutType", 2L) is not null && Do("SavePlan", 1L, 2L, null, "/teamchannel/guildchannel/other", "I am down") is not null && Shown("OSCSave1") is "/teamchannel/guildchannel"
            && Do("OnEnablePlan", 1L) is not null && Shouts.ForPrograms(all, 5) is { Speaking: var both, Notes: var told } && both.SetEquals([450224, 450234]) && told["TeamShout.KilledIndex"] is 1L && told["TeamShout.KillIndex"] is null,
            "Zurufe: ein Augenblick, dessen Programm wartet");
        Expect(Do("SavePlan", 3L, 8L, null, "/normalchannel", "Hello targetname, I am myname") is not null && Shouts.At(all, Shouts.Moment.GroupGrows, "Ann", "Bob").Length == 0 && Do("OnEnablePlan", 3L) is not null
            && Shouts.At(all, Shouts.Moment.GroupGrows, "Ann", "Bob") is [("Hello Bob, I am Ann", [0])] && Shouts.At(all, Shouts.Moment.Leaves, "Ann", "").Length == 0, "Zurufe: ein Augenblick, den der Server selbst kennt");
        Expect(Pickle.Pack(Shouts.Values(all)).Length > 0 && Do("OnEnablePlan", 3L) is not null && Shown("OSTEnable3") is false, "Zurufe: und wieder aus");
    }

    /// <summary>With the programs of the client: whoever has told his skill to speak does so when he uses it, and not with another one.</summary>
    static async Task ShoutsSpoken(CancellationToken stop)
    {
        const int Vanish = 1063001, Other = 1063003, Speaker = 450224; // the first one is on the list the window offers this class
        if (Library.Open() is not { } library || library.Row("skill", Vanish) is null || library.Row("buff", Speaker) is null || library.Program($"combat/buff/{Speaker}") is null) return;
        const long pid = 91;
        Place at = new(5, 0, 0, 0, 0);
        var said = new ConcurrentQueue<(long Who, int Channel, string Text)>();
        var stats = new Stats(5, Levels.Last, []);
        var fight = new Fight((_, _, _, _) => { }, (_, _, _) => { }, (_, _) => { }, id => id == pid ? at : null, (_, _, _) => { }, _ => stats, _ => null, (_, _, _) => { }, (_, _, _) => { }, _ => [pid]);
        fight.UsePrograms(true, library);
        fight.Shouted += (who, channel, text) => said.Enqueue((who, channel, text));
        fight.Know(pid, new("Ann", 5, 1, Levels.Last, 0, new Dictionary<long, int>(), new LuaTable(), new Dictionary<(int, bool), int>()));
        var lists = Enumerable.Range(1, 200).Where(n => Shouts.SkillOf(5, n) == Vanish).ToArray();
        long number = lists.Length > 0 ? lists[0] : 7;
        LuaTable? all = Shouts.Do(null, "SavePlan", [2L, number, (long)Vanish, null, "myname: skillname!"])!.Value.Next;
        using var halt = CancellationTokenSource.CreateLinkedTokenSource(stop);
        var running = fight.Run(halt.Token);
        async Task<bool> Until(Func<bool> done, int ms = 4000) { for (int i = 0; i < ms / 20 && !done(); i++) await Task.Delay(20, stop); return done(); }
        async Task Use(int skill)
        {
            var body = new byte[45];
            BinaryPrimitives.WriteInt32LittleEndian(body, skill);
            fight.Cast(pid, at, new(skill, 0, body));
            await Task.Delay(1500, stop);
        }
        void Tell() { var (notes, speaking) = Shouts.ForPrograms(all, 5); fight.Speak(pid, notes, speaking); }
        Tell();
        await Use(Vanish);
        Expect(said.IsEmpty && !fight.Carries(pid, Speaker), "Zurufe: ein ausgeschalteter Platz schweigt");
        all = Shouts.Do(all, "OnEnablePlan", [2L])!.Value.Next;
        Tell();
        Expect(fight.Carries(pid, Speaker), "Zurufe: eingeschaltet wartet sein Programm");
        await Use(Other);
        Expect(said.IsEmpty, "Zurufe: eine andere Fähigkeit bleibt still");
        await Use(Vanish);
        Expect(await Until(() => !said.IsEmpty) && said.TryPeek(out var line) && line is (pid, 0, var text) && text.StartsWith("Ann: ", StringComparison.Ordinal) && text.EndsWith('!') && !text.Contains("skillname"), $"Zurufe: die gewählte spricht mit Namen ({string.Join('|', said)})");
        halt.Cancel();
        await running;
    }

    /// <summary>Over the connection: what the window saves comes back to it, and the group reads the line for somebody who has just come.</summary>
    static async Task ShoutsHeard(IPEndPoint server, Accounts accounts, CancellationToken stop)
    {
        static Task Say(Peer p, params object?[] m) => p.Send(0xFF, Pickle.Pack(m));
        static async Task<List<object?[]>> Until(Peer p) // everything up to the answer to a clock message
        {
            var said = new List<object?[]>();
            await p.Send(World.ClientTimeSync, new byte[13]);
            while (true)
            {
                var f = await p.Next();
                if (p.LastType == World.TimeSync) return said;
                if (p.LastType is 0 or World.ScriptFrame) said.Add(Pickle.Unpack(f));
            }
        }
        async Task<(Peer, TcpClient, long, List<object?[]>)> Player(string name)
        {
            accounts.SetPassword(name, "ein gutes Wort", false);
            var (p, tcp, _) = await Enter(server, accounts.Issue(accounts.Find(name)!, IPAddress.Loopback), name, stop);
            p.WithBounties = true; // the values of windows, which other tests do not want to see
            async Task<object?[]> Get(long id) { while (true) if (await p.Next() is var f && p.LastType == 0 && Pickle.Unpack(f) is var m && Equals(m[0], id)) return m; }
            await Say(p, 304, new LuaTable().Set("prop_base_name", name).Set("prop_base_vocation", 5).Set("prop_base_skeleton", 1));
            long pid = (long)((LuaTable)(await Get(628))[1]!)["pid"]!;
            await Say(p, 10, pid);
            await Get(772);
            await p.Send(World.ClientEnter, new byte[21]);
            return (p, tcp, pid, await Until(p));
        }
        static bool Knows(List<object?[]> said, string name, object value) => said.Any(m => m is [744L, _, LuaTable values, ..] && values.Hash.Any(v => Equals(v.Key, "\0\0TeamShout." + name) && Equals(v.Value, value)));
        var (a, tcpA, _, entered) = await Player("Ruferin");
        using var closeA = tcpA;
        var (b, tcpB, pidB, _) = await Player("Neuling");
        using var closeB = tcpB;
        async Task<bool> Learns(Peer p, List<object?[]> said, string name, object value) { for (int i = 0; i < 100 && !Knows(said, name, value); i++) { said.AddRange(await Until(p)); await Task.Delay(20, stop); } return Knows(said, name, value); }
        Expect(await Learns(a, entered, "Plan", 1L) && Knows(entered, "TransCV", true), "Zurufe: das Fenster weiß beim Betreten der Welt, was gespeichert ist");
        async Task Button(string what, params object?[] v) => await Say(a, [Game.InvokeServer, Shouts.Script, what, .. v]);
        await Button("SetShoutType", 2L);
        await Button("SavePlan", 1L, (long)Shouts.Moment.GroupGrows, null, "/teamchannel", "Welcome targetname!");
        await Button("OnEnablePlan", 1L);
        Expect(await Learns(a, [], "OSTEnable1", true), "Zurufe: was das Fenster speichert, kommt zurück");
        await Say(a, 195, pidB);
        LuaTable? box = null;
        while (box is null) box = (await Until(b)).Find(m => m[0] is 656L) is [_, LuaTable { Array: [LuaTable asked, ..] }] ? asked : null;
        await Say(b, 24, box["msg_id"], 0);
        bool heard = false;
        for (int i = 0; i < 100 && !heard; i++) { heard = (await Until(b)).Any(m => m is [378L, 2L, _, Shouts.Mark + "Welcome Neuling!", ..]); await Task.Delay(20, stop); }
        Expect(heard, "Zurufe: die Gruppe liest, was für neue Leute gedacht ist, mit dem Zeichen zum Ausblenden");
    }
}
