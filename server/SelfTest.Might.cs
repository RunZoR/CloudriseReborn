namespace CloudriseReborn;

/// <summary>What buffs and passives make of the equipment, what the rows of effects say about a blow, whom effects are for, and breaking off a skill.</summary>
static partial class SelfTest
{
    static async Task Reckoning(CancellationToken stop)
    {
        // ((own + add) * (1 + rat) + eadd) * (1 + erat) * (1 + sys)
        static Func<string, double> Only(params (string Prop, double Value)[] all) => p => all.Where(x => x.Prop == p).Sum(x => x.Value);
        Expect(Might.Layers(Only(("prop_num_add_x", 10), ("prop_num_rat_x", 0.5), ("prop_num_eadd_x", 5), ("prop_num_erat_x", 0.1), ("prop_num_sys_x", 0.2)), 90, "x") is var all && Math.Abs(all - 155 * 1.1 * 1.2) < 1e-9
            && Might.Names.DistinctBy(n => n.Id).Count() == Might.Names.Count() && Might.Names.Contains((1857, "prop_num_eadd_cri")) && Might.Names.Contains((2039, "prop_num_erat_md")), "Kraft: jeder Wert hat seine Schichten");
        Stats Worn(int vocation, int way) => new(vocation, Levels.Last, [], new Dictionary<string, double> { ["prop_num_add_tech"] = 500, ["prop_num_add_str"] = 500, ["prop_num_add_spi"] = 500, ["prop_num_add_con_lv"] = 300 }, way: way);
        var (mage, fighter, healer) = (Worn(4, 0), Worn(0, 0), Worn(4, 1));
        var plain = mage.With(Only());
        Expect(plain.Attack == mage.Attack && plain.Critical == mage.Critical && plain.Mastery == mage.Mastery && plain.Healing == mage.Healing && plain.Focus > Might.UsualFocus && plain is { Dealt: 1, CriticalBonus: Might.UsualBonus, Evasion: 0 },
            $"Kraft: ohne Buffs zählt, was die Ausrüstung gibt ({plain}, {mage.Attack})");
        double Times(Stats s, params (string, double)[] buffs) => s.With(Only(buffs)).Attack / s.Attack;
        Expect(Math.Abs(Times(mage, ("prop_num_erat_md", 0.1), ("prop_num_erat_pd", 0.1)) - 1.1) < 0.001 && Times(mage, ("prop_num_erat_pd", 0.1)) == 1 && Math.Abs(Times(fighter, ("prop_num_erat_pd", 0.1)) - 1.1) < 0.001
            && Math.Abs(Times(mage, ("prop_num_sys_ad", 0.1), ("prop_num_rat_md", 0.5)) - 1.65) < 0.001, "Kraft: von beiden Arten Angriff zählt nur die eigene");
        Expect(Times(mage, ("prop_num_erat_main", 0.1)) > 1.05 && healer.Attack == healer.With(Only(("prop_num_erat_main", 0.1))).Attack && healer.With(Only(("prop_num_erat_main", 0.1))).Healing > healer.Healing * 1.05,
            "Kraft: das Hauptattribut gibt Angriff, bei Heilern Heilung");
        var lucky = mage.With(Only(("prop_num_eadd_mcri", 0.2), ("prop_num_eadd_pcri", 0.4), ("prop_num_eadd_cri_mul", 0.3), ("prop_num_eadd_con", 0.1), ("prop_num_compute_ad", -0.25)));
        Expect(Math.Abs(lucky.Critical - mage.Critical - 0.2) < 1e-9 && Math.Abs(lucky.CriticalBonus - 0.9) < 1e-9 && Math.Abs(lucky.Focus - plain.Focus - 0.1) < 1e-9 && lucky.Dealt == 0.75, "Kraft: kritische Treffer, Fokus und Schaden");
        var once = plain.For(c => c switch { "temp_prop1" => 30, "temp_prop_value1" => 0.5, "temp_prop2" => 32, "temp_prop_percent2" => 1, _ => 0 });
        Expect(Math.Abs(once.Critical - plain.Critical - 0.5) < 1e-9 && once.CriticalBonus == plain.CriticalBonus * 2 && once.Attack == plain.Attack, "Kraft: eine Wirkung kann für sich allein öfter und härter kritisch treffen");

        const long pid = 81, other = 82;
        var (at, beside) = (new Place(5, 0, 0, 0, 0), new Place(5, 0, 50, 0, 0));
        var purse = new Resources(4, false);
        var stats = new Stats(4, Levels.Last, [], new Dictionary<string, double> { ["prop_num_add_con_lv"] = 1e6 }); // sure of his blows
        var (hits, told) = (new List<object?[]>(), new List<string>());
        var fight = new Fight((_, _, _, _) => { }, (_, _, m) => { lock (hits) hits.Add(m); }, (_, _) => { }, id => id == pid ? at : id == other ? beside : null, (_, _, _) => { }, _ => stats, id => id == pid ? purse : null,
            (_, _, _) => { }, (_, _, _) => { }, _ => [pid, other]);
        fight.Interrupted += (by, enemy) => { lock (told) told.Add($"{by} {enemy.Npc.Uid}"); };
        var enemy = fight.Add(new Quests.Npc(615, 900081, 150, 0, 0, 0, [], Levels.Last), 5);
        enemy.Hp = enemy.MaxHp * 1e6;
        static Lua.Table Row(params (string Name, object? Value)[] all) { var t = new Lua.Table(); foreach (var (name, value) in all) t[name] = value; return t; }
        static Lua.Table One(object? v) => Lua.Table.Of(v);
        static Lua.Table Blow(params (string Name, object? Value)[] more) => Row([("effect_type", 3L), ("IFF", 1L), ("target_relation", 1L), ("range_type", 1L), ("property1", 20L), ("ratio1", 1.0), ("resource", 1L), .. more]);
        static Lua.Table Does(long effect) => Row(("cast_target_relation", 1L), ("cast_distance", 2500L), ("launch_time", 10L), ("ie_id", One(effect)), ("ie_time", One(0L)));
        fight.UsePrograms(true, new Library(_ => null, (kind, id) => (kind, id) switch
        {
            ("skill", >= 900700 and < 900720) => Does(id + 100),
            ("effect", 900800) => Blow(("forced_state", 5L)),                                                      // never critical
            ("effect", 900801) => Blow(("forced_state", 1L), ("temp_prop1", 30L), ("temp_prop_value1", 1L)),       // always critical, for this one alone
            ("effect", 900802) => Blow(("target_type", 1L)),                                                       // only for players
            ("effect", 900803) => Blow(("condition_type1", 3L)),                                                   // only for those beside the target
            ("effect", 900804) => Blow(("condition_type1", 1L), ("condition_params1", Lua.Table.Of("prop_base_templ_id", "=", "", "616"))),
            ("effect", 900805) => Blow(("condition_type1", 1L), ("condition_params1", Lua.Table.Of("prop_base_templ_id", "=", "", "615")), ("forced_state", 5L)),
            ("effect", 900806) => Blow(("forced_state", 5L), ("resource_recover_type", 4L), ("resource_recover_value", 7L)),
            ("effect", 900807) => Blow(("forced_state", 5L), ("is_counter", true)),
            // What an enemy prepares: open to interruptions for a second, or not at all
            ("skill", 900751) => Row(("launch_time", 3000L), ("flaw_start_time", 0L), ("flaw_end_time", 3000L), ("counter_level", 2L), ("ie_id", One(900851L)), ("ie_time", One(0L))),
            ("skill", 900752) => Row(("launch_time", 3000L), ("flaw_start_time", -1L), ("ie_id", One(900851L)), ("ie_time", One(0L))),
            ("effect", 900851) => Blow(("forced_state", 5L)),
            _ => null,
        }), enemies: true);
        fight.Learn(pid, new Perks([]));
        World.Cast Using(int skill, long target) { var body = new byte[45]; System.Buffers.Binary.BinaryPrimitives.WriteInt32LittleEndian(body, skill); return new(skill, target, body); }
        async Task<object?[][]> Hits(int skill, long target)
        {
            lock (hits) hits.Clear();
            for (int i = 0; i < 6; i++) { fight.Cast(pid, at, Using(skill, target)); await Task.Delay(40, stop); }
            lock (hits) return [.. hits.Where(m => Equals(m[0], (object)World.CombatResult) && Equals(m[1], pid))];
        }
        var (calm, wild) = (await Hits(900700, enemy.Npc.Uid), await Hits(900701, enemy.Npc.Uid));
        Expect(calm.Length > 0 && calm.All(m => m is [_, _, _, false, false, false, true, ..]) && wild.Length > 0 && wild.All(m => m is [_, _, _, false, false, true, true, ..]),
            $"Treffer: ihre Zeile kann eine Wirkung nie oder immer kritisch machen, und keiner gilt als durchschaut ({calm.Length}, {wild.Length})");
        Expect((await Hits(900702, enemy.Npc.Uid)).Length == 0 && (await Hits(900703, enemy.Npc.Uid)).Length == 0 && (await Hits(900704, enemy.Npc.Uid)).Length == 0 && (await Hits(900705, enemy.Npc.Uid)).Length > 0,
            "Wirkungen: manche sind nur für Spieler, nur für die neben dem Ziel oder nur für bestimmte Gegner");
        purse.Put(Resources.OfQi, 10);
        Expect((await Hits(900706, enemy.Npc.Uid)).Length is var times and > 0 && purse.Qi >= 10 + 7 * times, $"Wirkungen: ein Treffer kann Energie zurückgeben ({purse.Qi})");

        // The enemy prepares something
        async Task<bool> Until(Func<bool> done, int ms = 1500) { for (int i = 0; i < ms / 10 && !done(); i++) await Task.Delay(10, stop); return done(); }
        enemy.Attackers.Add(pid);
        fight.Let(pid, 900751);
        await Task.Delay(100, stop);
        lock (hits) hits.Clear();
        fight.Cast(pid, at, Using(900707, enemy.Npc.Uid));
        await Task.Delay(100, stop);
        bool first; lock (told) first = told.Count == 0;
        fight.Cast(pid, at, Using(900707, enemy.Npc.Uid));
        Expect(first && await Until(() => { lock (told) return told.SequenceEqual([$"{pid} {enemy.Npc.Uid}"]); }), "Unterbrechen: der zweite Schlag bricht ab, was zwei aushält");
        lock (hits) Expect(hits.Any(m => m is [694L, 900081L, 2L]) && hits.Any(m => Equals(m[0], (object)World.CombatResult) && Equals(m[16], 900751L)), "Unterbrechen: die Clients hören davon und sehen, was es war");
        lock (told) told.Clear();
        fight.Let(pid, 900752);
        await Task.Delay(100, stop);
        fight.Cast(pid, at, Using(900707, enemy.Npc.Uid));
        Expect(!await Until(() => { lock (told) return told.Count > 0; }, 400), "Unterbrechen: was keine Lücke lässt, geht weiter");

        // Trying things out
        fight.TryOut(pid, true);
        fight.Pressed(pid, 900700); await Hits(900700, enemy.Npc.Uid);
        fight.Pressed(pid, 900702); await Hits(900702, enemy.Npc.Uid);
        var (did, nothing) = (fight.Tries(pid, t => t.Of(900700)), fight.Tries(pid, t => t.Of(900702)));
        Expect(did is { Pressed: 1, Begun: > 0, Hits: > 0, Damage: > 0, Works: true } && nothing is { Begun: > 0, Works: false } && fight.Tries(other, t => t) is null, "Ausprobieren: der Server schreibt mit, was eine Fähigkeit getan hat");
        fight.TryOut(pid, false);
        Expect(fight.Tries(pid, t => t) is null, "Ausprobieren: danach nicht mehr");
    }
}
