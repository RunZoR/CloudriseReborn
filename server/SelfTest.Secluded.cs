using System.Net;
using System.Net.Sockets;

namespace CloudriseReborn;

/// <summary>Parts of the story no road leads to: which maps they are, where one arrives, and the window that asks.</summary>
static partial class SelfTest
{
    static async Task Hidden(string dir, Accounts accounts, CancellationToken all)
    {
        Expect(Travel.Stations.Values.All(s => Secluded.Is(s.Map) == Travel.IsPlayground(s.Map)) && Dungeons.All.Keys.All(d => !Secluded.Is(d)) && !Secluded.Is(HomeRules.Map) && !Secluded.Is(-1), "Verborgene Karten: wohin ein Reisepunkt oder ein Eingang führt, ist keine");
        var steps = Quests.All.SelectMany(q => q.Value.Goals.Select(g => new Secluded.Step(g.Map, g.Tids, g.Place, g.Kind == "TargetMonster")).Append(new(q.Value.SubmitMap, [q.Value.SubmitNpc], null, false)))
            .Where(s => Secluded.Is(s.Map) && (s.Place is not null || Quests.On(s.Map).Any(n => s.Tids.Contains(n.Tid)))).ToArray();
        double Off(Secluded.Step s, Place at) => Quests.On(s.Map).FirstOrDefault(n => s.Tids.Contains(n.Tid)) is { } n ? Math.Sqrt(Math.Pow(n.X - at.X, 2) + Math.Pow(n.Y - at.Y, 2)) : 0;
        Expect(steps.Length > 100 && steps.All(s => Secluded.Arrival(s) is var at && at.Map == s.Map && (s.Fight || Off(s, at) is 0 or > 60 and < 900)), $"Verborgene Karten: bei allen {steps.Length} Schritten kommt man neben dem an, der gemeint ist");

        const int Bard = 3;
        var (id, quest) = Quests.All.First(q => q.Value is { AcceptNpc: not 0, Goals: [{ Kind: "TargetRegion" } goal] } o && (o.Vocations & 1 << Bard) != 0 && Secluded.Is(goal.Map) && o.SubmitMap == goal.Map && Travel.Stations.Values.Any(s => s.Map == o.Map));
        int hidden = quest.Goals[0].Map;
        var state = new Quests.State(Bard);
        Expect(!state.CanAccept(id) && state.Renew(id) && state.CanAccept(id) && state.Level >= quest.Level, "Geschichte: für einen Versuch gilt alles vor einem Auftrag als erledigt");
        state.Active[id] = Quests.Accepted;
        var from = Travel.Stations.Values.First(s => s.Map == quest.Map).Place;
        Expect(Secluded.WayOf(state, id, quest.Map, null) is { } there && there.Map == hidden && Secluded.WayOf(state, id, hidden, from) is null && !Secluded.IsOver(state, hidden), "Geschichte: zum nächsten Schritt führt ein Weg, und wer schon da ist, braucht keinen");
        var home = Quests.All.First(q => q.Value is { SubmitNpc: not 0, Goals: [] } && Travel.Stations.Values.Any(s => s.Map == q.Value.SubmitMap) && q.Value.SubmitMap != quest.Map);
        state.Active.Clear();
        state.Active[home.Key] = Quests.Ready;
        Expect(Secluded.WayOf(state, home.Key, hidden, from) is { } back && back.Map == home.Value.SubmitMap && Secluded.WayOf(state, home.Key, quest.Map, from) is null, "Geschichte: von dort führt einer zurück, zwischen gewöhnlichen Karten nicht");
        Expect(Secluded.WayOut(from, null) == from && Travel.Stations.Values.Any(s => s.Place == Secluded.WayOut(null, null)), "Geschichte: hinaus geht es, woher man kam, sonst an einen Reisepunkt");

        using var stop = CancellationTokenSource.CreateLinkedTokenSource(all);
        try
        {
            Directory.CreateDirectory(dir);
            var game = new Game(dir, accounts);
            var listener = new TcpListener(IPAddress.Loopback, 0);
            _ = Program.Serve(listener, game, stop.Token);
            accounts.SetPassword("Reise", "ein gutes Wort", true);
            var (p, tcp, _) = await Enter((IPEndPoint)listener.LocalEndpoint, accounts.Issue(accounts.Find("Reise")!, IPAddress.Loopback), "Reise", all);
            using var closing = tcp;
            long pid = 0;
            Task Say(params object?[] m) => p.Send(0xFF, Pickle.Pack(m));
            async Task<object?[]> Get(long what) { while (true) if (await p.Next() is var f && p.LastType == 0 && Pickle.Unpack(f) is var m && Equals(m[0], what)) return m; }
            async Task<LuaTable> Box() => (LuaTable)((LuaTable)(await Get(Trades.Box))[1]!).Array[0]!;
            async Task<Place> Travelled()
            {
                var to = (LuaTable)(await Get(772))[2]!;
                await p.Send(World.ClientEnter, new byte[21]);
                await p.Send(World.ClientTimeSync, new byte[13]);
                do await p.Next(); while (p.LastType != World.TimeSync);
                return game.PlaceForTest(pid)!;
            }
            await Say(304, new LuaTable().Set("prop_base_name", "Reise").Set("prop_base_vocation", Bard).Set("prop_base_skeleton", 1));
            pid = (long)((LuaTable)(await Get(628))[1]!)["pid"]!;
            await Say(10, pid);
            await Travelled();
            await Say(115, 0, $"!quest {id}");
            var giver = await Travelled();
            var npc = Quests.On(quest.Map).First(n => n.Tid == quest.AcceptNpc);
            Expect(giver.Map == quest.Map && Math.Abs(giver.X - npc.X) + Math.Abs(giver.Y - npc.Y) < 500, "Geschichte: !quest bringt vor den, der den Auftrag gibt");
            await Say(11, npc.Uid);
            Expect((await Get(356))[1] is "quest_accept", "Geschichte: er bietet ihn an");
            await Say(307, id);
            var box = await Box();
            Expect(box["tag"] is "scene" && box["func"] is true && box["pinfo"] is LuaTable { Array: [long asked, long map] } && asked == pid && map == hidden, "Geschichte: nach dem Annehmen fragt das Fenster des Spiels, ob es auf die Karte ohne Weg gehen soll");
            await Say(24, box["msg_id"], 1);
            Expect(Equals((await Get(Trades.BoxGone))[1], box["msg_id"]) && game.PlaceForTest(pid)!.Map == quest.Map, "Geschichte: wer ablehnt, bleibt");
            await Say(11, npc.Uid);
            var again = await Box();
            Expect(!Equals(again["msg_id"], box["msg_id"]), "Geschichte: wer noch einmal mit ihm spricht, wird wieder gefragt");
            await Say(115, 0, "!story");
            var third = await Box();
            await Say(24, again["msg_id"], 0); // that window is gone already
            await Say(24, third["msg_id"], 0);
            var arrived = await Travelled();
            Expect(arrived.Map == hidden && Math.Abs(arrived.X - quest.Goals[0].Place![0]) + Math.Abs(arrived.Y - quest.Goals[0].Place![1]) < 300, "Geschichte: wer zustimmt, kommt dort an, wo es weitergeht");
            await Say(97, new LuaTable().Set("x", arrived.X).Set("y", arrived.Y).Set("z", arrived.Z));
            Expect((await Get(100))[1] is LuaTable reached && Equals(reached["ID"], (long)id), "Geschichte: der Schritt ist getan");
            await Say(115, 0, "!leave");
            var home2 = await Travelled();
            Expect(home2.Map == quest.Map && Math.Abs(home2.X - giver.X) < 5, "Geschichte: !leave führt zurück an den Platz davor");

            // The maps of the games: the snowball fight and the fight of the ducks have travel points, but nobody should end up there by accident or be stuck
            const int Snow = 2018, Ducks = 2547;
            string places = System.Text.Json.JsonSerializer.Serialize(Game.Lists());
            Expect(Travel.IsPlayground(Snow) && Travel.IsPlayground(Ducks) && Travel.Stations.Values.Any(s => s is { Map: Snow, Shown: true }) && !places.Contains($"\"map\":{Snow},") && !places.Contains($"\"map\":{Ducks},")
                && places.Contains("\"map\":14,"), "Spielkarten: die Reiseliste führt nicht dorthin");
            await Say(115, 0, $"!map {Ducks}");
            Expect((await Travelled()).Map == Ducks, "Spielkarten: ansehen geht weiterhin");
            await Say(115, 0, $"!map {Snow}");
            Expect((await Travelled()).Map == Snow, "Spielkarten: von einer zur anderen");
            await Say(163);
            var out1 = await Travelled();
            Expect(out1.Map == quest.Map && Math.Abs(out1.X - giver.X) < 5, "Spielkarten: der Knopf zum Verlassen führt zurück, wo man davor war");

            // Somebody who stands there in peace for everybody else, and whom one quest wants to fight
            Expect(Quests.Rivals.GetValueOrDefault(14, []).Length == 9 && Quests.Rivals.All(m => m.Value.All(r => Quests.On(m.Key).Any(n => n.Text("prop_base_name") == r.Text("prop_base_name")))), "Gegner auf Zeit: die neun Meister auf Wolkenstieg");
            var (trial, duel) = Quests.All.First(q => Biographies.Of(q.Key) == 0 && q.Value is { AcceptNpc: 0, Pre.Length: > 0, Goals: [{ Kind: "TargetMonster", Tids: [var foe] } g] } && (q.Value.Vocations & 1 << Bard) != 0 && g.Map == q.Value.Map && !Secluded.Is(g.Map) && Travel.Stations.Values.Any(t => t.Map == g.Map)
                && Quests.Rivals.GetValueOrDefault(g.Map, []).Any(n => n.Tid == foe));
            var rival = Quests.Rivals[duel.Map].First(n => n.Tid == duel.Goals[0].Tids[0]);
            var fight = game.FightForTest;
            bool Stands() => fight.On(duel.Map).Any(e => e.Npc.Uid == rival.Uid);
            async Task<bool> Walks(Func<bool> until)
            {
                var at = game.PlaceForTest(pid)!;
                for (int i = 0; i < 100 && !until(); i++) { await Say(97, new LuaTable().Set("x", at.X + i % 2).Set("y", at.Y).Set("z", at.Z)); await Task.Delay(100, all); }
                return until();
            }
            await Say(115, 0, $"!map {duel.Map}");
            await Travelled();
            await Walks(() => false);
            Expect(!Stands(), $"Gegner auf Zeit: ohne den Auftrag ist {rival.Tid} auf Karte {duel.Map} nicht da");
            await Say(115, 0, $"!quest {trial}");
            await Travelled();
            bool there2 = await Walks(Stands);
            var foeNow = fight.On(duel.Map).FirstOrDefault(e => e.Npc.Uid == rival.Uid);
            Expect(there2 && foeNow is not null && Math.Abs(foeNow.Npc.X - duel.Goals[0].Place![0]) < 1, "Gegner auf Zeit: mit dem Auftrag steht er dort, wohin dieser führt");
            Expect(!fight.Comes(rival, duel.Map, out var same) && same == foeNow, "Gegner auf Zeit: es kommt kein zweiter");
            fight.Slay(rival.Uid, pid);
            for (int i = 0; i < 3; i++) { await Say(97, new LuaTable().Set("x", (double)rival.X).Set("y", (double)rival.Y).Set("z", (double)rival.Z)); await Task.Delay(50, all); }
            Expect((await Get(100))[1] is LuaTable won && Equals(won["ID"], (long)trial), "Gegner auf Zeit: besiegt, der Schritt ist getan");
            Expect(await Walks(() => !fight.Has(rival.Uid)) && !await Walks(Stands), "Gegner auf Zeit: danach kommt er nicht wieder");
            // Somebody else needs him no more than this one, so he leaves
            Expect(fight.Comes(rival, duel.Map, out _) && Stands() && await Walks(() => !Stands()), "Gegner auf Zeit: braucht ihn niemand, geht er");

            // A travel point on the same map: he walks there by himself
            var from2 = game.PlaceForTest(pid)!;
            var (goalId, goal) = Travel.Stations.First(s => s.Value.Shown && s.Value.Map == duel.Map && Math.Abs(s.Value.X - from2.X) + Math.Abs(s.Value.Y - from2.Y) > 4000);
            async Task<byte[]> Frame(int type) { while (true) if (await p.Next() is var f && p.LastType == type && f.Length > 8 && System.Buffers.Binary.BinaryPrimitives.ReadInt64LittleEndian(f) == pid) return f; }
            Task Step(double part) => Say(97, new LuaTable().Set("x", from2.X + (goal.X - from2.X) * part).Set("y", from2.Y + (goal.Y - from2.Y) * part).Set("z", goal.Z));
            await Say(262, goalId);
            var led = await Frame(World.MoveToPosition);
            Expect(led[69] == 1 && System.Buffers.Binary.BinaryPrimitives.ReadInt64LittleEndian(led.AsSpan(31)) == (long)goal.X && fight.Carries(pid, Mounts.Navigation), "Reisepunkt: auf derselben Karte sucht der Client den Weg und geht ihn");
            for (int i = 1; i <= 12; i++) { await Step(i / 12.0); await Task.Delay(60, all); }
            for (int i = 0; i < 100 && fight.Carries(pid, Mounts.Navigation); i++) await Task.Delay(30, all);
            Expect(!fight.Carries(pid, Mounts.Navigation) && game.PlaceForTest(pid) is { } there3 && there3.Map == duel.Map && Math.Abs(there3.X - goal.X) < 1, "Reisepunkt: angekommen, ohne die Karte neu zu laden");
            await Step(0);
            await Say(262, goalId);
            await Frame(World.MoveToPosition);
            Expect(fight.EndByHand(pid, fight.UidOf(pid, Mounts.Navigation)) && await Frame(World.MoveStop) is not null, "Reisepunkt: eine Lauftaste beendet es, und er bleibt stehen");
            await Say(262, goalId);
            Expect(await Travelled() is var set && set.Map == duel.Map && Math.Abs(set.X - goal.X) < 1 && !fight.Carries(pid, Mounts.Navigation), "Reisepunkt: findet der Client keinen Weg, wird er dort abgesetzt");
        }
        finally { stop.Cancel(); }
    }
}
