using System.Buffers.Binary;

namespace CloudriseReborn;

/// <summary>Skills, enemies, buffs, qi, cooldowns and charges.</summary>
static partial class SelfTest
{
    /// <summary>One quest that asks to defeat an enemy: skills, damage, death.</summary>
    static async Task Fighting(Peer c, Fight fight)
    {
        var updates = new List<byte[]>();
        // The client takes the hostile factions from message 658 and paints every other NPC as neutral, which skills with a target refuse.
        var hostile = World.Factions(null).Array.OfType<LuaTable>().Where(f => f["versus_val"] is -1L).Select(f => (long)f["orgid"]!).ToHashSet();
        bool Hostile(Quests.Npc n, double? health)
        {
            var frame = World.EnterNpc(n, health);
            return hostile.Any(f => { var p = new Props(); p.Add(42, f); return frame.AsSpan().IndexOf(p.ToArray()) >= 0; });
        }
        Expect(Quests.Enemies.Values.SelectMany(e => e).All(n => Hostile(n, 1.0)) && Enumerable.Range(1, 5000).All(m => Quests.On(m).All(n => !Hostile(n, null))), "Gegner gelten beim Client als feindlich, andere NPCs nicht");
        Expect(c.Reputations > 0, "und der Client bekommt die Liste dazu");
        Expect(c.Chapters > 0, "er bekommt auch die Belohnungen der Kapitel, ohne die er keines zeigt (265)");
        async Task<object?[]> Get(long id)
        {
            while (true)
            {
                var p = await c.Next();
                if (c.LastType == World.SyncUpdate) updates.Add(p);
                if (c.LastType == 0 && Pickle.Unpack(p) is var m && Equals(m[0], id)) return m;
            }
        }
        async Task Go(int tid) { await c.Send(0xFF, Pickle.Pack(115, 0, "!npc " + tid)); await Get(772); await c.Send(3, new byte[21]); await Get(546); await Task.Delay(100); }
        var s = new Quests.State(1) { Level = Levels.Last };
        var (id, q) = Quests.All.First(x => x.Value.AcceptNpc != 0 && x.Value.SubmitNpc != 0 && x.Value.Goals is [{ Kind: "TargetMonster" }] && x.Value.Goals[0].Map == x.Value.Map && x.Value.SubmitMap == x.Value.Map
            && s.CanAccept(x.Key) && Quests.All.All(o => o.Key == x.Key || o.Value.AcceptNpc != x.Value.AcceptNpc));
        await Go(q.AcceptNpc);
        await c.Send(0xFF, Pickle.Pack(307, id, 0));
        Expect(Equals((await Get(636))[0], 636L), $"Quest {id} mit Gegner angenommen");
        await c.Send(0xFF, Pickle.Pack(115, 0, "!stufe 1")); // weak enough that the enemy gets to strike, but it does not come alone
        await c.Send(0xFF, Pickle.Pack(115, 0, "!gear 10"));
        var enemy = Quests.Enemies[q.Map].First(n => q.Goals[0].Tids.Contains(n.Tid));
        double offset = 200;
        Task Stand() => c.Send(0xFF, Pickle.Pack(97, new LuaTable().Set("x", enemy.X - offset).Set("y", (double)enemy.Y).Set("z", (double)enemy.Z)));
        await Stand();
        var cast = new byte[233];
        BinaryPrimitives.WriteInt32LittleEndian(cast.AsSpan(165), 1032011); // hits everything in a box in front of the player
        double damage = 0;
        bool back = false;
        double hurt = 1;
        long self = 0;
        while (damage < Stats.EnemyHealth(enemy.Level) * enemy.Size)
        {
            // With half of its health left it gets its turn first, some of its attacks take their time.
            if (back || damage < Stats.EnemyHealth(enemy.Level) / 2) await c.Send(9, cast);
            var hit = await Get(348);
            if (!Equals(hit[2], enemy.Uid) && Quests.Enemies[q.Map].Any(n => Equals(hit[2], n.Uid))) continue; // the box reaches others behind it
            if (!Equals(hit[2], enemy.Uid)) // it fights back
            {
                back = true;
                self = (long)hit[2]!;
                hurt = BinaryPrimitives.ReadDoubleLittleEndian((await c.Next()).AsSpan(10));
                fight.OtherRules = Config.Now.Enemies with { Damage = 0.05 }; // without equipment the fight takes longer than the figure could bear. Only here: other checks run at the same time
                continue;
            }
            if (damage == 0) Expect(Equals(hit[2], enemy.Uid) && (await c.Next()) is var f && c.LastType == 10 && BinaryPrimitives.ReadInt64LittleEndian(f) == enemy.Uid, "Treffer und neue Lebenspunkte kommen an");
            damage -= Convert.ToDouble(hit[7]);
            await Task.Delay(300);
        }
        fight.OtherRules = null;
        await Task.Delay(50);
        await Stand();
        Expect(Equals(((LuaTable)(await Get(100))[1]!)["status"], 4L), "Gegner besiegt, Questziel erfüllt");
        Expect(back, "der Gegner hat sich gewehrt");
        int at = updates.FindIndex(f => f.AsSpan().SequenceEqual(World.Aim(enemy.Uid, self)));
        Expect(at >= 0 && updates.FindIndex(at, f => f.AsSpan().SequenceEqual(World.Aim(enemy.Uid, 0))) > at, "alle sehen, auf wen ein Gegner losgeht, bis er besiegt ist (185)");
        async Task<(double Part, bool Fighting)> Life()
        {
            while (true)
                if ((await c.Next()) is { Length: 20 } f && c.LastType == World.SyncUpdate && BinaryPrimitives.ReadInt64LittleEndian(f) == self && BinaryPrimitives.ReadUInt16LittleEndian(f.AsSpan(8)) == (300 | 7 << 12))
                    return (BinaryPrimitives.ReadDoubleLittleEndian(f.AsSpan(10)), f.AsSpan().SequenceEqual(World.Health(self, BinaryPrimitives.ReadDoubleLittleEndian(f.AsSpan(10)), true)));
        }
        BinaryPrimitives.WriteInt32LittleEndian(cast.AsSpan(165), Combat.AnyHeal);
        await c.Send(9, cast);
        var healed = await Get(348);
        while (!Equals(healed[1], self) || !Equals(healed[2], self)) // others the box has reached still fight back, and a blow of his own may land late
        {
            if (Equals(healed[2], self)) hurt = BinaryPrimitives.ReadDoubleLittleEndian((await c.Next()).AsSpan(10));
            healed = await Get(348);
        }
        Expect(Equals(healed[1], self) && Equals(healed[2], self) && Convert.ToDouble(healed[7]) >= 1 && Equals(healed[9], (long)Combat.AnyHeal), "Heilung als Zahl (348, positiv)");
        var life = await Life();
        Expect(life.Fighting && life.Part > hurt, $"Heilung wirkt ({hurt:0.00} auf {life.Part:0.00})");
        async Task<object?[]> Own(long id) { while (true) if (await Get(id) is var m && Equals(m[1], self)) return m; } // the enemies hit before have buffs, too
        // Leave the reach of other enemies caught by the area attack. A hit would cancel sprint.
        offset = 8000;
        await Stand();
        BinaryPrimitives.WriteInt32LittleEndian(cast.AsSpan(165), Combat.SprintSkill);
        await c.Send(9, cast);
        var sprint = await Own(Buffs.Begin);
        Expect(Equals(sprint[1], self) && Equals(sprint[10], (long)Combat.SprintBuff), "Sprint bringt seinen Buff");
        foreach (int move in new[] { 1000060, 1000061 })
        {
            BinaryPrimitives.WriteInt32LittleEndian(cast.AsSpan(165), move);
            await c.Send(9, cast);
        }
        var glide = await Own(Buffs.Begin);
        Expect(glide[10] is (long)Combat.GlideBuff && glide[6] is true, "Shift startet den Gleitbuff");
        Expect(Equals((await Own(Buffs.End))[2], glide[11]), "Landung beendet Gleiten");
        var landing = await Own(Buffs.Begin);
        Expect(updates.Any(f => f.SequenceEqual(World.GlideGravity(self, true))) && updates.Any(f => f.SequenceEqual(World.GlideGravity(self, false))), "Schwerkraft beim Gleiten und nach der Landung");
        Expect(landing[10] is (long)Combat.LandingBuff && landing[4] is 1000L && landing[6] is true, "Landung aktiviert den Folgesprung");
        var landed = await Own(Buffs.End);
        Expect(Equals(landed[2], landing[11]), $"Folgesprung endet nach einer Sekunde ({string.Join(' ', landed)}, Sprint {sprint[11]}, Landung {landing[11]})");
        await Task.Delay(1200);
        await Stand();
        Expect(Equals((await Own(Buffs.End))[2], sprint[11]), "im Stehen endet der Sprint");
        // A buff on the player itself: 30 % faster for 20 seconds, then a map change
        BinaryPrimitives.WriteInt32LittleEndian(cast.AsSpan(165), 1033053);
        long Now() => DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        long asked = Now(); // the answer may take long on a busy computer
        await c.Send(9, cast);
        var buff = await Own(Buffs.Begin);
        Expect(Equals(buff[1], self) && Equals(buff[4], 20000L) && Equals(buff[8], self) && Equals(buff[10], 1034052L) && (long)buff[5]! - asked > 19000 && (long)buff[5]! - Now() <= 20000, "ein Buff beginnt (567)");
        while (true) if ((await c.Next()).AsSpan().SequenceEqual(World.Pace(self, 1.3)) && c.LastType == World.SyncUpdate) break;
        Expect(true, "er macht schneller");
        BuffRules();
        const int Costs = 1012008; // 25 qi
        var qi = new Resources(1, false);
        BinaryPrimitives.WriteInt32LittleEndian(cast.AsSpan(165), Costs);
        qi.Pay(Costs);
        Expect(qi.Qi == 75, "eine Fähigkeit kostet Qi");
        async Task<int> Qi() { while (true) if ((await c.Next()) is { Length: > 14 } f && c.LastType == World.SyncUpdate && f.AsSpan(8, 5).SequenceEqual(World.Resource(0, qi).AsSpan(8, 5))) return f[13]; }
        int has = await Qi(); // the fight has used it up
        for (int more; has < 30; has = more) Expect((more = await Qi()) > has, "Qi kommt mit der Zeit zurück");
        await c.Send(9, cast);
        Expect(await Qi() < has, "der Client erfährt die Kosten");
        var sword = new Resources(2, false);
        int full = (int)sword.Points;
        sword.Rest(60000, new(true));
        sword.Gain(Resources.OfPoints, 1, 0);
        Expect(full == 5 && sword.Points == 5, "Punkte einer Klasse haben ein Maximum");
        const int Rests = 1033011; // 1.5 seconds
        BinaryPrimitives.WriteInt32LittleEndian(cast.AsSpan(165), Rests);
        asked = Now();
        await c.Send(9, cast); await c.Send(9, cast);
        var early = await Get(Cooldowns.One);
        Expect(Equals(early[2], (long)Rests) && (long)early[3]! - asked > 500 && (long)early[3]! - Now() <= 1500, "Abklingzeit: zu früh wird abgelehnt");
        await Task.Delay(1600);
        await c.Send(9, cast); await c.Send(9, cast);
        Expect((long)(await Get(Cooldowns.One))[3]! > (long)early[3]!, "Abklingzeit: danach geht es wieder");
        const int Charged = 1033013; // 4 charges, one comes back in 9 seconds
        BinaryPrimitives.WriteInt32LittleEndian(cast.AsSpan(165), Charged);
        int pause = Combat.SharedBy(Charged).Select(s => s.Time).Append(0).Max() + 60; // between two of them, all skills like this one rest for a moment
        await Task.Delay(pause);
        long used = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        for (int i = 0; i < 5; i++) { await c.Send(9, cast); await Task.Delay(pause); }
        var none = (LuaTable)((LuaTable)(await Get(Cooldowns.SomeCharges))[1]!)[(long)Charged]!;
        Expect(Equals(none["curr_layer"], 0L) && (long)none["end_time"]! - used is > 8000 and <= 9500 && (long)none["end_time"]! - (long)none["start_time"]! == 9000, "nach 4 Ladungen ist Schluss (460)");
        await c.Send(0xFF, Pickle.Pack(115, 0, "!karte 3")); await Get(772); await c.Send(3, new byte[21]); await Get(546);
        Expect(Equals(((LuaTable)((LuaTable)(await Get(Cooldowns.AllCharges))[1]!)[(long)Charged]!)["end_time"], none["end_time"]), "der Kartenwechsel füllt sie nicht auf (149)");
        await Task.Delay(200);
        await c.Send(2, new byte[13]);
        while (true) if ((await c.Next()).Length == 12 && c.LastType == 2) break; // what else map 3 has to show
    }

