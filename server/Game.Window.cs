namespace CloudriseReborn;

/// <summary>
/// The window of the game master beside the game: what it shows and what its buttons do. The page itself is in the folder shopadmin (master.*), <see cref="ShopAdmin"/> serves it
/// to this computer only. Who can open it could change the files of the server as well, so nobody is asked for a role here.
/// </summary>
sealed partial class Game
{
    /// <summary>What a button wants: for whom (numbers of characters), and what else it needs to know.</summary>
    internal sealed record Wish
    {
        public string Do { get; init; } = "";
        public long Me { get; init; } // the character the window speaks for
        public long[] Who { get; init; } = [];
        public int Id { get; init; }
        public int Mode { get; init; }
        public int Count { get; init; } = 1;
        public double Value { get; init; }
        public bool On { get; init; }
        public bool Strong { get; init; }
        public string Text { get; init; } = "";
        public long Target { get; init; }
        public Dictionary<long, int> Ways { get; init; } = [];
    }

    /// <summary>The character of an administrator who is in the game, the chosen one if there are several.</summary>
    Connection? Master(long wished)
    {
        var all = Playing().Where(MayCommand).ToArray();
        return all.FirstOrDefault(o => Pid(o.Selected!) == wished) ?? all.FirstOrDefault();
    }

    /// <summary>Everything that changes, the page asks once a second.</summary>
    internal object Overview(long wished)
    {
        var me = Master(wished);
        object Player(Connection o)
        {
            long pid = Pid(o.Selected!);
            return new
            {
                pid, name = NameOf(o), admin = o.Admin, vocation = o.Items?.Vocation ?? 0, level = ShownLevel(o), map = o.Place.Map, copy = o.Place.Copy?.Uid ?? 0, mode = o.Place.Copy?.Difficulty ?? 0, there = o.InWorld,
                life = Math.Round(_fight.LifeOf(pid), 3), fallen = _fight.DeathOf(pid) is not null, team = o.Team, leads = _teams.Leads(pid), kept = _fight.KeptOf(pid), warnings = WantsWarnings(o), way = WayOf(o), gear = o.Items?.GearLevel ?? 0, refused = o.Watch.Refused, rule = o.Watch.Said,
            };
        }
        object? Fight()
        {
            if (me?.Place.Copy is not { } copy || !Dungeons.All.TryGetValue(copy.Map, out var dungeon)) return null;
            var alive = _fight.On(copy.Uid).Where(e => e is { Npc.Boss: true, CalledBy: 0 }).ToArray();
            return new
            {
                map = copy.Map, mode = copy.Difficulty,
                bosses = dungeon.Stops.SelectMany(s => s.Bosses).Where(b => b.Difficulties.Contains(copy.Difficulty)).Select(b =>
                {
                    var e = alive.FirstOrDefault(a => a.Npc.Tid == b.Tid);
                    var plan = Choreography.Of(b.Tid, copy.Difficulty);
                    return new
                    {
                        tid = b.Tid, uid = e?.Npc.Uid ?? 0, name = plan?.Name ?? "", life = e is null ? 0 : Math.Round(Math.Max(0, e.Hp / e.MaxHp), 4), most = e is null ? 0 : Math.Round(e.MaxHp), hidden = e is null && IsToCome(copy.Uid, copy.Map, b),
                        phase = e?.Run?.Phase.Name ?? "", phases = plan?.Phases.Select(p => p.Name) ?? [],
                    };
                }),
            };
        }
        var trials = Trials.All();
        var results = Trials.Results();
        var trial = me is null ? null : trials.FirstOrDefault(t => t.Title == me.Trial);
        return new
        {
            me = me is null ? 0 : Pid(me.Selected!), language = me?.Language ?? "", players = SignedIn().Where(o => o.Selected is not null).Select(Player), fight = Fight(),
            rules = new { damage = Config.Now.Enemies.Damage, health = Config.Now.Bosses.Health, trust = Config.Now.TrustPlayers },
            trials = trials.Select((t, i) => new { number = i + 1, title = t.Title, pair = t.Together, answer = results.GetValueOrDefault(t.Title)?.Answer ?? "", note = results.GetValueOrDefault(t.Title)?.Note ?? "" }),
            trial = trial is null ? null : new { number = Array.IndexOf(trials, trial) + 1, title = trial.Title, words = trial.Words, question = trial.Question },
        };
    }

