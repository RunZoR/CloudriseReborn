namespace CloudriseReborn;

static partial class SelfTest
{
    static async Task BladeHearts()
    {
        const int song = 1001114, revive = 1001201;
        var gold = Combat.HeartOf(song)!;
        var green = Combat.HeartOf(revive)!;
        Expect(gold is { Damage: true, Points: 1 } && green is { Damage: false, Points: 1 } && !Combat.IsShared(song), "Blade Heart costs and ownership");
        var pool = new Fight.Hearts(5);
        Expect(pool.Maximum == 1 && new Fight.Hearts(8).Maximum == 2 && new Fight.Hearts(16).Maximum == 3, "Blade Heart party sizes");
        Expect(pool.Spend(gold, 1) && pool.Spend(green, 2) && !pool.Spend(green, 3) && !pool.Ready(480000) && pool.Ready(480001), "Only the gold heart recharges");
        if (Library.Open() is not { } library) return;
        var entry = new Place(1001, 0, 0, 0, 0);
        var at = entry with { Copy = new Instance(77, 1001, 1, "test", entry) };
        var updates = new Dictionary<long, byte[]>();
        var boosted = new System.Collections.Concurrent.ConcurrentDictionary<long, bool>();
        var fight = new Fight((_, _, _, _) => { }, (_, pid, m) =>
        {
            if (m.Length > 10 && Convert.ToInt32(m[0]) == Buffs.Begin && Convert.ToInt32(m[10]) == 1090044) boosted[pid] = true;
        }, (_, _) => { }, id => id is 1 or 2 or 3 ? at : entry, (_, _, _) => { }, _ => Stats.Bare, _ => null,
            (pid, type, frame) => { if (type == World.SyncUpdate) updates[pid] = frame; }, (_, _, _) => { }, scene => scene == 77 ? [1, 2, 3] : [4]);
        fight.TeamOf = _ => [1, 2, 3];
        fight.UsePrograms(true, library);
        var boss = fight.Add(new(9009, 9009, 0, 0, 0, 0, []) { Boss = true }, 1001, at.Scene);
        var cast = new World.Cast(song, 1, new byte[68]);
        bool Use(long pid, World.Cast skill) => fight.UseHeart(pid, skill, Combat.HeartOf(skill.Skill)!, () => null, out _);
        Expect(!Use(1, cast), "No damage heart before the pull");
        boss.Attackers.Add(1);
        Expect(!fight.UseHeart(1, cast, gold, () => [548], out _) && Use(1, cast) && !Use(2, cast), "A rejected cooldown costs nothing and the group shares one damage heart");
        fight.Cast(1, at, cast);
        for (int i = 0; i < 100 && boosted.Count < 3; i++) await Task.Delay(50);
        Expect(boosted.Keys.Order().SequenceEqual([1L, 2L, 3L]), "Blade Heart reaches only the players in the copy");
        Expect(Math.Abs(fight.CriticalChance(2) - Stats.Bare.Critical - 0.1) < 0.0001, "The installed Blade Heart bonus increases critical chance");
        var heal = new World.Cast(revive, 3, new byte[68]);
        Expect(!Use(2, heal), "Living targets do not cost a rescue");
        fight.Fall(3);
        Expect(Use(2, heal) && !Use(1, heal) && updates[1].SequenceEqual(World.BladeHearts(1, true, false, 0, 1)), "One rescue and a shared counter");
        boss.Calm();
        using var stop = new CancellationTokenSource(800);
        await fight.Run(stop.Token);
        Expect(updates[1].SequenceEqual(World.AllRescues(1)), "Ending the pull clears the shared display");
        boss.Attackers.Add(1);
        Expect(Use(1, cast) && Use(2, heal), "The next attempt gets fresh hearts");
        fight.UsePrograms(false);
    }
}
