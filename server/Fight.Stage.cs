namespace CloudriseReborn;

/// <summary>
/// The programs of the client's skills, effects, buffs and passives run here as they did on the original server: those of the players if the owner wants it (skillPrograms
/// in server.json, or !scripts), those of the enemies unless he does not (enemies.programs). They come from the player's own client, see <see cref="Library"/>. What they
/// may use is in Fight.Figures.cs: they ask, start effects and give buffs, but health, damage and messages stay the business of this server. How a skill, an effect and a
/// buff take their course is in Fight.Acts.cs, what is different for enemies in Fight.Scripted.cs.
/// </summary>
sealed partial class Fight
{
    Stage? _stage;
    readonly List<(Enemy, long[])> _died = []; // in a program, reported by Settle
    readonly List<(long, long)> _fell = [];

    /// <summary>What the programs want to know of a player. Picks: what is chosen in the skill book. Places: see <see cref="Combat.Variants"/>. Special: properties only the stars set, see <see cref="Astral.Specials"/>.</summary>
    public sealed record Person(string Name, int Vocation, int Mastery, int Level, int Gender, IReadOnlyDictionary<long, int> Picks, LuaTable Places, IReadOnlyDictionary<(int Id, bool Passive), int> Levels, IReadOnlyDictionary<int, double>? Special = null)
    {
        /// <summary>The creature a Fox Mage has caught last, see Fight.Beasts.cs.</summary>
        public int Caught { get; init; }
        /// <summary>His body as the rows of the moves count them: 1 a man, 2 a woman, 3 the small one.</summary>
        public int Body { get => field > 0 ? field : Gender + 1; init; }
    }
    readonly Dictionary<long, Person> _people = [];
    readonly HashSet<long> _picked = []; // who has other talents since his passives were learned last
    public void Know(long pid, Person person)
    {
        lock (_lock)
        {
            var last = _people.GetValueOrDefault(pid);
            var before = last?.Special;
            _people[pid] = person;
            if (_stage is null) return;
            _stage.Anew(pid);
            if (last is not null && !last.Picks.OrderBy(p => p.Key).SequenceEqual(person.Picks.OrderBy(p => p.Key))) _picked.Add(pid);
            // The passives of everybody stay when the way of fighting changes, and one of them looks at it.
            if (last is not null) foreach (var (n, was, now) in new[] { (7, last.Mastery, person.Mastery), (9, last.Level, person.Level) }) _stage.Changes(pid, n, (long)was, (long)now);
            foreach (int n in (before?.Keys ?? []).Union(person.Special?.Keys ?? [])) _stage.Changes(pid, n, before?.GetValueOrDefault(n) ?? 0, person.Special?.GetValueOrDefault(n) ?? 0);
        }
        Settle();
    }
    /// <summary>A player has chosen somebody else. Healers have two skills in one place, for friends and for enemies (passive/1051002).</summary>
    public void Chose(long pid, long was, long now) { lock (_lock) _stage?.Changes(pid, 185, was, now); }
    /// <summary>Whom a player has chosen, and who is in its group. Both are asked with the lock held.</summary>
    public Func<long, long> AimOf { get; set; } = _ => 0;
    public Func<long, long[]> TeamOf { get; set; } = pid => [pid];
    /// <summary>Which five of a raid a player belongs to. Some heals only reach those.</summary>
    public Func<long, int> SquadOf { get; set; } = _ => 1;
    /// <summary>How a player looks, for somebody who takes his shape. Null if he is not here.</summary>
    public Func<long, LuaTable?> LooksOf { get; set; } = _ => null;
    public Cooldowns Cooling { get; set; } = new();
    /// <summary>A program has put another skill in a place of the bars. The client has heard it, its bars have to be built anew.</summary>
    public Action<long>? PlacesChanged { get; set; }
    public bool HasPrograms { get { lock (_lock) return _stage is { ForPlayers: true }; } }

    /// <summary>A fight has given this player a skill of its own for a while, with a button beside the bars.</summary>
    public bool Lends(long pid, int skill) { lock (_lock) return _stage?.Lends(pid, skill) == true; }
    public bool HasEnemyPrograms { get { lock (_lock) return _stage is { ForEnemies: true }; } }

    /// <summary>Lets the programs of the players and of the enemies run or stops them. Returns false if there are none.</summary>
    public bool UsePrograms(bool players, Library? library = null, bool trace = false, bool enemies = false)
    {
        bool on = players || enemies;
        if (on && (library ??= Library.Open()) is null) return false;
        lock (_lock)
        {
            _stage?.Close();
            _stage = on ? new Stage(this, library!) { Trace = trace, ForPlayers = players, ForEnemies = enemies } : null;
            foreach (var (pid, perks) in _perks) { perks.Rows = RowsOf(pid); _stage?.Learn(pid, perks.Passives); }
        }
        Settle();
        return true;
    }

    Func<string, int, Lua.Table?>? RowsOf(long pid) => _stage is not { ForPlayers: true } ? null : (kind, id) => { lock (_lock) return _stage?.Row(pid, kind, id); };

    /// <summary>The player lets go of a skill it was holding.</summary>
    public void Release(long pid) { lock (_lock) _stage?.Release(pid); Settle(); }

    /// <summary>Reports who has fallen in a program. Never with the lock held, because others are told.</summary>
    void Settle()
    {
        if (_lock.IsHeldByCurrentThread) return;
        (Enemy, long[])[] died;
        (long, long)[] fell;
        lock (_lock)
        {
            if (_died.Count + _fell.Count == 0) return;
            (died, fell) = ([.. _died], [.. _fell]);
            _died.Clear();
            _fell.Clear();
        }
        Bury([.. died]);
        foreach (var (pid, death) in fell) playerDied(pid, death, true);
    }

