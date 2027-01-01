using System.Buffers.Binary;

namespace CloudriseReborn;

static partial class SelfTest
{
    // The client itself takes the player to the target, so here somebody has to as well.
    static readonly HashSet<int> Rushes = [1013021, 1013038, 1013042, 1021004, 1031023, 1063029, 1073011, 1083035, 1101001, 1101002, 1101003];

    // Their area lies around the player and is smaller than the distance the skill may be used from.
    static readonly HashSet<int> AroundPlayer = [1013017, 1013018, 1013019, 1013043, 1023031, 1063015, 1063040, 1063041, 1073015, 1033056, 1012009];

    // They hurt nobody. Their table has no damage (control, taunts, movement, marks), or only with a talent that is not chosen here (1033060, 1083515, 1103020).
    static readonly HashSet<int> Harmless =
    [
        1013032, 1013037, 1013058, 1013061, 1023041, 1023077, 1033019, 1033060, 1053003, 1053060, 1063006, 1063032, 1063034, 1073070, 1083012, 1083515, 1093003, 1093020, 1093024, 1102001, 1103020, 1103057,
        1012019,                            // throws the player and pulls enemies, its table has no damage
        1023014,                            // moves the player and leaves phantoms
        1063013,                            // its puppet protects, see Puppets
    ];

    // Skills that need another one first, which leaves something in the field or on the target.
    static readonly Dictionary<int, (int Before, int Effect, int Wait)> After = new()
    {
        [1012009] = (1013022, 840333, 0),     // throws up a boss whose shell is broken
        [1013063] = (1013058, 22160018, 0), // while the mark is still active
        [1023032] = (1023024, 12630058, 1100),
        [1023048] = (1023045, 12630046, 1100),
        [1023051] = (1023050, 6630151, 1100),
        [1033014] = (1033023, 4440055, 1500), // swords in the field
        [1033056] = (1033055, 630862, 1500),  // the mark of each blow
        [1033063] = (0, 12340009, 0),         // while the enemy casts
        [1033066] = (1033052, 12340011, 1000), // the mark
        [1053048] = (0, 420009, 0),           // with an orb
        [1063038] = (1063037, 6630068, 1500),
        [1083024] = (0, 12340088, 0),         // the mark of a lasting curse
    };