    static void BuffRules()
    {
        var sent = new List<object?[]>();
        var b = new Buffs((_, m) => sent.Add(m));
        b.Give(7, 1034070, 1, 0, 1);
        Expect(b.IsSlowed(7) && !b.IsHelpless(7) && !b.IsSlowed(8), "ein Buff verlangsamt");
        b.Give(7, 1034066, 1, 2000, 1);
        Expect(b.IsHelpless(7) && Equals(sent[1][4], 2000), "ein anderer betäubt, so lange wie die Fähigkeit sagt");
        b.Give(7, 1011021, 3, 0, 1); b.Give(7, 1011021, 3, 0, 1);
        Expect(Math.Abs(b.Sum(7, Buffs.Armor) - 0.1) < 1e-9 && Equals(sent[2][11], sent[3][11]) && Equals(sent[3][9], 5), "Stapel zählen bis zum Höchstwert, die Kennung bleibt");
        b.Give(8, 1025016, 1, 0, 8);
        Expect(Math.Abs(b.Through(8) - 0.6) < 1e-9, "Schutz mindert Schaden");
        b.Give(8, 1034086, 1, 1, 8);
        Thread.Sleep(20);
        Expect(b.Expire() is [8] && Equals(sent[^1][0], Buffs.End) && b.Has(8, 1025016), "nach Ablauf endet nur dieser Buff (612)");
        b.Clear(7);
        Expect(!b.IsHelpless(7) && b.Of(7).Length == 0 && b.Of(8).Length == 1, "Tod beendet alle");
    }
}
