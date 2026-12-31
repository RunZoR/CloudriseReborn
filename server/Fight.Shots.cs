using Wire = CloudriseReborn.World;

namespace CloudriseReborn;

/// <summary>
/// What flies off from a skill: arrows, darts, the bubbles of a frog ("projectile" in the client's tables). A program marks where it starts and says which ones fly in
/// which direction. The clients let them fly on their own as soon as they know the mark (message 77), the server flies along and finds out whom they touch, as in
/// process/base_projectile and default/projectile_default.
/// </summary>
sealed partial class Fight
{
    sealed partial class Stage
    {
        public sealed class ShotAct : Act
        {
            const int Struck = 2, Friends = 3, Wall = 4, TimeOut = 5, Own = 6; // on what occasion which effects of the row start
            const double Gravity = 980;
            readonly Spot _at;
            Spot _looked; // where it was when it last looked whom it touches. In between it may have been turned
            readonly double _firstPitch, _firstYaw, _ground;
            readonly Figure? _nobody = null;
            readonly HashSet<long> _touched = [];
            double _yaw, _pitch, _speed, _fall;
            long _moved;

            public ShotAct(Stage s, Figure by, int tid, Lua.Table row, Spot from, double pitch, Spot? to, Lua.Table? with, SkillAct skill, long number) : base(s, by, 6, tid, row, skill, by.Real.Uid)
            {
                (_at, _looked, _firstYaw, _firstPitch, Aim, Known) = (from, from.Copy(), from.W, pitch, to, number);
                _ground = by.Real.Spot.Z;
                if (with is not null) Custom = with;
                Same = new((ulong)number);
            }

            /// <summary>By which the clients know it: the start of its skill and how many came before.</summary>
            public long Known { get; }
            public Spot? Aim { get; }
            public TinyMt Same { get; }
            /// <summary>1 it flies, 2 it is spent, 4 it is gone.</summary>
            public int State { get; private set; } = 1;
            public double Yaw => _firstYaw;
            public double Pitch => _firstPitch;
            public double Falls => _pitch;
            double Of(string name) => Number(name);

            public Spot Spot { get { Fly(); return _at.Copy(); } }

            public override void Begin()
            {
                if (S.Closed || Owner.IsGone || Owner.Real.Shots.Count >= MostShots) return;
                Owner.Real.Shots.Add(this);
                _moved = Clock;
                S.Note(() => $"  shot {Tid} of {Owner.Real.Uid} from {_at.X:0} {_at.Y:0} {_at.Z:0} to {_firstYaw:0}°, {_firstPitch:0}°");
                double lasts = Math.Clamp(Of("life_span"), 1, 60_000), more = Of("life_span_random_range");
                Wait(more > 0 ? Same.Between((long)(lasts - more), (long)(lasts + more)) : lasts, () => Remove(TimeOut), "end");
                bool plain = Says("OnProjectileStart", this, It, Owner);
                if (Over) return;
                if (plain) Move(0, _firstYaw, _firstPitch, Of("speed"), false);
                if (Lua.True(Row["remove_on_leave_fight"]) && Row["remove_on_leave_fight"] is not 2L) S.Listen(this, Owner.Real.Uid, 343, (Lua.Native)(_ => { if (!Owner.Real.Fights) Remove(7); return Lua.None; }), null, "fight");
                Look();
            }
            void Wait(double ms, Action what, string key) => Wait(ms, what, null, key);

            /// <summary>From a time on it flies like this, or is turned and made faster by so much.</summary>
            public void Move(double after, double yaw, double pitch, double speed, bool more)
            {
                void Now()
                {
                    Fly();
                    (_yaw, _pitch, _speed) = more ? (_yaw + yaw, _pitch + pitch, _speed + speed) : (yaw, pitch, speed);
                }
                if (after > 0) Wait(after, Now, "move " + after); else Now();
            }

            void Fly()
            {
                double s = (Clock - _moved) / 1000.0;
                _moved = Clock;
                if (s <= 0 || State != 1) return;
                double turn = _yaw * Math.PI / 180, up = _pitch * Math.PI / 180, flat = _speed * Math.Cos(up) * s, pull = Of("gravity_scale") * Gravity;
                _at.X += Math.Cos(turn) * flat;
                _at.Y += Math.Sin(turn) * flat;
                _at.Z += (_speed * Math.Sin(up) - _fall) * s - pull * s * s / 2;
                _fall += pull * s;
                _at.W = _yaw;
            }