    // For the stage, which has no part in what this class was made with
    Place? PlaceOf(long uid) => where(uid);
    Stats StatsOf(long pid) => statsOf(pid);
    Resources? PurseOf(long pid) => resourcesOf(pid);

    long[] PlayersOn(int scene) => playersOn(scene);
    void Send(long pid, int type, byte[] frame) => frameToPlayer(pid, type, frame);
    /// <summary>Everybody who sees somebody gets it, himself as well.</summary>
    void Show(int scene, long whose, int type, byte[] frame) => frameToViewers(scene, whose, type, frame);
    void Say(int scene, long whose, object?[] message) => messageToViewers(scene, whose, message);

    sealed partial class Stage
    {
        public readonly Fight F;
        public readonly Library Library;
        public readonly Random Dice = new();
        const long MostSteps = 3_000_000;
        const int Deepest = 40; // programs that call each other
        readonly Lua.Table _basics;
        readonly Dictionary<string, Lua.Table?> _worlds = new(StringComparer.Ordinal);
        readonly Dictionary<long, Figure> _figures = [];
        readonly Dictionary<long, List<Listener>> _listeners = [];
        readonly Dictionary<long, List<Scope>> _scopes = [];
        readonly Dictionary<(long, string, int), Lua.Table?> _changed = [];
        readonly Dictionary<long, Dictionary<int, PassiveAct>> _passives = [];
        readonly Dictionary<long, BuffAct> _buffs = []; // by the number of the buff
        readonly Dictionary<long, Dictionary<long, long>> _places = []; // which skill the programs have put in a place
        readonly HashSet<string> _told = [];
        int _running;
        string _program = ""; // whose function runs at the moment
        long _lastAct;
        public bool Closed { get; private set; }
        public bool ForPlayers { get; init; } = true;
        public bool ForEnemies { get; init; }
        /// <summary>Whether the log says what the programs do.</summary>
        public bool Trace { get; init; }
        public void Note(Func<string> text) { if (Trace) Program.Log(text()); }

        sealed record Listener(int Event, Act By, object Does, object? With, object? Also, string? Key, bool Every);
        /// <summary>A change as long as By lasts. How: 0 adds, 1 and 6 take a share more, 2 replaces, 3 a share of what is left. Path: the row and where in it.</summary>
        sealed record Scope(Act By, string? Key, int How, int Prop, object[] Path, object? Value);

        public Stage(Fight f, Library library)
        {
            (F, Library) = (f, library);
            _basics = Basics();
            f.Buffs.Changed = (owner, b, was) => { if (Watched(b.From)?.Now is { } tried) tried.Buffs.Add(b.Tid); OnBuff(owner, b, was); if (was is null) Forms(owner, b, true); };
            f.Buffs.Ended = (owner, b, why) => { if (why is Buffs.Taken or Buffs.ForGood && Watched(owner)?.Now is { } tried) tried.Ends = true; OnBuffEnd(owner, b, why); Forms(owner, b, false); };
            f.Buffs.Adjust = Adjust;
            f.Buffs.Refused = (owner, tid, from, why) =>
            {
                // A word over his head, for whoever has tried it and for himself (send_buff_immune)
                foreach (long who in new[] { from, owner }.Distinct()) if (F.PlaceOf(who) is not null) F.Send(who, CloudriseReborn.World.ScriptFrame, Pickle.Pack(Immune, owner, why));
                Emit(owner, 30, why, (long)tid, from);
            };
            f.Buffs.Shielded = (owner, was, now) => Changes(owner, 299, Math.Round(was), Math.Round(now));
        }
        const long Immune = 33;

        /// <summary>Nothing of the programs is left.</summary>
        public void Close()
        {
            foreach (var (owner, all) in _scopes) foreach (var s in all) HasNews(owner, s.Prop, s.Path);
            _scopes.Clear();
            Share();
            Closed = true;
            (F.Buffs.Changed, F.Buffs.Ended, F.Buffs.Adjust, F.Buffs.Refused, F.Buffs.Shielded) = (null, null, null, null, null);
            foreach (var act in _passives.Values.SelectMany(p => p.Values).Cast<Act>().Concat(_buffs.Values).Concat(_figures.Values.Select(g => g.Using).OfType<Act>()).ToArray()) act.Over = true;
            foreach (long owner in F.Buffs.Scoped.Keys.ToArray()) { F.Buffs.Scoped.Remove(owner); if (!F._enemies.ContainsKey(owner)) F.Pace(owner); }
        }

        // ---- What comes later ----

        /// <summary>Milliseconds. The usual clock of the system only moves every 15 of them.</summary>
        public static long Clock => (long)System.Diagnostics.Stopwatch.GetElapsedTime(0).TotalMilliseconds;
        readonly PriorityQueue<Action, (long At, long Number)> _plan = new();
        long _planned, _wake = long.MaxValue;
        int _inside;
        bool _draining;

        /// <summary>Something goes on later, in the order it was planned.</summary>
        public void Later(double ms, Action what) => _plan.Enqueue(what, (Clock + (long)Math.Clamp(Math.Ceiling(ms), 1, 86_400_000), ++_planned));
        /// <summary>As soon as the programs that run now are through. An effect starts like this: on the original server it never came in the middle of a program.</summary>
        public void Soon(Action what) => _plan.Enqueue(what, (0, ++_planned));

        void Drain()
        {
            if (_draining) return;
            _draining = true;
            try { for (int i = 0; i < 20_000 && !Closed && _plan.TryPeek(out var what, out var when) && when.At <= Clock; i++) { _plan.Dequeue(); Safely("later", what); } }
            finally { _draining = false; }
            if (Closed) { _plan.Clear(); return; }
            if (!_plan.TryPeek(out _, out var next) || next.At >= _wake) return;
            long mine = _wake = next.At;
            _ = Fight.Later((int)Math.Clamp(mine - Clock, 1, 86_400_000), () => { lock (F._lock) { if (_wake == mine) _wake = long.MaxValue; Drain(); } F.Settle(); });
        }

