namespace CloudriseReborn;

/// <summary>
/// How a skill, an effect, a buff, a passive and a thing put somewhere take their course, with the programs of the client having a word at each step. The order of the
/// steps is the one of its combat/process: first the passives that watch it, then its own program, then the usual thing unless the program says no, then the passives again.
/// </summary>
sealed partial class Fight
{
    sealed partial class Stage
    {
        /// <summary>Something that takes its course. The programs know it as "process", and what it is about as the skill, buff ... of it (<see cref="It"/>).</summary>
        public abstract partial class Act : Thing
        {
            public readonly Figure Owner;
            public readonly int Tid;
            public readonly long Uid;
            /// <summary>1 a skill, 2 a buff, 3 a thing put somewhere, 4 a passive, 6 something that flies, 0 an effect.</summary>
            public readonly int Kind;
            public readonly string Program;
            public readonly Lua.Table Row;
            public readonly Act? Source;
            public Lua.Table Custom = new();
            public long Belonger; // whose doing it is
            /// <summary>An enemy is behind it, even if one player got it from another: two who are bound together by a boss.</summary>
            public readonly bool Hostile;
            public bool Over;
            public Thing It { get; protected init; }
            readonly Dictionary<string, (object Token, long Due, long Number, Action Does)> _waits = [];
            long _count;

            protected Act(Stage s, Figure owner, int kind, int tid, Lua.Table row, Act? source, long belonger) : base(s)
            {
                (Owner, Kind, Tid, Row, Source, Belonger, Uid) = (owner, kind, tid, row, source, belonger, ++s._lastAct);
                Hostile = s.F._enemies.ContainsKey(belonger) || s._speaks?.Hostile == true;
                Program = $"combat/{(kind switch { 1 => "skill", 2 => "buff", 3 => "dummy", 4 => "passive", 6 => "projectile", _ => "effect" })}/{tid}";
                It = new Item(s, this);
            }

            public abstract void Begin();
            /// <summary>Nothing is left that it waits for.</summary>
            protected virtual void Idle() { }

            public double Number(string name) => Lua.Number(Row[name]) switch { long n => n, double d => d, _ => 0 };
            /// <summary>Whether a list of the row says yes at this place.</summary>
            protected bool Flag(string list, long at) => (Row[list] as Lua.Table)?[at] is not (null or false or 0L);
            protected static double In(object? list, long at) => Lua.Number((list as Lua.Table)?[at]) switch { long n => n, double d => d, _ => 0 };

            /// <summary>Calls a function, or the one with this name in its program.</summary>
            public object?[] Call(object? does, params object?[] a)
            {
                if (does is string name) does = S.World(Program)?[name];
                if (does is not (Lua.Function or Lua.Native)) return Lua.None;
                var before = S._speaks;
                S._speaks = this;
                try { return S.Call(does, Program, a); }
                finally { S._speaks = before; }
            }

            /// <summary>Its program has a word. False if it wants that the usual thing does not follow.</summary>
            public bool Says(string function, params object?[] a) => Call(function, a) is not [false, ..];

            /// <summary>Goes on later. A second wait with the same key takes the place of the first.</summary>
            public void Wait(double ms, object does, object? with, string? key)
            {
                key ??= "#" + ++_count;
                var token = new object();
                void Run()
                {
                    if (Over || !_waits.TryGetValue(key, out var mine) || mine.Token != token) return;
                    _waits.Remove(key);
                    if (does is Action own) own(); else Call(does, this, with);
                    if (!Over && _waits.Count == 0) Idle();
                }
                _waits[key] = (token, Clock + (long)ms, ++_count, Run);
                S.Later(ms, Run);
            }
            public bool Waits(string key) => _waits.ContainsKey(key);
            public long Left(string key) => _waits.TryGetValue(key, out var w) ? Math.Max(0, w.Due - Clock) : 0;
            public bool IsWaiting => _waits.Count > 0;
            public void Stop(string key) => _waits.Remove(key);

            /// <summary>What is due until then happens now, in its order.</summary>
            protected void Hasten(long until)
            {
                for (int i = 0; i < 200 && !Over && _waits.Count > 0; i++)
                {
                    var next = _waits.Values.MinBy(w => (w.Due, w.Number));
                    if (next.Due > until) return;
                    next.Does();
                }
            }

            public virtual void End()
            {
                if (Over) return;
                Over = true;
                _waits.Clear();
                S.Forget(this);
            }
        }

        /// <summary>A skill: it starts, is held, sung, launched and ends. State: 0 start, 1 held, 2 sung, 3 launched, 4 and 5 what follows, 7 over.</summary>
        public sealed partial class SkillAct : Act
        {
            public long Target;
            public Spot Aim;
            public int State;
            public double Held; // how long it was held
            public long Started { get; init; } // by the clock of the client that uses it
            public long Seen { get; init; }    // and as the others have heard it
            public TinyMt Same { get; init; } = new(0); // the random numbers the clients draw as well
            public Blow? Blow { get; init; }   // of an enemy: how strong it is
            public bool Aside { get; init; }   // the clients do not know of the skill, so they have to hear of its effects
            public Spot? Kept { get; private set; } // where the target was when the enemy stopped turning to it
            public (Spot From, double Length, double Ends)? Rushed; // where an enemy has begun to rush, how far it goes and until when
            int _marks, _shots;
            (Spot From, double Pitch, long At)? _mark;
            long _turns;
            readonly Spot _from;
            public Spot From => _from;
            long _heldSince;
            // The client starts the next skill by its own clock, a little earlier or later than this one: what is due in this moment still happens.
            const int Near = 150, MostHaste = 1000;
            long _began;
            /// <summary>When the client that uses it has begun, 0 if the server began it.</summary>
            public long Told { get; init; }

