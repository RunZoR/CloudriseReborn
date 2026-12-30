using Wire = CloudriseReborn.World;

namespace CloudriseReborn;

/// <summary>
/// What skills put on the ground: a formation, notes that burst, a fan that hovers ("dummy" in the client's tables), and helpers like the cauldron of the bards.
/// The client draws a thing itself with the program of its row, it only has to hear that the thing is there (<see cref="World.EnterDummy"/>).
/// </summary>
sealed partial class Fight
{
    static long _nextThing = 9_000_000_000;

    /// <summary>What somebody gets who takes something out of a cauldron: 6 % more health for half an hour. The second one is its other look.</summary>
    static readonly Dictionary<int, int> Pills = new() { [5810] = 1041023, [18760] = 1041030 };
    const int HelperStays = 180_000, OtherHelperStays = 10_000; // nothing in the client says how long
    sealed record Helper(long Uid, int Tid, long Master, Place At);
    readonly Dictionary<long, Helper> _helpers = [];

    /// <summary>Somebody clicks on a helper. False if it is none.</summary>
    public bool Take(long pid, long uid)
    {
        lock (_lock)
        {
            if (!_helpers.TryGetValue(uid, out var h)) return false;
            if (Pills.TryGetValue(h.Tid, out int pill) && where(pid) is { } at && at.Scene == h.At.Scene && Math.Abs(at.X - h.At.X) + Math.Abs(at.Y - h.At.Y) < 1500
                && (pid == h.Master || TeamOf(h.Master).Contains(pid))) Bless(pid, h.Master, [new(pill, 1, 0)]);
            return true;
        }
    }

    /// <summary>A skill calls somebody. He only stands there, one of a kind for each player.</summary>
    void CallHelper(long master, int tid, Place at)
    {
        foreach (var old in _helpers.Values.Where(h => h.Master == master && h.Tid == tid).ToArray()) SendOff(old.Uid);
        long uid = Interlocked.Increment(ref _nextThing);
        _helpers[uid] = new(uid, tid, master, at);
        frameToViewers(at.Scene, master, Wire.SyncEnter, Wire.EnterHelper(uid, tid, at, master, _people.GetValueOrDefault(master)?.Level ?? 1));
        frameToViewers(at.Scene, master, Wire.SyncEnterFinish, Wire.EnterFinish(uid));
        _ = Later(Pills.ContainsKey(tid) ? HelperStays : OtherHelperStays, () => { lock (_lock) SendOff(uid); });
    }

    /// <summary>Somebody leaves the map. What he has put there goes with him.</summary>
    public void Abandon(long pid)
    {
        lock (_lock)
        {
            foreach (var h in _helpers.Values.Where(h => h.Master == pid).ToArray()) SendOff(h.Uid);
            _stage?.Abandon(pid);
        }
    }

    void SendOff(long uid) { if (_helpers.Remove(uid, out var h)) frameToViewers(h.At.Scene, h.Master, Wire.SyncLeave, Wire.Leave([uid])); }

    sealed partial class Stage
    {
        /// <summary>Something put somewhere: it can fight as if it were the player.</summary>
        public sealed class DummyAct : Act
        {
            public readonly Figure Body;
            readonly Spot _at;
            readonly long _born = Clock, _aim;
            public readonly bool Shown;            // whether the clients have a program to draw it
            readonly int _scene, _map;
            long _moves, _until;                    // since when it is on its way, and until when
            Figure? _follows;                       // whom it goes after
            HashSet<long> _inside = [];             // who was in its range the last time

            /// <summary>Somebody a program has called, for the clients an NPC. It has health of its own and does only what its buffs say: the puppets of class 5.</summary>
            public bool Puppet { get; init; }
            double _harmed;
            public double Most => Lua.Number(Body.Property(MostHealth)) is { } own && Lua.Real(own) >= 1 ? Lua.Real(own) : Owner.Real.Most;
            public double Health => Math.Max(0, Most - _harmed);

            /// <summary>Something hurts a puppet.</summary>
            public void Suffer(long from, double damage, int source, int effect, bool critical, bool buff)
            {
                if (Over || !Puppet) return;
                _harmed += damage;
                S.F.Say(_scene, Owner.Real.Uid, Wire.HitMessage(from, Body.Uid, damage, source, effect, critical, buff));
                Tell(Wire.SyncUpdate, Wire.Health(Body.Uid, Health / Most, true));
                if (Health <= 0) Last(10);
            }

            public DummyAct(Stage s, Figure master, int tid, Lua.Table row, Spot at, Lua.Table? custom, long aim, Act? source) : base(s, master, 3, tid, row, source, master.Real.Uid)
            {
                _at = at.Copy();
                _aim = aim;
                if (custom is not null) Custom = custom;
                Body = new(s, Interlocked.Increment(ref _nextThing), this);
                It = Body;
                (_scene, _map) = (master.Scene, master.Map);
                Shown = Lua.True(Row["run_script_on_client"]) && Row["run_script_on_client"] is not 0L || Lua.Show(Row["AvatarID"]) is { Length: > 3 };
            }

