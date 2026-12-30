namespace CloudriseReborn;

/// <summary>
/// The programs of the client's skills, effects, buffs and passives run here as they did on the original server, if the owner wants it (skillPrograms in
/// server.json, or !scripts). They come from the player's own client, see <see cref="Library"/>. What they may use is in Fight.Figures.cs: they ask, start
/// effects and give buffs, but health, damage and messages stay the business of this server. How a skill, an effect and a buff take their course is in Fight.Acts.cs.
/// </summary>
sealed partial class Fight
{
    Stage? _stage;
    readonly List<(Enemy, long[])> _died = []; // in a program, reported by Settle
    readonly List<(long, long)> _fell = [];

    /// <summary>What the programs want to know of a player. Picks: what is chosen in the skill book. Places: see <see cref="Combat.Variants"/>. Special: properties only the stars set, see <see cref="Astral.Specials"/>.</summary>
    public sealed record Person(string Name, int Vocation, int Mastery, int Level, int Gender, IReadOnlyDictionary<long, int> Picks, LuaTable Places, IReadOnlyDictionary<(int Id, bool Passive), int> Levels, IReadOnlyDictionary<int, double>? Special = null);
    readonly Dictionary<long, Person> _people = [];
    public void Know(long pid, Person person)
    {
        lock (_lock)
        {
            var before = _people.GetValueOrDefault(pid)?.Special;
            _people[pid] = person;
            if (_stage is null) return;
            _stage.Anew(pid);
            foreach (int n in (before?.Keys ?? []).Union(person.Special?.Keys ?? [])) _stage.Changes(pid, n, before?.GetValueOrDefault(n) ?? 0, person.Special?.GetValueOrDefault(n) ?? 0);
        }
        Settle();
    }
    /// <summary>Whom a player has chosen, and who is in its group. Both are asked with the lock held.</summary>
    public Func<long, long> AimOf { get; set; } = _ => 0;
    public Func<long, long[]> TeamOf { get; set; } = pid => [pid];
    public Cooldowns Cooling { get; set; } = new();
    /// <summary>A program has put another skill in a place of the bars. The client has heard it, its bars have to be built anew.</summary>
    public Action<long>? PlacesChanged { get; set; }
    public bool HasPrograms { get { lock (_lock) return _stage is not null; } }

    /// <summary>Lets the programs run or stops them. Returns false if there are none.</summary>
    public bool UsePrograms(bool on, Library? library = null, bool trace = false)
    {
        if (on && (library ??= Library.Open()) is null) return false;
        lock (_lock)
        {
            _stage?.Close();
            _stage = on ? new Stage(this, library!) { Trace = trace } : null;
            foreach (var (pid, perks) in _perks) { perks.Rows = RowsOf(pid); _stage?.Learn(pid, perks.Passives); _stage?.UpdateRate(pid); }
        }
        Settle();
        return true;
    }

    Func<string, int, Lua.Table?>? RowsOf(long pid) => _stage is null ? null : (kind, id) => { lock (_lock) return _stage?.Row(pid, kind, id); };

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

    const int SpiritForm = 1080003;    // class 7 as a fox
    const int QuickSwords = 354;       // the skill choice of class 2 with which its points come back in three quarters of the time

    /// <summary>How long the pause between two points of a class is, 1 is normal (combat/recovery).</summary>
    double PointPause(long pid)
    {
        double pause = Math.Max(0.02, 1 + Buffs.Sum(pid, Buffs.PointPause));
        return _people.GetValueOrDefault(pid) is { Vocation: 2, Mastery: 1 } p && p.Picks.GetValueOrDefault(QuickSwords) == 1 ? pause * 0.75 : pause;
    }
    long[] PlayersOn(int scene) => playersOn(scene);
    void Send(long pid, int type, byte[] frame) => frameToPlayer(pid, type, frame);
    /// <summary>Everybody who sees somebody gets it, himself as well.</summary>
    void Show(int scene, long whose, int type, byte[] frame) => frameToViewers(scene, whose, type, frame);
    void Say(int scene, long whose, object?[] message) => messageToViewers(scene, whose, message);

    // The client uses 1366 * (1 + 1377). Converting the displayed haste to speed is an estimate.
    internal static double HasteFactor(double haste) => 1 / Math.Max(0.1, 1 + haste);
    internal const int CastChanged = 711;

    public void StatsChanged(long pid) { lock (_lock) _stage?.UpdateRate(pid); }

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
        /// <summary>Whether the log says what the programs do.</summary>
        public bool Trace { get; init; }
        public void Note(Func<string> text) { if (Trace) Program.Log(text()); }

