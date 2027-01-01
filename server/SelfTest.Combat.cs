using System.Buffers.Binary;

namespace CloudriseReborn;

/// <summary>Attacks of the enemies, damage over time, shields and talents.</summary>
static partial class SelfTest
{
    static void MasteryMatrix()
    {
        int tested = 0;
        for (int v = 0; v < 10; v++)
        {
            var bars = Combat.Bars(v);
            var mouse = Combat.MouseSkills(v);
            for (int m = 1; m <= 2; m++)
            {
                var bar = ((LuaTable)((LuaTable)bars[(long)m - 1]!).Array[0]!).Array.Cast<LuaTable>().SelectMany(b => b.Array).Cast<LuaTable>().Select(slot => (long)(int)slot["id"]!).ToArray();
                var keys = (LuaTable)((LuaTable)mouse.Array[m - 1]!).Array[0]!;
                if (!Combat.HasMastery(v, m)) { Expect(v == 8 && m == 2, "Only class 8 has a single way of fighting"); continue; }
                tested++;
                var book = Combat.AllOf(v).Where(s => !s.Passive && !s.Extra && s.Group != 0 && (s.Mastery == m || s.Mastery == 0)).ToArray();
                Expect(bar.Length > 0 && bar.All(id => book.Any(s => s.Group == id)) && keys.Array.Count == 2 && keys.Array.All(key => book.Any(s => s.Group == (long)key!) && !bar.Contains((long)key!)),
                    $"Class {v}/{m}: bar and mouse groups");
                var glyph = Combat.GlyphsOf(v).First(g => g.Passive != 0 && (g.Mastery == 0 || g.Mastery == m));
                var saved = new LuaTable().Set((long)Combat.Mastery, (long)m - 1)
                    .Set((long)Combat.GlyphPages, Combat.WithGlyph(null, v, glyph.Id, true, m, 1));
                var restored = (LuaTable)Pickle.Unpack(Pickle.Pack(saved))[0]!;
                var passives = Combat.PassivesOf(v, restored);
                Expect(Combat.MasteryOf(restored) == m - 1 && passives.Contains(glyph.Passive) && Combat.GlyphsOn(v, restored).Single().Id == glyph.Id,
                    $"Class {v}/{m}: glyph and passive after serialization");
                var perks = new Perks(passives);
                var pool = new Resources(v, m == 2);
                bool valid = true;
                foreach (var s in book)
                {
                    pool.Fill();
                    var costs = perks.Costs(s.Id);
                    pool.Pay(costs);
                    if (costs is [{ Kind: 1 } cost])
                    {
                        double before = pool.Most(cost.Of);
                        valid &= cost.Of == Resources.OfHealth || pool.Has(cost.Of) == Math.Clamp(before - cost.Value, 0, before);
                    }
                    valid &= perks.Cooldown(s.Id) >= 0;
                }
                Expect(valid, $"Class {v}/{m}: fixed costs and cooldowns");
                restored = PlayerPreferences.With(restored, (long)Combat.Mastery, 2L - m);
                Expect(!Combat.GlyphsOn(v, restored).Any(), $"Class {v}/{m}: glyph stays on its page");
            }
        }
        Expect(tested == 19, "All available mastery pages checked");
    }

