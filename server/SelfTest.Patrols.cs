namespace CloudriseReborn;

using Table = Dictionary<object, object?>;

/// <summary>Enemies on patrol: what the export makes of the ways of the client, who walks them, and how. The ways are made up for this, so it needs nothing of the client.</summary>
static partial class SelfTest
{
    static async Task Patrols(CancellationToken stop)
    {
        static Table Row(params (object Key, object? Value)[] all) => all.ToDictionary(x => x.Key, x => x.Value);
        static Table Spot(double x, double y, long wait) => Row(("fX", x), ("fY", y), ("fZ", 10.0), ("dwWaitMS", wait));
        static Table Path(string kind, string script, params Table[] spots) => Row(("info", Row(("szPathType", kind), ("szScripts", script))), ("tPosList", spots.Index().ToDictionary(s => (object)(s.Index + 1L), s => (object?)s.Item)));
        var ways = Row((7L, Row(
            (2L, Path("back", "scripts/maps/x/shuiyuansu_pathall.lua", Spot(0, 0, 0), Spot(0, 900, 0))),
            (1L, Path("loop", "", Spot(0, 0, 400), Spot(450, 0, 0), Spot(450, 450, 0))),
            (3L, Path("none", "", Spot(0, 0, 0), Spot(900, 0, 0))),
            (4L, Path("loop", "", Spot(0, 0, 0))))));
        var names = Row((11L, Row(("prop_base_name", "L(\"蛤蟆弩兵\")"))), (12L, Row(("prop_base_name", "L(\"污浊水灵\")"))));
        var rounds = Content.RoundsOf(ways, names, 7, [11, 12]);
        Expect(rounds is [{ Circle: true, Points.Length: 3, Waits: [400, 0, 0], Kinds: [] }, { Circle: false, Points.Length: 2, Kinds: [12] }] && Content.RoundsOf(ways, names, 8, []) is [],
            "Streifen: Wege im Kreis und hin und her, die einer Szene nicht, und ein Skript nennt, wer dort geht");

        // In a dungeon the group that stands where a way begins walks it, all of them with the same number
        foreach (var (map, d) in Dungeons.All.Where(d => d.Value.Rounds.Length > 0))
        {
            var bands = Dungeons.Enemies(map, d.Modes.Keys.Min(), 3, 3).Where(n => n.Walks is not null).GroupBy(n => n.Walks!.Band).ToArray();
            if (map == 1001) Expect(bands.Length > 9 && bands.All(b => b.Count() == 3 && b.First() is var first && first.Walks!.Round.BeginsAt([first.X, first.Y, first.Z])), $"Streifen: {bands.Length} Gruppen auf Frostbitten Path");
        }

        const long pid = 91;
        const int Map = 990;
        var copy = new Instance(1_000_990, Map, 1, "test", new Place(Map, 0, 0, 0, 0));
        var at = new Place(Map, 200, -300, 10, 0) { Copy = copy };
        var fight = new Fight((_, _, _, _) => { }, (_, _, _) => { }, (_, _) => { }, id => id == pid ? at : null, (_, _, _) => { }, _ => Stats.Bare, _ => null, (_, _, _) => { }, (_, _, _) => { }, scene => scene is null || scene == copy.Uid ? [pid] : [])
            { OtherRules = new() { Attack = false, Damage = 0 } };
        Enemy Walker(long uid, double x, double y) => fight.Add(new(990_051, uid, (float)x, (float)y, 10, 0, []) { Size = 1000, Level = Levels.Last, Walks = new(rounds[0], 77, x, y) }, Map, copy.Uid);
        var (one, two) = (Walker(990_301, 0, 0), Walker(990_302, 120, 80));
        using var end = CancellationTokenSource.CreateLinkedTokenSource(stop);
        var running = fight.Run(end.Token);
        async Task<bool> Until(Func<bool> there, int most) { for (int i = 0; i < most / 50 && !there(); i++) await Task.Delay(50, stop); return there(); }
        static bool Near(Enemy e, double x, double y) => Math.Abs(e.Npc.X - x) < 90 && Math.Abs(e.Npc.Y - y) < 90;
        bool corner = await Until(() => Near(one, 450, 0), 8000);
        Expect(corner && Near(two, 570, 80), $"Streifen: sie gehen den Weg entlang, jeder neben dem anderen ({one.Npc.X:0} {one.Npc.Y:0}, {two.Npc.X:0} {two.Npc.Y:0})");
        Expect(await Until(() => Near(one, 450, 450), 8000) && await Until(() => Near(one, 0, 0), 12_000), "Streifen: um die Ecke und im Kreis zurück");
        await Until(() => one.Npc.X > 150 && one.Npc.Y < 60, 8000);
        fight.Provoke(two, pid);
        at = at with { X = one.Npc.X + 200, Y = one.Npc.Y };
        double left = one.Npc.X;
        Expect(await Until(() => one.Attackers.Contains(pid) && two.Attackers.Contains(pid), 2000), "Streifen: wer einen angreift, hat die ganze Gruppe gegen sich");
        at = at with { X = at.X + 8500 };
        Expect(await Until(() => one.Attackers.Count == 0 && two.Attackers.Count == 0 && one.Aim == 0 && two.Aim == 0, 8000), "Streifen: ist er weg, lassen sie ab");
        at = at with { X = 200, Y = -300 };
        Expect(await Until(() => Near(one, 450, 450), 15_000) && Near(two, 570, 530), $"Streifen: und gehen dort weiter, wo sie waren ({left:0}, {two.Npc.X:0} {two.Npc.Y:0})");
        await end.CancelAsync();
        await running;
    }
}