        sealed record Listener(int Event, Act By, object Does, object? With, string? Key);
        /// <summary>A change as long as By lasts. How: 0 adds, 1 and 6 take a share more, 2 replaces, 3 a share of what is left. Path: the row and where in it.</summary>
        sealed record Scope(Act By, string? Key, int How, int Prop, object[] Path, object? Value);

        readonly Dictionary<long, (double Factor, double Ratio)> _castRates = [];
        readonly HashSet<long> _pendingRates = [];

        public double CastFactor(long pid)
        {
            double haste = (F.StatsOf(pid).Shown(835) ?? 0) + F.Buffs.Sum(pid, Buffs.Haste);
            if (F.Buffs.Find(pid, 1090044) is { } heart) haste += BuffOf(heart.Uid)?.HeartHaste ?? 0;
            return HasteFactor(haste);
        }

        static object?[] RateMessage(long pid, (double Factor, double Ratio) rate) =>
            [CastChanged, pid, rate.Factor, rate.Ratio, 0L];

        public object?[]? RateOf(long pid) => _castRates.TryGetValue(pid, out var rate) ? RateMessage(pid, rate) : null;

        // Snapshot each cast. Apply changes between casts so client and server keep the same deadline.
        public void UpdateRate(long pid)
        {
            if (Closed || F._enemies.ContainsKey(pid) || F.PlaceOf(pid) is not { } at) return;
            if (_figures.GetValueOrDefault(pid)?.Using is not null) { _pendingRates.Add(pid); return; }
            var rate = (CastFactor(pid), F.Buffs.Sum(pid, CastTime));
            if (rate == _castRates.GetValueOrDefault(pid, (1d, 0d))) return;
            if (rate == (1d, 0d)) _castRates.Remove(pid); else _castRates[pid] = rate;
            F.Say(at.Scene, pid, RateMessage(pid, rate));
        }

        public void FinishRate(long pid) { if (_pendingRates.Remove(pid)) UpdateRate(pid); }

        public Stage(Fight f, Library library)
        {
            (F, Library) = (f, library);
            _basics = Basics();
            f.Buffs.Changed = OnBuff;
            f.Buffs.Ended = OnBuffEnd;
            f.Buffs.Adjust = Adjust;
        }

        /// <summary>Nothing of the programs is left.</summary>
        public void Close()
        {
            foreach (var d in _figures.Values.Select(f => f.Dummy).OfType<DummyAct>().ToArray()) d.End();
            Closed = true;
            foreach (long pid in _castRates.Keys)
                if (F.PlaceOf(pid) is { } at) F.Say(at.Scene, pid, RateMessage(pid, (1, 0)));
            (F.Buffs.Changed, F.Buffs.Ended, F.Buffs.Adjust) = (null, null, null);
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
            finally { if (--_inside == 0) Drain(); }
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
            catch (Lua.Error e) { Tell($"{name}: {e}"); return Lua.None; }
            catch (Exception e) when (e is InvalidCastException or NullReferenceException or ArgumentException or InvalidOperationException or OverflowException or KeyNotFoundException) { Tell($"{name}: {e.GetType().Name}, {e.Message} {e.StackTrace?.Split('\n').FirstOrDefault()?.Trim()}"); return Lua.None; }
            finally { _running--; _program = before; }
        }

        // ---- Rows and what changes them ----

        static readonly Dictionary<int, string> RowKinds = new() { [1387] = "skill", [1388] = "passive", [1389] = "buff", [1390] = "dummy", [1391] = "effect", [1392] = "charge", [1393] = "projectile" };
        /// <summary>The properties of a character that this server calculates with.</summary>
        static readonly Dictionary<int, string> Known = new()
        {
            [20] = Buffs.Hidden, [279] = Buffs.Unstoppable, [1119] = Buffs.Invincible, [1416] = Buffs.Enduring, [303] = Buffs.Guard, [767] = QiCost, [1377] = CastTime, [1636] = Buffs.MoreHealing, [1709] = Buffs.CriticalRate, [1857] = Buffs.CriticalChance, [1860] = Buffs.CriticalBonus, [1876] = "prop_num_eadd_speed", [2024] = Buffs.PointPause, [2038] = "prop_num_erat_pd", [2065] = "prop_num_erat_speed", [2066] = "prop_num_erat_speed_slow",
        };

