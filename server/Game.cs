namespace CloudriseReborn;

/// <summary>
/// Everything the server does for a client. The numbers come from the client's modules/net/net script.
/// This file holds what all topics share. Each topic has its own file (Game.Quests.cs, Game.Items.cs ...) with one
/// method that says whether it has handled a message. A new topic gets a new file and one line in <see cref="Handle"/>.
/// </summary>
sealed partial class Game
{
    const int Uid = 1, ServerId = 1;
    readonly Lock _lock = new();
    internal int PendingChanges => _store.PendingChanges;
    readonly Database _store;

    /// <summary>Null: nobody needs a password and everybody is an administrator. Only for the own computer.</summary>
    readonly Accounts? accounts;
    public bool HasPasswords => accounts is not null;

    readonly string _dataDir;

    public Game(string dataDir, Accounts? accounts = null)
    {
        _dataDir = dataDir;
        _store = new Database(dataDir);
        _mall = new(dataDir);
        _banners = new(dataDir);
        _settings = new(dataDir);
        this.accounts = accounts;
        _fight = new(
            (scene, owner, type, frame) => { lock (_world) foreach (var o in Viewers(owner, scene)) o.Post(type, frame); },
            (scene, owner, message) =>
            {
                var frame = Pickle.Pack(message);
                lock (_world) foreach (var o in Viewers(owner, scene)) o.Post(World.ScriptFrame, frame);
            },
            (enemy, by) =>
            {
                double worth = enemy.Npc.Boss ? 10 : _instances.DifficultyOf(enemy.Scene) == 0 ? Loot.Now.Field.WorthOf(enemy.Npc.Rank) : 1; // our own rule
                Program.Log($"Enemy {enemy.Npc.Tid} defeated by {string.Join(", ", by)}");
                var shares = _teams!.Share(_fight!.Credited(by));
                lock (_world) foreach (var (pid, share) in shares) if (_online.TryGetValue(pid, out var o)) o.Defeated.Enqueue((enemy.Npc.Tid, enemy.Npc.Level, share * worth));
                Spoils(enemy, shares);
                if (enemy.Npc.Boss && _instances.ByUid(enemy.Scene) is { } copy) { _ = Unveil(copy, enemy); OpenGates(copy); }
            },
            pid => { lock (_world) return _online.GetValueOrDefault(pid)?.Place ?? PartnerOf(pid)?.At ?? _fight?.AllyOf(pid)?.At; },
            (pid, death, defeated) =>
            {
                Connection? c;
                lock (_world) c = _online.GetValueOrDefault(pid);
                if (c is null) return;
                c.Log("The character fell");
                _ = Fallen(c, pid, death);
                if (defeated) _ = WearOut(c);
            },
            pid => { lock (_world) return _online.GetValueOrDefault(pid)?.Stats ?? PartnerOf(pid)?.Outfit.Stats ?? _fight?.AllyOf(pid)?.Stats ?? Stats.Bare; },
            pid => { lock (_world) return _online.GetValueOrDefault(pid)?.Resources; },
            (pid, type, frame) => { Connection? c; lock (_world) c = _online.GetValueOrDefault(pid); c?.Post(type, frame); },
            (pid, owner, frames) =>
            {
                lock (_world)
                {
                    if (!_online.TryGetValue(pid, out var c) || !c.Sees(owner)) return;
                    foreach (var (type, frame) in frames) c.Post(type, frame);
                }
            },
            scene => { lock (_world) return [.. _online.Where(o => scene is null || o.Value.Place.Scene == scene).Select(o => o.Key), .. PartnersOn(scene)]; });
        _teams = new(
            pid => { lock (_world) return _online.GetValueOrDefault(pid); },
            _fight.LifeOf,
            (pid, team) => { var frame = World.Team(pid, team); lock (_world) foreach (var o in Viewers(pid)) o.Post(World.SyncUpdate, frame); });
        _finder = new(_teams.Mates, _teams.SizeOf, _teams.Leads, (c, level) => Allowed(c, (c.Items?.Level ?? 0) >= level, "level too low for the group search"), group => _ = Task.Run(() => EnterTogether(group)))
        {
            People = _teams.People, GoesOn = GoesOn, Fights = copy => _fight.IsBattle(copy.Uid), AddTo = _teams.Join, Returns = ReturnsTo,
        };
        _teams.Refills = (leader, size) => RefillOf(leader.Place.Copy) is { } queue && size < Finder.Needed(queue) && GoesOn(leader.Place.Copy!);
        _teams.Alone += Inherit;
        _trades = new(pid => { lock (_world) return _online.GetValueOrDefault(pid); });
        _friends = new(_store, pid => { lock (_lock) return _holders.GetValueOrDefault(pid); });
        _mail = new(_store, pid => { lock (_lock) return _holders.GetValueOrDefault(pid); }, Keep, (from, to) => _guilds!.Share(from, to, GuildRules.FreeLetters));
        _auction = new(_store, _mail, pid => { lock (_lock) return _holders.GetValueOrDefault(pid); }, Keep);
        _shared = new(_store, Keep, account => SignedIn().Where(o => o.Account.Equals(account, StringComparison.OrdinalIgnoreCase)));
        _guilds = new(_store, pid => { lock (_lock) return _holders.GetValueOrDefault(pid); }, Keep,
            (pid, guild, name) => { var frame = World.Guild(pid, guild, name); lock (_world) foreach (var o in Viewers(pid)) o.Post(World.SyncUpdate, frame); });
        foreach (var (map, here) in Quests.Enemies) foreach (var npc in here) if (!npc.Rival) _fight.Add(npc, map);
        foreach (var (map, boss) in WorldBosses.Standing) _fight.Add(boss, map);
        foreach (var (map, spirit) in Spirits.Standing) _fight.Add(spirit, map);
        _fight.Returned += e => { foreach (var o in OnScene(e.Scene)) if (SeesFigure(o, e.Npc.Tid)) Present(o, e); };
        _fight.Meets = (pid, e) =>
        {
            if (!IsOfMausoleum(e.Map, e.Npc.Tid)) return true;
            lock (_world) return _online.GetValueOrDefault(pid)?.Sees(e.Npc.Uid) == true;
        };
        _fight.Dragged += (pid, to) => _ = Drag(pid, to);
        _fight.Lifted += (pid, to) => _ = Lift(pid, to);
        _fight.Shouted += (pid, channel, text) => _ = Task.Run(() => Shout(pid, channel, text));
        _teams.Grew += (who, others) => Welcomed(who, others, Shouts.Moment.JoinsGroup, Shouts.Moment.GroupGrows);
        _guilds.Grew += (who, others) => Welcomed(who, others, Shouts.Moment.JoinsGuild, Shouts.Moment.GuildGrows);
        _fight.Raised += (pid, by, death) => { if (!PartnerRises(pid) && !AllyRises(pid)) _ = Offer(pid, by, death); };
        _fight.Interrupted += Stopped;
        _fight.DidNothing += NothingHappened;
        _fight.HasTried += pid => _ = Task.Run(() => WriteTryout(pid));
        _fight.Practised += (pid, done) =>
        {
            Connection? c;
            lock (_world) c = _online.GetValueOrDefault(pid);
            if (c?.Selected is { } actor) c.Post(World.ScriptFrame, Pickle.Pack(World.ChatMessage, 0L, World.PlayerLink(actor), "Server: " + done, null));
        };
        _fight.Dressed += e => { foreach (var o in OnScene(e.Scene)) Dress(o, e); };
        _fight.Warns = Warn;
        _fight.Flagged += Flag;
        _fight.Learnt += LessonNews;
        _fight.Strays += (pid, seconds) =>
        {
            Connection? c;
            lock (_world) c = _online.GetValueOrDefault(pid);
            c?.Post(World.ScriptFrame, Pickle.Pack(World.ChatMessage, 60L, "", $"Come back to the flag within {seconds} seconds, or the duel is lost", null));
        };
        _fight.Cooling = _cooldowns;
        _fight.MealEnded = pid => _ = Task.Run(() => MealOver(pid));
        _fight.ToOthers = (scene, who, type, frame) => { lock (_world) foreach (var o in Viewers(who, scene)) if (o.Selected is not { } a || Pid(a) != who) o.Post(type, frame); };
        _fight.PlacesChanged = pid => _ = Task.Run(() => RenewBars(pid));
        _fight.Asks = Question;
        _fight.Landed = (pid, it) => _ = Task.Run(async () => { try { await Land(pid, it); } catch (Exception e) when (e is not OutOfMemoryException) { Program.Log("Fishing: " + e); } });
        _fight.TackleOf = pid => { lock (_world) return _online.GetValueOrDefault(pid)?.Tackle; };
        _fight.GleamingFor = pid => { lock (_world) return _online.GetValueOrDefault(pid)?.Gleaming ?? []; };
        _fight.Caught = (pid, tid) => _ = Task.Run(() => KeepSpirit(pid, tid));
        _fight.Taught = Teach;
        _fight.Victor = pid => { lock (_world) _online.GetValueOrDefault(pid)?.Happened.Enqueue(Achievements.DuelWon); };
        _fight.AimOf = pid => _fight.AllyOf(pid) is { } ally ? ally.Aim : Target(pid);
        long Target(long pid) { lock (_world) return _online.GetValueOrDefault(pid)?.Target ?? 0; }
        _fight.SquadOf = pid => { lock (_world) return _online.GetValueOrDefault(PartnerOf(pid)?.Owner ?? _fight.AllyOf(pid)?.Owner ?? pid)?.Squad ?? 1; };
        _fight.TeamOf = pid => { lock (_world) return MatesOf(pid); };
        _fight.LooksOf = pid => { lock (_world) return _online.GetValueOrDefault(pid) is { Selected: { } actor, Outfit: { } outfit } ? Visible.Of(actor, outfit.Worn) : null; };
        if (Config.Now is var set && (set.SkillPrograms || set.Enemies.Programs))
            Program.Log(_fight.UsePrograms(set.SkillPrograms, enemies: set.Enemies.Programs) ? $"The skills of {(!set.SkillPrograms ? "the enemies" : set.Enemies.Programs ? "players and enemies" : "the players")} follow the programs of the client"
                : "The programs of the client are not there, the skills go by the tables");
        _homes = new(_store);
        _moderation = new(dataDir);
        OldSaves.Import(dataDir, _store);
        _lastPid = Math.Max(1000, _store.LastId());
        foreach (var name in _store.Names()) CountName(name, 1);
    }

