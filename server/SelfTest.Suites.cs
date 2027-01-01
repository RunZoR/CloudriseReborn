using System.Net;
using System.Net.Sockets;

namespace CloudriseReborn;

/// <summary>What pieces of equipment give because they belong together: the rules, and over the connection.</summary>
static partial class SelfTest
{
    /// <summary>One piece of a set for each place it can fill, for this class.</summary>
    static (int Tid, int Slot)[] PiecesOf(int set, int vocation, int most = int.MaxValue)
    {
        var all = Suites.Data.Pieces.Where(p => p.Value == set && Items.For(p.Key, vocation) && Equips.Of(p.Key)!.Level <= most).Select(p => p.Key).Order().ToArray();
        return [.. Enumerable.Range(1, 22).Select(s => (Tid: all.FirstOrDefault(t => (Items.Of(t)!.Slots & 1 << s) != 0), Slot: s)).Where(p => p.Tid != 0)];
    }

    static void PutOn(Bag bag, int tid, int slot)
    {
        bag.Give(tid, 1);
        int at = Enumerable.Range(1, 32).First(s => bag.At(Bag.Pack, s)?.Tid == tid);
        if (!bag.Move(Bag.Pack, at, bag.Worn, slot)) throw new InvalidOperationException($"{tid} does not go to {slot}");
    }

