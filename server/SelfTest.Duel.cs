using System.Buffers.Binary;

namespace CloudriseReborn;

static partial class SelfTest
{
    /// <summary>With the programs of the client: who is an enemy for whom, and how much of a skill is left. Player 1 duels with 2, player 3 only stands there.</summary>
    static async Task DuelRules()
    {
        const int Strikes = 900401, Heals = 900402, Bursts = 900403;
        var places = new Dictionary<long, Place> { [1] = new(5, 0, 0, 0, 0), [2] = new(5, 200, 0, 0, 180), [3] = new(5, 100, 50, 0, 0) };
        var sent = new List<object?[]>();
        var fight = new Fight((_, _, _, _) => { }, (_, _, m) => { lock (sent) sent.Add(m); }, (_, _) => { }, places.GetValueOrDefault, (_, _, _) => { }, _ => Stats.Bare, _ => null,
            (_, _, _) => { }, (_, _, _) => { }, _ => [1, 2, 3]);
        static Lua.Table Row(params (string Name, object? Value)[] all) { var t = new Lua.Table(); foreach (var (name, value) in all) t[name] = value; return t; }
        static Lua.Table Skill(long effect) => Row(("cast_time", 0L), ("launch_time", 10L), ("cast_distance", 500L), ("ie_id", Lua.Table.Of(effect)), ("ie_time", Lua.Table.Of(1L)));
        fight.UsePrograms(true, new Library(_ => null, (kind, id) => (kind, id) switch
        {
            ("skill", Strikes) => Skill(1), ("skill", Heals) => Skill(2), ("skill", Bursts) => Skill(3),
            ("effect", 1) => Row(("effect_type", 4L), ("IFF", 1L), ("target_relation", 1L), ("range_type", 1L), ("ratio1", 9.0), ("pvpratio1", 2.0), ("resource", 1L)),
            ("effect", 2) => Row(("effect_type", 5L), ("IFF", 2L), ("target_relation", 2L), ("range_type", 1L), ("property1", 95L), ("ratio1", 1.0), ("resource", 1L)),
            ("effect", 3) => Row(("effect_type", 4L), ("IFF", 1L), ("target_relation", 1L), ("range_type", 2L), ("range_param1", 1000L), ("max_effected", 10L), ("ratio1", 1.0), ("resource", 1L)),
            _ => null,
        }));
        // Everything a skill has done: who, to whom, how much
        async Task<(long, long, double)[]> Use(long by, int skill, long target, bool lands = false)
        {
            lock (sent) sent.Clear();
            fight.Cast(by, places[by], new World.Cast(skill, target, new byte[45]));
            if (lands) await Comes(() => { lock (sent) return sent.Any(m => m[0] is World.CombatResult); }, 5000);
            await Task.Delay(150);
            lock (sent) return [.. sent.Where(m => m[0] is World.CombatResult).Select(m => ((long)m[1]!, (long)m[2]!, Math.Abs((double)m[7]!)))];
        }
        using var stop = new CancellationTokenSource();
        var run = fight.Run(stop.Token);
        Expect(await Use(1, Strikes, 2) is [] && await Use(1, Bursts, 0) is [], "Duell: ohne Duell trifft kein Spieler einen anderen");
        Expect(fight.MayDuel(1, 2) && !fight.MayDuel(1, 1) && !fight.MayDuel(1, 4) && fight.Prepare((1, "a"), (2, "b")) && !fight.MayDuel(1, 3) && fight.FlagsOn(5) is [{ X: 100 }] && fight.FlagsOn(6) is [], "Duell: die Fahne steht in der Mitte");
        Expect(await Use(1, Strikes, 2) is [], "Duell: vor dem Beginn trifft niemand");
        for (int i = 0; i < 100 && !fight.IsFighting(1); i++) await Task.Delay(50);
        double full = Stats.Bare.Attack * Stats.Bare.Power * 0.15 * 2 * (1 - Stats.Bare.Reduction), most = Math.Round(Stats.Bare.Health * 0.12);
        var hit = await Use(1, Strikes, 2, true);
        Expect(hit is [(1, 2, var hard)] && hard >= Math.Min(most, Math.Floor(full * 0.9)) && hard <= most, $"Duell: im Duell trifft er, mit einem Teil der Stärke: {string.Join(", ", hit)} von {full:0}, höchstens {most}");
        Expect((await Use(1, Bursts, 0, true)) is [(1, 2, > 0)], "Duell: eine Fläche trifft nur den Gegner, nicht den Zuschauer");
        Expect(await Use(3, Strikes, 2) is [] && await Use(3, Heals, 2) is [] && await Use(1, Strikes, 3) is [], "Duell: ein Dritter hat damit nichts zu tun");
        Expect(await Use(2, Strikes, 1, true) is [(2, 1, > 0)] && await Use(1, Heals, 2, true) is [(1, 1, > 0)], "Duell: eine Heilung geht nie an den Gegner, sondern an einen selbst");
        places[2] = places[2] with { X = 9000 };
        for (int i = 0; i < 160 && fight.FlagsOn(5).Length > 0; i++) await Task.Delay(50);
        Expect(fight.FlagsOn(5).Length == 0 && await Use(1, Strikes, 2) is [], "Duell: wer zu lange weg ist, hat verloren");
        stop.Cancel();
        await run;
    }