        /// <summary>Every way into the programs leads through here. Whatever goes wrong in them, the fight goes on.</summary>
        T? Safely<T>(string what, Func<T> does)
        {
            _inside++;
            try { return does(); }
            catch (Exception e) when (e is not OutOfMemoryException) { Tell($"{what}: {e.GetType().Name}, {e.Message} {string.Join(" < ", (e.StackTrace ?? "").Split('\n').Take(3).Select(l => l.Trim()))}"); return default; }
            finally { if (--_inside == 0) { Drain(); if (!_draining && !Closed) Share(); } }
        }
        void Safely(string what, Action does) => Safely(what, () => { does(); return true; });

        /// <summary>A line for the log, each only once: programs repeat their mistakes.</summary>
        public void Tell(string text) { if (_told.Count < 500 && _told.Add(text)) Program.Log("Programs: " + text); }

        // ---- Programs ----

        /// <summary>The names a file has set, such as its functions. Null if there is no such file. It runs once, all players share it.</summary>
        public Lua.Table? World(string name)
        {
            if (_worlds.TryGetValue(name, out var world)) return world;
            if (Library.Program(name) is not { } code) return _worlds[name] = null;
            _worlds[name] = world = new Lua.Table { Meta = new Lua.Table().With("__index", _basics) };
            try { Call(Lua.Function.Whole(Lua.Load(code), world), name, []); }
            catch (InvalidDataException e) { Tell($"{name}: {e.Message}"); }
            return world;
        }

        /// <summary>Calls a function of a program. An error ends only this call.</summary>
        public object?[] Call(object does, string name, object?[] a)
        {
            if (_running == 0) { Lua.Left = MostSteps; Lua.Missing = what => Tell($"{name} calls {what}, which is not there"); }
            if (_running >= Deepest) { Tell($"{name}: programs call each other without end"); return Lua.None; }
            _running++;
            string before = _program;
            _program = name;
            try { return Lua.Call(does, a); }
            catch (Lua.Pause) { return Lua.None; }
            catch (Lua.Error e) { Tell($"{name}: {e}"); return Lua.None; }
            catch (Exception e) when (e is InvalidCastException or NullReferenceException or ArgumentException or InvalidOperationException or OverflowException or KeyNotFoundException) { Tell($"{name}: {e.GetType().Name}, {e.Message} {e.StackTrace?.Split('\n').FirstOrDefault()?.Trim()}"); return Lua.None; }
            finally { _running--; _program = before; }
        }

        // ---- Rows and what changes them ----

        static readonly Dictionary<int, string> RowKinds = new() { [1387] = "skill", [1388] = "passive", [1389] = "buff", [1390] = "dummy", [1391] = "effect", [1392] = "charge", [1393] = "projectile" };
        /// <summary>The properties of a character that this server calculates with.</summary>
        static readonly Dictionary<int, string> Known = new(Might.Names.Select(n => new KeyValuePair<int, string>(n.Id, n.Name)))
        {
            [303] = Buffs.Guard, [767] = QiCost, [1377] = CastTime, [1639] = MoreQi, [489] = Buffs.ThreatShare, [1532] = Buffs.HealersAttack, [1581] = Buffs.TanksAttack, [1595] = Buffs.TanksThreat,
            [1881] = Buffs.MoreArmour, [2024] = SlowerPoints, [1846] = MoreRoom, [1878] = MoreQi, [2067] = MoreQiShare, [1590] = "prop_num_combat_pet_rat_pd", [1591] = "prop_num_combat_pet_rat_md", [1592] = "prop_num_combat_pet_rat_heal_value",
            [1372] = Hastes[0], [1373] = Hastes[1], [1374] = Hastes[2], [1375] = Hastes[3], [1376] = Hastes[4], [1638] = "prop_num_add_speed", [1876] = "prop_num_eadd_speed", [1877] = "prop_num_eadd_speed_slow",
            [2065] = "prop_num_erat_speed", [2066] = "prop_num_erat_speed_slow", [2117] = "prop_num_sys_speed", [2131] = "prop_num_sys_speed_slow",
            [20] = Buffs.Stealth, [279] = Buffs.Unstoppable, [CannotBeStopped] = "prop_combat_state_uninterruptable", [286] = Buffs.Locked, [1119] = Buffs.Invincible, [1122] = Buffs.Mitigation, [1416] = Buffs.Golden, [1448] = Buffs.Steady,
            [1405] = Buffs.ImmuneTo(1), [1406] = Buffs.ImmuneTo(2), [1407] = Buffs.ImmuneTo(3), [1408] = Buffs.ImmuneTo(4), [1409] = Buffs.ImmuneTo(5), [1410] = Buffs.ImmuneTo(6), [1411] = Buffs.ImmuneTo(18),
        };
        static readonly Dictionary<string, int> NumberOf = Known.GroupBy(k => k.Value).ToDictionary(g => g.Key, g => g.Min(k => k.Key));

        /// <summary>
        /// What holds for as long as a skill runs, from its first moment to its end (DoDurationEffect in combat/default/skill_default): nothing stops him, nothing hurts him, a golden
        /// shell, less damage. The numbers are those of the buffs, see <see cref="Buffs.EffectOf"/>.
        /// </summary>
        public void Lasts(SkillAct skill)
        {
            for (int i = 1; i <= 4; i++)
            {
                if (Lua.Number(skill.Row["duration_effects_type" + i]) is not (> 0L and long kind)) continue;
                var with = skill.Row["duration_effects_params" + i] as Lua.Table;
                if (kind == 11 && with?[1L] is string named && NumberOf.TryGetValue(named, out int own)) Change(skill, skill.Owner.Uid, "lasts" + i, 0, own, [], with[2L] ?? 1L);
                else if (Buffs.EffectOf((int)kind) is var (name, usual))
                    Change(skill, skill.Owner.Uid, "lasts" + i, 0, NumberOf[name], [], name != Buffs.Guard && Lua.Number(with?[1L]) is { } level && Lua.Real(level) > 0 ? level : usual);
            }
        }

