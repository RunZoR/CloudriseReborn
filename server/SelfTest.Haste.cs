namespace CloudriseReborn;

/// <summary>What haste shortens and who hears of it, how qi and points come back, and healing that is critical.</summary>
static partial class SelfTest
{
    static async Task Hurrying(CancellationToken stop)
    {
        // Who gets back what, and when: the client's script combat/recovery
        static Resources After(Resources r, double seconds, Resources.State state, params Combat.Cost[] costs) { r.Pay(costs); for (double s = 0; s < seconds; s++) r.Rest(1000, state); return r; }
        Combat.Cost pink = new(Resources.OfPoints, 1, 100), blue = new(Resources.OfPoints2, 1, 100);
        double all = new Resources(7, true).MaxPoints;
        Expect(all == 200 && After(new(7, true), 5, new(true), pink).Points == 120 && After(new(7, true), 5, new(false), pink).Points == 140, "Energie: die Heilerin der Fox Mage bekommt ein Zehntel ihrer Punkte zurück, außerhalb eines Kampfes ein Fünftel");
        (double, double) Both(Resources r) => (r.Points, r.Has(Resources.OfPoints2));
        Expect(Both(new(7, false)) == (200, 200) && Both(After(new(7, false), 5, new(true), pink, blue)) == (100, 110) && Both(After(new(7, false), 5, new(true, Buff: b => b == 1080003), pink, blue)) == (110, 100)
            && Both(After(new(7, false), 5, new(false), pink, blue)) == (110, 110) && Both(After(new(7, false), 5, new(false, Buff: b => b == 3500017), pink, blue)) == (100, 100),
            "Energie: ihre beiden Gestalten sparen füreinander");
        Expect(After(new(2, true), 4, new(true, Picked: g => g == 354 ? 1 : 0), new Combat.Cost(Resources.OfPoints, 1, 5)).Points == 1 && After(new(2, true), 4, new(true), new Combat.Cost(Resources.OfPoints, 1, 5)).Points == 0,
            "Energie: ein Talent lässt die Schwerter früher kommen");
        Combat.Cost most = new(Resources.OfQi, 2, 50);
        Expect(After(new(6, false), 9, new(false, Share: 0.05), most).Qi == 50 && After(new(0, false), 9, new(true, Share: 0.05), most).Qi == 50 && After(new(0, false), 1, new(false, Share: 0.05), most).Qi == 55
            && After(new(0, false), 1, new(true, Share: 0.05, Passive: p => p == 1010031), most).Qi == 55 && After(new(1, false), 9, new(true), most).Qi == 50, "Energie: manche bekommen sie nur durch ihre Angriffe oder nur außerhalb eines Kampfes");
        Expect(After(new(1, false), 2, new(true, 0.5, 0.05), most).Qi == 70 && After(new(1, false), 2, new(true, 1, 0.05), most).Qi == 60 && After(new(4, false), 2, new(true, 0.5), most).Qi == 52 && After(new(4, false), 2, new(false, 0.5), most).Qi == 54
            && After(new(2, true), 2, new(true), most).Qi == 60 && After(new(9, false), 6, new(true, 1, 0.05), most).Qi == 55 && After(new(9, false), 6, new(true, 1, 0.05, Buff: b => b == 1111026), most).Qi == 60,
            "Energie: wie viel zurückkommt, sagen die Fertigkeiten der Kampfart, wie oft, die Klasse und bei einigen das Tempo");
        Combat.Cost empty = new(Resources.OfPoints, 1, 5);
        Expect(After(new(2, true), 4, new(true, Slow: 0.5), empty).Points == 1 && After(new(2, true), 5, new(true, Slow: 0.5), empty).Points == 2 && After(new(7, true), 4, new(true, 0.5), pink).Points == 120,
            "Energie: ein Buff halbiert das Warten auf einen Punkt, der Heilerin der Fox Mage hilft das Tempo");
        var archer = new Resources(8, false) { Room = 50 };
        Expect(archer is { MaxQi: 150, Qi: 150, Unit: 1 } && Groundwork.Of(8, false).Any(p => Combat.PassiveOf(p)?.Changes.Any(c => c is { Prop: "prop_num_eadd_mp_max", Value: 50 }) == true), "Energie: die Bogenschützin hat mehr als die anderen");
        Expect(Enumerable.Range(0, 10).All(v => Combat.PassivesOf(v, null) is var usual && Combat.PassivesOf(v, new LuaTable().Set((long)Combat.Mastery, 1L)) is var other && Groundwork.Of(v, false).All(usual.Contains) && Groundwork.Of(v, true).All(other.Contains))
            && Combat.PassivesOf(1, null).Contains(4) && Combat.PassivesOf(1, new LuaTable().Set((long)Combat.Mastery, 1L)).Contains(2) && Combat.PassivesOf(3, new LuaTable().Set((long)Combat.Mastery, 1L)).Contains(3), "Kampfarten: jede bringt ihre eigenen Grundlagen mit");
        // The Bard has ten times as much as the others, and a healer pays in hundredths of his mana
        Expect(new Resources(3, false) is { MaxQi: 1000, Qi: 1000 } bard && bard.Affords([new(Resources.OfQi, 1, 150)]) && After(new(3, true), 0, new(true), new Combat.Cost(Resources.OfQi, 5, 1.7)) is { MaxQi: 10_000 } healer && Math.Abs(healer.Qi - 9830) < 1e-6
            && Resources.ShareOf(13, 0.5) == 0.5 && Resources.ShareOf(305, 1.5) == 0.015 && Resources.ShareOf(95, 1) == 0, "Energie: jeder hat so viel, wie zu seinen Kosten passt");

        // Somebody with half as much haste again: two thirds of the time
        const long pid = 79;
        var at = new Place(5, 0, 0, 0, 0);
        var purse = new Resources(7, false);
        var stats = new Stats(7, Levels.Last, [], new Dictionary<string, double> { ["prop_num_add_cd_accelerate_lv"] = 1200, ["prop_num_add_pcri_lv"] = 1e6 });
        var (his, heard, hits) = (new List<byte[]>(), new List<object?[]>(), new List<object?[]>());
        var fight = new Fight((_, _, _, _) => { }, (_, _, m) => { lock (hits) hits.Add(m); }, (_, _) => { }, id => id == pid ? at : null, (_, _, _) => { }, _ => stats, _ => purse,
            (_, type, frame) => { if (type == World.SyncUpdate) lock (his) his.Add(frame); }, (_, _, _) => { }, _ => [pid]) { ToOthers = (_, _, type, frame) => { if (type == World.ScriptFrame) lock (heard) heard.Add(Pickle.Unpack(frame)); } };
        var enemy = fight.Add(new Quests.Npc(615, 900079, 100, 0, 0, 0, [], Levels.Last), 5);
        enemy.Hp = enemy.MaxHp * 1000;
        static Lua.Table Row(params (string Name, object? Value)[] all) { var t = new Lua.Table(); foreach (var (name, value) in all) t[name] = value; return t; }
        static Lua.Table One(object? v) => Lua.Table.Of(v);
        var charged = Combat.ChargeOf(1033013)!;
        bool runs = fight.UsePrograms(true, new Library(_ => null, (kind, id) => (kind, id) switch
        {
            ("skill", 900331) => Row(("cd", 3000L), ("permit_cd_accelerate", 1L)),
            ("skill", 900332) => Row(("cd", 3000L), ("permit_cd_accelerate", 0L)),
            ("charge", _) when id == charged.Group => Row(("max_layer_num", 4L), ("layer_charge_time", 9000L), ("permit_cd_accelerate", 1L)),
            // One waits for its cast, one does not go by haste
            ("skill", 900333) => Row(("cast_time", 900L), ("launch_time", 10L), ("ie_id", One(900133L)), ("ie_time", One(0L))),
            ("skill", 900334) => Row(("cast_time", 900L), ("launch_time", 10L), ("ignore_cast_acc", true), ("ie_id", One(900134L)), ("ie_time", One(0L))),
            ("skill", 900335) => Row(("cast_target_relation", 1L), ("cast_distance", 2500L), ("launch_time", 10L), ("ie_id", One(900135L)), ("ie_time", One(0L)), ("cost_property", Lua.Table.Of("HP", "KP2")), ("cost_point_type", Lua.Table.Of(2L, 1L)), ("cost_point_value", Lua.Table.Of(40L, 35L))),
            ("skill", 900336) => Row(("launch_time", 10L), ("ie_id", One(900136L)), ("ie_time", One(0L))),
            ("effect", 900133) => Gives(5), ("effect", 900134) => Gives(6),
            ("effect", 900135) => Row(("effect_type", 1L), ("IFF", 1L), ("target_relation", 1L), ("range_type", 1L), ("ratio1", 1.0), ("resource", 1L)),
            ("effect", 900136) => Row(("effect_type", 5L), ("IFF", 2L), ("target_relation", 5L), ("range_type", 1L), ("property1", 1001L), ("ratio1", 0.1), ("resource", 1L)),
            // Two buffs that give a point again and again
            ("buff", 900631) => Row(("max_stack", 1L), ("duration_effect", One(900133L)), ("duration_effect_first", One(0L)), ("duration_effect_interval", One(300L)), ("duration_effect_interval_acc", One(true))),
            ("buff", 900632) => Row(("max_stack", 1L), ("duration_effect", One(900134L)), ("duration_effect_first", One(0L)), ("duration_effect_interval", One(300L))),
            _ => null,
        }));
        static Lua.Table Gives(long resource) => Row(("effect_type", 9L), ("IFF", 2L), ("target_relation", 5L), ("range_type", 1L), ("resource", resource), ("basic_value", 1L), ("ratio1", 1L));
        var perks = new Perks([]);
        Expect(runs && perks.Cooldown(900331) == Combat.CooldownOf(900331), "Tempo: ohne einen Kampf zählt es nicht");
        fight.Learn(pid, perks);
        double wait = fight.WaitOf(pid);
        Expect(Math.Abs(stats.Haste - 0.5) < 1e-9 && Math.Abs(wait - 2 / 3.0) < 1e-9 && perks.Cooldown(900331) == 2000 && perks.Cooldown(900332) == 3000 && perks.Charge(1033013) is { Time: 6000, Most: 4 },
            $"Tempo: es verkürzt die Abklingzeiten, die danach gehen ({wait}, {perks.Cooldown(900331)}, {perks.Charge(1033013)?.Time})");
        bool Told(double haste, double left)
        {
            lock (his) if (!his.Any(f => f.AsSpan().SequenceEqual(World.Haste(pid, haste, left)))) return false;
            lock (heard) return heard.LastOrDefault(m => Equals(m[0], 711L)) is [_, pid, double told, ..] && Math.Abs(told - left) < 1e-9;
        }
        Expect(Told(stats.Haste, wait), "Tempo: er selbst erfährt alles davon, die anderen, wie schnell er zaubert");
        World.Cast Using(int skill, long target = pid) { var body = new byte[45]; System.Buffers.Binary.BinaryPrimitives.WriteInt32LittleEndian(body, skill); return new(skill, target, body); }
        int looks = 0; // of the last wait. Ten milliseconds take the timer of Windows about sixteen
        async Task<bool> Until(Func<bool> done) { for (looks = 0; looks < 400 && !done(); looks++) await Task.Delay(10, stop); return done(); }

        // Both casts take equally long by the table
        async Task<long> Takes(int skill, int which) { purse.Put(which, 0); var clock = System.Diagnostics.Stopwatch.StartNew(); fight.Cast(pid, at, Using(skill)); await Until(() => purse.Has(which) == 1); return clock.ElapsedMilliseconds; }
        long quick = await Takes(900333, Resources.OfPoints);
        int few = looks;
        long slow = await Takes(900334, Resources.OfPoints2);
        Expect(quick >= 550 && (quick < 880 || few < 55) && slow >= 850, // on a busy computer the clock runs on between two looks
             $"Tempo: ein Zauber braucht zwei Drittel der Zeit, einer, der nicht danach geht, die ganze ({quick}, {slow})");

        // Two buffs with the same pace in the table. The second kind of points is for the slower one
        purse.Put(Resources.OfPoints, 0); purse.Put(Resources.OfPoints2, 0);
        fight.GiveKnown(pid, 900631); fight.GiveKnown(pid, 900632);
        Expect(await Until(() => purse.Has(Resources.OfPoints2) >= 5) && purse.Points > purse.Has(Resources.OfPoints2), $"Tempo: was immer wieder kommt, kommt öfter ({purse.Points}, {purse.Has(Resources.OfPoints2)})");
        fight.Strip(pid, 900631); fight.Strip(pid, 900632);

        // Slowed down by a talisman: the clients hear it at once
        double less = Combat.BuffOf(4104023)?.Changes.FirstOrDefault(c => c.Prop.EndsWith("_accelerate", StringComparison.Ordinal))?.Value ?? 0;
        fight.GiveKnown(pid, 4104023);
        Expect(less < 0 && Told(stats.Haste + less, fight.WaitOf(pid)) && fight.WaitOf(pid) > 1 && perks.Cooldown(900331) > 3000, $"Tempo: ein Fluch macht ihn langsamer, und alle hören es ({less}, {fight.WaitOf(pid)})");
        fight.Strip(pid, 4104023);
        Expect(Told(stats.Haste, wait) && perks.Cooldown(900331) == 2000, "Tempo: danach ist er so schnell wie vorher");

        // A skill that takes health and the second kind of points. Then he heals himself, always critically with so much of it
        purse.Fill();
        fight.Cast(pid, at, Using(900335, enemy.Npc.Uid));
        Expect(await Until(() => fight.IsFighting(pid)), "Kosten: der Angriff trifft");
        fight.Cast(pid, at, Using(900335, enemy.Npc.Uid));
        Expect(await Until(() => fight.LifeOf(pid) < 0.7) && Math.Abs(fight.LifeOf(pid) - 0.6) < 0.01 && purse.Has(Resources.OfPoints2) == 130 && purse.Points == 200, $"Kosten: er bezahlt mit Leben und mit der zweiten Art von Punkten ({fight.LifeOf(pid)}, {purse.Has(Resources.OfPoints2)})");
        lock (hits) hits.Clear();
        fight.Cast(pid, at, Using(900336));
        Expect(await Until(() => fight.LifeOf(pid) > 0.7) && Math.Abs(fight.LifeOf(pid) - 0.76) < 0.01, $"Heilung: sie kann kritisch sein und gibt dann mehr ({fight.LifeOf(pid)})");
        lock (hits) Expect(hits.Any(m => Equals(m[0], (object)World.CombatResult) && Equals(m[2], pid) && Equals(m[5], true) && Convert.ToDouble(m[7]) > 0), "Heilung: und alle sehen es");
    }
}
