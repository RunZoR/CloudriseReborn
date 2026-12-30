namespace CloudriseReborn;

/// <summary>Places of a dungeon that do something to whoever is in them: the stones on the way to Mengdu. With rows made up for this, so it needs nothing of the client.</summary>
static partial class SelfTest
{
    static async Task PlacesPart(CancellationToken stop)
    {
        const long one = 86, other = 87;
        const int Stone = 900390, Map = 1028;
        var copy = new Instance(1_000_028, Map, 2, "test", new Place(Map, 0, 0, 0, 0));
        Place At(double x, double y) => new(Map, x, y, 8000, 0) { Copy = copy };
        var (first, second) = (At(23855, 2924), At(18100, 5550));
        var said = new List<object?[]>();
        long[] Everybody(int? scene) => scene is null || scene == copy.Uid ? [one, other] : [];
        var fight = new Fight((_, _, _, _) => { }, (_, _, m) => { lock (said) said.Add(m); }, (_, _) => { }, id => id == one ? first : id == other ? second : null, (_, _, _) => { },
            _ => Stats.Bare, _ => null, (_, type, frame) => { if (type == World.ScriptFrame) lock (said) said.Add(Pickle.Unpack(frame)); }, (_, _, _) => { }, Everybody);
        static Lua.Table Row(params (string Name, object? Value)[] all) { var t = new Lua.Table(); foreach (var (name, value) in all) t[name] = value; return t; }
        Lua.Table? RowOf(string kind, int id) => (kind, id) switch
        {
            ("buff", Fight.Stoned) => Row(("max_stack", 1L), ("sync_type", 3L), ("is_resetable", 1L), ("run_script_on_client", true), ("duration_effect", Lua.Table.Of((long)Stone)), ("duration_effect_first", Lua.Table.Of(300L)), ("duration_effect_interval", Lua.Table.Of(60_000L))),
            ("effect", Stone) => Row(("effect_type", 1L), ("IFF", 1L), ("resource", 1L), ("property1", 1001L), ("ratio1", 0.05), ("range_type", 2L), ("range_param1", 333L), ("target_require", 1L), ("max_effected", 20L), ("action_state", 2L),
                ("action_state_params", Lua.Table.Of(400L))),
            _ => null,
        };
        Expect(fight.UsePrograms(true, new Library(_ => null, RowOf), enemies: true), "Orte: eigene Zeilen");
        fight.Know(one, new("One", 4, 0, Levels.Last, 1, new Dictionary<long, int>(), new LuaTable(), new Dictionary<(int, bool), int>()));
        fight.Know(other, new("Other", 4, 0, Levels.Last, 1, new Dictionary<long, int>(), new LuaTable(), new Dictionary<(int, bool), int>()));
        var boss = fight.Add(new(5665, 990_028, 12467, -11102, 9150, 0, []) { Boss = true, Size = 1000, Level = Levels.Last }, Map, copy.Uid);
        var soldier = fight.Add(new(990051, 990_029, 18200, 5500, 8000, 0, []) { Size = 1000, Level = Levels.Last }, Map, copy.Uid);

        using var end = CancellationTokenSource.CreateLinkedTokenSource(stop);
        var running = fight.Run(end.Token);
        async Task<bool> Until(Func<bool> there, int most = 4000) { for (int i = 0; i < most / 50 && !there(); i++) await Task.Delay(50, stop); return there(); }
        bool Hit(long pid) { lock (said) return said.Any(m => m is [World.CombatResult, _, long to, ..] && to == pid); }
        Expect(await Until(() => fight.StacksOf(other, Fight.Stoned) == 1) && fight.StacksOf(one, Fight.Stoned) == 0, "Orte: auf dem Weg zu Mengdu ist man ein Ziel für Steine, davor nicht");
        first = At(18200, 5400); // 1.8 m beside the one on whom it falls
        // A little less of it each, like every blow. The second one has his own stone a moment later, that may have come as well
        bool struck = await Until(() => Hit(other));
        double lost = 1 - fight.LifeOf(other);
        Expect(struck && (lost is > 0.04 and < 0.051 or > 0.08 and < 0.101), $"Orte: der Stein nimmt ein Zwanzigstel des Lebens ({lost:0.000})");
        Expect(await Until(() => Hit(one)) && soldier.Hp == soldier.MaxHp && boss.Attackers.Count == 0, "Orte: auch wer daneben steht, aber keinen Gegner, und mit Mengdu beginnt kein Kampf");
        bool lies; lock (said) lies = said.Any(m => m is [726L, other, ..]);
        Expect(lies, "Orte: und er wirft einen um");
        second = At(12467, -11102);
        Expect(await Until(() => fight.StacksOf(other, Fight.Stoned) == 0) && await Until(() => fight.StacksOf(one, Fight.Stoned) == 1), "Orte: bei Mengdu selbst fallen sie nicht mehr");
        fight.Slay(boss.Npc.Uid, one);
        Expect(await Until(() => fight.StacksOf(one, Fight.Stoned) == 0), "Orte: ist er besiegt, wirft keiner mehr");
        await end.CancelAsync();
        await running;
    }
}