            /// <summary>Whom has it touched on the way since the last time, and has it reached the ground?</summary>
            void Look()
            {
                if (State != 1) return;
                double every = Math.Clamp(Of("collision_interval"), 50, 1000), radius = Of("radius");
                var from = _looked;
                Fly();
                bool down = Down(from);
                _looked = _at.Copy();
                double way = from.Way(_at);
                double turn = way > 1 ? Math.Atan2(_at.Y - from.Y, _at.X - from.X) : _at.W * Math.PI / 180;
                // It touches somebody if it is not above his head and not below his feet when it passes him (process/base_projectile).
                bool Hits(Figure f)
                {
                    var p = f.Spot;
                    double front = (p.X - from.X) * Math.Cos(turn) + (p.Y - from.Y) * Math.Sin(turn), part = way > 1 ? Math.Clamp(front / way, 0, 1) : 1, high = from.Z + (_at.Z - from.Z) * part;
                    return Covers(new Spot(from.X, from.Y, high, turn * 180 / Math.PI).At(Owner.Map), p.X, p.Y, p.Z, way > 1 ? 4 : 2, way > 1 ? way : radius, radius * 2, body: f.Wide, low: Math.Min(-1, Of("lower_deviation")), high: Math.Max(1, Of("upper_deviation")), tall: f.High);
                }
                var near = radius <= 0 ? [] : S.Near(Owner, 3, from, way + radius + 200, 0).Where(Hits).ToList();
                if (Lua.True(Row["one_collision_per_cross"])) { var now = near.Select(f => f.Uid).ToHashSet(); near.RemoveAll(f => _touched.Contains(f.Uid)); _touched.Clear(); _touched.UnionWith(now); }
                if (near.Count > 0) Touch(near);
                if (Over || State != 1) return;
                if (down) { Ground(); if (Over || State != 1) return; }
                Wait(every, Look, "look");
            }

            bool Down(Spot from)
            {
                double Height(Spot at) => Floor.At(Owner.Map, at.X, at.Y, _ground);
                if (_at.Z > Height(_at) || from.Z <= Height(from)) return false; // what starts on the ground flies along it
                double part = (from.Z - Height(from)) / Math.Max(1, from.Z - Height(from) + Height(_at) - _at.Z);
                (_at.X, _at.Y) = (from.X + (_at.X - from.X) * part, from.Y + (_at.Y - from.Y) * part);
                _at.Z = Height(_at);
                return true;
            }

            void Touch(List<Figure> near)
            {
                var places = Lua.Table.Of([.. near.Select(f => (object?)(f.Spot is var p ? new Spot(p.X, p.Y, _at.Z, _at.W) : p))]);
                if (!Says("OnProjectileCollision", this, It, Owner, Lua.Table.Of([.. near]), places) || Over) return;
                foreach (var f in near)
                {
                    if (f.IsGone || f.Dummy is not null) continue;
                    int how = Owner.Relation(f) switch { < 0 => Struck, > 0 => Friends, _ => 0 };
                    if (how != 0) Effects(how, f, f.Spot);
                    if (how == Friends && f == Owner.Real && !Over) Effects(Own, f, f.Spot);
                    if (Over || State != 1) return;
                }
            }

            void Ground()
            {
                if (!Says("HitWall", this, It, Owner, _at.Copy(), 0L, 0L, 1L, null, null) || Over) return;
                Effects(Wall, _nobody, _at.Copy());
                if (Over) return;
                if (Of("collision_behavior_logic") is 1 or 2) Remove(2); else if (Of("collision_behavior_move") != 2) _speed = 0;
            }

            /// <summary>The effects of the row for this occasion. Some of them end the flight.</summary>
            void Effects(int occasion, Figure? target, Spot at)
            {
                if (((Row["effects"] as Lua.Table)?[(long)occasion] as Lua.Table)?.Pairs().Select(p => p.Value as Lua.Table).OfType<Lua.Table>().ToArray() is not { Length: > 0 } all) return;
                bool last = false;
                foreach (var one in all)
                {
                    if (Lua.Number(one["id"]) is not long id || S.Row(Owner.Real.Uid, "effect", (int)id) is not { } row) continue;
                    if (row["target_require"] is 1L) S.Launch(Owner, (int)id, null, at, null, null, this);
                    else if (row["target_require"] is 2L && target is not null) S.Launch(Owner, (int)id, target, null, null, null, this);
                    last |= Lua.True(one["remove_self_after_trigger"]);
                }
                if (last && occasion != TimeOut) Remove(occasion == Wall ? 2 : 1, target);
            }

            /// <summary>It is gone: 1 it has hit somebody, 2 the ground, 3 its time is over. The clients do not see every hit by themselves.</summary>
            public void Remove(int why, Figure? by = null)
            {
                if (Over || State == 4) return;
                bool outOfTime = why == TimeOut;
                if (outOfTime) { Look(); if (Over || State == 4) return; }
                State = 4;
                if (Says("OnProjectileEnd", this, It, Owner, outOfTime ? 3L : (long)why) && outOfTime) { State = 1; Effects(TimeOut, _nobody, _at.Copy()); State = 4; }
                if (!outOfTime) S.F.Say(Owner.Scene, Owner.Real.Uid, [122L, Owner.Uid, Known, (long)why, by?.Uid]);
                End();
            }

            public override void End() { Owner.Real.Shots.Remove(this); base.End(); }
        }

        const int MostShots = 400; // of one figure
    }
}