    static void SuiteRules()
    {
        const int Hero = 1; // the class of the characters below
        const string Life = "prop_num_add_hp_max";
        var all = Suites.Data;
        Expect(all.Sets.Count >= 60 && all.Pieces.Count > 1000 && all.Pieces.Values.All(all.Sets.ContainsKey) && all.Sets.Values.All(s => s.Length > 0 && s.All(b => b.Pieces is >= 2 and <= 22 && b.Gives.Count > 0 && b.Gives.Values.All(g => g.Length > 0))),
            $"Set-Boni: {all.Sets.Count} Sets mit {all.Pieces.Count} Teilen, keine Stufe ist leer");
        Expect(all.Sets.Values.SelectMany(s => s).SelectMany(b => b.Gives.Keys).Where(p => p.StartsWith(Suites.Special, StringComparison.Ordinal)).All(p => Combat.PassiveOf(all.Passives.GetValueOrDefault(p)) is not null), "Set-Boni: jede besondere Wirkung hat ihre passive Fähigkeit");

        // Jewellery: the main attribute with two pieces, health with three
        var jewels = all.Sets.First(s => s.Value.Any(b => b is { Pieces: 3 } && b.Gives.ContainsKey(Life)) && PiecesOf(s.Key, Hero).Length >= 3).Key;
        double[][] life = all.Sets[jewels].Single(b => b.Pieces == 3).Gives[Life];
        int[] levels = [.. all.Pieces.Where(p => p.Value == jewels && Items.For(p.Key, Hero)).Select(p => Equips.Of(p.Key)!.Level).Distinct().Order()];
        int At(int level) => all.Pieces.First(p => p.Value == jewels && Items.For(p.Key, Hero) && Equips.Of(p.Key)!.Level == level).Key;
        var (low, high) = (At(levels[0]), At(levels[^1]));
        double Of(params int[] worn) => Suites.Gains(worn).GetValueOrDefault(Life);
        Expect(Of(low, low) == 0 && Of(low, low, low) == life[0][1] && Suites.Gains([low]).Count == 0 && Suites.Gains([low, low]).Count == 1 && Suites.Gains([low, low, low, Weapon]).Count == 2, "Set-Boni: ein Teil zu wenig gibt nichts, die Schwelle zählt genau");
        int Average(params int[] l) => l.Sum() / l.Length;
        Expect(Of(low, low, high) == Suites.At(life, Average(levels[0], levels[0], levels[^1])) && Of(low, low, high) > Of(low, low, low) && Of(low, low, high) <= Of(high, high, high), "Set-Boni: die Größe geht nach der mittleren Stufe der getragenen Teile");
        Expect(Suites.At([[10, 2], [15, 3]], 9) == 0 && Suites.At([[10, 2], [15, 3]], 14) == 2 && Suites.At([[10, 2], [15, 3]], 15) == 3 && Suites.At([[10, 2], [15, 3]], 400) == 3, "Set-Boni: unter der ersten Stufe nichts, dazwischen die letzte");
        // 10, 15 and 19 make 14 and not 15: the client leaves the fraction out
        var odd = (from a in levels from b in levels from c in levels let sum = a + b + c where sum % 3 != 0 && Suites.At(life, sum / 3) != Suites.At(life, sum / 3 + 1) select new[] { a, b, c }).FirstOrDefault();
        if (odd is not null) Expect(Of([.. odd.Select(At)]) == Suites.At(life, odd.Sum() / 3), $"Set-Boni: der Durchschnitt wird abgerundet ({string.Join(", ", odd)})");
        Expect(Suites.Gains([high, high, high], levels[0])[Life] == Of(low, low, low) && Suites.Gains([high, high, high], 999)[Life] == Of(high, high, high), "Set-Boni: wo Ausrüstung nur bis zu einer Stufe zählt, gilt das auch hier");

        // Worn: with one piece at a time nothing belongs together, so what all of them give at once is more by exactly the bonus
        Bag Dressed(IEnumerable<(int Tid, int Slot)> pieces, int level = Levels.Last)
        {
            var bag = Bag.From(null, Hero);
            bag.SetLevel(level);
            foreach (int s in Enumerable.Range(1, 22).Where(s => bag.At(bag.Worn, s) is not null).ToArray()) bag.TakeOff(s, Bag.Pack, null);
            foreach (var (tid, slot) in pieces) PutOn(bag, tid, slot);
            bag.News();
            return bag;
        }
        var three = PiecesOf(jewels, Hero)[..3];
        var worn = Dressed(three);
        double bonus = worn.OfSuites()[Life], together = worn.Stats().Health, naked = Dressed([]).Stats().Health;
        double each = 0;
        foreach (var (_, slot) in three)
        {
            // The values of a piece are drawn once and stay with it, so it has to be the same one
            var alone = Bag.From(worn.Save(), Hero);
            foreach (var (_, other) in three) if (other != slot) alone.TakeOff(other, Bag.Pack, null);
            each += alone.Stats().Health - naked;
        }
        Expect(bonus > 0 && Math.Abs(together - naked - each - bonus) <= 3, $"Set-Boni: das Leben steigt genau einmal um den Bonus ({together} = {naked} + {each} + {bonus})");
        Expect(worn.TakeOff(three[0].Slot, Bag.Pack, null) && worn.WornChanged && !worn.OfSuites().ContainsKey(Life) && worn.OfSuites().Count == 1, "Set-Boni: ein Teil abgelegt, und der Bonus dafür ist weg");
        PutOnAgain(worn, three[0]);
        Expect(worn.OfSuites()[Life] == bonus && worn.Stats().Health == together, "Set-Boni: wieder angelegt ist er wieder da");
        var kept = Bag.From(worn.Save(), Hero);
        Expect(kept.OfSuites().SequenceEqual(worn.OfSuites()) && kept.Stats().Health == together, "Set-Boni: nach einem Neustart zählt dasselbe");
        worn.Most = levels[0];
        Expect(worn.OfSuites()[Life] == Suites.At(life, Math.Min(levels[0], three.Sum(p => Equips.Of(p.Tid)!.Level) / 3)), "Set-Boni: die Grenze eines Dungeons gilt für den Charakter");
        worn.Most = 0;
        worn.WearSet(Bag.FirstSet + 1);
        Expect(worn.OfSuites().Count == 0, "Set-Boni: was in einem anderen gespeicherten Set liegt, zählt nicht");
        worn.WearSet(Bag.FirstSet);
        Expect(worn.OfSuites()[Life] == bonus, "Set-Boni: nach dem Zurückwechseln zählt es wieder");

        // Armour with special effects, and what six pieces give
        int armour = all.Sets.First(s => s.Value.Length == 3 && s.Value[0].Gives.Keys.Single().StartsWith(Suites.Special, StringComparison.Ordinal) && PiecesOf(s.Key, Hero).Length >= 6).Key;
        var six = PiecesOf(armour, Hero)[..6];
        int[] Passives(int count, int level) => Dressed(six[..count], level).SuitePassives();
        Expect(Passives(1, 108).Length == 0 && Passives(2, 108).Length == 1 && Passives(3, 108).Length == 1 && Passives(4, 108).Length == 2 && Passives(6, 108).Length == 2, "Set-Boni: besondere Wirkungen mit zwei und vier Teilen");
        Expect(Passives(6, Suites.FadesAt - 1).Length == 2 && Passives(6, Suites.FadesAt).Length == 0, "Set-Boni: auf der letzten großen Stufe wirken die besonderen nicht mehr, wie der Client es sagt");
        Expect(Dressed(six).OfSuites().Keys.Any(k => k.StartsWith("prop_num_add_main", StringComparison.Ordinal)) && !Dressed(six[..5]).OfSuites().Keys.Any(k => k.StartsWith("prop_num_add_main", StringComparison.Ordinal)), "Set-Boni: das Hauptattribut erst mit dem sechsten Teil");

        // Strengthening makes the piece better, not the bonus. What is worn out completely belongs to nothing any more
        var suit = Dressed(six);
        var before = suit.OfSuites();
        int strong = six.First(p => Forge.NextOf(p.Tid, 0) is not null).Slot;
        var needs = Forge.NextOf(six.First(p => p.Slot == strong).Tid, 0)!;
        double weaker = suit.Stats().Health + suit.Stats().Attack;
        suit.Give(needs.Material, needs.Count);
        suit.Pay(needs.Money);
        Expect(suit.Strengthen(suit.Worn, strong) == true && suit.UpgradeAt(suit.Worn, strong)!.Strength == 1 && suit.OfSuites().SequenceEqual(before) && suit.Stats().Health + suit.Stats().Attack > weaker, "Set-Boni: verstärkt zählt das Teil weiter, der Bonus bleibt gleich");
        suit.WearOut(100);
        Expect(suit.OfSuites().Count == 0, "Set-Boni: völlig abgenutzte Teile zählen nicht mit");

        // For gatherers and treasure hunters
        (int Tid, int Slot)[] For(string prop) => PiecesOf(all.Sets.First(s => s.Value.Any(b => b.Gives.ContainsKey(prop))).Key, Hero);
        var (gatherer, hunter, plain) = (For("prop_num_rat_collect_num"), For("prop_num_rat_treasure_extra"), Dressed([]));
        Expect(Game.MoreFinds(Dressed(gatherer[..1])) == 0 && Game.MoreFinds(Dressed(gatherer[..2])) == 0.05 && Game.GatherTimeOf(Dressed(gatherer[..3])) == Game.GatherTimeOf(plain) && Game.GatherTimeOf(Dressed(gatherer[..4])) == (int)(Game.GatherTimeOf(plain) * 0.85), "Set-Boni: wer sammelt, findet öfter mehr und ist schneller");
        Expect(Math.Abs(Game.ExtraOf(Dressed(hunter[..2])) - Game.ExtraOf(plain) - 0.05) < 1e-9 && Game.DigTimeOf(Dressed(hunter[..3])) == Game.DigTimeOf(plain) && Game.DigTimeOf(Dressed(hunter[..4])) == (int)(Game.DigTimeOf(plain) * 0.7)
            && Game.AccuracyOf(Dressed(hunter[..5])) == Game.AccuracyOf(plain) && Math.Abs(Game.AccuracyOf(Dressed(hunter[..6])) - Game.AccuracyOf(plain) - 0.15) < 1e-9, "Set-Boni: Schatzsucher graben schneller und sehen den Ort genauer");

        static void PutOnAgain(Bag bag, (int Tid, int Slot) piece) => bag.Move(Bag.Pack, Enumerable.Range(1, 32).First(s => bag.At(Bag.Pack, s)?.Tid == piece.Tid), bag.Worn, piece.Slot);
    }

