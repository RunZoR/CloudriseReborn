using System.Buffers.Binary;
using System.Net;
using System.Net.Sockets;

namespace CloudriseReborn;

/// <summary>Skills that come one after the other (skillsByLevel), over the network and without the rights of an administrator.</summary>
static partial class SelfTest
{
    static async Task Learning(string dir, Accounts accounts, CancellationToken all)
    {
        const int Bard = 3, Second = 1043105, Healing = 1043051;
        bool byLevel = Config.Now.SkillsByLevel;
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(all);
        try
        {
            Rule(r => r with { SkillsByLevel = true });
            Directory.CreateDirectory(dir);
            var game = new Game(dir, accounts);
            var listener = new TcpListener(IPAddress.Loopback, 0);
            _ = Program.Serve(listener, game, stop.Token);
            accounts.SetPassword("Lehrling", "ein gutes Wort", false);
            var (p, tcp, _) = await Enter((IPEndPoint)listener.LocalEndpoint, accounts.Issue(accounts.Find("Lehrling")!, IPAddress.Loopback), "Lehrling", all);
            using var closing = tcp;
            var (said, frames) = (new List<object?[]>(), new List<(int Type, byte[] Frame)>());
            Task Say(params object?[] m) => p.Send(0xFF, Pickle.Pack(m));
            async Task<object?[]> Get(long what) { while (true) { var f = await p.Next(); frames.Add((p.LastType, f)); if (p.LastType == 0 && Pickle.Unpack(f) is var m && Equals(m[0], what)) return m; } }
            async Task Calm()
            {
                await p.Send(World.ClientTimeSync, new byte[13]);
                while (true)
                {
                    var f = await p.Next();
                    if (p.LastType == World.TimeSync) return;
                    frames.Add((p.LastType, f));
                    if (p.LastType == 0) said.Add(Pickle.Unpack(f));
                }
            }
            bool Within(Action<Props> what) { var part = new Props(); what(part); var bytes = part.ToArray(); return frames.Any(f => f.Frame.AsSpan().IndexOf(bytes) >= 0); }
            await Say(304, new LuaTable().Set("prop_base_name", "Lehrling").Set("prop_base_vocation", Bard).Set("prop_base_skeleton", 1));
            long pid = (long)((LuaTable)(await Get(628))[1]!)["pid"]!;
            await Say(10, pid);
            await Get(772);
            await p.Send(World.ClientEnter, new byte[21]);
            await Calm();
            var first = new Combat.Growth(Levels.First, false, new HashSet<int>(), true);
            Expect(Combat.Learned(Bard, false, null, first)[Second] is not null && Combat.Learned(Bard, false, null, first)[Healing] is null
                && Within(x => x.Add(490, Combat.Learned(Bard, false, null, first))) && Within(x => x.Add(PlayerPreferences.Bars, Combat.Bars(Bard, first))), "Lernen: ein neuer Barde kommt mit seinen ersten Fähigkeiten in die Welt, und nur die liegen auf der Leiste");
            // One that has not come yet, then one that has
            async Task<long> Cast(int skill)
            {
                said.Clear();
                var body = new byte[233];
                BinaryPrimitives.WriteInt32LittleEndian(body.AsSpan(165), skill);
                await p.Send(World.ClientCast, body);
                await Calm();
                return game.KnowsForTest(pid, skill) ? 1 : 0;
            }
            Expect(await Cast(Healing) == 0 && await Cast(Second) == 1, "Lernen: was er noch nicht kann, nimmt der Server nicht an");
            said.Clear(); frames.Clear();
            game.BagForTest(pid)!.SetLevel(Levels.First + 9);
            var at = game.PlaceForTest(pid)!;
            await Say(97, new LuaTable().Set("x", at.X).Set("y", at.Y).Set("z", at.Z));
            await Calm();
            await Calm();
            var tenth = new Combat.Growth(Levels.First + 9, false, new HashSet<int>(), true);
            int told = said.FindIndex(m => m is [(long)Talents.SkillRisen, (long)Healing, 1L]);
            Expect(told >= 0 && said.Count(m => m[0] is (long)Talents.SkillRisen) is > 1 and < 9, "Lernen: mit Stufe 10 hört der Client zuerst, welche Fähigkeiten neu sind");
            Expect(frames.Any(f => f.Type == World.SyncUpdate && f.Frame.Length > 10 && f.Frame.AsSpan(8, 2).SequenceEqual(BarsMark())) && Within(x => x.Add(490, Combat.Learned(Bard, false, null, tenth))) && Within(x => x.Add(PlayerPreferences.Bars, Combat.Bars(Bard, tenth))) && await Cast(Healing) == 1, "Lernen: dann bekommt er sie, auch auf die Leiste, und kann sie benutzen");
            await Say(PlayerPreferences.SetSlot, 0, 1, 1, new LuaTable().Set("type", 1).Set("id", Second), false);
            await Calm();
            frames.Clear();
            game.BagForTest(pid)!.SetLevel(Levels.First + 14);
            await Say(97, new LuaTable().Set("x", at.X).Set("y", at.Y).Set("z", at.Z));
            await Calm();
            await Calm();
            Expect(Within(x => x.Add(490, Combat.Learned(Bard, false, null, tenth with { Level = Levels.First + 14 }))) && !frames.Any(f => f.Type == World.SyncUpdate && f.Frame.Length > 10 && f.Frame.AsSpan(8, 2).SequenceEqual(BarsMark())), "Lernen: wer seine Leiste selbst eingerichtet hat, behält sie");
        }
        finally { stop.Cancel(); Rule(r => r with { SkillsByLevel = byLevel }); }

        // The number of the property and its kind, which is another one for long tables.
        static byte[] BarsMark() { var x = new Props(); x.Add(PlayerPreferences.Bars, Combat.Bars(Bard, new(Levels.First, false, new HashSet<int>(), true))); return x.ToArray()[..2]; }
    }
}
