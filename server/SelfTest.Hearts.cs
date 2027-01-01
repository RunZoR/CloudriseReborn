namespace CloudriseReborn;

static partial class SelfTest
{
    /// <summary>The green half of Blade Heart: a few rescues that the whole group shares in every attempt at a boss.</summary>
    static async Task GreenHearts(CancellationToken stop)
    {
        Expect(new[] { 3, 5, 7 }.All(n => Fight.Hearts.For(n) == 1) && new[] { 8, 10, 15 }.All(n => Fight.Hearts.For(n) == 2) && new[] { 16, 20 }.All(n => Fight.Hearts.For(n) == 3),
            "Schwertherz: eine Rettung bis sieben Spieler, zwei ab acht, drei ab sechzehn");
        if (Combat.AnyHeart(false) is not { } skill || Combat.HeartOf(skill) is not { } cost) return; // exported by an older version
        Expect(cost is { Damage: false, Points: 1 } && !Combat.IsShared(skill) && (Combat.AnyHeart(true) is not { } song || Combat.HeartOf(song) is { Damage: true, Points: 1 } && !Combat.IsShared(song)), "Schwertherz: jede Fähigkeit kostet ein Herz und gehört einer Klasse");
        var entry = new Place(1001, 0, 0, 0, 0);
        var at = entry with { Copy = new Instance(77, 1001, 1, "test", entry) };
        var shown = new System.Collections.Concurrent.ConcurrentDictionary<long, byte[]>();
        var fight = new Fight((_, _, _, _) => { }, (_, _, _) => { }, (_, _) => { }, id => id is 1 or 2 or 3 ? at : null, (_, _, _) => { }, _ => Stats.Bare, _ => null,
            (pid, type, frame) => { if (type == World.SyncUpdate) shown[pid] = frame; }, (_, _, _) => { }, scene => scene == at.Scene ? [1, 2, 3] : []);
        var boss = fight.Add(new(9009, 990_077, 0, 0, 0, 0, []) { Boss = true }, 1001, at.Scene);
        var raise = new World.Cast(skill, 3, new byte[68]);
        bool Raises(long pid, object?[]? waits = null) => fight.SpendHeart(pid, raise, cost, () => waits, out _);
        bool Sees(long pid, int left, int most) => shown.GetValueOrDefault(pid) is { } frame && frame.SequenceEqual(World.BladeHearts(pid, left, most));
        fight.Fall(3);
        Expect(Raises(1) && Raises(2) && Sees(1, World.MostRescues, World.MostRescues), "Schwertherz: ohne Boss kostet eine Rettung nichts");
        boss.Attackers.Add(1);
        Expect(!Raises(1, [548L]) && Sees(1, 1, 1), "Schwertherz: solange die Fähigkeit ruht, kostet sie auch nichts");
        Expect(Raises(1) && Sees(2, 0, 1) && !Raises(2), "Schwertherz: eine Rettung für die ganze Gruppe, und alle sehen es");
        boss.Calm();
        using (var halt = CancellationTokenSource.CreateLinkedTokenSource(stop))
        {
            var run = fight.Run(halt.Token);
            await Comes(() => Sees(1, 1, 1) && Sees(3, 1, 1)); // the fight looks every quarter of a second, later on a busy computer
            halt.Cancel();
            await run;
        }
        Expect(Sees(1, 1, 1) && Sees(3, 1, 1), "Schwertherz: nach dem Kampf ist es wieder da");
        fight.Rise(3);
        boss.Attackers.Add(1);
        Expect(!Raises(2) && Sees(2, 1, 1), "Schwertherz: wer noch steht, kostet kein Herz");
        fight.Fall(3);
        Expect(Raises(2) && !Raises(1), "Schwertherz: jeder Versuch beginnt mit allen");
    }
}