            public SkillAct(Stage s, Figure owner, int tid, Lua.Table row, long target, Spot? aim, Lua.Table with) : base(s, owner, 1, tid, row, null, owner.Real.Uid)
            {
                (Target, Aim, Custom, _from) = (target, aim ?? owner.Spot, with, owner.Spot);
                if (owner.Real.Enemy is not null) return; // whom it goes for has been decided, see Fight.Enemies.cs
                double reach = Number("cast_distance");
                bool hostile = Number("cast_target_relation") == 1;
                // Without a target it is the one in front. Nobody hits what is far out of reach, whatever the client says.
                if (hostile && Target == 0) Target = s.InFront(owner, reach > 0 ? reach : 400)?.Uid ?? 0;
                if (reach > 0 && Target != 0 && s.Of(Target) is { } t && t != owner && t.Spot.Way(_from) > reach * 1.3 + 250) Target = 0;
                // Like new_skill of the client: without a chosen place it is where the target stands, and the own one for skills on oneself.
                Aim = aim ?? (Number("cast_target_require") != 3 ? s.Of(Target)?.Spot : null) ?? owner.Spot;
            }

            public bool Instant => Lua.True(Row["instant_skill"]) && Row["instant_skill"] is not 0L;

            public override void Begin()
            {
                _began = Clock;
                if (Told > 0 || Owner.Enemy is not null && !Aside) Owner.Began = (Told, Seen);
                if (!Instant)
                {
                    if (Owner.Using is { } before) { before.CatchUp(); before.Finish(3); }
                    Owner.Using = this;
                }
                S.Begins(this);
                if (!Yes("ignore_cast_acc")) Row["cast_time"] = Number("cast_time") * Quick;
                S.Note(() => $"Skill {Tid} of {Owner} on {Target}, times {string.Join('/', new[] { "cast_time", "charging_time", "sing_time", "launch_time", "combo_time", "ending_time" }.Select(Number))}");
                if (Number("class") == 0) S.Emit(Owner.Uid, 7, (long)Tid, It, Owner, S.Of(Target));
                S.Emit(Owner.Uid, 8, (long)Tid, It, Owner, S.Of(Target));
                // What its check notes of this moment, such as the points it will use up. Whether it may begin at all, the client has decided.
                if (Owner.IsPlayer) Call("OnSkillRequire", It, Owner);
                var around = S._starts;
                S._starts = this;
                bool goes = Phase(0, "SkillStart", () => S.Lasts(this));
                S._starts = around;
                S.Spent(this);
                if (Owner.IsPlayer && !Aside) S.F.RestTogether(Owner.Uid, Tid);
                if (goes && !Over) Then("cast_time", Pay);
            }

            bool _counted;
            /// <summary>Only now does the skill begin to rest, or it was broken off before that and is ready again.</summary>
            void Counted(bool full) { if (!_counted && (_counted = true) && Owner.IsPlayer && !Aside) S.F.Cooling.Filled(Owner.Uid, Tid, full); }

            /// <summary>What is left of a second when somebody casts (closure 1 of the client's process/base_skill).</summary>
            double Quick => (Owner.Real.IsPlayer ? S.F.WaitOf(Owner.Real.Uid) : 1) * Math.Max(0, 1 + S.F.Buffs.Sum(Owner.Real.Uid, CastTime));
            bool Yes(string name) => Row[name] is not (null or false or 0L);

            void Then(string time, Action next)
            {
                if (Number(time) is not (> 0 and var ms)) { next(); return; }
                Wait(ms, next, null, "phase");
            }

            /// <summary>
            /// Another skill begins, and what was due before still happens. The way from the client takes longer at one time than at another, so it can seem too early here
            /// by more than a moment: then its last hits were lost. How much of this skill the client has seen is certain, because it says when it has begun both.
            /// </summary>
            public void CatchUp(long next = 0)
            {
                long until = Clock + Near;
                if (next > 0 && Told > 0 && next - Told is > 0 and < 60_000 and var seen) until = Math.Clamp(_began + seen + Near, until, Clock + MostHaste);
                Hasten(until);
            }

            /// <summary>
            /// From here something flies off. The clients know what, but wait for the place (message 77, the number is the start of the skill and which one it is).
            /// </summary>
            public void Mark(Spot? off, double turn, double pitch)
            {
                var from = off is null ? Owner.Spot : Beside(Owner.Spot, off.X, off.Y, off.Z);
                from.W += turn;
                Mark(from, pitch);
            }
            public void Mark(Spot from, double pitch)
            {
                if (++_marks > 200) return;
                _mark = (from.Copy(), pitch, Clock);
                object?[] Told(long began) => [77L, Owner.Uid, (began << 8) + _marks, new Float4(from.X, from.Y, from.Z, from.W), pitch, Now];
                S.F.Say(Owner.Scene, Owner.Real.Uid, Told(Seen));
                if (Started != Seen) S.F.Send(Owner.Real.Uid, CloudriseReborn.World.ScriptFrame, Pickle.Pack(Told(Started))); // the player's own client knows it by its own clock
            }

            /// <summary>Something flies off from the last mark after a while: so far beside it, turned by so much or towards a place. The clients let the same one fly.</summary>
            public void Shoot(double after, int tid, Spot? off, double turn, double pitch, Spot? to, Lua.Table? with, Lua.Table? values)
            {
                if (_mark is not { } mark || S.Row(Owner.Real.Uid, "projectile", tid) is not { } row) { S.Tell(_mark is null ? $"{Program}: something flies off without a mark" : $"projectile {tid} has no row"); return; }
                row = row.Copy(true);
                foreach (var (key, value) in values?.Pairs() ?? []) row[key] = value;
                var from = off is null ? mark.From.Copy() : Ahead(mark.From, off.X, off.Y, off.Z);
                if (to is null) (from.W, pitch) = (from.W + turn, mark.Pitch + pitch);
                else (from.W, pitch) = (Math.Atan2(to.Y - from.Y, to.X - from.X) * 180 / Math.PI, Math.Atan2(to.Z - from.Z, from.Way(to)) * 180 / Math.PI);
                var shot = new ShotAct(S, Owner, tid, row, from, pitch, to, with, this, (Seen << 8) + ++_shots);
                S.Later(mark.At + after - Clock, shot.Begin);
            }