    readonly Homes _homes;
    internal Homes HomesForTest => _homes;
    internal Fight FightForTest => _fight;
    internal int SignedInForTest { get { lock (_world) return _signedIn.Count; } }
    internal Connection? PlayerForTest(long pid) { lock (_world) return _online.GetValueOrDefault(pid); }
    internal Task GoForTest(Connection c, Place to, CancellationToken stop) => With(c, stop, () => GoTo(c, to, stop));
    /// <summary>Ends a quest whatever is left to do for it, so that a test can go on behind a fault.</summary>
    internal Task EndForTest(Connection c, int quest, CancellationToken stop) => With(c, stop, async () =>
    {
        c.Quests!.Active[quest] = Quests.Ready;
        await Quests.Submit(c, c.Quests, quest, stop);
        await SaveQuests(c, stop);
    });
    readonly Fight _fight;
    internal Bag? BagForTest(long pid) { lock (_world) return _online.GetValueOrDefault(pid)?.Items; }
    internal bool KnowsForTest(long pid, int skill) { Connection? c; lock (_world) c = _online.GetValueOrDefault(pid); return c is not null && KnowsSkill(c, skill); }
    internal Place? PlaceForTest(long pid) { lock (_world) return _online.GetValueOrDefault(pid)?.Place; }
    readonly Teams _teams;
    readonly Trades _trades;
    readonly Friends _friends;
    readonly Mail _mail;
    readonly Guilds _guilds;
    readonly SharedBank _shared;
    readonly AuctionHouse _auction;
    readonly Cooldowns _cooldowns = new();
    public Task RunWorld(CancellationToken stop) => Task.WhenAll(_fight.Run(stop), RunTeams(stop), RunTrades(stop), RunLessons(stop), RunEvents(stop), RunMail(stop), RunGuilds(stop), RunDaylight(stop), RunAuction(stop), RunDungeons(stop), RunReports(stop));