        const string QiCost = "prop_num_combat_cost_mp_ratio";
        internal const string CastTime = "prop_combat_cast_ratio";

        /// <summary>The levels of the skills of a player may have changed.</summary>
        public void Anew(long owner) { foreach (var key in _changed.Keys.Where(k => k.Item1 == owner).ToArray()) _changed.Remove(key); }

        /// <summary>What an effect has more because of the level of its skill (ref_type 1) or passive (3): the numbers under this level are added to its row.</summary>
        Lua.Table? Grown(long owner, int effect, Lua.Table row)
        {
            if (F._people.GetValueOrDefault(owner) is not { } person || Library.Row("level", effect) is not { } levels || Lua.Number(levels["ref_value"]) is not long of) return row;
            int level = person.Levels.GetValueOrDefault(((int)of, levels["ref_type"] is 3L), 1);
            if (levels[(long)level] is not Lua.Table more) return row;
            row = row.Copy(true);
            foreach (var (name, value) in more.Pairs()) if (Lua.Number(value) is { } number && Lua.Number(row[name] ?? 0L) is { } was) row[name] = Sum(was, [new(null!, null, 0, 0, [], number)]);
            return row;
        }

        /// <summary>A row as it is for this owner now. Nobody may change it.</summary>
        public Lua.Table? Row(long owner, string kind, int id)
        {
            var all = _scopes.GetValueOrDefault(owner);
            if (all is null && (kind != "effect" || !F._people.ContainsKey(owner))) return Library.Row(kind, id);
            if (_changed.TryGetValue((owner, kind, id), out var known)) return known;
            var row = Library.Row(kind, id);
            if (row is not null && kind == "effect") row = Grown(owner, id, row);
            if (row is not null && all?.Where(s => RowKinds.GetValueOrDefault(s.Prop) == kind && s.Path[0] is long at && at == id).ToArray() is { Length: > 0 } mine)
            {
                row = row.Copy(true);
                foreach (var same in mine.GroupBy(s => string.Join('|', s.Path.Skip(1))))
                {
                    var path = same.First().Path;
                    var into = row;
                    foreach (var step in path[1..^1]) { if (into[step] is not Lua.Table next) into[step] = next = new(); into = next; }
                    into[path[^1]] = Sum(into[path[^1]], same);
                }
            }
            return _changed[(owner, kind, id)] = row;
        }

        const int SharedCooldowns = 1394;
        /// <summary>How long skills rest together for this player. Some passives and buffs set another time.</summary>
        public double SharedRest(long owner, int id, double usual) => Lua.Number(Sum(usual, (_scopes.GetValueOrDefault(owner) ?? []).Where(s => s.Prop == SharedCooldowns && s.Path is [long which] && which == id))) is { } rest ? Lua.Real(rest) : usual;

        static object? Sum(object? was, IEnumerable<Scope> changes)
        {
            if (changes.LastOrDefault(c => c.How == 2) is { } last) return last.Value;
            if (Lua.Number(was ?? 0L) is not { } number) return was;
            object sum = number;
            double share = 1, extra = 1;
            foreach (var c in changes)
                switch (c.How)
                {
                    case 0: sum = sum is long a && c.Value is long b ? (object)(a + b) : Lua.Real(sum) + Lua.Real(c.Value); break;
                    case 1: share += Lua.Real(c.Value); break;
                    case 6: extra *= 1 + Lua.Real(c.Value); break;
                }
            return share == 1 && extra == 1 ? sum : Lua.Real(sum) * share * extra;
        }

        public void Change(Act by, long owner, string? key, int how, int prop, object[] path, object? value)
        {
            if (RowKinds.ContainsKey(prop) && path.Length < 2) return;
            var was = Before(owner, prop);
            if (!_scopes.TryGetValue(owner, out var all)) _scopes[owner] = all = [];
            all.RemoveAll(s => s.By == by && s.Key == key && s.Prop == prop && s.How == how && s.Path.SequenceEqual(path));
            all.Add(new(by, key, how, prop, path, value));
            HasNews(owner, prop, path);
            Renew(owner, prop, path);
            was?.Invoke();
        }

        /// <summary>If a program waits for this property of him, what tells it afterwards.</summary>
        Action? Before(long owner, int prop)
        {
            if (RowKinds.ContainsKey(prop) || _listeners.GetValueOrDefault(owner)?.Any(l => l.Event == 90 + prop) != true || Of(owner) is not { } who) return null;
            var was = who.Property(prop);
            return () => Changes(owner, prop, was, who.Property(prop));
        }

        public void Unchange(Act by, Func<string?, bool> which)
        {
            foreach (var (owner, all) in _scopes.ToArray())
            {
                var gone = all.Where(s => s.By == by && which(s.Key)).ToArray();
                if (gone.Length == 0) continue;
                Action?[] was = [.. gone.Select(s => s.Prop).Distinct().Select(p => Before(owner, p))];
                all.RemoveAll(gone.Contains);
                foreach (var s in gone) { HasNews(owner, s.Prop, s.Path); Renew(owner, s.Prop, s.Path); }
                if (all.Count == 0) _scopes.Remove(owner);
                foreach (var tell in was) tell?.Invoke();
            }
        }

