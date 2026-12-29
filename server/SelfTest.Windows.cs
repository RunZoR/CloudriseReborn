namespace CloudriseReborn;

/// <summary>Buttons of the windows (467), gestures and rock-paper-scissors with two players.</summary>
static partial class SelfTest
{
    /// <summary>Both stand close to each other and see one another.</summary>
    static async Task Gesturing(Peer a, Peer b, long pidA, long pidB)
    {
        static Task Say(Peer p, params object?[] m) => p.Send(0xFF, Pickle.Pack(m));
        static async Task<object?[]> Get(Peer p, long id, Func<object?[], bool>? which = null)
        {
            while (true) if (await p.Next() is var f && p.LastType == 0 && Pickle.Unpack(f) is var m && Equals(m[0], id) && which?.Invoke(m) != false) return m;
        }
        // Everything up to the answer to a clock message
        static async Task<List<object?[]>> Until(Peer p)
        {
            var said = new List<object?[]>();
            await p.Send(World.ClientTimeSync, new byte[13]);
            while (true)
            {
                var f = await p.Next();
                if (p.LastType == World.TimeSync) return said;
                if (p.LastType == 0) said.Add(Pickle.Unpack(f));
            }
        }
        static bool Is(object?[] m, long pid, int act) => m is [567L, long who, ..] && who == pid && Equals(m[10], (long)Gestures.Buff) && ((LuaTable)m[3]!)["EmotionAct.dwEmotionActTID"] is long n && n == act;
        static Task<object?[]> Acts(Peer p, long pid, int act) => Get(p, 567, m => Is(m, pid, act));
        static Task<object?[]> Ends(Peer p, object?[] begun) => Get(p, 612, m => Equals(m[2], begun[11]));
        static bool Calls(object?[] m, string function) => m is [714L, "QuickAction", string f, ..] && f == function;

        Expect(Gestures.Own.Count == 30 && Gestures.Own[1431] is { Act: 1, Time: 1500, Stops: false } && Gestures.Own[1438] is { Act: 8, Time: 0, Stops: true }
            && Gestures.Own[Gestures.GuessId].Act == Gestures.Waiting && !Gestures.Own.ContainsKey(86) && !Gestures.Own.ContainsKey(1228), $"{Gestures.Own.Count} Gesten aus den Daten, freizuschaltende und unklare fehlen");
        await Say(a, 85, 1431);
        var smile = await Acts(b, pidA, 1);
        Expect(smile[6] is true && ((LuaTable)smile[3]!)["EmotionAct.qwStartTimeMS"] is > 1_700_000_000_000L && (await Acts(a, pidA, 1))[11] is long, "Geste: beide sehen sie");
        await Ends(b, smile);
        Expect(true, "Geste: endet nach ihrer Zeit");
        await Say(a, 85, 1438);
        var sits = await Acts(b, pidA, 8);
        await Task.Delay(400);
        await Say(a, 85, 1438);
        await Ends(b, sits);
        Expect(true, "Geste: Hinsetzen dauert an, bis man es noch einmal wählt");
        await Task.Delay(400);
        await Say(a, 85, Gestures.MapId); // the key of the map
        var reads = await Acts(b, pidA, Gestures.Map);
        await Task.Delay(400);
        await Say(a, 85, Gestures.MapId);
        await Ends(b, reads);
        Expect(true, "Geste: die Karte bleibt in den Händen, bis ihr Fenster zugeht");

        var at = Travel.Command($"!npc {Shops.On(3).First(m => m.Shop == 3).Item1.Tid}", 3)!; // where both stand
        Task Go(int x) => Say(b, 97, new LuaTable().Set("x", at.X + x).Set("y", at.Y).Set("z", at.Z));
        await Say(b, 85, 1438);
        sits = await Acts(a, pidB, 8);
        await Go(400);
        await Ends(a, sits);
        Expect(true, "Geste: Laufen beendet das Sitzen");

        const string Script = "scripts/emotionaction/finger_guess.lua", Choice = "EmotionChooseResponse";
        await Until(b);
        foreach (object?[] bad in (object?[][])[[467], [467, 1, 2], [467, "scripts/common/player.lua"], [467, "scripts/none.lua", "Nothing", 1], [467, Script, Choice], [467, Script, Choice, "x", 30],
            [467, Script, Choice, pidA, 33], [467, Script, Choice, pidA, 30], [467, Script, Choice, pidB, 30], [467, "scripts/common/player.lua", "OnPlayerClickReviveButton", new LuaTable().Set("nReviveType", 1)],
            [467, "scripts/common/player.lua", "OnPlayerClickReviveButton", "1"], [85, 86], [85, 1228], [85, 1439], [85, -1], [85, 1L << 40], [85, "1431"], [159], [159, 1, "x"], [159, 2, pidA]])
            await Say(b, bad);
        var said = await Until(b);
        Expect(!said.Any(m => m[0] is 567L or 612L or 714L or 772L) && !(await Until(a)).Any(m => m[0] is 567L or 656L or 714L), "Fensterknöpfe: unbekannte, falsche und unpassende bewirken nichts");

        await Say(a, 85, Gestures.GuessId);
        Expect((await Get(a, World.ChatMessage))[3] is string hint && hint.Contains("target"), "Schere, Stein, Papier: ohne Ziel kommt ein Hinweis");
        await Say(a, 159, 1, pidB);
        await Task.Delay(400);
        await Say(a, 85, Gestures.GuessId);
        var box = (LuaTable)((LuaTable)(await Get(b, 656))[1]!).Array[0]!;
        Expect(box["tag"] is "finger_guess" && Equals(((LuaTable)box["pinfo"]!).Array[0], pidA) && Equals((await Get(a, 714, m => Calls(m, "OpenFingerGuess")))[3], pidB), "Schere, Stein, Papier: Einladung kommt an, das Fenster öffnet sich");
        await Say(b, 467, Script, Choice, pidA, Gestures.Rock);
        Expect((await Acts(a, pidB, Gestures.Waiting))[3] is LuaTable waits && Equals(waits["EmotionAct.qwTargetUID"], pidA), "Schere, Stein, Papier: der andere hat gewählt und wartet");
        static bool Result(object?[] m) => m is [378L, 69L, ..];
        Expect(!(await Until(b)).Any(Result), "rock-paper-scissors: no result before both have chosen");
        await Say(a, 467, Script, Choice, pidB, Gestures.Paper);
        var results = new List<string>();
        foreach (var p in (Peer[])[a, b])
        {
            var seen = new List<object?[]>();
            while (!(seen.Any(m => Is(m, pidA, Gestures.Paper)) && seen.Any(m => Is(m, pidB, Gestures.Rock)) && seen.Any(m => Calls(m, "CloseFingerGuess")) && seen.Any(Result)))
                if (await p.Next() is var f && p.LastType == 0) seen.Add(Pickle.Unpack(f));
            seen.AddRange(await Until(p));
            results.AddRange(seen.Where(Result).Select(m => (string)m[3]!));
        }
        var parts = results[0].Split(" (Paper) - ");
        Expect(results.Count == 2 && results[0] == results[1] && parts.Length == 2 && parts[0].Length > 0 && parts[1].EndsWith($" (Rock): {parts[0]} wins!"),
            $"rock-paper-scissors: both read once who has won: {results[0]}");
        int[] all = [Gestures.Paper, Gestures.Scissors, Gestures.Rock];
        Expect(all.All(x => all.Count(y => Gestures.Beats(x, y)) == 1 && !Gestures.Beats(x, x) && Gestures.Outcome("A", x, "B", x).EndsWith("It's a draw!"))
            && Gestures.Outcome("A", Gestures.Paper, "B", Gestures.Scissors) == "A (Paper) - B (Scissors): B wins!" && Gestures.Beats(Gestures.Rock, Gestures.Scissors),
            "rock-paper-scissors: each choice beats exactly one other, the same twice is a draw");
        Expect(true, "Schere, Stein, Papier: beide zeigen ihre Wahl, die Fenster schließen sich");

        await Say(b, 159, 1, pidA);
        await Task.Delay(1700);
        await Say(b, 85, Gestures.GuessId);
        box = (LuaTable)((LuaTable)(await Get(a, 656))[1]!).Array[0]!;
        await Go(500);
        Expect(Equals((await Get(a, 569))[1], box["msg_id"]) && (await Get(b, 714, m => Calls(m, "CloseFingerGuess"))).Length == 3, "Schere, Stein, Papier: Weglaufen zieht die Einladung zurück");
        await Until(a);
        await Say(a, 467, Script, Choice, pidB, Gestures.Paper);
        await Task.Delay(400);
        await Say(b, 85, Gestures.GuessId);
        Expect(!(await Until(a)).Any(m => m[0] is 567L or 656L) && (await Until(b)).Any(m => m[0] is 378L), "Schere, Stein, Papier: keine Wahl ohne Einladung, keine zweite Einladung sofort danach");
    }
}
