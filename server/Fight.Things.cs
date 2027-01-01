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
    internal static readonly Dictionary<int, int> Pills = new() { [5810] = 1041023, [18760] = 1041030 };
    /// <summary>The table on which the equipment is sharpened. For its master it also fills the points and lets them come back later on.</summary>
    const int Table = 17088, Sharpened = 1111007, SharpenedByMaster = 1111067;
    // From combat/server/npc of the client: mf_stove, mf_stove_m1 and ly_forgingtable
    static int StaysFor(int helper) => Pills.ContainsKey(helper) ? 120_000 : helper == Table ? 90_000 : 10_000;
    sealed record Helper(long Uid, int Tid, long Master, Place At);
    readonly Dictionary<long, Helper> _helpers = [];

    const double InReach = 600;

    /// <summary>Somebody clicks on a helper. False if it is none.</summary>
    public bool Take(long pid, long uid)
    {
        lock (_lock)
        {
            // Something that belongs to a boss and can be carried away, such as the head Shunwang has lost.
            if (_enemies.TryGetValue(uid, out var e) && e.Role is { Carried: > 0 and var carried })
            {
                if (!e.Dead && !_fallen.ContainsKey(pid) && where(pid) is { } near && near.Scene == e.Scene && Way(e.Npc, near.X, near.Y) < InReach) _stage?.Give(pid, carried, e.CalledBy, 0);
                return true;
            }
            if (!_helpers.TryGetValue(uid, out var h)) return false;
            if (Pills.TryGetValue(h.Tid, out int pill) && where(pid) is { } at && at.Scene == h.At.Scene && Math.Abs(at.X - h.At.X) + Math.Abs(at.Y - h.At.Y) < 1500
                && (pid == h.Master || TeamOf(h.Master).Contains(pid))) Bless(pid, h.Master, [new(pill, 1, 0)]);
            if (h.Tid == Table && where(pid) is { } here && here.Scene == h.At.Scene && Math.Abs(here.X - h.At.X) + Math.Abs(here.Y - h.At.Y) < 1500 && !_players.ContainsKey(pid)
                && (pid == h.Master || TeamOf(h.Master).Contains(pid)))
            {
                Bless(pid, h.Master, [new(Sharpened, 1, 0)]);
                if (pid != h.Master) return true;
                if (resourcesOf(pid) is { } r) { r.Put(Resources.OfPoints, r.MaxPoints); frameToPlayer(pid, Wire.SyncUpdate, Wire.Resource(pid, r)); }
                Bless(pid, pid, [new(SharpenedByMaster, 1, 0)]);
            }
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
        _ = Later(StaysFor(tid), () => { lock (_lock) SendOff(uid); });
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
        public sealed partial class DummyAct : Act
        {
            public readonly Figure Body;
            readonly Spot _at;
            readonly long _born = Clock;
            long _aim;
            /// <summary>The place it is meant for, if it is not for anybody: what it does happens there, even if it hangs high above.</summary>
            public Spot? Meant { get; init; }
            Spot? _to;                              // where it goes, if a program has sent it there
            (long At, double Face) _told;
            public readonly bool Shown;            // whether the clients have a program to draw it
            readonly int _scene, _map;
            long _moves, _until;                    // since when it is on its way, and until when
            Figure? _follows;                       // whom it goes after
            HashSet<long> _inside = [];             // who was in its range the last time
            bool? _touches;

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
            /// <summary>Whom the skill it uses in the end is meant for.</summary>
            public void AimAt(long uid) => _aim = uid;

            public Spot Spot
            {
                get
                {
                    if (_moves == 0 || _follows is not null) return _at;
                    if (_to is { } to)
                    {
                        double part = _until <= _moves ? 1 : Math.Min(1, (Clock - _moves) / (double)(_until - _moves));
                        return new(_at.X + (to.X - _at.X) * part, _at.Y + (to.Y - _at.Y) * part, _at.Z + (to.Z - _at.Z) * part, _at.W);
                    }
                    double way = Number("speed") * (Math.Min(Clock, _until) - _moves) / 1000, face = _at.W * Math.PI / 180;
                    return new(_at.X + Math.Cos(face) * way, _at.Y + Math.Sin(face) * way, _at.Z, _at.W);
                }
            }

            Place Here(Spot at) => S.F.PlaceOf(Owner.Real.Uid) is { } p && p.Scene == _scene ? p with { X = at.X, Y = at.Y, Z = at.Z, Face = at.W } : new(_map, at.X, at.Y, at.Z, at.W);
            void Tell(int type, byte[] frame) { if (Shown) S.F.Show(_scene, Owner.Real.Uid, type, frame); }

            public void Put(Spot to)
            {
                (_at.X, _at.Y, _at.Z, _at.W, _moves) = (to.X, to.Y, to.Z, to.W, 0);
                Tell(Wire.MoveToPosition, Wire.MoveTo(Body.Uid, Here(_at), Here(_at), 100));
            }

            /// <summary>It goes to a place. Some programs say so fifty times in a second: the clients hear it when the way changes, and now and then.</summary>
            public void Go(Spot to, double speed, Action? there)
            {
                var here = Spot.Copy();
                double way = here.Way(to), face = way > 1 ? Math.Atan2(to.Y - here.Y, to.X - here.X) * 180 / Math.PI : here.W;
                (_at.X, _at.Y, _at.Z, _at.W, _to, _follows) = (here.X, here.Y, here.Z, face, to.Copy(), null);
                _moves = Clock;
                _until = Clock + (long)Math.Max(1, way / Math.Max(1, speed) * 1000);
                if (Clock - _told.At > 250 || Math.Abs(((face - _told.Face) % 360 + 540) % 360 - 180) > 4) { _told = (Clock, face); Tell(Wire.MoveToPosition, Wire.MoveTo(Body.Uid, Here(_at), Here(to), speed)); }
                if (there is not null) Wait(_until - Clock, there, null, "there");
            }

            /// <summary>It goes after somebody from now on.</summary>
            public void Hunt(long uid) { _aim = uid; if (S.Of(uid) is { } prey && Number("speed") is > 0 and var speed) { Put(Spot.Copy()); _follows = prey; Chase(speed, null); } }

            public override void Begin()
            {
                if (Beast is not null) { Appear(); return; }
                S._figures[Body.Uid] = Body;
                S.F._things[Body.Uid] = Owner.Real.Uid;
                Owner.Real.Things.Add(this);
                if (S.Watched(Owner.Real.Uid)?.Now is { } tried) tried.Things = true;
                if (Number("max_num") is > 0 and var most)
                    foreach (var old in Owner.Real.Things.Where(d => d.Tid == Tid).SkipLast((int)most).ToArray()) old.Finish();
                S.Note(() => $"  thing {Tid} of {Owner.Real.Uid} at {_at.X:0} {_at.Y:0} {_at.Z:0}{(Shown ? "" : ", not shown")}");
                Tell(Wire.SyncEnter, Wire.EnterDummy(Body.Uid, Tid, Here(_at), Owner.Real.Uid, _aim, Number("collision_param1"), Lua.True(Row["ignore_gravity"]),
                    Lua.Show(Row["AvatarID"]) is { Length: > 3 } model ? model : ""));
                Tell(Wire.SyncEnterFinish, Wire.EnterFinish(Body.Uid));
                Last(Number("life_time") is > 0 and var life ? Math.Min(life, 600_000) : 60_000);
                bool plain = Says("OnDummyStart", this, It, Owner);
                if (Over) return;
                if (plain) Wait(Math.Max(1, Number("delay")), (Action)Usual, null, "usual");
                if (Lua.True(Row["remove_on_leave_fight"])) S.Listen(this, Owner.Real.Uid, 343, (Lua.Native)(_ => { if (!Owner.Real.Fights) Finish(); return Lua.None; }), null, "fight");
                if (Number("collision_param1") > 0) Look();
            }

            // As in default/dummy_default. The kinds of motion: 0 straight on, 1 and 2 in a circle, 3 after its target, 4 round its master.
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
                else if (speed > 0 && Number("motion_type") is 1 or 2 or 4 && Number("circular_motion_radius") is > 0 and var radius)
                {
                    bool ahead = Number("motion_type") == 1, round = Number("motion_type") == 4; // 1: the middle is in front of it. 2: it begins in the middle and winds outwards. 4: the middle walks
                    double face = _at.W * Math.PI / 180, turn = speed / radius * (Lua.True(Row["clock_wise"]) ? -1 : 1);
                    var middle = ahead ? new Spot(_at.X + Math.Cos(face) * radius, _at.Y + Math.Sin(face) * radius, _at.Z) : _at.Copy();
                    double begins = ahead ? face + Math.PI : round && Owner.Spot.Way(_at) > 1 ? Math.Atan2(_at.Y - Owner.Spot.Y, _at.X - Owner.Spot.X) : face;
                    Circle(() => round ? Owner.Spot : middle, begins, turn, radius, speed, Clock);
                }
                else if (speed > 0 && Number("motion_type") == 3 && (S.Of(_aim) ?? Owner.Real.Target) is { } prey) { _follows = prey; Chase(speed, null); }
                if (Lua.Number(Row["invoke_skill"]) is long and > 0 and var skill)
                {
                    var target = S.Of(_aim) ?? (Meant is null ? Owner.Real.Target : null);
                    long uid = target?.Uid ?? 0;
                    var aim = target?.Spot ?? Meant ?? Spot;
                    Casts((int)skill, uid, aim, null);
                    S.Start(Body, (int)skill, uid, aim);
                }
            }

            /// <summary>It goes after a point that moves in a circle, as fast as that one. The clients hear in short steps where to.</summary>
            void Circle(Func<Spot> middle, double begins, double turn, double radius, double speed, long since)
            {
                const int Every = 150;
                double angle = begins + turn * (Clock - since + Every * 2) / 1000;
                var m = middle();
                _told = default;
                Go(new(m.X + Math.Cos(angle) * radius, m.Y + Math.Sin(angle) * radius, _at.Z), speed, null);
                Wait(Every, () => Circle(middle, begins, turn, radius, speed, since), null, "circle");
            }

            /// <summary>The clients do not begin its skills by themselves, so they hear of each. Without that a summoned beast never moves.</summary>
            public void Casts(int skill, long target, Spot aim, Lua.Table? with) =>
                Tell(Wire.MoveCombat, Wire.Casting(Body.Uid, Here(Spot), skill, target, Here(aim), with: with is null ? null : Wired(with, 0)));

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
                // Two things can touch each other too, if a program does something with that.
                _touches ??= S.World(Program)?["OnDummyCollision"] is not null;
                // The kinds of ranges: a circle, a box, a part of a circle, a ring. They begin at the ground and are as high as the thing (process/base_dummy).
                int shape = kind switch { 2 => 4, 3 => 3, 4 => 6, _ => 2 };
                double high = Number("height") is > 0 and var tall ? tall : Fight.Tall;
                var found = S.Near(Body, _touches == true ? 7 : 3, at, kind == 2 ? a + b : a, 0).Where(f => Covers(at.At(_map), f.Spot.X, f.Spot.Y, f.Spot.Z, shape, a, b, body: f.Wide, low: -10, high: high, tall: f.High)).ToList();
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
                Says("OnDummyEnd", this, It, Owner);
                End();
            }

            bool _strips; // it is ending, and a program that hears of it may say so again

            public override void End()
            {
                if (Over || _strips) return;
                Body.Using?.End();
                Owner.Real.Things.Remove(this);
                if (Beast is not null) Depart();
                else
                {
                    // What it carries ends with it, and the programs hear of that while it is still there. Some of it has no end of its own: an animal of a Summoner that had long gone
                    // struck on unseen, and its master never got out of the fight.
                    _strips = true;
                    S.F.Buffs.Clear(Body.Uid);
                    S._listeners.Remove(Body.Uid);
                }
                S._figures.Remove(Body.Uid);
                S.F._things.TryRemove(Body.Uid, out _);
                Tell(Wire.SyncLeave, Wire.Leave([Body.Uid]));
                base.End();
            }
        }

        const int MostThings = 50, MostOfEnemies = 250;

        public void Abandon(long pid)
        {
            if (!_figures.TryGetValue(pid, out var who)) return;
            foreach (var thing in who.Things.ToArray()) Safely(thing.Program, thing.Finish);
            foreach (var shot in who.Shots.ToArray()) Safely(shot.Program, shot.End);
        }

        public DummyAct? Put(Figure master, int tid, Spot at, Lua.Table? custom, long aim = 0, Act? source = null, Spot? meant = null)
        {
            if (Row(master.Real.Uid, "dummy", tid) is not { } row) { Tell($"thing {tid} has no row"); return null; }
            if (master.Real.Things.Count >= (master.Real.IsPlayer ? MostThings : MostOfEnemies)) return null;
            var act = new DummyAct(this, master, tid, row.Copy(true), at, custom, aim, source) { Meant = meant?.Copy() };
            act.Begin();
            return act;
        }

        /// <summary>
        /// Where an effect puts something, as in combat/default/instant_effect_result_addition: so far ahead (2), to the side (3) and up (6), seen from the player, from the
        /// target, or on the line between them (4). It looks where the player does, at the target or back (5), turned by (7). Null if the table names no such place.
        /// </summary>
        static Spot? Beside(Lua.Table p, Spot own, Spot other)
        {
            double Of(long n) => Lua.Number(p[n]) switch { long l => l, double d => d, _ => 0 };
            if (Line(Lua.Show(p[4L]), own, other) is not { } line) return null;
            var at = Along(line, Of(2), Of(3), Of(6));
            at.W = Facing(Lua.Show(p[5L]), own, other, at, other.W) + Of(7);
            at.W = (at.W % 360 + 360) % 360;
            return at;
        }

        /// <summary>An effect leaves a thing on the ground (addition 6) or calls somebody (7). Some effects are meant for a place and not for anybody.</summary>
        void Leaves(EffectAct e, Figure by, Figure target, Lua.Table p, bool helper, Spot? place)
        {
            if (Lua.Number(p[1L]) is not (long and > 0 and var tid) || Beside(p, e.Front.Spot, place ?? target.Spot) is not { } at) return;
            if (Lua.Number(p[11L]) is 1L || helper) at.Z = Floor.At(by.Map, at.X, at.Y, at.Z);
            if (!helper) e.Brought = Put(by, (int)tid, at, null, place is null ? target.Uid : 0, e, place)?.Body; // target is the player himself if it is for a place
            else if (by.Real.Enemy is not null) e.Brought = Summon(by, (int)tid, at, at.W, 0);
            else if (Creatures.ContainsKey((int)tid)) CallCreature(by.Real, (int)tid, at, at.W);
            else if (F.PlaceOf(by.Real.Uid) is { } here) F.CallHelper(by.Real.Uid, (int)tid, here with { X = at.X, Y = at.Y, Z = at.Z, Face = at.W });
        }
    }
}