    /// <summary>Every attack of every class hurts what it is aimed at, from close up and from as far as it reaches, with the programs of the client.</summary>
    static async Task<bool> Spells()
    {
        if (Library.Open() is not { } library) { Console.WriteLine("Teil Zauber übersprungen, keine Programme"); return true; }

        const long pid = 1;
        var shoved = new SortedSet<int>(); // skills that have moved what cannot be moved
        async Task<(int Vocation, int Skill, double Way, bool Passed)> Try(int v, int mastery, int skill, double way, Combat.SkillHits hits)
        {
            Place at = new(5, 0, 0, 0, 0), there = Rushes.Contains(skill) ? at with { X = way - 100 } : at;
            long arrives = long.MaxValue;
            var purse = new Resources(v, mastery == 2);
            purse.Fill();
            // A delayed hit from the first cast must never satisfy the follow-up.
            bool combo = After.TryGetValue(skill, out var setup);
            bool followUp = false;
            void Observe(int scene, long from, object?[] m)
            {
                if (combo && m[0] is int and World.CombatResult && m[2] is 5_000_950L && m[18] is int effect && effect == setup.Effect && m[7] is double hp && hp < 0)
                    Volatile.Write(ref followUp, true);
            }
            var fight = new Fight((_, _, _, _) => { }, Observe, (_, _) => { }, id => id != pid ? null : Environment.TickCount64 < arrives ? at : there, (_, _, _) => { }, _ => new Stats(v, Levels.Last, []), _ => purse, (_, _, _) => { }, (_, _, _) => { }, _ => [pid]) { AimOf = _ => 5_000_950, OtherRules = new() { Attack = false, Stroll = false } };
            fight.UsePrograms(true, library, Environment.GetEnvironmentVariable("SPELL") == $"{skill}" && way == Math.Max(150, hits.Range * 0.95));
            var chosen = new LuaTable().Set((long)Combat.Mastery, (long)mastery - 1);
            fight.Know(pid, new("T", v, mastery - 1, 100, 0, new Dictionary<long, int>(), new LuaTable(), new Dictionary<(int, bool), int>()));
            // The swords of 1033014 come from a choice of its page, 1033023 leaves one for each point.
            fight.Learn(pid, new Perks([.. Combat.PassivesOf(v, chosen, new(Levels.Last, true, new HashSet<int>())), .. skill == 1033014 ? new[] { 1030026 } : []]));
            var enemy = fight.Add(new(615, 5_000_950, (float)way, 0, 0, 180, []) { Size = 1e9, Dummy = skill != 1012009 }, 5);
            enemy.ShellBroken = skill == 1012009;
            // A post to practise on stays where it is and counts what hits it. It cannot be thrown, so that needs a real enemy.
            using var stop = new CancellationTokenSource();
            var running = fight.Run(stop.Token);
            var body = new byte[49];
            if (skill == 1033018)
            {
                var table = Pickle.Pack(new LuaTable().Set("__dir", 1L));
                body = [.. body[..31], (byte)table.Length, 0, .. table, .. new byte[16]];
            }
            BinaryPrimitives.WriteInt32LittleEndian(body, skill);
            BinaryPrimitives.WriteInt64LittleEndian(body.AsSpan(4), enemy.Npc.Uid);
            if (skill == 1012013) fight.SetThrownTargetForTest(pid, enemy.Npc.Uid);
            else if (combo)
            {
                int before = setup.Before;
                var first = body.ToArray();
                BinaryPrimitives.WriteInt32LittleEndian(first, before);
                if (before != 0) fight.Cast(pid, at, new(before, enemy.Npc.Uid, first));
                if (skill == 1033063) (enemy.SingsUntil, enemy.Sings) = (Environment.TickCount64 + 5000, 1);
                if (skill == 1083024) fight.Bestow(enemy.Npc.Uid, pid, 1080013);
                if (skill == 1053048) for (int i = 0; i < 400 && !fight.HasMarkForTest(pid, pid, 1051002); i++) await Task.Delay(20);
                if (skill == 1013063)
                {
                    // The opener can still be waiting for its launch when many fights run together.
                    // Who cannot be taken along on the spear has a thing of the player's in his place (1010038).
                    for (int i = 0; i < 150 && !fight.HasMarkForTest(pid, enemy.Npc.Uid, 1011084); i++)
                        await Task.Delay(20);
                }
                else if (skill == 1012009) for (int i = 0; i < 150 && !fight.HasThrownForTest(pid); i++) await Task.Delay(20);
                else await Task.Delay(setup.Wait);
                if (skill == 1023051) fight.HurtForTest(pid, enemy.Npc.Uid, 10);
                purse.Fill();
            }
            // Like the real client, which sends its own place as long as nobody chose one: 4014 of 4014 casts in the log of 2026-12-30.
            arrives = Environment.TickCount64 + 50;
            fight.Cast(pid, at, new(skill, enemy.Npc.Uid, body));
            bool Passed() => skill == 1033018 ? fight.HasMarkerForTest(pid)
                : combo ? Volatile.Read(ref followUp)
                : enemy.Practised.TryGetValue(pid, out var hit) && hit.Damage > 0;
            for (int i = 0; i < 80 && !Passed(); i++)
            {
                await Task.Delay(100);
                if (i == 15) fight.Release(pid);
            }
            bool passed = Passed();
            if (enemy.Npc.Dummy && (Math.Abs(enemy.Npc.X - way) > 1 || Math.Abs(enemy.Npc.Y) > 1)) lock (shoved) shoved.Add(skill);
            stop.Cancel();
            await running;
            fight.UsePrograms(false);
            return (v, skill, way, passed);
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
        foreach (var (i, a) in all.Index())
            for (int again = 0; again < 3 && !got[i].Passed && !Harmless.Contains(a.Skill) && !(AroundPlayer.Contains(a.Skill) && a.Way > 150); again++)
                got[i] = await Try(a.Vocation, a.Mastery, a.Skill, a.Way, a.Hits);
        var missed = got.Where(g => !g.Passed && !Harmless.Contains(g.Skill) && !(AroundPlayer.Contains(g.Skill) && g.Way > 150))
            .GroupBy(g => (g.Vocation, g.Skill)).OrderBy(g => g.Key).Select(g => $"class {g.Key.Vocation} {g.Key.Skill} from {string.Join(", ", g.Select(x => $"{x.Way:0}"))}").ToArray();
        bool ok = got.Length > 700 && missed.Length == 0;
        Console.WriteLine($"{(ok ? "ok  " : "FEHL")} {got.Length} skill cases across all classes checked for hits or placement{(ok ? "" : ", but not " + string.Join("; ", missed))}");
        bool stays = shoved.Count == 0;
        Console.WriteLine($"{(stays ? "ok  " : "FEHL")} nothing moves a post or a boss{(stays ? "" : ", but " + string.Join(", ", shoved))}");
        return ok & stays & await Puppets(library) & await Animals(library) & await ClassPoints(library) & await Journeys(library);
    }

    /// <summary>
    /// The animals of the summoners stand beside their master for a while and use a skill of their own. The model comes from a buff they carry, so it must reach the clients.
    /// Those only get what is said about somebody they know, and they know the animal as one of its master.
    /// </summary>
    static async Task<bool> Animals(Library library)
    {
        const long pid = 1, foe = 5_000_952;
        async Task<bool> One(int skill, int thing, int carries, int casts, int gives)
        {
            Place at = new(5, 0, 0, 0, 0);
            var purse = new Resources(4, false);
            purse.Fill();
            var (said, frames, strangers) = (new List<object?[]>(), new List<(int Type, byte[] Frame)>(), 0);
            void Known(long whose) { if (whose is not (pid or foe)) Interlocked.Increment(ref strangers); }
            var fight = new Fight((_, whose, type, frame) => { Known(whose); lock (said) frames.Add((type, frame)); }, (_, whose, m) => { Known(whose); lock (said) said.Add(m); }, (_, _) => { }, id => id == pid ? at : null, (_, _, _) => { }, _ => Stats.Bare, _ => purse, (_, _, _) => { }, (_, _, _) => { }, _ => [pid]) { AimOf = _ => foe, OtherRules = new() { Attack = false, Stroll = false } };
            fight.UsePrograms(true, library);
            fight.Know(pid, new("T", 4, 0, 100, 0, new Dictionary<long, int>(), new LuaTable(), new Dictionary<(int, bool), int>()));
            fight.Learn(pid, new Perks(Combat.PassivesOf(4, new LuaTable().Set((long)Combat.Mastery, 0L))));
            var enemy = fight.Add(new(615, foe, 800, 0, 0, 180, []) { Size = 1e9, Dummy = true }, 5);
            enemy.Hp = 1e9;
            using var stop = new CancellationTokenSource();
            var running = fight.Run(stop.Token);
            var body = new byte[49];
            BinaryPrimitives.WriteInt32LittleEndian(body, skill);
            BinaryPrimitives.WriteInt64LittleEndian(body.AsSpan(4), foe);
            fight.Give(pid, 1051002); // the free place for one of them, which comes by itself after some seconds
            fight.Cast(pid, at, new(skill, foe, body));
            long came = 0;
            bool all = false;
            string missing = "";
            for (int i = 0; i < 1100 && !all; i++) // the pillar stands for 18 seconds
            {
                await Task.Delay(20);
                if (came == 0 && i % 50 == 49) { fight.Give(pid, 1051002); fight.Cast(pid, at, new(skill, foe, body)); } // under load its passives begin only now and take the place away
                lock (said)
                {
                    came = frames.Where(f => f.Type == World.SyncEnter && BinaryPrimitives.ReadInt32LittleEndian(f.Frame.AsSpan(10)) == thing).Select(f => BinaryPrimitives.ReadInt64LittleEndian(f.Frame)).FirstOrDefault();
                    bool model = said.Any(m => m[0] is 567 or 567L && Convert.ToInt64(m[1]) == came && Convert.ToInt64(m[10]) == carries && m[3] is LuaTable { } t && t["qwTargetUID"] is foe);
                    bool acts = frames.Any(f => f.Type == World.MoveCombat && BinaryPrimitives.ReadInt64LittleEndian(f.Frame) == came && BinaryPrimitives.ReadInt32LittleEndian(f.Frame.AsSpan(31)) == casts
                        && Pickle.Unpack(f.Frame.AsSpan(64, BinaryPrimitives.ReadUInt16LittleEndian(f.Frame.AsSpan(62))).ToArray()) is [LuaTable w] && w["nCastInterval"] is not null && w["__dir"] is not null);
                    bool marks = gives == 0 || said.Any(m => m[0] is 567 or 567L && Convert.ToInt64(m[1]) == foe && Convert.ToInt64(m[10]) == gives);
                    bool leaves = came != 0 && frames.Any(f => f.Type == World.SyncLeave && f.Frame.SequenceEqual(World.Leave([came])));
                    all = came != 0 && model && acts && marks && leaves;
                    missing = $"came {came != 0}, model {model}, acts {acts}, marks {marks}, leaves {leaves}";
                }
            }
            // Once it is gone nothing of it goes on: its buff has no end of its own and went on striking, and its master never got out of the fight
            int Strikes() { lock (said) return frames.Count(f => f.Type == World.MoveCombat && BinaryPrimitives.ReadInt64LittleEndian(f.Frame) == came); }
            int struck = Strikes();
            await Task.Delay(4000);
            int ghostly = Strikes() - struck;
            stop.Cancel();
            await running;
            fight.UsePrograms(false);
            bool ok = all && strangers == 0 && ghostly == 0;
            Console.WriteLine($"{(ok ? "ok  " : "FEHL")} Animals: {skill} {missing}, said about strangers {strangers}, strikes after it left {ghostly}");
            return ok;
        }
        return (await Task.WhenAll(One(1053003, 1050003, 1051031, 1054005, 1052035), One(1053001, 1050001, 1051029, 1054003, 0), One(1053002, 1050002, 1051030, 1054004, 0))).All(ok => ok);
    }

    /// <summary>The two puppets of class 5: one strikes the enemy it was called for, the other takes the blows meant for its master.</summary>
    static async Task<bool> Puppets(Library library)
    {

        const long pid = 1;
        const int called = 10000115;
        bool all = true;
        void Check(bool ok, string what) { all &= ok; Console.WriteLine($"{(ok ? "ok  " : "FEHL")} Puppets: {what}"); }
        async Task Play(int skill, bool chosen, Func<Fight, Enemy, List<object?[]>, List<(int Type, byte[] Frame)>, Task> then)
        {
            Place at = new(5, 0, 0, 0, 0);
            var purse = new Resources(5, false);
            purse.Fill();
            var (said, frames) = (new List<object?[]>(), new List<(int Type, byte[] Frame)>());
            var fight = new Fight((_, _, type, frame) => { lock (said) frames.Add((type, frame)); }, (_, _, m) => { lock (said) said.Add(m); }, (_, _) => { }, id => id == pid ? at : null, (_, _, _) => { }, _ => Stats.Bare, _ => purse, (_, _, _) => { }, (_, _, _) => { }, _ => [pid]) { AimOf = _ => 5_000_951, OtherRules = new() { Attack = false, Stroll = false } };
            fight.UsePrograms(true, library);
            fight.Know(pid, new("T", 5, 0, 100, 0, new Dictionary<long, int>(), new LuaTable(), new Dictionary<(int, bool), int>()));
            fight.Learn(pid, new Perks([.. Combat.PassivesOf(5, new LuaTable().Set((long)Combat.Mastery, 0L)).Where(p => p != 1627), .. chosen ? new[] { 1627 } : []]));
            var enemy = fight.Add(new(615, 5_000_951, 800, 0, 0, 180, []) { Size = 1e9 }, 5);
            enemy.Hp = 1e9;
            using var stop = new CancellationTokenSource();
            var running = fight.Run(stop.Token);
            var body = new byte[49];
            BinaryPrimitives.WriteInt32LittleEndian(body, skill);
            BinaryPrimitives.WriteInt64LittleEndian(body.AsSpan(4), enemy.Npc.Uid);
            fight.Cast(pid, at, new(skill, enemy.Npc.Uid, body));
            await then(fight, enemy, said, frames);
            stop.Cancel();
            await running;
            fight.UsePrograms(false);
        }
        static async Task<bool> Until(Func<bool> done, int ms) { for (int i = 0; i < ms / 20 && !done(); i++) await Task.Delay(20); return done(); }
        static long[] Came(List<object?[]> said, List<(int Type, byte[] Frame)> frames) { lock (said) return [.. frames.Where(f => f.Type == World.SyncEnter && BinaryPrimitives.ReadInt32LittleEndian(f.Frame.AsSpan(10)) == called).Select(f => BinaryPrimitives.ReadInt64LittleEndian(f.Frame))]; }
        static bool Gone(List<object?[]> said, List<(int Type, byte[] Frame)> frames, long uid) { lock (said) return frames.Any(f => f.Type == World.SyncLeave && f.Frame.SequenceEqual(World.Leave([uid]))); }
        // Who was hit how hard by which effect
        static (long To, double Lost, long Effect)[] Hits(List<object?[]> said) { lock (said) return [.. said.Where(m => m[0] is int and World.CombatResult).Select(m => (Convert.ToInt64(m[2]), -Convert.ToDouble(m[7]), Convert.ToInt64(m[18])))]; }

        await Task.WhenAll(Play(1063024, false, async (fight, enemy, said, frames) =>
        {
            bool struck = await Until(() => Hits(said).Count(h => h.Effect == 630662 && h.To == enemy.Npc.Uid && h.Lost > 0) >= 2, 6000);
            var came = Came(said, frames);
            Check(came.Length == 1, $"exactly one is called for an enemy: {came.Length}");
            Check(struck, "it strikes the enemy again and again");
            lock (said) Check(came.Length == 1 && said.Any(m => m[0] is 156 && m[1] is long who && who == came[0]), "the clients hear whom it is after");
            enemy.Hp = 1;
            Check(came.Length == 1 && await Until(() => Gone(said, frames, came[0]), 4000), "it goes when its enemy is dead");
        }), Play(1063013, true, async (fight, enemy, said, frames) =>
        {
            Check(await Until(() => Came(said, frames).Length > 0, 2000), "one is called for protection");
            var came = Came(said, frames);
            Check(came.Length == 1, $"exactly one: {came.Length}");
            if (came.Length == 0) return;
            await Task.Delay(600); // from 300 on it takes them, see buff 1060082
            fight.HurtForTest(pid, enemy.Npc.Uid, 10);
            Check(await Until(() => Hits(said).Any(h => h.To == came[0] && h.Lost > 0), 1000) && !Hits(said).Any(h => h.To == pid && h.Lost >= 1), "it takes the blow meant for its master");
            for (int i = 0; i < 60 && !Gone(said, frames, came[0]); i++) { fight.HurtForTest(pid, enemy.Npc.Uid, Stats.Bare.Health * 0.1); await Task.Delay(50); }
            Check(Gone(said, frames, came[0]), "it breaks when it has taken too much");
            await Task.Delay(100);
            fight.HurtForTest(pid, enemy.Npc.Uid, 10);
            Check(Hits(said).Any(h => h.To == pid && h.Lost >= 1), "afterwards its master is hurt again");
        }));
        return all;
    }
}