    /// <summary>The effects themselves are programs and rows of the client. Two of them as an example: one that makes a skill cheaper, one that makes blows on marked targets stronger.</summary>
    static async Task SuiteEffects()
    {
        const int Cheaper = 1130001, Marked = 1220002, Mark = 1025039;
        var (bare, fitted) = (new Perks([]), new Perks([Cheaper]));
        Expect(Combat.AllOf(2).Any(s => bare.Costs(s.Id) is { Length: > 0 } was && fitted.Costs(s.Id).Zip(was).Any(c => c.First.Value < c.Second.Value)), "Set-Boni: eine Wirkung macht eine Fähigkeit billiger");
        if (Library.Open() is not { } real) { Console.WriteLine("     ohne Programme: die Wirkung auf markierte Ziele wird übersprungen"); return; }
        // Ten times the damage instead of five percent more, or chance would hide it
        var library = new Library(real.Program, (kind, id) =>
        {
            if ((kind, id) != ("passive", Marked) || real.Row(kind, id)?.Copy(true) is not { } row) return real.Row(kind, id);
            row["custom_params"] = new Lua.Table { ["rate"] = 9.0 };
            return row;
        });
        int skill = Combat.AllOf(1).First(s => !s.Passive && s.Mastery is 0 or 1 && Combat.HitsOf(s.Id) is { Hits: [{ Ratio: > 0 }], Range: > 200 } && Combat.CostsOf(s.Id).Length == 0 && !After.ContainsKey(s.Id) && !Rushes.Contains(s.Id)).Id;
        // Sure of his blows: one in five is seen through otherwise and keeps less than a third
        var sure = new Stats(1, Levels.Last, [], new Dictionary<string, double> { ["prop_num_add_con_lv"] = 1e6 });
        async Task<double> Hurts(bool passive, bool mark)
        {
            const long pid = 1;
            Place at = new(5, 0, 0, 0, 0);
            var purse = new Resources(1, false);
            purse.Fill();
            var fight = new Fight((_, _, _, _) => { }, (_, _, _) => { }, (_, _) => { }, id => id == pid ? at : null, (_, _, _) => { }, _ => sure, _ => purse, (_, _, _) => { }, (_, _, _) => { }, _ => [pid]) { AimOf = _ => 5_000_953, OtherRules = new() { Attack = false, Stroll = false } };
            fight.UsePrograms(true, library);
            fight.Know(pid, new("T", 1, 0, 100, 0, new Dictionary<long, int>(), new LuaTable(), new Dictionary<(int, bool), int>()));
            fight.Learn(pid, new Perks(passive ? [Marked] : []));
            var enemy = fight.Add(new(615, 5_000_953, 150, 0, 0, 180, []) { Size = 1e9, Dummy = true }, 5);
            if (mark) fight.Bestow(enemy.Npc.Uid, pid, Mark);
            using var stop = new CancellationTokenSource();
            var running = fight.Run(stop.Token);
            var body = new byte[49];
            BitConverter.TryWriteBytes(body, skill);
            BitConverter.TryWriteBytes(body.AsSpan(4), enemy.Npc.Uid);
            fight.Cast(pid, at, new(skill, enemy.Npc.Uid, body));
            double damage = 0;
            for (int i = 0; i < 500 && damage == 0; i++) { await Task.Delay(20); damage = enemy.Practised.TryGetValue(pid, out var hit) ? hit.Damage : 0; }
            stop.Cancel();
            await running;
            fight.UsePrograms(false);
            return damage;
        }
        double[] got = await Task.WhenAll(Hurts(true, true), Hurts(true, false), Hurts(false, true));
        Expect(got[1] > 0 && got[2] > 0 && got[0] > 4 * Math.Max(got[1], got[2]), $"Set-Boni: eine Wirkung trifft markierte Ziele härter, andere nicht ({skill}: {string.Join(", ", got.Select(g => $"{g:0}"))})");
    }

