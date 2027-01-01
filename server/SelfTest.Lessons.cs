using System.Buffers.Binary;
using System.Net;
using System.Net.Sockets;

namespace CloudriseReborn;

/// <summary>The lessons of the classes: their goals, one of each role over the connection, leaving, rewards and what stays after a new login.</summary>
static partial class SelfTest
{
    static async Task<bool> LessonPart()
    {
        var dir = Path.Combine(Path.GetTempPath(), "cloudrise-selftest-" + Guid.NewGuid().ToString("N"));
        using var stop = new CancellationTokenSource(TimeSpan.FromSeconds(200));
        try
        {
            Directory.CreateDirectory(dir);
            LessonRules();
            await TakeLessons(dir, new Accounts(dir), stop.Token);
            Console.WriteLine("Teil Lektionen bestanden");
            return true;
        }
        catch (Exception e) { Console.WriteLine("Teil Lektionen FEHLGESCHLAGEN: " + e); return false; }
        finally { stop.Cancel(); if (Directory.Exists(dir)) try { Directory.Delete(dir, true); } catch (IOException) { } }
    }

    static void LessonRules()
    {
        Expect(Lessons.All.Count > 95 && Enumerable.Range(0, 10).All(v => Lessons.All.Any(l => l.Vocation == v)), $"Lessons: {Lessons.All.Count} for all ten classes");
        foreach (var l in Lessons.All)
        {
            if (l.Rewards.Length == 0 || l.Rewards.Any(g => Items.Of(g.Item) is null)) Expect(false, $"Lesson {l.Id}: a reward does not exist");
            if (l.After != 0 && Lessons.Of(l.After)?.Vocation != l.Vocation) Expect(false, $"Lesson {l.Id}: the one before it is missing");
            foreach (var (i, s) in l.Steps.Index())
            {
                if (Lessons.Figure(s.Figure, 1, 0, 1) is null) Expect(false, $"Lesson {l.Id}: figure {s.Figure} is missing");
                if (s.Kind is Lessons.Use or Lessons.Guard or Lessons.Rescue && s.Figure != Lessons.BigPost && s.Skills.Length == 0) Expect(false, $"Lesson {l.Id} step {i + 1}: nothing counts");
                // Everything the class of the lesson can really use, at least one of each group
                foreach (var group in s.Skills) if (!group.Any(id => Combat.Knows(l.Vocation, id))) Console.WriteLine($"     lesson {l.Id} step {i + 1}: the class does not know {string.Join("/", group)}");
            }
        }
        for (int v = 0; v < 10; v++)
            for (int g = 1; g <= 3; g++)
                if (Lessons.PrizeOf(v, g) is { } prize && Lessons.All.Count(l => l.Vocation == v && l.Group == g) < prize.Count) Expect(false, $"Lessons: the reward of group {g} of class {v} cannot be reached");
        Expect(Math.Abs(Lessons.Entry.Z - Lessons.Z) < 150 && Lessons.Figure(Lessons.Post, 1, 0, 1) is { } post && Math.Abs(post.Z - Lessons.Entry.Z) < 60, "Lessons: the place is flat");

        var steps = new Lessons.Step[] { new(2, Lessons.Use, [[1, 2]], false, 0, 1), new(1, Lessons.Use, [[1], [3]], true, 0, 1), new(1, Lessons.Guard, [[4]], false, 0, 1), new(1, Lessons.Shell, [], false, 0, 1) };
        var course = new Lessons.Course(new(1, 1, 1, 1, 0, steps, []));
        Expect(!course.Used(3, 1) && course.Used(1, 1) && course.Used(2, 1) && course.Complete && !course.Used(1, 1), "Lessons: only the skills of the step count, and no more than needed");
        course.Next();
        Expect(!course.Used(1, 1) && !course.Used(1, 1) && course.Used(3, 1) && course.Complete, "Lessons: a series needs each of them");
        course.Next();
        Expect(!course.Struck(5) && !course.Used(4, 10) && !course.Struck(11 + Lessons.Course.Protects) && course.Struck(20), "Lessons: a blow counts for a while after the protecting skill");
        course.Next();
        Expect(!course.Happened(Lessons.Interrupt) && course.Happened(Lessons.Shell), "Lessons: an event counts for its own goal");
        course.Next();
        Expect(course.Done && !course.Used(1, 1), "Lessons: finished after the last step");
        var bag = Bag.From(null, 1);
        bag.SetLesson(9, 1); bag.SetLesson(-3, 2);
        bag = Bag.From(bag.Save(), 1);
        Expect(bag.LessonOf(9) == 1 && bag.LessonOf(-3) == 2 && bag.LessonOf(10) == 0, "Lessons: finished ones and rewards are saved");
    }