    static void CombatRules()
    {
        MasteryMatrix();
        var tids = Quests.Enemies.Values.SelectMany(e => e).Select(e => e.Tid).Distinct().ToArray();
        int own = tids.Count(t => Combat.AttacksOf(t).Length > 0);
        Expect(own > tids.Length * 9 / 10, $"{own} von {tids.Length} Gegnern haben eigene Angriffe");
        Expect(tids.SelectMany(Combat.AttacksOf).Where(a => a.Strength > 0).All(a => Combat.HitsOf(a.Skill) is { Hits.Length: > 0 } h && a.Reach > 0 && a.Lasts > a.Sing && h.Hits.Sum(x => x.Ratio) * a.Strength is > 0.5 and < 5), "jeder Angriff trifft und bleibt im Rahmen");

        // The blow of a player lands with the swing, not before it
        Expect(Fight.Underway(0, 5000) == 0 && Fight.Underway(5000, 5040) == 40 && Fight.Underway(5040, 5000) == 0 && Fight.Underway(1, 5000) == 150, "der Weg einer Meldung zählt mit, aber nur einen Augenblick");
        if (Library.Open() is { } library)
        {
            var foes = tids.SelectMany(Combat.AttacksOf).Select(a => a.Skill).ToHashSet();
            var swung = Enumerable.Range(0, 11).SelectMany(Combat.AllOf).Select(s => s.Id).Distinct().Where(id => !foes.Contains(id) && Combat.HitsOf(id) is { Hits: var all } && all.All(h => h.Ratio != 1 || h.Shape != 1))
                .Select(id => (Id: id, Row: library.Row("skill", id))).Where(s => s.Row is { } r && Lua.Number(r["charging_time"]) is 0L && Lua.Number(r["sing_time"]) is long and > 0).ToArray();
            Expect(swung.Length > 50 && swung.All(s => Combat.HitsOf(s.Id)!.Hits.All(h => h.Time >= (long)Lua.Number(s.Row!["sing_time"])!)), $"bei {swung.Length} Fertigkeiten trifft der Schlag erst nach dem Ausholen");
        }

        var at = new Place(1, 0, 0, 0, 0);
        Expect(Fight.Covers(at, 200, 0, 0, 3, 250, 90) && !Fight.Covers(at, -200, 0, 0, 3, 250, 90) && !Fight.Covers(at, 400, 0, 0, 3, 250, 90)
            && Fight.Covers(at, -200, 0, 0, 2, 250, 0) && Fight.Covers(at, 500, 50, 0, 4, 600, 100) && !Fight.Covers(at, 500, 200, 0, 4, 600, 100), "wer aus dem Bereich geht, wird nicht getroffen");

        var sent = new List<object?[]>();
        var b = new Buffs((_, m) => sent.Add(m));
        b.Give(7, 1060055, 1, 0, 9); // 4 % health every 3 seconds, first after 2.8
        Expect(b.Due().Count == 0, "Heilung über Zeit beginnt erst nach ihrer Frist");
        b.Give(7, 1060070, 1, 0, 9); // damage every 1.7 seconds, at once
        Expect(b.Due() is [{ Owner: 7, From: 9, Tid: 1060070, Beat.Resource: 0 }] && b.Due().Count == 0, "Schaden über Zeit kommt einmal je Takt");
        b.Give(7, 1060070, 1, 0, 9);
        Expect(b.Due().Count == 0, "Erneuern bringt keinen zusätzlichen Takt");

        Expect(b.Allows(7, 0) && !b.Allows(7, 1060070) && b.Allows(7, -1060070) && b.Allows(8, 1060070) && !b.Allows(8, -1060070), "eine Wirkung nur für die mit oder ohne Buff");
        var purse = new Resources(1, false);
        purse.Pay([new(Resources.OfQi, 1, 80)]);
        Expect(purse.Affords([new(Resources.OfQi, 1, 25)]) && !purse.Affords([new(Resources.OfQi, 1, 40)]), "ohne genug Qi geht eine Fähigkeit nicht, kleine Unterschiede zählen nicht");

        b.Protect(8, 1011098, 300, 1000, 8); b.Protect(8, 1025061, 900, 1000, 8);
        Expect(b.ShieldOf(8) == 1000, "Schilde zusammen höchstens so viel wie die Lebenspunkte");
        Expect(b.Absorb(8, 400) is [(1011098, 8, 300), (1025061, 8, 100)] && b.ShieldOf(8) == 600 && !b.Has(8, 1011098) && b.Has(8, 1025061), "das älteste Schild hält zuerst, ein leeres endet");
        Expect(b.Absorb(8, 5000).Sum(s => s.Amount) == 600 && b.ShieldOf(8) == 0, "mehr als da ist hält ein Schild nicht");
        var hit = World.HitMessage(1, 2, 0, 3, 4, absorbed: [(1011098, 8, 300)]);
        Expect(hit.Length == 20 && hit[14] is LuaTable { Array: [1011098, 8L, 300.0] }, "der Client erfährt, was Schilde halten (348)");
        // To Lua a 0 is true: every hit of a skill was shown as a special one, critical or not, and added to the one before
        foreach (bool critical in (bool[])[false, true])
        {
            var told = Pickle.Unpack(Pickle.Pack(World.HitMessage(1, 2, 250, 3, 4, critical)));
            Expect(told is { Length: 20 } && Equals(told[5], critical) && Convert.ToDouble(told[7]) == -250 && Equals(told[9], 3L) && told[17] is null && Equals(told[18], 4L) && Equals(told[19], false),
                $"Hits: a {(critical ? "critical" : "normal")} one arrives with its damage and as an ordinary number (348)");
        }

        // Fire or ice for class 3: the choice says which skill stands in the place
        var element = Combat.ChoicesOf(3).First(o => o.Options.Any(p => p.Skill.Id == 1040043));
        LuaTable Element(int passive) => Combat.Variants(3, new LuaTable().Set((long)Combat.Chosen, Combat.Choices(null, 1, 1, element.Id, Array.FindIndex(element.Options, p => p.Skill.Id == passive) + 1)));
        Expect(Element(1040043)[1043101L] is 1L && Element(1040042)[1043101L] is 2L && Element(1040042)[1043105L] is 2L && Combat.Variants(3, null)[1043101L] is null, "die Auswahl bestimmt Feuer oder Eis");

        // Levels of skills: 1 grows by level or quest and brings 5, passive 2 waits for level 2 of skill 1, 3 has no levels
        Combat.Skill Sk(int id, bool passive = false, bool extra = false) => new(id, passive, id, 1, 0, extra);
        static Combat.Step Lv(int level, int quest = 0, int[]? before = null, params Combat.Skill[] adds) => new(level, quest, before, 0, 0, [], adds);
        var ups = new Dictionary<(int, bool), Combat.Upgrade> { [(1, false)] = new(1, [Lv(37), Lv(45, 900), Lv(60, 0, null, Sk(5, false, true))]), [(2, true)] = new(0, [Lv(37), Lv(37, 0, [1, 1, 2])]), [(5, false)] = new(0, [Lv(0), Lv(0), Lv(0), Lv(0)]) };
        int[] Grow(int level, bool free = false, params int[] done)
        {
            var l = Combat.LevelsOf([Sk(1), Sk(2, true), Sk(3)], (id, passive) => ups.GetValueOrDefault((id, passive)), new(level, free, done.ToHashSet()));
            return [l[(1, false)], l[(2, true)], l[(3, false)], l.GetValueOrDefault((5, false))];
        }
        Expect(Grow(37).SequenceEqual([1, 1, 1, 0]) && Grow(45).SequenceEqual([2, 2, 1, 0]) && Grow(109).SequenceEqual([3, 2, 1, 3]), "Fähigkeiten steigen mit der Stufe der Figur und bringen andere mit");
        Expect(Grow(37, false, 900).SequenceEqual([2, 2, 1, 0]) && Grow(37, true).SequenceEqual([2, 2, 1, 0]) && Grow(37, false, 901).SequenceEqual([1, 1, 1, 0]), "oder mit einer Quest, auch mit !unlock");
        // As in the original: 4 comes with level 45 or quest 900, 5 along with the third level of 1, and 3 without levels is always there
        ups[(4, false)] = new(1, [Lv(45, 900)]);
        int[] Known(int level, Combat.Skill[] book, params int[] done) => [.. Combat.LevelsOf(book, (id, passive) => ups.GetValueOrDefault((id, passive)), new(level, false, done.ToHashSet(), true)).Keys.Where(k => !k.Passive).Select(k => k.Id).Order()];
        Combat.Skill[] shelf = [Sk(1), Sk(2, true), Sk(3), Sk(4), Sk(5, false, true)];
        Expect(Known(37, shelf).SequenceEqual([1, 3]) && Known(45, shelf).SequenceEqual([1, 3, 4]) && Known(37, shelf, 900).SequenceEqual([1, 3, 4]) && Known(60, shelf).SequenceEqual([1, 3, 4, 5]), "auf Wunsch kommt eine Fähigkeit wie im Original erst mit ihrer Stufe oder ihrer Quest");
        Expect(Known(37, [Sk(4)]).SequenceEqual([4]), "wessen Klasse erst später beginnt, hat trotzdem ihre ersten Fähigkeiten");
        var everyQuest = Quests.All.Keys.ToHashSet();
        foreach (int way in Enumerable.Range(0, 11))
        {
            var least = Combat.LevelsOf(way, new(Levels.First, false, new HashSet<int>(), true)).Keys.Where(k => !k.Passive).Select(k => k.Id).ToArray();
            var (whole, usual) = (Combat.LevelsOf(way, new(Levels.Last, true, everyQuest, true)), Combat.LevelsOf(way, new(Levels.Last, true, everyQuest)));
            var bar = ((LuaTable)((LuaTable)((LuaTable)Combat.Bars(way, new(Levels.First, false, new HashSet<int>(), true))[0L]!).Array[0]!).Array[0]!).Array;
            Expect(least.Any(id => Combat.HitsOf(id) is not null) && least.Length < usual.Count / 3 && whole.Count == usual.Count && whole.All(w => usual[w.Key] == w.Value) && bar.Count is > 0 and <= 10
                && !Combat.IsStillLocked(way, least[0], new(Levels.First, false, new HashSet<int>(), true)), $"Klasse {way}: beginnt mit {least.Length} Fähigkeiten, {bar.Count} auf der Leiste, und hat am Ende alle {usual.Count}");
        }

        // On the mouse buttons lie the attacks of the class and never a skill of Blade Heart, which one click would use up for the whole group.
        static long?[] Clicks(LuaTable all, int way) => [.. ((LuaTable)((LuaTable)all.Array[way]!).Array[0]!).Array.Select(g => g as long?)];
        Expect(Clicks(Combat.MouseSkills(0), 0).SequenceEqual([1011001, 1012008]) && Clicks(Combat.MouseSkills(0), 1).SequenceEqual([1011001, 1012008]) && Clicks(Combat.MouseSkills(1), 0).SequenceEqual([1021001, 1022007]), "Maustasten: die Angriffe der Klasse");
        Expect(Enumerable.Range(0, 11).All(way => new[] { 0, 1 }.All(m => Clicks(Combat.MouseSkills(way), m) is [long left, long right] && left != right && !Combat.Resonates((int)left) && !Combat.Resonates((int)right))), "Maustasten: keine Klasse löst mit einem Klick ein Schwertherz aus");
        foreach (int way in Enumerable.Range(0, 11))
        {
            var start = Combat.LevelsOf(way, new(Levels.First, false, new HashSet<int>(), true)).Keys.Where(k => !k.Passive).Select(k => k.Id).ToHashSet();
            var has = Combat.AllOf(way).Where(s => start.Contains(s.Id)).Select(s => (long?)s.Group).ToHashSet();
            Expect(Clicks(Combat.MouseSkills(way), 0).All(has.Contains), $"Class {way}: a new character has both skills of the mouse buttons");
        }
        var kept = new LuaTable().Set((long)PlayerPreferences.MouseSkills, Combat.FormerMouseSkills(0));
        Expect(Clicks(PlayerPreferences.MouseLayout(kept, 0), 0).SequenceEqual([1011001, 1012008]) && Pickle.Pack(PlayerPreferences.MouseLayout(kept, 0)).AsSpan().SequenceEqual(Pickle.Pack(Combat.MouseSkills(0))), "Maustasten: was eine ältere Version gespeichert hat, wird ersetzt");
        var chosen = PlayerPreferences.WithMouseSkill(Combat.FormerMouseSkills(3), 1, 2, 1043061);
        Expect(Clicks(PlayerPreferences.MouseLayout(new LuaTable().Set((long)PlayerPreferences.MouseSkills, chosen), 3), 1)[1] == 1043061, "Maustasten: die eigene Wahl bleibt");
        var places = ((LuaTable)((LuaTable)Combat.Bars(0)[0L]!).Array[0]!).Array.OfType<LuaTable>().SelectMany(b => b.Array).OfType<LuaTable>().Select(s => Convert.ToInt32(s["id"])).ToArray();
        Expect(places.Length is > 8 and <= 16 && places.Contains(1013017) && !places.Contains(1011001) && places.Distinct().Count() == places.Length, $"Leisten: auch die Fähigkeiten beider Kampfarten, ohne die auf der Maus ({places.Length})");

        // 1010047: three skills 48 % stronger, one effect 0.1 more
        var perks = new Perks([1010047]);
        var plain = new Combat.Hit(840389, 0, 1, 0, 0, 1, 1);
        Expect(Math.Abs(perks.Hit(1011008, plain).Ratio - 1.1 * 1.48) < 1e-9 && perks.Hit(5, plain with { Id = 6 }).Ratio == 1, "ein Talent verändert nur seine Fähigkeiten");
        var choice = Combat.ChoicesOf(0).First(o => o.Options.Any(p => !p.Skill.Passive));
        int option = Array.FindIndex(choice.Options, o => !o.Skill.Passive) + 1, skill = choice.Options[option - 1].Skill.Id;
        Expect(Combat.IsChoice(0, skill) && !Combat.IsChoice(0, Combat.Learned(0, false).Hash.Select(p => Convert.ToInt32(p.Key)).First()), "eine Fähigkeit aus einer Auswahl gibt es erst mit ihr");
        LuaTable Chosen(int way, int configuration, long which, long pick) => new LuaTable().Set((long)Combat.Chosen, Combat.Choices(null, way, configuration, which, pick));
        var selected = Chosen(1, 1, choice.Id, option);
        Expect(Combat.HasTalentFor(0, skill, selected) && !Combat.HasTalentFor(0, skill, Chosen(1, 2, choice.Id, option))
            && !Combat.HasTalentFor(0, skill, Chosen(2, 1, choice.Id, option)), "Inactive talent pages cannot grant a cast");
        var first = Combat.ChoicesOf(1).First(o => o.Id == 201);
        int passive = first.Options[0].Skill.Id;
        Expect(Combat.PassivesOf(1, Chosen(1, 1, 201, 1)).Contains(passive) && !Combat.PassivesOf(1, Chosen(1, 2, 201, 1)).Contains(passive)
            && !Combat.PassivesOf(1, Chosen(1, 1, 201, 1).Set((long)Combat.Mastery, 1L)).Contains(passive), "nur Kampfart und Konfiguration in Gebrauch zählen");
        var (of, glyph) = Enumerable.Range(0, 11).SelectMany(v => Combat.GlyphsOf(v).Select(g => (v, g))).First(x => x.g.Mastery is 0 or 1 && Combat.PassiveOf(x.g.Passive)?.Mods.Any(m => m is { Effect: false, Prop: "cd", How: "abs" or "per", Value: < 0 }) == true);
        var with = new LuaTable().Set((long)Combat.GlyphPages, Combat.WithGlyph(null, of, glyph.Id, true, 1, 1));
        Expect(Combat.GlyphsOn(of, with).Single() == glyph && Combat.PassivesOf(of, with).Contains(glyph.Passive) && !Combat.PassivesOf(of, null).Contains(glyph.Passive), "eine eingesetzte Glyphe zählt");
        int faster = Combat.PassiveOf(glyph.Passive)!.Mods.First(m => m is { Effect: false, Prop: "cd", Value: < 0 }).Id;
        Expect(new Perks([glyph.Passive]).Cooldown(faster) < Combat.CooldownOf(faster), "und verkürzt die Abklingzeit ihrer Fähigkeit");
    }

