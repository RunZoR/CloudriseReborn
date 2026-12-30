using System.Collections.Concurrent;

namespace CloudriseReborn;

static partial class SelfTest
{
    /// <summary>
    /// A healer of class 5 goes on as a spirit after a deadly blow, and a Fox Mage lends a life for half a minute. The programs of the client decide it, so this only runs where they are installed.
    /// </summary>
    static async Task SpiritsAndLentLives(CancellationToken stop)
    {
        if (Library.Open() is not { } library || library.Row("buff", Combat.Spirit) is null || library.Row("buff", Combat.Borrowed) is null || Combat.RescueOf(Combat.LendsLife) is null) return;
        const long reaper = 81, fox = 82;
        var at = new Place(1001, 0, 0, 0, 0) { Copy = new Instance(78, 1001, 1, "test", new Place(1001, 0, 0, 0, 0)) };
        var purses = new Dictionary<long, Resources> { [reaper] = new(5, true), [fox] = new(7, true) };
        var fallen = new ConcurrentQueue<long>();
        var offers = new ConcurrentQueue<(long Whom, long By)>();
        var fight = new Fight((_, _, _, _) => { }, (_, _, _) => { }, (_, _) => { }, id => id is reaper or fox ? at : null, (pid, _, _) => fallen.Enqueue(pid), _ => Stats.Bare, purses.GetValueOrDefault,
            (_, _, _) => { }, (_, _, _) => { }, _ => [reaper, fox]) { OtherRules = new() { Attack = false }, TeamOf = _ => [reaper, fox] };
        fight.Raised += (whom, by, _) => offers.Enqueue((whom, by));
        fight.UsePrograms(true, library);
        void Be(long pid, int vocation, int way)
        {
            fight.Know(pid, new("x", vocation, way, Levels.Last, 0, new Dictionary<long, int>(), new LuaTable(), new Dictionary<(int, bool), int>()));
            fight.Learn(pid, new Perks(Combat.PassivesOf(vocation, new LuaTable().Set((long)Combat.Mastery, (long)way))));
        }
        Be(reaper, 5, 1);
        Be(fox, 7, 1);
        var enemy = fight.Add(new Quests.Npc(615, 900_081, 100, 0, 0, 0, [], Levels.Last), 1001, at.Scene);
        var boss = fight.Add(new Quests.Npc(9009, 900_082, 1000, 0, 0, 0, [], Levels.Last) { Boss = true }, 1001, at.Scene);
        using var halt = CancellationTokenSource.CreateLinkedTokenSource(stop);
        var running = fight.Run(halt.Token);
        async Task<bool> Until(Func<bool> done, int ms = 6000) { for (int i = 0; i < ms / 20 && !done(); i++) await Task.Delay(20, stop); return done(); }
        double deadly = Stats.Bare.Health * 1.5;

        fight.StrikeForTest(reaper, enemy.Npc.Uid, deadly);
        Expect(fight.DeathOf(reaper) is null && fight.LifeOf(reaper) == 1 && fight.Carries(reaper, Combat.Spirit), "Geist: nach einem tödlichen Schlag macht der Heiler als Geist weiter");
        fight.StrikeForTest(reaper, enemy.Npc.Uid, deadly);
        Expect(fight.LifeOf(reaper) == 1, "Geist: nichts verletzt ihn");
        fight.EndForTest(reaper, Combat.Spirit);
        Expect(fight.DeathOf(reaper) is not null && await Until(() => fallen.Contains(reaper)), "Geist: danach fällt er");

        // A lent life. The bar of the skill takes longer than its table says.
        var cast = new World.Cast(Combat.LendsLife, reaper, new byte[68]);
        fight.Cast(fox, at, cast);
        await Task.Delay(1000, stop);
        Expect(offers.IsEmpty, "Geliehenes Leben: erst wenn der Balken voll ist");
        fight.BreakOff(fox, 1);
        await Task.Delay(3200, stop);
        Expect(offers.IsEmpty, "Geliehenes Leben: abgebrochen ist abgebrochen");
        fight.Cast(fox, at, cast);
        Expect(await Until(() => offers.Contains((reaper, fox))) && fight.Carries(reaper, Combat.Rescue), "Geliehenes Leben: das Angebot kommt");
        fight.Rise(reaper, 0.35);
        Expect(fight.Carries(reaper, Combat.Borrowed) && fight.Carries(reaper, Combat.Overdrawn), "Geliehenes Leben: es ist nur geliehen, und so bald gibt es kein zweites");
        fight.EndForTest(reaper, Combat.Borrowed);
        Expect(fight.DeathOf(reaper) is not null, "Geliehenes Leben: danach fällt er wieder, auch der Heiler, der sonst ein Geist würde");
        offers.Clear();
        fight.Cast(fox, at, cast);
        await Task.Delay(4200, stop);
        Expect(offers.IsEmpty, "Geliehenes Leben: zehn Minuten lang kein zweites");

        // For a spirit it waits until it would fall
        fight.Rise(reaper);
        fight.EndForTest(reaper, Combat.Overdrawn);
        fight.StrikeForTest(reaper, enemy.Npc.Uid, deadly);
        fight.Cast(fox, at, cast);
        Expect(fight.Carries(reaper, Combat.Spirit) && await Until(() => fight.Carries(reaper, Combat.LentForLater)), "Geliehenes Leben: ein Geist bekommt es für danach");
        fight.EndForTest(reaper, Combat.Spirit);
        Expect(fight.DeathOf(reaper) is null && fight.Carries(reaper, Combat.Borrowed) && !fight.Carries(reaper, Combat.LentForLater), "Geliehenes Leben: und lebt damit weiter");

        // While a boss fights he takes a rescue of the group for himself, once. Nobody strikes the boss, so he has to be reminded that there is a fight.
        fight.EndForTest(reaper, Combat.Borrowed);
        string State() => $" (gefallen: {fight.DeathOf(reaper) is not null}, Leben {fight.LifeOf(reaper):0.00}, Geist: {fight.Carries(reaper, Combat.Spirit)}, Herzen {fight.HeartsForTest(at.Scene)}, Angebote {offers.Count})";
        for (int i = 0; i < 500 && (i < 10 || fight.HeartsForTest(at.Scene) == 0); i++) { fight.Provoke(boss, fox); await Task.Delay(20, stop); }
        for (int i = 0; i < 2; i++)
        {
            fight.Provoke(boss, fox);
            fight.Rise(reaper);
            offers.Clear();
            fight.StrikeForTest(reaper, enemy.Npc.Uid, deadly);
            fight.EndForTest(reaper, Combat.Spirit);
            await Until(() => offers.Contains((reaper, reaper)), i == 0 ? 6000 : 300);
            Expect(fight.DeathOf(reaper) is not null && offers.Contains((reaper, reaper)) == (i == 0), (i == 0 ? "Geist: im Kampf gegen einen Boss hilft er sich selbst auf" : "Geist: aber nur, solange die Gruppe noch ein Herz hat") + State());
        }
        boss.Calm();

        // In the way that does damage nothing holds him
        Be(reaper, 5, 0);
        fight.Rise(reaper);
        fight.StrikeForTest(reaper, enemy.Npc.Uid, deadly);
        Expect(fight.DeathOf(reaper) is not null, "Geist: wer Schaden macht, fällt sofort" + State());
        halt.Cancel();
        await running;
    }

