namespace CloudriseReborn;

/// <summary>Stealth of the Reaper, with the programs of the client.</summary>
static partial class SelfTest
{
    static async Task Hiding(CancellationToken stop)
    {
        const int Vanish = 1063003, Vanished = 1060001;
        if (Library.Open() is not { } library || library.Row("skill", Vanish) is null || library.Row("buff", Vanished) is null) return;
        const long pid = 81, other = 82;
        var copy = new Instance(77, 1001, 1, "test", new Place(1001, 0, 0, 0, 0));
        Place at = new(1001, 0, 0, 0, 0) { Copy = copy }, there = at with { X = 9000 };
        var seen = new System.Collections.Concurrent.ConcurrentQueue<byte[]>();
        (int Type, byte[] Frame)[] shown = [];
        var stats = new Stats(5, Levels.Last, []);
        var fight = new Fight((_, who, type, frame) => { if (who == pid && type == World.SyncUpdate) seen.Enqueue(frame); }, (_, _, _) => { }, (_, _) => { }, id => id is pid ? at : id is other ? there : null, (_, _, _) => { }, _ => stats, _ => null,
            (_, _, _) => { }, (_, _, frames) => shown = frames, _ => [pid, other]) { OtherRules = new() { Stroll = false } };
        fight.UsePrograms(true, library);
        foreach (long who in new[] { pid, other }) fight.Know(who, new("x", 5, 1, Levels.Last, 0, new Dictionary<long, int>(), new LuaTable(), new Dictionary<(int, bool), int>()));
        fight.Learn(pid, new Perks([.. Combat.PassivesOf(5, new LuaTable().Set((long)Combat.Mastery, 1L))]));
        var foe = fight.Add(new Quests.Npc(615, 900_081, 300, 0, 0, 0, [], Levels.Last), 1001, at.Scene);
        var boss = fight.Add(new Quests.Npc(9009, 900_082, 8000, 0, 0, 0, [], Levels.Last) { Boss = true }, 1001, at.Scene);
        using var halt = CancellationTokenSource.CreateLinkedTokenSource(stop);
        var running = fight.Run(halt.Token);
        async Task<bool> Until(Func<bool> done, int ms = 4000) { for (int i = 0; i < ms / 20 && !done(); i++) await Task.Delay(20, stop); return done(); }
        bool Told(bool on) => seen.Any(f => f.SequenceEqual(World.Stealth(pid, on)));
        async Task Hide() { seen.Clear(); fight.GiveKnown(pid, Vanished); await Until(() => fight.IsHidden(pid)); }

        var body = new byte[45];
        System.Buffers.Binary.BinaryPrimitives.WriteInt32LittleEndian(body, Vanish);
        fight.Provoke(foe, pid);
        fight.Cast(pid, at, new(Vanish, 0, body));
        Expect(await Until(() => fight.IsHidden(pid)) && Told(true), "Verbergen: der Reaper verschwindet, und alle erfahren es");
        Expect(await Until(() => foe.Attackers.Count == 0), "Verbergen: wer ihn allein bekämpft, lässt von ihm ab");
        fight.Show(other, pid);
        Expect(shown.Any(f => f.Frame.SequenceEqual(World.Stealth(pid, true))), "Verbergen: auch wer erst später dazukommt, sieht ihn nicht");
        for (int i = 0; i < 20; i++) { fight.Stepped(pid, at); await Task.Delay(50, stop); }
        Expect(fight.IsHidden(pid) && foe.Attackers.Count == 0, "Verbergen: solange er steht, bemerkt ihn auch ein Gegner direkt neben ihm nicht");
        at = at with { X = 60 };
        fight.Stepped(pid, at);
        Expect(await Until(() => !fight.IsHidden(pid)) && Told(false), "Verbergen: ein Schritt, und er ist wieder da");
        Expect(await Until(() => foe.Attackers.Contains(pid)), "Verbergen: dann greift ihn der Gegner an");

        // Not while others still fight the boss of a dungeon
        for (int i = 0; i < 12; i++) { fight.Stepped(pid, at); await Task.Delay(50, stop); }
        fight.Provoke(boss, other);
        await Hide();
        Expect(fight.IsHidden(pid) && foe.Attackers.Contains(pid), "Verbergen: kämpft in einem Dungeon noch jemand gegen einen Boss, bleibt sein Gegner an ihm dran");
        // In the smoke he fights on, but nobody is angry with him any more
        const int Smoke = 1060030, Behind = 1060099;
        fight.Learn(pid, new Perks([.. Combat.PassivesOf(5, new LuaTable().Set((long)Combat.Mastery, 1L))]));
        double angry = foe.Threat[pid] = 50_000;
        fight.GiveKnown(pid, Smoke);
        Expect(await Until(() => foe.Threat.GetValueOrDefault(pid) < 10) && foe.Attackers.Contains(pid) && fight.Carries(pid, Behind) && fight.IsHidden(pid), $"Verbergen: im Rauch vergisst der Gegner seinen Zorn ({angry} auf {foe.Threat.GetValueOrDefault(pid):0})");
        fight.Appease(other);
        fight.Appease(pid);
        fight.Left(pid);
        Expect(!fight.IsHidden(pid), "Verbergen: wer geht, ist nicht mehr verborgen");
        halt.Cancel();
        await running;
    }
}
