using System.Buffers.Binary;
using System.Net;
using System.Net.Sockets;

namespace CloudriseReborn;

/// <summary>A dungeon of somebody's own: built in place, saved, played part by part, played again and taken away.</summary>
static partial class SelfTest
{
    static async Task OwnDungeon(string dir, Accounts accounts, CancellationToken all)
    {
        const int Hall = 1003, Rat = 184, Mode = 2, Other = 1001;
        int foe = Dungeons.CommonOf(Other).Select(k => k["tid"].GetInt32()).First(), guest = Dungeons.All[Other].Stops[0].Bosses[0].Tid;
        OwnDungeons.Open(dir);
        Expect(OwnDungeons.Clean("  Meine: große/Halle!  ") == "Meine großeHalle" && OwnDungeons.Clean("con") == "con_" && OwnDungeons.Clean("../..") == "" && OwnDungeons.All.Count == 0, "Own dungeons: a name every system can keep a file under");
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(all);
        try
        {
            Directory.CreateDirectory(dir);
            var game = new Game(dir, accounts);
            var listener = new TcpListener(IPAddress.Loopback, 0);
            var serve = Program.Serve(listener, game, stop.Token);
            accounts.SetPassword("Baumeister", "ein gutes Wort", true);
            var (p, tcp, _) = await Enter((IPEndPoint)listener.LocalEndpoint, accounts.Issue(accounts.Find("Baumeister")!, IPAddress.Loopback), "Baumeister", all);
            using var closing = tcp;
            Task Say(params object?[] m) => p.Send(0xFF, Pickle.Pack(m));
            async Task<object?[]> Get(long id) { while (true) if (await p.Next() is var f && p.LastType == 0 && Pickle.Unpack(f) is var m && Equals(m[0], id)) return m; }
            var there = new HashSet<long>();
            var walls = new HashSet<string>();
            int pushed = 0;
            void Note(byte[] f)
            {
                if (p.LastType == World.SyncEnter) there.Add(BinaryPrimitives.ReadInt64LittleEndian(f));
                if (p.LastType == World.SyncLeave) for (int i = f.Length % 8 == 0 ? 0 : 4; i + 8 <= f.Length; i += 8) there.Remove(BinaryPrimitives.ReadInt64LittleEndian(f.AsSpan(i)));
                if (p.LastType == World.MoveToPosition) pushed++;
                if (p.LastType != 0) return;
                var m = Pickle.Unpack(f);
                if (m is [469L, _, ..] && m.OfType<string>().FirstOrDefault(s => s.StartsWith("ownwall", StringComparison.Ordinal)) is { } wall) walls.Add(wall);
                if (m is [516L, _, string gone]) walls.Remove(gone);
            }
            async Task<List<object?[]>> Hear()
            {
                var said = new List<object?[]>();
                await p.Send(World.ClientTimeSync, new byte[13]);
                while (true)
                {
                    var f = await p.Next();
                    if (p.LastType == World.TimeSync) return said;
                    Note(f);
                    if (p.LastType == 0) said.Add(Pickle.Unpack(f));
                }
            }
            static bool Tells(List<object?[]> said, string text) => said.Any(m => m.OfType<string>().Any(s => s.Contains(text)) || m.OfType<LuaTable>().Any(t => Pickle.Dump(t).Contains(text)));
            async Task<List<object?[]>> Step(double x, double y, double z) { await Say(97, new LuaTable().Set("x", x).Set("y", y).Set("z", z)); await Task.Delay(60, all); return await Hear(); }
            async Task<int> Arrive() { there.Clear(); walls.Clear(); int uid = (int)(long)((LuaTable)(await Get(772))[2]!)["scene_uid"]!; await p.Send(World.ClientEnter, new byte[21]); await Hear(); return uid; }
            async Task<bool> Until(Func<bool> so, int ms = 6000) { for (int i = 0; i < ms / 100 && !so(); i++) { await Task.Delay(100, all); await Hear(); } return so(); }
            Task<string[]> Own(string what, int id = 0, int mode = 0, int part = 1, int from = 0, string name = "", int count = 1, bool on = false) =>
                game.Obey(new Game.Wish { Do = "own", Text = what, Id = id, Mode = mode, Value = part, Target = from, Name = name, Count = count, On = on }, all);

            await Say(304, new LuaTable().Set("prop_base_name", "Baumeister").Set("prop_base_vocation", 1).Set("prop_base_skeleton", 1));
            long pid = (long)((LuaTable)(await Get(628))[1]!)["pid"]!;
            await Say(10, pid);
            await Arrive();
            await Say(115, 0, "!level 73");
            Expect(await Own("boss", Rat, Mode, from: Hall) is ["Open a dungeon to build first"] && await Own("new") is ["The dungeon needs a name"] && await Own("play", name: "Halle") is ["There is no dungeon with this name"], "Own dungeons: first of all one needs a dungeon");

            // Building
            var opening = Own("new", Hall, name: "Halle");
            int site = await Arrive();
            Expect((await opening).Length == 0 && game.PlaceForTest(pid) is { Map: Hall, Copy.Site: { Building: true } } begin && there.All(uid => uid == pid) && game.FightForTest.On(site).Length == 0, "Own dungeons: an empty copy of the map to build on, without anybody of the original");
            var e = game.PlaceForTest(pid)!;
            await Step(e.X + 600, e.Y, e.Z);
            await Own("boss", Rat, Mode, from: Hall);
            await Hear();
            var boss = game.FightForTest.On(site).Single();
            Expect(boss is { Airy: true, Npc: { Tid: Rat, Boss: true, Mode: Mode } } && Math.Abs(boss.Npc.X - e.X - 600) < 1 && there.Contains(boss.Npc.Uid), "Own dungeons: a boss stands where the builder stood, and nobody fights there");
            await Step(e.X + 300, e.Y - 1000, e.Z);
            Expect(await Own("wall") is [var once] && once.Contains("other end") && await Own("wall") is [var same] && same.Contains("same place"), "Own dungeons: a wall has two ends");
            await Own("wall");
            await Step(e.X + 300, e.Y + 1000, e.Z);
            await Own("wall");
            Expect(await Until(() => walls.Count > 0), "Own dungeons: its light stands between them");
            pushed = 0;
            await Step(e.X + 250, e.Y, e.Z);
            await Step(e.X + 350, e.Y, e.Z);
            await Own("portal");
            await Own("chest", guest, Dungeons.All[Other].Stops[0].Bosses[0].Difficulties[0], from: Other);
            await Own("switch");
            await Own("words", name: "Vorsicht, <Ratten>!");
            Expect(await Until(() => there.Count == 5) && pushed == 0, "Own dungeons: a portal, a chest and a switch, and whoever builds walks through walls");
            await Step(e.X - 900, e.Y, e.Z);
            await Own("start", part: 2);
            await Own("pack", foe, 1, part: 2, from: Other, count: 3);
            Expect(game.FightForTest.On(site).Count(x => x.Npc.Tid == foe) == 3 && OwnDungeons.Of("halle") is { Parts: 2, Pieces.Length: 8 } made && made.Pieces.Select(x => x.Id).Distinct().Count() == 8, "Own dungeons: three enemies in the second part, all of it in the plan");
            int pack = OwnDungeons.Of("Halle")!.Pieces.Single(x => x.Kind == "pack").Id;
            await Own("move", pack);
            await Step(e.X - 900, e.Y + 400, e.Z);
            await Own("walk", pack);
            Expect(OwnDungeons.Of("Halle")!.Pieces.Single(x => x.Id == pack) is { To: [_, var y, _, _] } && Math.Abs(y - e.Y - 400) < 1 && game.FightForTest.On(site).Count(x => x.Npc.Walks is not null) == 3, "Own dungeons: a group walks to a second place and back");
            await Own("wall", part: 2);
            await Step(e.X - 1300, e.Y + 400, e.Z);
            await Own("wall", part: 2);
            int[] lines = [.. OwnDungeons.Of("Halle")!.Pieces.Where(x => x.Kind == "wall").OrderBy(x => x.Part).Select(x => x.Id)];
            bool Seen(int line) => walls.Any(w => w.StartsWith($"ownwall{lines[line]}_", StringComparison.Ordinal));
            await Own("pack", foe, 1, part: 2, from: Other, count: 2);
            await Own("later", OwnDungeons.Of("Halle")!.Pieces.Last().Id, on: true);
            await Own("health", OwnDungeons.Of("Halle")!.Pieces.Single(x => x.Kind == "boss").Id, part: 2);
            await Hear();
            Expect(game.FightForTest.On(site).Single(x => x.Npc.Boss).MaxHp > boss.MaxHp * 1.9 && await Own("take", 99) is ["This cannot be done"] && game.FightForTest.On(site).Length == 6, "Own dungeons: a piece can be moved, and a boss made tougher");
            var kept = OwnDungeons.Of("Halle")!;
            OwnDungeons.Open(dir);
            Expect(OwnDungeons.All.Single() is var read && read.Pieces.Length == 10 && read.Pieces.Zip(kept.Pieces).All(x => x.First.Kind == x.Second.Kind && x.First.At.SequenceEqual(x.Second.At) && x.First.Tid == x.Second.Tid) && File.Exists(Path.Combine(dir, "dungeons", "Halle.json")), "Own dungeons: the file brings it back");

            // Playing
            var playing = Own("play", name: "Halle");
            int copy = await Arrive();
            await playing;
            var rat = game.FightForTest.On(copy).Single(x => x.Npc.Boss);
            Enemy[] band = [.. game.FightForTest.On(copy).Where(x => x.Npc.Tid == foe)];
            Expect(copy != site && !rat.Airy && band.Length == 3 && band.All(x => x.Airy) && there.Count == 6 && await Until(() => Seen(0) && Seen(1)), "Own dungeons: played on a copy of its own, the second part waits, and whoever comes later is not there");
            await Step(e.X + 200, e.Y, e.Z);
            await Hear();
            pushed = 0;
            await Step(e.X + 400, e.Y, e.Z);
            Expect(await Until(() => pushed > 0, 1500), "Own dungeons: nobody gets through a wall");
            await Step(e.X + 200, e.Y, e.Z);
            long lever = there.Single(uid => uid != pid && uid != rat.Npc.Uid && band.All(b => b.Npc.Uid != uid));
            game.FightForTest.StruckForTest(pid, rat, 1);
            Expect(!await Until(() => !Seen(0), 700), "Own dungeons: the boss falls, but the switch is not pulled");
            await Say(11, lever);
            Expect(await Until(() => !Seen(0) && Seen(1) && there.Count == 9) && band.All(x => !x.Airy) && game.ChestsForTest(copy).Length == 1, "Own dungeons: then the wall opens, portal and chest are there, the second part begins and two more come");
            band = [.. game.FightForTest.On(copy).Where(x => x.Npc.Tid == foe)];
            long gate = there.Single(uid => uid != pid && uid != lever && band.All(b => b.Npc.Uid != uid) && game.ChestsForTest(copy).All(c => c.Uid != uid));
            await Say(11, gate);
            await Get(772);
            walls.Clear();
            await p.Send(World.ClientEnter, new byte[21]);
            await Hear();
            Expect(await Until(() => Seen(1)), "Own dungeons: whoever comes through a portal sees the walls again");
            Expect(game.PlaceForTest(pid) is { } second && Math.Abs(second.X - e.X + 900) < 2 && second.Scene == copy, "Own dungeons: the portal leads to where the second part begins");
            foreach (var one in band) game.FightForTest.StruckForTest(pid, one, 1);
            var end = new List<object?[]>();
            for (int i = 0; i < 40 && !Tells(end, "everything is done"); i++) { await Task.Delay(50, all); end.AddRange(await Hear()); }
            Expect(Tells(end, "everything is done") && game.PlaceForTest(pid)!.Copy!.Site!.Over, "Own dungeons: with the last enemy it is over");
            var again = game.Obey(new Game.Wish { Do = "again" }, all);
            int next = await Arrive();
            Expect(await again is ["The dungeon begins again"] && next != copy && game.FightForTest.On(next).Length == 4 && band.Length == 5, "Own dungeons: and begins again with a button");
            Expect(await Own("door", name: "Halle", on: true) is [var inside] && inside.Contains("open world"), "Own dungeons: no entrance inside of a dungeon");
            var leaving = game.Obey(new Game.Wish { Do = "leave", Who = [pid] }, all);
            await Arrive();
            await leaving;
            var open = game.GoForTest(game.PlayerForTest(pid)!, Travel.Stations.Values.First(x => x.Shown && !Travel.IsPlayground(x.Map) && !Secluded.Is(x.Map) && x.Map != HomeRules.Map).Place, all);
            await Arrive();
            await open;
            Expect(await Own("door", name: "halle", on: true) is [var placed] && placed.Contains("for everybody") && await Until(() => Quests.On(game.PlaceForTest(pid)!.Map).SingleOrDefault(n => n.Text("prop_base_name") == "Halle") is { } n && there.Contains(n.Uid), 2000), "Own dungeons: an entrance in the open world, with its name");
            OwnDungeons.Open(dir);
            await Say(11, Quests.On(game.PlaceForTest(pid)!.Map).Single(n => n.Text("prop_base_name") == "Halle").Uid);
            Expect(await Arrive() == next && there.Count > 1, "Own dungeons: it leads into the dungeon, also after the next start");
            var gone = Own("remove", name: "HALLE");
            await Arrive();
            Expect(await gone is [var bye] && bye.Contains(".removed") && game.PlaceForTest(pid) is { Copy: null } && OwnDungeons.All.Count == 0 && !Quests.On(game.PlaceForTest(pid)!.Map).Any(n => n.Text("prop_base_name") == "Halle") && File.Exists(Path.Combine(dir, "dungeons", "Halle.removed")), "Own dungeons: taken away, everybody is outside, the file is kept");

            // From one of the original
            var filled = Own("new", Hall, Mode, name: "Kerker", on: true);
            int prison = await Arrive();
            await filled;
            var plan = OwnDungeons.Of("Kerker")!;
            int[] bosses = [.. Dungeons.StopsOf(Hall, Mode).SelectMany(s => s.Bosses).Where(b => b.Difficulties.Contains(Mode)).Select(b => b.Tid)];
            Expect(plan.Pieces.Where(x => x.Kind == "boss").Select(x => x.Tid).SequenceEqual(bosses) && plan.Parts == Dungeons.StopsOf(Hall, Mode).Length && game.FightForTest.On(prison).Length > bosses.Length, $"Own dungeons: or it begins with everything of the original ({plan.Pieces.Length} pieces)");
        }
        finally { await stop.CancelAsync(); OwnDungeons.Open(Path.Combine(dir, "nothing")); }
    }
}
