using System.Buffers.Binary;

namespace CloudriseReborn;

static partial class SelfTest
{
    // The client itself takes the player to the target, so here somebody has to as well.
    static readonly HashSet<int> Rushes = [1013021, 1013038, 1013042, 1021004, 1031023, 1063029, 1073011, 1083035, 1101001, 1101002, 1101003];

    // Their area lies around the player and is smaller than the distance the skill may be used from.
    static readonly HashSet<int> AroundPlayer = [1013017, 1013018, 1013019, 1013043, 1023031, 1063015, 1063040, 1063041, 1073015];

    // They hurt nobody on their own. Either their table has no damage (control, taunts, movement, marks), or they need something first.
    static readonly HashSet<int> Harmless =
    [
        1013032, 1013037, 1013058, 1013061, 1023041, 1023077, 1033018, 1033019, 1033060, 1053003, 1053060, 1063006, 1063032, 1063034, 1073070, 1083012, 1083515, 1093003, 1093020, 1093024, 1102001, 1103020, 1103057,
        1012009, 1012013, 1012019, 1013063, // a target that was thrown up, knocked down or pulled close
        1023014, 1023032, 1023048, 1023051, // phantoms or a shield
        1033014, 1033056, 1033063, 1033066, // swords in the field, a mark, a cast to interrupt
        1053048, 1063038, 1083024,          // a mark or a state
        1063013, 1063024,                   // puppets, which are not built
    ];

    /// <summary>Every attack of every class hurts what it is aimed at, from close up and from as far as it reaches, with the programs of the client.</summary>
    static async Task<bool> Spells()
    {
        if (Library.Open() is not { } library) { Console.WriteLine("Teil Zauber übersprungen, keine Programme"); return true; }
        const long pid = 1;
        async Task<(int Vocation, int Skill, double Way, double Lost)> Try(int v, int mastery, int skill, double way, Combat.SkillHits hits)
        {
            Place at = new(5, 0, 0, 0, 0), there = Rushes.Contains(skill) ? at with { X = way - 100 } : at;
            long arrives = long.MaxValue;
            var purse = new Resources(v, mastery == 2);
            purse.Fill();
            var fight = new Fight((_, _, _, _) => { }, (_, _, _) => { }, (_, _) => { }, id => id != pid ? null : Environment.TickCount64 < arrives ? at : there, (_, _, _) => { }, _ => new Stats(v, Levels.Last, []), _ => purse, (_, _, _) => { }, (_, _, _) => { }, _ => [pid]) { AimOf = _ => 5_000_950, OtherRules = new() { Attack = false, Stroll = false } };
            fight.UsePrograms(true, library, Environment.GetEnvironmentVariable("SPELL") == $"{skill}" && way == Math.Max(150, hits.Range * 0.95));
            var chosen = new LuaTable().Set((long)Combat.Mastery, (long)mastery - 1);
            fight.Know(pid, new("T", v, mastery - 1, 100, 0, new Dictionary<long, int>(), new LuaTable(), new Dictionary<(int, bool), int>()));
            fight.Learn(pid, new Perks(Combat.PassivesOf(v, chosen)));
            var enemy = fight.Add(new(615, 5_000_950, (float)way, 0, 0, 180, []) { Size = 1e9, Dummy = true }, 5);
            // A post to practise on stays where it is and counts what hits it.
            using var stop = new CancellationTokenSource();
            var running = fight.Run(stop.Token);
            var body = new byte[60];
            BinaryPrimitives.WriteInt32LittleEndian(body, skill);
            BinaryPrimitives.WriteInt64LittleEndian(body.AsSpan(4), enemy.Npc.Uid);
            // Like the real client, which sends its own place as long as nobody chose one: 4014 of 4014 casts in the log of 2026-12-30.
            arrives = Environment.TickCount64 + 50;
            fight.Cast(pid, at, new(skill, enemy.Npc.Uid, body));
            for (int i = 0; i < 80 && !enemy.Practised.ContainsKey(pid); i++)
            {
                await Task.Delay(100);
                if (i == 15) fight.Release(pid);
            }
            double lost = enemy.Practised.TryGetValue(pid, out var p) ? p.Damage : 0;
            stop.Cancel();
            await running;
            fight.UsePrograms(false);
            return (v, skill, way, lost);
        }
        var all = new List<(int Vocation, int Mastery, int Skill, double Way, Combat.SkillHits Hits)>();
        for (int v = 0; v < 10; v++)
            for (int m = 1; m <= 2; m++)
                if (Combat.HasMastery(v, m))
                    foreach (var s in Combat.AllOf(v).Where(s => !s.Passive && (s.Mastery == m || s.Mastery == 0 && m == 1)).DistinctBy(s => s.Id))
                        if ((Environment.GetEnvironmentVariable("SPELL") ?? $"{s.Id}") == $"{s.Id}" && Combat.HitsOf(s.Id) is { } hits && hits.Hits.Any(h => h.Ratio > 0))
                            foreach (double way in new[] { 150, Math.Max(150, hits.Range * 0.5), Math.Max(150, hits.Range * 0.95) }.Distinct()) all.Add((v, m, s.Id, way, hits));
        var got = await Task.WhenAll(all.Select(a => Task.Run(() => Try(a.Vocation, a.Mastery, a.Skill, a.Way, a.Hits))));
        // With hundreds of fights at once a blow can come after its moment. Whoever has missed tries again alone.
        foreach (var (i, a) in all.Index()) if (got[i].Lost <= 0 && !Harmless.Contains(a.Skill) && !(AroundPlayer.Contains(a.Skill) && a.Way > 150)) got[i] = await Try(a.Vocation, a.Mastery, a.Skill, a.Way, a.Hits);
        var missed = got.Where(g => g.Lost <= 0 && !Harmless.Contains(g.Skill) && !(AroundPlayer.Contains(g.Skill) && g.Way > 150))
            .GroupBy(g => (g.Vocation, g.Skill)).OrderBy(g => g.Key).Select(g => $"class {g.Key.Vocation} {g.Key.Skill} from {string.Join(", ", g.Select(x => $"{x.Way:0}"))}").ToArray();
        bool ok = got.Length > 700 && missed.Length == 0;
        Console.WriteLine($"{(ok ? "ok  " : "FEHL")} {got.Length} attacks of all classes hurt their target up to their full distance{(ok ? "" : ", but not " + string.Join("; ", missed))}");
        return ok;
    }
}