            /// <summary>
            /// An enemy keeps turning to its target from and to these times of a step. The clients turn it by themselves (process/base_skill, on_face_to_actor). Where the
            /// target is when it stops can count for what follows.
            /// </summary>
            void Turn(string step, double lasts)
            {
                if (Owner.Enemy is null || Row[step + "_face_to_target"] is not Lua.Table windows) return;
                bool keep = Row[step + "_save_face_end_distance"] is 1L;
                foreach (var (n, w) in windows.Pairs())
                {
                    double from = In(w, 1), to = Math.Min(In(w, 2), lasts);
                    if (to <= from) continue;
                    long ends = Clock + (long)to;
                    _turns = Math.Max(_turns, ends);
                    void Go()
                    {
                        if (S.Of(Target) is not { IsGone: false } target) return;
                        Owner.LookAt(target.Spot);
                        if (Clock + 20 < ends) Wait(Math.Min(100, ends - Clock), (Action)Go, null, "turn"); else if (keep) Kept = target.Spot.Copy();
                    }
                    Wait(Math.Max(1, from), (Action)Go, null, "turn " + step + n);
                }
            }

            /// <summary>One step. False if it is over after that.</summary>
            bool Phase(int state, string name, Action? usual = null)
            {
                State = state;
                S.Ask(Owner, 1, Tid, "Before" + name, this, It, Owner, S.Of(Target), Aim);
                if (Over) return false;
                bool plain = Says("On" + name, this, It, Owner);
                if (Over) return false;
                if (plain) usual?.Invoke();
                if (Over) return false;
                S.Ask(Owner, 1, Tid, "After" + name, this, It, Owner, S.Of(Target), Aim);
                if (Over) return false;
                S.Emit(Owner.Uid, 37, (long)state, (long)Tid);
                return !Over;
            }

            void Pay()
            {
                S.Pay(Owner.Real, Row);
                Counted(true);
                if (!Phase(1, "ChargeStart")) return;
                double hold = Number("charging_time");
                if (hold == 0) { Sing(); return; }
                _heldSince = Clock;
                Wait(hold > 0 ? hold : 60_000, (Action)Release, null, "phase");
            }

            /// <summary>The player lets go of it, or it has been held for long enough.</summary>
            public void Release()
            {
                if (_heldSince == 0 || State != 1 || Over) return;
                Held = Clock - _heldSince;
                _heldSince = 0;
                Row["charged_time"] = Held;
                Stop("phase");
                Sing();
            }

            void Sing()
            {
                if (!Phase(2, "SingStart")) return;
                Turn("sing", Number("sing_time"));
                Then("sing_time", Launch);
            }

            void Launch()
            {
                if (_turns >= Clock - Near && S.Of(Target) is { IsGone: false } target) Owner.LookAt(target.Spot);
                if (Yes("is_channeling") && !Yes("ignore_cast_acc")) Row["launch_time"] = Number("launch_time") * Quick;
                Turn("launch", Number("launch_time"));
                if (!Phase(3, "LaunchStart", Usual)) return;
                Then("launch_time", () => { if (Phase(4, "ComboStart")) Then("combo_time", () => { if (Phase(5, "EndingStart")) Then("ending_time", () => Finish(1)); }); });
                if (Owner.Enemy is not null && Blow is { Stays: false } && Lua.True(Row["tracking"]) && Number("tracking_speed") > 0) Track(null);
            }

            /// <summary>
            /// An enemy runs after its target while the skill lasts, so fast and until it is so near (tracking_speed, tracking_distance). Then its program goes on with
            /// OnTrackingReach. The original server alone does this, the clients only see where it goes. Effects that spare the target and that nobody starts by the clock
            /// (ie_time below 0) meet those it passes on its way.
            /// </summary>
            void Track(Spot? aimed)
            {
                if (Over || State != 3 || Owner.Enemy is not { Dead: false } e || S.Of(Target) is not { IsGone: false } target) return;
                double near = Math.Max(0, Number("tracking_distance")), left = Owner.Spot.Way(target.Spot) - near;
                if (left <= 40)
                {
                    S.F.Slide(e, Owner.Spot.At(e.Map), 1);
                    Says("OnTrackingReach", this, It, Owner);
                    return;
                }
                if (aimed is null || aimed.Way(target.Spot) > 50)
                {
                    aimed = target.Spot.Copy();
                    double part = left / (left + near);
                    var to = new Place(e.Map, e.Npc.X + (aimed.X - e.Npc.X) * part, e.Npc.Y + (aimed.Y - e.Npc.Y) * part, e.Npc.Z + (aimed.Z - e.Npc.Z) * part, Math.Atan2(aimed.Y - e.Npc.Y, aimed.X - e.Npc.X) * 180 / Math.PI);
                    S.F.Slide(e, to, (int)Math.Clamp(left / Number("tracking_speed") * 1000, 50, 20_000));
                }
                for (long i = 1; (Row["ie_id"] as Lua.Table)?[i] is { } id; i++)
                    if (Lua.Number(id) is long and > 0 and var effect && In(Row["ie_exclude_actor"], i) == 1 && In(Row["ie_time"], i) < 0) S.Launch(Owner, (int)effect, target, Aim, null, null, this, target, seen: true);
                Wait(150, () => Track(aimed), null, "track");
            }