        void Renew(long owner, int prop, object[] path)
        {
            if (RowKinds.TryGetValue(prop, out var kind))
            {
                if (path[0] is long id) _changed.Remove((owner, kind, (int)id));
                if (kind != "buff") return;
            }
            else if (!Known.ContainsKey(prop)) return;
            var mine = _scopes.GetValueOrDefault(owner, []);
            (string, double)[] now = [.. mine.Where(s => Known.ContainsKey(s.Prop) && Lua.Number(s.Value) is not null).Select(s => (Known[s.Prop], Lua.Real(s.Value))), .. Written(mine)];
            if (now.Length == 0) F.Buffs.Scoped.Remove(owner); else F.Buffs.Scoped[owner] = now;
            if (!F._enemies.ContainsKey(owner)) F.Pace(owner);
        }

        /// <summary>
        /// Some buffs write what they add to a property into their own row (duration_effects_type 11 with the name and the value), because it depends on the class. What the
        /// table says anyway counts already.
        /// </summary>
        static IEnumerable<(string Prop, double Value)> Written(List<Scope> mine)
        {
            const string Kind = "duration_effects_type", With = "duration_effects_params";
            foreach (var s in mine)
                if (RowKinds.GetValueOrDefault(s.Prop) == "buff" && s.Path is [long buff, string field] && field.StartsWith(Kind, StringComparison.Ordinal) && s.Value is 11L)
                {
                    object? Value(long n) => mine.LastOrDefault(o => o.By == s.By && RowKinds.GetValueOrDefault(o.Prop) == "buff" && o.Path is [long of, string name, long at] && of == buff && at == n && name == With + field[Kind.Length..])?.Value;
                    if (Value(1) is string prop && Lua.Number(Value(2)) is { } value && Buffs.KindOf((int)buff)?.Changes.Any(c => c.Prop == prop) != true) yield return (prop, Lua.Real(value));
                }
        }

        // ---- Who listens to what ----

        /// <summary>Something happens to somebody. From 90 on it is a property that has changed, with what it was and what it is.</summary>
        public void Emit(long uid, int what, params object?[] a)
        {
            if (Closed || !_listeners.TryGetValue(uid, out var all)) return;
            // Some effects do not wake the buffs and passives that wait for a hit (combat/combat_interface, RegEvent), or one passive would wake the other for ever.
            var from = what is >= 10 and <= 15 or 18 or 19 ? (a.ElementAtOrDefault(0) as Lua.Table)?["effect"] : what == 20 ? a.ElementAtOrDefault(1) : null;
            bool quiet = from is Item { Act.Row: var row } && Lua.True(row["dont_trigger_passive"]) && row["dont_trigger_passive"] is not 0L;
            foreach (var l in all.ToArray())
                if (l.Event == what && !l.By.Over && all.Contains(l) && !(quiet && !l.Every && (l.By is BuffAct || l.By is PassiveAct && !Lua.True(l.By.Row["no_event_filter"])))) Safely($"event {what}", () => l.By.Call(l.Does, [l.By, l.With, l.Also, Of(uid), .. a]));
        }

        public void Changes(long uid, int property, object? was, object? now)
        {
            if (Lua.Same(was, now)) return;
            // Their functions get the number of the property and what it is now. What it was comes last, for our own.
            Emit(uid, 90 + property, (long)property, now, was);
            // The beast of a player fights when he does. Then nobody can choose it, and the spirit of a Fox Mage stands ready.
            if (property == 253) foreach (var beast in _figures.GetValueOrDefault(uid)?.Things.Where(d => d is { Beast: not null, Stands: false }).ToArray() ?? []) Emit(beast.Body.Uid, 90 + property, (long)property, now, was);
        }

        /// <summary>A program can give two values along, its function gets them first.</summary>
        public void Listen(Act by, long to, int what, object does, object? with, string? key, object? also = null, bool every = false)
        {
            if (!_listeners.TryGetValue(to, out var all)) _listeners[to] = all = [];
            if (key is not null) all.RemoveAll(l => l.By == by && l.Event == what && l.Key == key);
            all.Add(new(what, by, does, with, also, key, every));
        }

        public void Unlisten(Act by, long to, int what, string? key) { if (_listeners.TryGetValue(to, out var all)) all.RemoveAll(l => l.By == by && l.Event == what && (key is null || l.Key == key)); }

        /// <summary>An act is over: what it has changed is as before, and it no longer listens.</summary>
        public void Forget(Act by)
        {
            foreach (var (to, all) in _listeners.ToArray()) if (all.RemoveAll(l => l.By == by) > 0 && all.Count == 0) _listeners.Remove(to);
            Unchange(by, _ => true);
        }

        // ---- Figures ----

        /// <summary>A player, an enemy or something a program has put there. Null if there is nobody.</summary>
        public Figure? Of(long uid)
        {
            if (uid == 0) return null;
            if (_figures.TryGetValue(uid, out var known) || _gleaming.TryGetValue(uid, out known)) return known;
            return F._enemies.ContainsKey(uid) || F.PlaceOf(uid) is not null || _passives.ContainsKey(uid) ? _figures[uid] = new(this, uid) : null;
        }

        Figure Player(long pid) => _figures.TryGetValue(pid, out var known) ? known : _figures[pid] = new(this, pid);

        readonly Dictionary<long, long> _masters = []; // helpers who have gone, and whose they were
        /// <summary>Whose doing an effect is: a buff counts for whoever gave it. If that was a helper who has gone since, his boss answers for it.</summary>
        Figure DoerOf(Act p) => p.Kind != 2 ? p.Owner : Of(p.Belonger) ?? (_masters.TryGetValue(p.Belonger, out long boss) ? Of(boss) : null) ?? p.Owner;