    /// <summary>What stays as it is: dungeons, places, levels of equipment.</summary>
    internal static object Lists() => new
    {
        dungeons = Dungeons.All.Select(d => new
        {
            id = d.Key, name = Travel.TitleOf(d.Key), raid = d.Value.Raid, door = d.Value.Door is not null, modes = d.Value.Modes.Select(m => new { id = m.Key, level = m.Value.Level - Levels.First + 1, min = m.Value.Min, most = m.Value.Most }),
            bosses = d.Value.Stops.SelectMany(s => s.Bosses).Select(b => b.Difficulties.Select(m => Choreography.Of(b.Tid, m)?.Name).FirstOrDefault(n => n is not null)).OfType<string>().Distinct(),
        }),
        places = Travel.Stations.Where(s => s.Value.Shown).Select(s => new { id = s.Key, map = s.Value.Map, name = Travel.SpotOf(s.Key), mapName = Travel.TitleOf(s.Value.Map) }),
        bosses = WorldBosses.All.Select(b => new { number = b.Number, map = b.Map, mapName = Travel.TitleOf(b.Map), level = WorldBosses.LevelOf(b) - Levels.First + 1 }),
        tiers = Outfits.Tiers,
        ways = Enumerable.Range(0, 10).Select(v => Enumerable.Range(0, Outfits.WaysOf(v)).Select(w => Combat.RoleOf(v, w) switch { Combat.Tank => "tank", Combat.Healer => "healer", _ => v == 2 ? w == 0 ? "ranged" : "melee" : "damage" })),
    };

    /// <summary>Items by a part of their name, for the search of the window.</summary>
    internal static object FindItems(string text)
    {
        var (best, all) = Goods.Find(text, 40);
        return new
        {
            all, items = best.Select(id => new
            {
                id, name = Goods.NamesOf(id), quality = Goods.QualityOf(id), gear = Equips.Of(id)?.Level ?? 0, vocations = Items.Of(id)?.Vocations ?? 0, level = (Items.Of(id)?.Level ?? 0) - Levels.First + 1,
            }),
        };
    }