            /// <summary>
            /// Skills whose only effect waits for somebody to start it (ie_time below 0) although no program of the client does. The original server must have done it. Without it the great heal of the
            /// Bard for everybody would do nothing at all.
            /// </summary>
            static readonly HashSet<int> StartedByServer = [1043062];

            /// <summary>What the table says: which effects start when, and which of them again and again. Below 0 or without a time only the program starts it.</summary>
            void Usual()
            {
                for (long i = 1; (Row["ie_id"] as Lua.Table)?[i] is { } id; i++)
                {
                    if (Lua.Number(id) is not long effect || effect <= 0 || Lua.Number((Row["ie_time"] as Lua.Table)?[i]) is not { } when) continue;
                    double ms = Lua.Real(when) * (Flag("ie_first_launch_time_acc", i) ? Quick : 1);
                    if (ms < 0 && !StartedByServer.Contains(Tid)) continue;
                    long at = i;
                    if (ms > 0) Wait(ms, () => Fire(at, (int)effect), null, "usual" + i); else Fire(i, (int)effect);
                    if (Over) return;
                }
            }

            void Fire(long i, int effect)
            {
                var spared = In(Row["ie_exclude_actor"], i) switch { 1 => S.Of(Target), 2 => Owner, _ => null };
                S.Launch(Owner, effect, S.Of(Target), Aim, null, null, this, spared, seen: Aside);
                if (In(Row["ie_interval"], i) is > 0 and var pause) Again(effect, pause * (Flag("ie_interval_acc", i) ? Quick : 1), In(Row["ie_max_launch_times"], i), 1, "usual" + i, spared);
            }

            void Again(int effect, double pause, double most, int times, string key, Figure? spared) => Wait(Math.Max(50, pause), () =>
            {
                if (State != 3 || most > 0 && times >= most) return;
                S.Launch(Owner, effect, S.Of(Target), Aim, null, null, this, spared, seen: Aside);
                Again(effect, pause, most, times + 1, key, spared);
            }, null, key);

            /// <summary>1: it has taken its course. 3: something else has come in between.</summary>
            public void Finish(int how)
            {
                if (Over || State == 7) return;
                State = 7;
                if (Owner.Enemy is { Busy: > 0 } busy) { if (busy.NextAct == busy.Busy) busy.NextAct = Environment.TickCount64 + 200; busy.Busy = 0; }
                Counted(false);
                S.Ask(Owner, 1, Tid, "BeforeSkillEnd", this, It, Owner, S.Of(Target), Aim, (long)how);
                Says("OnSkillEnd", this, It, Owner, (long)how);
                S.Ask(Owner, 1, Tid, "AfterSkillEnd", this, It, Owner, S.Of(Target), Aim, (long)how);
                S.Emit(Owner.Uid, 37, 7L, (long)Tid, (long)how);
                S.Emit(Owner.Uid, 40, It, (long)how);
                End();
            }

            public override void End()
            {
                if (Owner.Using == this) Owner.Using = null;
                base.End();
            }
        }

        /// <summary>An effect: it flies to its place, finds out whom it hits, and hits them.</summary>
        public sealed class EffectAct : Act
        {
            public Figure? Target;
            public Figure? Brought; // the thing it has put on the ground or whom it has called, for its program
            public Spot At;
            public Figure? Spared { get; init; }
            /// <summary>Where it starts, and whom its program calls the owner: whoever carries the buff it comes from. Owner is whose doing it is, whose strength and friends count.</summary>
            public readonly Figure Front;
            public readonly Lua.Table Hit = new(); // those it has hit
            bool _done;
            double _each = 1;

            public EffectAct(Stage s, Figure by, int tid, Lua.Table row, Figure? target, Spot? at, Lua.Table? custom, Act? source, Figure? front = null) : base(s, by, 0, tid, row, source, by.Real.Uid)
            {
                Front = front ?? by;
                bool own = (Number("target_require") == 3 || Number("target_relation") == 5 && Number("target_require") != 1) && !(OnlyHere.Contains(tid) && target is not null);
                Target = own ? Front : target;
                // The place counts only for effects that are meant for one. For the others the original asks where the target is when they hit, see Reach.
                At = (by.Real.Enemy is not null && Number("target_require") != 1 ? null : at?.Copy()) ?? (Target ?? Front).Spot.Copy();
                if (custom is not null) Custom = custom;
            }

            /// <summary>
            /// How long it flies, in milliseconds (OnEffectStart in combat/default/instant_effect_default): from a point beside whoever sends it off, turned with him, to its target or place. Below 0
            /// the speed is the time itself.
            /// </summary>
            public double FlightTime()
            {
                double speed = Number("fly_speed");
                if (speed <= 0) return -speed;
                var from = Front.Spot;
                var to = Number("target_require") == 1 && Number("range_type") > 1 ? At : Target?.Spot ?? At; // what is meant for a place flies there
                double x = 0, y = 0, z = 0;
                if (Row["fly_gfx_params"] is Lua.Table offsets)
                    for (long i = 1; offsets[i] is { } key && offsets[i + 1] is { } value; i += 2)
                    {
                        if (Lua.Number(value) is not { } n) continue;
                        switch (key)
                        {
                            case 10L: x = Lua.Real(n); break;
                            case 11L: y = Lua.Real(n); break;
                            case 12L: z = Lua.Real(n); break;
                        }
                    }
                var (sin, cos) = Math.SinCos(from.W * Math.PI / 180);
                double dx = to.X - (from.X + x * cos - y * sin);
                double dy = to.Y - (from.Y + x * sin + y * cos);
                double dz = to.Z - (from.Z + z);
                return Math.Ceiling(Math.Sqrt(dx * dx + dy * dy + dz * dz) / speed * 1000);
            }