    /// <summary>What healers do for several at once, and the tiger with which a Summoner guards somebody from death. With the programs of the client as well.</summary>
    static async Task HealersForMany(CancellationToken stop)
    {
        const int Spring = 1043052, Tiger = 1001205, Guarded = 1050056, OwnFive = 1473, Pines = 1043062, Rain = 1041062, Past = 1063072;
        if (Library.Open() is not { } library || library.Row("skill", Spring) is null || library.Row("skill", Tiger) is null || library.Row("buff", Guarded) is null) return;
        const long bard = 91, hurt = 92, near = 93, other = 94, summoner = 95;
        long[] all = [bard, hurt, near, other, summoner];
        const int Raid = 1028; // in a dungeon the group has its green hearts all the time
        var at = new Place(Raid, 0, 0, 0, 0) { Copy = new Instance(79, Raid, 1, "test", new Place(Raid, 0, 0, 0, 0)) };
        var purses = all.ToDictionary(pid => pid, pid => new Resources(pid == summoner ? 4 : 3, true));
        var stats = new Stats(3, Levels.Last, []);
        var fight = new Fight((_, _, _, _) => { }, (_, _, _) => { }, (_, _) => { }, id => all.Contains(id) ? at : null, (_, _, _) => { }, _ => stats, purses.GetValueOrDefault,
            (_, _, _) => { }, (_, _, _) => { }, _ => all) { OtherRules = new() { Attack = false }, TeamOf = _ => all, SquadOf = pid => pid == other ? 2 : 1 };
        fight.UsePrograms(true, library);
        void Be(long pid, int vocation, params int[] more)
        {
            fight.Know(pid, new("x", vocation, 1, Levels.Last, 0, new Dictionary<long, int>(), new LuaTable(), new Dictionary<(int, bool), int>()));
            fight.Learn(pid, new Perks([.. Combat.PassivesOf(vocation, new LuaTable().Set((long)Combat.Mastery, 1L)), .. more]));
        }
        foreach (long pid in all) Be(pid, pid == summoner ? 4 : 3);
        var enemy = fight.Add(new Quests.Npc(615, 900_091, 100, 0, 0, 0, [], Levels.Last), Raid, at.Scene);
        var boss = fight.Add(new Quests.Npc(9009, 900_092, 1000, 0, 0, 0, [], Levels.Last) { Boss = true }, Raid, at.Scene);
        using var halt = CancellationTokenSource.CreateLinkedTokenSource(stop);
        var running = fight.Run(halt.Token);
        async Task<bool> Until(Func<bool> done, int ms = 5000) { for (int i = 0; i < ms / 20 && !done(); i++) await Task.Delay(20, stop); return done(); }
        World.Cast On(int skill, long whom) { var body = new byte[45]; System.Buffers.Binary.BinaryPrimitives.WriteInt32LittleEndian(body, skill); return new(skill, whom, body); }
        Dictionary<long, double> Wound(double part) { foreach (long pid in all) fight.StrikeForTest(pid, enemy.Npc.Uid, stats.Health * part); return all.ToDictionary(pid => pid, fight.LifeOf); }

        var was = Wound(0.15);
        fight.Cast(bard, at, On(Spring, hurt));
        Expect(await Until(() => new[] { hurt, near, other }.All(pid => fight.LifeOf(pid) > was[pid])), $"Heilung: die Bardin heilt ihr Ziel und die Verletzten um es herum ({string.Join(" ", all.Select(pid => $"{was[pid]:0.00}→{fight.LifeOf(pid):0.00}"))})");
        Be(bard, 3, OwnFive);
        await Task.Delay(1500, stop);
        was = Wound(0.04);
        fight.Cast(bard, at, On(Spring, hurt));
        Expect(await Until(() => new[] { hurt, near }.All(pid => fight.LifeOf(pid) > was[pid])) && fight.LifeOf(other) <= was[other],
            $"Heilung: mit einer Glyphe nur die eigenen fünf eines Raids ({string.Join(" ", all.Select(pid => $"{was[pid]:0.00}→{fight.LifeOf(pid):0.00}"))})");

        // The great heal of the Bard for everybody is one no program of the client starts. Then one for the five of whoever is chosen: the healer himself is not among them.
        Be(bard, 3);
        await Task.Delay(1500, stop);
        foreach (long pid in all) fight.LifeForTest(pid, 1); // a wound can be a heavy one, nobody should fall here
        was = Wound(0.04);
        fight.Cast(bard, at, On(Pines, bard));
        Expect(await Until(() => all.All(pid => fight.LifeOf(pid) > was[pid] && fight.Carries(pid, Rain))), $"Heilung: die große Heilung der Bardin erreicht alle und wirkt nach ({string.Join(" ", all.Select(pid => $"{was[pid]:0.00}→{fight.LifeOf(pid):0.00}"))})");
        Be(near, 5);
        foreach (long pid in all) { fight.Strip(pid, Rain); fight.LifeForTest(pid, 1); }
        was = Wound(0.04);
        fight.Cast(near, at, On(Past, other));
        Expect(await Until(() => fight.LifeOf(other) > was[other]) && all.Where(pid => pid != other).All(pid => fight.LifeOf(pid) <= was[pid]),
            $"Heilung: die für die fünf des Ziels erreicht nur diese ({string.Join(" ", all.Select(pid => $"{was[pid]:0.00}→{fight.LifeOf(pid):0.00}"))})");
        Be(near, 3);

        // A tiger watches over somebody. It only comes to help while the group still has a green heart.
        foreach (long pid in all) fight.LifeForTest(pid, 1);
        // Nobody strikes the boss, so he has to be reminded that there is a fight.
        async Task Fights(int ms) { for (int i = 0; i < ms / 20 || fight.HeartsForTest(at.Scene) == 0 && i < 500; i++) { fight.Provoke(boss, bard); await Task.Delay(20, stop); } }
        await Fights(700);
        fight.Cast(summoner, at, On(Tiger, hurt));
        Expect(await Until(() => fight.Carries(hurt, Guarded)), "Tiger: er bewacht einen Freund");
        await Fights(1300);
        Expect(fight.Carries(hurt, Guarded), "Tiger: und bleibt, solange die Gruppe ein Herz hat");
        await Fights(200);
        fight.StrikeForTest(hurt, enemy.Npc.Uid, stats.Health * 1.5);
        Expect(fight.DeathOf(hurt) is null && fight.LifeOf(hurt) is > 0.35 and < 0.8 && !fight.Carries(hurt, Guarded), $"Tiger: ein tödlicher Schlag lässt ihm die Hälfte, von da an erholt er sich ({fight.LifeOf(hurt):0.00})");
        fight.StrikeForTest(hurt, enemy.Npc.Uid, stats.Health * 1.5);
        halt.Cancel();
        await running;
    }
}