    static void BossRules()
    {
        var bosses = Dungeons.All.SelectMany(d => d.Value.Modes.Keys.SelectMany(m => Dungeons.Enemies(d.Key, m, 0, 0).Where(n => n.Boss))).ToArray();
        int own = bosses.Count(b => Combat.AttacksOf(b.Tid).Any(a => a.Modes is not null && a.Modes.Contains(b.Mode)));
        Expect(own > bosses.Length * 3 / 4, $"{own} von {bosses.Length} Bossen haben Fähigkeiten aus dem Buch der Dungeons");
        var solo = Dungeons.All.SelectMany(d => d.Value.Modes.Select(m => (d.Key, Mode: m.Key, m.Value.Min))).ToArray();
        (double Health, double Foe) Form(int map, int mode, int tid) => Dungeons.Against(Dungeons.All[map].Modes[mode], mode, Dungeons.All[map].Stops.SelectMany(x => x.Bosses).First(b => b.Tid == tid));
        Expect(solo.All(s => Dungeons.Enemies(s.Key, s.Mode, 0, 0).Where(n => n.Boss).All(n => Math.Abs(n.Size - (s.Min > 1 ? 60 : 12) * Config.Now.Bosses.Health * Form(s.Key, s.Mode, n.Tid).Health) < 1e-9 && n.Mode == s.Mode)), "Bosse für eine Gruppe haben je Spieler mehr Lebenspunkte als die für einen allein");
        // What the client calls easy is easier, hard and extreme are harder, by its own levels
        var forms = Dungeons.All.SelectMany(d => d.Value.Modes.SelectMany(m => d.Value.Stops.SelectMany(x => x.Bosses).Where(b => b.Difficulties.Contains(m.Key) && b.Levels.ContainsKey(m.Key))
            .Select(b => (b.Tid, m.Value.Name, m.Value.Level, Is: Dungeons.Against(m.Value, m.Key, b))))).Where(f => f.Is.Foe > 0).ToArray();
        static int Rank(int name) => name switch { Dungeons.Story => 0, Dungeons.Practice => 1, Dungeons.Normal => 2, Dungeons.Hard => 3, _ => 4 };
        Expect(forms.Length > 150 && forms.GroupBy(f => f.Tid).All(g => g.OrderBy(f => Rank(f.Name)).ToArray() is var all && all.Zip(all.Skip(1)).All(p => p.First.Is.Foe <= p.Second.Is.Foe
            && Stats.EnemyHealth(p.First.Level) * p.First.Is.Health <= Stats.EnemyHealth(p.Second.Level) * p.Second.Is.Health + 1)), $"Schwierigkeiten: leicht ist leichter, schwer und extrem sind schwerer ({forms.Length} Bosse)");
        // The recording of the original: ten players against Wu Yeyu on hard, 2.66 million. In story 29984 for one player with three helpers, who had 1660 himself
        Quests.Npc recorded = Dungeons.Enemies(1028, 3, 0, 0).First(n => n.Tid == 5663), alone = Dungeons.Enemies(1028, 1, 0, 0).First(n => n.Tid == 5663);
        Expect(Math.Abs(recorded.Size / Config.Now.Bosses.Health * Stats.EnemyHealth(recorded.Level) * 10 / 2_660_000 - 1) < 0.03 && Math.Abs(recorded.Foe / Stats.Fitting(73, 50) - 1) < 0.01
            && alone.Size / Config.Now.Bosses.Health * Stats.EnemyHealth(alone.Level) is > 11_000 and < 16_000 && Math.Abs(alone.Foe / 1660 - 1) < 0.1,
            $"Schwierigkeiten: Wu Yeyu ist so stark wie im Original ({recorded.Size / Config.Now.Bosses.Health * Stats.EnemyHealth(recorded.Level) * 10:0}, {recorded.Foe:0}, Story {alone.Size * Stats.EnemyHealth(alone.Level):0}, {alone.Foe:0})");
        bool graded = Config.Now.Bosses.ByDifficulty;
        Rule(r => r with { Bosses = r.Bosses with { ByDifficulty = false } });
        bool same = Dungeons.All.All(d => d.Value.Modes.All(m => d.Value.Stops.SelectMany(x => x.Bosses).All(b => Dungeons.Against(m.Value, m.Key, b) == (1, 0))));
        Rule(r => r with { Bosses = r.Bosses with { ByDifficulty = graded } });
        Expect(same, "Schwierigkeiten: abschaltbar");
        // Extreme forms the book of bosses leaves out have the bosses and the fights of the closest one
        var like = Dungeons.All.SelectMany(d => d.Value.Modes.Where(m => m.Value.Like != 0).Select(m => (Map: d.Key, Mode: m.Key, m.Value))).ToArray();
        Expect(like.All(l => Dungeons.StopsOf(l.Map, l.Mode).Length == Dungeons.StopsOf(l.Map, l.Value.Like).Length && Dungeons.Enemies(l.Map, l.Mode, 0, 0).Where(n => n.Boss).All(n => n.Mode == l.Mode && n.Fights == l.Value.Like)),
            $"Schwierigkeiten: {like.Length} stehen nicht im Buch und haben Bosse und Kämpfe der nächsten");

        // A whole fight without a server: every quarter of a second the boss may choose
        HashSet<int> Fought(Quests.Npc npc, double part, double way)
        {
            var e = new Enemy(npc, 1, 1);
            e.Hp = e.MaxHp * part;
            var used = new HashSet<int>();
            for (long now = 1000, free = 0; now < 400_000; now += 250)
                if (now >= free && Fight.Skill(e, Combat.AttacksOf(npc.Tid), way, now) is { } a) { used.Add(a.Skill); free = now + a.Lasts; }
            return used;
        }
        var some = bosses.First(b => Combat.AttacksOf(b.Tid) is var all && all.Any(a => a.Below < 1 && a.Modes!.Contains(b.Mode)) && all.Any(a => a.Modes is not null && !a.Modes.Contains(b.Mode)));
        var may = Combat.AttacksOf(some.Tid);
        int[] In(double part) => [.. may.Where((a, i) => i == 0 || a.Below >= part && (a.Modes is null || a.Modes.Contains(some.Mode))).Select(a => a.Skill)];
        Expect(Fought(some, 1, 100).SetEquals(In(1)) && In(0.2).Length > In(1).Length && Fought(some, 0.2, 100).SetEquals(In(0.2)), "ein Boss nutzt alle Fähigkeiten seiner Schwierigkeit, die der späten Phase erst mit wenig Lebenspunkten");
        Expect(Fought(some, 1, 5000).Count == 0, "und nichts, was nicht so weit reicht");

        var thursday = new DateTime(2022, 6, 23, 6, 0, 0);
        Expect(WorldBosses.OfTheWeek(thursday.AddDays(35)) is { Number: 1 } && WorldBosses.OfTheWeek(thursday.AddDays(42).AddSeconds(-1)) is { Number: 1 } && WorldBosses.OfTheWeek(thursday.AddDays(42)) is { Number: 23 }
            && WorldBosses.OfTheWeek(thursday.AddDays(15 * 7 + 35)) is { Number: 1 } && WorldBosses.OfTheWeek(thursday) is null && WorldBosses.All.All(b => b.Progress is > 0 and < 32 && b.Name.Length > 0),
            "World bosses: the one of the week changes on Thursday at 6:00");
        var beaten = Bag.From(null, 1);
        var sunday = new DateTime(2026, 12, 27, 6, 0, 0);
        foreach (int tid in new[] { 12047, 17491 }) beaten.Claim(15, 2, tid, Loot.Period(3, sunday));
        Expect(Game.BeatenBosses(beaten, sunday.AddDays(1)) is { Hash.Count: 1 } bits && bits[15L] is 0x1010L && Game.BeatenBosses(beaten, sunday.AddDays(7)).Hash.Count == 0, "World bosses: the map marks those defeated this week");
        var standing = WorldBosses.Standing.ToArray();
        Expect(standing.Length > 10 && standing.All(s => s.Npc.Boss && s.Npc.Uid > 7_000_000 && Travel.Maps.ContainsKey(s.Map) && WorldBosses.GiftsOf(s.Npc.Uid).Length > 0)
            && standing.Select(s => s.Npc.Uid).Distinct().Count() == standing.Length && WorldBosses.GiftsOf(5).Length == 0, $"{standing.Length} Bosse in der offenen Welt, jeder mit Belohnung");
    }