            /// <summary>It only hits who was there when it left: not the same player on another map, and not an enemy who has come back since.</summary>
            void InFlight(double ms)
            {
                int scene = Owner.Scene;
                long visit = Owner.Real.Visit;
                var source = Owner.Real.Enemy;
                long? sourceLife = source?.Life;
                var target = Target;
                long? targetVisit = target?.Real.Visit;
                var enemy = target?.Enemy;
                long? deaths = enemy?.Deaths;
                S.F.FlightStartedForTest?.Invoke(Tid);
                Wait(ms, () =>
                {
                    if (Owner.Scene != scene || Owner.Real.Visit != visit || Owner.Real.Enemy != source || source?.Life != sourceLife
                        || target?.Real.Visit != targetVisit
                        || target is not null && target.Scene != scene || target?.Enemy != enemy || enemy?.Deaths != deaths) return;
                    Strike();
                }, null, null);
            }

            // Whose passives watch it: those interested in the skill or buff it comes from.
            public Act Root => Source is EffectAct e ? e.Root : Source ?? this;
            /// <summary>It comes from the place itself, not from anybody there.</summary>
            public bool OfPlace => Root is BuffAct { Tid: var buff } && IsOfPlace(buff);
            void Ask(string function, params object?[] a) => S.Ask(Owner.Real, Root.Kind == 2 ? 2 : 1, Root.Tid, function, a);

            public override void Begin()
            {
                Ask("BeforeEffectStart", this, It, Owner, Target, At);
                bool plain = !Over && Says("OnEffectStart", this, It, Front, Target, At);
                if (Over) return;
                if (plain)
                {
                    if (FlightTime() is > 0 and var ms) InFlight(ms); else Strike();
                }
                if (Over) return;
                Ask("AfterEffectStart", this, It, Owner, Target, At);
                if (!Over && !IsWaiting) Idle();
            }

            protected override void Idle()
            {
                Says("OnEffectEnd", this, It, Front, Hit);
                End();
            }

            /// <summary>It is where it should be. Only once.</summary>
            public void Strike()
            {
                if (_done || Over) return;
                _done = true;
                var hit = Hit;
                var results = new Lua.Table();
                bool place = Number("range_type") <= 1 && Number("target_require") == 1; // meant for a place and not for anybody
                if (place) S.Add(this, Owner, null);
                var reached = place ? [] : S.Reach(this);
                _each = S.F.Each(Owner.Real.Enemy, (int)Number("shared_damage_min"), Root is SkillAct { Blow.Attack.Shared: true }, reached.Count);
                foreach (var target in reached)
                {
                    Says("OnEffectHit", this, It, Front, target, (long)hit.Length + 1);
                    if (Over) return;
                    if (target.Dummy is not null && Owner.Real.Enemy is not null) { hit.Add(target); continue; } // a thing has no health
                    if (Count(target) is not { } result) continue;
                    hit.Add(target);
                    results[target.Uid] = result;
                }
                S.Note(() => $"  effect {Tid} of {Root.Program[7..]} hits {hit.Length}: {string.Join(", ", results.Pairs().Select(r => (Lua.Table)r.Value).Select(r => $"{r["target"]} {Lua.Show(r["hp"])}{(Lua.True(r["is_cri"]) ? "!" : "")}{(r["mp"] is 0L ? "" : " qi " + Lua.Show(r["mp"]))}{(r["kp"] is 0L ? "" : " points " + Lua.Show(r["kp"]))}"))}");
                if (hit.Length > 0)
                {
                    Ask("BeforeEffectAfterHit", this, It, Owner, hit, results);
                    if (Says("OnEffectAfterHit", this, It, Front, hit, results)) Recover(hit.Length, results);
                    Ask("AfterEffectAfterHit", this, It, Owner, hit, results);
                }
                S.Achieves(this, results);
                S.Emit(Owner.Real.Uid, 20, (long)Tid, It, hit);
            }

            /// <summary>A few effects give back qi or points when they hit (resource_recover_ in their rows, combat/default/instant_effect_default): for each hit or once, for all or only critical ones.</summary>
            void Recover(double hits, Lua.Table results)
            {
                int property = Number("resource_recover_type") switch { 4 => Resources.OfQi, 5 => Resources.OfPoints, 6 => Resources.OfPoints2, 8 => Resources.OfPoints3, _ => 0 };
                double gain = Number("resource_recover_value");
                if (property == 0 || gain == 0 || S.F.PurseOf(Owner.Real.Uid) is not { } own) return;
                if (Row["resource_recover_cri_only"] is true or 1L) hits = results.Pairs().Count(x => Lua.True((x.Value as Lua.Table)?["is_cri"]));
                if (hits <= 0) return;
                double was = own.Has(property);
                own.Put(property, was + gain * (Row["resource_recover_multi"] is true or 1L ? hits : 1));
                S.Told(Owner.Real, own, property, was);
            }

            // A skill or buff can be stronger as a whole, and a buff counts once for each stack.
            double Factor()
            {
                double r = Source is { Kind: 1 or 2 } && Lua.Number(Source.Row["damage_ratio"]) is { } own && Lua.Real(own) is > 0 and var ratio ? ratio : 1;
                return Source is BuffAct b && !Lua.True(b.Row["cannot_overlap"]) ? r * Math.Max(1, b.Buff.Stack) : r;
            }

            /// <summary>
            /// How strong an effect of an enemy is besides its own share. The hits of a skill together have the strength it was given (<see cref="Combat.Attack"/>). What only a
            /// program starts counts as its row says, but one of them alone does not kill.
            /// </summary>
            double Strength()
            {
                if (Owner.Real.Enemy is { Npc.Foe: > 0 }) return Root is SkillAct { Blow: { } step } ? step.Part : 1;
                if (Root is not SkillAct { Blow: { } blow } act) return Math.Min(1, 3.5 / Math.Max(0.01, Number("ratio1")));
                if (Source is SkillAct && Combat.HitsOf(act.Tid)?.Hits.Any(h => h.Id == Tid) == true) return blow.Attack.Strength;
                return blow.Part * Math.Min(1, 3.5 / Math.Max(0.01, Number("ratio1")));
            }

