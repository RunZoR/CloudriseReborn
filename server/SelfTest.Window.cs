using System.Buffers.Binary;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;

namespace CloudriseReborn;

/// <summary>The window of the game master and the commands behind it: a complete outfit, one group, one dungeon, again from the beginning.</summary>
static partial class SelfTest
{
    static void Dressing()
    {
        var ways = Enumerable.Range(0, 10).SelectMany(v => Enumerable.Range(0, Outfits.WaysOf(v)).Select(w => (Vocation: v, Way: w))).ToArray();
        Expect(ways.Length == 19 && Outfits.Tiers.Count >= 20 && Outfits.Tiers[0] == 10 && Outfits.Tiers[^1] == 285, $"Ausrüstung: Stufen {string.Join(' ', Outfits.Tiers)}");
        Expect(ways.All(x => Outfits.Tiers.All(t => Outfits.Of(x.Vocation, x.Way, t) is { Count: 15 } o && o.All(p => Items.For(p.Value, x.Vocation) && (Items.Of(p.Value)!.Slots & 1 << p.Key) != 0
            && Items.Of(p.Value)!.Level <= Levels.Last && Equips.Of(p.Value) is { Pvp: false } k && k.Level <= t))), "Ausrüstung: jede Klasse bekommt auf jeder Stufe 15 Teile, die sie tragen kann");
        Expect(Enumerable.Range(0, 10).Where(v => Outfits.WaysOf(v) == 2).All(v => Outfits.Of(v, 0, 285) is var one && Outfits.Of(v, 1, 285) is var two && one.All(p => two[p.Key] != p.Value)
            && one.Values.Concat(two.Values).All(t => Equips.Of(t)!.Level == 285)), "Ausrüstung: beide Kampfweisen einer Klasse haben ihre eigene");

        var bag = Bag.From(null, 3);
        var before = bag.Shown().Hash.Count;
        var outfit = Outfits.Of(3, 1, 285);
        bag.SetLevel(Levels.Last);
        Expect(bag.PutOn(outfit, false) == 0 && outfit.All(p => bag.At(bag.Worn, p.Key) == (p.Value, 1)) && bag.GearLevel == 285 && Enumerable.Range(1, 24).Count(s => bag.At(Bag.Pack, s) is not null) == before, "Ausrüstung: angelegt, die alte liegt im Beutel");
        Expect(bag.PutOn(outfit, true) == 0 && bag.UpgradeAt(bag.Worn, 1)!.Strength == Forge.MostOf(outfit[1]) && Enumerable.Range(1, 24).Count(s => bag.At(Bag.Pack, s) is not null) == before, "Ausrüstung: voll verstärkt, ohne ein zweites Mal zu kommen");
        while (Enumerable.Range(1, 24).Any(s => bag.At(Bag.Pack, s) is null)) bag.Give(outfit[11], 1);
        Expect(bag.PutOn(Outfits.Of(3, 0, 285), false) == 15 && outfit.All(p => bag.At(bag.Worn, p.Key) == (p.Value, 1)), "Ausrüstung: ein voller Beutel lässt alles, wie es ist");
    }

