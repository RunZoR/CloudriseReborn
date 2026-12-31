namespace CloudriseReborn;

/// <summary>Achievements: what counts for which, how parts add up, and what the client hears.</summary>
static partial class SelfTest
{
    static void DeedRules()
    {
        if (Achievements.All.Count == 0) { Program.Log("Achievements: this export has none"); return; }
        var all = Achievements.All;
        Expect(all.Count > 1500 && all.Values.Count(d => d is { Shown: true, Keys.Length: > 0 }) > 350 && all.Values.All(d => d.Total > 0), "Erfolge: die Liste des Spiels ist da");
        var gone = all.Values.SelectMany(d => d.Parts).Where(p => !all.ContainsKey(p)).ToArray();
        Expect(gone.Length < 30, $"Erfolge: Teile gibt es ({gone.Length} fehlen: {string.Join(", ", gone.Take(9))})");

        // 1 and 2 ask for the levels 10 and 20, both look at the same hidden counter
        var s = new Achievements.State(1);
        Expect(s.Reach(Achievements.Level, 9) is { Done: [1] } news && news.Moved.IsSupersetOf([1, 2, Achievements.LevelsGained]) && s.Has(1) && !s.Has(2) && s.NowOf(2) == 9 && s.Points == all[1].Points, "Erfolge: Stufe 10 ist einer, der nächste ist unterwegs");
        Expect(s.Reach(Achievements.Level, 9) is null && s.Reach(Achievements.Level, 4) is null, "Erfolge: nichts geht zurück");

        // A boss in a plain sentence: which one it is comes from the dungeons
        Expect(s.Reach(Achievements.Boss(1010, 1, 197), 1) is { Done: [862] } && s.Reach(Achievements.Boss(1010, 1, 197), 1) is null, "Erfolge: ein Boss in seinem Dungeon, einmal");
        var fights = all.Where(d => d.Value.Keys.Any(k => k.StartsWith("fight ", StringComparison.Ordinal))).Select(d => d.Key).ToHashSet();
        var found = (from d in Dungeons.All from mode in d.Value.Modes.Keys from stop in d.Value.Stops.Concat(d.Value.Finale(mode) is { } end ? [end] : []) from b in stop.Bosses from id in Achievements.For(Achievements.Boss(d.Key, mode, b.Tid)) select id).ToHashSet();
        Program.Log($"Achievements: {found.Count} of {fights.Count} bosses named in a sentence are known, not those of {string.Join(", ", fights.Except(found).Take(40))}");
        Expect(found.Count > 90, "Erfolge: die meisten Bosse, die ein Satz nennt, gibt es hier");

        // Ten times of something, and a whole that is done with its last part
        long gathered = Achievements.For(Achievements.Gathering).Min(id => all.Where(w => w.Value.Parts.Contains(id)).Min(w => w.Value.Total));
        for (int i = 1; i < gathered; i++) s.Count(Achievements.Gathering);
        Expect(s.Count(Achievements.Gathering) is { Done.Count: 1 }, $"Erfolge: beim {gathered}. Sammeln");
        var (whole, parts) = all.Where(d => d.Value is { Whole: true, Parts.Length: > 1 } && d.Value.IsFor(1) && d.Value.Total == d.Value.Parts.Length && d.Value.Parts.All(p => all.GetValueOrDefault(p) is { Keys.Length: > 0, Total: 1 } one && one.IsFor(1) && one.Keys[0].StartsWith("quest ", StringComparison.Ordinal)))
            .Select(d => (d.Key, d.Value.Parts)).First();
        foreach (int part in parts[..^1]) s.Reach(all[part].Keys[0], 1);
        Expect(!s.Has(whole) && s.NowOf(whole) == parts.Length - 1 && s.Reach(all[parts[^1]].Keys[0], 1)!.Done.Contains(whole), $"Erfolge: {whole} ist fertig, wenn alle seine Teile es sind");

        // Around a named part of a map, not anywhere on it
        var (corner, spot) = all.Where(d => d.Value is { Spot: not null, Keys.Length: 1 } && d.Value.IsFor(1)).Select(d => (d.Key, d.Value)).First();
        int map = int.Parse(spot.Keys[0].Split(' ')[1]);
        s.Walk(map, spot.Spot![0] + 90_000, spot.Spot[1]);
        Expect(!s.Has(corner) && s.Walk(map, spot.Spot[0] + 1000, spot.Spot[1])?.Done.Contains(corner) == true, "Erfolge: ein Ort zählt, wenn man dort ist");

        // Another class has others, and all of it is kept
        var strange = all.Where(d => d.Value.Keys.Length == 1 && !d.Value.IsFor(1)).Select(d => d.Value.Keys[0]).FirstOrDefault(k => Achievements.For(k).All(id => !all[id].IsFor(1)));
        Expect(strange is null || s.Reach(strange, 1) is null, "Erfolge: einer anderen Klasse zählen nicht");
        var kept = Achievements.State.From(new LuaTable().Set(Achievements.Key, s.Save()), 1);
        Expect(kept.Points == s.Points && kept.NowOf(2) == 9 && kept.Has(862) && kept.Table().Hash.Count == s.Table().Hash.Count && kept.Table([862])[862L] is LuaTable one && one["now"] is 1L && one["time"] is long, "Erfolge: gespeichert und für das Spiel");
    }

    /// <summary>The first word on the world channel is one, which is easy to do over a connection.</summary>
    static async Task Achieved(Peer a, long pidA, Func<Peer, object?[], Task<(List<object?[]> Said, List<byte[]> Frames)>> send)
    {
        if (Achievements.For(Achievements.WorldChannel) is not [var first, ..]) return;
        a.WithDeeds = true;
        var (said, frames) = await send(a, [115, 5, "Hallo Welt"]);
        Expect(said.Where(m => Equals(m[0], (long)Achievements.Told)).ToArray() is [[_, LuaTable news, true]] && news[(long)first] is LuaTable done && done["now"] is 1L && done["time"] is long at && Math.Abs(at - DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()) < 60_000,
            "Erfolge: das Spiel hört davon (339)");
        Expect(frames.Any(f => f.AsSpan().StartsWith(World.Renown(pidA, 0).AsSpan(0, 8)) && f.Length == World.Renown(pidA, Achievements.All[first].Points).Length), "Erfolge: und von den Punkten");
        Expect((await send(a, [115, 5, "Noch einmal"])).Said.All(m => !Equals(m[0], (long)Achievements.Told)), "Erfolge: nur beim ersten Mal");
        a.WithDeeds = false;
    }
}