    static async Task EnemiesAndTalents(Peer c, long pid)
    {
        async Task<object?[]> Get(params long[] ids)
        {
            while (true)
            {
                var p = await c.Next();
                if (c.LastType == World.ScriptFrame && Pickle.Unpack(p) is var m && m[0] is long id && ids.Contains(id)) return m;
            }
        }
        Task Say(string text) => c.Send(0xFF, Pickle.Pack(115, 0, text));
        var cast = new byte[233];
        async Task Cast(int skill, long target = 0)
        {
            BinaryPrimitives.WriteInt32LittleEndian(cast.AsSpan(165), skill);
            BinaryPrimitives.WriteInt64LittleEndian(cast.AsSpan(169), target);
            await c.Send(9, cast);
        }

        // Use the class shield with a timed effect. The old fixture needs both a passive and a buff.
        await Cast(1023050);
        var shield = await Get(Buffs.Begin);
        Expect(Equals(shield[1], pid) && Equals(shield[10], 1025061L), "ein Schild kommt mit seinem Buff");
        while (true) if ((await c.Next()) is { Length: > 10 } f && c.LastType == World.SyncUpdate && BinaryPrimitives.ReadInt64LittleEndian(f) == pid && (BinaryPrimitives.ReadUInt16LittleEndian(f.AsSpan(8)) & 0xFFF) == 299) break;
        Expect(true, "und mit seiner Größe (299)");

        // Damage over time, and an enemy that answers with an attack of its own
        var (map, enemy) = Quests.Enemies.SelectMany(m => m.Value.Select(e => (Map: m.Key, Enemy: e))).First(e => e.Map is not (2 or 3 or 5) && Travel.Maps.TryGetValue(e.Map, out var known) && Travel.Stations.ContainsKey(known.Station) && Combat.AttacksOf(e.Enemy.Tid) is { Length: > 1 } a && a[0].Reach < 1000 && Stats.EnemyHealth(e.Enemy.Level) > 2000);
        await Say($"!karte {map}"); await Get(772); await c.Send(World.ClientEnter, new byte[21]); await Get(546); await Task.Delay(100);
        await c.Send(0xFF, Pickle.Pack(97, new LuaTable().Set("x", enemy.X - 150.0).Set("y", (double)enemy.Y).Set("z", (double)enemy.Z)));
        await Cast(1082051, enemy.Uid);
        var skills = Combat.AttacksOf(enemy.Tid).Select(a => a.Skill).ToHashSet();
        bool shown = false, ticked = false, struck = false;
        for (long end = Environment.TickCount64 + 12000; !(shown && ticked && struck) && Environment.TickCount64 < end;)
        {
            var p = await c.Next();
            if (c.LastType == World.MoveCombat && p.Length > 35 && BinaryPrimitives.ReadInt64LittleEndian(p) == enemy.Uid) shown |= skills.Contains(BinaryPrimitives.ReadInt32LittleEndian(p.AsSpan(31)));
            if (c.LastType != World.ScriptFrame || Pickle.Unpack(p) is not { Length: 20 } m || !Equals(m[0], 348L)) continue;
            ticked |= Equals(m[2], enemy.Uid) && Equals(m[8], 2L) && Equals(m[9], 1081013L) && Convert.ToDouble(m[7]) < 0;
            struck |= Equals(m[1], enemy.Uid) && Equals(m[2], pid) && m[9] is long by && skills.Contains((int)by);
        }
        Expect(ticked, "Schaden über Zeit trifft den Gegner (348, Art 2)");
        Expect(shown && struck, "der Gegner greift mit einer eigenen Fähigkeit an");

        // Choices of class 1
        await Say("!level 73");
        await c.Send(0xFF, Pickle.Pack(Combat.Choose, 201, 1, 1, 1));
        Expect(await Get(Combat.ChoiceMade) is [_, 201L, 1L, 1L, 1L] && await Get(Talents.Add) is [_, var one, 1020036L, 1L] && Equals(one, pid), "ein Talent wird gewählt (326, 448)");
        await c.Send(0xFF, Pickle.Pack(Combat.Choose, 201, 2, 1, 1));
        Expect(await Get(Talents.Remove, Talents.Add) is [72L, _, 1020036L] && await Get(Talents.Add) is [_, _, 1020035L, 1L], "eine andere Wahl ersetzt es (72)");
        await c.Send(0xFF, Pickle.Pack(Combat.Choose, 101, 1, 1, 1)); // another class
        await c.Send(0xFF, Pickle.Pack(Combat.Choose, 201, 3, 1, 1)); // no such option
        await c.Send(0xFF, Pickle.Pack(Combat.Choose, 211, 1, 2, 3));
        Expect(await Get(Combat.ChoiceMade) is [_, 211L, 1L, 2L, 3L], "ungültige Wünsche bleiben ohne Antwort");
        await c.Send(0xFF, Pickle.Pack(Talents.Look, pid));
        Expect((await Get(Talents.Theirs))[2] is LuaTable seen && Pickle.Pack(seen).AsSpan().SequenceEqual(Pickle.Pack(Combat.Choices(Combat.Choices(null, 1, 1, 201, 2), 2, 3, 211, 1))), "die Auswahl eines anderen ansehen (526)");

        c.WithTalents = true;
        await c.Send(World.ClientLeave, []);
        await Get(World.LogoutMessage);
        await c.Send(0xFF, Pickle.Pack(10, pid));
        await Get(World.LoadSceneMessage);
        await c.Send(World.ClientEnter, new byte[21]);
        byte[] entered;
        do entered = await c.Next(); while (c.LastType != World.SyncEnter);
        var expected = new Props();
        expected.Add(Combat.Chosen, Combat.Choices(Combat.Choices(null, 1, 1, 201, 2), 2, 3, 211, 1));
        Expect(entered.AsSpan().IndexOf(expected.ToArray()) >= 0, "Talente bleiben beim erneuten Anmelden (494)");
        var all = (LuaTable)(await Get(Talents.All))[2]!;
        Expect(all.Array.OfType<LuaTable>().Any(p => Equals(p["passive_skill_id"], 1020035L)) && !all.Array.OfType<LuaTable>().Any(p => Equals(p["passive_skill_id"], 1020036L)), "und wirken wieder (310)");

        c.WithTalents = false;
        await Say("!karte 3"); await Get(772); await c.Send(World.ClientEnter, new byte[21]); await Get(546);
        // The client builds its bars when it hears of the other way of fighting: the passives of the old one have to be gone by then
        async Task<bool> GoesBefore(int way)
        {
            await c.Send(0xFF, Pickle.Pack(Combat.ChangeMastery, way));
            bool gone = false;
            while (true)
            {
                var f = await c.Next();
                gone |= c.LastType == World.ScriptFrame && Pickle.Unpack(f) is [72L, _, 1020035L];
                if (c.LastType == World.SyncUpdate && f.AsSpan().SequenceEqual(World.Fights(pid, way - 1))) return gone;
                // The fight before may last longer on a busy computer
                if (c.LastType == World.ScriptFrame && Pickle.Unpack(f) is [378L, _, _, string said, ..] && said.Contains("Not possible during a fight")) { await Task.Delay(500); await c.Send(0xFF, Pickle.Pack(Combat.ChangeMastery, way)); }
            }
        }
        Expect(await GoesBefore(2), "beim Wechsel der Kampfart geht das alte Talent zuerst (72 vor Eigenschaft 7)");
        async Task<bool> Back() { while (true) if (await Get(Talents.Add) is [_, _, 1020035L, 1L]) return true; } // among those that come with its skills
        Expect(!await GoesBefore(1) && await Back(), "und kommt mit der alten Kampfart zurück");
        await Say("!level 1");
        await Say("!buff 1034052"); // the steps with a second player look for it, entering again has ended the first one
        await Get(Buffs.Begin);
        await Task.Delay(200);
        await c.Send(World.ClientTimeSync, new byte[13]);
        do await c.Next(); while (c.LastType != World.TimeSync);
    }
}
