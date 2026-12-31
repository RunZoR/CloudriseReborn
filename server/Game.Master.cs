namespace CloudriseReborn;

/// <summary>
/// For whoever runs the server: several steps at once, and for several players. The commands !together, !again, !ready, !gear, !safe and !strength
/// and the buttons in the window of the game master (<see cref="ShopAdmin"/>) end here.
/// </summary>
sealed partial class Game
{
    const int Potions = 50;
    const long StartMoney = 200_000;

    /// <summary>Those who stand on a map and can be changed.</summary>
    Connection[] Playing(IEnumerable<long>? who = null)
    {
        var all = SignedIn().Where(o => o.InWorld && o.Selected is not null && o.Items is not null).ToArray();
        return who is null ? all : [.. who.Distinct().Select(pid => all.FirstOrDefault(o => Pid(o.Selected!) == pid)).OfType<Connection>()];
    }

    /// <summary>Does something for each of them, while nothing else changes that player. Who has left the map meanwhile is passed over.</summary>
    static async Task ForEach(IEnumerable<Connection> who, CancellationToken stop, Func<Connection, Task> act)
    {
        foreach (var o in who) await With(o, stop, async () => { if (o.InWorld && o.Selected is not null && o.Items is not null) await act(o); });
    }

    async Task Lift(Connection t, int level, CancellationToken stop)
    {
        t.Items!.SetLevel(Levels.First - 1 + level);
        await ItemNews(t, stop);
    }

    async Task AllowFlying(Connection t, bool on, CancellationToken stop)
    {
        t.Mounts!.Gift = on;
        SaveMounts(t);
        await SkillNews(t, stop);
        if (LearnToFly(t)) await t.SendFrame(World.SyncUpdate, World.MayFly(Pid(t.Selected!), t.Mounts.MayFly), stop);
    }

    void Heal(Connection t)
    {
        long pid = Pid(t.Selected!);
        if (_fight.DeathOf(pid) is not null) _fight.Rise(pid);
        _fight.Restore(pid);
    }

    /// <summary>The way of fighting a player has chosen: 0 or 1.</summary>
    static int WayOf(Connection t) => (int)Combat.MasteryOf(t.Selected![IStorage.PreferenceKey] as LuaTable);

    /// <summary>A complete outfit of this level of equipment, put on at once. Way: the way of fighting, null for the one the player has chosen.</summary>
    async Task<string> Dress(Connection t, int tier, int? way, bool strong, CancellationToken stop)
    {
        var outfit = Outfits.Of(t.Items!.Vocation, way ?? WayOf(t), tier);
        if (outfit.Count == 0) return $"There is no equipment for {NameOf(t)}";
        if (t.Items.Level < outfit.Values.Max(tid => Items.Of(tid)!.Level)) return $"{NameOf(t)} needs level {Levels.Last - Levels.First + 1} for this equipment";
        int missing = t.Items.PutOn(outfit, strong);
        await ItemNews(t, stop);
        return missing == 0 ? $"{NameOf(t)} wears equipment of level {tier}" : $"{NameOf(t)} has no room in the bag, {missing} pieces are missing";
    }

    async Task Supply(Connection t, CancellationToken stop)
    {
        var bag = t.Items!;
        int potion = Items.CommonLoot(bag.Level).LastOrDefault(id => Items.For(id, bag.Vocation));
        if (potion != 0 && bag.Count(potion) is var has and < Potions) bag.Give(potion, Potions - has);
        if (bag.Money < StartMoney) bag.Pay(StartMoney - bag.Money);
        await ItemNews(t, stop);
    }

    /// <summary>Everything a fresh character needs to come along to the large dungeons.</summary>
    async Task<string> Prepare(Connection t, int tier, int? way, bool strong, CancellationToken stop)
    {
        const int Top = Levels.Last - Levels.First + 1;
        if (ShownLevel(t) < Top) await Lift(t, Top, stop);
        var said = await Dress(t, tier, way, strong, stop);
        await Supply(t, stop);
        await AllowFlying(t, true, stop);
        Heal(t);
        return said;
    }