            int _shaken;

            /// <summary>The effect on one of them. Null if there is none.</summary>
            Lua.Table? Count(Figure target)
            {
                bool lies = target.IsGone;
                if (lies && !(target.IsPlayer && ((int)Number("target_type") & Lying) != 0)) return null;
                var by = Owner.Real;
                var r = new Lua.Table
                {
                    ["target"] = target, ["effect"] = It, ["attacker"] = Owner, ["uid"] = target.Uid, ["hp"] = 0L, ["mp"] = 0L, ["kp"] = 0L, ["kp2"] = 0L, ["kp3"] = 0L, ["shield"] = 0L, ["extra_hp"] = 0L, ["hp_over"] = 0L, ["endure_bar"] = 0L, ["add_shield"] = 0L, ["counter_tid"] = 0L,
                    ["is_cri"] = false, ["is_con"] = false, ["is_miss"] = false, ["is_immune"] = false, ["shield_absorb"] = new Lua.Table(),
                };
                S.Emit(by.Uid, 10, r);
                S.Emit(target.Uid, 11, r);
                // In a lesson a blow counts even if he is protected from it, that is what he learns there
                if (by.Enemy is { } striker && target.IsPlayer && Row["IFF"] is 1L && Number("effect_type") is >= 1 and <= 4) S.F.Learnt?.Invoke(striker, Lessons.Guard);
                if (Row["IFF"] is 1L && by.Uid != target.Uid && S.F.Shrugs(target.Uid, by.Uid, Root.Tid, Tid, Root.Kind == 2, Root == this ? 1 : (int)SourceKind(Root))) { r["is_immune"] = true; return r; }
                int type = (int)Number("effect_type"), resource = (int)Number("resource"), property = (int)Number("property1");
                double basic = Number("basic_value"), ratio = Number("ratio1"), factor = Factor();
                // A share of the most qi or points somebody can have
                double limit = property is 13 or 14 or 305 or 1011 && S.F.PurseOf(target.Uid) is { } purse ? Resources.ShareOf(property, ratio) * purse.Most(resource is 5 or 6 or 8 ? Resources.OfPoints : Resources.OfQi) : 0;
                string what = resource switch { 4 => "mp", 5 => "kp", 6 => "kp2", 8 => "kp3", 10 => "endure_bar", 11 => "anger_bar", 12 => "add_shield", 13 => "extra_mp", 14 => "extra_hp", _ => "hp" };
                var enemy = S.F._enemies.GetValueOrDefault(target.Uid);
                bool foe = enemy is null && S.F.Foes(by.Uid, target.Uid); // in a duel, for which some effects have their own ratio
                // How much it breaks of a golden shell: the time of the attack, 1000 ms count 100 (module/skill_tips), and a share on top. Among many each gets less.
                if (enemy is { MostShell: > 0, ShellBroken: false }) r["endure_bar"] = -(Number("extra_endure_compute_time") * 0.1 + Number("endure_cost") * 10);
                // A boss that has run into something loses a part of its own
                if (resource == 10 && property == ShellOfTarget && enemy is { MostShell: > 0, ShellBroken: false } && by.Enemy is not null) r["endure_bar"] = (type == 4 ? -1 : 1) * ratio * enemy.MostShell;
                var how = new Stroke(type, (int)Number("forced_state"), Number("range_type") > 1);
                var might = by.IsPlayer ? S.F.MightOf(by.Uid).For(Number) : null;
                bool harms = Row["IFF"] is 1L && by.Uid != target.Uid && (enemy is not null || foe || by.Enemy is not null), focused = !harms || S.F.Focused(might, target.Uid, how);
                r["is_con"] = focused;
                if (type is >= 1 and <= 4 && by.Enemy is { } attacker)
                {
                    // The amounts in the rows are for enemies of long ago. A program that puts in one of its own has asked how strong somebody else is.
                    double told = basic == (Lua.Number(S.Library.Row("effect", Tid)?["basic_value"]) is { } usual ? Lua.Real(usual) : 0) ? 0 : basic;
                    if (enemy is null && resource is 0 or 1 && (ratio > 0 || told > 0))
                    {
                        double each = factor * _each * S.F.Share(by.Uid, Root.Tid, Tid), part = property == 0 && told > 0 ? 0 : ratio * each; // without a property the share is of nothing: all but one point of his health
                        var (damage, critical) = property == HealthOfTarget && ratio > 0 ? (S.F.PartOf(target.Uid, part, type == 4), false) : S.F.BlowBy(attacker, target.Uid, part * Strength(), property, how, focused, told * each);
                        (r["hp"], r["is_cri"]) = (-damage, critical);
                    }
                }
                else if (type is >= 1 and <= 4 && OfPlace && target.IsPlayer && resource is 0 or 1) r["hp"] = property == HealthOfTarget ? -S.F.PartOf(target.Uid, ratio * factor, type == 4) : 0;
                else if (type is >= 1 and <= 4 && (enemy is not null || foe) && resource is 0 or 1)
                {
                    // Up to two shares, each of a property. All kinds of attack are the same here, for the others see Of.
                    double mean = basic;
                    var strong = foe ? might! with { Attack = might.OnPlayers } : might!;
                    double Share(int n) => foe && Number("pvpratio" + n) is > 0 and var special ? special : Number("ratio" + n);
                    foreach (var (of, share) in new[] { (property, Share(1)), ((int)Number("property2"), Number("property2") > 0 ? Share(2) : 0) })
                        mean += (of is 11 or 117 or 120 or 506 or 510 ? S.F.Of(of, strong, by.Uid, target.Uid) : of == HealthOfTarget ? enemy?.MaxHp ?? S.F.StatsOf(target.Uid).Health : strong.Attack) * Math.Max(0, share);
                    mean *= factor * _each;
                    if (mean > 0)
                    {
                        // A share of the health of whom it hits is meant as it is said: the whole of it is the end of an ordinary enemy.
                        if (property == HealthOfTarget && type == 1) how = how with { Kind = 4 };
                        var (damage, critical) = enemy is not null ? S.F.Blow(enemy, might!, mean, how, focused, by.Real.Uid) : S.F.BlowOn(target.Uid, might!, mean, how, focused);
                        (r["hp"], r["is_cri"]) = (-damage, critical);
                    }
                }
                else if (type is 5 or 9 or 10 && enemy is null && !foe)
                {
                    double amount = (basic + (limit != 0 ? limit : S.F.Of(property, might, by.Uid, target.Uid) * ratio)) * factor;
                    if (Number("property2") is > 0 and var second) amount += S.F.Of((int)second, might, by.Uid, target.Uid) * Number("ratio2") * factor;
                    // Healing and shields can be critical as well, qi and points cannot
                    if (type == 5 && resource is 0 or 1 or 12 && might is not null && !how.Never && (how.Always || Random.Shared.NextDouble() < might.Critical)) (amount, r["is_cri"]) = (amount * (1 + might.CriticalHealing), true);
                    // What makes healing stronger counts for the shields of a healer too (type 5 and 10). A share of the health (9) stays what it is.
                    if (type != 9 && resource == 12) amount *= S.F.Buffs.HealingOf(by.Uid) * S.F.Buffs.HealedOf(target.Uid);
                    r[what] = Resources.Given(resource) != 0 ? amount : Math.Round(amount);
                }
                // A puppet takes over what would have hit its master
                else if (type is >= 1 and <= 4 && resource is 0 or 1 && target.Dummy is { Stands: true }) r["hp"] = -Math.Round(basic * factor);
                // What a skill takes from the player itself
                else if (type == 4 && enemy is null && Resources.Given(resource) != 0) r[what] = -(basic + limit) * factor;
                Ask("BeforeEffectBeforeCount", It, Owner, target, r);
                bool plain = Says("OnEffectBeforeCount", It, Front, target, r);
                // More for somebody who has a buff of one's own (change_value_on_target_buff)
                if (plain && Number("change_value_on_target_buff") is > 0 and var sign && Number("value_rat_on_target_buff") is not 0 and var extra && S.F.Buffs.Find(target.Uid, (int)sign, by.Uid) is not null && Lua.Number(r["hp"]) is { } blow)
                    r["hp"] = Lua.Real(blow) * (1 + extra);
                Ask("AfterEffectBeforeCount", It, Owner, target, r);
                foreach (int told in (int[])[12, 14]) { S.Emit(by.Uid, told, r); S.Emit(target.Uid, told + 1, r); }
                if (target.IsGone) return lies ? r : null; // it finds the fallen, but gives and takes nothing
                // Only the first of those it hits flinch.
                var jolt = focused && Row["IFF"] is 1L && Number("heavy_hit") is > 0 and var ms && (Number("max_heavy_hitted") is var most && most <= 0 || _shaken < most) ? S.F.Shake(target.Uid, new((int)ms, Combat.Jolt.From(Number("hit_angle")))) : null;
                if (jolt is not null) { _shaken++; r["heavy_hit_time"] = (long)jolt.Time; }
                bool stops = focused && S.Counters(this, target, r);
                S.Apply(this, by, target, enemy, r, jolt);
                if (stops && !target.IsGone) S.Countered(by, target);
                if (foe && !S.F.Foes(by.Uid, target.Uid)) return r; // that has ended the duel
                if (Row["IFF"] is 1L && Number("action_state") is > 0 and var state && !target.IsGone && focused)
                    S.F.Topple(target.Uid, SeatOf(by, this), (int)state, n => Lua.Number((Row["action_state_params"] as Lua.Table)?[(long)n]) is { } v ? Lua.Real(v) : 0);
                if (focused) S.Add(this, by, target);
                S.Emit(by.Uid, 18, r);
                S.Emit(target.Uid, 19, r);
                return r;
            }
        }

