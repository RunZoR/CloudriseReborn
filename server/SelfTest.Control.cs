using System.Buffers.Binary;

namespace CloudriseReborn;

/// <summary>What takes the control from somebody: stuns, hard blows, pushes, being lifted, thrown down or away, and what makes immune to it. Only with rows of tables, made up for this.</summary>
static partial class SelfTest
{
    static async Task ControlPart(CancellationToken stop)
    {
        // The areas as the client reckons them, with half a body of 25
        var here = new Place(5, 0, 0, 0, 0);
        Expect(Fight.Covers(here, 520, 0, 0, 6, 500, 300, body: 25) && !Fight.Covers(here, 530, 0, 0, 6, 500, 300, body: 25) && Fight.Covers(here, -280, 0, 0, 6, 500, 300, body: 25) && !Fight.Covers(here, 270, 0, 0, 6, 500, 300, body: 25),
            "Fläche: ein Ring trifft außen und innen bis zum Rand des Körpers, die Mitte nicht");
        Expect(Fight.Covers(here, 400, 0, 0, 8, 500, 300, 90, body: 25) && !Fight.Covers(here, -400, 0, 0, 8, 500, 300, 90, body: 25) && !Fight.Covers(here, 100, 0, 0, 8, 500, 300, 90, body: 25), "Fläche: ein Stück davon nur in seiner Richtung");
        Expect(Fight.Covers(here, 100, 60, 0, 7, 500, 0, body: 70) && !Fight.Covers(here, 100, 90, 0, 7, 500, 0, body: 70) && !Fight.Covers(here, 0, 0, 450, 2, 500, 0, high: 400) && Fight.Covers(here, 0, 0, -300, 2, 500, 0, low: -200),
            "Fläche: eine Linie, und die Höhe zählt mit der des Körpers");

        // The messages, byte by byte where the client reads them
        var to = here with { X = 300, Y = -40 };
        var shove = World.Shove(7, here, to, 2000, -5000, true);
        Expect(shove.Length == 75 && BinaryPrimitives.ReadInt64LittleEndian(shove.AsSpan(31)) == 300 && BinaryPrimitives.ReadInt16LittleEndian(shove.AsSpan(63)) == 2000 && BinaryPrimitives.ReadInt16LittleEndian(shove.AsSpan(65)) == -5000
            && BinaryPrimitives.ReadUInt16LittleEndian(shove.AsSpan(67)) == (1 | 4 | 8 | 0x20) && shove[69] == 2, "Stoß: Tempo, Bremse und Schalter der Nachricht");
        var fling = World.Fling(7, here with { Face = 90 }, to, 800, 300);
        Expect(fling.Length == 75 && BinaryPrimitives.ReadInt64LittleEndian(fling.AsSpan(39)) == -40 && BinaryPrimitives.ReadInt64LittleEndian(fling.AsSpan(55)) == 90 && BinaryPrimitives.ReadInt32LittleEndian(fling.AsSpan(63)) == 800
            && BinaryPrimitives.ReadInt32LittleEndian(fling.AsSpan(67)) == 300 && fling[71] == 3, "Wurf: wohin, wie lange und wie hoch");
        var drift = World.Drift(7, here, 190, 9, -80, 0, 1000);
        Expect(drift.Length == 53 && BinaryPrimitives.ReadInt16LittleEndian(drift.AsSpan(31)) == -170 && BinaryPrimitives.ReadInt64LittleEndian(drift.AsSpan(33)) == 9 && BinaryPrimitives.ReadInt16LittleEndian(drift.AsSpan(41)) == -80
            && BinaryPrimitives.ReadInt64LittleEndian(drift.AsSpan(45)) - BinaryPrimitives.ReadInt64LittleEndian(drift.AsSpan(9)) is >= 992 and <= 1016 && World.Halt(7, here).Length == 32, "Sog: Richtung, zu wem, wie stark und bis wann");
        Expect(Combat.Jolt.From(180) == "M" && Combat.Jolt.From(-90) == "L" && Combat.Jolt.From(45) == "R" && World.HitMessage(1, 2, 5, 3, 4, jolt: new(200, "L"), immune: true) is [_, _, _, true, _, _, _, _, _, _, _, _, 200, "L", ..], "Treffer: wie lange er zusammenzuckt und nach welcher Seite");

        ControlRules();

        const long pid = 82;
        var at = new Place(5, 1000, 0, 0, 180);
        var (sent, frames, own) = (new List<object?[]>(), new List<(long Uid, int Type, byte[] Frame)>(), new List<(int Type, byte[] Frame)>());
        var fight = new Fight((_, who, type, frame) => { lock (sent) frames.Add((who, type, frame)); }, (_, _, m) => { lock (sent) sent.Add(m); }, (_, _) => { }, id => id == pid ? at : null, (_, _, _) => { },
            _ => Stats.Bare, _ => null, (_, type, frame) => { lock (sent) own.Add((type, frame)); }, (_, _, _) => { }, _ => [pid]);
        var boss = fight.Add(new(990050, 990050, 0, 0, 0, 0, []) { Boss = true, Size = 1000, Level = Levels.Last }, 5);
        static Lua.Table Row(params (string Name, object? Value)[] all) { var t = new Lua.Table(); foreach (var (name, value) in all) t[name] = value; return t; }
        static Lua.Table Set(params (long Number, object? Value)[] all) { var t = new Lua.Table(); foreach (var (n, value) in all) t[n] = value; return t; }
        static Lua.Table Blow(params (string Name, object? Value)[] more) => Row([("effect_type", 1L), ("IFF", 1L), ("target_relation", 1L), ("target_require", 2L), ("range_type", 1L), ("ratio1", 0.01), ("resource", 1L), ("max_effected", 20L), ("threat_rate", 1L), .. more]);
        static Lua.Table Uses(long effect) => Row(("launch_time", 200L), ("ie_id", Lua.Table.Of(effect)), ("ie_time", Lua.Table.Of(0L)));
        Lua.Table? RowOf(string kind, int id) => (kind, id) switch
        {
            ("skill", >= 900430 and < 900450) => Uses(id + 100),
            ("effect", 900530) => Blow(("addition_result1", 13L), ("addition_params1", Set((1, 990101L), (2, 400L)))),
            ("effect", 900531) => Blow(("addition_result1", 1L), ("addition_params1", Set((1, 300L), (2, 0.3), (3, "绝对")))),
            ("effect", 900532) => Blow(("addition_result1", 1L), ("addition_params1", Set((1, -400L), (2, 2000L), (3, "相对")))),
            ("effect", 900533) => Blow(("action_state", 1L), ("action_state_params", Set((1, 0L)))),
            ("effect", 900534) => Blow(("action_state", 2L), ("action_state_params", Set((1, 300L), (2, 1L)))),
            ("effect", 900535) => Blow(("action_state", 3L), ("action_state_params", Set((1, 600L), (2, 250L), (3, 300L), (4, 200L)))),
            ("effect", 900536) => Blow(("heavy_hit", 300L), ("hit_angle", 90L), ("max_heavy_hitted", 1L)),
            ("effect", 900537) => Blow(("addition_result1", 17L), ("addition_params1", Set((1, 1000L), (2, 80L)))),
            ("effect", 900538) => Blow(),
            ("effect", 900540) => Blow(("ratio1", 50.0)),
            ("effect", 900539) => Blow(("addition_result1", 13L), ("addition_params1", Set((1, 990102L), (2, 5000L)))),
            ("buff", 990101) => Row(("duration", 1000L), ("max_stack", 1L), ("crowd_controls", 2L), ("crowd_control_level", 1L), ("sync_type", 3L)),
            ("buff", 990102) => Row(("duration", 1000L), ("max_stack", 1L), ("crowd_controls", 512L), ("sync_type", 3L)),
            ("buff", 990103) => Row(("duration", 1000L), ("max_stack", 1L), ("sync_type", 3L), ("duration_effects_type1", 10L), ("duration_effects_type2", 9L)),
            _ => null,
        };
        Expect(fight.UsePrograms(false, new Library(_ => null, RowOf), enemies: true), "Kontrolle: auch ohne ein einziges Programm gelten die Zeilen der Effekte");
        async Task<bool> Until(Func<bool> done, int ms = 3000) { for (int i = 0; i < ms / 10 && !done(); i++) await Task.Delay(10, stop); return done(); }
        bool Told(Func<object?[], bool> what) { lock (sent) return sent.Any(what); }
        bool Pose(long how) => Told(m => m is [726L, long who, long what, Float4, ..] && who == pid && what == how);
        // Properties as the clients get them
        bool Shown(int property, long value, long who = pid) { lock (sent) return frames.Any(f => f.Type == World.SyncUpdate && f.Uid == who && Holds(f.Frame, property, value)); }
        bool Reels(int property, bool on, long who = pid) { lock (sent) return frames.Any(f => f.Type == World.SyncUpdate && f.Uid == who && f.Frame.AsSpan().SequenceEqual(World.Reels(who, property, on))); }
        object?[][] Own() { lock (sent) return [.. own.Where(o => o.Type == World.ScriptFrame).Select(o => Pickle.Unpack(o.Frame))]; }
        void Use(int skill) { lock (sent) { sent.Clear(); frames.Clear(); own.Clear(); } fight.Let(pid, skill); }

        // Whoever is kept gets the whole health back instead of falling
        async Task<bool> Beaten(Func<bool> done) { for (int i = 0; i < 40 && !done(); i++) { Use(900440); await Task.Delay(260, stop); } return done(); }
        fight.Keep(pid, true);
        Expect(await Beaten(() => fight.KeptOf(pid) > 0) && fight.DeathOf(pid) is null && fight.LifeOf(pid) > 0.5, "Kontrolle: wer nicht fallen kann, hat statt dessen wieder alles Leben");
        fight.Keep(pid, false);
        Expect(await Beaten(() => fight.DeathOf(pid) is not null) && fight.KeptOf(pid) is null && fight.Rise(pid), "Kontrolle: ohne das fällt er");
        fight.Restore(pid);

        Use(900430);
        Expect(await Until(() => Shown(254, 1) && Shown(262, 1)), "Kontrolle: betäubt, der Client bekommt die Sterne (262) und dass er nichts mehr kann (254)");
        lock (sent) Expect(own.Any(o => o.Type == World.MoveStop) && sent.Any(m => m is [694L, long who, 2L] && who == pid), "Kontrolle: er bleibt stehen, und was er gerade tat, ist abgebrochen");
        Expect(await Until(() => Shown(254, 0) && Shown(262, 0)), "Kontrolle: danach ist er wieder frei");

        Use(900431);
        Expect(await Until(() => { lock (sent) return own.Any(o => o.Type == World.MoveToPosition); }), "Stoß: sein eigener Client bewegt ihn");
        byte[] push;
        lock (sent) push = own.Last(o => o.Type == World.MoveToPosition).Frame;
        Expect(BinaryPrimitives.ReadInt64LittleEndian(push) == pid && BinaryPrimitives.ReadInt64LittleEndian(push.AsSpan(31)) == 1300 && BinaryPrimitives.ReadInt16LittleEndian(push.AsSpan(63)) == 2000 && Reels(277, true) && fight.IsCarried(pid),
            "Stoß: drei Meter vom Boss weg in 0,3 Sekunden, erst doppelt so schnell und dann langsamer, und der Server hält ihn nicht für einen Schummler");
        Expect(await Until(() => Reels(277, false)), "Stoß: danach kann er wieder laufen");
        Use(900432);
        Expect(await Until(() => { lock (sent) return own.Any(o => o.Type == World.MoveToPosition && BinaryPrimitives.ReadInt64LittleEndian(o.Frame.AsSpan(31)) == 400); }), "Stoß: heranziehen bis auf vier Meter");
        fight.Calmly(pid);

        Use(900433);
        Expect(await Until(() => Pose(1)) && await Until(() => Pose(2)) && Own().Any(m => m is [622L, 1L, "", 7L, 3683L, false]), "Wurf: er wird hochgehoben und schwebt, und der Client zeigt die Maustasten");
        Expect(Told(m => m is [726L, _, 1L, Float4 { Z: > 249 and < 251 }, ..]), "Wurf: zweieinhalb Meter über dem Boden");
        fight.Freed(pid);
        bool cheated = Pose(0);
        await Task.Delay(1000, stop);
        for (int i = 0; i < 60 && !Pose(0); i++) { fight.Freed(pid); if (!Pose(0)) await Task.Delay(50, stop); } // it begins later on a busy computer
        lock (sent) Expect(!cheated && Pose(0) && frames.Any(f => f.Type == World.MoveCombat && f.Uid == pid && new World.Cast(0, 0, f.Frame[31..]) is not null && BinaryPrimitives.ReadInt32LittleEndian(f.Frame.AsSpan(31)) == 1000045), "Wurf: links und rechts im Wechsel, und er rollt sich frei");
        Expect(Own().Any(m => m is [377L, 1L]), "Wurf: die Maustasten verschwinden");

        Use(900434);
        Expect(await Until(() => Pose(5)) && Own().Any(m => m is [622L, 4L]) && await Until(() => Pose(6)) && await Until(() => Pose(0)), "Wurf: zu Boden, da hilft nichts, dann steht er wieder auf");
        Use(900435);
        Expect(await Until(() => { lock (sent) return own.Any(o => o.Type == World.MoveJump && BinaryPrimitives.ReadInt64LittleEndian(o.Frame.AsSpan(31)) == 1600 && BinaryPrimitives.ReadInt32LittleEndian(o.Frame.AsSpan(63)) == 300); }) && Pose(7),
            "Wurf: weggeschleudert, sechs Meter weit");
        Expect(await Until(() => Pose(5)) && await Until(() => Pose(0)), "Wurf: dort liegt er und steht auf");

        Use(900436);
        Expect(await Until(() => Told(m => m is [World.CombatResult, _, long who, ..] && who == pid && Convert.ToInt32(m[12]) == 300 && m[13] is "R")) && Reels(276, true) && await Until(() => Reels(276, false)), "Harter Schlag: er zuckt zusammen, so lange und nach der Seite, wie es die Tabelle sagt");
        Use(900437);
        Expect(await Until(() => { lock (sent) return own.Any(o => o.Type == World.MovePassive && BinaryPrimitives.ReadInt64LittleEndian(o.Frame.AsSpan(33)) == boss.Npc.Uid && BinaryPrimitives.ReadInt16LittleEndian(o.Frame.AsSpan(41)) == 80); }), "Sog: der Boss zieht ihn an, er kann dagegen anlaufen");

        Use(900439);
        Expect(await Until(() => Shown(270, 1)), "Schlaf: er schläft");
        Use(900438);
        Expect(await Until(() => Shown(270, 0)), "Schlaf: der nächste Schlag weckt ihn");

        // Nothing hurts him, nothing stops him
        fight.GiveKnown(pid, 990103);
        Use(900430);
        Expect(await Until(() => Told(m => m is [World.CombatResult, _, long who, true, ..] && who == pid && Convert.ToDouble(m[7]) == 0)) && !Shown(254, 1), "Unverwundbar: der Treffer zeigt nur ein Wort, und nichts hält ihn");
        boss.Attackers.Clear();

        // An ordinary enemy is stunned, pushed and lifted like a player. A boss is not.
        var wolf = fight.Add(new(990051, 990051, 500, 0, 0, 0, []) { Level = 60, Size = 50 }, 5);
        lock (sent) { sent.Clear(); frames.Clear(); }
        fight.Knock(wolf.Npc.Uid, at, 1);
        Expect(await Until(() => Told(m => m is [726L, long who, 2L, ..] && who == wolf.Npc.Uid)) && wolf.NextAct > Environment.TickCount64 + 2000, "Gegner: ein gewöhnlicher schwebt und greift so lange nicht an");
        fight.Knock(boss.Npc.Uid, at, 1);
        await Task.Delay(50, stop);
        Expect(!Told(m => m is [726L, long who, ..] && who == boss.Npc.Uid), "Gegner: einen Boss wirft nichts um");
        fight.UsePrograms(false);

        static bool Holds(byte[] frame, int property, long value)
        {
            // The block after the number: each property is its kind and number in 16 bits, and here all of them are small whole numbers
            for (int i = 8; i + 2 <= frame.Length;)
            {
                int head = BinaryPrimitives.ReadUInt16LittleEndian(frame.AsSpan(i)), kind = head >> 12, size = kind switch { 1 or 2 => 0, 3 => 1, 4 => 2, 5 => 4, 6 or 7 => 8, _ => -1 };
                if (size < 0 || i + 2 + size > frame.Length) return false;
                if ((head & 0xFFF) == property) return kind == 3 && (sbyte)frame[i + 2] == value;
                i += 2 + size;
            }
            return false;
        }
    }