        const string QiCost = "prop_num_combat_cost_mp_ratio", CastTime = "prop_combat_cast_ratio";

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
            if (!_scopes.TryGetValue(owner, out var all)) _scopes[owner] = all = [];
            all.RemoveAll(s => s.By == by && s.Key == key && s.Prop == prop && s.How == how && s.Path.SequenceEqual(path));
            all.Add(new(by, key, how, prop, path, value));
            Renew(owner, prop, path);
        }

        public void Unchange(Act by, Func<string?, bool> which)
        {
            foreach (var (owner, all) in _scopes.ToArray())
            {
                var gone = all.Where(s => s.By == by && which(s.Key)).ToArray();
                if (gone.Length == 0) continue;
                all.RemoveAll(gone.Contains);
                foreach (var s in gone) Renew(owner, s.Prop, s.Path);
                if (all.Count == 0) _scopes.Remove(owner);
            }
        }

        void Renew(long owner, int prop, object[] path)
        {
            if (RowKinds.TryGetValue(prop, out var kind)) { if (path[0] is long id) _changed.Remove((owner, kind, (int)id)); return; }
            if (!Known.ContainsKey(prop)) return;
            (string, double)[] now = [.. _scopes.GetValueOrDefault(owner, []).Where(s => Known.ContainsKey(s.Prop) && Lua.Number(s.Value) is not null).Select(s => (Known[s.Prop], Lua.Real(s.Value)))];
            if (now.Length == 0) F.Buffs.Scoped.Remove(owner); else F.Buffs.Scoped[owner] = now;
            if (!F._enemies.ContainsKey(owner)) F.Pace(owner);
        }

        // ---- Who listens to what ----

        /// <summary>Something happens to somebody. From 90 on it is a property that has changed, with what it was and what it is.</summary>
        public void Emit(long uid, int what, params object?[] a)
        {
            if (Closed || !_listeners.TryGetValue(uid, out var all)) return;
            foreach (var l in all.ToArray())
                if (l.Event == what && !l.By.Over && all.Contains(l)) Safely($"event {what}", () => l.By.Call(l.Does, [l.By, l.With, (long)what, Of(uid), .. a]));
        }

        public void Changes(long uid, int property, object? was, object? now) { if (!Lua.Same(was, now)) Emit(uid, 90 + property, was, now); }

        public void Listen(Act by, long to, int what, object does, object? with, string? key)
        {
            if (!_listeners.TryGetValue(to, out var all)) _listeners[to] = all = [];
            if (key is not null) all.RemoveAll(l => l.By == by && l.Event == what && l.Key == key);
            all.Add(new(what, by, does, with, key));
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
            if (_figures.TryGetValue(uid, out var known)) return known;
            return F._enemies.ContainsKey(uid) || F.PlaceOf(uid) is not null || _passives.ContainsKey(uid) ? _figures[uid] = new(this, uid) : null;
        }

        Figure Player(long pid) => _figures.TryGetValue(pid, out var known) ? known : _figures[pid] = new(this, pid);

        /// <summary>Somebody is gone for good.</summary>
        public void Leave(long uid)
        {
            foreach (var p in _passives.GetValueOrDefault(uid)?.Values.ToArray() ?? []) p.End();
            _passives.Remove(uid);
            if (_figures.Remove(uid, out var figure)) { figure.Visit++; figure.Using?.End(); foreach (var thing in figure.Things.ToArray()) thing.End(); }
            _listeners.Remove(uid);
            _scopes.Remove(uid);
            _places.Remove(uid);
            _pendingRates.Remove(uid);
            _castRates.Remove(uid);
            F._people.Remove(uid);
            F.Buffs.Scoped.Remove(uid);
            foreach (var key in _changed.Keys.Where(k => k.Item1 == uid).ToArray()) _changed.Remove(key);
        }

        // ---- Passives ----

        /// <summary>These passives count from now on. Those that stay go on undisturbed.</summary>
        public void Learn(long pid, int[] passives) => Safely("passives", () =>
        {
            var who = Player(pid);
            if (!_passives.TryGetValue(pid, out var had)) _passives[pid] = had = [];
            foreach (var gone in had.Where(p => !passives.Contains(p.Key)).ToArray()) Drop(who, gone.Key);
            foreach (int id in passives) Take(who, id);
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
        public void Teach(Figure who, int id) { if (who.IsPlayer && PassiveOf(who.Uid, id) is null) { Take(who, id); Post(who, [Talents.Add, who.Uid, id, 1]); } }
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
            foreach (int id in ids) Drop(Player(pid), id);
            Learn(pid, ids);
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

        void OnBuff(long owner, Buffs.Active b, Buffs.Active? was) => Safely($"buff {b.Tid}", () =>
        {
            // Dedicated movement and gesture handlers already own these buffs and their lifetimes.
            if (b.Tid == Combat.SprintBuff && F._sprinting.ContainsKey(owner)) return;
            if (b.Tid is Combat.GlideBuff or Combat.LandingBuff or Mounts.Boost or Mounts.Riding or Mounts.Flying or Gestures.Buff) return;
            if (Closed || Of(owner) is not { } who) return;
            if (was is null)
            {
                // What enemies give themselves is none of the classes' business.
                if (!who.IsPlayer && F._enemies.ContainsKey(b.From) || Library.Row("buff", b.Tid) is null) return;
                Note(() => $"  buff {b.Tid} x{b.Stack} on {who}, {b.Time} ms");
                var act = _buffs[b.Uid] = new BuffAct(this, who, b);
                act.Begin();
                return;
            }
            if (!_buffs.TryGetValue(b.Uid, out var running)) return;
            Note(() => $"  buff {b.Tid} x{was.Stack} is now x{b.Stack} on {who}, {b.Time} ms");
            running.Buff = b;
            if (was.Stack != b.Stack) running.Stacked(was.Stack, b.Stack);
            if (!running.Over && (was.Ends != b.Ends || was.Time != b.Time)) running.Timed(was, b);
        });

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

        /// <summary>A player would fall. Returns how much health something leaves it, 0 if nothing does.</summary>
        public double Saves(long pid, long from, Lua.Table? told, double damage)
        {
            var left = new Lua.Table { ["hp"] = 0L };
            Emit(pid, 16, from, told?["effect"], left, damage);
            return Lua.True(left["force_prevent"]) ? 1 : Lua.Number(left["hp"]) is { } hp ? Lua.Real(hp) : 0;
        }

        // ---- Skills ----

        /// <summary>A player uses a skill. False if the programs know nothing of it, then it goes the usual way.</summary>
        public bool Cast(long pid, Place at, World.Cast cast)
        {
            // Fight.Sprint and Fight.Mounts handle these transitions once, even with programs enabled.
            if (cast.Skill is Combat.SprintSkill or 1000061 or Mounts.BoostSkill or Mounts.BrakeSkill or Mounts.LandSkill or Mounts.TouchSkill) return false;
            if (Closed || Library.Row("skill", cast.Skill) is null) return false;
            var who = Player(pid);
            var aim = cast.Aim();
            // Without the optional vector the client reports its own position. Let SkillAct resolve the target.
            var pos = aim is { } a && cast.Body[12] == 1 && Math.Abs(a.X - at.X) + Math.Abs(a.Y - at.Y) < 10000 && Math.Abs(a.Z - at.Z) < 5000 ? new Spot(a.X, a.Y, a.Z, at.Face) : null;
            // What the one before still does in this moment can make this one faster, so all of it comes first: a call of its own, because effects start when it is through.
            Safely($"before skill {cast.Skill}", () => who.Using?.CatchUp());
            void BeginCast() => Start(who, cast.Skill, cast.Target, pos, aim?.With is { } with ? From(with) : new(), cast.Time);
            if (who.Using?.QueueRepeat(cast.Skill, BeginCast) != true) Safely($"skill {cast.Skill}", BeginCast);
            return true;
        }

        public SkillAct? Start(Figure who, int skill, long target, Spot? aim, Lua.Table? with = null, long started = 0)
        {
            who.Using?.CatchUp();
            if (Row(who.Real.Uid, "skill", skill) is not { } row) { Tell($"skill {skill} has no row"); return null; }
            var act = new SkillAct(this, who, skill, row.Copy(true), target, aim, with ?? new()) { Started = started != 0 ? started : Now & ~15L };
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
            F.Say(by.Scene, by.Real.Uid, [151L, (long)act.Tid, values is null ? null : Wired(values, 0), Seen(by), target is null ? null : Seen(target),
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
        public EffectAct? Launch(Figure by, int id, Figure? target, Spot? at, Lua.Table? custom, Lua.Table? values, Act? source, Figure? spared = null, bool seen = false)
        {
            if (source is DummyAct { Owner.Enemy: not null } bubble)
            {
                Impact(bubble, id, at);
                return null;
            }
            if (Row(by.Real.Uid, "effect", id) is not { } row) { Tell($"effect {id} has no row"); return null; }
            if (_second != Clock / 1000) (_second, _effects) = (Clock / 1000, 0);
            if (_running >= Deepest || ++_effects > MostEffects) { Tell($"effect {id}: too many effects at once"); return null; }
            row = row.Copy(true);
            foreach (var (key, value) in values?.Pairs() ?? []) row[key] = value;
            var act = new EffectAct(this, by, id, row, target, at, custom, source) { Spared = spared };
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
            foreach (var v in t.Array) r.Add(v is LuaTable inner ? From(inner) : v);
            foreach (var (key, v) in t.Hash) r[key] = v is LuaTable inner ? From(inner) : v;
            return r;
        }
    }
}