    static async Task<bool> WindowPart()
    {
        var root = Path.Combine(Path.GetTempPath(), "cloudrise-window-" + Guid.NewGuid().ToString("N"));
        var dir = Path.Combine(root, "data");
        Directory.CreateDirectory(dir);
        using var stop = new CancellationTokenSource(TimeSpan.FromMinutes(5));
        var all = stop.Token;
        try
        {
            Dressing();
            var accounts = new Accounts(dir);
            var game = new Game(dir, accounts);
            var listener = new TcpListener(IPAddress.Loopback, 0);
            var serve = Program.Serve(listener, game, all);
            var at = (IPEndPoint)listener.LocalEndpoint;
            var page = new ShopAdmin(dir, null, 0, game);
            _ = page.Serve(all);
            using var web = new HttpClient { BaseAddress = new($"http://127.0.0.1:{page.Port}") };

            async Task<(int Status, JsonElement Json)> Ask(string path, object? body = null, string? key = null, string? origin = null)
            {
                var request = new HttpRequestMessage(body is null ? HttpMethod.Get : HttpMethod.Post, path);
                request.Headers.Add("X-Shop-Key", key ?? page.Key);
                if (origin is not null) request.Headers.Add("Origin", origin);
                if (body is not null) request.Content = new StringContent(JsonSerializer.Serialize(body), Encoding.UTF8, "application/json");
                var answer = await web.SendAsync(request, all);
                var text = await answer.Content.ReadAsStringAsync(all);
                return ((int)answer.StatusCode, text.StartsWith('{') ? JsonDocument.Parse(text).RootElement : default);
            }
            async Task<string[]> Want(object wish) => [.. (await Ask("/api/game", wish)).Json.GetProperty("said").EnumerateArray().Select(s => s.GetString()!)];
            async Task<JsonElement> Look() => (await Ask("/api/game")).Json;

            Expect((await Ask("/api/game", key: "falsch")).Status == 401 && (await Ask("/api/game", new { @do = "heal" }, "falsch")).Status == 401 && (await Ask("/api/game", new { @do = "heal" }, origin: "http://boese.example")).Status == 403
                && (await web.GetAsync("/master", all)).StatusCode == HttpStatusCode.OK && !(await web.GetStringAsync("/master", all)).Contains(page.Key), "Spielleitung: ohne Schlüssel und von fremden Seiten geht nichts");
            var alone = new ShopAdmin(dir, null, 0);
            _ = alone.Serve(all);
            using (var other = new HttpClient { BaseAddress = new($"http://127.0.0.1:{alone.Port}") })
            {
                other.DefaultRequestHeaders.Add("X-Shop-Key", alone.Key);
                Expect((await other.GetAsync("/api/game", all)).StatusCode == HttpStatusCode.ServiceUnavailable, "Spielleitung: ohne laufendes Spiel sagt sie das");
            }
            Expect((await Look()).GetProperty("me").GetInt64() == 0 && await Want(new { @do = "heal" }) is ["No administrator is in the game right now"], "Spielleitung: ohne Verwalter im Spiel keine Knöpfe");
            var lists = (await Ask("/api/game/lists")).Json.GetProperty("lists");
            Expect(lists.GetProperty("dungeons").GetArrayLength() == Dungeons.All.Count && lists.GetProperty("places").GetArrayLength() > 50 && lists.GetProperty("ways")[3][1].GetString() == "healer" && lists.GetProperty("ways")[6][1].GetString() == "tank"
                && lists.GetProperty("dungeons").EnumerateArray().All(d => d.GetProperty("name")[0].GetString() is { Length: > 0 }), "Spielleitung: Dungeons, Orte und Kampfweisen");

            // Two players who follow every change of the map
            async Task<(Peer P, long Pid)> Join(string name, bool admin, int vocation)
            {
                accounts.SetPassword(name, "ein gutes Wort", admin);
                var (p, _, answer) = await Enter(at, accounts.Issue(accounts.Find(name)!, IPAddress.Loopback), name, all);
                if (answer != "ok") throw new Exception(answer);
                await p.Send(0xFF, Pickle.Pack(304, new LuaTable().Set("prop_base_name", name).Set("prop_base_vocation", vocation).Set("prop_base_skeleton", 1)));
                long pid = 0;
                while (pid == 0) if (await p.Next() is var f && p.LastType == 0 && Pickle.Unpack(f) is [628L, LuaTable t, ..]) pid = (long)t["pid"]!;
                await p.Send(0xFF, Pickle.Pack(10, pid));
                _ = Task.Run(async () =>
                {
                    try { while (true) if (await p.Next() is var f && p.LastType == 0 && Id(f) == 772) await p.Send(World.ClientEnter, new byte[21]); }
                    catch (Exception e) when (e is IOException or OperationCanceledException or ObjectDisposedException) { }
                }, all);
                return (p, pid);
            }
            async Task<bool> Until(Func<Task<bool>> done) { for (int i = 0; i < 100; i++) { if (await done()) return true; await Task.Delay(50, all); } return false; }
            var (friend, second) = await Join("Gastin", false, 6);
            Expect(await Until(async () => game.PlaceForTest(second) is not null) && (await Look()).GetProperty("me").GetInt64() == 0, "Spielleitung: ein Gast allein ist kein Verwalter");
            var (host, first) = await Join("Wirtin", true, 3);
            long[] both = [first, second];
            Task<bool> There(Func<Place, bool> right) => Until(async () => (await Look()).GetProperty("players").EnumerateArray().All(p => p.GetProperty("there").GetBoolean()) && both.All(p => game.PlaceForTest(p) is { } place && right(place)));
            Expect(await There(_ => true) && (await Look()).GetProperty("me").GetInt64() == first, "Spielleitung: sie spricht für die Figur des Verwalters");

            Expect((await Want(new { @do = "dungeon", id = 1009, mode = 4, who = both })) is [var low] && low.Contains("needs level 37"), "Spielleitung: wer zu klein ist, wird genannt");
            await Want(new { @do = "ready", id = 285, who = both, ways = new Dictionary<string, int> { [first.ToString()] = 1 } });
            var state = await Look();
            Expect(state.GetProperty("players").EnumerateArray().All(p => p.GetProperty("level").GetInt32() == 73 && p.GetProperty("gear").GetInt32() == 285)
                && game.BagForTest(first)!.At(game.BagForTest(first)!.Worn, 1) == (Outfits.Of(3, 1, 285)[1], 1) && game.BagForTest(second)!.At(game.BagForTest(second)!.Worn, 1) == (Outfits.Of(6, 0, 285)[1], 1)
                && both.All(p => game.BagForTest(p)!.Money >= 200_000), "Spielleitung: beide startklar, jeder mit seiner Kampfweise");

            await Want(new { @do = "dungeon", id = 1001, mode = 3, who = new[] { second, first } });
            Expect(await There(p => p.Copy is { Map: 1001, Difficulty: 3 }) && game.PlaceForTest(first)!.Scene == game.PlaceForTest(second)!.Scene, "Spielleitung: zusammen in dieselbe Kopie");
            state = await Look();
            var players = state.GetProperty("players").EnumerateArray().ToDictionary(p => p.GetProperty("pid").GetInt64());
            Expect(players[first].GetProperty("leads").GetBoolean() && players[first].GetProperty("team").GetInt64() == players[second].GetProperty("team").GetInt64() && players[first].GetProperty("team").GetInt64() != 0, "Spielleitung: eine Gruppe, der Verwalter führt sie");
            var bosses = state.GetProperty("fight").GetProperty("bosses").EnumerateArray().ToArray();
            Expect(bosses.Length == 4 && bosses.Count(b => b.GetProperty("uid").GetInt64() != 0) == 3 && bosses.Count(b => b.GetProperty("hidden").GetBoolean()) == 1, "Spielleitung: die Bosse mit Leben, der versteckte kommt später");

            int copy = game.PlaceForTest(first)!.Scene;
            var middle = game.FightForTest.On(copy).Single(e => e.Npc.Tid == 9008).Npc;
            await Want(new { @do = "boss", target = middle.Uid, who = both });
            bool Near(Place p) => Math.Abs(p.X - middle.X) + Math.Abs(p.Y - middle.Y) < 2500;
            Expect(await There(Near) && game.PlaceForTest(first) is var a && game.PlaceForTest(second) is var b && (a!.X, a.Y) != (b!.X, b.Y), "Spielleitung: beide vor den gewählten Boss, nebeneinander");
            // How large something is, set by eye
            Sizes.Open(root);
            double usual = middle.Scale;
            await Want(new { @do = "size", target = middle.Uid, value = 2.5 });
            var grown = (await Look()).GetProperty("fight").GetProperty("bosses").EnumerateArray().Single(b => b.GetProperty("tid").GetInt32() == 9008).GetProperty("size").GetDouble();
            Sizes.Open(root);
            Expect(usual == 1.5 && grown == 2.5 && middle.Scale == 2.5 && Sizes.Of(1) is null && Sizes.Of(9007) == 1.5, "Spielleitung: ein Boss wächst, und der Server merkt es sich");
            Expect((await Want(new { @do = "size", target = 1, value = 2 })) is [var none] && none.Contains("target") && (await Want(new { @do = "size", target = middle.Uid, value = 500 })) is ["This cannot be done"], "Spielleitung: nur ein Boss oder NPC, und nicht beliebig groß");
            // How much health one boss has, also in the middle of a fight
            BossHealth.Open(root);
            var tough = game.FightForTest.On(copy).Single(e => e.Npc.Tid == 9008);
            // For how many players the health of a boss is may change at any moment here, both have just arrived
            static double Usual(Enemy e) => Stats.EnemyHealth(e.Npc.Level) * e.Npc.Size * e.For;
            tough.Hp = tough.MaxHp / 2;
            await Want(new { @do = "times", target = middle.Uid, value = 3 });
            double told = (await Look()).GetProperty("fight").GetProperty("bosses").EnumerateArray().Single(b => b.GetProperty("tid").GetInt32() == 9008).GetProperty("times").GetDouble();
            BossHealth.Open(root);
            Expect(told == 3 && Math.Abs(tough.MaxHp / Usual(tough) - 3) < 0.001 && Math.Abs(tough.Hp / tough.MaxHp - 0.5) < 0.001 && game.FightForTest.On(copy).Single(e => e.Npc.Tid == 9007) is var beside && Math.Abs(beside.MaxHp / Usual(beside) - 1) < 0.001
                && BossHealth.Of(9008) == 3 && BossHealth.Of(9007) == 1 && Math.Abs(new Enemy(middle, 1001, copy).Hp - 3 * Stats.EnemyHealth(middle.Level) * middle.Size) < 1, "Spielleitung: ein einzelner Boss bekommt mehr Leben, sofort und beim nächsten Mal");
            Expect((await Want(new { @do = "times", target = 1, value = 2 })) is [var nobody] && nobody.Contains("boss") && (await Want(new { @do = "times", target = middle.Uid, value = 500 })) is ["This cannot be done"], "Spielleitung: nur ein Boss, und nicht beliebig viel");
            // How far the place of a fight reaches
            Arenas.Open(root);
            double Room(JsonElement all) => all.GetProperty("fight").GetProperty("bosses").EnumerateArray().Single(b => b.GetProperty("tid").GetInt32() == 9008).GetProperty("arena").GetDouble();
            double measured = Room(await Look());
            await Want(new { @do = "arena", target = middle.Uid, value = 31 });
            double wanted = Room(await Look());
            Arenas.Open(root);
            Expect(measured is >= 10 and <= 55 && wanted == 31 && Arenas.Of(9008, 1001, middle.X, middle.Y, middle.Z) == 3100 && (await Want(new { @do = "arena", target = middle.Uid, value = 500 })) is ["This cannot be done"],
                $"Spielleitung: der Kampfplatz eines Bosses lässt sich ändern, und der Server merkt es sich (gemessen {measured} m)");
            // Somebody walks the place off: round, then with four corners, and both are still known after a new start
            var around = new Arenas.Shape(100, 200, 1500);
            var box = Arenas.Shape.Box((0, 0), (4000, 0), (700, 2000));
            var turned = Arenas.Shape.Box((0, 0), (3000, 3000), (-1000, 1000));
            Expect(around.Holds(100, 1690) && !around.Holds(100, 1710) && box is { IsBox: true, Along: 2000, Across: 1000, X: 2000, Y: 1000 } && box.Holds(3990, 10) && !box.Holds(4010, 10) && !box.Holds(2000, 2010) && box.Holds(2000, 1990)
                && turned.Holds(0, 2000) && !turned.Holds(0, 2900) && !turned.Holds(2900, 0) && Math.Abs(turned.Across - Math.Sqrt(2) * 500) < 1 && !new Arenas.Shape(0, 0, 100).Fits && !Arenas.Shape.Box((0, 0), (100, 0), (0, 100)).Fits, "Kampfplatz: rund und eckig, auch schräg");
            // A square turns with the platform the boss stands on, where the ground is known. A place that is remembered counts until somebody says otherwise
            if (Dungeons.All[1001].Stops.SelectMany(b => b.Bosses).First(b => b.Tid == 9007).Place is var stands && Walkways.On(1001)?.Has(stands[0], stands[1], stands[2]) == true)
                Expect(Arenas.Square(1001, stands[0], stands[1], stands[2], stands[3], 1800) is { IsBox: true, Turn: >= 54 and <= 62 } platform && Math.Abs(platform.X + 5029) < 250 && Math.Abs(platform.Y + 15514) < 250, "Kampfplatz: ein Quadrat liegt wie die Plattform");
            Expect(Arenas.ShapeOf(1001, 9007) is { IsBox: true, Size: 1800 } said && said.Sized(2000) is { Along: 2000, Across: 2000, IsBox: true } && Arenas.ShapeOf(1001, 9009) is { IsBox: false, Far: 3000 }, "Kampfplatz: was die Spieler noch wissen");
            Arenas.Set(1001, 9009, null);
            Arenas.Open(root);
            bool measuredAgain = Arenas.ShapeOf(1001, 9009) is null;
            File.Delete(Path.Combine(root, "arena-shapes.json"));
            Arenas.Open(root);
            Expect(measuredAgain && Arenas.ShapeOf(1001, 9009) is not null, "Kampfplatz: auch das lässt sich zurücknehmen");
            var admin = game.PlaceForTest(first)!;
            async Task<string> Marks(string what, double x, double y) { game.PlayerForTest(first)!.Place = game.PlaceForTest(first)! with { X = x, Y = y }; return (await Want(new { @do = "wall", target = middle.Uid, text = what })) is [var word, ..] ? word : ""; }
            JsonElement Row(JsonElement all) => all.GetProperty("fight").GetProperty("bosses").EnumerateArray().Single(b => b.GetProperty("tid").GetInt32() == 9008);
            string far = await Marks("middle", middle.X + 300, middle.Y);
            await Marks("edge", middle.X + 300, middle.Y + 2500);
            Arenas.Open(root);
            Expect(far == "" && Arenas.ShapeOf(1001, 9008) is { IsBox: false, Far: 2500 } round && Math.Abs(round.X - middle.X - 300) < 0.1 && Row(await Look()).GetProperty("shape").GetString() == "round" && Row(await Look()).GetProperty("arena").GetDouble() == 25, "Kampfplatz: rund abgelaufen");
            string early = await Marks("across", middle.X, middle.Y);
            await Marks("corner", middle.X - 2000, middle.Y - 1500);
            await Marks("corner", middle.X + 2000, middle.Y - 1500);
            int marked = Row(await Look()).GetProperty("marks").GetInt32();
            await Marks("across", middle.X + 700, middle.Y + 1500);
            Arenas.Open(root);
            Expect(early.Contains("come first") && marked == 2 && Arenas.ShapeOf(1001, 9008) is { IsBox: true, Along: 2000, Across: 1500 } && Row(await Look()).GetProperty("shape").GetString() == "box", "Kampfplatz: eckig abgelaufen");
            await Want(new { @do = "look", value = 1 });
            string otherLook = Arenas.Look;
            await Want(new { @do = "look", value = -2 });
            string noLook = Arenas.Look;
            await Want(new { @do = "look", value = 1 });
            Expect(otherLook == Arenas.Looks[1] && noLook == "" && Arenas.Look == Fight.Wall && Arenas.Looks.Distinct().Count() == Arenas.Looks.Length, "Kampfplatz: das Aussehen der Wand lässt sich wechseln");
            await Marks("measured", admin.X, admin.Y);
            Expect(Arenas.ShapeOf(1001, 9008) is null && (await Marks("sideways", admin.X, admin.Y)) == "This cannot be done", "Kampfplatz: und wieder wie gemessen");
            // How many the dungeon finder waits for
            int usually = Config.Now.Dungeons.FinderPlayers;
            await Want(new { @do = "queue", value = 2 });
            Expect(Config.Now.Dungeons.FinderPlayers == 2 && (await Look()).GetProperty("rules").GetProperty("queue").GetInt32() == 2 && (await Want(new { @do = "queue", value = 21 })) is ["This cannot be done"], "Spielleitung: die Dungeon-Suche begnügt sich mit zweien");
            Rule(r => r with { Dungeons = r.Dungeons with { FinderPlayers = usually } });
            // Portals where somebody remembers them
            OwnPortals.Open(root);
            int near = Dungeons.All[1001].Stops.Index().Single(s => s.Item.Bosses.Any(b => b.Tid == 9008)).Index;
            long door = Dungeons.GateNumber(1001, near);
            Quests.Npc Portal() => Quests.On(1001).Single(n => n.Uid == door);
            var (before, stand, arrives) = (Portal(), game.PlaceForTest(first)!, Dungeons.Arrival(1001, near));
            var words = await Want(new { @do = "portal", text = "", id = 9008 });
            await Want(new { @do = "portal", text = "begin", id = 9008 });
            OwnPortals.Open(root);
            Expect(words is [var placed] && placed.Contains("opens here") && Math.Abs(Portal().X - stand.X) + Math.Abs(Portal().Y - stand.Y) < 1 && (before.X, before.Y) != (Portal().X, Portal().Y)
                && Dungeons.Arrival(1001, near) is var begins && Math.Abs(begins.X - stand.X) + Math.Abs(begins.Y - stand.Y) < 1, "Spielleitung: ein Portal lässt sich dorthin stellen, wo es im Original war, und der Server merkt es sich");
            var marked1 = Row(await Look());
            Expect(marked1.GetProperty("opens").GetBoolean() && marked1.GetProperty("begins").GetBoolean() && marked1.GetProperty("stop").GetInt32() == near, "Spielleitung: jeder Boss zeigt, ob seine Portale versetzt sind");
            await Want(new { @do = "portal", text = "off", id = 9008 });
            OwnPortals.Open(root);
            Expect((Portal().X, Portal().Y) == (before.X, before.Y) && Dungeons.Arrival(1001, near) == arrives && OwnPortals.Of(1001, near) is null && (await Want(new { @do = "portal", text = "x" })) is [var usage] && usage.Contains("!portal"), "Spielleitung: und wieder zurück");
            // Without a boss the way begins for the first who still stands, wherever one is. The owner stood at the entrance and got the last one, who was closer as the crow flies
            await Want(new { @do = "portal", text = "begin" });
            Expect(OwnPortals.Of(1001, 0)?.Begins is not null && OwnPortals.Of(1001, near) is null && (await Want(new { @do = "portal", text = "begin", id = 1 })) is [var none1] && none1.Contains("no portal"), "Spielleitung: die Ankunft gehört zum nächsten Boss, der noch steht");
            await Want(new { @do = "portal", text = "off", id = 9007 });
            // Buffs by name: for a player, for the target, also one no skill gives
            Task<string[]> Buff(int id, bool on, double lasts = 0, bool aim = false, params long[] to) => Want(new { @do = "buff", id, on, value = lasts, strong = aim, target = aim ? middle.Uid : 0, who = to });
            const int Invincible = 7;
            var fight = game.FightForTest;
            var called = (await Ask("/api/game/buffs?" + Uri.EscapeDataString(BuffNames.Of(Invincible)!.Name))).Json.GetProperty("buffs").EnumerateArray().Select(b => b.GetProperty("id").GetInt32()).ToArray();
            Expect(called.Contains(Invincible) && (await Ask("/api/game/buffs?" + Invincible)).Json.GetProperty("buffs").GetArrayLength() == 1 && (await Ask("/api/game/buffs?xyzxyz")).Json.GetProperty("all").GetInt32() == 0, "Spielleitung: Buffs nach Namen oder Nummer");
            await Buff(Invincible, true, 60, to: second);
            Expect(fight.Wears(second).Any(b => b.Tid == Invincible && b.Left is > 50_000 and <= 60_000) && fight.Wears(first).All(b => b.Tid != Invincible), "Spielleitung: ein Buff für den Gast, eine Minute lang");
            await Buff(Invincible, false, to: second);
            int rare = Enumerable.Range(1, 10_000_000).First(id => BuffNames.Of(id)?.Kind is not null);
            await Buff(rare, true, 60, to: first);
            await Buff(Invincible, true, 60, aim: true);
            var worn = (await Look()).GetProperty("buffs");
            Expect(fight.Wears(second).All(b => b.Tid != Invincible) && fight.Wears(middle.Uid).Any(b => b.Tid == Invincible) && worn.GetProperty("mine").EnumerateArray().Any(b => b.GetProperty("id").GetInt32() == rare), "Spielleitung: weggenommen, einer für das Ziel, und einer, den keine Fähigkeit gibt");
            await Buff(Invincible, false, aim: true);
            Expect((await Buff(999_999_999, true, to: first)) is ["This cannot be done"], "Spielleitung: ein Buff, den es nicht gibt");

            Expect((await Want(new { @do = "slay" })) is [var fell] && fell.Contains("9008") && await Until(async () => game.FightForTest.On(copy).All(e => e.Npc.Tid != 9008)), "Spielleitung: der nächste Boss fällt");
            await Want(new { @do = "again" });
            Expect(await There(p => p.Copy is { Map: 1001, Difficulty: 3 } c && c.Uid != copy && Near(p)) && game.FightForTest.On(game.PlaceForTest(first)!.Scene).Count(e => e.Npc.Boss) == 3 && game.FightForTest.On(copy).Length == 0,
                "Spielleitung: von vorn, alle Bosse stehen wieder, beide vor demselben");

            // The lines of the encounter files are only for those who want them
            async Task<bool> Warned(long pid) => (await Look()).GetProperty("players").EnumerateArray().Single(p => p.GetProperty("pid").GetInt64() == pid).GetProperty("warnings").GetBoolean();
            bool quiet = !await Warned(first) && !await Warned(second);
            await Want(new { @do = "warnings", on = true, who = new[] { second } });
            Expect(quiet && !await Warned(first) && await Warned(second), "Spielleitung: Ansagen zu den Bossen sieht nur, wer sie einschaltet");
            await Want(new { @do = "warnings", on = false, who = both });
            await Want(new { @do = "safe", on = true, who = both });
            game.FightForTest.Fall(second);
            Expect(game.FightForTest.KeptOf(first) == 0 && game.FightForTest.DeathOf(second) is not null, "Spielleitung: unverwundbar gilt für Treffer, nicht für das Aufgeben");
            await Want(new { @do = "heal", who = both });
            Expect(game.FightForTest.DeathOf(second) is null && game.FightForTest.LifeOf(second) == 1, "Spielleitung: heilen stellt auch Gefallene auf");
            await Want(new { @do = "safe", on = false, who = both });
            await Want(new { @do = "leave", who = both });
            Expect(await There(p => p.Copy is null) && game.FightForTest.KeptOf(first) is null, "Spielleitung: beide wieder draußen");

            int spot = Travel.Stations.First(s => s.Value.Shown && s.Value.Map == 14).Key;
            await Want(new { @do = "place", id = spot, who = new[] { first } });
            Expect(await Until(async () => game.PlaceForTest(first)?.Map == 14) && game.PlaceForTest(second)!.Map != 14, "Spielleitung: nur wer gewählt ist, reist");
            await Want(new { @do = "bring", who = both });
            Expect(await There(p => p.Map == 14), "Spielleitung: zu mir geholt");
            var still = game.PlaceForTest(second)!;
            await friend.Send(0xFF, Pickle.Pack(97, new LuaTable().Set("x", still.X + 50000).Set("y", still.Y).Set("z", still.Z)));
            Expect(await Until(async () => (await Look()).GetProperty("players").EnumerateArray().Single(p => p.GetProperty("pid").GetInt64() == second) is var guest && guest.GetProperty("refused").GetInt32() > 0
                && guest.GetProperty("rule").GetString() == "movement too fast or too far") && game.PlaceForTest(second)!.X == still.X, "Spielleitung: sie zeigt, wenn eine Regel einen Mitspieler aufhält");
            await Want(new { @do = "item", id = 83886282, count = 2, who = new[] { second } });
            Expect(game.BagForTest(second)!.Count(83886282) == 2 && game.BagForTest(first)!.Count(83886282) == 0, "Spielleitung: ein Gegenstand für den Gast");
            Expect((await Ask("/api/game/items?" + Uri.EscapeDataString(Goods.NameOf(83886282)))).Json.GetProperty("items").GetArrayLength() > 0, "Spielleitung: Suche nach Gegenständen");
            var usualRules = Config.Now.Dungeons;
            await Want(new { @do = "limits", on = false });
            bool free = !Config.Now.Dungeons.LootLimits && !(await Look()).GetProperty("rules").GetProperty("limits").GetBoolean();
            await Want(new { @do = "limits", on = true });
            Expect(free && Config.Now.Dungeons == usualRules && usualRules.LootLimits, "Spielleitung: Beute einmal am Tag oder in der Woche, oder jedes Mal");
            Expect((await Want(new { @do = "line", text = "!who" })).Any(s => s.Contains("2 online")) && await Want(new { @do = "line", text = "ohne Ausrufezeichen" }) is ["This cannot be done"] && await Want(new { @do = "unsinn", who = both }) is ["This cannot be done"]
                && (await Ask("/api/game", new { @do = "place", id = "x" })).Status == 400, "Spielleitung: Befehle gehen, Unsinn nicht");

            // The same from the chat
            await host.Send(0xFF, Pickle.Pack(115, 0, "!together 1028 2"));
            Expect(await There(p => p.Copy is { Map: 1028, Difficulty: 2 }), "Befehl !together");
            int own = game.PlaceForTest(first)!.Scene;
            await friend.Send(0xFF, Pickle.Pack(115, 0, "!again"));
            await host.Send(0xFF, Pickle.Pack(115, 0, "!again"));
            Expect(await There(p => p.Copy is { Map: 1028 } c && c.Uid == own + 1), "Befehl !again, nur für Verwalter");
            Console.WriteLine("Teil Fenster bestanden");
            stop.Cancel();
            await serve;
            return true;
        }
        catch (Exception e) { Console.WriteLine("Teil Fenster FEHLGESCHLAGEN: " + e); return false; }
        finally { stop.Cancel(); try { Directory.Delete(root, true); } catch (IOException) { } }
    }
}
