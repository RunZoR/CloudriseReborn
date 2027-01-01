using System.Net;

namespace CloudriseReborn;

/// <summary>What is only there for a quest comes with its step and goes after it, see Quests.Things.cs. On the first map, where almost everything was lying about before its time.</summary>
static partial class SelfTest
{
    static async Task QuestProps(Game game, IPEndPoint at, Accounts accounts, CancellationToken stop)
    {
        const int Giver = 5597, First = 2934, Second = 2935;
        const long Uid = 100_000;
        int thing = Quests.All[First].Goals[0].Tids[0], next = Quests.All[Second].Goals[0].Tids[0];
        var (peer, client, _) = await Enter(at, accounts.Issue(accounts.Find("Seeker")!, IPAddress.Loopback), "Seeker", stop);
        using var _1 = client;
        var walker = new Walker(game, peer, stop);
        var c = await walker.Arrive("Seeker", 1);
        var s = c.Quests!;
        int[] Idle() => [.. Quests.PropsFor(s, 5).Where(p => !p.Needed).Select(p => p.Npc.Tid)];
        bool Agrees() => Quests.PropsFor(s, 5).All(p => peer.Around.Contains(p.Npc.Uid) == p.Needed && c.Sees(p.Npc.Uid) == p.Needed);
        Expect(c.Place.Map == 5 && Idle().Contains(thing) && Idle().Contains(next) && Agrees(), $"Questdinge: am Anfang liegt nichts davon herum ({Idle().Length} auf der ersten Karte)");
        // Somebody one talks to or who leads to another map is no such thing
        Expect(!Quests.PropsFor(s, 5).Any(p => p.Npc.Tid == Giver) && Story.Gates.Keys.All(g => !Quests.PropsFor(s, g.Map).Any(p => p.Npc.Tid == g.Tid)), "Questdinge: wer redet oder den Weg öffnet, ist immer da");

        s.Done.UnionWith([2932, 2933]);
        s.Active.Clear();
        var giver = Quests.On(5).Single(n => n.Tid == Giver);
        await game.GoForTest(c, new(5, giver.X + 100, giver.Y, giver.Z, 0), stop);
        Expect(await walker.Until(() => c.InWorld && c.Sees(giver.Uid)) && Agrees() && !c.Sees(Uid + thing), "Questdinge: auch nach einer Reise nicht");
        await walker.Say(307, First, giver.Uid);
        Expect(await walker.Until(() => c.Sees(Uid + thing)) && Agrees() && !c.Sees(Uid + next), "Questdinge: mit der Quest erscheint ihr Ding, das der nächsten noch nicht");
        await walker.Say(397, First);
        Expect(await walker.Until(() => !c.Sees(Uid + thing)) && !s.Active.ContainsKey(First) && Agrees(), "Questdinge: wer aufgibt, sieht es nicht mehr");
        await walker.Say(307, First, giver.Uid);
        await walker.Until(() => c.Sees(Uid + thing));
        var place = Quests.On(5).Single(n => n.Tid == thing);
        await game.GoForTest(c, new(5, place.X + 100, place.Y, place.Z, 0), stop);
        Expect(await walker.Until(() => c.InWorld && c.Sees(Uid + thing)) && Agrees(), "Questdinge: wer mit der Quest ankommt, sieht es sofort");
        await walker.Say(11, Uid + thing);
        Expect(await walker.Until(() => s.Done.Contains(First) && !c.Sees(Uid + thing)) && s.Active.ContainsKey(Second) && c.Sees(Uid + next) && Agrees(), "Questdinge: benutzt verschwindet es, und das nächste kommt");
    }
}