        /// <summary>
        /// Whom the programs call the owner. An effect that a buff starts belongs to whoever carries the buff, however much it is the doing of somebody else, and one that a thing starts to the
        /// thing: 24 programs of such effects ask their owner for its master. A program can name somebody else, see LaunchEffect.
        /// </summary>
        static Figure FrontOf(Act p) => (p as EffectAct)?.Front ?? (p as DummyAct)?.Body ?? p.Owner;

        /// <summary>Somebody is gone for good.</summary>
        public void Leave(long uid)
        {
            if (F._enemies.GetValueOrDefault(uid) is { CalledBy: not 0 and var master }) _masters[uid] = master;
            foreach (var p in _passives.GetValueOrDefault(uid)?.Values.ToArray() ?? []) p.End();
            _passives.Remove(uid);
            if (_figures.Remove(uid, out var figure)) { figure.Visit++; figure.Using?.End(); foreach (var thing in figure.Things.ToArray()) thing.End(); }
            _listeners.Remove(uid);
            _scopes.Remove(uid);
            _news.Remove(uid);
            _heard.Remove(uid);
            _places.Remove(uid);
            _lent.Remove(uid);
            _shapes.Remove(uid);
            F._people.Remove(uid);
            F._clothes.Remove(uid);
            F._told.Remove(uid);
            F.Buffs.Scoped.Remove(uid);
            foreach (var key in _changed.Keys.Where(k => k.Item1 == uid).ToArray()) _changed.Remove(key);
        }

        // ---- Passives ----

        /// <summary>These passives count from now on. Those that stay go on undisturbed.</summary>
        public void Learn(long pid, int[] passives) => Safely("passives", () =>
        {
            if (!ForPlayers) return;
            var who = Player(pid);
            if (!_passives.TryGetValue(pid, out var had)) _passives[pid] = had = [];
            // What another passive has taught him stays as long as that one does.
            while (had.Where(p => !passives.Contains(p.Key) && p.Value.Teacher is not { Over: false }).Select(p => p.Key).ToArray() is { Length: > 0 } gone) foreach (int id in gone) Drop(who, id);
            foreach (int id in passives) Take(who, id);
            if (who.Person is { } now) foreach (int buff in Groundwork.LeftBehind(now.Vocation, now.Mastery == 1)) F.Buffs.Lose(pid, buff, 0, why: Buffs.ForGood);
        });

        public PassiveAct? Take(Figure who, int id)
        {
            if (!_passives.TryGetValue(who.Uid, out var all)) _passives[who.Uid] = all = [];
            if (all.TryGetValue(id, out var known)) return known;
            var act = all[id] = new PassiveAct(this, who, id);
            Safely(act.Program, act.Begin);
            return act;
        }

        public void Drop(Figure who, int id) { if (_passives.GetValueOrDefault(who.Uid)?.Remove(id, out var act) == true) act.End(); }
        /// <summary>A program gives a passive or takes it away. The client has to know, because it runs its half of it.</summary>
        public void Teach(Figure who, int id)
        {
            if (!who.IsPlayer || PassiveOf(who.Uid, id) is not null) return;
            var teacher = _speaks as PassiveAct;
            if (Take(who, id) is { } learned) learned.Teacher = teacher;
            Post(who, [Talents.Add, who.Uid, id, 1]);
        }
        public void Unteach(Figure who, int id) { if (PassiveOf(who.Uid, id) is not null) { Drop(who, id); Post(who, [Talents.Remove, who.Uid, id]); } }
        public PassiveAct? PassiveOf(long uid, int id) => _passives.GetValueOrDefault(uid)?.GetValueOrDefault(id);

        /// <summary>After a fall or on a new map: the buffs of the passives are gone, so they begin anew.</summary>
        public void Restart(long pid)
        {
            if (_figures.TryGetValue(pid, out var who))
            {
                who.Visit++;
                who.Using?.End();
            }
            if (!_passives.TryGetValue(pid, out var had)) return;
            int[] ids = F._perks.TryGetValue(pid, out var perks) ? perks.Passives : [.. had.Keys];
            _places.Remove(pid);
            // On a new map a beast comes along. Some passives send it away when they end, but they only begin anew here.
            var calls = F.Buffs.AllOf(pid).Where(b => CallsBeast.Contains(b.Tid)).ToArray();
            foreach (int id in ids) Drop(Player(pid), id);
            Learn(pid, ids);
            foreach (var b in calls) if (F.Buffs.Find(pid, b.Tid) is null) F.Bless(pid, pid, [new(b.Tid, b.Stack, 0)]);
        }

        /// <summary>The passives that watch a skill (kind 1) or a buff (kind 2) have a word before and after each step.</summary>
        public void Ask(Figure who, int kind, int tid, string function, params object?[] a)
        {
            if (!_passives.TryGetValue(who.Uid, out var all)) return;
            foreach (var p in all.Values.ToArray()) if (!p.Over && p.Watches(kind, tid)) p.Says(function, [p, .. a]);
        }

        // ---- Buffs ----

        Combat.Buff Adjust(long from, int tid, Combat.Buff kind)
        {
            if (!_scopes.ContainsKey(from) || Row(from, "buff", tid) is not { } row) return kind;
            return kind with { Time = Lua.Number(row["duration"]) is { } time ? (int)Lua.Real(time) : kind.Time, Stacks = Lua.Number(row["max_stack"]) is { } most ? (int)Lua.Real(most) : kind.Stacks };
        }

        /// <summary>Riding, flying, the boost, the glide and gestures are built in Fight.Mounts.cs, Fight.Sprint.cs and Game.Windows.cs. The programs of these buffs would do the same once more and get in the way.</summary>
        static readonly HashSet<int> OwnRules = [Mounts.Riding, Mounts.Flying, Mounts.Boost, Mounts.Navigation, Mounts.Following, Combat.GlideBuff, Combat.LandingBuff, Gestures.Buff];