    static async Task TakeLessons(string dir, Accounts accounts, CancellationToken all)
    {
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(all);
        var game = new Game(dir, accounts);
        var listener = new TcpListener(IPAddress.Loopback, 0);
        var serve = Program.Serve(listener, game, stop.Token);
        _ = game.RunWorld(stop.Token);
        var at = (IPEndPoint)listener.LocalEndpoint;
        const string Script = "scripts/common/skilltrain/lesson.lua", Value = "\0\0SkillTrain.";

        static Task Say(Peer p, params object?[] m) => p.Send(0xFF, Pickle.Pack(m));
        static async Task<object?[]> Get(Peer p, long id) { while (true) if (await p.Next() is var f && p.LastType == 0 && Pickle.Unpack(f) is var m && Equals(m[0], id)) return m; }
        static async Task<(List<object?[]> Said, List<(int Type, byte[] Body)> Frames)> Until(Peer p)
        {
            var said = new List<object?[]>();
            var frames = new List<(int, byte[])>();
            await p.Send(World.ClientTimeSync, new byte[13]);
            while (true)
            {
                var f = await p.Next();
                if (p.LastType == World.TimeSync) return (said, frames);
                if (p.LastType == 0) said.Add(Pickle.Unpack(f)); else frames.Add((p.LastType, f));
            }
        }
        static async Task<(long Map, List<object?[]> Said, List<(int Type, byte[] Body)> Frames)> Arrive(Peer p)
        {
            var m = await Get(p, 772);
            await p.Send(World.ClientEnter, new byte[21]);
            var (said, frames) = await Until(p);
            return ((long)((LuaTable)m[2]!)["scene_tid"]!, said, frames);
        }
        static bool Hears(List<object?[]> said, string part) => said.Any(m => m[0] is 378L && m[3] is string s && s.Contains(part, StringComparison.Ordinal));
        static bool Loads(List<object?[]> said) => said.Any(m => m[0] is 772L);
        static bool Calls(List<object?[]> said, string function, params object?[] with) => said.Any(m => m is [714L, "SkillTrain", string f, ..] && f == function && m.Skip(3).SequenceEqual(with));
        static object? Told(List<object?[]> said, string value) => said.Where(m => m is [744L, _, LuaTable, ..]).Select(m => ((LuaTable)m[2]!)[Value + value]).LastOrDefault(v => v is not null);
        static HashSet<long> Figures(List<(int Type, byte[] Body)> frames) =>
            [.. frames.Where(f => f.Type == World.SyncEnter && f.Body.Length >= 14 &&
                BinaryPrimitives.ReadInt32LittleEndian(f.Body.AsSpan(10)) is Lessons.Post or Lessons.BigPost or Lessons.HealingPost or Lessons.Friend or Lessons.Foe)
                .Select(f => BinaryPrimitives.ReadInt64LittleEndian(f.Body)).Where(Combat.IsCreated)];
        static Task Press(Peer p, string function, params object?[] values) => Say(p, [467, Script, function, .. values]);
        static Task Use(Peer p, int skill, long target)
        {
            var cast = new byte[233];
            BinaryPrimitives.WriteInt32LittleEndian(cast.AsSpan(165), skill);
            BinaryPrimitives.WriteInt64LittleEndian(cast.AsSpan(169), target);
            return p.Send(9, cast);
        }
        async Task<(Peer P, TcpClient Tcp, long Pid)> Join(string name, int vocation, bool admin = false, long pid = 0)
        {
            accounts.SetPassword(name, "ein gutes Wort", admin);
            var (p, tcp, _) = await Enter(at, accounts.Issue(accounts.Find(name)!, IPAddress.Loopback), name, all);
            if (pid == 0)
            {
                await Say(p, 304, new LuaTable().Set("prop_base_name", name).Set("prop_base_vocation", vocation).Set("prop_base_skeleton", 1));
                pid = (long)((LuaTable)(await Get(p, 628))[1]!)["pid"]!;
            }
            p.WithBounties = p.WithMall = true;
            await Say(p, 10, pid);
            return (p, tcp, pid);
        }
        // Does a step until the client is told that it is complete
        async Task<(List<object?[]> Said, HashSet<long> Foes)> Do(Peer p, int lesson, int step, int count, HashSet<long> foes, params int[] skills)
        {
            await Press(p, "OnClientClickStart", lesson, step);
            var said = new List<object?[]>();
            for (int i = 0; i < 300; i++)
            {
                foreach (int skill in skills) await Use(p, skill, foes.FirstOrDefault());
                await Task.Delay(150, all);
                var (s, frames) = await Until(p);
                said.AddRange(s);
                if (Calls(said, "UpdateTrace", (long)lesson, (long)step, (long)count)) return (said, Figures(frames));
            }
            throw new Exception($"Lesson {lesson} step {step} does not end: {string.Join(" / ", said.Where(m => m[0] is 714L or 378L).Select(m => string.Join(" ", m)).Distinct().TakeLast(5))}");
        }

        var (a, tcpA, pidA) = await Join("Lehrling", 1);
        var (b, tcpB, _) = await Join("Lehrerin", 7, true);
        using var closingB = tcpB;
        var first = await Arrive(a);
        var home = await Arrive(b);
        Expect(Told(first.Said, "CurrentLesson") is 0L && Told(first.Said, "Complete9") is null, "Lessons: none at the beginning");

        // Refused: too low, another class, one that is not there, the one before it missing
        async Task<List<object?[]>> Try(Peer p, int id) { await Press(p, "StartLesson", id); return (await Until(p)).Said; }
        var low = await Try(a, 19);
        Expect(!Loads(low) && Hears(low, "level is too low"), "Lessons: not below the level of the client");
        await Say(b, 115, 0, "!level 73 Lehrling");
        await Say(b, 115, 0, "!level 73");
        await Until(b);
        var (none, foreign, locked) = (await Try(a, 108), await Try(a, 11), await Try(a, 45));
        Expect(!Loads(none) && Hears(none, "not available") && !Loads(foreign) && !Loads(locked) && Hears(locked, "lesson before"), "Lessons: refused for another class and without the one before");
        await Press(a, "GetLessonReward", 9);
        Expect(!Calls((await Until(a)).Said, "UpdateLessonState", 9L), "Lessons: no reward without the lesson");

        // Damage: begun, left, begun again and finished
        await Press(a, "StartLesson", 9);
        var place = await Arrive(a);
        Expect(place.Map == Lessons.Map && Calls(place.Said, "StartTrainTrace", 9L) && Calls(place.Said, "StartStep", 9L, 1L) && Told(place.Said, "CurrentLesson") is 9L && Told(place.Said, "CurrentStep") is 1L,
            "Lessons: a place of one's own, the window gets lesson and step");
        Expect(Figures(place.Frames).Count == 1, "Lessons: a post stands there");
        await Press(a, "OnExitScene", null, null);
        var left = await Arrive(a);
        Expect(left.Map != Lessons.Map && Told(left.Said, "CurrentLesson") is 0L && Told(left.Said, "Complete9") is null, "Lessons: left without finishing");
        await Press(a, "StartLesson", 9);
        place = await Arrive(a);
        var one = await Do(a, 9, 1, 3, Figures(place.Frames), 1023011);
        Expect(Calls(one.Said, "UpdateTrace", 9L, 1L, 1L) && Calls(one.Said, "StartStep", 9L, 2L), "Lessons: every use is shown, then the next step begins");
        await Do(a, 9, 2, 1, one.Foes, 1021001);
        await Do(a, 9, 3, 1, one.Foes, 1022007);
        var end = await Do(a, 9, 4, 1, one.Foes, 1022007);
        Expect(Calls(end.Said, "CompleteLesson") && Told(end.Said, "Complete9") is 1L && Told(end.Said, "CurrentLesson") is 0L, "Lessons: finished");
        await Press(a, "GetLessonReward", 9);
        var paid = (await Until(a)).Said;
        await Press(a, "GetLessonReward", 9);
        Expect(Told(paid, "Reward9") is 1L && Calls(paid, "UpdateLessonState", 9L) && !Calls((await Until(a)).Said, "UpdateLessonState", 9L), "Lessons: the reward is given once");
        long Has(int item) => Ask(dir, $"SELECT coalesce(sum(count), 0) FROM character_items WHERE character_id = {pidA} AND item_id = {item}");
        var gift = Lessons.Of(9)!.Rewards[0];
        for (int i = 0; i < 60 && Has(gift.Item) != gift.Count; i++) await Task.Delay(50, all);
        Expect(Has(gift.Item) == gift.Count, "Lessons: and it is in the bag");

        // Interrupting, from one lesson to the next without leaving
        await Press(a, "StartLesson", 57);
        var (said, frames) = await Until(a);
        Expect(!Loads(said) && Calls(said, "StartStep", 57L, 1L) && Figures(frames).Count == 1, "Lessons: the next one in the same place");
        await Do(a, 57, 1, 3, Figures(frames), 1023074);
        Expect(true, "Lessons: Pengpeng is interrupted three times");

        // Protection: the second mastery, a taunt and three blows withstood. Then the reward of the group
        await Task.Delay(9000, all); // the mastery cannot be changed in a fight
        await Press(a, "StartLesson", 106);
        await Until(a);
        await Say(a, Combat.ChangeMastery, 2);
        var tank = await Do(a, 106, 1, 1, []);
        tank = await Do(a, 106, 2, 1, tank.Foes, 1023041);
        await Do(a, 106, 3, 3, tank.Foes, 1023071, 1023042);
        await Press(a, "GetLessonReward", -3);
        Expect(!Calls((await Until(a)).Said, "UpdateLessonState", -3L), "Lessons: no reward of the group before enough of them are finished");
        await Press(a, "StartLesson", 17);
        await Until(a);
        await Do(a, 17, 1, 1, [], 1023041);
        await Do(a, 17, 2, 3, [], 1023071, 1023042);
        await Do(a, 17, 3, 1, [], 1023045);
        await Press(a, "GetLessonReward", -3);
        paid = (await Until(a)).Said;
        Expect(Told(paid, "Reward-3") is 1L && Calls(paid, "UpdateLessonState", -3L), "Lessons: a tank finishes both, the group pays");

        // Healing, and the golden shell
        await Press(b, "StartLesson", 104);
        await Arrive(b);
        await Say(b, Combat.ChangeMastery, 2);
        var heal = await Do(b, 104, 1, 1, []);
        await Do(b, 104, 2, 3, heal.Foes, 1081050);
        await Do(b, 104, 3, 2, heal.Foes, 1081050);
        await Do(b, 104, 4, 1, heal.Foes, 1083004);
        await Press(b, "StartLesson", 15);
        (said, frames) = await Until(b);
        Expect(Figures(frames).Count == 2, "Lessons: Kunkun and Pengpeng fight");
        end = await Do(b, 15, 1, 1, Figures(frames), 1081050);
        Expect(Calls(end.Said, "CompleteLesson"), "Lessons: a healer finishes both");
        await Press(b, "StartLesson", 36); // the ones before it are missing, an administrator may
        await Until(b);
        var shell = await Do(b, 36, 1, 1, [], 1083021);
        shell = await Do(b, 36, 2, 1, shell.Foes, 1083017);
        Expect(shell.Foes.Count == 1, "Lessons: the golden shell step has one target");
        shell = await Do(b, 36, 3, 1, shell.Foes, 1082001, 1083017, 1083021);
        end = await Do(b, 36, 4, 1, shell.Foes, 1083028);
        Expect(Calls(end.Said, "CompleteLesson"), "Lessons: the golden shell is broken");
        await Say(b, 115, 0, "!leave");
        Expect((await Arrive(b)).Map == home.Map, "Lessons: !leave leads back");

        // After a new login everything finished is known, and one stands where the lesson was begun
        await Closes(game, tcpA);
        var (again, tcpAgain, _) = await Join("Lehrling", 1, false, pidA);
        using var closingA = tcpAgain;
        var back = await Arrive(again);
        Expect(back.Map == first.Map && Told(back.Said, "Complete106") is 1L && Told(back.Said, "Reward9") is 1L && Told(back.Said, "Reward-3") is 1L && Told(back.Said, "CurrentLesson") is 0L,
            "Lessons: kept after a new login, back at the old place");
        Expect(!Hears(await Try(again, 45), "lesson before"), "Lessons: the one after a finished lesson is open");
        stop.Cancel();
        await serve;
        await game.Closed(TimeSpan.FromSeconds(3));
    }
}