    /// <summary>One group for all of them, a copy of the dungeon for that group, and everybody into it. The first one leads.</summary>
    async Task<string> Together(Connection[] who, int map, int difficulty, bool fresh, CancellationToken stop)
    {
        if (who.Length == 0) return "Nobody is on a map right now";
        if (!Dungeons.All.TryGetValue(map, out var dungeon) || !dungeon.Modes.TryGetValue(difficulty, out var mode)) return "This dungeon is not open at this difficulty";
        if (who.Length > mode.Most) return $"This dungeon takes {mode.Most} players at most";
        if (who.FirstOrDefault(o => o.Items!.Level < mode.Level) is { } small) return $"{NameOf(small)} needs level {mode.Level - Levels.First + 1} for this dungeon";
        if (!_teams.Gather(who)) return "Somebody has just left";
        string[] owners = [OwnerOf(who[0]), .. who.Select(o => OwnerOf(Pid(o.Selected!)))];
        while (_instances.Find(map, owners) is { } old && (fresh || old.Difficulty != difficulty)) CloseCopy(old);
        if (OpenCopy(owners[0], map, difficulty) is not { } copy) return "Too many dungeons are open right now, please try again later";
        var outside = who.Where(o => o.Place.Copy != copy).ToArray();
        await Bring(outside, copy.Entry with { Copy = copy }, stop);
        return outside.Length == 0 ? "All of you are in there already" : "";
    }

    /// <summary>The same dungeon from the beginning, for everybody in it, right in front of the boss they stood nearest to.</summary>
    async Task<string> Again(Connection c, CancellationToken stop)
    {
        if (c.Place.Copy is { Site: { } site } own)
        {
            string sorry = await EnterSite([.. Inside(own).Where(o => o.InWorld).OrderBy(o => o == c ? 0 : 1)], site.Plan.Name, false, true, stop);
            return sorry.Length > 0 ? sorry : "The dungeon begins again";
        }
        if (c.Place.Copy is not { } old || !Dungeons.All.TryGetValue(old.Map, out var dungeon)) return "You are not in a dungeon";
        var there = Inside(old).Where(o => o.InWorld).OrderBy(o => o == c ? 0 : 1).ToArray();
        double Far(Place p, float[] b) => Math.Abs(p.X - b[0]) + Math.Abs(p.Y - b[1]) + Math.Abs(p.Z - b[2]);
        var near = dungeon.Stops.SelectMany(s => s.Bosses).Where(b => b.Difficulties.Contains(old.Difficulty) && !Dungeons.Waits(old.Map, b.Tid)).MinBy(b => Far(c.Place, b.Place));
        CloseCopy(old);
        if (OpenCopy(old.Owner, old.Map, old.Difficulty) is not { } copy) return "Too many dungeons are open right now, please try again later";
        var boss = near is null ? null : _fight.On(copy.Uid).FirstOrDefault(e => e.Npc.Boss && e.Npc.Tid == near.Tid);
        var at = copy.Entry with { Copy = copy };
        await Bring(there, boss is null || Far(c.Place, near!.Place) > Far(copy.Entry, near.Place) ? at : Visiting(at, boss.Npc), stop);
        return "The dungeon begins again";
    }

    /// <summary>Everybody to the same place, side by side. The fallen stand up before.</summary>
    async Task Bring(IReadOnlyList<Connection> who, Place to, CancellationToken stop)
    {
        const double Apart = 90;
        int i = 0;
        await ForEach(who, stop, async o =>
        {
            Heal(o);
            double turn = (to.Face + 90) * Math.PI / 180, aside = (i + 1) / 2 * Apart * (i % 2 == 0 ? 1 : -1);
            i++;
            var at = to with { X = to.X + Math.Cos(turn) * aside, Y = to.Y + Math.Sin(turn) * aside };
            if (aside == 0 || Math.Abs((at = at with { Z = Floor.At(at.Map, at.X, at.Y, to.Z) + 20 }).Z - to.Z) > 150) at = to; // no ground there
            o.Guest = to.Copy;
            await GoTo(o, at, stop);
        });
    }

