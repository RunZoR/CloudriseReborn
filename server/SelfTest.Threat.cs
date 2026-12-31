using System.Buffers.Binary;
using System.Collections.Concurrent;

namespace CloudriseReborn;

static partial class SelfTest
{
    /// <summary>Whom an enemy goes for, and what the clients hear of it: a tank, somebody who does damage and a healer against one boss.</summary>
    static async Task ThreatRules()
    {
        const long tank = 1, striker = 2, healer = 3;
        var places = new ConcurrentDictionary<long, Place>(new Dictionary<long, Place> { [tank] = new(5, 150, 0, 0, 0), [striker] = new(5, 100, 0, 0, 0), [healer] = new(5, 200, 0, 0, 0) });
        var stats = new Stats(1, Levels.First, []);
        var all = new ConcurrentQueue<object?[]>(); // what everybody sees
        var own = new ConcurrentQueue<(long Pid, object?[] Message)>(); // what one player is told
        var died = new ConcurrentQueue<long[]>();
        static void Keep(ConcurrentQueue<object?[]> into, object?[] m) { if (m[0] is 743 or 248 or 111 or 743L or 248L or 111L) into.Enqueue(m); }
        var fight = new Fight((_, _, _, _) => { }, (_, _, m) => Keep(all, m), (_, by) => died.Enqueue([.. by.Order()]), places.GetValueOrDefault, (_, _, _) => { }, _ => stats, _ => null,
            (pid, type, frame) => { if (type == World.ScriptFrame && Pickle.Unpack(frame) is [743L or 248L or 111L, ..] m) own.Enqueue((pid, m)); },
            (pid, _, frames) => { foreach (var (type, frame) in frames) if (type == World.ScriptFrame && Pickle.Unpack(frame) is [743L, ..] m) own.Enqueue((pid, m)); }, _ => [.. places.Keys]) { OtherRules = new() { Attack = false, Stroll = false } };
        void Know(long pid, int vocation) => fight.Know(pid, new("T" + pid, vocation, 1, Levels.First, 0, new Dictionary<long, int>(), new LuaTable(), new Dictionary<(int, bool), int>()));
        Know(tank, 1); Know(striker, 2); Know(healer, 3);
        var boss = fight.Add(new(990020, 990020, 0, 0, 0, 0, []) { Boss = true, Size = 100_000 }, 5);
        long uid = boss.Npc.Uid;
        using var end = new CancellationTokenSource();
        var running = fight.Run(end.Token);
        async Task Until(Func<bool> done) { for (int i = 0; i < 500 && !done(); i++) await Task.Delay(10); }
        async Task Use(long pid, int skill, long target)
        {
            var body = new byte[60];
            BinaryPrimitives.WriteInt32LittleEndian(body, skill);
            BinaryPrimitives.WriteInt64LittleEndian(body.AsSpan(4), target);
            fight.Cast(pid, places[pid], new(skill, target, body));
            await Task.Delay(1100); // longer than the hit takes
        }
        double Of(long pid) => boss.Threat.GetValueOrDefault(pid);
        bool Heard(long pid, bool comes) => all.Any(m => m[0] is 248 && m[1] is long e && e == uid && m[2] is long p && p == pid && m[3] is null != comes);
        int blow = Combat.AnyBlow;

        await Use(striker, blow, uid);
        await Until(() => Heard(striker, true)); // on a busy computer both blows could come before the first news, and then no value would change afterwards
        await Use(striker, blow, uid);
        await Until(() => boss.Aim == striker);
        Expect(boss.Aim == striker && Of(striker) > 0 && Of(tank) == 0, "Bedrohung: ein Gegner wendet sich gegen den, der ihm schadet");
        Expect(Heard(striker, true) && own.Any(o => o.Pid == striker && o.Message is [248L, 2L, long e, 1L] && e == uid), "Bedrohung: alle hören, wer auf seiner Liste steht, und der Spieler, wer auf seiner eigenen");
        await Use(tank, blow, uid);
        await Until(() => boss.Aim == tank);
        Expect(boss.Aim == tank && Of(tank) > Of(striker) * 1.1 && Combat.RoleOf(1, 1) == Combat.Tank && Combat.RoleOf(1, 0) == Combat.Damager && Combat.RoleOf(2, 1) == Combat.Damager && Combat.RoleOf(3, 1) == Combat.Healer, "Bedrohung: ein Schlag eines Tanks zählt mehr als zwei von anderen");
        await Until(() => all.Any(m => m[0] is 111));
        Expect(all.LastOrDefault(m => m[0] is 111) is [111, long about, LuaTable { Hash.Count: > 0 }] && about == uid, "Bedrohung: die Werte kommen nach");

        // The healer has not touched the boss
        double was = Of(healer);
        for (int i = 0; i < 40 && Of(healer) == 0; i++) await Use(healer, Combat.AnyHeal, tank);
        Expect(was == 0 && Of(healer) > 0 && Of(healer) < Of(tank) && Heard(healer, true), "Bedrohung: wer einen Kämpfer heilt, steht auch auf der Liste");

        boss.Threat[striker] = Of(tank) * 100;
        await Until(() => boss.Aim == striker);
        bool lost = boss.Aim == striker;
        fight.Taunt(uid, tank, 3000);
        Expect(lost && boss.Aim == tank && Of(tank) > Of(striker), "Bedrohung: nach einem Spott geht er wieder auf den Tank, der dann vorn liegt");
        boss.Threat[striker] = Of(tank) * 100;
        await Task.Delay(1800);
        Expect(boss.Aim == tank, "Bedrohung: solange der Spott wirkt, zählt nichts anderes");
        await Until(() => boss.Aim == striker);
        places[striker] = places[striker] with { X = 50_000 };
        await Until(() => boss.Aim == tank);
        Expect(boss.Aim == tank && boss.Hp < boss.MaxHp, "Bedrohung: läuft der Erste zu weit weg, kämpft er mit den anderen weiter");
        places[striker] = places[striker] with { X = 100 };

        own.Clear();
        fight.Arrived(healer);
        Expect(own.ToArray() is [(healer, [743L, 3L, LuaTable { Hash.Count: 0, Array.Count: 0 }]), (healer, [743L, long shown, LuaTable { Hash.Count: 3 }])] && shown == uid, "Bedrohung: wer ankommt, beginnt mit leerer Liste und sieht die der Gegner");
        await Until(() => own.Any(o => o.Message[0] is 248L));
        all.Clear();
        boss.Hp = 1;
        await Use(striker, blow, uid);
        await Until(() => !died.IsEmpty);
        Expect(died.TryDequeue(out var by) && by.SequenceEqual([tank, striker, healer]) && Heard(tank, false) && Heard(striker, false) && Heard(healer, false) && boss.Listed.Count == 0,
            "Bedrohung: fällt der Gegner, sind alle Listen leer, und wer geheilt hat, war dabei");
        end.Cancel();
        await running;
    }
}