        public sealed class BuffAct : Act
        {
            public Buffs.Active Buff;
            public BuffAct(Stage s, Figure owner, Buffs.Active b) : base(s, owner, 2, b.Tid, s.Row(b.From, "buff", b.Tid)!.Copy(true), null, b.From)
            {
                Buff = b;
                (Custom, s._along) = (s._along ?? (b.Values is { } values ? From(values) : Custom), null);
            }
            public Figure? Giver => S.Of(Buff.From);

            void Step(string name, params object?[] more) => Step(name, null, more);
            void Step(string name, Action? usual, object?[] more)
            {
                if (Over) return;
                if (Giver is { } before) S.Ask(before, 2, Tid, "Before" + name, [this, It, Owner, Giver, .. more]);
                if (Over) return;
                bool plain = Says("On" + name, [this, It, Owner, Giver, .. more]);
                if (plain && !Over) usual?.Invoke();
                if (!Over && Giver is { } after) S.Ask(after, 2, Tid, "After" + name, [this, It, Owner, Giver, .. more]);
            }

            /// <summary>What its row says: effects that come again and again, and when it ends early. The properties it changes are counted in <see cref="Buffs"/>.</summary>
            void Usual()
            {
                long now = Clock;
                foreach (var (key, id) in (Row["duration_effect"] as Lua.Table)?.Pairs().ToArray() ?? [])
                    if (key is long n && Lua.Number(id) is long and > 0 and var effect && !Over) Beat((int)effect, now + (long)Math.Max(0, In(Row["duration_effect_first"], n) * (Flag("duration_effect_first_acc", n) ? Quick : 1)), n);
                bool Is(string name) => Row[name] is true or 1L;
                void Off() => S.F.Buffs.Alter(Owner.Uid, Buff.Uid, stack: 0);
                if (Is("attack_clean")) S.Listen(this, Owner.Uid, 19, (Lua.Native)(a => { if (V(a, 4) is Lua.Table r && Lua.Number(r["hp"]) is { } hp && Lua.Real(hp) < 0) Off(); return Lua.None; }), null, "default");
                if (Is("master_leave_fight_clean")) S.Listen(this, Buff.From, 90 + 253, (Lua.Native)(a => { if (V(a, 5) is false) Off(); return Lua.None; }), null, "default");
            }