        void OnBuff(long owner, Buffs.Active b, Buffs.Active? was) => Safely($"buff {b.Tid}", () =>
        {
            if (Closed || Of(owner) is not { } who) return;
            if (was is null)
            {
                if (!(F._enemies.ContainsKey(b.From) || _speaks?.Hostile == true ? ForEnemies : ForPlayers) || OwnRules.Contains(b.Tid) || b.Tid == Combat.SprintBuff && F._sprinting.ContainsKey(owner) || Library.Row("buff", b.Tid) is null) return;
                Note(() => $"  buff {b.Tid} x{b.Stack} on {who}, {b.Time} ms");
                var act = _buffs[b.Uid] = new BuffAct(this, who, b);
                Ends(owner, b);
                act.Begin();
                return;
            }
            if (!_buffs.TryGetValue(b.Uid, out var running)) return;
            Note(() => $"  buff {b.Tid} x{was.Stack} is now x{b.Stack} on {who}, {b.Time} ms");
            running.Buff = b;
            if (was.Stack != b.Stack) running.Stacked(was.Stack, b.Stack);
            if (was.Ends != b.Ends) Ends(owner, b);
            if (!running.Over && (was.Ends != b.Ends || was.Time != b.Time)) running.Timed(was, b);
        });

        // What a program does at the end of a buff has to come in time, so it does not wait for the clock of the fight.
        void Ends(long owner, Buffs.Active b) { if (b.Ends > 0) Later(Math.Max(1, b.Ends - DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()), () => F.Buffs.Expire(owner, b.Uid)); }

        void OnBuffEnd(long owner, Buffs.Active b, int why)
        {
            if (!F._enemies.ContainsKey(owner)) F.Conceal(owner);
            if (!_buffs.Remove(b.Uid, out var act)) return;
            Note(() => $"  buff {b.Tid} on {owner} ends{(why == Buffs.OverInTime ? "" : " early")}");
            Safely($"buff {b.Tid}", () => act.Finish(why));
        }
        public BuffAct? BuffOf(long uid) => _buffs.GetValueOrDefault(uid);

        /// <summary>Whether a buff that does something again and again does it here, see <see cref="BuffAct"/>.</summary>
        public bool Beats(long owner, long from, int tid) => !Closed && _buffs.Values.Any(b => b.Owner.Uid == owner && b.Tid == tid && b.Belonger == from);

        /// <summary>An enemy hits a player. The buffs and passives of the player may change the damage. Returns what they were told, for afterwards.</summary>
        public Lua.Table? Struck(long pid, long from, ref double damage, bool critical, int effect)
        {
            if (Closed || !_listeners.ContainsKey(pid) || Of(pid) is not { } target || Of(from) is not { } by) return null;
            var act = new EffectAct(this, by, effect, Library.Row("effect", effect)?.Copy(true) ?? new Lua.Table { ["ID"] = (long)effect, ["IFF"] = 1L, ["custom_params"] = new Lua.Table() }, target, null, null, null);
            var r = new Lua.Table { ["target"] = target, ["effect"] = act.It, ["attacker"] = by, ["uid"] = pid, ["hp"] = -damage, ["mp"] = 0L, ["kp"] = 0L, ["kp2"] = 0L, ["is_cri"] = critical, ["is_con"] = false, ["shield"] = 0L, ["shield_absorb"] = new Lua.Table() };
            foreach (int what in (int[])[11, 13, 15]) Emit(pid, what, r);
            damage = Math.Max(0, -(Lua.Number(r["hp"]) is { } hp ? Lua.Real(hp) : 0));
            return r;
        }

        /// <summary>Somebody would fall (event 16). Returns how much health something leaves him, 0 if nothing does.</summary>
        /// <param name="kind">What does it: 1 an enemy, 2 another player, 3 he himself.</param>
        /// <param name="damage">Null if no blow does it but a program. Then nothing saves him.</param>
        public double Saves(long pid, long kind, long from, double? damage)
        {
            var left = new Lua.Table { ["hp"] = 0L };
            Emit(pid, 16, kind, from, left, damage, true); // the last one: it is meant, without it a program only says what it would leave
            return Lua.Number(left["hp"]) is { } hp && Lua.Real(hp) is > 0 and var some ? some : Lua.True(left["force_prevent"]) ? 1 : 0;
        }

        /// <summary>Somebody has fallen, and both of them hear of it: who has done it, and who it was. That is how a cage lets go of a player as soon as somebody has broken it.</summary>
        public void Fell(long who, long by)
        {
            var (from, to) = (Of(by), Of(who));
            Emit(who, 17, from, null, to);
            if (by != who) Emit(by, 17, from, null, to);
        }

        // ---- Skills ----

        /// <summary>A player uses a skill. False if the programs know nothing of it, then it goes the usual way.</summary>
        public bool Cast(long pid, Place at, World.Cast cast, long seen)
        {
            // Fight.Sprint and Fight.Mounts handle these transitions once, even with programs enabled.
            if (cast.Skill is Combat.SprintSkill or 1000061 or Mounts.BoostSkill or Mounts.BrakeSkill or Mounts.LandSkill or Mounts.TouchSkill) return false;
            if (Closed) return false;
            if (!ForPlayers && !Lends(pid, cast.Skill))
            {
                // He goes on with a skill of his own, which ends what a fight has lent him.
                if (_figures.GetValueOrDefault(pid)?.Using is { } lent) Safely(lent.Program, () => lent.Finish(2));
                return false;
            }
            if (Library.Row("skill", cast.Skill) is null) return false;
            var who = Player(pid);
            var aim = cast.Aim();
            // Without the switch the client tells its own place, then the target decides where the skill is meant for.
            var pos = aim is { } a && cast.Body[12] == 1 && Math.Abs(a.X - at.X) + Math.Abs(a.Y - at.Y) < 10000 && Math.Abs(a.Z - at.Z) < 5000 ? new Spot(a.X, a.Y, a.Z, at.Face) : null;
            // What the one before still does in this moment can make this one faster, so all of it comes first: a call of its own, because effects start when it is through.
            Safely($"before skill {cast.Skill}", () => who.Using?.CatchUp(cast.Time));
            Safely($"skill {cast.Skill}", () => Start(who, cast.Skill, cast.Target, pos, aim?.With is { } with ? From(with) : new(), cast.Time, seen, cast.Seed));
            return true;
        }

