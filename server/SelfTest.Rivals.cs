namespace CloudriseReborn;

/// <summary>Between two players many skills and passives have other numbers than against monsters. With the programs of the client.</summary>
static partial class SelfTest
{
    static async Task OtherNumbersBetweenPlayers(CancellationToken stop)
    {
        const int Stronger = 1030037, Effect = 630862; // a passive of the Spellsword that only makes this effect stronger against monsters
        if (Library.Open() is not { } library || library.Row("passive", Stronger) is null || library.Row("effect", Effect) is null) return;
        Fight.Countdown = 500; // as in the other test of duels
        const long one = 51, two = 52;
        var places = new Dictionary<long, Place> { [one] = new(3, 9900, 9900, 0, 0), [two] = new(3, 10_000, 9900, 0, 0) };
        var fight = new Fight((_, _, _, _) => { }, (_, _, _) => { }, (_, _) => { }, id => places.TryGetValue(id, out var at) ? at : null, (_, _, _) => { }, _ => new Stats(2, Levels.Last, []), _ => null,
            (_, _, _) => { }, (_, _, _) => { }, _ => [one, two]) { OtherRules = new() { Attack = false, Stroll = false } };
        fight.UsePrograms(true, library);
        foreach (long who in places.Keys)
        {
            fight.Know(who, new("x", 2, 1, Levels.Last, 0, new Dictionary<long, int>(), new LuaTable(), new Dictionary<(int, bool), int>()));
            fight.Learn(who, new Perks([Stronger]));
        }
        using var halt = CancellationTokenSource.CreateLinkedTokenSource(stop);
        var running = fight.Run(halt.Token);
        async Task<bool> Until(Func<bool> done, int ms = 4000) { for (int i = 0; i < ms / 20 && !done(); i++) await Task.Delay(20, stop); return done(); }
        double plain = Lua.Real(Lua.Number(library.Row("effect", Effect)!["ratio1"])!);
        double Now() => fight.NumberForTest(one, "effect", Effect, "ratio1");
        Expect(Now() > plain * 1.01, $"Unter Spielern: gegen Monster macht der Passive stärker ({plain:0.00}→{Now():0.00})");
        Expect(fight.Prepare((one, "One"), (two, "Two")) && await Until(() => fight.IsFoe(one, two)) && await Until(() => Math.Abs(Now() - plain) < 0.001), $"Unter Spielern: im Duell zählt er nicht ({Now():0.00})");
        places.Remove(two);
        Expect(await Until(() => !fight.IsFoe(one, two)) && await Until(() => Now() > plain * 1.01), "Unter Spielern: danach wieder");
        halt.Cancel();
        await running;
    }
}