            public long Ends { get; private set; } = Clock + 60_000;
            public Figure? Prey => S.Of(_aim);

            public Spot Spot
            {
                get
                {
                    if (_moves == 0 || _follows is not null) return _at;
                    double way = Number("speed") * (Math.Min(Clock, _until) - _moves) / 1000, face = _at.W * Math.PI / 180;
                    return new(_at.X + Math.Cos(face) * way, _at.Y + Math.Sin(face) * way, _at.Z, _at.W);
                }
            }

            Place Here(Spot at) => S.F.PlaceOf(Owner.Real.Uid) is { } p && p.Scene == _scene ? p with { X = at.X, Y = at.Y, Z = at.Z, Face = at.W } : new(_map, at.X, at.Y, at.Z, at.W);
            void Tell(int type, byte[] frame) { if (Shown) S.F.Show(_scene, Owner.Real.Uid, type, frame); }

            public void Move(object?[] args)
            {
                if (Owner.Enemy is null || args is not [_, _, _, Spot to, ..]) return;
                var from = Spot;
                double speed = Number("speed"), way = from.Way(to);
                if (speed <= 0 || way < 1) return;
                (_at.X, _at.Y, _at.Z) = (from.X, from.Y, from.Z);
                _at.W = Math.Atan2(to.Y - from.Y, to.X - from.X) * 180 / Math.PI;
                _moves = Clock;
                _until = _moves + (long)Math.Ceiling(way * 1000 / speed);
                Tell(Wire.MoveToPosition, Wire.MoveTo(Body.Uid, Here(from), Here(to), speed));
            }

            public void Put(Spot to)
            {
                (_at.X, _at.Y, _at.Z, _at.W, _moves) = (to.X, to.Y, to.Z, to.W, 0);
                Tell(Wire.MoveToPosition, Wire.MoveTo(Body.Uid, Here(_at), Here(_at), 100));
            }

            public override void Begin()
            {
                S._figures[Body.Uid] = Body;
                Owner.Real.Things.Add(this);
                if (Number("max_num") is > 0 and var most)
                    foreach (var old in Owner.Real.Things.Where(d => d.Tid == Tid).SkipLast((int)most).ToArray()) old.Finish();
                S.Note(() => $"  thing {Tid} of {Owner.Real.Uid} at {_at.X:0} {_at.Y:0} {_at.Z:0}{(Shown ? "" : ", not shown")}");
                if (Puppet) Tell(Wire.SyncEnter, Wire.EnterHelper(Body.Uid, Tid, Here(_at), Owner.Real.Uid, Owner.Real.Person?.Level ?? 1, false));
                else Tell(Wire.SyncEnter, Wire.EnterDummy(Body.Uid, Tid, Here(_at), Owner.Real.Uid, _aim, Number("collision_param1"), Lua.True(Row["ignore_gravity"]),
                    Lua.Show(Row["AvatarID"]) is { Length: > 3 } model ? model : ""));
                Tell(Wire.SyncEnterFinish, Wire.EnterFinish(Body.Uid));
                Last(Number("life_time") is > 0 and var life ? Math.Min(life, 600_000) : 60_000);
                if (Puppet) return; // its buffs come next
                bool plain = Says("OnDummyStart", this, It, Owner);
                if (Over) return;
                if (plain) Wait(Math.Max(1, Number("delay")), (Action)Usual, null, "usual");
                if (Lua.True(Row["remove_on_leave_fight"])) S.Listen(this, Owner.Real.Uid, 343, (Lua.Native)(_ => { if (!Owner.Real.Fights) Finish(); return Lua.None; }), null, "fight");
                if (Number("collision_param1") > 0) Look();
            }

            // The kinds of motion: 0 straight on, 3 after its target, 4 round its master. The two others (circles) stand still here.
            void Usual()
            {
                double speed = Number("speed");
                if (speed > 0 && Number("motion_type") == 0)
                {
                    _moves = Clock;
                    _until = Math.Max(Clock + 100, Ends);
                    var from = _at.Copy();
                    double way = speed * (_until - _moves) / 1000, face = _at.W * Math.PI / 180;
                    var to = new Spot(from.X + Math.Cos(face) * way, from.Y + Math.Sin(face) * way, from.Z, from.W);
                    Tell(Wire.MoveToPosition, Wire.MoveTo(Body.Uid, Here(from), Here(to), speed));
                }
                else if (speed > 0 && Number("motion_type") == 3 && (S.Of(_aim) ?? Owner.Real.Target) is { } prey) { _follows = prey; Chase(speed, null); }
                if (Lua.Number(Row["invoke_skill"]) is long and > 0 and var skill)
                {
                    var target = S.Of(_aim) ?? Owner.Real.Target;
                    long uid = target?.Uid ?? 0;
                    var aim = target?.Spot ?? Spot;
                    Casts((int)skill, uid, aim, null);
                    S.Start(Body, (int)skill, uid, aim);
                }
            }