    readonly HashSet<Task> _playing = [];

    /// <summary>Remembers a connection as long as it runs, so that the server can wait for the last saving.</summary>
    public async Task Playing(Task connection)
    {
        lock (_playing) _playing.Add(connection);
        try { await connection; } finally { lock (_playing) _playing.Remove(connection); }
    }

    internal bool FlushPlayerData(TimeSpan patience) => _store.Flush(patience);

    /// <summary>All connections have ended and everything is saved.</summary>
    public async Task Closed(TimeSpan patience)
    {
        Task[] left;
        lock (_playing) left = [.. _playing];
        await Task.WhenAny(Task.WhenAll(left), Task.Delay(patience));
        _store.Dispose(); // writes what is left
    }

    /// <summary>Script messages. The topics are asked in turn, the first one that knows the message handles it.</summary>
    public async Task Handle(Connection c, int msg, object?[] a, CancellationToken stop)
    {
        if (await TradeMessage(c, msg, a, stop) || DuelMessage(c, msg, a)) return;
        // Commands may change another player. They take the gates themselves and never two at once.
        if (msg == 115 && a.ElementAtOrDefault(1) is string line && line.StartsWith('!')) { await Command(c, line, stop); return; }
        if (HasPasswords && !c.Admin && IsHeavy(msg)) await c.Watch.Work.Wait(stop);
        // The gate keeps the swap of a trade away from the bag while the player's own message changes it.
        await c.Gate.WaitAsync(stop);
        try { await Dispatch(c, msg, a, stop); }
        finally { c.Gate.Release(); }
    }

