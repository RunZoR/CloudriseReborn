using System.Buffers.Binary;
using System.Net;
using System.Net.Sockets;

namespace CloudriseReborn;

/// <summary>The battle companions in dungeons: who can have them, what they do in a fight, and that they leave nothing behind. With real connections, alone and as a pair.</summary>
static partial class SelfTest
{
    static async Task<bool> AllyPart()
    {
        var dir = Path.Combine(Path.GetTempPath(), "cloudrise-selftest-" + Guid.NewGuid().ToString("N"));
        using var stop = new CancellationTokenSource(TimeSpan.FromMinutes(5));
        try
        {
            Directory.CreateDirectory(dir);
            AllyRules();
            await AlliesPlayed(dir, new Accounts(dir), stop.Token);
            Console.WriteLine("Teil Helfer bestanden");
            return true;
        }
        catch (Exception e) { Console.WriteLine("Teil Helfer FEHLGESCHLAGEN: " + e); return false; }
        finally { stop.Cancel(); if (Directory.Exists(dir)) try { Directory.Delete(dir, true); } catch (IOException) { } }
    }

    static Allies.Kind[] Western => [.. Allies.All.Kinds.Where(k => new Config().Dungeons.Companions.Groups.Contains(k.Group))];

    static void AllyRules()
    {
        Expect(Western.Length == 8 && Western.GroupBy(k => k.Group).Count() == 3 && new[] { Allies.Damage, Allies.Tank, Allies.Healer }.All(r => Western.Any(k => k.Role == r)), "Companions: three figures with every role between them");
        Expect(Allies.All.Kinds.All(k => k is { Skills.Length: 3, Falls.Length: 3 } && Combat.Create(k.Tid, new(1, 0, 0, 0, 0)) is not null), $"Companions: all {Allies.All.Kinds.Length} have a body, skills and a way to fall");
        double[] Of(int role) => Allies.At(160, role);
        Expect(Of(0)[0] > Of(1)[0] && Of(1)[0] > Of(2)[0] && Of(1)[3] > Of(0)[3] && Of(1)[1] > Of(0)[1] && Of(2)[2] > Of(0)[2] && Allies.At(270, 0)[0] > 2 * Of(0)[0], "Companions: each role is good at its own, and grows with the level");
        var tough = Stats.Ally(1000, 100, 50, 0.5);
        var (bare, strong) = (tough.With(_ => 0), tough.With(p => p is "prop_num_rat_pd" or "prop_num_add_pdef" ? 0.2 : 0));
        Expect(tough.Health == 1000 && bare is { Attack: 100, Healing: 50, Physical: 0.5 } && strong is { Attack: 120, Healing: 50, Physical: 0.7 }, "Companions: buffs work on their values");
        Expect(Allies.Maps.All(m => Dungeons.All.TryGetValue(m, out var d) && d.Door is not null), "Companions: every dungeon they go to has an entrance");
    }

