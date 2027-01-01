namespace CloudriseReborn;

/// <summary>One actor carries another one, with the programs of the client: the Reaper in the body of his victim and an enemy on the spear of a Spearmaster.</summary>
static partial class SelfTest
{
    static async Task TakenAlong(CancellationToken stop)
    {
        const int Enter = 1063037, Leave = 1063038, Inside = 1060047, Impale = 1012010, InBody = 63, OnSpear = 10;
        if (Library.Open() is not { } library || library.Row("skill", Enter) is null || library.Row("skill", Leave) is null || library.Row("skill", Impale) is null) return;
        const long reaper = 71, spear = 72;
        var copy = new Instance(76, 1001, 1, "test", new Place(1001, 0, 0, 0, 0));
        var places = new System.Collections.Concurrent.ConcurrentDictionary<long, Place> { [reaper] = new(1001, 0, 0, 0, 0) { Copy = copy }, [spear] = new(1001, 0, 3000, 0, 0) { Copy = copy } };
        var said = new System.Collections.Concurrent.ConcurrentQueue<object?[]>();
        var stats = new Stats(5, Levels.Last, []);
        (int Type, byte[] Frame)[] shown = [];
        var fight = new Fight((_, _, _, _) => { }, (_, _, m) => said.Enqueue(m), (_, _) => { }, id => places.GetValueOrDefault(id), (_, _, _) => { }, _ => stats, _ => null,
            (_, _, _) => { }, (_, _, frames) => shown = frames, _ => [reaper, spear]) { OtherRules = new() { Attack = false, Stroll = false } };
        fight.UsePrograms(true, library);
        foreach (var (who, vocation, mastery) in new[] { (reaper, 5, 0), (spear, 0, 0) })
        {
            fight.Know(who, new("x", vocation, mastery, Levels.Last, 0, new Dictionary<long, int>(), new LuaTable(), new Dictionary<(int, bool), int>()));
            fight.Learn(who, new Perks([.. Combat.PassivesOf(vocation, new LuaTable().Set((long)Combat.Mastery, (long)mastery))]));
        }
        Enemy Put(int tid, long uid, float x, float y, bool boss = false) => fight.Add(new Quests.Npc(tid, uid, x, y, 0, 0, [], Levels.Last) { Boss = boss }, 1001, places[reaper].Scene);
        using var halt = CancellationTokenSource.CreateLinkedTokenSource(stop);
        var running = fight.Run(halt.Token);
        async Task<bool> Until(Func<bool> done, int ms = 10_000) { for (int i = 0; i < ms / 20 && !done(); i++) await Task.Delay(20, stop); return done(); }
        World.Cast On(int skill, long whom) { var body = new byte[45]; System.Buffers.Binary.BinaryPrimitives.WriteInt32LittleEndian(body, skill); return new(skill, whom, body); }
        bool Seated(long who, long on, int seat) => said.Any(m => m is [484L, long w, long o, long s, _, true, ..] && w == who && o == on && s == seat);
        bool SetDown(long who) => said.Any(m => m is [484L, long w, null, ..] && w == who);
        static void Move(Enemy e, float x) => e.Npc = e.Npc with { X = x };

        // A Reaper goes into the body of an enemy, and out again
        var victim = Put(615, 900_071, 300, 0);
        fight.Provoke(victim, reaper);
        fight.Cast(reaper, places[reaper], On(Enter, victim.Npc.Uid));
        Expect(await Until(() => fight.CarrierOf(reaper) == victim.Npc.Uid) && Seated(reaper, victim.Npc.Uid, InBody), "Mitgenommen: der Reaper fährt in den Körper seines Gegners");
        Move(victim, 900);
        Expect(fight.RidesTo(reaper) is { X: 900 }, "Mitgenommen: und ist überall da, wo dieser hingeht");
        places[reaper] = places[reaper] with { X = 900 }; // Game.RideAlong does this
        fight.Show(spear, reaper);
        Expect(shown.Any(f => f.Type == World.ScriptFrame && f.Frame.SequenceEqual(Pickle.Pack(said.Last(m => m is [484L, reaper, ..])))), "Mitgenommen: wer dazukommt, sieht es auch");
        double life = fight.LifeOf(reaper);
        fight.StrikeForTest(reaper, victim.Npc.Uid, stats.Health * 0.1);
        Expect(fight.LifeOf(reaper) == life, $"Mitgenommen: dort tut ihm nichts weh ({life:0.00}→{fight.LifeOf(reaper):0.00}, {string.Join(" ", fight.Wears(reaper).Select(b => b.Tid))})");
        double had = victim.Hp;
        fight.Cast(reaper, places[reaper], On(Leave, victim.Npc.Uid));
        Expect(await Until(() => fight.CarrierOf(reaper) == 0) && SetDown(reaper) && fight.IsCarried(reaper) && fight.RidesTo(reaper) is null, "Mitgenommen: noch einmal, und er steht wieder draußen");
        Expect(await Until(() => victim.Hp < had && !fight.Carries(reaper, Inside)), $"Mitgenommen: dabei erntet er ({had - victim.Hp:0})");

        // Whoever carries him dies
        await Task.Delay(1200, stop);
        var next = Put(615, 900_072, 300, 0);
        fight.Cast(reaper, places[reaper], On(Enter, next.Npc.Uid));
        Expect(await Until(() => fight.CarrierOf(reaper) == next.Npc.Uid), "Mitgenommen: er kann es wieder tun");
        fight.Slay(next.Npc.Uid, spear);
        Expect(await Until(() => fight.CarrierOf(reaper) == 0), "Mitgenommen: fällt der Gegner, ist der Reaper frei");

        // An enemy hangs on the spear and comes along
        said.Clear();
        var light = Put(615, 900_073, 300, 3000);
        fight.Cast(spear, places[spear], On(Impale, light.Npc.Uid));
        Expect(await Until(() => fight.CarrierOf(light.Npc.Uid) == spear) && Seated(light.Npc.Uid, spear, OnSpear), "Mitgenommen: der Gegner hängt am Speer");
        places[spear] = places[spear] with { X = 700 };
        Expect(await Until(() => fight.CarrierOf(light.Npc.Uid) == 0) && SetDown(light.Npc.Uid) && light.Npc.X is > 690 and < 830, $"Mitgenommen: und fällt dort herunter, wo der Speerkämpfer dann steht ({light.Npc.X:0})");
        await Task.Delay(1500, stop);
        said.Clear();
        var heavy = Put(9009, 900_074, 1000, 3000, true);
        fight.Cast(spear, places[spear], On(Impale, heavy.Npc.Uid));
        await Task.Delay(700, stop);
        Expect(fight.CarrierOf(heavy.Npc.Uid) == 0 && Math.Abs(heavy.Npc.X - 1000) < 1, "Mitgenommen: einen Boss hebt niemand hoch");
        halt.Cancel();
        await running;
    }