    /// <summary>The client hears of the passives and the health with each change, and has them again after signing in.</summary>
    static async Task SuitesWorn(Game game, IPEndPoint address, Accounts accounts, string dir, CancellationToken stop)
    {
        const int First = Bag.FirstSet, Pack = Bag.Pack;
        accounts.SetPassword("Suites", "ein gutes Wort", true);
        async Task<object?[]> Get(Peer p, long id) { while (true) if (await p.Next() is var f && p.LastType == 0 && Pickle.Unpack(f) is var m && Equals(m[0], id)) return m; }
        async Task<(List<object?[]> Said, List<byte[]> Updates)> Do(Peer p, params object?[] m)
        {
            var (said, updates) = (new List<object?[]>(), new List<byte[]>());
            if (m.Length > 0) await p.Send(0xFF, Pickle.Pack(m));
            await p.Send(2, new byte[13]);
            while (true)
            {
                var f = await p.Next();
                if (p.LastType == World.TimeSync) return (said, updates);
                if (p.LastType == 0) said.Add(Pickle.Unpack(f));
                if (p.LastType == World.SyncUpdate) updates.Add(f);
            }
        }
        async Task<(Peer P, TcpClient Tcp, long Pid, long[] Passives)> Join(long pid = 0)
        {
            var (p, tcp, _) = await Enter(address, accounts.Issue(accounts.Find("Suites")!, IPAddress.Loopback), "Suites", stop);
            if (pid == 0)
            {
                await p.Send(0xFF, Pickle.Pack(304, new LuaTable().Set("prop_base_name", "Garnitur").Set("prop_base_vocation", 1).Set("prop_base_skeleton", 1)));
                pid = (long)((LuaTable)(await Get(p, 628))[1]!)["pid"]!;
            }
            p.WithTalents = true;
            await p.Send(0xFF, Pickle.Pack(10, pid));
            await Get(p, 772);
            await p.Send(3, new byte[21]);
            var told = (LuaTable)(await Get(p, Talents.All))[2]!;
            return (p, tcp, pid, [.. told.Array.OfType<LuaTable>().Select(t => (long)t["passive_skill_id"]!)]);
        }
        static long[] Heard(List<object?[]> said, int what) => [.. said.Where(m => Equals(m[0], (long)what)).Select(m => (long)m[2]!)];
        static bool Shows(List<byte[]> updates, double health) { var p = new Props(); p.Add(304, (long)health); var part = p.ToArray(); return updates.Any(f => f.AsSpan().IndexOf(part) >= 0); }

        var (player, tcp, pid, had) = await Join();
        await Do(player, 115, 0, "!level 72");
        int set = Suites.Data.Sets.First(s => s.Value.Length == 3 && s.Value[0].Gives.Keys.Single().StartsWith(Suites.Special, StringComparison.Ordinal) && PiecesOf(s.Key, 1).Length >= 6).Key;
        var pieces = PiecesOf(set, 1)[..4];
        long[] special = [.. Suites.Data.Sets[set][..2].Select(b => (long)Suites.Data.Passives[b.Gives.Keys.Single()])];
        Expect(!had.Intersect(special).Any(), "Set-Boni: ohne die Teile kennt der Client die Wirkungen nicht");
        long last = 0; // the uid of the fourth piece
        var put = new List<(List<object?[]> Said, List<byte[]> Updates)>();
        foreach (var (tid, slot) in pieces)
        {
            var made = (LuaTable)((LuaTable)(await Do(player, 115, 0, $"!item {tid} 1")).Said.Last(m => Equals(m[0], 12L))[1]!).Array[0]!;
            last = (long)((LuaTable)made["crt"]!)["uid"]!;
            put.Add(await Do(player, 258, last, Pack, made["slot"], First, slot));
        }
        Expect(put.All(p => p.Said.Any(m => Equals(m[0], 611L))) && Heard(put[0].Said, Talents.Add).Length == 0 && Heard(put[1].Said, Talents.Add).SequenceEqual([special[0]]) && Heard(put[2].Said, Talents.Add).Length == 0 && Heard(put[3].Said, Talents.Add).SequenceEqual([special[1]]),
            "Set-Boni: der Client hört beim zweiten und beim vierten Teil von der Wirkung (448)");
        Expect(put.All(p => p.Updates.Count > 0), "Set-Boni: die Werte kommen mit jedem Teil");

        // Taking off, putting on again, another saved set and back
        var (said, _) = await Do(player, 258, last, First, pieces[3].Slot, Pack, 24);
        if (!said.Any(m => Equals(m[0], 611L))) throw new InvalidOperationException("The piece was not taken off");
        Expect(Heard(said, Talents.Remove).SequenceEqual([special[1]]) && Heard(said, Talents.Add).Length == 0, "Set-Boni: abgelegt nimmt der Client sie wieder weg (72)");
        await Do(player, 258, last, Pack, 24, First, pieces[3].Slot);
        (said, _) = await Do(player, 127, First + 1);
        Expect(Heard(said, Talents.Remove).Order().SequenceEqual(special.Order()), "Set-Boni: ein anderes gespeichertes Set nimmt beide");
        (said, _) = await Do(player, 127, First);
        Expect(Heard(said, Talents.Add).Order().SequenceEqual(special.Order()), "Set-Boni: das alte bringt beide zurück");

        // Signing in again: everything at once with the other passives, nothing twice, and the health of the saved bag
        tcp.Dispose();
        var (again, tcpAgain, _, now) = await Join(pid);
        using var closing = tcpAgain;
        Expect(special.All(s => now.Count(n => n == s) == 1), "Set-Boni: nach dem Neuanmelden sind beide da (310)");
        await Do(again);
        Bag Saved() { using var saved = new Database(dir); return Bag.From((LuaTable)saved.Load("Suites").Single()[IStorage.ItemKey]!, 1); }

        // Jewellery with health for three pieces. The health the client hears is the one of the saved things
        int jewels = Suites.Data.Sets.First(s => s.Value.Any(b => b is { Pieces: 3 } && b.Gives.ContainsKey("prop_num_add_hp_max")) && PiecesOf(s.Key, 1).Length >= 3).Key;
        List<byte[]> updates = [];
        foreach (var (tid, slot) in PiecesOf(jewels, 1)[..3])
        {
            var made = (LuaTable)((LuaTable)(await Do(again, 115, 0, $"!item {tid} 1")).Said.Last(m => Equals(m[0], 12L))[1]!).Array[0]!;
            (_, updates) = await Do(again, 258, ((LuaTable)made["crt"]!)["uid"], Pack, made["slot"], First, slot);
        }
        Bag bag = Saved();
        for (int i = 0; i < 200 && !bag.OfSuites().ContainsKey("prop_num_add_hp_max"); i++) { await Task.Delay(50, stop); bag = Saved(); }
        Expect(bag.OfSuites().ContainsKey("prop_num_add_hp_max") && Shows(updates, bag.Stats().Health), $"Set-Boni: der Client bekommt das Leben mit dem Bonus ({bag.Stats().Health})");

        (said, _) = await Do(again, 115, 0, "!level 73");
        Expect(Heard(said, Talents.Remove).Intersect(special).Count() == 2, "Set-Boni: mit der letzten Stufe gehen die besonderen Wirkungen");
    }
}