    static async Task AlliesPlayed(string dir, Accounts accounts, CancellationToken all)
    {
        const int Cave = 1028;
        const long Fencer = 16064, Guard = 16505, Healer = 16503; // Li Lingshuang, Wu Mang, Li Lingshuang
        var door = Dungeons.All[Cave].Door!;
        long doorUid = Quests.On(door.Map).First(n => Dungeons.Behind(n.Uid) == Cave).Uid;
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(all);
        Game.LeaveAfter = 2;
        var game = new Game(dir, accounts);
        var fight = game.FightForTest;
        var listener = new TcpListener(IPAddress.Loopback, 0);
        var serve = Program.Serve(listener, game, stop.Token);
        _ = game.RunWorld(stop.Token);

        static Task Say(Peer p, params object?[] m) => p.Send(0xFF, Pickle.Pack(m));
        static async Task<object?[]> Get(Peer p, long id) { while (true) if (await p.Next() is var f && p.LastType == 0 && Pickle.Unpack(f) is var m && Equals(m[0], id)) return m; }
        static async Task<(List<object?[]> Said, List<(int Type, byte[] Body)> Frames)> Until(Peer p)
        {
            var (said, frames) = (new List<object?[]>(), new List<(int, byte[])>());
            await p.Send(World.ClientTimeSync, new byte[13]);
            while (true)
            {
                var f = await p.Next();
                if (p.LastType == World.TimeSync) return (said, frames);
                if (p.LastType is 0 or World.ScriptFrame) said.Add(Pickle.Unpack(f)); else if (f.Length >= 8) frames.Add((p.LastType, f));
            }
        }
        static async Task<(List<object?[]> Said, List<(int Type, byte[] Body)> Frames)> Do(Peer p, params object?[] m) { await Say(p, m); return await Until(p); }
        static bool Hears(List<object?[]> said, string part) => said.Any(m => m[0] is 378L && m[3] is string s && s.Contains(part, StringComparison.Ordinal));
        static bool Loads(List<object?[]> said) => said.Any(m => m[0] is 772L);
        static long Who((int Type, byte[] Body) f) => BinaryPrimitives.ReadInt64LittleEndian(f.Body);
        static bool Has((int Type, byte[] Body) f, Action<Props> what) { var p = new Props(); what(p); return f.Body.AsSpan().IndexOf(p.ToArray()) >= 0; }
        async Task<(List<object?[]> Said, List<(int Type, byte[] Body)> Frames)> Arrive(Peer p) { await Get(p, 772); await p.Send(World.ClientEnter, new byte[21]); return await Until(p); }
        async Task<(Peer P, TcpClient Tcp, long Pid)> Join(string name, bool admin = false, long pid = 0)
        {
            accounts.SetPassword(name, "ein gutes Wort", admin);
            var (p, tcp, _) = await Enter((IPEndPoint)listener.LocalEndpoint, accounts.Issue(accounts.Find(name)!, IPAddress.Loopback), name, all);
            if (pid == 0)
            {
                await Say(p, 304, new LuaTable().Set("prop_base_name", name).Set("prop_base_vocation", 1).Set("prop_base_skeleton", 1));
                pid = (long)((LuaTable)(await Get(p, 628))[1]!)["pid"]!;
            }
            p.WithBounties = true; // the values of the companions come the same way
            await Say(p, 10, pid);
            return (p, tcp, pid);
        }
        // What lies between two looks still reaches the client: everything it has heard while waiting
        async Task<bool> Hear(Peer p, Func<List<object?[]>, List<(int Type, byte[] Body)>, bool> there)
        {
            var (said, frames) = (new List<object?[]>(), new List<(int, byte[])>());
            for (int i = 0; i < 400; i++)
            {
                var (s, f) = await Until(p);
                said.AddRange(s); frames.AddRange(f);
                if (there(said, frames)) return true;
                await Task.Delay(50, all);
            }
            return false;
        }
        object?[] Go(long difficulty, params object?[] with) => [467, "scripts/system_modules/system_utilities/dungeon_enter.lua", "PlayerEnterDungens", Cave, difficulty, doorUid, .. with];
        long[] Here(long pid) => game.PlaceForTest(pid) is { } at ? fight.AlliesOn(at.Scene) : [];
        static bool Offered(List<object?[]> said) => said.Any(m => m[0] is 744L && m[2] is LuaTable t && t.Hash.Any(k => k.Key is string s && s.Contains("Fightnpc.bActive_", StringComparison.Ordinal)));

        var (a, tcpA, pidA) = await Join("Helferin", true);
        var (b, tcpB, pidB) = await Join("Zweiter");
        using var closingA = tcpA; using var closingB = tcpB;
        var first = await Arrive(a);
        bool Done(List<object?[]> said) => said.Any(m => m[0] is 744L && m[2] is LuaTable t && t.Hash.Any(k => k.Key is string s && s.Contains("SkillTrain.", StringComparison.Ordinal))); // the last of the values of an arrival
        bool offered = Offered(first.Said);
        if (!Done(first.Said)) Expect(await Hear(a, (s, _) => { offered |= Offered(s); return Done(s); }), "Companions: the arrival is complete");
        Expect(!offered, "Companions: a beginner has none");
        await Arrive(b);
        await Say(a, 115, 0, $"!dungeon {Cave}"); await Arrive(a);
        await Say(a, 115, 0, "!summon Zweiter"); await Arrive(b);
        await Do(a, 115, 0, "!level 20"); await Do(a, 115, 0, "!level 20 Zweiter");
        var refused = await Do(b, Go(1, new LuaTable(Guard)));
        Expect(!Loads(refused.Said) && Hears(refused.Said, "from level 30"), "Companions: only from a level on");
        await Do(a, 115, 0, "!level 40"); await Do(a, 115, 0, "!level 40 Zweiter");

        // What the window would never send
        foreach (var (bad, why) in new (object?, string)[] { (new LuaTable(Guard, Healer, 16327L), "three"), (new LuaTable(Guard, 16506L), "the same one twice"), (new LuaTable(Guard, Guard), "the same number twice"), (new LuaTable(15041L), "one the West never had"),
            (new LuaTable(5663L), "a boss"), (new LuaTable(-1L), "a number below 0"), (new LuaTable("x"), "a word"), ("x", "no list"), (7L, "only a number"), (new LuaTable().Set("x", Guard), "a table with names"), (new LuaTable(new LuaTable(Guard)), "a list in a list") })
        {
            refused = await Do(b, Go(1, bad));
            Expect(!Loads(refused.Said) && Hears(refused.Said, "cannot come along"), $"Companions: {why} is refused");
        }
        Expect(Hears((await Do(b, Go(2))).Said, "at least 5"), "Companions: without them a group can still be too small");
        Rule(r => r with { Dungeons = r.Dungeons with { Companions = new() { On = false } } });
        refused = await Do(b, Go(1, new LuaTable(Guard)));
        Rule(r => r with { Dungeons = r.Dungeons with { Companions = new() } });
        Expect(!Loads(refused.Said) && Hears(refused.Said, "no companions"), "Companions: a server can do without them");
        await Say(a, 195, pidB);
        var box = (LuaTable)((LuaTable)(await Get(b, 656))[1]!).Array[0]!;
        await Say(b, 24, box["msg_id"], 0);
        await Get(a, 572); await Get(b, 572);
        refused = await Do(b, Go(1, new LuaTable(Guard)));
        Expect(!Loads(refused.Said) && Hears(refused.Said, "Only the leader"), "Companions: in a group only the leader chooses");
        Game.MostInside = 3;
        refused = await Do(a, Go(1, new LuaTable(Guard, Healer)));
        Expect(!Loads(refused.Said) && Hears(refused.Said, "no room"), "Companions: not more than there are places");
        Game.MostInside = null;

        // The leader goes first, on a difficulty for five
        await Say(a, Go(2, new LuaTable(Guard, Healer)));
        var arrived = await Arrive(a);
        Expect(await Comes(() => Here(pidA).Length == 2), "Companions: two come along, and a group may be smaller with them");
        Expect(Offered(arrived.Said) || await Hear(a, (s, _) => Offered(s)), "Companions: the client hears who belongs to the character");
        long[] ids = Here(pidA);
        long guard = ids.Single(i => fight.AllyOf(i)!.Kind.Tid == Guard), healer = ids.Single(i => fight.AllyOf(i)!.Kind.Tid == Healer);
        bool Meets(List<(int Type, byte[] Body)> frames) => ids.All(i => frames.Any(f => f.Type == World.SyncEnter && Who(f) == i && Has(f, p => p.Add(40, 9)) && Has(f, p => p.Add(1098, 2)) && Has(f, p => p.Add(1099, fight.AllyOf(i)!.Kind.Tid)) && Has(f, p => p.Add(102, game.PlayerForTest(pidA)!.Team))));
        Expect(Meets(arrived.Frames) || await Hear(a, (_, f) => Meets(f)), "Companions: the client sees them as its companions, in the group of the player");
        await Say(b, Go(2));
        Expect((await Arrive(b)) is var second && (Meets(second.Frames) || await Hear(b, (_, f) => Meets(f))) && Here(pidB).SequenceEqual(ids), "Companions: a player who comes later sees the same two");
        Expect(!Loads((await Do(b, Go(1, new LuaTable(Fencer)))).Said) && Here(pidA).SequenceEqual(ids), "Companions: from inside nobody can send for others");
        int scene = game.PlaceForTest(pidA)!.Scene;

        // They follow
        double Off(long id, long pid) => Math.Sqrt(Math.Pow(fight.AllyOf(id)!.At.X - game.PlaceForTest(pid)!.X, 2) + Math.Pow(fight.AllyOf(id)!.At.Y - game.PlaceForTest(pid)!.Y, 2));
        var way = Dungeons.All[Cave].Stops[0];
        var start = game.PlaceForTest(pidA)!;
        var were = fight.AllyOf(guard)!.At;
        var boss = fight.On(scene).First(e => e.Npc.Boss);
        // On the way to the boss with the ground below, as far as no enemy notices anybody
        var route = Walkways.On(Cave)?.Route(start.X, start.Y, start.Z, way.Arrive[0], way.Arrive[1], way.Arrive[2]);
        (double X, double Y, double Z) goal = route is { Count: > 0 } ? route[0] : (start.X + 700, start.Y, start.Z);
        double length = Math.Sqrt(Math.Pow(goal.X - start.X, 2) + Math.Pow(goal.Y - start.Y, 2)), part = Math.Min(1, 800 / length);
        var heard = new List<(int Type, byte[] Body)>();
        for (int i = 1; i <= 20; i++)
        {
            double to = part * i / 20;
            await Say(a, 97, new LuaTable().Set("x", start.X + (goal.X - start.X) * to).Set("y", start.Y + (goal.Y - start.Y) * to).Set("z", start.Z + (goal.Z - start.Z) * to));
            await Task.Delay(110, all);
            heard.AddRange((await Until(a)).Frames);
        }
        Expect(await Comes(() => ids.All(i => Off(i, pidA) < 600)) && fight.AllyOf(guard)!.At != were, $"Companions: they follow ({Off(guard, pidA):0} and {Off(healer, pidA):0} away)");
        Expect(heard.Concat((await Until(a)).Frames).Any(f => f.Type == World.MoveToPosition && Who(f) == guard), "Companions: the client sees them walk");

        // All of their skills, on somebody who endures them and on a friend
        var at = game.PlaceForTest(pidA)!;
        var post = fight.Add(Combat.Post(40, at)!, Cave, scene);
        foreach (var kind in Western)
            for (int which = 0; which < 3; which++)
            {
                var one = fight.Join(kind, pidA, 0, 160, 1, game.PlaceForTest(pidA)!);
                fight.Let(one.Id, 0, 0);
                bool helps = kind.Role == Allies.Healer;
                if (kind.Skills[which] == 4000141) helps = false; // a blow that stuns
                fight.Leave(pidA, 0.2);
                fight.Let(one.Id, which, helps ? pidA : post.Npc.Uid);
                Expect(await Comes(() => kind.Skills[which] == 4000106 ? fight.BuffsOfTest(one.Id) > 0 : helps ? fight.LifeOfTest(pidA) > 0.21 : fight.ThreatOf(post, one.Id) > 0, 8000), $"Companions: {kind.Name} ({kind.Tid}) {(helps ? "heals" : "strikes")} with {kind.Skills[which]}");
                fight.Part(one.Id);
            }
        fight.Away(post);
        fight.Leave(pidA, 1);

        // The fight. Nobody can fall for the time being, and the boss is strong enough to last
        await Do(a, 115, 0, "!level 73"); await Do(a, 115, 0, "!level 73 Zweiter");
        await Say(a, 115, 0, "!boss 1"); await Arrive(a);
        await Say(a, 115, 0, "!summon Zweiter"); await Arrive(b);
        await Do(a, 115, 0, "!safe on"); await Do(a, 115, 0, "!safe on Zweiter");
        Expect(await Comes(() => ids.All(i => Off(i, pidA) < 600)), "Companions: they are there when the player is taken somewhere");
        Expect(ids.All(i => fight.AllyOf(i)!.Level == Dungeons.GearFor(Cave, 2)) && Dungeons.GearFor(Cave, 2) < 160, "Companions: in an old dungeon they are only as strong as it asks for");
        fight.Toughen(boss.Npc.Tid, 30); // the fight has to last
        double two = boss.MaxHp;
        // The film before this boss: both have seen it
        for (int i = 0; i < 60 && boss.Airy; i++) { await Do(a, 303, true); await Do(b, 303, true); await Task.Delay(100, all); }
        fight.Provoke(boss, pidA);
        fight.LoseForTest(boss, pidA, 3000);
        Expect(await Comes(() => boss.Aim == guard), $"Companions: the tank takes the boss from the player ({boss.Aim}, {boss.Attackers.Count} fighting, hidden {boss.Airy}, {Off(guard, pidA):0} away)");
        Expect(await Comes(() => ids.All(i => fight.ThreatOf(boss, i) > 0)), "Companions: both make themselves felt");
        long began = Environment.TickCount64;
        int lost = 0, looks = 0;
        // Longer than a taunt lasts: what the tank does has to be enough. The player strikes as hard as somebody of this level would
        while (Environment.TickCount64 - began < 9000)
        {
            fight.LoseForTest(boss, pidA, game.PlayerForTest(pidA)!.Stats!.Attack * 0.1);
            await Task.Delay(100, all);
            looks++;
            if (boss.Aim != guard) lost++;
        }
        Expect(lost * 10 < looks && !boss.Dead, $"Companions: the tank keeps the boss ({lost} of {looks} looks at somebody else, threat {string.Join(", ", new[] { pidA, guard, healer }.Select(i => fight.ThreatOf(boss, i).ToString("0")))})");
        Expect(boss.MaxHp == two && boss.For == 2, "Companions: the health of a boss follows the players alone");
        fight.Leave(pidB, 0.3);
        Expect(await Comes(() => fight.LifeOfTest(pidB) > 0.5), "Companions: the healer heals whoever is hurt");
        fight.Leave(guard, 0.3);
        Expect(await Comes(() => fight.LifeOfTest(guard) > 0.5), "Companions: and the other companion as well");

        // A circle on the ground that is about to hit
        var aim = fight.AllyOf(healer)!.At;
        int circle = 4000114;
        bool Free() => fight.AllyOf(healer)!.At is var now && !Fight.Covers(aim, now.X, now.Y, now.Z, 3, Combat.HitsOf(circle)!.Hits[0].A, 360);
        // The next blow of the boss would take the place of this one
        Expect(!Free() && await Comes(() => { fight.Threaten(boss, aim, circle, 20_000); return Free(); }), "Companions: they step out of what is about to hit");

        // One falls
        await Until(b);
        fight.HurtForTest(guard, boss.Npc.Uid, 1e9);
        Expect(fight.IsDown(guard) && await Comes(() => fight.Carries(guard, Allies.Down) && boss.Aim != guard), "Companions: one falls, and the boss turns to somebody else");
        Expect(await Hear(b, (s, _) => s.Any(m => m.Any(v => Equals(v, (long)Allies.Down)) && m.Any(v => Equals(v, guard)))), "Companions: the client sees it lie there");
        var life = boss.Hp;
        await Say(b, 11, guard);
        Expect(!(await Until(b)).Said.Any(m => m[0] is 519L) && fight.IsDown(guard), "Companions: nobody helps it up while the others fight");
        Expect(Here(pidA).Length == 2 && life > 0, "Companions: it stays there");

        // Everybody falls: they do not go on alone
        await Do(a, 115, 0, "!safe off"); await Do(a, 115, 0, "!safe off Zweiter");
        foreach (long pid in new[] { pidA, pidB }) for (int i = 0; i < 20 && !fight.IsDown(pid); i++) { fight.HurtForTest(pid, boss.Npc.Uid, 1e9); await Task.Delay(100, all); }
        Expect(fight.IsDown(pidA) && fight.IsDown(pidB) && !fight.IsDown(healer), "Companions: the players have fallen, the healer stands");
        Expect(await Comes(() => fight.IsDown(healer), 30_000), "Companions: when all players have fallen they give up");
        Expect(await Comes(() => boss.Attackers.Count == 0 && boss.Aim == 0 && boss.Hp == boss.MaxHp, 30_000), "Companions: and the boss calms down");
        await Do(a, 115, 0, "!revive all");
        Expect(await Comes(() => !fight.IsDown(pidA) && !fight.IsDown(pidB)), "Companions: the players stand again");

        // Helping them up takes a hand and four seconds
        async Task GoNear(Peer p, long pid, long id)
        {
            for (int i = 0; i < 60 && Off(id, pid) > 250; i++)
            {
                var (from, to) = (game.PlaceForTest(pid)!, fight.AllyOf(id)!.At);
                double far = Off(id, pid), step = Math.Min(60, far) / far;
                await Say(p, 97, new LuaTable().Set("x", from.X + (to.X - from.X) * step).Set("y", from.Y + (to.Y - from.Y) * step).Set("z", to.Z));
                await Task.Delay(110, all);
                await Until(p);
            }
        }
        await GoNear(b, pidB, guard);
        Game.CastScale = 0.1;
        await Say(b, 11, guard);
        Expect(await Hear(b, (s, _) => s.Any(m => m[0] is 519L && m.Any(v => Equals(v, 400L)))) && await Comes(() => !fight.IsDown(guard) && !fight.Carries(guard, Allies.Down)) && fight.LifeOfTest(guard) == 1, "Companions: somebody helps it up, with full health");
        await GoNear(b, pidB, healer);
        await Say(b, 11, healer);
        Expect(await Comes(() => !fight.IsDown(healer)), "Companions: and the other one");
        Game.CastScale = 1;

        // The boss falls by the hand of a companion: what it leaves is for the players
        fight.BlowForTest(guard, boss, 1.1);
        Expect(await Comes(() => boss.Dead), "Companions: a companion can strike the last blow");
        bool seen = false;
        for (int i = 0; i < 100 && !seen; i++)
        {
            var step = await Do(a, 303, true); await Do(b, 303, true);
            seen = game.ChestsForTest(scene).Length > 0;
            await Task.Delay(50, all);
        }
        Expect(seen, "Companions: the chest is there although only a companion struck");
        Expect(Ask(dir, $"SELECT count(*) FROM character_dungeon_loot WHERE character_id > {Fight.FirstAlly}") == 0 && fight.Credited([guard, healer, pidB]).Order().SequenceEqual(new[] { pidA, pidB }.Order()), "Companions: nothing of it belongs to them");
        Expect(game.MatesForTest(pidA).Order().SequenceEqual(new[] { pidA, pidB }.Order()), "Companions: they take no place in the group");
        Expect(Here(pidA).SequenceEqual(ids), "Companions: and they go on with the group");

        // The leader loses the connection: they wait as long as somebody is there
        Game.LeaveAfter = 600;
        tcpA.Close();
        Expect(await Comes(() => game.PlayerForTest(pidA) is null), "Companions: the leader is gone");
        await Task.Delay(1500, all); // longer than the server needs to look after them
        Expect(Here(pidB).SequenceEqual(ids), "Companions: they stay with the others while the connection is lost");
        (a, tcpA, _) = await Join("Helferin", true, pidA);
        using var closingAgain = tcpA;
        await Arrive(a); // at the entrance
        await Task.Delay(1500, all);
        await Say(a, Go(2));
        var back = await Arrive(a);
        Expect((Meets(back.Frames) || await Hear(a, (_, f) => Meets(f))) && Here(pidA).SequenceEqual(ids), "Companions: and are still the same when the leader returns");

        // Longer than the patience of the group: they go, and come again with the player
        tcpA.Close();
        Expect(await Comes(() => game.PlayerForTest(pidA) is null), "Companions: the leader is gone once more");
        Game.LeaveAfter = 1;
        Expect(await Comes(() => Here(pidB).Length == 0), "Companions: nobody waits for ever");
        Nothing(ids, "after the wait");
        Game.LeaveAfter = 600;
        (a, tcpA, _) = await Join("Helferin", true, pidA);
        using var closingThird = tcpA;
        await Arrive(a);
        await Say(a, Go(2)); await Arrive(a);
        Expect(await Comes(() => Here(pidA).Length == 2) && !Here(pidA).Intersect(ids).Any(), "Companions: whoever comes back late has them again");
        ids = Here(pidA);

        // The leader leaves on purpose
        await Until(b);
        await Say(a, 115, 0, "!leave"); await Arrive(a);
        Expect(await Comes(() => Here(pidB).Length == 0), "Companions: they go with the player who brought them");
        Expect(await Hear(b, (_, f) => true) && game.PlayerForTest(pidB) is { } other && await Comes(() => ids.All(i => !other.Sees(i))), "Companions: and the others no longer see them");
        void Nothing(long[] gone, string when) => Expect(gone.Select(i => fight.TracesOf(i)).All(t => t.Length == 0), $"Companions: nothing of them is left {when} ({string.Join(", ", gone.SelectMany(i => fight.TracesOf(i)))})");
        Nothing(ids, "after that");
        await Say(a, Go(2)); await Arrive(a);
        Expect(game.PlaceForTest(pidA)!.Scene == scene && Here(pidA).Length == 0, "Companions: without a new choice nobody comes");
        await Say(a, 115, 0, "!leave"); await Arrive(a);
        refused = await Do(a, Go(2, new LuaTable(Fencer)));
        Expect(!Loads(refused.Said) && Hears(refused.Said, "Only the leader"), "Companions: whoever was away leads the group no more");
        await Say(b, 125, pidA); await Until(b);
        await Say(a, Go(2, new LuaTable(Fencer))); await Arrive(a);
        Expect(await Comes(() => Here(pidA) is [var one] && fight.AllyOf(one)!.Kind.Tid == Fencer), "Companions: a new choice at the entrance brings others");

        // Nobody is there any more: they go and come again
        await Say(b, 115, 0, "!leave"); await Arrive(b);
        ids = Here(pidA);
        tcpA.Close();
        Expect(await Comes(() => fight.AlliesOn(scene).Length == 0), "Companions: they do not wait on a copy without a player");
        Nothing(ids, "when the connection is lost");
        (a, tcpA, _) = await Join("Helferin", true, pidA);
        using var closingLast = tcpA;
        await Arrive(a);
        await Say(a, Go(2)); await Arrive(a);
        Expect(await Comes(() => Here(pidA) is [var one] && one != ids[0] && fight.AllyOf(one)!.Kind.Tid == Fencer), "Companions: they come again with the player");

        // A player who needs the place gets it
        await Say(a, 115, 0, "!leave"); await Arrive(a);
        Game.MostInside = 3;
        await Say(a, 467, "scripts/system_modules/system_utilities/dungeon_enter.lua", "PlayerResetDungens", Cave);
        await Until(a);
        await Say(b, 125, pidA); await Until(b);
        refused = await Do(a, Go(1, new LuaTable(Guard, Healer)));
        Expect(!Loads(refused.Said) && Hears(refused.Said, "no room"), "Companions: two players leave room for one of them");
        await Say(a, Go(1, new LuaTable(Guard))); await Arrive(a);
        Expect(await Comes(() => Here(pidA).Length == 1), "Companions: one fills the last place");
        ids = Here(pidA);
        Game.MostInside = 1;
        Expect(await Comes(() => Here(pidA).Length == 0), "Companions: whoever a player needs the place of goes");
        Nothing(ids, "then");
        Game.MostInside = null;

        // The end of the copy
        await Say(a, 115, 0, "!leave"); await Arrive(a);
        await Say(a, Go(1, new LuaTable(Guard, Healer))); await Arrive(a);
        Expect(await Comes(() => Here(pidA).Length == 2), "Companions: once more both");
        ids = Here(pidA);
        await Say(a, 115, 0, "!leave"); await Arrive(a);
        await Say(a, 467, "scripts/system_modules/system_utilities/dungeon_enter.lua", "PlayerResetDungens", Cave);
        Expect(await Comes(() => ids.All(i => fight.AllyOf(i) is null)) && await Comes(() => game.CompaniesForTest == 0), "Companions: with the copy the last of them has gone");
        Nothing(ids, "at the end");

        await Closes(game, tcpA);
        await Closes(game, tcpB);
        stop.Cancel();
        await serve;
    }
}