    /// <summary>Messages that read or write files. One player asking for them without end would hold up everybody.</summary>
    static bool IsHeavy(int msg) => msg is 292 or 304 or 166 or 10 or 262 or World.Unstuck // characters, travelling
        or 11 or 307 or 172 or Biographies.Start or Biographies.Stop or 27 or 188 or 63 or 479 or Chapters.Take // quests and friendship
        or 258 or 198 or 434 or 395 or 127 or 298 or Bag.ShareSet or Bag.OrderSet or 222 or 140 or 502 // items
        or RaiseCollection
        or 29 or 158 or 287 or 243 // shops, trading
        or Forge.Strengthen or Forge.Enchanting or Forge.Repair
        or 177 or 34 or 429 or 322 // shop window, wardrobe
        or PlayerPreferences.SaveGame or PlayerPreferences.SaveChat or PlayerPreferences.SaveHud or PlayerPreferences.SelectHud
        or PlayerPreferences.SaveItemShortcuts or PlayerPreferences.SetSlot or PlayerPreferences.SetSkill or Combat.Choose or Combat.ChangeMastery or Combat.ChangeConfiguration or Combat.SwitchGlyph
        or PlayerPreferences.SaveKeys or PlayerPreferences.SelectKeys or PlayerPreferences.HoldSkill or PlayerPreferences.AimSkill or PlayerPreferences.NameConfiguration or Hints.End
        or 351 or 383 or 107 or 33 or 12 or 148 or 398 or 176 // guild abilities, tasks and bank
        or SharedBank.Put or SharedBank.Take or SharedBank.Move
        or 503 or 401 or 396 or 375 or 7 or 104 // friends, ignored players, search
        or 363 or 165 or 296 or 218 or 190 or 98 or 50 or 44 // mail
        or 554 or 37 or 450 or 534 or 56 or 433 or 470 or 20 or 539 or 55 or 340 or 119 or 36 or 60 or 133 or 288 or 75 or 155 // guilds
        or AuctionHouse.Search or AuctionHouse.MySales or AuctionHouse.MyBids or AuctionHouse.PlaceBid or AuctionHouse.Buyout or AuctionHouse.Put or AuctionHouse.Cancel or AuctionHouse.Market
        or MakeRecipe or CookRecipe or StudyRecipe or RefineMaterial or ExtractFromSlot or ExtractByItem or CookIngredients
        or BuyHome or BuyFreeHome or MoveHome or ReturnHome or HomesOfPlanet or SavePlan or LoadPlan or KeepPrefab
        or Combat.Choose or Combat.ChangeMastery or Combat.ChangeConfiguration or Combat.SwitchGlyph
        or Pets.Change or Pets.Feed or Pets.FeedGear or Astral.Light or Titles.Wear or Titles.TakeOff or Portraits.Select
        or 167; // mounts