        /// <param name="started">When the client that uses it has begun, by its own clock.</param>
        /// <param name="seen">When it began for everybody else.</param>
        public SkillAct? Start(Figure who, int skill, long target, Spot? aim, Lua.Table? with = null, long started = 0, long seen = 0, ushort seed = 0)
        {
            who.Using?.CatchUp(started);
            if (Row(who.Real.Uid, "skill", skill) is not { } row) { Tell($"skill {skill} has no row"); return null; }
            long told = started;
            if (started == 0) started = Now & ~15L;
            with ??= new();
            with["__dir"] ??= 0L; // where the player walks meanwhile, which his client tells
            var act = new SkillAct(this, who, skill, row.Copy(true), target, aim, with) { Started = started, Seen = seen != 0 ? seen : started, Told = who.IsPlayer ? told : 0, Same = new(seed) };
            if (skill == Fishing.Cast && who.IsPlayer) (act.Row["launch_time"], act.Row["ending_time"]) = (act.Number("launch_time") + AnswerTakes, Math.Max(1, act.Number("ending_time") - AnswerTakes));
            act.Begin();
            return act;
        }

        /// <summary>
        /// Message 151: the clients start an effect that only the server knows of, so they see it fly and hit (server/combat_system, new_effect). Those that a skill has in
        /// its table they start themselves. What it comes from: the kind, whose it is, its number, and the start of the skill or the number of the buff.
        /// </summary>
        void Announce(EffectAct act, Figure by, Figure? target, Spot? at, Lua.Table? custom, Lua.Table? values)
        {
            static long Seen(Figure f) => f.Dummy is { Shown: false } ? f.Real.Uid : f.Uid;
            var from = act.Source;
            object? number = from switch { SkillAct s => s.Started, BuffAct b => b.Buff.Uid, DummyAct d => d.Body.Uid, _ => null };
            F.Say(by.Scene, by.Real.Uid, [151L, (long)act.Tid, values is null ? null : Wired(values, 0), Seen(act.Front), target is null ? null : Seen(target),
                at is null ? null : Wired(at), custom is null ? null : Wired(custom, 0), from is null ? 0L : SourceKind(from), from?.Owner is { } own ? Seen(own) : by.Real.Uid, (long?)from?.Tid, number, by.Real.Uid]);
        }

        public void Interrupt(long pid)
        {
            if (_figures.GetValueOrDefault(pid)?.Using is { } act) Safely(act.Program, () => act.Finish(3));
        }

        public void Release(long pid) { if (_figures.GetValueOrDefault(pid)?.Using is { } act) Safely(act.Program, act.Release); }

        // A program that starts effects without end must not stop everybody else.
        const int MostEffects = 3000;
        long _second;
        int _effects;

        /// <summary>An effect starts. Values given along replace those of its row.</summary>
        public EffectAct? Launch(Figure by, int id, Figure? target, Spot? at, Lua.Table? custom, Lua.Table? values, Act? source, Figure? spared = null, bool seen = false, Figure? front = null)
        {
            if (Row(by.Real.Uid, "effect", id) is not { } row) { Tell($"effect {id} has no row"); return null; }
            if (_second != Clock / 1000) (_second, _effects) = (Clock / 1000, 0);
            if (_running >= Deepest || ++_effects > MostEffects) { Tell($"effect {id}: too many effects at once"); return null; }
            row = row.Copy(true);
            foreach (var (key, value) in values?.Pairs() ?? []) row[key] = value;
            var act = new EffectAct(this, by, id, row, target, at, custom, source, front) { Spared = spared };
            if (seen) Announce(act, by, target, at, custom, values);
            Soon(act.Begin);
            return act;
        }

        /// <summary>One of several skills stands in a place from now on, for example another one as long as a buff lasts.</summary>
        public void Place(long pid, long set, long pick)
        {
            if (!_places.TryGetValue(pid, out var mine)) _places[pid] = mine = [];
            if (F._people.GetValueOrDefault(pid) is not { } person) return;
            long now = mine.TryGetValue(set, out long own) ? own : person.Places[set] is long usual ? usual : 0;
            mine[set] = pick;
            if (now == pick) return;
            var all = new LuaTable();
            foreach (var (key, value) in person.Places.Hash) if (key is not long k || !mine.ContainsKey(k)) all.Set(key, value);
            foreach (var (key, value) in mine) all.Set(key, value);
            Note(() => $"  place {set}: skill {pick} of it");
            F.Send(pid, CloudriseReborn.World.SyncUpdate, CloudriseReborn.World.Variants(pid, all));
            F.PlacesChanged?.Invoke(pid);
        }

        public static Lua.Table From(LuaTable t)
        {
            var r = new Lua.Table();
            static object? One(object? v) => v switch { LuaTable inner => From(inner), Float4 at => new Spot(at.X, at.Y, at.Z, at.W), _ => v };
            foreach (var v in t.Array) r.Add(One(v));
            foreach (var (key, v) in t.Hash) r[key] = One(v);
            return r;
        }
    }
}