            /// <summary>The clients do not begin its skills by themselves, so they hear of each. Without that a summoned beast never moves.</summary>
            public void Casts(int skill, long target, Spot aim, Lua.Table? with) =>
                Tell(Wire.MoveCombat, Wire.Casting(Body.Uid, Here(Spot), skill, target, Here(aim), with is null ? null : Wired(with, 0)));

            /// <summary>It goes after somebody until its time is over.</summary>
            void Chase(double speed, Spot? told)
            {
                const int Every = 100;
                if (_follows is not { IsGone: false } prey) return;
                var to = prey.Spot;
                double way = _at.Way(to), step = Math.Min(way, speed * Every / 1000);
                if (told is null || told.Way(to) > 60) Tell(Wire.MoveToPosition, Wire.MoveTo(Body.Uid, Here(_at), Here(to), speed));
                else to = told;
                if (way > 1) (_at.X, _at.Y, _at.Z, _at.W) = (_at.X + (prey.Spot.X - _at.X) * step / way, _at.Y + (prey.Spot.Y - _at.Y) * step / way, prey.Spot.Z, Math.Atan2(prey.Spot.Y - _at.Y, prey.Spot.X - _at.X) * 180 / Math.PI);
                Wait(Every, () => Chase(speed, to), null, "chase");
            }

            /// <summary>Who is in its range? Its program decides what that means, usually an effect starts there.</summary>
            void Look()
            {
                double a = Number("collision_param1"), b = Number("collision_param2");
                if (Number("total_change_time") is > 0 and var lasts && Clock - _born - Number("change_start") is > 0 and var since) // it grows or shrinks
                    (a, b) = (a + (Number("collision_param3") - a) * Math.Min(1, since / lasts), b + (Number("collision_param4") - b) * Math.Min(1, since / lasts));
                var at = Spot;
                int kind = (int)Number("collision_type");
                var found = S.Near(Body, 3, at, kind == 2 ? a + b : a, 0).Where(f => kind switch
                {
                    2 => Covers(at.At(_map), f.Spot.X, f.Spot.Y, f.Spot.Z, 4, a, b),
                    4 => at.Way(f.Spot) >= b - Fight.Body,
                    _ => true,
                }).ToList();
                if (Lua.True(Row["one_collision_per_cross"])) { var now = found.Select(f => f.Uid).ToHashSet(); found.RemoveAll(f => _inside.Contains(f.Uid)); _inside = now; }
                // The programs can change it, so it is read every time. Below 0 it looks only once.
                double every = Number("collision_interval");
                if (every >= 0) Wait(Math.Max(100, every), (Action)Look, null, "look");
                if (found.Count == 0) return;
                bool plain = Says("OnDummyCollision", this, It, Owner, Lua.Table.Of([.. found]));
                if (Over || !plain || Lua.Number(Row["collision_effect"]) is not (long and > 0 and var effect) || S.Row(Owner.Real.Uid, "effect", (int)effect) is not { } row) return;
                int needs = Lua.Number(row["target_require"]) is long n ? (int)n : 0;
                if (Lua.Number(row["range_type"]) is not 1L || needs is not (1 or 2)) S.Launch(Body, (int)effect, needs == 3 ? Body : null, at, null, null, this);
                else foreach (var f in found) S.Launch(Body, (int)effect, needs == 2 ? f : null, needs == 2 ? at : f.Spot, null, null, this);
            }

            public void Last(double ms) { Ends = Clock + (long)ms; Wait(ms, (Action)Finish, null, "life"); }

            public void Finish()
            {
                if (Over) return;
                if (!Puppet) Says("OnDummyEnd", this, It, Owner);
                End();
            }

            public override void End()
            {
                if (Over) return;
                S._bubbles.Remove(this);
                Body.Using?.End();
                Owner.Real.Things.Remove(this);
                S.F.Buffs.Clear(Body.Uid);
                S._figures.Remove(Body.Uid);
                S._listeners.Remove(Body.Uid);
                Tell(Wire.SyncLeave, Wire.Leave([Body.Uid]));
                base.End();
            }
        }

        const int MostThings = 50; // of one player
        const int MostHealth = 2171; // prop_num_prior_hp_max, what a program gives a puppet instead of the health of its master