            /// <summary>With the haste of the one who gave it some come sooner and so more often, as long as it lasts.</summary>
            double Quick => Giver is { Real: { IsPlayer: true } by } ? S.F.WaitOf(by.Uid) : 1;

            void Beat(int effect, long due, long n)
            {
                void Now()
                {
                    if (Giver is not { } by) return;
                    S.Launch(by, effect, Owner, null, null, null, this);
                    if (!Over && In(Row["duration_effect_interval"], n) * (Flag("duration_effect_interval_acc", n) ? Quick : 1) is > 0 and var every) Beat(effect, due + (long)Math.Max(100, every), n);
                }
                if (due > Clock) Wait(due - Clock, (Action)Now, null, "beat" + n); else Now();
            }

            public override void Begin()
            {
                // Which one, how many, from whom, whether it stays, until when and how long (combat/process/base_buff)
                S.Emit(Owner.Uid, 29, Buff.Uid, (long)Tid, (long)Buff.Stack, Buff.From, Buff.Fixed, Buff.Ends, (long)Buff.Time);
                S.Emit(Owner.Uid, 33, Buff.Uid, (long)Tid, 0L, (long)Buff.Stack, Buff.From);
                Step("BuffStart", Usual, []);
                Step("StackNumChanged", 0L, (long)Buff.Stack); // the client counts the first ones as well, from none (combat/module/buff, new_buff)
            }

            public void Stacked(int was, int now)
            {
                Step("StackNumChanged", (long)was, (long)now);
                if (!Over) S.Emit(Owner.Uid, 33, Buff.Uid, (long)Tid, (long)was, (long)now, Buff.From);
            }

            public void Timed(Buffs.Active was, Buffs.Active now) => Step("TimeChanged", was.Ends, now.Ends, (long)now.Time);

            public void Finish(int why)
            {
                if (Over) return;
                Says("OnBuffSaveBeforeEnd", this, It, Owner, (long)why); // some only tidy up here
                Step("StackNumChanged", (long)Buff.Stack, 0L);
                S.Emit(Owner.Uid, 33, Buff.Uid, (long)Tid, (long)Buff.Stack, 0L, Buff.From);
                S.Emit(Owner.Uid, 31, Buff.Uid, (long)Tid, (long)Buff.Stack, Buff.From);
                Step("BuffEnd", (long)why);
                S.Emit(Owner.Uid, 32, Buff.Uid, (long)Tid);
                End();
            }
        }

        public sealed class PassiveAct : Act
        {
            readonly HashSet<long> _skills, _buffs;
            /// <summary>Which other passive has taught it. It is gone with that one.</summary>
            public PassiveAct? Teacher;
            public PassiveAct(Stage s, Figure owner, int tid) : base(s, owner, 4, tid, s.Row(owner.Uid, "passive", tid)?.Copy(true) ?? new Lua.Table { ["ID"] = (long)tid, ["custom_params"] = new Lua.Table() }, null, owner.Uid)
            {
                static HashSet<long> Ids(object? list) => [.. (list as Lua.Table)?.Pairs().Select(p => p.Value).Select(Lua.Number).OfType<long>() ?? []];
                (_skills, _buffs) = (Ids(Row["interested_skills"]), Ids(Row["interested_buffs"]));
            }

            public bool Watches(int kind, int tid) => (kind == 1 ? _skills : _buffs).Contains(tid);
            public override void Begin() { if (Says("OnPassiveSkillStart", this, It, Owner, 1L) && !Over) Usual(); }
            public override void End()
            {
                if (Over) return;
                Says("OnPassiveSkillEnd", this, It, Owner, 1L);
                base.End();
            }

            /// <summary>What its row changes: values of skills, effects and buffs, and parameters of the programs. Properties of the character are counted without this, see <see cref="Perks"/>.</summary>
            void Usual()
            {
                for (int i = 1; i <= 7; i++)
                {
                    int prop = Row["imp_type" + i] switch { "skill" => 1387, "ie" => 1391, "buff" => 1389, "dummy" => 1390, "projectile" => 1393, _ => 0 };
                    if (prop == 0 || Lua.Number(Row["imp_id" + i]) is not long id || Row["imp_prop" + i] is not string field) continue;
                    int how = Row["imp_func" + i] switch { "abs" => 0, "per" => 1, "ex_rat" => 6, _ => 2 };
                    var value = how == 2 && Row["imp_val_str" + i] is string { Length: > 0 } text ? text : Row["imp_val" + i];
                    if (value is null) continue;
                    S.Change(this, Owner.Uid, "imp" + i, how, prop, field == "cost_point_value" ? [id, field, 1L] : [id, field], value);
                }
                for (long i = 1; (Row["modify_skill_id"] as Lua.Table)?[i] is { } skill; i++)
                    if (Lua.Number(skill) is long and > 0 and var id && (Row["modify_param"] as Lua.Table)?[i] is { } name && name is not "" && (Row["modify_value"] as Lua.Table)?[i] is { } value)
                        S.Change(this, Owner.Uid, "modify" + i, 2, 1387, [id, "custom_params", name], value);
            }
        }
    }
}