    Instance? OpenCopy(string owner, int map, int difficulty)
    {
        var rules = Config.Now.Dungeons;
        return _instances.Open(owner, Dungeons.Arrival(map, 0), difficulty, rules.MostCopies, i =>
        {
            var all = Dungeons.Enemies(map, difficulty, rules.Groups, rules.GroupSize).ToArray();
            i.Progress = new(map, difficulty, all.Where(n => !n.Boss).Select(n => n.Uid), Dungeons.Crowd(map, difficulty, rules.Groups, rules.GroupSize));
            foreach (var npc in all) _fight.Add(npc, map, i.Uid);
            LockUp(i);
            Program.Log($"Copy {i.Uid} of map {map}, difficulty {difficulty}, for {i.Owner}");
        });
    }

    /// <summary>The commands for several steps at once. False if it is none of them.</summary>
    async Task<bool> MasterCommand(Connection c, string[] w, CancellationToken stop)
    {
        string From(int i) => string.Join(' ', w.Skip(i));
        bool Number(int i, out int n) { n = 0; return i < w.Length && int.TryParse(w[i], out n); }
        Task Say(string text) => Tell(c, text, stop);
        Task Usage(string name) => Say("Use: " + Help.First(h => h.Name == name).Text);
        switch (w[0].ToLowerInvariant())
        {
            case "together":
                if (!Number(1, out int map) || !Number(2, out int difficulty)) { await Usage("together"); break; }
                await Say(await Together([c, .. Playing().Where(o => o != c)], map, difficulty, false, stop));
                break;
            case "again":
                await Say(await Again(c, stop));
                break;
            case "ready":
                await OnTarget(c, From(1), stop, async t => await Say(await Prepare(t, Outfits.Tiers[^1], null, false, stop)));
                break;
            case "gear":
            {
                bool chosen = Number(1, out int tier);
                if (!chosen) tier = Outfits.Tiers[^1];
                if (tier < Outfits.Tiers[0]) { await Say("Levels of equipment: " + string.Join(", ", Outfits.Tiers)); break; }
                await OnTarget(c, From(chosen ? 2 : 1), stop, async t => await Say(await Dress(t, tier, null, false, stop)));
                break;
            }
            case "safe":
            {
                string word = w.ElementAtOrDefault(1)?.ToLowerInvariant() ?? "";
                await OnTarget(c, From(word is "on" or "off" ? 2 : 1), stop, async t =>
                {
                    long pid = Pid(t.Selected!);
                    bool on = word is "on" or "off" ? word == "on" : _fight.KeptOf(pid) is null;
                    _fight.Keep(pid, on);
                    await Say(on ? $"{NameOf(t)} cannot fall any more" : $"{NameOf(t)} can fall again");
                });
                break;
            }
            case "strength":
                if (!Number(1, out int percent) || percent is < 0 or > 1000) { await Usage("strength"); break; }
                Config.Now = Config.Now with { Enemies = Config.Now.Enemies with { Damage = percent / 100.0 } };
                await Say($"Enemies hit with {percent} % of their strength now, until the server stops");
                break;
            case "master":
                if (!Config.Now.ShopPage) await Say("The window is switched off: shopPage in data/server.json");
                else if (!OperatingSystem.IsWindows() || !System.Net.IPAddress.IsLoopback(c.From)) await Say("Only on the computer the server runs on. On Linux its address comes from --shop-admin --no-browser");
                else
                {
                    try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(ShopAdmin.MasterAddress(_dataDir, Config.Now.ShopPageAt)) { UseShellExecute = true }); }
                    catch (Exception e) when (e is System.ComponentModel.Win32Exception or IOException) { await Say("The browser did not open. The address is in the window of the server"); break; }
                    await Say("The window of the game master opens in your browser");
                }
                break;
            default:
                return false;
        }
        return true;
    }
}