    /// <summary>Does what a button wants. Returns what there is to say about it, in the words of the server.</summary>
    internal async Task<string[]> Obey(Wish o, CancellationToken stop)
    {
        var said = new List<string>();
        if (Master(o.Me) is not { } me) return ["No administrator is in the game right now"];
        var who = Playing(o.Who).OrderBy(c => c == me ? 0 : 1).ToArray();
        said.AddRange(SignedIn().Where(c => c.Selected is not null && !c.InWorld && o.Who.Contains(Pid(c.Selected))).Select(c => $"{NameOf(c)} is still loading a map, please try again"));

        async Task Line(string line)
        {
            // The answers go to the chat as well. A command may take its time, but nobody waits longer than this for it.
            var heard = me.Heard = new();
            try { await Command(me, line, stop).WaitAsync(TimeSpan.FromSeconds(10), stop); }
            catch (TimeoutException) { heard.Enqueue("This takes longer, the answer comes into the chat"); }
            me.Heard = null;
            said.AddRange(heard);
        }
        async Task Travelling(Place to, bool guests = false)
        {
            foreach (var c in who.Where(c => c.Place.Copy is null || c.Place.Copy != to.Copy)) c.Guest = guests ? to.Copy : null;
            await Bring(who, to, stop);
        }

        string[] alone = ["dungeon", "again", "boss", "phase", "slay", "strength", "health", "trust", "say", "line", "test", "dummy"];
        if (who.Length == 0 && !alone.Contains(o.Do)) return ["Nobody is chosen who is on a map right now"];
        switch (o.Do)
        {
            case "ready": await ForEach(who, stop, async c => said.Add(await Prepare(c, o.Id, WayFor(c), o.Strong, stop))); break;
            case "gear": await ForEach(who, stop, async c => said.Add(await Dress(c, o.Id, WayFor(c), o.Strong, stop))); break;
            case "level" when o.Id is >= 1 and <= Levels.Last - Levels.First + 1: await ForEach(who, stop, c => Lift(c, o.Id, stop)); break;
            case "supplies": await ForEach(who, stop, c => Supply(c, stop)); break;
            case "fly": await ForEach(who, stop, c => AllowFlying(c, o.On, stop)); break;
            case "heal": await ForEach(who, stop, c => { Heal(c); return Task.CompletedTask; }); break;
            case "safe": foreach (var c in who) _fight.Keep(Pid(c.Selected!), o.On); break;
            case "warnings": await ForEach(who, stop, c => { Keep(c, Warnings, o.On); return Task.CompletedTask; }); break;
            case "item" when Items.Of(o.Id) is not null: await ForEach(who, stop, async c => { c.Items!.Give(o.Id, Math.Clamp(o.Count, 1, MostGiven)); await ItemNews(c, stop); }); break;
            case "money": await ForEach(who, stop, async c => { c.Items!.Pay(Math.Clamp((long)o.Value, 0, MostMoney)); await ItemNews(c, stop); }); break;
            case "group": if (!_teams.Gather(who)) said.Add("Somebody has just left"); break;
            case "dungeon": said.Add(await Together(who.Length == 0 ? [me] : who, o.Id, o.Mode, o.On, stop)); break;
            case "again": said.Add(await Again(me, stop)); break;
            case "leave": await ForEach(who, stop, async c => { Heal(c); if (c.Place.Copy is not null) await LeaveDungeon(c, stop); }); break;
            case "boss":
                if (me.Place.Copy is not { } copy || _fight.On(copy.Uid).FirstOrDefault(e => e.Npc.Uid == o.Target) is not { } boss) { said.Add("This boss is not here any more"); break; }
                if (who.Length == 0) who = [me];
                await Travelling(BeforeIt(me.Place, boss.Npc), guests: true);
                break;
            case "phase": said.Add(_fight.Skip(me.Place.Scene, o.Text) ?? "No boss with a file is fighting here"); break;
            case "slay": said.Add(_fight.Slay(Pid(me.Selected!))); break;
            case "bring": who = [.. who.Where(c => c != me)]; await Travelling(me.Place, guests: true); break;
            case "visit" when Playing([o.Target]) is [var host]: who = [me]; if (host != me) await Travelling(host.Place, guests: true); break;
            case "place" when Travel.Stations.TryGetValue(o.Id, out var station): await Travelling(station.Place); break;
            case "map" when Travel.Command($"!map {o.Id}", me.Place.Map) is { } map: await Travelling(map); break;
            case "door" when Dungeons.All.GetValueOrDefault(o.Id)?.Door is { } door: await Travelling(new(door.Map, door.Place[0] + 150, door.Place[1], door.Place[2] + 20, 180)); break;
            case "worldboss" when WorldBosses.All.FirstOrDefault(b => b.Number == o.Id) is { } wild: await Travelling(new(wild.Map, wild.Place[0] + 600, wild.Place[1], wild.Place[2] + 50, 180)); break;
            case "strength" when o.Value is >= 0 and <= 10: Config.Now = Config.Now with { Enemies = Config.Now.Enemies with { Damage = o.Value } }; break;
            case "health" when o.Value is > 0 and <= 100: Config.Now = Config.Now with { Bosses = Config.Now.Bosses with { Health = o.Value } }; break;
            case "trust": Config.Now = Config.Now with { TrustPlayers = o.On }; break;
            case "kick": foreach (var c in who.Where(c => c != me)) c.Kick("by the game master"); break;
            case "say" when o.Text.Trim().Length > 0: await Line("!announce " + o.Text.Trim()); break;
            case "line" when o.Text.TrimStart().StartsWith('!'): await Line(o.Text.Trim()); break;
            case "dummy": await Line(o.On ? "!dummy" : "!dummy off"); break;
            case "test" when o.Text.TrimStart('!') is var words && Trials.IsOwn(words): await Line("!" + words); break;
            default: said.Add("This cannot be done"); break;
        }
        me.Log($"Game master: {o.Do}{(o.Id != 0 ? $" {o.Id}" : "")}{(o.Mode != 0 ? $" {o.Mode}" : "")} for {string.Join(", ", who.Select(NameOf))}");
        return [.. said.Where(s => s.Length > 0)];

        int? WayFor(Connection c) => o.Ways.TryGetValue(Pid(c.Selected!), out int way) ? way : null;
    }
}
