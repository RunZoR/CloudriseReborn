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

        // While a boss fights he takes a rescue of the group for himself, once
        fight.EndForTest(reaper, Combat.Borrowed);
        boss.Attackers.Add(fox);
        await Task.Delay(700, stop);
        for (int i = 0; i < 2; i++)
        {
            fight.Rise(reaper);
            offers.Clear();
            fight.StrikeForTest(reaper, enemy.Npc.Uid, deadly);
            fight.EndForTest(reaper, Combat.Spirit);
            Expect(fight.DeathOf(reaper) is not null && offers.Contains((reaper, reaper)) == (i == 0), i == 0 ? "Geist: im Kampf gegen einen Boss hilft er sich selbst auf" : "Geist: aber nur, solange die Gruppe noch ein Herz hat");
        }
        boss.Calm();

        // In the way that does damage nothing holds him
        Be(reaper, 5, 0);
        fight.Rise(reaper);
        fight.StrikeForTest(reaper, enemy.Npc.Uid, deadly);
        Expect(fight.DeathOf(reaper) is not null, "Geist: wer Schaden macht, fällt sofort");
        halt.Cancel();
        await running;
    }
}