    /// <summary>How one buff meets another, and what makes immune.</summary>
    static void ControlRules()
    {
        void Known(int tid, Combat.Buff kind) => Combat.Learn(tid, kind);
        Combat.Buff Kind(int time = 1000, int stacks = 5, int control = 0, int meets = 0, bool keeps = false, string? group = null, int rank = 0, bool holds = false, int[]? unless = null, int grade = 1, params Combat.Change[] changes) =>
            new(time, stacks, control, true, changes, Meets: meets, Keeps: keeps, Group: group, Rank: rank, Holds: holds, Unless: unless, Grade: grade);
        Known(990120, Kind()); Known(990121, Kind(meets: 1)); Known(990122, Kind(meets: 2)); Known(990123, Kind(meets: 3)); Known(990124, Kind(meets: 4)); Known(990125, Kind(keeps: true));
        Known(990126, Kind(group: "x", rank: 1)); Known(990127, Kind(group: "x", rank: 2)); Known(990128, Kind(group: "y", holds: true)); Known(990129, Kind(group: "y", holds: true)); Known(990130, Kind(unless: [990120]));
        Known(990131, Kind(control: 2)); Known(990132, Kind(control: 2, grade: 2)); Known(990133, Kind(changes: new Combat.Change(Buffs.Unstoppable, 1, []))); Known(990134, Kind(changes: new Combat.Change("prop_combat_stun_immune_lv", 1, []))); Known(990135, Kind(control: 8));
        var held = new List<long>();
        var b = new Buffs((_, _) => { }) { Holds = held.Add };
        int Of(int tid) => b.AllOf(1).Count(x => x.Tid == tid);
        foreach (int tid in (int[])[990120, 990121, 990122, 990123]) { b.Give(1, tid, 1, 0, 7); b.Give(1, tid, 1, 0, 8); }
        Expect(Of(990120) == 2 && Of(990121) == 1 && b.Find(1, 990121)!.Stack == 2 && Of(990122) == 2 && Of(990123) == 1 && b.Find(1, 990123)!.From == 8, "Buffs: je Geber einer, einer für alle, jeder für sich, oder der neue statt des alten");
        b.Give(1, 990124, 1, 5000, 7);
        b.Give(1, 990124, 1, 1000, 8);
        bool stays = b.Find(1, 990124)!.From == 7;
        b.Give(1, 990124, 1, 9000, 8);
        Expect(stays && b.Find(1, 990124)!.From == 8, "Buffs: nur einer, der länger dauert, verdrängt den alten");
        b.Give(1, 990125, 1, 1000, 7);
        long ends = b.Find(1, 990125)!.Ends;
        b.Give(1, 990125, 1, 9000, 7);
        Expect(b.Find(1, 990125) is { Stack: 2 } more && more.Ends == ends, "Buffs: mehr davon, aber nicht länger");
        b.Give(1, 990127, 1, 0, 7);
        Expect(b.Give(1, 990126, 1, 0, 7) is null && Of(990127) == 1 && b.Give(1, 990128, 1, 0, 7) is not null && b.Give(1, 990129, 1, 0, 7) is null && b.Give(1, 990130, 1, 0, 7) is null, "Buffs: von einer Gruppe bleibt der stärkere, und manche vertragen sich nicht");
        b.Clear(1);
        b.Give(1, 990131, 1, 0, 7);
        Expect(held is [1L] && b.IsHelpless(1), "Kontrolle: wer betäubt wird, erfährt es");
        b.Give(1, 990133, 1, 0, 1);
        Expect(!b.IsHelpless(1) && b.Give(1, 990131, 1, 0, 7) is null && b.Give(1, 990132, 1, 0, 7) is not null, "Unaufhaltbar: es befreit ihn, und nur eine stärkere Betäubung hält ihn noch");
        b.Clear(1);
        b.Give(1, 990134, 1, 0, 1);
        Expect(b.Give(1, 990131, 1, 0, 7) is null && b.Give(1, 990135, 1, 0, 7) is not null, "Immun gegen Betäubung heißt nicht immun gegen Wurzeln");
        Expect(Buffs.EffectOf(10) is (Buffs.Invincible, 9) && Buffs.EffectOf(16) is (Buffs.Guard, 1) && Buffs.EffectOf(11) is null, "Buffs: was die Nummern ihrer dauernden Wirkungen bedeuten");
    }
}
