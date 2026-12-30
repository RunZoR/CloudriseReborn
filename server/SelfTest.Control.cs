using System.Buffers.Binary;
namespace CloudriseReborn;

/// <summary>Pushing, immunity and stealth, see Fight.Control.cs.</summary>
static partial class SelfTest
{
    static async Task ControlRules()
    {
        // Where a push ends
        var caster = new Place(5, 0, 0, 0, 90);
        static bool Near((double X, double Y)? p, double x, double y) => p is { } q && Math.Abs(q.X - x) + Math.Abs(q.Y - y) < 1;
        Expect(Near(Fight.Pushed(caster, 300, 0, new(500, 2000, false, 1)), 800, 0) && Near(Fight.Pushed(caster, 300, 0, new(1200, 0.4, true, 1)), 1200, 0) && Fight.Pushed(caster, 1300, 0, new(1200, 0.4, true, 1)) is null,
            "Control: a push goes on from the target, or up to a distance from the caster");
        Expect(Near(Fight.Pushed(caster, 300, 0, new(-500, 0.2, false, 1)), 0, 0) && Near(Fight.Pushed(caster, 900, 0, new(-300, 0.2, true, 1)), 300, 0) && Fight.Pushed(caster, 200, 0, new(-300, 0.2, true, 1)) is null,
            "Control: a pull ends at the caster at the latest");
        Expect(Near(Fight.Pushed(caster, 300, 0, new(300, 3000, false, 2)), 300, 300) && Near(Fight.Pushed(caster, 300, 0, new(300, 3000, false, 3)), 0, 0) && Near(Fight.Pushed(caster, 300, 0, new(300, 3000, false, 4)), 600, 0)
            && Fight.Pushed(caster, 300, 0, new(20, 2000, false, 1)) is null, "Control: the way the caster looks, to its sides, and no nudges");

        const long pid = 91;
        const int map = 992, Ice = 1041055, Firm = 1080002, Stun = 14, Root = 9; // buffs of the classes
        var field = new Walkways();
        for (int x = -1000; x <= 1000; x += 50) for (int y = -1000; y <= 1000; y += 50) if (x is not (600 or 650)) field.Add(x, y, 100);
        Walkways.Others[map] = field;
        try
        {
            var at = new Place(map, 0, 0, 100, 0);
            var frames = new System.Collections.Concurrent.ConcurrentQueue<(long Who, int Type, byte[] Frame)>();
            var said = new System.Collections.Concurrent.ConcurrentQueue<object?[]>();
            var fight = new Fight((_, who, type, frame) => frames.Enqueue((who, type, frame)), (_, _, m) => said.Enqueue(m), (_, _) => { }, id => id == pid ? at : null, (_, _, _) => { }, _ => new Stats(4, Levels.First, []), _ => null,
                (_, _, _) => { }, (_, _, _) => { }, _ => [pid]) { OtherRules = new() { Stroll = false } };
            Enemy Put(long uid, float x, float y, bool boss = false) => fight.Add(new(615, uid, x, y, 100, 0, []) { Size = 100_000, Boss = boss }, map);
            Lua.Table? Row(string kind, int id) => (kind, id) switch
            {
                ("skill", 900501) => new() { ["ie_id"] = Lua.Table.Of(900501L), ["ie_time"] = Lua.Table.Of(0L) },
                ("skill", 900502) => new() { ["ie_id"] = Lua.Table.Of(900502L), ["ie_time"] = Lua.Table.Of(0L) },
                ("effect", 900502) => new()
                {
                    ["effect_type"] = 4L, ["IFF"] = 1L, ["resource"] = 1L, ["basic_value"] = 5000L, ["range_type"] = 1L, ["max_effected"] = 1L, ["fly_speed"] = 1000L,
                },
                ("effect", 900501) => new()
                {
                    ["effect_type"] = 4L, ["IFF"] = 1L, ["resource"] = 1L, ["basic_value"] = 5000L, ["range_type"] = 1L, ["max_effected"] = 1L,
                    ["addition_result1"] = 1L, ["addition_params1"] = Lua.Table.Of(500L, 2000L, "\u7edd\u5bf9", 1L, 1L),
                },
                _ => null
            };
            fight.UsePrograms(true, new Library(_ => null, Row));
            void Hit(Enemy e) { frames.Clear(); said.Clear(); fight.Cast(pid, at, new(900501, e.Npc.Uid, new byte[49])); }
            bool Moves(long uid) => frames.Any(f => f.Who == uid && f.Type == World.MoveToPosition);
            bool Immune(long uid) => said.Any(m => m[0] is World.CombatResult && Equals(m[2], uid) && m[3] is true);

            // Pushing with a real hit, up to a gap in the ground
            var open = Put(5_000_921, 0, 200);
            var edge = Put(5_000_922, 300, 0);
            var boss = Put(5_000_923, 0, -200, true);
            Hit(open);
            Expect(Moves(open.Npc.Uid) && open.Goal is { } g && Math.Abs(g.X) < 1 && Math.Abs(g.Y - 700) < 1 && open.Hp < open.MaxHp, $"Control: a hit pushes an enemy away ({open.Goal})");
            Hit(edge);
            Expect(edge.Goal is { X: > 450 and < 600 }, $"Control: nobody is pushed over an edge ({edge.Goal})");
            Hit(boss);
            Expect(!Moves(boss.Npc.Uid) && boss.Goal is null && boss.Hp < boss.MaxHp, "Control: a boss is hit and stays");
            Expect(!fight.Bestow(boss.Npc.Uid, pid, Stun) && fight.Bestow(Put(5_000_924, -300, 0).Npc.Uid, pid, Stun), "Control: a boss cannot be stunned, others can");
            Expect(fight.Shove(at, pid, new(300, 0.3, false, 1)) && Moves(pid), "Control: a player is moved as well");

            // A shot that is on its way follows whoever is pushed
            var chased = Put(5_000_929, -300, 300);
            said.Clear();
            fight.Cast(pid, at, new(900502, chased.Npc.Uid, new byte[49]));
            Expect(chased.Hp == chased.MaxHp && fight.Shove(at, chased.Npc.Uid, new(300, 2000, false, 1)), "Control: a target is pushed while a shot is on its way");
            await Task.Delay(800);
            Expect(chased.Hp < chased.MaxHp && said.Count(m => m[0] is World.CombatResult && Equals(m[2], chased.Npc.Uid)) == 1, "Control: the shot still hits it, once");

            // Protection of an enemy
            var iced = Put(5_000_925, 200, 200);
            Expect(fight.Bestow(iced.Npc.Uid, iced.Npc.Uid, Ice), "Control: an enemy protects itself");
            Hit(iced);
            Expect(iced.Hp == iced.MaxHp && Immune(iced.Npc.Uid) && iced.Goal is null, "Control: who is immune is neither hurt nor pushed, and the clients hear of it");
            Expect(!fight.Bestow(iced.Npc.Uid, pid, Stun) && !fight.Bestow(iced.Npc.Uid, pid, Root), "Control: nor held");
            fight.Strip(iced.Npc.Uid, Ice);
            Hit(iced);
            Expect(iced.Hp < iced.MaxHp && !Immune(iced.Npc.Uid) && iced.Goal is not null, "Control: afterwards everything works again");

            // Of a player
            var foe = Put(5_000_926, 100, 0);
            fight.Provoke(foe, pid);
            Expect(fight.Bestow(pid, pid, Ice) && fight.Smite(pid, foe.Npc.Uid) == 1 && Immune(pid), "Control: an immune player loses nothing");
            Expect(fight.Smite(pid, foe.Npc.Uid, 1) < 1, "Control: some attacks get through");
            fight.Strip(pid, Ice);
            double left = fight.LifeOf(pid);
            Expect(fight.Smite(pid, foe.Npc.Uid) < left, "Control: without the ice it hurts again");
            Expect(fight.Bestow(pid, pid, Firm) && !fight.Bestow(pid, foe.Npc.Uid, Stun) && !fight.Shove(at with { X = -100 }, pid, new(300, 0.3, false, 1)) && fight.Smite(pid, foe.Npc.Uid) < left, "Control: standing firm helps against control and pushing, not against damage");
            fight.Strip(pid, Firm);
            Expect(fight.Bestow(pid, foe.Npc.Uid, Stun), "Control: and only as long as it lasts");
            fight.Strip(pid, Stun);

            // Stealth, with the programs of the client
            if (Library.Open() is not { } library) { Expect(false, "Control: the programs of the client can be read"); return; }
            fight.UsePrograms(false);
            fight.UsePrograms(true, library);
            const int Vanish = 1063003;
            byte[] Seen(bool on) => World.Stealth(pid, on);
            async Task<bool> Told(bool on) { for (int i = 0; i < 100; i++) { if (frames.Any(f => f.Type == World.SyncUpdate && f.Frame.SequenceEqual(Seen(on)))) return true; await Task.Delay(10); } return false; }
            fight.Appease(pid);
            fight.Provoke(foe, pid);
            fight.Provoke(boss, pid);
            boss.Attackers.Add(pid + 1); // somebody else fights the boss
            frames.Clear();
            fight.Cast(pid, at, new(Vanish, 0, new byte[49]));
            Expect(await Told(true) && fight.IsHidden(pid), "Control: hiding is told to everybody");
            Expect(!foe.Attackers.Contains(pid) && boss.Attackers.Contains(pid), "Control: the enemy lets go, a boss with others to fight does not");
            await Task.Delay(400);
            frames.Clear();
            fight.Stepped(pid, at);
            Expect(fight.IsHidden(pid), "Control: standing still keeps hidden");
            at = at with { X = 60 };
            fight.Stepped(pid, at);
            Expect(await Told(false) && !fight.IsHidden(pid), "Control: a step shows the player again");

            // Skills as the classes have them
            const int Foxtrot = 1083003, Waves = 1043061, Memorial = 1043081;
            async Task<bool> Until(Func<bool> done) { for (int i = 0; i < 200 && !done(); i++) await Task.Delay(10); return done(); }
            at = new Place(map, 0, -600, 100, 0);
            fight.Stepped(pid, at);
            var one = Put(5_000_927, 0, -400);
            fight.Cast(pid, at, new(Foxtrot, one.Npc.Uid, new byte[49]));
            Expect(await Until(() => one.Goal is not null) && Math.Abs(one.Goal!.Value.Y - 100) < 1, $"Control: Foxtrot pushes its target five metres ({one.Goal})");
            var two = Put(5_000_928, -200, -600);
            var aimed = new byte[49]; // around the player, as the client sends it
            BitConverter.TryWriteBytes(aimed.AsSpan(13), (float)at.X); BitConverter.TryWriteBytes(aimed.AsSpan(17), (float)at.Y); BitConverter.TryWriteBytes(aimed.AsSpan(21), (float)at.Z);
            fight.Cast(pid, at, new(Waves, 0, aimed));
            Expect(await Until(() => two.Goal is not null) && two.Goal!.Value.X is < -900 and > -1050, $"Control: Sitting on Waves pushes away, as far as there is ground ({two.Goal})");
            await Task.Delay(1000); // the skill is over
            said.Clear();
            fight.Cast(pid, at, new(Memorial, 0, new byte[49]));
            Expect(await Until(() => { double was = fight.LifeOf(pid); said.Clear(); return fight.Smite(pid, foe.Npc.Uid) >= was && Immune(pid); }), "Control: Snow Memorial protects from damage");
            fight.UsePrograms(false);
        }
        finally { Walkways.Others.TryRemove(map, out _); }
    }
}
