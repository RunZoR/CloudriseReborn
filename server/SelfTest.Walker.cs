namespace CloudriseReborn;

/// <summary>A player for the tests that play whole stories over the connection.</summary>
static partial class SelfTest
{
    sealed class Walker(Game game, Peer p, CancellationToken stop)
    {
        public readonly List<object?[]> Said = [];     // what the server has sent
        public readonly HashSet<object?> Struck = [];  // the enemies that have hit this player
        public bool Calm = true;                       // nobody else interferes
        public long Pid;
        Connection _c = null!;

        public Task Say(params object?[] m) => p.Send(0xFF, Pickle.Pack(m));

        /// <summary>Everything the server has sent so far. Another map is entered at once.</summary>
        public async Task Sync()
        {
            for (bool more = true; more;)
            {
                more = false;
                await p.Send(World.ClientTimeSync, new byte[13]);
                while (true)
                {
                    var f = await p.Next();
                    if (p.LastType == World.TimeSync) break;
                    if (p.LastType == World.ScriptFrame && Pickle.Unpack(f) is [348L, var from, var whom, ..] && Equals(whom, Pid)) Struck.Add(from);
                    if (p.LastType != 0 || Pickle.Unpack(f) is not { Length: > 0 } m) continue;
                    Said.Add(m);
                    if (m[0] is (long)World.CutsceneStart) await p.Send(0xFF, Pickle.Pack(World.CutsceneEnded, true)); // a lift
                    if (m[0] is 772L) { await p.Send(World.ClientEnter, new byte[21]); more = true; }
                }
            }
        }

        public async Task<bool> Until(Func<bool> done, Func<Task>? again = null, int patience = 8000)
        {
            for (long end = Environment.TickCount64 + patience; ; await Task.Delay(15, stop))
            {
                if (Calm) game.FightForTest.Appease(Pid); // others attack on the way, and nothing goes on during a fight
                await Sync();
                if (done()) return true;
                if (Environment.TickCount64 > end) return false;
                if (again is null) continue;
                await again();
                await Sync();
                if (done()) return true;
            }
        }

        /// <summary>A new character of the highest level enters the world.</summary>
        public async Task<Connection> Arrive(string name, int vocation)
        {
            await Say(304, new LuaTable().Set("prop_base_name", name).Set("prop_base_vocation", vocation).Set("prop_base_skeleton", 1));
            await Until(() => Said.Any(m => m[0] is 628L));
            Pid = (long)((LuaTable)Said.First(m => m[0] is 628L)[1]!)["pid"]!;
            await Say(10, Pid);
            await Until(() => game.PlayerForTest(Pid) is { InWorld: true });
            _c = game.PlayerForTest(Pid)!;
            await Say(115, 0, "!level 73");
            await Until(() => _c.Quests!.Level == Levels.Last);
            return _c;
        }

        /// <summary>One step on the spot: the server looks at what is around.</summary>
        public Task Look()
        {
            _c.LookedAround = 0;
            return Say(97, new LuaTable().Set("x", _c.Place.X).Set("y", _c.Place.Y).Set("z", _c.Place.Z));
        }
    }
}