    async Task Dispatch(Connection c, int msg, object?[] a, CancellationToken stop)
    {
        bool handled =
            await WorldMessage(c, msg, a, stop) ||
            await CharacterMessage(c, msg, a, stop) ||
            await PreferenceMessage(c, msg, a, stop) ||
            await TalentMessage(c, msg, a, stop) ||
            await QuestMessage(c, msg, a, stop) ||
            await BiographyMessage(c, msg, a, stop) ||
            await FriendshipMessage(c, msg, a, stop) ||
            await ChapterMessage(c, msg, a, stop) ||
            await ItemMessage(c, msg, a, stop) ||
            await ShopMessage(c, msg, a, stop) ||
            await SharedBankMessage(c, msg, a, stop) ||
            await ForgeMessage(c, msg, a, stop) ||
            await MallMessage(c, msg, a, stop) ||
            await WindowMessage(c, msg, a, stop) ||
            await AgendaMessage(c, msg, a, stop) ||
            await HintMessage(c, msg, a, stop) ||
            await GestureMessage(c, msg, a, stop) || // before the mounts, both use 85
            await ExitMessage(c, msg, stop) ||
            await MountMessage(c, msg, a, stop) ||
            await CollectionMessage(c, msg, a, stop) ||
            await FormMessage(c, msg, a, stop) ||
            FishingMessage(c, msg, a) ||
            await PetMessage(c, msg, a, stop) ||
            await AstralMessage(c, msg, a, stop) ||
            await InspectMessage(c, msg, a, stop) ||
            await TitleMessage(c, msg, a, stop) ||
            PortraitMessage(c, msg, a) ||
            await TeamMessage(c, msg, a, stop) ||
            c.InWorld && DropMessage(c, msg, a) ||
            c.InWorld && FinderMessage(c, msg, a) ||
            FriendMessage(c, msg, a) ||
            await MailMessage(c, msg, a, stop) ||
            await GuildMessage(c, msg, a, stop) ||
            await AuctionMessage(c, msg, a, stop) ||
            await CraftMessage(c, msg, a, stop) ||
            await HomeMessage(c, msg, a, stop) ||
            await ChatMessage(c, msg, a, stop);
        if (!handled) c.Log($"Message {msg} is not answered yet");
    }

    /// <summary>Frames that are not script messages.</summary>
    public async Task HandleNative(Connection c, int type, byte[] p, CancellationToken stop)
    {
        bool handled;
        await c.Gate.WaitAsync(stop);
        try
        {
            handled =
                await WorldFrame(c, type, p, stop) ||
                await FightFrame(c, type, p, stop);
        }
        finally { c.Gate.Release(); }
        if (!handled) c.Log($"← Type {type} (still unknown), {p.Length} bytes: {Convert.ToHexString(p.AsSpan(0, Math.Min(400, p.Length)))}");
    }

    // Players on loaded maps. Game.Sight keeps the cells under the same lock.
    readonly Lock _world = new();
    readonly Dictionary<long, Connection> _online = [];

    // Everybody who has logged in, also while choosing a character or loading a map.
    readonly HashSet<Connection> _signedIn = []; // under _world
    Connection[] SignedIn() { lock (_world) return [.. _signedIn]; }

    /// <summary>The connection is gone for good.</summary>
    public void OnClosed(Connection c) { lock (_world) _signedIn.Remove(c); }

    Connection[] OnScene(int scene) { lock (_world) return [.. _online.Values.Where(o => o.Place.Scene == scene)]; }

    /// <summary>Also called when the player leaves the world.</summary>
    public void OnDisconnect(Connection c)
    {
        ClearLesson(c);
        if (c.InWorld) ShoutAt(c, Shouts.Moment.Leaves);
        SaveOnline(c, end: true);
        if (c.InWorld) { SavePlace(c); KeepEffects(c); _fight.Left(Pid(c.Selected!)); }
        Vanish(c);
        LetGo(c);
        _finder.Left(c); // before the group, it tells the others
        _teams.Left(c);
        _friends.Left(c);
        _guilds.Left(c);
        c.MailTold = false;
    }

    void SaveOnline(Connection c, bool end = false)
    {
        if (c.Online?.Count(Environment.TickCount64, end) is { } time) Store(c, IStorage.OnlineKey, time);
    }

    const string QuestKey = IStorage.QuestKey, PlaceKey = IStorage.PlaceKey, ItemKey = IStorage.ItemKey;

    void Store(Connection c, string part, LuaTable value)
    {
        if (c.Selected?["pid"] is not long pid) return;
        lock (_lock)
        {
            if (!Holds(c)) return; // somebody else plays it now
            _store.Save(pid, part, value);
            if (part != ItemKey || c.Items is not { } bag) return;
            var (settings, rest) = (c.Selected[IStorage.PreferenceKey] as LuaTable, bag.Rest());
            if (Pickle.Pack(rest).AsSpan().SequenceEqual(Pickle.Pack(settings?[Bag.RestKey] as LuaTable ?? new()))) return;
            var next = PlayerPreferences.With(settings, Bag.RestKey, rest.Hash.Count == 0 ? null : rest);
            c.Selected = PlayerPreferences.With(c.Selected, IStorage.PreferenceKey, next);
            _store.Save(pid, IStorage.PreferenceKey, next);
        }
    }

    static long? At(object?[] a, int i) => a.ElementAtOrDefault(i) is long n and >= int.MinValue ? n : null;
    static double? Num(object? v) => v switch { long n => n, double d when double.IsFinite(d) => d, _ => null };
}
