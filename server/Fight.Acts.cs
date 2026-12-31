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
            /// <summary>1 a skill, 2 a buff, 3 a thing put somewhere, 4 a passive, 0 an effect.</summary>
            public readonly int Kind;
            public readonly string Program;
            public readonly Lua.Table Row;
            public readonly Act? Source;
            public Lua.Table Custom = new();
            public long Belonger; // the player whose doing it is
            public bool Over;
            public Thing It { get; protected init; }
            readonly Dictionary<string, object> _timers = [];
            int _count;

            protected Act(Stage s, Figure owner, int kind, int tid, Lua.Table row, Act? source, long belonger) : base(s)
            {
                (Owner, Kind, Tid, Row, Source, Belonger, Uid) = (owner, kind, tid, row, source, belonger, ++s._lastAct);
                Program = $"combat/{(kind switch { 1 => "skill", 2 => "buff", 3 => "dummy", 4 => "passive", _ => "effect" })}/{tid}";
                It = new Item(s, this);
            }

            public abstract void Begin();
            /// <summary>Nothing is left that it waits for.</summary>
            protected virtual void Idle() { }

            protected double Number(string name) => Lua.Number(Row[name]) switch { long n => n, double d => d, _ => 0 };
            protected static double In(object? list, long at) => Lua.Number((list as Lua.Table)?[at]) switch { long n => n, double d => d, _ => 0 };

            /// <summary>Calls a function, or the one with this name in its program.</summary>
            public object?[] Call(object? does, params object?[] a)
            {
                if (does is string name) does = S.World(Program)?[name];
                return does is Lua.Function or Lua.Native ? S.Call(does, Program, a) : Lua.None;
            }

            /// <summary>Its program has a word. False if it wants that the usual thing does not follow.</summary>
            public bool Says(string function, params object?[] a) => Call(function, a) is not [false, ..];

            /// <summary>Goes on later. A second wait with the same key takes the place of the first.</summary>
            public void Wait(double ms, object does, object? with, string? key)
            {
                key ??= "#" + ++_count;
                var token = _timers[key] = new object();
                S.Later(ms, () =>
                {
                    if (Over || _timers.GetValueOrDefault(key) != token) return;
                    _timers.Remove(key);
                    if (does is Action own) own(); else Call(does, this, with);
                    if (!Over && _timers.Count == 0) Idle();
                });
            }
            public bool Waits(string key) => _timers.ContainsKey(key);
            public bool IsWaiting => _timers.Count > 0;
            public void Stop(string key) => _timers.Remove(key);

            public virtual void End()
            {
                if (Over) return;
                Over = true;
                _timers.Clear();
                S.Forget(this);
            }
        }

        /// <summary>A skill: it starts, is held, sung, launched and ends. State: 0 start, 1 held, 2 sung, 3 launched, 4 and 5 what follows, 7 over.</summary>
        public sealed class SkillAct : Act
        {
            public long Target;
            public Spot Aim;
            public int State;
            public double Held; // how long it was held
            public long Started { get; init; } // by the clock of the client that uses it
            int _marks;
            readonly Spot _from;
            long _heldSince;
            // What comes next and when. The client starts the next skill by its own clock, a little earlier or later than this one: what is due in this moment still happens.
            (long At, Action Does)? _next;
            readonly List<(long At, long Number, int Effect)> _open = [];

            public SkillAct(Stage s, Figure owner, int tid, Lua.Table row, long target, Spot? aim, Lua.Table with) : base(s, owner, 1, tid, row, null, owner.Real.Uid)
            {
                (Target, Custom, _from) = (target, with, owner.Spot);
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
                if (!Instant)
                {
                    if (Owner.Using is { } before) { before.CatchUp(); before.Finish(3); }
                    Owner.Using = this;
                }
                if (!Lua.True(Row["ignore_cast_acc"]) && Number("cast_time") is > 0 and var duration)
                {
                    double factor = Owner.Real.IsPlayer ? S.CastFactor(Owner.Real.Uid) : 1;
                    Row["cast_time"] = duration * factor * Math.Max(0, 1 + S.F.Buffs.Sum(Owner.Real.Uid, CastTime));
                }
                S.Note(() => $"Skill {Tid} of {Owner} on {Target}, times {string.Join('/', new[] { "cast_time", "charging_time", "sing_time", "launch_time", "combo_time", "ending_time" }.Select(Number))}");
                S.Emit(Owner.Uid, 7, (long)Tid, Row["class"], Owner, S.Of(Target));
                S.Emit(Owner.Uid, 8, (long)Tid, Row["class"], Owner, S.Of(Target));
                if (Phase(0, "SkillStart")) Then("cast_time", Pay);
            }

            void Then(string time, Action next)
            {
                if (Number(time) is not (> 0 and var ms)) { next(); return; }
                _next = (Clock + (long)Math.Ceiling(ms), next);
                Wait(ms, () => { _next = null; next(); }, null, "phase");
            }

            long _launched;
            /// <summary>Something flies off some time after the launch. The programs count from there, also in what they do later.</summary>
            public void Shoot(double delay, int projectile, Spot? off, double turn, double pitch)
            {
                long visit = Owner.Real.Visit;
                void Go() { if (!Owner.IsGone && Owner.Real.Visit == visit) S.Fly(this, projectile, off, turn, pitch); }
                if (_launched + delay - Clock is > 0 and var ms && _launched != 0) S.Later(ms, Go); else S.Soon(Go);
            }

            Action? _repeat;

            // Buffer one early repeat instead of advancing the cast clock to match the next input.
            public bool QueueRepeat(int skill, Action next)
            {
                if (skill != Tid || Over || Number("charging_time") != 0) return false;
                long due = State switch
                {
                    0 when Number("sing_time") <= 0 => _next?.At ?? long.MaxValue,
                    2 => _next?.At ?? long.MaxValue,
                    3 when _open.Count != 0 => _open.Min(o => o.At),
                    _ => long.MaxValue
                };
                if (due > Clock + 150) return false;
                _repeat ??= next;
                return true;
            }

            public void CatchUp()
            {
                while (!Over && _next is { } next && next.At <= Clock)
                {
                    if (State == 3) Rest();
                    _next = null;
                    Stop("phase");
                    next.Does();
                }
                if (State == 3) Rest();
            }

            void Rest()
            {
                foreach (var o in _open.Where(o => o.At <= Clock).ToArray()) { Stop("usual" + o.Number); Fire(o.Number, o.Effect); if (Over) return; }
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
                if (++_marks <= 200) S.F.Say(Owner.Scene, Owner.Real.Uid, [77L, Owner.Uid, (Started << 8) + _marks, new Float4(from.X, from.Y, from.Z, from.W), pitch, Now]);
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

            bool Moved(string rule) => Lua.True(Row[rule]) && Row[rule] is not 0L && Owner.Spot.Way(_from) > 80;

            void Pay()
            {
                if (Number("cast_time") > 0 && Moved("cast_break_by_move")) { Finish(3); return; }
                S.Pay(Owner.Real, Row);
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

            void Sing() { if (Phase(2, "SingStart")) Then("sing_time", Launch); }

            void Launch()
            {
                // A leap at the target is part of the skill, a step elsewhere breaks it.
                bool leaps = S.Of(Target) is { } prey && prey != Owner && Owner.Spot.Way(prey.Spot) < _from.Way(prey.Spot) - 80;
                if (Number("sing_time") > 0 && !leaps && Moved("cast_break_by_move")) { Finish(3); return; }
                _launched = Clock;
                if (!Phase(3, "LaunchStart", Usual)) return;
                if (_open.Count == 0) ContinueRepeat();
                Then("launch_time", () => { if (Phase(4, "ComboStart")) Then("combo_time", () => { if (Phase(5, "EndingStart")) Then("ending_time", () => Finish(1)); }); });
            }

            /// <summary>What the table says: which effects start when, and which of them again and again. Below 0 or without a time only the program starts it.</summary>
            void Usual()
            {
                for (long i = 1; (Row["ie_id"] as Lua.Table)?[i] is { } id; i++)
                {
                    if (Lua.Number(id) is not long effect || effect <= 0 || Lua.Number((Row["ie_time"] as Lua.Table)?[i]) is not { } when) continue;
                    double ms = Lua.Real(when);
                    if (ms < 0) continue;
                    long at = i;
                    _open.Add((Clock + (long)Math.Ceiling(ms), i, (int)effect));
                    if (ms > 0) Wait(ms, () => Fire(at, (int)effect), null, "usual" + i); else Fire(i, (int)effect);
                    if (Over) return;
                }
            }

            // Read the next row after effects triggered by the launch have run.
            void ContinueRepeat()
            {
                if (_repeat is not { } next) return;
                _repeat = null;
                S.Soon(() =>
                {
                    if (!Owner.IsGone && (Owner.Using == this || Owner.Using is null)) next();
                });
            }

            void Fire(long i, int effect)
            {
                _open.RemoveAll(o => o.Number == i);
                S.Launch(Owner, effect, S.Of(Target), Aim, null, null, this);
                ContinueRepeat();
                if (In(Row["ie_interval"], i) is > 0 and var pause) Again(effect, pause, In(Row["ie_max_launch_times"], i), 1, "usual" + i);
            }

            void Again(int effect, double pause, double most, int times, string key) => Wait(Math.Max(50, pause), () =>
            {
                if (State != 3 || most > 0 && times >= most) return;
                S.Launch(Owner, effect, S.Of(Target), Aim, null, null, this);
                Again(effect, pause, most, times + 1, key);
            }, null, key);

            /// <summary>1: it has taken its course. 3: something else has come in between.</summary>
            public void Finish(int how)
            {
                if (Over || State == 7) return;
                State = 7;
                S.Ask(Owner, 1, Tid, "BeforeSkillEnd", this, It, Owner, S.Of(Target), Aim, (long)how);
                Says("OnSkillEnd", this, It, Owner, (long)how);
                S.Ask(Owner, 1, Tid, "AfterSkillEnd", this, It, Owner, S.Of(Target), Aim, (long)how);
                S.Emit(Owner.Uid, 37, 7L, (long)Tid, (long)how);
                S.Emit(Owner.Uid, 40, It, (long)how);
                End();
            }

            public override void End()
            {
                if (Owner.Using == this) { Owner.Using = null; S.FinishRate(Owner.Uid); }
                base.End();
            }
        }

        /// <summary>An effect: it flies to its place, finds out whom it hits, and hits them.</summary>
        public sealed class EffectAct : Act
        {
            public Figure? Target;
            public Spot At;
            public Figure? Spared { get; init; }
            public readonly Lua.Table Hit = new(); // those it has hit
            bool _done;

            public EffectAct(Stage s, Figure by, int tid, Lua.Table row, Figure? target, Spot? at, Lua.Table? custom, Act? source) : base(s, by, 0, tid, row, source, by.Real.Uid)
            {
                bool own = Number("target_require") == 3 || Number("target_relation") == 5 && Number("IFF") == 2 && !(OnlyHere.Contains(tid) && target is not null);
                Target = own ? by : target;
                At = at?.Copy() ?? (Target ?? by).Spot;
                if (custom is not null) Custom = custom;
            }

            // The default effect starts at an offset relative to the caster's facing.
            public double FlightTime()
            {
                double speed = Number("fly_speed");
                if (speed <= 0) return -speed;
                var from = Owner.Spot;
                var to = Number("target_require") == 1 && Number("range_type") > 1 ? At : Target?.Spot ?? At;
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

            // Do not let a delayed hit follow its caster into a new instance or hit a respawn.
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
            void Ask(string function, params object?[] a) => S.Ask(Owner.Real, Root.Kind == 2 ? 2 : 1, Root.Tid, function, a);

            public override void Begin()
            {
                Ask("BeforeEffectStart", this, It, Owner, Target, At);
                bool plain = !Over && Says("OnEffectStart", this, It, Owner, Target, At);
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
                Says("OnEffectEnd", this, It, Owner, Hit);
                End();
            }

            /// <summary>It is where it should be. Only once.</summary>
            public void Strike()
            {
                if (_done || Over) return;
                _done = true;
                var hit = Hit;
                var results = new Lua.Table();
                foreach (var target in S.Reach(this))
                {
                    Says("OnEffectHit", this, It, Owner, target, (long)hit.Length + 1);
                    if (Over) return;
                    if (Count(target) is not { } result) continue;
                    hit.Add(target);
                    results[target.Uid] = result;
                }
                S.Note(() => $"  effect {Tid} of {Root.Program[7..]} hits {hit.Length}: {string.Join(", ", results.Pairs().Select(r => (Lua.Table)r.Value).Select(r => $"{r["target"]} {Lua.Show(r["hp"])}{(Lua.True(r["is_cri"]) ? "!" : "")}{(r["mp"] is 0L ? "" : " qi " + Lua.Show(r["mp"]))}{(r["kp"] is 0L ? "" : " points " + Lua.Show(r["kp"]))}"))}");
                if (hit.Length > 0)
                {
                    Ask("BeforeEffectAfterHit", this, It, Owner, hit, results);
                    Says("OnEffectAfterHit", this, It, Owner, hit, results);
                    Ask("AfterEffectAfterHit", this, It, Owner, hit, results);
                }
                S.Emit(Owner.Real.Uid, 20, (long)Tid, It, hit);
            }

            // A skill or buff can be stronger as a whole, and a buff counts once for each stack.
            double Factor()
            {
                double r = Source is { Kind: 1 or 2 } && Lua.Number(Source.Row["damage_ratio"]) is { } own && Lua.Real(own) is > 0 and var ratio ? ratio : 1;
                return Source is BuffAct b && !Lua.True(b.Row["cannot_overlap"]) ? r * Math.Max(1, b.Buff.Stack) : r;
            }

            /// <summary>The effect on one of them. Null if there is none.</summary>
            Lua.Table? Count(Figure target)
            {
                if (target.IsGone) return null;
                var by = Owner.Real;
                var r = new Lua.Table
                {
                    ["target"] = target, ["effect"] = It, ["attacker"] = Owner, ["uid"] = target.Uid, ["hp"] = 0L, ["mp"] = 0L, ["kp"] = 0L, ["kp2"] = 0L, ["shield"] = 0L, ["extra_hp"] = 0L, ["hp_over"] = 0L, ["endure_bar"] = 0L, ["add_shield"] = 0L, ["counter_tid"] = 0L,
                    ["is_cri"] = false, ["is_con"] = false, ["is_miss"] = false, ["is_immune"] = false, ["shield_absorb"] = new Lua.Table(),
                };
                // An attack on somebody who cannot be hurt: nothing else happens, not even its buffs.
                if (Number("IFF") == 1 && by.Uid != target.Uid && S.F.Shielded(target.Uid, (int)Number("ignore_invincible")))
                {
                    S.F.TellImmune(by.Uid, target.Uid, Root.Tid, Tid, Root.Kind == 2);
                    return null;
                }
                // It stops what an enemy is casting, and the programs hear which skill that was. Many add damage for it.
                if (Row["is_counter"] is not 0L && Lua.True(Row["is_counter"]) && S.F._enemies.GetValueOrDefault(target.Uid) is { } singer && by.Relation(target) < 0 && Environment.TickCount64 < singer.SingsUntil)
                {
                    r["counter_tid"] = (long)Math.Max(1, singer.Sings);
                    S.F.Break(singer, by.Real.Uid);
                }
                S.Emit(by.Uid, 10, r);
                S.Emit(target.Uid, 11, r);
                int type = (int)Number("effect_type"), resource = (int)Number("resource"), property = (int)Number("property1");
                double basic = Number("basic_value"), ratio = Number("ratio1"), factor = Factor();
                var enemy = S.F._enemies.GetValueOrDefault(target.Uid);
                bool foe = enemy is null && S.F.Foes(by.Uid, target.Uid); // in a duel, for which some effects have their own ratio
                // How much it breaks of a golden shell: the time of the attack, 1000 ms count 100 (module/skill_tips), and a share on top. Among many each gets less.
                if (enemy is { MostShell: > 0, ShellBroken: false }) r["endure_bar"] = -(Number("extra_endure_compute_time") * 0.1 + Number("endure_cost") * 10);
                if (type is >= 1 and <= 4 && (enemy is not null || foe) && resource is 0 or 1)
                {
                    var stats = S.F.StatsOf(by.Uid);
                    // Up to two shares, each of a property. All kinds of attack are the same here, 11 is the own health.
                    double attack = (foe ? stats.AttackOnPlayers : stats.Attack) * S.F.Buffs.AttackOf(by.Uid) * stats.Power, mean = basic;
                    double Share(int n) => foe && Number("pvpratio" + n) is > 0 and var special ? special : Number("ratio" + n);
                    foreach (var (of, share) in new[] { (property, Share(1)), ((int)Number("property2"), Number("property2") > 0 ? Share(2) : 0) }) mean += (of == 11 ? stats.Health : attack) * Math.Max(0, share);
                    mean *= factor;
                    if (mean > 0)
                    {
                        var (damage, critical) = enemy is not null ? S.F.Blow(enemy, by.Uid, stats, mean, type == 4) : S.F.BlowOn(target.Uid, by.Uid, stats, mean, type == 4);
                        (r["hp"], r["is_cri"]) = (-damage, critical);
                    }
                }
                else if (type is 5 or 9 or 10 && enemy is null && !foe)
                {
                    bool share = property is 13 or 14 or 305 or 1011;
                    double amount = basic * factor + (share ? ratio * (resource is 5 or 6 ? S.F.PurseOf(target.Uid)?.MaxPoints ?? 0 : Resources.MaxQi) : S.F.Of(property, by.IsPlayer ? S.F.StatsOf(by.Uid) : null, target.Uid) * ratio) * factor;
                    r[resource switch { 4 => "mp", 5 => "kp", 6 => "kp2", 12 => "add_shield", _ => "hp" }] = resource is 4 or 5 or 6 ? amount : Math.Round(amount);
                }
                // A puppet takes over what would have hit its master.
                else if (type is >= 1 and <= 4 && resource is 0 or 1 && target.Dummy is { Puppet: true }) r["hp"] = -Math.Round(basic * factor);
                // What a skill takes from the player itself
                else if (type == 4 && enemy is null && resource is 4 or 5) r[resource == 4 ? "mp" : "kp"] = -(basic + (property is 13 or 14 or 305 or 1011 ? ratio * (resource == 5 ? S.F.PurseOf(target.Uid)?.MaxPoints ?? 0 : Resources.MaxQi) : 0)) * factor;
                Ask("BeforeEffectBeforeCount", It, Owner, target, r);
                Says("OnEffectBeforeCount", It, Owner, target, r);
                Ask("AfterEffectBeforeCount", It, Owner, target, r);
                foreach (int what in (int[])[12, 14]) { S.Emit(by.Uid, what, r); S.Emit(target.Uid, what + 1, r); }
                if (target.IsGone) return null;
                S.Apply(this, by, target, enemy, r);
                if (foe && !S.F.Foes(by.Uid, target.Uid)) return r; // that has ended the duel
                S.Add(this, by, target);
                S.Emit(by.Uid, 18, r);
                S.Emit(target.Uid, 19, r);
                return r;
            }
        }

        public sealed class BuffAct : Act
        {
            public Buffs.Active Buff;
            public double HeartHaste { get; private set; }
            public BuffAct(Stage s, Figure owner, Buffs.Active b) : base(s, owner, 2, b.Tid, s.Row(b.From, "buff", b.Tid)!.Copy(true), null, b.From)
            {
                Buff = b;
                if (s._given is { } given && given.To == owner.Uid && given.Tid == b.Tid) Custom = given.With.Copy(true);
                else if (b.Values is { } values) Custom = From(values);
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
                    if (key is long n && Lua.Number(id) is long and > 0 and var effect && !Over) Beat((int)effect, now + (long)Math.Max(0, In(Row["duration_effect_first"], n)), In(Row["duration_effect_interval"], n), "beat" + n);
                bool Is(string name) => Row[name] is true or 1L;
                void Off() => S.F.Buffs.Alter(Owner.Uid, Buff.Uid, stack: 0);
                if (Is("attack_clean")) S.Listen(this, Owner.Uid, 19, (Lua.Native)(a => { if (V(a, 4) is Lua.Table r && Lua.Number(r["hp"]) is { } hp && Lua.Real(hp) < 0) Off(); return Lua.None; }), null, "default");
                if (Is("master_leave_fight_clean")) S.Listen(this, Buff.From, 90 + 253, (Lua.Native)(a => { if (V(a, 5) is false) Off(); return Lua.None; }), null, "default");
            }

            void Beat(int effect, long due, double every, string key)
            {
                void Now()
                {
                    if (Giver is not { } by) return;
                    S.Launch(by, effect, Owner, null, null, null, this);
                    if (!Over && every > 0) Beat(effect, due + (long)Math.Max(100, every), every, key);
                }
                if (due > Clock) Wait(due - Clock, (Action)Now, null, key); else Now();
            }

            public override void Begin()
            {
                S.Emit(Owner.Uid, 29, Buff.Uid, (long)Tid, Buff.From, (long)Buff.Stack);
                S.Emit(Owner.Uid, 33, Buff.Uid, (long)Tid, 0L, Buff.From, (long)Buff.Stack);
                Step("BuffStart", Usual, []);
                // Blade Heart writes the bonus into its own row after the static buff has been applied.
                if (!Over && Tid == 1090044 && S.Row(Owner.Uid, "buff", Tid) is { } changed)
                    for (int i = 1; i <= 4; i++)
                        if (changed["duration_effects_params" + i] is Lua.Table bonus && Lua.Number(bonus[2L]) is { } value)
                        {
                            if (bonus[1L] is Buffs.Haste) HeartHaste = Lua.Real(value);
                            if (bonus[1L] is Buffs.CriticalChance) S.Change(this, Owner.Uid, "heart", 0, 1857, [], value);
                        }
                if (HeartHaste != 0) S.UpdateRate(Owner.Uid);
            }

            public void Stacked(int was, int now)
            {
                S.Emit(Owner.Uid, 33, Buff.Uid, (long)Tid, (long)was, Buff.From, (long)now);
                Step("StackNumChanged", (long)was, (long)now);
            }

            public void Timed(Buffs.Active was, Buffs.Active now) => Step("TimeChanged", was.Ends, now.Ends, (long)now.Time);

            public void Finish(int why)
            {
                if (Over) return;
                Step("StackNumChanged", (long)Buff.Stack, 0L);
                S.Emit(Owner.Uid, 31, Buff.Uid, (long)Tid, Buff.From, (long)Buff.Stack);
                Step("BuffEnd", (long)why);
                S.Emit(Owner.Uid, 32, Buff.Uid, (long)Tid);
                End();
            }
        }

        public sealed class PassiveAct : Act
        {
            readonly HashSet<long> _skills, _buffs;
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