    /// <summary>Riding together: one asks, the other one agrees. With the programs of the client.</summary>
    static async Task RidingTogether(CancellationToken stop)
    {
        const int HopOn = 1083522, OnHead = 186, Rider = 1081033, Bearer = 1081034, SmallFox = 1081032, Wolf = 1025065, OnBack = 76, WolfsRider = 10130;
        if (Library.Open() is not { } library || library.Row("skill", HopOn) is null || library.Program("combat/yf_ride") is null) return;
        const long fox = 61, friend = 62, wolf = 63, summoner = 64;
        const int AskForLooks = 1083037, Rabbit = 10000086;
        long[] all = [fox, friend, wolf, summoner];
        var places = new System.Collections.Concurrent.ConcurrentDictionary<long, Place>(all.Select(pid => new KeyValuePair<long, Place>(pid, new(3, 100 * (pid - fox), 0, 0, 0))));
        var asked = new System.Collections.Concurrent.ConcurrentQueue<(long Whom, string Kind, LuaTable About)>();
        var said = new System.Collections.Concurrent.ConcurrentQueue<object?[]>();
        var fight = new Fight((_, _, _, _) => { }, (_, _, m) => said.Enqueue(m), (_, _) => { }, id => places.TryGetValue(id, out var at) ? at : null, (_, _, _) => { }, _ => new Stats(7, Levels.Last, []), _ => null,
            (_, _, _) => { }, (_, _, _) => { }, _ => all) { OtherRules = new() { Attack = false }, TeamOf = _ => all, Asks = (whom, kind, _, about) => asked.Enqueue((whom, kind, about)) };
        fight.UsePrograms(true, library);
        foreach (var (who, vocation) in new[] { (fox, 7), (friend, 3), (wolf, 1), (summoner, 4) })
            fight.Know(who, new(who == fox ? "Fox" : who == wolf ? "Wolf" : "Friend", vocation, 0, Levels.Last, 0, new Dictionary<long, int>(), new LuaTable(), new Dictionary<(int, bool), int>()));
        using var halt = CancellationTokenSource.CreateLinkedTokenSource(stop);
        var running = fight.Run(halt.Token);
        async Task<bool> Until(Func<bool> done, int ms = 10_000) { for (int i = 0; i < ms / 20 && !done(); i++) await Task.Delay(20, stop); return done(); }
        void Use(int skill, long whom) { var body = new byte[45]; System.Buffers.Binary.BinaryPrimitives.WriteInt32LittleEndian(body, skill); asked.Clear(); fight.Cast(fox, places[fox], new(skill, whom, body)); }
        void Hop() => Use(HopOn, friend);

        Hop();
        Expect(await Until(() => !asked.IsEmpty) && asked.TryPeek(out var one) && one is { Whom: friend, Kind: "yf_ride" } && one.About.Array is [fox, "Fox", ..], "Zusammen: die Füchsin fragt, ob sie auf den Kopf darf");
        Expect(!fight.Answer(wolf, "yf_ride", fox, true) && !fight.Answer(friend, "yf_ride", wolf, true) && !fight.Answer(friend, "zf_ride", fox, true), "Zusammen: antworten kann nur, wer gefragt wurde");
        Expect(fight.Answer(friend, "yf_ride", fox, false) && !fight.Answer(friend, "yf_ride", fox, true) && fight.CarrierOf(fox) == 0, "Zusammen: ein Nein ist ein Nein");
        await Task.Delay(500, stop);
        Hop();
        Expect(await Until(() => !asked.IsEmpty) && fight.Answer(friend, "yf_ride", fox, true) && !await Until(() => fight.CarrierOf(fox) != 0, 300), "Zusammen: ohne die Gestalt eines Fuchses geht es nicht");
        fight.GiveKnown(fox, SmallFox);
        Hop();
        Expect(await Until(() => !asked.IsEmpty) && fight.Answer(friend, "yf_ride", fox, true) && await Until(() => fight.CarrierOf(fox) == friend) && fight.Carries(fox, Rider) && fight.Carries(friend, Bearer)
            && said.Any(m => m is [484L, fox, friend, (long)OnHead, _, true, ..]), "Zusammen: nach einem Ja sitzt sie oben");
        Expect(fight.Adds(friend, "prop_num_erat_pd") is > 0.029 and < 0.031, "Zusammen: und macht ihn ein wenig stärker");
        places[friend] = places[friend] with { X = 4000 };
        Expect(fight.RidesTo(fox) is { X: 4000 }, "Zusammen: sie kommt mit, wohin er geht");
        fight.EndForTest(fox, Rider);
        Expect(await Until(() => fight.CarrierOf(fox) == 0 && !fight.Carries(friend, Bearer)), "Zusammen: springt sie ab, ist es für beide vorbei");
        places[friend] = places[friend] with { X = 100 };

        fight.EndForTest(fox, SmallFox);
        (long Who, int Looks) got = default;
        fight.Caught = (who, looks) => got = (who, looks);
        await Task.Delay(400, stop);
        Use(AskForLooks, summoner);
        Expect(await Until(() => !asked.IsEmpty) && asked.TryPeek(out var three) && three is { Whom: summoner, Kind: "yf_pet_smsumpet" } && fight.Answer(summoner, "yf_pet_smsumpet", fox, true) && got == (fox, Rabbit), "Zusammen: ein Summoner erlaubt der Füchsin das Aussehen seines Tieres");

        Expect(fight.OfferRide(wolf, friend) is not null, "Zusammen: nur ein Wolf bietet seinen Rücken an");
        fight.GiveKnown(wolf, Wolf);
        asked.Clear();
        Expect(fight.OfferRide(wolf, friend) is null && asked.TryPeek(out var two) && two is { Whom: friend, Kind: "zf_ride" }, "Zusammen: der Wolf fragt");
        Expect(fight.Answer(friend, "zf_ride", wolf, true) && await Until(() => fight.CarrierOf(friend) == wolf) && fight.Carries(friend, WolfsRider) && said.Any(m => m is [484L, friend, wolf, (long)OnBack, ..]), "Zusammen: und trägt den anderen auf dem Rücken");
        fight.EndForTest(wolf, Wolf);
        Expect(await Until(() => fight.CarrierOf(friend) == 0 && !fight.Carries(friend, WolfsRider)), "Zusammen: ist er kein Wolf mehr, steht der andere wieder auf der Erde");
        halt.Cancel();
        await running;
    }
}