        /// <summary>A program calls an NPC. It stays until a buff of it ends, a minute at most.</summary>
        Figure? CallPuppet(Figure master, int tid, Spot at)
        {
            if (master.Real is not { IsPlayer: true } player || player.Things.Count >= MostThings) return null;
            var act = new DummyAct(this, player, tid, new Lua.Table { ["ID"] = (long)tid, ["run_script_on_client"] = true }, at, null, 0, null) { Puppet = true };
            act.Begin();
            return act.Body;
        }

        /// <summary>The map on which a thing lies that a program has put there.</summary>
        public int? SceneOf(long uid) => _figures.GetValueOrDefault(uid) is { Dummy: not null } thing ? thing.Scene : null;

        /// <summary>Whose a thing is. The clients got to know it as one of its master, so whatever is said about it goes to those who see the master.</summary>
        public long MasterOf(long uid) => _figures.GetValueOrDefault(uid) is { Dummy: not null } thing ? thing.Real.Uid : uid;

        public void Abandon(long pid) { if (_figures.TryGetValue(pid, out var who)) foreach (var thing in who.Things.ToArray()) Safely(thing.Program, thing.Finish); }

        public DummyAct? Put(Figure master, int tid, Spot at, Lua.Table? custom, long aim = 0, Act? source = null)
        {
            if (master.Real.Enemy is not null && (source is not EffectAct { Source: SkillAct } || tid != 4105001)) return null;
            if ((master.Real.Enemy is null ? Row(master.Real.Uid, "dummy", tid) : Library.Bosses?.Row("dummy", tid)) is not { } row) { Tell($"thing {tid} has no row"); return null; }
            if (master.Real.Things.Count >= MostThings) return null;
            var act = new DummyAct(this, master, tid, row.Copy(true), at, custom, aim, source);
            act.Begin();
            return act;
        }

        /// <summary>
        /// Where an effect puts something, as in combat/default/instant_effect_result_addition: so far ahead (2), to the side (3) and up (6), seen from the player, from the
        /// target, or on the line between them (4). It looks where the player does, at the target or back (5), turned by (7). Null if the table names no such place.
        /// </summary>
        static Spot? Beside(Lua.Table p, Figure by, Spot target)
        {
            double Of(long n) => Lua.Number(p[n]) switch { long l => l, double d => d, _ => 0 };
            var (own, other) = (by.Spot, target);
            double turn = own.W * Math.PI / 180, there = other.W * Math.PI / 180;
            (Spot From, double X, double Y)? line = Lua.Show(p[4L]) switch
            {
                "相对自己" => (own, Math.Cos(turn), Math.Sin(turn)),
                "相对目标" => (other, Math.Cos(there), Math.Sin(there)),
                "目标到自己" => (other, own.X - other.X, own.Y - other.Y),
                "自己到目标" => (own, other.X - own.X, other.Y - own.Y),
                _ => null,
            };
            if (line is not { } l) return null;
            double length = Math.Sqrt(l.X * l.X + l.Y * l.Y), ahead = Of(2), side = Of(3);
            var at = length < 0.01 ? l.From.Copy() : new Spot(l.From.X + (l.X * ahead - l.Y * side) / length, l.From.Y + (l.Y * ahead + l.X * side) / length, l.From.Z + Of(6));
            double Towards(Spot to) => at.Way(to) < 1 ? own.W : Math.Atan2(to.Y - at.Y, to.X - at.X) * 180 / Math.PI;
            at.W = Lua.Show(p[5L]) switch { "同自己" => own.W, "面对目标" => Towards(other), "面对自己" => Towards(own), _ => other.W } + Of(7);
            at.W = (at.W % 360 + 360) % 360;
            return at;
        }

        /// <summary>An effect leaves a thing on the ground (addition 6) or calls somebody (7).</summary>
        void Leaves(EffectAct e, Figure by, Figure target, Lua.Table p, bool helper)
        {
            if (Lua.Number(p[1L]) is not (long and > 0 and var tid) ) return;
            // What helps is counted on the player, but it lies where the skill is aimed: at the chosen place (1) or at the target (2).
            double Of(string name) => Lua.Number(e.Row[name]) is { } n ? Lua.Real(n) : 0;
            var aimed = target == by && Of("target_require") == 2 && e.Target is { IsGone: false } chosen && chosen.Scene == by.Scene ? chosen : target;
            if (Beside(p, by, Of("target_require") == 1 && Of("range_type") <= 1 ? e.At : aimed.Spot) is not { } at) return;
            if (Lua.Number(p[11L]) is 1L || helper) at.Z = Floor.At(by.Map, at.X, at.Y, at.Z);
            if (helper && tid == 10000114) CallPuppet(by, (int)tid, at);
            else if (helper) { if (F.PlaceOf(by.Real.Uid) is { } here) F.CallHelper(by.Real.Uid, (int)tid, here with { X = at.X, Y = at.Y, Z = at.Z, Face = at.W }); }
            else Put(by, (int)tid, at, null, aimed.Uid, e);
        }
    }
}