    /// <summary>Two players duel: the question, the flag, the countdown, the hits, and how it ends. The other one is weaker and loses.</summary>
    static async Task Duelled(Peer a, long pidA, Peer b, long pidB, Func<Peer, object?[], Task<(List<object?[]> Said, List<byte[]> Frames)>> send, Action leave)
    {
        const string A = "Sternig", B = "Zuschauer";
        Task<(List<object?[]> Said, List<byte[]> Frames)> News(Peer p) => send(p, [115, 0, ""]); // an empty line in the chat does nothing
        static object?[]? The(List<object?[]> said, int id) => said.Find(m => Equals(m[0], (long)id));
        static bool Has(List<byte[]> frames, byte[] wanted) => frames.Any(f => f.AsSpan().SequenceEqual(wanted));
        // Collects what a player gets until something has come, at most five seconds
        async Task<(List<object?[]> Said, List<byte[]> Frames)> Wait(Peer p, Func<List<object?[]>, bool> done, int most = 5000)
        {
            var (said, frames) = await News(p);
            for (int i = 0; i < most / 50 && !done(said); i++)
            {
                await Task.Delay(50);
                var (more, others) = await News(p);
                said.AddRange(more);
                frames.AddRange(others);
            }
            return (said, frames);
        }
        async Task Hit(Peer by, int skill, long target)
        {
            var body = new byte[233];
            BinaryPrimitives.WriteInt32LittleEndian(body.AsSpan(165), skill);
            BinaryPrimitives.WriteInt64LittleEndian(body.AsSpan(169), target);
            await by.Send(World.ClientCast, body);
        }
        // From the back of a mount or in another body the client asks for a skill (112) and waits for the frame everybody gets
        static byte[][] Casts(List<byte[]> frames, long who, int skill) => [.. frames.Where(f => f.Length > 60 && BinaryPrimitives.ReadInt64LittleEndian(f) == who && BinaryPrimitives.ReadInt32LittleEndian(f.AsSpan(31)) == skill)];
        // The first one that hits soon and can be used again at once
        int hit = Combat.Learned(1, false).Hash.Select(s => Convert.ToInt32(s.Key, System.Globalization.CultureInfo.InvariantCulture)).Where(s => Combat.CooldownOf(s) == 0 && Combat.ChargeOf(s) is null
            && Combat.CostsOf(s).Length == 0 && Combat.HitsOf(s) is { Range: > 200, Hits: { Length: > 0 } hits } && hits.All(h => h.Time < 600 && h.Unless == 0)).DefaultIfEmpty().Min();
        Expect(hit != 0, "Duell: die Klasse hat eine einfache Fähigkeit");

        Fight.Countdown = 500; // nobody else duels in the self-test
        var rules = DuelRules();
        await News(a);
        await News(b);
        foreach (var bad in new object?[][] { [185], [185, "x"], [185, pidA], [185, 999_999], [478, pidB], [225, pidB], [478], [225, new LuaTable()] })
            Expect((await send(a, bad)).Said.Count == 0, "Duell: ungültige Anfragen bewirken nichts");
        Expect((await News(b)).Said.Count == 0, "Duell: davon hört niemand etwas");

        await send(a, [185, pidB]);
        await send(a, [185, pidB]);
        var asked = (await News(b)).Said.Where(m => Equals(m[0], 763L)).ToArray();
        Expect(asked is [[_, long by, A, long until]] && by == pidA && until > DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(), "Duell: der andere wird gefragt, nur einmal (763)");
        Expect(The((await send(b, [225, pidA])).Said, 491) is null && The((await News(a)).Said, 491) is [_, long who, B] && who == pidB, "Duell: er lehnt ab, und wer gefragt hat, erfährt es (491)");
        Expect((await send(b, [478, pidA])).Said.Count == 0, "Duell: danach ist es zu spät");

        await send(a, [185, pidB]);
        var agreed = (await send(b, [478, pidA])).Frames;
        var (saidA, framesA) = await Wait(a, s => The(s, 316) is not null);
        var (saidB, framesB) = await Wait(b, s => The(s, 316) is not null);
        Expect(The(saidA, 316) is [_, long b1, B, long, long flag, _, long a1, A] && The(saidB, 316) is [_, long a2, A, long, long same, _, long b2, B] && (a1, a2, b1, b2) == (pidA, pidA, pidB, pidB) && same == flag && Combat.IsCreated(flag),
            "Duell: beide hören, gegen wen es geht, und wo die Fahne steht (316)");
        long pole = (long)The(saidA, 316)![4]!;
        bool Stands(IEnumerable<byte[]> frames) => frames.Any(f => f.AsSpan().IndexOf(BitConverter.GetBytes(pole)) is >= 0 and < 20);
        Expect(Stands(framesA) && Stands(agreed.Concat(framesB)), "Duell: die Fahne ist da");
        await Hit(a, hit, pidB);
        (saidB, framesB) = await Wait(b, s => The(s, 483) is not null);
        Expect(The(saidB, 483) is [_, long o1, long f1] && (o1, f1) == (pidA, pole) && The((await Wait(a, s => The(s, 483) is not null)).Said, 483) is [_, long o2, long f2] && (o2, f2) == (pidB, pole), "Duell: es geht los, der Gegner steht vorn (483)");
        Expect(Has(framesB, World.Duels(pidA, pidB)) && Has(framesB, World.Duels(pidB, pidA)), "Duell: beide sind für den anderen ein Gegner (Eigenschaft 188)");
        var place = new Float4(1, 2, 3, 90);
        var own = (await send(a, [112, hit, pidB, null, place, new LuaTable().Set("__dir", 0L), 5])).Frames;
        var theirs = (await News(b)).Frames;
        Expect(Casts(own, pidA, hit) is [var one] && Casts(theirs, pidA, hit) is [var same2] && one.AsSpan().SequenceEqual(same2), "Fähigkeit auf Bitte des Clients: er bekommt denselben Rahmen wie die anderen (112)");
        Expect(Casts((await send(a, [112, hit, pidB, null, "x", null, 5])).Frames, pidA, hit).Length + Casts((await send(a, [112, "x", pidB, null, place, null, 5])).Frames, pidA, hit).Length
            + Casts((await send(a, [112, hit, pidB, null, new Float4(double.NaN, 0, 0, 0), null, 5])).Frames, pidA, hit).Length + Casts((await send(a, [112])).Frames, pidA, hit).Length + Casts((await send(a, [14])).Frames, pidA, hit).Length == 0, "Fähigkeit auf Bitte des Clients: ungültige Bitten bewirken nichts");
        Expect(saidB.All(m => m[0] is not (long)World.CombatResult), "Duell: vorher trifft niemand");

        // Every hit counts, but none takes too much. The weaker one falls behind.
        int blows = 0;
        (saidB, framesB) = ([], []);
        while (The(saidB, 347) is null && ++blows <= 80)
        {
            await Hit(a, hit, pidB);
            var (more, others) = await Wait(b, s => The(s, World.CombatResult) is not null || The(s, 347) is not null, 700);
            saidB.AddRange(more);
            framesB.AddRange(others);
        }
        double[] damage = [.. saidB.Where(m => Equals(m[0], (long)World.CombatResult) && Equals(m[1], pidA) && Equals(m[2], pidB)).Select(m => -Convert.ToDouble(m[7], System.Globalization.CultureInfo.InvariantCulture))];
        Expect(damage.Length >= 8 && damage.All(d => d > 0) && damage.Max() <= Math.Round(damage.Sum() * 0.125), $"Duell: {damage.Length} Treffer, und keiner nimmt zu viel");
        Expect(The(saidB, 347) is [_, long o3, 0L] && o3 == pidA && The((await Wait(a, s => The(s, 347) is not null)).Said, 347) is [_, long o4, 1L] && o4 == pidB, "Duell: einer hat gewonnen, der andere verloren (347)");
        Expect(framesB.All(f => !f.AsSpan().SequenceEqual(World.Health(pidB, 0, true)) && !f.AsSpan().SequenceEqual(World.Health(pidB, 0, false))) && Has(framesB, World.Duels(pidA, 0)) && Has(framesB, World.Duels(pidB, 0)),
            "Duell: niemand fällt dabei, danach sind beide wieder friedlich");
        await Hit(a, hit, pidB);
        await Task.Delay(700);
        Expect((await News(b)).Said.All(m => m[0] is not (long)World.CombatResult), "Duell: danach trifft niemand mehr");
        Expect(The((await send(a, [185, pidB])).Said, 491) is not null && The((await News(b)).Said, 763) is null, "Duell: nicht, solange einer noch im Kampf ist");

        // Whoever leaves the game has lost
        List<object?[]> answer = [];
        for (int i = 0; i < 24 && The(answer, 763) is null; i++)
        {
            await Task.Delay(500);
            await send(a, [185, pidB]);
            answer = (await News(b)).Said;
        }
        await send(b, [478, pidA]);
        await Wait(a, s => The(s, 483) is not null);
        await rules;
        leave();
        Expect(The((await Wait(a, s => The(s, 347) is not null)).Said, 347) is [_, long o5, 1L] && o5 == pidB, "Duell: wer geht, hat verloren");
    }
}
