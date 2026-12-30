using System.Buffers.Binary;

namespace CloudriseReborn;

static partial class SelfTest
{
    /// <summary>The points of the classes: how they come back, what a charged skill takes, and where a player is taken to.</summary>
    static async Task<bool> ClassPoints(Library library)
    {
        const long pid = 1;
        const int Nowhere = 9999; // a map without known ground, so nothing is in the way
        bool all = true;
        void Check(bool ok, string what) { lock (library) all &= ok; Console.WriteLine($"{(ok ? "ok  " : "FEHL")} Classes: {what}"); }

        static Resources Empty(int vocation, bool second)
        {
            var r = new Resources(vocation, second);
            r.Put(Resources.OfPoints, 0);
            r.Put(Resources.OfPoints2, 0);
            return r;
        }
        var swords = Empty(2, false);
        swords.Rest(20000, new(true));
        Check(swords.Points == 0, "the swords of a Sword Artist do not come back by themselves in a fight");
        swords.Rest(5000, new(false));
        Check(swords.Points == 1, "outside of a fight one comes back in five seconds");
        swords = Empty(2, true);
        swords.Rest(5000, new(true));
        Check(swords.Points == 1, "those of a Bladestorm come back in a fight as well");
        swords.Rest(3750, new(true, Slow: 0.75));
        Check(swords.Points == 2, "and faster with what shortens the pause");
        var fox = Empty(7, false);
        fox.Rest(5000, new(true, Buff: b => b == 1080003));
        Check(fox.Points > 0 && fox.Has(Resources.OfPoints2) == 0, "class 7 regains in a fight the points of the form it is not in");
        fox = Empty(7, false);
        fox.Rest(5000, new(true));
        Check(fox.Points == 0 && fox.Has(Resources.OfPoints2) > 0, "and the others in the other form");
        fox.Rest(5000, new(false));
        Check(fox.Points > 0, "outside of a fight both");
        var (inside, outside) = (Empty(7, true), Empty(7, true));
        inside.Rest(5000, new(true)); outside.Rest(5000, new(false));
        Check(Math.Abs(inside.Points - inside.MaxPoints * 0.1) < 0.01 && Math.Abs(outside.Points - outside.MaxPoints * 0.2) < 0.01, "the healer of class 7 gets a tenth, outside of a fight a fifth");

        var walked = new Dictionary<int, double>();
        async Task Play(int vocation, int mastery, bool post, Func<Fight, Enemy, Resources, List<(long Who, int Type, byte[] Frame)>, Action<int>, Task> then, bool returns = false)
        {
            Place at = new(Nowhere, 0, 0, 0, 0);
            Place Now() { lock (walked) return !returns ? at : at with { X = walked.GetValueOrDefault(vocation) }; }
            var purse = new Resources(vocation, mastery == 1);
            purse.Fill();
            var frames = new List<(long, int, byte[])>();
            var fight = new Fight((_, who, type, frame) => { lock (frames) frames.Add((who, type, frame)); }, (_, _, _) => { }, (_, _) => { }, id => id == pid ? Now() : null, (_, _, _) => { }, _ => Stats.Bare, _ => purse, (who, type, frame) => { lock (frames) frames.Add((who, type, frame)); }, (_, _, _) => { }, _ => [pid]) { AimOf = _ => 5_000_952, OtherRules = new() { Attack = false, Stroll = false } };
            fight.UsePrograms(true, library);
            fight.Know(pid, new("T", vocation, mastery, 100, 0, new Dictionary<long, int>(), new LuaTable(), new Dictionary<(int, bool), int>()));
            fight.Learn(pid, new Perks([.. Combat.PassivesOf(vocation, new LuaTable().Set((long)Combat.Mastery, (long)mastery))]));
            var enemy = fight.Add(new(615, 5_000_952, 800, 0, 0, 180, []) { Size = 1e9, Dummy = post }, Nowhere);
            enemy.Hp = 1e9;
            using var stop = new CancellationTokenSource();
            var running = fight.Run(stop.Token);
            void Cast(int skill)
            {
                var body = new byte[49];
                if (skill == 1033018)
                {
                    var table = Pickle.Pack(new LuaTable().Set("__dir", 1L));
                    body = [.. body[..31], (byte)table.Length, 0, .. table, .. new byte[16]];
                }
                BinaryPrimitives.WriteInt32LittleEndian(body, skill);
                BinaryPrimitives.WriteInt64LittleEndian(body.AsSpan(4), enemy.Npc.Uid);
                fight.Cast(pid, Now(), new(skill, enemy.Npc.Uid, body));
            }
            await then(fight, enemy, purse, frames, Cast);
            stop.Cancel();
            await running;
            fight.UsePrograms(false);
        }
        static async Task<bool> Until(Func<bool> done, int ms) { for (int i = 0; i < ms / 20 && !done(); i++) await Task.Delay(20); return done(); }
        static double? Taken(List<(long Who, int Type, byte[] Frame)> frames, long who)
        {
            lock (frames) return frames.LastOrDefault(f => f.Who == who && f.Type == World.MoveToPosition).Frame is { } f ? BinaryPrimitives.ReadInt64LittleEndian(f.AsSpan(31)) : null;
        }

        await Task.WhenAll(Play(2, 0, true, async (fight, _, purse, _, cast) =>
        {
            cast(1033011);
            Check(await Until(() => purse.Points == 0, 4000), "Cloud Dragon Strike takes the swords one after the other");
            fight.Release(pid);
            await Task.Delay(1500);
            Check(purse.Points == 0, $"they are gone after the strike: {purse.Points}");
        }), Play(2, 0, true, async (fight, enemy, purse, _, cast) =>
        {
            cast(1033011);
            Check(await Until(() => purse.Points <= 3, 4000), "a second one is charged");
            fight.InterruptForTest(pid);
            Check(await Until(() => purse.Points >= 4, 1000), $"and gives them back when it is broken off: {purse.Points}");
        }), Play(2, 0, true, async (fight, _, _, frames, cast) =>
        {
            cast(1033018);
            Check(await Until(() => fight.HasBuffForTest(pid, 1034014), 3000), "a sword is thrown and can be followed");
            await Task.Delay(1200);
            Check(Taken(frames, pid) is null, "nobody moves before the second press");
            cast(1033019);
            Check(await Until(() => Taken(frames, pid) is not null, 3000) && Taken(frames, pid) is > 1500 and < 2100, $"then the player is taken to the sword: {Taken(frames, pid)}");
            Check(await Until(() => !fight.HasBuffForTest(pid, 1034014), 500), "only once");
        }), Play(7, 0, false, async (_, enemy, _, frames, cast) =>
        {
            cast(1083018);
            Check(await Until(() => Taken(frames, enemy.Npc.Uid) is not null, 3000) && Taken(frames, pid) is null, $"class 7 fetches an enemy: {Taken(frames, enemy.Npc.Uid)}");
        }), Play(7, 0, true, async (_, enemy, _, frames, cast) =>
        {
            cast(1083018);
            Check(await Until(() => Taken(frames, pid) is not null, 3000) && Taken(frames, enemy.Npc.Uid) is null, $"or goes to one that cannot be moved: {Taken(frames, pid)}");
        }), Play(7, 0, true, async (fight, _, purse, _, cast) =>
        {
            fight.Give(pid, 1080003);
            double spirit = purse.Has(Resources.OfPoints2);
            cast(1081004);
            Check(await Until(() => purse.Has(Resources.OfPoints2) < spirit, 3000), $"the attacks of its other form cost the second kind of points: {spirit} to {purse.Has(Resources.OfPoints2)}");
        }), Back(5, 0, 1063021, 1063022, "class 5 returns to its phantom"), Back(7, 1, 1083509, 1083514, "the healer of class 7 returns to where it came from"));
        return all;

        Task Back(int vocation, int mastery, int first, int second, string what) => Play(vocation, mastery, true, async (_, _, _, frames, cast) =>
        {
            cast(first);
            await Task.Delay(2500);
            lock (frames) frames.Clear();
            Walk(vocation, 600);
            cast(second);
            Check(await Until(() => Taken(frames, pid) is not null, 3000) && Taken(frames, pid) is < 400, $"{what}: {Taken(frames, pid)}");
        }, true);
        void Walk(int vocation, double x) { lock (walked) walked[vocation] = x; }
    }
}
