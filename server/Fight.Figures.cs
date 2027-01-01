namespace CloudriseReborn;

/// <summary>
/// What the programs of the skills may use on the server: figures (players, enemies, things put somewhere), the acts of <see cref="Fight"/> and what they are about.
/// The names are those the client's programs call. What only the client does (pictures, sounds, animations) does nothing here and is not listed.
/// </summary>
sealed partial class Fight
{
    sealed partial class Stage
    {
        // ---- How a program sees objects ----

        public abstract class Thing(Stage s) : Lua.IThing
        {
            public readonly Stage S = s;
            readonly Dictionary<object, object?> _own = [];
            /// <summary>Fields the programs set or read. The numbered ones hold tables in the original.</summary>
            public virtual object? this[object key]
            {
                get => _own.TryGetValue(key, out var v) ? v : key is long and > 4 and < 20 ? _own[key] = new Lua.Table() : key is string name && All.TryGetValue(name, out var m) ? m : null;
                set => _own[key] = value;
            }
            protected abstract Dictionary<string, Lua.Native> All { get; }
            public Lua.Native Method(string name) => All.TryGetValue(name, out var m) ? m : S.Missing(GetType().Name, name);
            public virtual object?[] Call(object?[] a) => Lua.None;
        }

        readonly Dictionary<string, Lua.Native> _missing = [];
        static readonly string[] Pictures = ["Play", "Stop", "ServerPlay", "ServerStop", "ForcePlay", "PostEffect", "StartCamera", "Apply", "UnApply", "SetNewBee", "SetCamera", "Say", "Destroy", "Clone", "CreateModel", "PauseAnim", "SetScale", "SetVisible", "SetActiveModel",
            "SetAttach", "AttachTo", "SetModel", "AnimMove", "ShowActivity", "PopImmune", "SetFx", "SetFoot", "SetStand", "SetNoise", "SetCurAnim", "CheckVfx", "SetSound"];
        Lua.Native Missing(string of, string name)
        {
            if (_missing.TryGetValue(name, out var known)) return known;
            if (of == nameof(Figure) && Shows.TryGetValue(name.EndsWith(ToOne, StringComparison.Ordinal) ? name[..^ToOne.Length] : name, out int message))
                return _missing[name] = name.EndsWith(ToOne, StringComparison.Ordinal) ? a => Paint(message, a, true) : a => Paint(message, a, false);
            if (!Pictures.Any(p => name.StartsWith(p, StringComparison.Ordinal))) Tell($"{of}:{name} is not built");
            return _missing[name] = _ => Lua.None;
        }

        // What the programs of the original server let the clients show, and the messages for it (combat/client/combat_system).
        static readonly Dictionary<string, int> Shows = new()
        {
            ["ServerPlayNewBeeFx"] = 469, ["ServerForcePlayNewBeeFx"] = 233, ["ServerStopNewBeeFx"] = 516, ["ServerPlayNewBeeBeam"] = 11, ["ServerForcePlayNewBeeBeam"] = 498,
            ["ServerPlayNewBeeAnim"] = 74, ["ServerPlayNewBeeAnimState"] = 74, ["ServerPlayNewBeeSound"] = 630, ["ServerStopNewBeeSound"] = 620,
            ["ServerApplyNewBeeMaterial"] = 707, ["ServerUnApplyNewBeeMaterial"] = 95, ["ServerPlayBeam"] = 105, ["BreakServerPlayNewBeeAnimState"] = 264,
        };
        const string ToOne = "ToPlayer"; // the same for one player only, whose number follows the name

        object?[] Paint(int message, object?[] a, bool one)
        {
            if (V(a, 0) is not Figure f || Closed) return Lua.None;
            object?[] with = [.. a[1..].Where((_, i) => !one || i != 1).Select(Wired)];
            if (with.Length > 100) return Lua.None;
            object?[] all = [(long)message, f.Uid, .. with];
            if (one) F.Send(N(a, 2), CloudriseReborn.World.ScriptFrame, Pickle.Pack(all)); else F.Say(f.Scene, f.Dummy is null ? f.Uid : f.Real.Uid, all);
            return Lua.None;
        }

        /// <summary>A value of a program as the client gets it.</summary>
        static object? Wired(object? v) => v switch
        {
            Spot s => new Float4(s.X, s.Y, s.Z, s.W), Figure f => f.Uid, Lua.Table t => Wired(t, 0), bool or long or double or string => v, int n => (long)n, float x => (double)x, _ => null,
        };
        static LuaTable Wired(Lua.Table t, int depth)
        {
            var r = new LuaTable();
            foreach (var (key, value) in t.Pairs())
                if (key is long or string && (value is Lua.Table inner ? depth < 4 ? Wired(inner, depth + 1) : null : Wired(value)) is { } v)
                    if (key is long n && n == r.Array.Count + 1) r.Array.Add(v); else r.Set(key, v);
            return r;
        }

        /// <summary>A place and a direction. The original calls it with false to give it back, and with numbers to change it.</summary>
        public sealed class Spot(double x, double y, double z, double w = 0) : Lua.IThing
        {
            public double X = x, Y = y, Z = z, W = w;
            public Spot Copy() => new(X, Y, Z, W);
            public double Way(Spot to) => Math.Sqrt((X - to.X) * (X - to.X) + (Y - to.Y) * (Y - to.Y));
            /// <summary>The way with the height.</summary>
            public double Far(Spot to) => Math.Sqrt((X - to.X) * (X - to.X) + (Y - to.Y) * (Y - to.Y) + (Z - to.Z) * (Z - to.Z));
            public Place At(int map) => new(map, X, Y, Z, W);
            public object? this[object key]
            {
                get => key switch { "x" or "fX" or 1L => X, "y" or "fY" or 2L => Y, "z" or "fZ" or 3L => Z, "w" or "fYaw" or 4L => W, _ => null };
                set
                {
                    double v = Lua.Real(value);
                    switch (key) { case "x" or "fX" or 1L: X = v; break; case "y" or "fY" or 2L: Y = v; break; case "z" or "fZ" or 3L: Z = v; break; case "w" or "fYaw" or 4L: W = v; break; }
                }
            }
            public Lua.Native Method(string name) => _ => Lua.None;
            public object?[] Call(object?[] a)
            {
                if (a.Length > 0 && a[0] is long or double) (X, Y, Z, W) = (D(a, 0, X), D(a, 1, Y), D(a, 2, Z), D(a, 3, W));
                return Lua.None;
            }
        }

        // The values a call has been given. 0 is the object itself, the first real one is 1.
        static object? V(object?[] a, int i) => i < a.Length ? a[i] : null;
        static long N(object?[] a, int i, long or = 0) => Lua.Number(V(a, i)) switch { long n => n, double d => (long)d, _ => or };
        static double D(object?[] a, int i, double or = 0) => Lua.Number(V(a, i)) switch { long n => n, double d => d, _ => or };
        static string T(object?[] a, int i) => V(a, i) is { } v ? Lua.Show(v) : "";
        static long Now => DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();

        static Spot? SpotOf(object? v) => v as Spot ?? (v as Figure)?.Spot;
        static object?[] Answer(object? v) => v switch { object?[] many => many, int n => [(long)n], float f => [(double)f], _ => [v] };
        static Dictionary<string, Lua.Native> Methods<TSelf>(Dictionary<string, Func<TSelf, object?[], object?>> all) where TSelf : class =>
            all.ToDictionary(m => m.Key, m => (Lua.Native)(a => V(a, 0) is TSelf self ? Answer(m.Value(self, a)) : throw new Lua.Error($"{m.Key} is called on the wrong object")), StringComparer.Ordinal);

        // ---- What an act is about: the skill, the effect, the buff, the passive ----

        public sealed class Item(Stage s, Act act) : Thing(s)
        {
            public readonly Act Act = act;
            public override object? this[object key]
            {
                get => key switch { 1L => Act, 2L => Act.Row, 3L => Act.Owner, 4L => (Act as EffectAct)?.Target, 7L => Act.Custom, _ => base[key] };
                set => base[key] = value;
            }
            protected override Dictionary<string, Lua.Native> All => Own;
            public override string ToString() => $"{Act.Program}";

            static object? Get(Item it, object?[] a) => V(a, 1) is { } key ? it.Act.Row[key] : null;
            static object? Set(Item it, object?[] a) { if (V(a, 1) is { } key) it.Act.Row[key] = V(a, 2); return null; }
            static readonly Dictionary<string, Lua.Native> Own = Methods<Item>(new()
            {
                ["GetTID"] = (it, _) => it.Act.Tid, ["GetUID"] = (it, _) => (it.Act as BuffAct)?.Buff.Uid ?? it.Act.Uid, ["GetProcess"] = (it, _) => it.Act, ["GetOwner"] = (it, _) => FrontOf(it.Act), ["GetTempl"] = (it, _) => it.Act.Row,
                ["IsValid"] = (it, _) => !it.Act.Over, ["GetCustomData"] = (it, _) => it.Act.Custom, ["GetAdditionDummy"] = (it, _) => (it.Act as EffectAct)?.Brought is { Dummy.Over: false } left ? left : null, ["GetAdditionNpc"] = (it, _) => (it.Act as EffectAct)?.Brought is { Enemy.Dead: false } left ? left : null, ["GetExtraImprove"] = (_, _) => null, ["GetSourceType"] = (it, _) => SourceKind(Origin(it.Act)),
                ["GetSourceData"] = (it, a) => SourceData(it.Act, T(a, 1)), ["GetBelongerUID"] = (it, _) => it.Act.Belonger,
                ["GetSkillData"] = Get, ["GetEffectData"] = Get, ["GetBuffData"] = Get, ["GetPassiveSkillData"] = Get, ["SetSkillData"] = Set, ["SetEffectData"] = Set,
                ["SetBuffData"] = (it, a) =>
                {
                    Set(it, a);
                    return null;
                },
                // skills
                ["IsInFlawTime"] = (it, _) => it.Act is SkillAct { IsOpen: true }, ["GetSkillTarget"] = (it, _) => it.S.Of((it.Act as SkillAct)?.Target ?? 0), ["GetSkillTargetUID"] = (it, _) => (it.Act as SkillAct)?.Target ?? 0, ["SetSkillTargetUID"] = (it, a) => { if (it.Act is SkillAct s) s.Target = N(a, 1); return null; },
                ["SetTargetPos"] = (it, a) => { if (it.Act is SkillAct s && SpotOf(V(a, 1)) is { } to) s.Aim = to.Copy(); return null; },
                ["GetTargetPos"] = (it, _) => (it.Act as SkillAct)?.Aim.Copy() ?? (it.Act as EffectAct)?.At.Copy(), ["GetSkillState"] = (it, _) => (it.Act as SkillAct)?.State, ["IsInstantSkill"] = (it, _) => it.Act is SkillAct { Instant: true },
                ["GetChargedTime"] = (it, _) => (it.Act as SkillAct)?.Held ?? 0, ["GetDirectCaster"] = (it, _) => it.Act.Owner, ["IsFinished"] = (it, _) => it.Act.Over, ["IsMergingEffect"] = (_, _) => false,
                ["Finish"] = (it, a) => { if (it.Act is SkillAct s) s.Finish((int)N(a, 2, 1)); else it.Act.End(); return null; }, ["TryStop"] = (it, _) => { (it.Act as SkillAct)?.Finish(3); return null; },
                // effects
                ["GetEffectTarget"] = (it, _) => (it.Act as EffectAct)?.Target, ["InstantEffectResult"] = (it, _) => { (it.Act as EffectAct)?.Strike(); return null; },
                ["IsOverTime"] = (it, _) => it.Act is EffectAct { Root.Kind: 2 }, ["GetHitList"] = (it, _) => (it.Act as EffectAct)?.Hit, ["GetCenterPos"] = (it, _) => (it.Act as EffectAct)?.At.Copy(), ["SyncRandom"] = (it, a) => it.S.RollSame(it.Act, a, 1), ["GetLevel"] = (_, _) => 1L,
                ["StartKeepCombo"] = (_, _) => null, ["SetHealEffectInterval"] = (_, _) => null, ["SetRemoveOnSwitchAttachScene"] = (_, _) => null, ["MarkProjectileRefPos"] = (it, a) => { (it.Act as SkillAct)?.Mark(V(a, 1) as Spot, D(a, 2), D(a, 3)); return null; },
                ["MarkProjectileRefPosByWorldPos"] = (it, a) => { if (V(a, 1) is Spot at) (it.Act as SkillAct)?.Mark(new(at.X, at.Y, at.Z, D(a, 2)), D(a, 3)); return null; },
                ["MarkProjectileRefPosWithTarget"] = (it, a) =>
                {
                    if (it.Act is not SkillAct skill || V(a, 1) is not Spot to) return null;
                    var from = V(a, 2) is Spot off ? Beside(it.Act.Owner.Spot, off.X, off.Y, off.Z) : it.Act.Owner.Spot;
                    from.W = Math.Atan2(to.Y - from.Y, to.X - from.X) * 180 / Math.PI;
                    skill.Mark(from, Math.Atan2(to.Z - from.Z, from.Way(to)) * 180 / Math.PI);
                    return null;
                },
                // after how long, which one, how far beside the mark, turned to the side and up or towards a place, what its program gets along, values instead of those of its row
                ["DelayLaunchProjectile"] = (it, a) => { (it.Act as SkillAct)?.Shoot(D(a, 1), (int)N(a, 2), V(a, 3) as Spot, D(a, 4), D(a, 5), null, V(a, 6) as Lua.Table, V(a, 7) as Lua.Table); return null; },
                ["DelayLaunchProjectileWithTarget"] = (it, a) => { if (SpotOf(V(a, 3)) is { } to) (it.Act as SkillAct)?.Shoot(D(a, 1), (int)N(a, 2), V(a, 4) as Spot, 0, 0, to, V(a, 5) as Lua.Table, V(a, 6) as Lua.Table); return null; },
                // what flies
                ["GetPosition"] = (it, _) => (it.Act as ShotAct)?.Spot, ["GetInitYaw"] = (it, _) => (it.Act as ShotAct)?.Yaw, ["GetInitPitch"] = (it, _) => (it.Act as ShotAct)?.Pitch, ["GetVelocityPitch"] = (it, _) => (it.Act as ShotAct)?.Falls,
                ["GetState"] = (it, _) => (it.Act as ShotAct)?.State, ["GetProjectileData"] = Get, ["SetProjectileData"] = Set, ["SetGravityScale"] = (it, a) => { it.Act.Row["gravity_scale"] = V(a, 1); return null; },
                ["Move"] = (it, a) => { (it.Act as ShotAct)?.Move(D(a, 1), D(a, 2), D(a, 3), D(a, 4), false); return null; }, ["ModifyMove"] = (it, a) => { (it.Act as ShotAct)?.Move(D(a, 1), D(a, 2), D(a, 3), D(a, 4), true); return null; },
                ["TweenMove"] = (_, _) => null, ["Neutralize"] = (it, a) => { (it.Act as ShotAct)?.Remove((int)N(a, 1, 2)); return null; },
                // places, drawn as the clients draw them: around a place, least and greatest distance, in so many parts of the circle, how many. In front of it also how wide and turned by how much
                ["SelectRandomPosInCircle"] = (it, a) => SpotOf(V(a, 1)) is { } at ? it.S.Scattered(it.Act, at, D(a, 2), D(a, 3), (int)N(a, 4, 1), D(a, 5, 1), 360, null) : null,
                ["SelectRandomPosInSector"] = (it, a) => SpotOf(V(a, 1)) is { } at ? it.S.Scattered(it.Act, at, D(a, 2), D(a, 3), (int)N(a, 4, 1), D(a, 5, 1), D(a, 6, 90), D(a, 7)) : null,
                ["GetSkillStartTime"] = (it, _) => (it.Act as SkillAct)?.Seen ?? Now, ["StartAimAttack"] = (_, _) => null, ["StopTracking"] = (_, _) => null, ["SetDodgePermission"] = (_, _) => null, ["SetJumpPermission"] = (_, _) => null,
                // buffs
                ["SetBuffCustomValue"] = (it, a) => { it.Act.Custom["value " + T(a, 1)] = V(a, 2); it.S.Noted(it.Act, T(a, 1), V(a, 2)); return null; }, ["GetBuffCustomValue"] = (it, a) => it.Act.Custom["value " + T(a, 1)],
                ["GetMaster"] = (it, _) => (it.Act as BuffAct)?.Giver ?? it.Act.Owner.Real, ["GetMasterUID"] = (it, _) => (it.Act as BuffAct)?.Buff.From ?? it.Act.Owner.Real.Uid, ["GetStackNumber"] = (it, _) => (it.Act as BuffAct)?.Buff.Stack ?? 1,
                ["GetMaxStackNumber"] = (it, _) => it.Act.Row["max_stack"] ?? 1L, ["GetTotalTimeMS"] = (it, _) => (it.Act as BuffAct)?.Buff.Time ?? 0, ["GetRemainingTimeMS"] = (it, _) => it.Act is BuffAct { Buff.Ends: > 0 and var ends } ? Math.Max(1, ends - Now) : -1L,
                ["SetStackNumber"] = (it, a) => { if (it.Act is BuffAct b && N(a, 1) > 0) it.S.F.Buffs.Alter(b.Owner.Uid, b.Buff.Uid, stack: (int)Math.Min(N(a, 1), Math.Max(1, Buffs.KindOf(b.Tid)?.Stacks ?? 1))); return null; },
                ["DelayEnd"] = (_, _) => null, // what the clients show of it stays a little longer
                // How long it still lasts from now on, or (2) in all with what is over already. 0 is for ever.
                ["SetTotalTimeMS"] = (it, a) => { if (it.Act is BuffAct b) it.S.Lasts(b, (int)Math.Clamp(Math.Ceiling(D(a, 1)), 0, int.MaxValue), Lua.True(V(a, 2))); return null; },
                ["Remove"] = (it, a) => { if (it.Act is BuffAct b) it.S.F.Buffs.Alter(b.Owner.Uid, b.Buff.Uid, stack: 0, why: Buffs.ForGood); else (it.Act as ShotAct)?.Remove((int)N(a, 1, 10)); return null; },
                ["GetShieldValue"] = (it, _) => (it.Act as BuffAct)?.Buff.Shield ?? 0, ["ModifyShieldValue"] = (it, a) => { if (it.Act is BuffAct b) { it.S.F.Buffs.Reshield(b.Owner.Uid, b.Buff, D(a, 1)); it.S.F.Pace(b.Owner.Uid); } return null; },
            });
        }

        /// <summary>What something comes from, as the client counts it (INSTANT_EFFECT_SOURCE_...): 1 a skill, 2 a buff, 3 a passive, 5 a thing put somewhere.</summary>
        static long SourceKind(Act act) => act.Kind switch { 3 => 5, 4 => 3, var kind => kind }; // and 6 something that flies

        /// <summary>The skill, buff, passive or thing something comes from. An effect that another effect has started has the source of that one (the client's combat/default/source_data knows no effects).</summary>
        static Act Origin(Act act) => act is EffectAct e ? e.Root : act.Source is EffectAct from ? from.Root : act.Source ?? act;

        /// <summary>What an effect knows of the skill, buff or passive it comes from.</summary>
        static object? SourceData(Act act, string name)
        {
            var from = Origin(act);
            return name switch
            {
                "tid" => (long)from.Tid, "uid" => (from as BuffAct)?.Buff.Uid ?? from.Uid, "process_uid" => from.Uid, "master_uid" => (from as BuffAct)?.Buff.From ?? from.Belonger, "stack_num" => (long)((from as BuffAct)?.Buff.Stack ?? 1),
                "skill_target_uid" => (from as SkillAct)?.Target, "skill_target_pos" => (from as SkillAct)?.Aim.Copy(), "lv" => 1L, "tCustomData" => from.Custom, "skill_templ_class" => from.Row["class"], "skill_damage_ratio" => from.Row["damage_ratio"],
                _ => from.Row[name],
            };
        }

        // ---- An act, for the programs the "process" ----

        public abstract partial class Act
        {
            protected override Dictionary<string, Lua.Native> All => Own;
            public override object? this[object key]
            {
                // The original keeps the skill, effect ... of a process in fields of its own.
                get => key switch { 8L when Kind == 1 => It, 7L when Kind == 0 => It, 9L when Kind == 2 => It, 11L when Kind == 4 => It, _ => base[key] };
                set => base[key] = value;
            }

            static Figure Whom(Act p, object?[] a, int i) => V(a, i) as Figure ?? p.Owner;
            static readonly Dictionary<string, Lua.Native> Own = Methods<Act>(new()
            {
                ["GetUID"] = (p, _) => p.Uid, ["GetOwner"] = (p, _) => FrontOf(p), ["IsClientOnly"] = (_, _) => false, ["GetBelongerUID"] = (p, _) => p.Belonger, ["GetSourceType"] = (p, _) => SourceKind(Origin(p)), ["GetSourceData"] = (p, a) => SourceData(p, T(a, 1)),
                ["GetSkill"] = (p, _) => p.Kind == 1 ? p.It : null, ["GetEffect"] = (p, _) => p.Kind == 0 ? p.It : null, ["GetBuff"] = (p, _) => p.Kind == 2 ? p.It : null, ["GetPskill"] = (p, _) => p.Kind == 4 ? p.It : null, ["GetDummy"] = (p, _) => p.Kind == 3 ? p.It : null,
                ["GetProjectile"] = (p, _) => p.Kind == 6 ? p.It : null, ["IsValid"] = (p, _) => !p.Over, ["GetTarget"] = (p, _) => p.Owner.Target, ["GetTID"] = (p, _) => p.Tid,
                ["Finish"] = (p, _) => { if (p is SkillAct s) s.Finish(1); else if (p is DummyAct d) d.Finish(); else p.End(); return null; }, ["TryStop"] = (p, _) => { if (p is SkillAct s) s.Finish(3); return null; },
                ["SetTimer"] = (p, a) => { if (V(a, 2) is { } does) p.Wait(D(a, 1), does, V(a, 3), V(a, 4) is { } key ? Lua.Show(key) : null); return null; },
                ["KillTimer"] = (p, a) => { p.Stop(T(a, 1)); return null; }, ["HasTimer"] = (p, a) => p.Waits(T(a, 1)),
                ["RegEvent"] = (p, a) => { if (V(a, 1) is Figure to && V(a, 3) is { } does) p.S.Listen(p, to.Uid, (int)N(a, 2), does, V(a, 4), V(a, 6) as string, V(a, 5), Lua.True(V(a, 7))); return null; },
                // A filter of the original server whose definition the client does not have. Only one passive asks it, of a set (1220002, more damage to marked targets): a blow its owner deals, an
                // estimate. Six buffs ask it as well, with other values. They get no answer, as before.
                ["CheckHitEvent"] = (p, a) =>
                {
                    if (p is PassiveAct) return V(a, 2) is Lua.Table hit && hit["attacker"] is Figure by && by.Real == p.Owner.Real && Lua.Number(hit["hp"]) is { } lost && Lua.Real(lost) < 0;
                    p.S.Tell($"{p.GetType().Name}:CheckHitEvent is not built");
                    return null;
                },
                ["UnregEvent"] = (p, a) => { if (V(a, 1) is Figure to) p.S.Unlisten(p, to.Uid, (int)N(a, 2), V(a, 3) as string); return null; },
                ["RegActorPropertyChanged"] = (p, a) => { if (V(a, 1) is Figure to && V(a, 3) is { } does) p.S.Listen(p, to.Uid, 90 + (int)N(a, 2), does, V(a, 4), V(a, 6) as string, V(a, 5)); return null; },
                ["UnregActorPropertyChanged"] = (p, a) => { if (V(a, 1) is Figure to) p.S.Unlisten(p, to.Uid, 90 + (int)N(a, 2), V(a, 3) as string); return null; },
                ["AddPropScope"] = (p, a) =>
                {
                    if (V(a, 1) is not Figure to || a.Length < 6) return null;
                    p.S.Change(p, to.Uid, V(a, 2) as string, (int)N(a, 3), (int)N(a, 4), [.. a[5..^1].Select(x => x ?? "")], a[^1]);
                    return null;
                },
                ["RemovePropScope"] = (p, a) => { string key = T(a, 1); p.S.Unchange(p, k => k == key); return null; },
                ["AddBuff"] = (p, a) => p.S.Give(Whom(p, a, 2), (int)N(a, 1), N(a, 3) is not 0 and var from ? from : p.Belonger, (int)N(a, 5, 1), TimeOf(a, 6), V(a, 9) as Lua.Table, Lua.True(V(a, 4))),
                ["RemoveBuffByTID"] = (p, a) => { p.S.TakeBuffs(p.Owner.Uid, b => b.Tid == N(a, 1) && (N(a, 4) == 0 || b.From == N(a, 4)), a); return null; },
                ["RemoveBuffByUID"] = (p, a) => { p.S.TakeBuffs(p.Owner.Uid, b => b.Uid == N(a, 1), a); return null; },
                ["HasBuff"] = (p, a) => p.S.HasBuff(p.Owner.Uid, a), ["GetBuffByTID"] = (p, a) => p.S.BuffItem(p.Owner.Uid, a), ["GetBuffByUID"] = (p, a) => p.S.BuffOf(N(a, 1))?.It, ["HasPassiveSkill"] = (p, a) => p.S.PassiveOf(p.Owner.Real.Uid, (int)N(a, 1)) is not null,
                // number, target, place, what its program gets along, values instead of those of the row, who is spared, who does it, whether the clients hear of it
                ["LaunchEffect"] = (p, a) => p.S.Launch(V(a, 7) as Figure ?? p.S.DoerOf(p), (int)N(a, 1), V(a, 2) as Figure, V(a, 3) as Spot, V(a, 4) as Lua.Table, V(a, 5) as Lua.Table, p, spared: V(a, 6) as Figure, seen: Lua.True(V(a, 8)), front: V(a, 7) as Figure ?? FrontOf(p))?.It,
                ["LaunchEffectToPos"] = (p, a) => V(a, 2) is Spot there ? p.S.Launch(V(a, 7) as Figure ?? p.S.DoerOf(p), (int)N(a, 1), null, there, V(a, 5) as Lua.Table, V(a, 6) as Lua.Table, p, seen: Lua.True(V(a, 9)), front: V(a, 7) as Figure ?? FrontOf(p))?.It : null,
                ["LaunchAimedEffect"] = (p, a) => p.S.Launch(p.Owner, (int)N(a, 1), p.S.Of((p as SkillAct)?.Target ?? 0) ?? p.Owner.Target, (p as SkillAct)?.Aim, null, null, p)?.It,
                // number, place, what its program gets along, whom it is for
                ["CreateDummy"] = (p, a) => p.S.Put(p.Owner, (int)N(a, 1), V(a, 2) as Spot ?? p.Owner.Spot, V(a, 3) as Lua.Table, N(a, 4), p)?.Body,
                ["CastSkillByTID"] = (p, a) => p.S.Order(p.Owner, (int)N(a, 1), V(a, 2), V(a, 3), V(a, 6) as Lua.Table),
                ["AddPassiveSkill"] = (p, a) => { p.S.Teach(p.Owner.Real, (int)N(a, 1)); return null; }, ["DelPassiveSkill"] = (p, a) => { p.S.Unteach(p.Owner.Real, (int)N(a, 1)); return null; },
                ["GetPassiveSkillTempl"] = (p, a) => p.S.Row(p.Owner.Real.Uid, "passive", (int)N(a, 1)), ["GetSkillTempl"] = (p, a) => p.S.Row(p.Owner.Real.Uid, "skill", (int)N(a, 1)),
                ["GetEffectTempl"] = (p, a) => p.S.Row(p.Owner.Real.Uid, "effect", (int)N(a, 1)), ["GetBuffTempl"] = (p, a) => p.S.Row(p.Owner.Real.Uid, "buff", (int)N(a, 1)), ["GetTimerRemainingTimeMS"] = (p, a) => p.Left(T(a, 1)),
                ["DelayCall"] = (p, a) => { if (V(a, 2) is { } does) p.Wait(D(a, 1), does, null, null); return null; },
                // As long as the program runs: nothing stops him, a property has at least this value. Of several levels the highest one counts.
                ["ProvideUnstoppableLevel"] = (p, a) => { p.S.Change(p, p.Owner.Uid, "unstoppable", 0, 279, [], Math.Max(1, N(a, 1, 1))); return null; },
                ["AddPropertyMinimum"] = (p, a) => { p.S.Change(p, p.Owner.Uid, "least", 0, (int)N(a, 1), [], V(a, 2) ?? 1L); return null; },
                ["SetAddThreat"] = (_, _) => null, // whether a single effect makes its target angry
            });
        }

        // ---- Figures ----

        public sealed partial class Figure(Stage s, long uid, DummyAct? thing = null) : Thing(s)
        {
            public readonly long Uid = uid;
            public long Visit; // invalidates pending flights even when returning to the same map
            public readonly DummyAct? Dummy = thing;
            public SkillAct? Using;
            public (long Own, long Seen) Began; // its last skill, by the clock of its own client and as the others have heard it
            public readonly List<DummyAct> Things = []; // what it has put somewhere
            public readonly List<ShotAct> Shots = []; // what flies off from it
            readonly Dictionary<string, (object? Value, long Ends)> _notes = []; // what the programs remember of it
            readonly Dictionary<int, object?> _set = []; // properties they have set that the server does not keep
            readonly Dictionary<string, (object Token, long Ends)> _timers = [];

            /// <summary>Whose attack and health count: the player behind a thing.</summary>
            public Figure Real => Dummy?.Owner.Real ?? this;
            public Enemy? Enemy => S.F._enemies.GetValueOrDefault(Uid);
            public Spot? Stands; // only a place somebody has given a name
            public bool IsPlayer => Dummy is null && Enemy is null && Stands is null;
            public bool IsGone => Dummy is null && Stands is null && (Enemy is { } e ? e.Dead : S.F._fallen.ContainsKey(Uid) || S.F.PlaceOf(Uid) is null && !S._passives.ContainsKey(Uid));
            public Person? Person => S.F._people.GetValueOrDefault(Uid);
            /// <summary>Half as wide as it is and as tall, for what touches it.</summary>
            public double Wide => Enemy?.Body ?? PlayerBody;
            public double High => Enemy?.Tall ?? Tall;
            public int Scene => Real.Enemy?.Scene ?? S.F.PlaceOf(Real.Uid)?.Scene ?? 0;
            public int Map => Real.Enemy?.Map ?? S.F.PlaceOf(Real.Uid)?.Map ?? 0;
            public Spot Spot => Stands?.Copy() ?? Dummy?.Spot ?? (Enemy is { } e ? new(e.Npc.X, e.Npc.Y, e.Npc.Z, e.Npc.Face) : S.F.PlaceOf(Uid) is { } p ? new(p.X, p.Y, p.Z, p.Face) : new(0, 0, 0));
            public Figure? Target => S.Of(Enemy?.Aim ?? S.F.AimOf(Real.Uid)) is { IsGone: false } t ? t : null;
            public double Most => Enemy?.MaxHp ?? (Dummy is { Stands: true } d ? d.Most : S.F.StatsOf(Uid).Health);
            public double Health => Enemy?.Hp ?? (Dummy is { Stands: true } d ? d.Health : Math.Round(S.F.LifeOf(Uid) * S.F.StatsOf(Uid).Health));
            public bool Fights => Enemy is { } e ? e.Attackers.Count > 0 || e.Aim != 0 : S.F._players.ContainsKey(Real.Uid);
            /// <summary>Whom an enemy likes least comes first. For a player it is the other way round: the enemies who are after him, the angriest one first.</summary>
            public long[] Threats => Enemy is { } e ? [.. e.Attackers.OrderByDescending(p => e.Threat.GetValueOrDefault(p))]
                : IsPlayer ? [.. S.F._enemies.Values.Where(o => !o.Dead && o.Attackers.Contains(Uid)).OrderByDescending(o => o.Threat.GetValueOrDefault(Uid)).Select(o => o.Npc.Uid)] : [];
            public void LookAt(Spot to) { if (Enemy is { } e && Spot.Way(to) > 1) e.Npc = e.Npc with { Face = (float)Angle(Spot, to) }; }

            // Somebody has several targets at once (TARGET_SLOT in share/enum_base): the one selected, the one its skill is meant for, the one it is locked on.
            const int OfSkill = 3, OfHunt = 4;
            Figure? AimedAt(long slot) => slot == OfSkill && Using is { Target: not 0 } now ? S.Of(now.Target) is { IsGone: false } one ? one : null : Target;
            void AimAt(long uid, long slot)
            {
                if (slot == OfSkill) { if (Using is { } now) now.Target = uid; return; }
                if (Enemy is not { Dead: false } e) return;
                if (slot == OfHunt) e.Locked = uid;
                if (uid == 0) e.Provoked = default;
                if (!e.Attackers.Contains(uid)) return;
                if (slot != OfHunt) e.Provoked = (uid, Math.Max(e.Provoked.Until, Environment.TickCount64 + 2000));
                S.F.TurnTo(e, uid);
            }
            /// <summary>The programs name others by their number or as a figure.</summary>
            static long Whom(object?[] a) => V(a, 1) is Figure o ? o.Real.Uid : N(a, 1);
            void Threaten(long pid, double threat)
            {
                if (Enemy is not { Dead: false } e || S.F.PlaceOf(pid)?.Scene != e.Scene || S.F._fallen.ContainsKey(pid)) return;
                if (!e.Attackers.Contains(pid)) S.F.Engage(e, pid);
                e.Threat[pid] = Math.Max(0, threat);
            }
            /// <summary>-1 for an enemy, 1 for a friend, 0 for a player who duels with somebody else.</summary>
            public int Relation(Figure? to) => to is null || to.Real.Enemy is { Airy: true } ? 0 : Real.IsPlayer != to.Real.IsPlayer || S.F.Foes(Real.Uid, to.Real.Uid) ? -1 : S.F.Apart(Real.Uid, to.Real.Uid) ? 0 : 1;
            public override string ToString() => Uid.ToString(System.Globalization.CultureInfo.InvariantCulture);
            protected override Dictionary<string, Lua.Native> All => Own;
            public override object? this[object key] { get => key is 2L && Dummy is not null ? Dummy.Row : base[key]; set => base[key] = value; }

            /// <summary>Its skill ends here. If somebody else does that to a player, his client has to hear of it.</summary>
            void Breaks() { if (IsPlayer && Using?.Program != S._program) S.F.Stop(Uid); else Using?.Finish(3); }

            public object? Note(string key) => _notes.TryGetValue(key, out var n) ? n.Ends == 0 || n.Ends > Clock ? n.Value : null
                : Enemy?.Run?.Plan.Values.TryGetValue(key, out double told) == true ? told == Math.Floor(told) ? (long)told : told
                : key == CaughtLast && Person?.Caught is > 0 and var caught ? (long)caught : null;
            void Wait(double ms, object does, object? with, string? key)
            {
                string program = S._program;
                var token = new object();
                if (key is not null) _timers[key] = (token, Clock + (long)ms);
                S.Later(ms, () =>
                {
                    if (key is not null && !(_timers.GetValueOrDefault(key).Token == token && _timers.Remove(key))) return;
                    if ((does is string name ? S.World(program)?[name] : does) is { } function) S.Call(function, program, [this, with]);
                });
            }
            public void Remember(string key, object? value, double ms = 0)
            {
                if (value is null) _notes.Remove(key); else _notes[key] = (value, ms > 0 ? Clock + (long)ms : 0);
                if (key == CaughtLast && IsPlayer && value is long tid) S.F.Caught?.Invoke(Uid, (int)tid);
            }

            // Yes or no, and those that are no number: with 0 a program would take the first for yes and calculate with the others.
            static readonly HashSet<int> Truths = [23, 51, 58, 67, 68, 179, 180, 239, 242, 253, 276, 277, 281, 282, 288, 376, 475, 1100, 1301, 1333, 1357, 1380, 1412], Others = [2, 16, 26, 27, 73, 74, 194, 215, 223, 1116];

            /// <summary>Half of how wide the body is.</summary>
            public double Girth => Enemy?.Npc.BodyOf(0) ?? 30;
            /// <summary>GetDistance: with a second value of true the height counts too, with a third one it goes from skin to skin.</summary>
            double DistanceTo(object?[] a)
            {
                if (SpotOf(V(a, 1)) is not { } to) return 0;
                double way = Lua.True(V(a, 2)) ? Spot.Far(to) : Spot.Way(to);
                return Lua.True(V(a, 3)) && V(a, 1) is Figure other ? Math.Max(0, way - Girth - other.Girth) : way;
            }
            public object? Property(int n)
            {
                if (_set.TryGetValue(n, out var set)) return set;
                if (OfAlly(n) is { } own) return own;
                if (Gleams != 0 && n == 40) return 2L; // what the program of the cast looks for
                if (RowKinds.TryGetValue(n, out var kind)) return new Lua.Table { Meta = new Lua.Table().With("__index", (Lua.Native)(a => [S.Row(Real.Uid, kind, (int)N(a, 1))])) };
                if (Dummy is null && S.F.HoldOf(Uid, n) is { } held) return held;
                if (Enemy is { } e)
                    return n switch { 16 => Spot, 282 => e.MostShell > 0 && !e.ShellBroken, 283 => e.MostShell > 0, 284 => Math.Round(e.Shell), 285 => Math.Round(e.MostShell), 1379 => e.ShellBroken ? 5L : 0L, 304 => Math.Round(e.MaxHp), 1458 => Math.Round(e.Hp), 300 => e.Hp / e.MaxHp, 88 => (long)e.Npc.Mode, 1099 => (long)e.Npc.Tid, 322 => Math.Max(1L, S.F.PlayersOn(e.Scene).Count()), 9 => (long)e.Npc.Level, 63 => e.Npc.Boss ? 3L : 0L, 15 => e.Dead ? 1L : 0L, 253 => Fights, 185 => e.Aim, 308 or 309 or 1463 => S.F.Worth(e, 303) * S.F.Buffs.AttackOf(Uid), 1461 or 1462 => S.F.Worth(e, Tanks) * S.F.Buffs.AttackOf(Uid), 2148 or 2150 => S.F.Worth(e, 4000), 2149 or 2151 => S.F.Worth(e, 4001), 218 => Girth, 216 => 1.0, 1098 => 2L, _ => Other(n) };
                var me = Real;
                if (Dummy is not null && n is 28) return me.Uid;
                if (Dummy is { Stands: true } doll && n is 304 or 1458) return Math.Round(n == 304 ? doll.Most : doll.Health);
                if (Dummy is { Stands: true } made && n == 2171) return Math.Round(made.OwnHealth);
                var r = S.F.PurseOf(me.Uid);
                switch (n)
                {
                    case 5: return (long)(me.Person?.Vocation ?? 0);
                    case 6: return (long)(me.Person?.Body ?? 1);
                    case 7: return (long)(me.Person?.Mastery ?? 0);
                    case 9: return (long)(me.Person?.Level ?? 1);
                    case 4: return (long)(me.Person?.Gender ?? 0);
                    case 15: return me.IsGone ? 1L : 0L;
                    case 16: return Spot;
                    case 185 or 448: return S.F.AimOf(me.Uid);
                    case 216: return 1.0;
                    case 218: return Girth;
                    case CloudriseReborn.World.Rescues: return (long)S.F.HeartsOn(Scene);
                    case 253: return Fights;
                    case 287: return me.Person is { } p ? From(p.Places) : new Lua.Table();
                    case 299: return Math.Round(S.F.Buffs.ShieldOf(me.Uid));
                    case 301: return r?.Qi ?? 0;
                    case 305: return r?.MaxQi ?? 100;
                    case 837: return r?.Unit ?? 1;
                    case Resources.OfPoints or Resources.OfPoints2 or Resources.OfPoints3: return r?.Has(n) ?? 0;
                    case 785: return r?.MaxPoints ?? 0;
                    case 304: return Math.Round(me.Most);
                    case 1458: return me.Health;
                    case 300: return S.F.LifeOf(me.Uid);
                    case 88: return 255L; // the difficulty belongs to the enemies
                    case 774: return S.F.MightOf(me.Uid).Total(S.F.HasteOf(me.Uid));
                    case 308 or 309 or 788 or 791 or 1461 or 1462 or 1463: return S.F.MightOf(me.Uid).Attack;
                    case 312 or 792: return S.F.MightOf(me.Uid).Healing;
                    case 313: return S.F.MightOf(me.Uid).Focus;
                    case 314: return S.F.MightOf(me.Uid).Evasion;
                    case 777: return S.F.MightOf(me.Uid).Main;
                    case 799: return S.F.MightOf(me.Uid).Physical;
                    case 800: return S.F.MightOf(me.Uid).Magical;
                    case 803: return S.F.MightOf(me.Uid).Critical;
                    case 806: return S.F.MightOf(me.Uid).CriticalBonus; // what a critical hit has more
                    case 807: return S.F.MightOf(me.Uid).CriticalHealing;
                    case 813: return Might.SeenThrough;
                    case 825 or 826 or 827: return S.F.MightOf(me.Uid).Mastery;
                    case 1098 or AnglersLevel: return 1L;
                    case 1122: return S.F.Buffs.Sum(me.Uid, Buffs.Mitigation);
                    case 1325: return S.F.PaceOf(me.Uid) * 100;
                    case 1322: return S.F._legs.GetValueOrDefault(me.Uid) is { Go: true } ? 1L : 0L;
                    case 1321: return S.F._legs.GetValueOrDefault(me.Uid)?.Space ?? 0;
                    case 232: return S.F._soaring.GetValueOrDefault(me.Uid) is { Up: true } ? 1L : 0L;
                    case 772: return S.F._breath.GetValueOrDefault(me.Uid, MaxBreath);
                    case 778: return MaxBreath;
                    case OfCharges: return new Lua.Table { Meta = new Lua.Table().With("__index", (Lua.Native)(a => [S.Charges(me, (int)N(a, 1))])) };
                    case 1377: return S.F.Buffs.Sum(me.Uid, CastTime);
                    case 303: return 1 - S.F.Buffs.Through(me.Uid);
                    case 776: return S.F.MightOf(me.Uid).Attack; // how angry he makes an enemy, before all that raises it: what a taunt adds (buff/18)
                    case Clothes: return new Lua.Table(); // the clothes over the equipment, nobody asks for more
                    case MostGearLevel: return S.F.StatsOf(me.Uid) is var worn && worn.Shown(331) is { } counts && counts < worn.Shown(GearLevel) ? counts : 0.0;
                    // Healers who pause in a fight get some of their energy back: after how long, how much at a time, how often. Only the original server knew these, they are guessed.
                    case 1480: return 3000L;
                    case 1481: return 0.01;
                    case 1482: return 1000L;
                    case WaitForSkills or WaitForQi or WaitForBeats or WaitForCasts: return S.F.WaitOf(me.Uid);
                    case Haste or HasteToo: return S.F.HasteOf(me.Uid);
                    case 1397: return (long)(Using?.Tid ?? 0);
                    default: return me.Person?.Special is { } special && special.TryGetValue(n, out double star) ? star : S.F.StatsOf(me.Uid) is var stats && (stats.Shown(n) ?? stats.Original(n)) is { } shows ? shows : Known.TryGetValue(n, out var changed) ? S.F.Buffs.Sum(me.Uid, changed) : Other(n);
                }
            }
            // Times are multiplied with the first ones. Haste is only built for players.
            static object? Other(int n) => n is WaitForSkills or WaitForQi or WaitForBeats or WaitForCasts ? 1.0 : Truths.Contains(n) ? false : Others.Contains(n) ? null : n == 1278 ? new Spot(100, 100, 180) : 0L;

            void Set(int n, object? value)
            {
                double v = Lua.Number(value) is { } number ? Lua.Real(number) : 0;
                if (n is 282 or 284 && Enemy is { } shell) { S.F.Shells(shell, n == 284 ? v : value is true ? shell.MostShell : 0, whole: n == 282); return; }
                if (Dummy is { Stands: true } creature && n == 2171 && v > 0) { creature.Live(v); return; }
                if (n == CloudriseReborn.World.Rescues) { S.F.LeaveHearts(Scene, (int)v); return; }
                value = Looks(n, value);
                if (IsPlayer && n is Resources.OfQi or Resources.OfPoints or Resources.OfPoints2 or Resources.OfPoints3 && S.F.PurseOf(Uid) is { } r)
                {
                    double was = r.Has(n);
                    r.Put(n, v);
                    S.Told(this, r, n, was);
                }
                else if (n is not (304 or 1458 or 305 or 785 or 5 or 7 or 9)) { var was = Property(n); _set[n] = value; S.Changes(Uid, n, was, value); }
            }

            public static string Key(object?[] a, int from, int to) => string.Join('.', a[from..to].Select(Lua.Show));
            /// <summary>What counts for an achievement begins at 0, the scripts of the original server had set it. Anything else is not there yet.</summary>
            public static object? Counted(string key) => key.StartsWith("Achieve.", StringComparison.Ordinal) ? 0L : null;
            object? Noted(string key) => Note(key) ?? Counted(key);
            public static double Angle(Spot from, Spot to) => (Math.Atan2(to.Y - from.Y, to.X - from.X) * 180 / Math.PI + 360) % 360;

            static readonly Dictionary<string, Lua.Native> Own = Methods<Figure>(new(OfEnemies.Concat(OfFishing).Concat(AllyMethods))
            {
                // Many programs of bosses do this too. As long as nobody has checked that they mean the right ones, only those of the classes let a player fall.
                ["Kill"] = (f, a) => { if (!f.IsPlayer) { if (f.Dummy is null) f.Perish(); } else if (IsOfClass(f.S._program)) f.S.F.LetFall(f.Uid, (int)N(a, 1), N(a, 2)); return null; },
                ["GetTeamID"] = (f, _) => f.S.F.TeamOf(f.Real.Uid) is { Length: > 1 } all ? all.Min() : null, ["GetSquadID"] = (f, _) => f.S.F.TeamOf(f.Real.Uid).Length > 1 ? (long)f.S.F.SquadOf(f.Real.Uid) : null,
                ["GetSquadOnlineMembersList"] = (f, _) => Lua.Table.Of([.. f.S.F.TeamOf(f.Real.Uid).Where(m => f.S.F.SquadOf(m) == f.S.F.SquadOf(f.Real.Uid)).Select(m => (object?)m)]),
                ["GetComputeConRatio"] = (f, a) => V(a, 1) is Figure o ? f.S.F.FocusOn(f.Real.IsPlayer ? f.S.F.MightOf(f.Real.Uid) : null, o.Real.Uid) : 1.0,
                ["GetRank"] = (f, _) => f.Enemy is { } e ? e.Npc.Boss ? 3L : e.Npc.Rank + 1L : 1L, ["CanAnimusInArea"] = (_, _) => true,
                ["GetUID"] = (f, _) => f.Uid, ["IsValid"] = (f, _) => f.Dummy is { } d ? !d.Over : f.Enemy is not null || !f.IsGone || f.S.F.PlaceOf(f.Uid) is not null, ["IsPlayer"] = (f, _) => f.IsPlayer && f.Ally is null, ["IsNpc"] = (f, _) => f.Enemy is not null || f.Ally is not null || f.Dummy is { Beast: not null },
                ["IsDummy"] = (f, _) => f.Dummy is { Beast: null }, ["IsLocal"] = (_, _) => false, ["IsClientActor"] = (_, _) => false, ["IsDead"] = (f, _) => f.IsGone, ["IsFighting"] = (f, _) => f.Fights, ["GetTID"] = (f, _) => f.Enemy?.Npc.Tid ?? f.Dummy?.Tid ?? f.Ally?.Kind.Tid ?? f.Gleams,
                ["GetMaster"] = (f, _) => f.Dummy is null ? null : f.Real, ["GetMasterActor"] = (f, _) => f.Real, ["GetDummyMaster"] = (f, _) => f.Dummy is null ? null : f.Real, ["GetMasterPlayer"] = (f, _) => f.Real is { IsPlayer: true } p ? p : null, ["GetMasterUID"] = (f, _) => f.Dummy is null ? f.Enemy?.CalledBy ?? 0L : f.Real.Uid,
                ["SetMasterUID"] = (_, _) => null, ["GetCombatPetUID"] = (f, _) => f._set.GetValueOrDefault(30) ?? 0L, ["SetCombatPetUID"] = (f, a) => { f.Set(30, N(a, 1)); return null; }, ["GetBelongerUID"] = (f, _) => f.Real.Uid, ["GetProcess"] = (f, _) => f.Dummy,
                ["GetPropertyValue"] = (f, a) => f.Property((int)N(a, 1)), ["SetPropertyValue"] = (f, a) => { f.Set((int)N(a, 1), V(a, 2)); return null; },
                ["GetSimplePlayerLink"] = (f, _) => f.Real.Person?.Name ?? "", ["IsInTeam"] = (f, _) => f.S.F.TeamOf(f.Real.Uid).Length > 1,
                ["TeamShout"] = (f, a) => { if (f.IsPlayer) f.S.F.Shouted?.Invoke(f.Uid, (int)N(a, 1), T(a, 2)); return null; }, // then for how long, and how long until the next one
                ["GetName"] = (f, _) => f.Real.Person?.Name ?? "", ["GetLevel"] = (f, _) => f.Enemy?.Npc.Level ?? f.Real.Person?.Level ?? 1, ["GetVocation"] = (f, _) => f.Real.Person?.Vocation ?? 0, ["GetGender"] = (f, _) => f.Real.Person?.Gender ?? 0, ["GetMasteryType"] = (f, _) => Mastery(f),
                ["GetHP"] = (f, _) => f.Health, ["GetHPMax"] = (f, _) => Math.Round(f.Most), ["GetHPRat"] = (f, _) => f.Most > 0 ? f.Health / f.Most : 0, ["SetHP"] = (f, a) => { if (f.Enemy is { Dead: false } e) f.S.F.Leaves(e, D(a, 1)); else if (f.IsPlayer) f.S.F.Leaves(f.Uid, D(a, 1)); return null; }, ["GetMP"] = (f, _) => f.Property(301), ["GetMPMax"] = (f, _) => f.Property(305), ["SetMP"] = (f, a) => { f.Set(301, V(a, 1)); return null; },
                // places
                ["GetPosition"] = (f, _) => f.Spot, ["GetSmoothedPosition"] = (f, _) => f.Spot, ["GetCenterPos"] = (f, _) => f.Spot, ["GetRotationAngle"] = (f, _) => f.Spot.W, ["GetYaw"] = (f, _) => f.Spot.W, ["GetHeight"] = (_, _) => 180.0, ["IsGround"] = (_, _) => true, ["IsInAir"] = (f, _) => f.Dummy is null && f.S.F.TumbleOf(f.Uid) is 1 or 2 or 3 or 7,
                ["GetDistance"] = (f, a) => f.DistanceTo(a), ["GetDistanceToPosition"] = (f, a) => SpotOf(V(a, 1)) is { } to ? f.Spot.Way(to) : 0,
                ["GetAngle"] = (f, a) => SpotOf(V(a, 1)) is { } to ? Angle(f.Spot, to) : f.Spot.W, ["GetAngleToPosition"] = (f, a) => SpotOf(V(a, 1)) is { } to ? Angle(f.Spot, to) : f.Spot.W,
                ["GetPositionByPolarCoordinates"] = (f, a) => Polar(f.Spot, D(a, 1), D(a, 2)), ["GetPosRelativeActorAngle"] = (f, a) => Polar(f.Spot, f.Spot.W + D(a, 1), D(a, 2)),
                ["GetPositionByActorCoordinates"] = (f, a) => V(a, 1) is Spot s ? Beside(f.Spot, s.X, s.Y, s.Z) : V(a, 1) is Lua.Table t ? Beside(f.Spot, D([t["fX"]], 0), D([t["fY"]], 0), D([t["fZ"]], 0)) : f.Spot,
                ["GetGroundPositionBeneath"] = (f, a) => f.Ground(SpotOf(V(a, 1)) ?? f.Spot), ["GetPositionCloseFloor"] = (f, a) => f.Ground(SpotOf(V(a, 1)) ?? f.Spot), ["GetPhysicsDetectPosition"] = (f, a) => (SpotOf(V(a, 1)) ?? f.Spot).Copy(),
                ["SetPosition"] = (f, a) => { if (SpotOf(V(a, 1)) is { } to) if (f.Dummy is { } d) d.Put(to); else if (f.Enemy is { } e) f.S.F.Slide(e, to.At(e.Map), 1); else f.Go(to, 30_000, null); return null; }, ["IsTargetInSyncRange"] = (_, _) => true, ["CanSeeTarget"] = (_, _) => true,
                // friend and enemy
                ["IsEnemy"] = (f, a) => f.Relation(V(a, 1) as Figure) < 0, ["IsFriendly"] = (f, a) => f.Relation(V(a, 1) as Figure) > 0, ["IsTeammate"] = (f, a) => V(a, 1) is Figure o && f.S.F.TeamOf(f.Real.Uid).Contains(o.Real.Uid), ["GetActorFightRelation"] = (f, a) => f.Relation(V(a, 1) as Figure),
                ["IsInPvpState"] = (f, _) => f.S.F.IsRival(f.Real.Uid), ["IsInvincible"] = (f, a) => f.S.F.Buffs.LevelOf(f.Real.Uid, Buffs.Invincible) > Math.Max(0, D(a, 1)), ["IsTransforming"] = (f, _) => f.S.IsTransformed(f.Real.Uid), ["IsRiding"] = (f, _) => f.S.F._riding.ContainsKey(f.Uid), ["IsBindingState"] = (f, _) => f.S.F.CarrierOf(f.Uid) != 0, ["IsElevatorState"] = (_, _) => false, ["HasEndureBar"] = (f, _) => f.Enemy is { MostShell: > 0 },
                ["GetTarget"] = (f, a) => f.Dummy is { Beast: not null } beast ? beast.AimOf(N(a, 1, 1)) : f.AimedAt(N(a, 1, 1)),
                ["SetTarget"] = (f, a) => { if (f.Dummy is { Beast: not null } beast) beast.Aim(N(a, 2, 1), (V(a, 1) as Figure)?.Uid ?? N(a, 1)); else if (f.Dummy is { } thing) thing.AimAt((V(a, 1) as Figure)?.Uid ?? N(a, 1)); else f.AimAt(Whom(a), N(a, 2, 1)); return null; }, ["GetTeamOnlineMembersList"] = (f, _) => Lua.Table.Of([.. f.S.F.TeamOf(f.Real.Uid).Select(m => (object?)m)]), ["GetTeamMembersList"] = (f, _) => Lua.Table.Of([.. f.S.F.TeamOf(f.Real.Uid).Select(m => (object?)m)]),
                // shape (2 a circle, 3 a part of it, 4 a box in front), place, length, width or angle. Everybody there, the programs sort them out. What it has put there as well:
                // a phantom is called back that way (1023048), and a spear that stands for a boss who cannot be taken along (1013063).
                ["GetRangeActors"] = (f, a) => f.Dummy?.Tid == FloatThing ? f.S.Gleaming(f, a) : (SpotOf(V(a, 2)) ?? f.Spot) is var at && N(a, 1, 2) is >= 3 and <= 4 and var shape
                    ? Into(V(a, 10), f.S.Near(f, 3 | Creations, at, D(a, 3) + D(a, 4), 0).Where(o => o.Spot is var p && Covers(at.At(f.Map), p.X, p.Y, p.Z, (int)shape, D(a, 3), D(a, 4), body: o.Wide, tall: o.High)))
                    : Into(V(a, 10), f.S.Near(f, 3 | Creations, at, D(a, 3), 0)),
                ["GetScene"] = (f, _) => new Stadium(f.S, f),
                // so far around him: 1 players, 2 the others, he himself as well
                ["GetActorsAround"] = (f, a) => Lua.Table.Of([.. f.S.Near(f, N(a, 2, 3) switch { 1 => 1, 2 => 2, _ => 3 }, f.Spot, D(a, 1), 0)]),
                // both mouse buttons in turn: what for, how often, in what time, a function that follows if he makes it and what it gets
                ["StartQTEMouseLeftRight"] = (f, a) => { if (f.IsPlayer) f.S.Try(f, (int)Math.Ceiling(D(a, 2, 10)), (int)D(a, 3, 5000), V(a, 5), V(a, 7)); return null; },
                ["RemoteInvokeToClient"] = (f, a) => { if (f.IsPlayer) f.S.Invoke(f, a); return null; },
                ["CancelQTEMouseLeftRight"] = (f, _) => { if (f.IsPlayer) f.S.F.GiveUp(f.Uid); return null; },
                ["GetActorThreatOrder"] = (f, a) => Array.IndexOf(f.Threats, Whom(a)) + 1,
                ["GetThreatListCount"] = (f, _) => f.Threats.Length, ["GetActorsInThreatList"] = (f, a) => Into(V(a, 1), f.Threats.Skip((int)Math.Max(0, N(a, 2, 1) - 1)).Take(N(a, 3, -1) is >= 0 and var most ? (int)most : 100).Select(p => (object?)f.S.Of(p))),
                ["GetActorThreatValue"] = (f, a) => f.Enemy?.Threat.GetValueOrDefault(Whom(a)) ?? 0,
                ["AddThreat"] = (f, a) => { f.Threaten(Whom(a), (f.Enemy?.Threat.GetValueOrDefault(Whom(a)) ?? 0) + D(a, 2)); return null; }, ["AddActorToThreatList"] = (f, a) => { f.Threaten(Whom(a), D(a, 2)); return null; },
                // buffs
                ["HasBuff"] = (f, a) => f.S.HasBuff(f.Uid, a), ["GetBuffByTID"] = (f, a) => f.S.BuffItem(f.Uid, a), ["GetBuffByUID"] = (f, a) => f.S.BuffOf(N(a, 1)) is { } act && act.Owner.Uid == f.Uid ? act.It : null, ["GetBuffs"] = (f, _) => f.S.BuffsOf(f.Uid), ["AddBuff"] = (f, a) => f.S.Give(f, (int)N(a, 1), N(a, 3) is not 0 and var from ? from : f.Real.Uid, (int)N(a, 4, 1), TimeOf(a, 5), V(a, 8) as Lua.Table, Lua.True(V(a, 2))),
                ["RemoveBuffByTID"] = (f, a) => { f.S.TakeBuffs(f.Uid, b => b.Tid == N(a, 1) && (N(a, 4) == 0 || b.From == N(a, 4)), a); return null; }, ["RemoveBuffByUID"] = (f, a) => { f.S.TakeBuffs(f.Uid, b => b.Uid == N(a, 1), a); return null; },
                ["RemoveBuffByType"] = (f, a) => { f.S.TakeBuffs(f.Uid, b => Lua.Number(f.S.Library.Row("buff", b.Tid)?["type"]) is { } type && Lua.Real(type) == N(a, 1), a); return null; },
                ["HasCrowdControl"] = (f, a) => N(a, 1) is > 0 and var bits ? f.S.F.Buffs.Under(f.Uid, (int)bits) : f.S.F.Buffs.IsHelpless(f.Uid), ["RemoveCrowdControl"] = (f, _) => { f.S.Free(f); return null; }, ["GetShieldValue"] = (f, _) => f.S.F.Buffs.ShieldOf(f.Uid),
                ["SetBuffCustomValue"] = (f, a) => { f.Remember("b:" + T(a, 1), V(a, 2)); return null; }, ["GetBuffCustomValue"] = (f, a) => f.Note("b:" + T(a, 1)),
                // passives and skills
                ["HasPassiveSkill"] = (f, a) => f.S.PassiveOf(f.Real.Uid, (int)N(a, 1)) is not null, ["GetPassiveSkill"] = (f, a) => f.S.PassiveOf(f.Real.Uid, (int)N(a, 1))?.It,
                ["AddPassiveSkill"] = (f, a) => { f.S.Teach(f.Real, (int)N(a, 1)); return null; }, ["DelPassiveSkill"] = (f, a) => { f.S.Unteach(f.Real, (int)N(a, 1)); return null; }, ["ForceDelPassiveSkill"] = (f, a) => { f.S.Unteach(f.Real, (int)N(a, 1)); return null; },
                ["GetPassiveSkillTempl"] = (f, a) => f.S.Row(f.Real.Uid, "passive", (int)N(a, 1)), ["GetSkillTempl"] = (f, a) => f.S.Row(f.Real.Uid, "skill", (int)N(a, 1)), ["GetEffectTempl"] = (f, a) => f.S.Row(f.Real.Uid, "effect", (int)N(a, 1)),
                ["GetBuffTempl"] = (f, a) => f.S.Row(f.Real.Uid, "buff", (int)N(a, 1)), ["GetDummyTempl"] = (f, a) => f.S.Row(f.Real.Uid, "dummy", (int)N(a, 1)), ["GetActiveSkillLevel"] = (f, a) => f.S.Library.Row("skill", (int)N(a, 1)) is null ? 0L : 1L,
                ["StudySkill"] = (f, a) => { f.S.F.Taught?.Invoke(f.Real.Uid, (int)N(a, 1), true); return null; }, ["ForgetSkill"] = (f, a) => { f.S.F.Taught?.Invoke(f.Real.Uid, (int)N(a, 1), false); return null; }, ["StudyPassiveSkill"] = (f, a) => { f.S.Teach(f.Real, (int)N(a, 1)); return null; }, ["ForgetPassiveSkill"] = (f, a) => { f.S.Unteach(f.Real, (int)N(a, 1)); return null; },
                ["CanRushInArea"] = (_, _) => true, ["SendErrorCode"] = (_, _) => null, ["GetSkeleton"] = (f, _) => (long)(f.Real.Person?.Body ?? 1), ["GetSkillChoiceSelection"] = (f, a) => f.Real.Person?.Picks.GetValueOrDefault(N(a, 1)) is > 0 and var pick ? (long)pick : null,
                ["GetItemListOfLocation"] = (f, a) => f.S.PiecesOf(f.Real.Uid, N(a, 1)),
                // when it is ready again, by the clock
                ["SetSkillCD"] = (f, a) => { f.S.Shift(f.Real, (int)N(a, 1), N(a, 2) - Now - f.S.F.Cooling.Left(f.Real.Uid, (int)N(a, 1)), true); return null; },
                ["IsSocialFriend"] = (_, _) => false, ["AddSocialFriendValue"] = (_, _) => null, ["GetSkillGroupSmartCast"] = (_, _) => 0L, ["GetMoveMode"] = (_, _) => 0L,
                // only the picture of its own client
                ["DoGlide"] = (_, _) => null, ["AdjustCamera"] = (_, _) => null,
                ["CanBindToMaster"] = (f, _) => f.Enemy is { Npc.Boss: false },
                // The spirit of a Fox Mage behaves as in Fight.Beasts.cs. Of the creature whose shape it has it only keeps the blow.
                ["AI_ResetNpcAITemplate"] = (f, a) => { if (f.Dummy is { Beast: not null } beast) beast.Like = (int)N(a, 1); return null; }, ["AI_SetTemplateValue"] = (_, _) => null, ["AI_GetTemplateValue"] = (_, _) => null,
                ["SetNewName"] = (_, _) => null, ["SetSelectable"] = (f, a) => { f.Set(58, Lua.True(V(a, 1))); return null; },
                ["ChooseSkillGroupInSet"] = (f, a) => { if (f.IsPlayer) f.S.Place(f.Uid, N(a, 1), N(a, 2)); return null; },
                ["GetUsingSkill"] = (f, _) => f.Using?.It, ["CancelUsingSkill"] = (f, _) => { f.Breaks(); return null; }, ["StopCasting"] = (f, _) => { f.Breaks(); return null; },
                ["CastSkillByTID"] = (f, a) => f.S.Order(f, (int)N(a, 1), V(a, 2) ?? f.S.F.AimOf(f.Real.Uid), V(a, 3), V(a, 6) as Lua.Table), ["StartKeepCombo"] = (_, _) => null,
                ["AddCDs"] = (f, a) => { f.S.Shift(f.Real, (int)N(a, 1), N(a, 2), Lua.True(V(a, 4))); return null; }, ["GetSkillCDRemainMS"] = (f, a) => f.S.F.Cooling.Left(f.Real.Uid, (int)N(a, 1)),
                ["GetSkillCD"] = (f, a) => f.S.F.Cooling.Left(f.Real.Uid, (int)N(a, 1)) is > 0 and var left ? Now + left : 0L, ["GetSkillCDDuration"] = (f, a) => f.S.Row(f.Real.Uid, "skill", (int)N(a, 1))?["cd"] ?? 0L,
                ["AddChargeLayers"] = (f, a) => { f.S.Recharge(f.Real, (int)N(a, 1), (int)N(a, 2), 0); return null; }, ["AddChargeTimes"] = (f, a) => { f.S.Recharge(f.Real, (int)N(a, 1), 0, N(a, 2)); return null; },
                // what the programs remember of somebody
                ["GetCombatCustomValue"] = (f, a) => f.Note("c:" + Key(a, 1, Math.Min(3, a.Length))), ["SetCombatCustomValue"] = (f, a) => { f.Remember("c:" + Key(a, 1, Math.Min(3, a.Length)), V(a, 3), D(a, 4)); return null; },
                ["GetCustomValue"] = (f, a) => f.Noted(Key(a, 1, a.Length)), ["SetCustomValue"] = (f, a) => { if (a.Length > 2) f.Remember(Key(a, 1, a.Length - 1), a[^1]); return null; }, ["DeleteCustomValues"] = (f, a) => { f.Remember(Key(a, 1, a.Length), null); return null; },
                ["SetTeamCustomData"] = (_, _) => null, ["AddCollection"] = (_, _) => null, ["RemoveCollection"] = (_, _) => null, ["IsAchieveComplete"] = (_, _) => false, ["AddAchieveProgress"] = (_, _) => null,
                // things put somewhere
                ["GetDummys"] = (f, _) => Lua.Table.Of([.. f.Real.Things.Where(d => d.Beast is null).Select(d => (object?)d.Body)]), ["GetDummyData"] = (f, a) => V(a, 1) is { } key ? f.Dummy?.Row[key] : null, ["SetDummyData"] = (f, a) => { if (f.Dummy is { } d && V(a, 1) is { } key) d.Row[key] = V(a, 2); return null; },
                ["GetDummyCustomData"] = (f, _) => f.Dummy?.Custom, ["SetDelayRemoveTimeMS"] = (f, a) => { f.Vanish(Math.Max(1, D(a, 1))); return null; }, ["Remove"] = (f, _) => { f.Vanish(1); return null; }, ["GetOwner"] = (f, _) => f.Real,
                ["GetRemainingRemoveTimeMS"] = (f, _) => f.Dummy is { } d ? Math.Max(0, d.Ends - Clock) : 1000L, ["GetDummyTrackingTarget"] = (f, _) => f.Dummy?.Prey ?? f.Real.Target, ["SetDummyCollisionInterval"] = (f, a) => { if (f.Dummy is { } d) d.Row["collision_interval"] = V(a, 1); return null; }, ["SetTimer"] = (f, a) => { if (V(a, 2) is { } does) f.Wait(D(a, 1), does, V(a, 3), V(a, 4) as string); return null; }, ["KillTimer"] = (f, a) => { f._timers.Remove(T(a, 1)); return null; },
                ["GetChargeLayers"] = (f, a) => f.S.Charges(f.Real, (int)N(a, 1))?["curr_layer"] ?? 0L, ["GetPassiveSkillLevel"] = (f, a) => f.S.PassiveOf(f.Real.Uid, (int)N(a, 1)) is null ? 0L : 1L, ["IsOnWater"] = (_, _) => false,
                ["TryStop"] = (f, _) => { if (f.IsPlayer) f.S.F.StopSteps(f.Uid); return null; }, ["SetBindMaster"] = (f, a) => { if (f.Dummy is null) f.S.F.Tie(f.Uid, Whom(a), (int)N(a, 2), D(a, 4), Wired(V(a, 3)), Wired(V(a, 5)), Wired(V(a, 6)), Wired(V(a, 7))); return null; },
                // who sits on him, and on a mount of his own
                ["UnSetAllBindServerSlave"] = (f, _) => { f.S.F.UntieAll(f.Uid); return null; }, ["UnSetAllBindings"] = (f, _) => { if (f.Dummy is null) { f.S.F.UntieAll(f.Uid); f.S.F.Untie(f.Uid); } return null; }, ["UnSetBindClientMaster"] = (f, _) => { if (f.IsPlayer) f.S.F.Dismount(f.Uid); return null; },
                ["SetTimer"] = (f, a) => { if (V(a, 2) is { } does) f.Wait(D(a, 1), does, V(a, 3), V(a, 4) is { } key ? Lua.Show(key) : null); return null; }, ["KillTimer"] = (f, a) => { f._timers.Remove(Lua.Show(V(a, 1))); return null; },
                ["UnSetBindMaster"] = (f, _) => { if (f.Dummy is null) f.S.F.Untie(f.Uid); return null; }, ["GetBindMasterUID"] = (f, _) => f.S.F.CarrierOf(f.Uid) is > 0 and var on ? on : null, ["AddBuffExtendTime"] = (f, a) => { f.S.Prolong(f, (int)N(a, 1), N(a, 3) is not 0 and var from ? from : f.Real.Uid, (int)N(a, 4, 1), (int)N(a, 5), V(a, 2) as Lua.Table); return null; }, ["SetReviveHelpInfo"] = (_, _) => null, ["RotateToActor"] = (_, _) => null,
                // The client moves its own figure, and players are not moved by others yet. How enemies and things move is in Fight.Scripted.cs.
                ["SetUncontrolable"] = (f, a) => { if (f.Enemy is { } e) e.NextAct = Lua.True(V(a, 1)) ? Math.Max(e.NextAct, Environment.TickCount64 + (long)D(a, 2)) : Environment.TickCount64; return null; }, ["PlayerStopMove"] = (f, _) => { if (f.IsPlayer) f.S.F.StopSteps(f.Uid); return null; },
                // for how long, to whom or where to, how fast in percent of the usual pace, by how much off, and how fast upwards. Without anything it is over.
                ["PassiveMoveToActor"] = (f, a) => { if (f.IsPlayer && V(a, 2) is Figure o) f.S.F.Draw(f.Uid, SeenAs(o), D(a, 4), D(a, 3), D(a, 5), (int)D(a, 1)); return null; },
                ["PassiveMoveWithDirection"] = (f, a) => { if (f.IsPlayer) f.S.F.Draw(f.Uid, 0, D(a, 2), D(a, 3), D(a, 4), (int)D(a, 1)); return null; },
                ["ResetActionState"] = (f, _) => { if (f.Dummy is null) f.S.F.Stands(f.Uid); return null; }, ["JumpDir"] = (_, _) => null,
                ["AddJumpParams"] = (_, _) => null, ["RemoveJumpParams"] = (_, _) => null, ["ModifyBuffUIShow"] = (_, _) => null, ["SetPlaneMasterUID"] = (_, _) => null, ["EnterPlayerPlane"] = (_, _) => null, ["SyncRandom"] = (f, a) => f.S.RollSame(f.Dummy, a, 1),
            });

            public Spot Ground(Spot at) => new(at.X, at.Y, Floor.At(Map, at.X, at.Y, at.Z), at.W);
            static long Mastery(Figure f) => f.Real.Person is { } p ? Combat.RoleOf(p.Vocation, p.Mastery) : 3;
        }

        /// <summary>The map or copy somebody is on. Whom it knows and what it remembers is in Fight.Scripted.cs.</summary>
        sealed partial class Stadium(Stage s, Figure who) : Thing(s)
        {
            protected override Dictionary<string, Lua.Native> All => Own;
            static readonly Dictionary<string, Lua.Native> Own = Methods<Stadium>(new(OfEnemies)
            {
                ["GetTID"] = (t, _) => t.Who.Map, ["GetRealFishPosition"] = (t, a) => SpotOf(V(a, 1)) is { } at ? t.S.Afloat(t.Who, at, D(a, 2)) : null, ["IsPlayerObstructFish"] = (_, _) => false,
                ["GetSceneType"] = (t, _) => Dungeons.All.ContainsKey(t.Who.Map) ? 1L : 0L, ["IsInstance"] = (t, _) => Dungeons.All.ContainsKey(t.Who.Map), ["IsArena"] = (_, _) => false, ["IsRaid"] = (_, _) => false, 
                ["GetAllPlayersAndFightNpcNonwild"] = (t, _) => Lua.Table.Of([.. t.S.Near(t.Who, 3, t.Who.Spot, 5000, 0).Where(f => f.IsPlayer)]),
            });
            Figure Who => who;
        }
        /// <summary>A whole number from the first to the second value, or a share without values.</summary>
        object RollSame(Act? act, object?[] a, int first)
        {
            while (act is not (null or SkillAct or ShotAct)) act = act.Source;
            if ((act as SkillAct)?.Same is not { } same && (same = (act as ShotAct)?.Same) is null) return Roll(a, first);
            return Lua.Number(V(a, first)) is double || Lua.Number(V(a, first + 1)) is double ? same.Between(D(a, first), D(a, first + 1)) : same.Between(N(a, first), N(a, first + 1));
        }

        object Roll(object?[] a, int first) => a.Length <= first ? (object)Dice.NextDouble() : Dice.NextInt64(N(a, first), Math.Max(N(a, first), N(a, first + 1)) + 1);

        static Spot Polar(Spot from, double angle, double way) => new(from.X + Math.Cos(angle * Math.PI / 180) * way, from.Y + Math.Sin(angle * Math.PI / 180) * way, from.Z, from.W);
        /// <summary>So far ahead, to the left and up from a place, seen in its direction.</summary>
        static Spot Ahead(Spot at, double x, double y, double z)
        {
            double turn = at.W * Math.PI / 180;
            return new(at.X + x * Math.Cos(turn) - y * Math.Sin(turn), at.Y + x * Math.Sin(turn) + y * Math.Cos(turn), at.Z + z, at.W);
        }
        static Spot Beside(Spot at, double x, double y, double z)
        {
            double turn = (at.W - 90) * Math.PI / 180;
            return new(at.X + x * Math.Cos(turn) - y * Math.Sin(turn), at.Y + x * Math.Sin(turn) + y * Math.Cos(turn), at.Z + z, at.W);
        }

        // ---- Whom an effect hits, and what it does ----

        /// <summary>Everybody near a place: 1 players, 2 enemies, 3 both, with 4 also things somebody has put there.</summary>
        const int Creations = 8; // of the kinds for Near: what somebody has put there and what stands there for him
        IEnumerable<Figure> Near(Figure by, int kinds, Spot at, double radius, double angle)
        {
            int scene = by.Scene;
            var all = new List<Figure>();
            if ((kinds & 2) != 0) all.AddRange(F._enemies.Values.Where(e => e.Scene == scene && !e.Dead && (!by.Real.IsPlayer || F.Meets(by.Real.Uid, e))).Select(e => Of(e.Npc.Uid)!));
            var foe = F.FoeOf(by.Real.Uid);
            all.AddRange(F.TroopOn(scene).Where(p => !F._fallen.ContainsKey(p) && (kinds & (p == foe ? 2 : 1)) != 0).Select(Of).OfType<Figure>());
            if ((kinds & 4) != 0) all.AddRange(_figures.Values.Where(f => f.Dummy is { Over: false } && f != by && f.Scene == scene));
            else if ((kinds & Creations) != 0) all.AddRange(by.Real.Things.Where(d => !d.Over && d.Body != by).Select(d => d.Body));
            var place = at.At(by.Map);
            return all.Where(o => o.Spot is var p && Covers(place, p.X, p.Y, p.Z, angle is > 0 and < 360 ? 3 : 2, radius, angle, body: o.Wide, tall: o.High)).OrderBy(o => o.Spot.Way(at)).ToArray();
        }

        /// <summary>The nearest enemy in front of somebody.</summary>
        Figure? InFront(Figure who, double reach) => who.Real.Enemy is not null ? null : Near(who, 2, who.Spot, reach, 90).FirstOrDefault();

        /// <summary>Whom an effect works on (TARGET_RELATION): 0 everybody, 1 enemies, 2 friends, 3 neither of them, 4 and 6 the own group, 5 only itself, 7 the group of the target.</summary>
        bool Suits(Figure by, Figure t, int whom) => whom switch
        {
            1 => by.Relation(t) < 0,
            2 or 7 => by.Relation(t) > 0,
            3 => by.Relation(t) == 0,
            4 => t.Real == by.Real || (by.Real.IsPlayer ? F.TeamOf(by.Real.Uid).Contains(t.Real.Uid) : by.Relation(t) > 0),
            6 => InSquad(by, t),
            5 => t == by || t == by.Real,
            _ => true,
        };

        /// <summary>Whether somebody is one of the five of a raid another one belongs to, or that one himself (TARGET_RELATION_SQUADMATE).</summary>
        bool InSquad(Figure of, Figure t) => t.Real == of.Real || of.Real.IsPlayer && F.TeamOf(of.Real.Uid).Contains(t.Real.Uid) && F.SquadOf(of.Real.Uid) == F.SquadOf(t.Real.Uid);

        List<Figure> Reach(EffectAct e)
        {
            double D(string name) => Lua.Number(e.Row[name]) is { } n ? Lua.Real(n) : 0;
            int range = (int)D("range_type"), whom = (int)D("target_relation");
            var by = e.Owner;
            if (by.Real.Enemy is { } from) return ReachOf(from, e, D);
            if (OnlyHere.Contains(e.Tid) && e.Target is { IsGone: false } goal && goal.Scene == by.Scene) return [goal]; // it takes the player there and does nothing to the target
            // A help for one meant for the enemy that is chosen goes to the player itself.
            bool help = whom is 2 or 4 or 5 or 6 or 7;
            var target = e.Target is { } chosen && help && by.Relation(chosen) < 0 ? by.Real : e.Target;
            bool lying = ((int)D("target_type") & Lying) != 0;
            bool Works(Figure t) => t != e.Spared && (!t.IsGone || lying && t.IsPlayer) && t.Scene == by.Scene && (Suits(by, t, whom) || t == target && t.Dummy is { Stands: true } own && own.Owner == by.Real) && (whom != 7 || InSquad(target ?? by.Real, t)) && Fits(e, t);
            if (range <= 1) return target is not null && Works(target) ? [target] : help && target is null && Works(by.Real) ? [by.Real] : [];
            if (whom == 5) return Works(by.Real) ? [by.Real] : [];
            // As in combat/module/effect, get_effect_center_pos: around where the target is now. Only an effect that is meant for a place (1) counts from there. The client of a
            // player tells its own place along with every skill for a target, so what hits around the target has hit nothing from further away.
            int needs = (int)D("target_require");
            if ((needs == 1 ? e.At : (target ?? (needs == 2 ? null : e.Front))?.Spot)?.Copy() is not { } at) return [];
            double a = D("range_param1"), b = D("range_param2");
            if (range == 5 && target is not null) // from where it starts to its target
            {
                var to = target.Spot;
                at = e.Front.Spot.Copy();
                (at.W, a) = (Math.Atan2(to.Y - at.Y, to.X - at.X) * 180 / Math.PI, at.Way(to));
            }
            double turn = at.W * Math.PI / 180, x = D("range_offset_x"), y = D("range_offset_y");
            var center = new Spot(at.X + x * Math.Cos(turn) - y * Math.Sin(turn), at.Y + x * Math.Sin(turn) + y * Math.Cos(turn), at.Z + D("range_offset_z"), (at.W + D("range_offset_w") + 360) % 360).At(by.Map);
            var near = new List<Figure>();
            if (!help && !e.OfPlace) near.AddRange(F._enemies.Values.Where(o => o.Scene == by.Scene && !o.Dead && !o.Airy && (!by.Real.IsPlayer || F.Meets(by.Real.Uid, o))).Select(o => Of(o.Npc.Uid)!));
            if (whom != 1) near.AddRange(F.TroopOn(by.Scene).Select(Of).OfType<Figure>()); else if (F.FoeOf(by.Real.Uid) is { } foe && Of(foe) is { } other) near.Add(other);
            // Whoever is aimed at counts a little further away: the client lets a skill begin from 4 metres whose area is 3 metres deep and takes the player there, and what it tells of his way comes later.
            var prey = e.Root is SkillAct skill ? Of(skill.Target) : target;
            return [.. near.Where(o => Touches(center, o, range, D, a + (o == prey ? Generous : 0), b) && Works(o)).OrderByDescending(o => o == target).ThenBy(o => o.Spot.Way(at)).Take(Math.Clamp((int)D("max_effected"), 1, 100))];
        }
        const double Generous = 60; // an estimate

        /// <summary>Whether the area of an effect touches somebody. How far it reaches down and up is in its row too.</summary>
        static bool Touches(Place center, Figure o, int range, Func<string, double> D, double a, double b)
        {
            double low = D("lower_deviation"), high = D("upper_deviation");
            if (low == 0 && high == 0) (low, high) = (-200, 400);
            return o.Spot is var p && Covers(center, p.X, p.Y, p.Z, range, a, b, D("range_param3"), o.Wide, low, high, o.High);
        }

        const int Lying = 32; // of target_type: players who have fallen, 1 are those who stand

        /// <summary>The conditions of an effect for whoever it hits and for the one who does it, its chance in percent, and which kind of figure it is for (combat_require of the client).</summary>
        bool Fits(EffectAct e, Figure t)
        {
            if (Lua.Number(e.Row["target_type"]) is long and > 0 and var kinds && (t.IsPlayer ? kinds & (t.IsGone ? Lying : 1) : t.Enemy is not null ? kinds & 66 : 1) == 0) return false;
            if (Lua.Number(e.Row["probability"]) is { } chance && Lua.Real(chance) is > 0 and < 100 and var percent && Dice.NextDouble() * 100 >= percent) return false;
            for (int i = 1; i <= 3; i++) if (!Meets(e, t, e.Row["condition_type" + i], e.Row["condition_params" + i] as Lua.Table)) return false;
            return Meets(e, e.Owner.Real, e.Row["self_condition_type"], e.Row["self_condition_params"] as Lua.Table);
        }

        /// <summary>The properties conditions ask for, by the names in the rows.</summary>
        static readonly Dictionary<string, int> Asked = new() { ["prop_base_mitigation"] = 1122, ["prop_base_stealth"] = 20, ["prop_combat_state_unstoppable_lv"] = 279, ["prop_base_templ_id"] = 1099, ["prop_npc_difficulty"] = 88 };

        /// <summary>1 compares a property (name, how, a share, value), 2 he has a buff (which, how many, 1 only one's own), 3 he is not the one it is aimed at, 6 he does not have the buff.</summary>
        bool Meets(EffectAct e, Figure t, object? type, Lua.Table? how)
        {
            double Of(long n) => how?[n] is string text ? double.TryParse(text, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double v) ? v : 0 : Lua.Number(how?[n]) is { } number ? Lua.Real(number) : 0;
            switch (Lua.Number(type) is long kind ? kind : 0)
            {
                case 1:
                    if (how?[1L] is not string name || !Asked.TryGetValue(name, out int property) || how[3L] is string and not "") return true;
                    double has = t.Property(property) switch { true => 1, false => 0, var v => Lua.Number(v) is { } number ? Lua.Real(number) : 0 };
                    return how[2L] switch { ">" => has > Of(4), "<" => has < Of(4), "=" => has == Of(4), _ => true };
                case 2: return Has();
                case 3: return t != e.Target;
                case 6: return !Has();
                default: return true;
            }
            bool Has() => F.Buffs.Find(t.Uid, (int)Of(1), Of(3) == 1 ? e.Owner.Real.Uid : 0) is { } b && (b.Time == 0 || b.Ends > Buffs.Now) && b.Stack >= Of(2);
        }

        /// <summary>What has been counted becomes real.</summary>
        void Apply(EffectAct e, Figure by, Figure target, Enemy? enemy, Lua.Table r, Combat.Jolt? jolt = null)
        {
            double Of(string name) => Lua.Number(r[name]) is { } n ? Lua.Real(n) : 0;
            bool Is(string name, bool what) => r[name] is bool b && b == what;
            var root = e.Root;
            bool buff = root.Kind == 2;
            int kind = root == e ? 1 : (int)SourceKind(root); // the client looks the number up in the table of this kind
            double hp = Of("hp");
            if (target.Dummy is { Stands: true } doll) { if (hp <= -1) doll.Suffer(by.Uid, -hp, root.Tid, e.Tid, Lua.True(r["is_cri"]), buff); return; }
            long broken = (long)Of("counter_tid"); // the skill it has broken off
            if (enemy is not null)
            {
                if (!by.IsPlayer) { if (hp >= 1) F.Mend(enemy, hp); if (e.Row["resource"] is 10L) F.Dent(enemy, -Of("endure_bar")); return; }
                F.Engage(enemy, by.Uid);
                double dent = Math.Max(0, -Of("endure_bar"));
                if (hp >= 0) { F.Dent(enemy, dent); return; }
                F.Lose(enemy, by.Uid, Math.Round(-hp), Lua.True(r["is_cri"]), root.Tid, e.Tid, buff, F._died, ThreatOf(e.Row), dent, kind, jolt, !Is("is_con", false), broken);
                return;
            }
            if (hp <= -1 && (by.Enemy is not null || e.OfPlace || F.Foes(by.Uid, target.Uid))) F.Harm(target.Uid, e.OfPlace ? target.Uid : by.Uid, Math.Round(-hp), Lua.True(r["is_cri"]), root.Tid, e.Tid, buff, F._fell, r, kind, jolt, !Is("is_con", false), broken);
            if (hp >= 1)
            {
                r["hp_over"] = Math.Max(0, hp - (target.Most - target.Health)); // more than was missing
                F.Heal(target.Uid, (int)Math.Min(hp, int.MaxValue), by.Uid, root.Tid, e.Tid, buff, ThreatOf(e.Row), kind, Lua.True(r["is_cri"]), e.Row["effect_type"] is 9L);
            }
            foreach (var (name, property) in new[] { ("mp", Resources.OfQi), ("kp", Resources.OfPoints), ("kp2", Resources.OfPoints2), ("kp3", Resources.OfPoints3) })
                if (Of(name) is not 0 and var more && F.PurseOf(target.Uid) is { } own)
                {
                    double was = own.Has(property);
                    own.Put(property, was + more);
                    Told(target, own, property, was);
                }
            if (Of("add_shield") >= 1 && Lua.Number(e.Row["shield_buff_tid"]) is long and > 0 and var carrier)
            {
                F.Buffs.Protect(target.Uid, (int)carrier, Of("add_shield") * F.StrengthOn(target.Uid), target.Most, by.Uid);
                F.Pace(target.Uid);
            }
        }

        static (double, double) ThreatOf(Lua.Table row) => (Lua.Number(row["threat_rate"]) is { } rate ? Lua.Real(rate) : 1, Lua.Number(row["threat_rate_main"]) is { } own ? Lua.Real(own) : 0);

        /// <summary>
        /// What an effect adds: 1 pushes or pulls, 2 gives a buff, 3 and 4 move an enemy, 6 leaves a thing on the ground, 7 calls a helper, 9 drives out what can be driven out,
        /// 10 takes a buff, 11 frees, 13 gives one with
        /// a time first, 14 brings to one's feet, 16 stops a skill, 17 and 18 draw along. Without a target it is meant for a place.
        /// </summary>
        void Add(EffectAct e, Figure by, Figure? target)
        {
            if (target is { IsGone: true }) return;
            for (int i = 1; i <= 4; i++)
            {
                var p = e.Row["addition_params" + i] as Lua.Table;
                int At(long n) => Lua.Number(p?[n]) is { } v ? (int)Lua.Real(v) : 0;
                switch (Lua.Number(e.Row["addition_result" + i]))
                {
                    case 3L or 4L when p is not null: Leap(e, e.Owner, target, p, Lua.Number(e.Row["addition_result" + i]) is 3L); break;
                    case 6L or 7L when p is not null && (target ?? by) is var from: Leaves(e, by, from, p, Lua.Number(e.Row["addition_result" + i]) is 7L, target is null ? e.At : null); break;
                    case not null when target is null: break;
                    case 2L when At(1) > 0: Give(target, At(1), e.Belonger, Math.Max(1, At(2)), At(3)); break;
                    case 13L when At(1) > 0: Give(target, At(1), e.Belonger, Math.Max(1, At(3)), At(2)); break;
                    case 9L: DriveOut(target, by); break;
                    case 10L when At(1) > 0: F.Buffs.Lose(target.Uid, At(1), Math.Max(0, At(2))); break;
                    case 11L: Free(target); Give(target, 62, target.Uid, 1, 0); break; // and nothing holds him for a moment
                    case 14L: F.Stands(target.Uid); break;
                    case 16L: F.Stop(target.Uid); break;
                    case 1L when p is not null && !F.IsFirm(target.Uid, 0) && !(At(4) == 1 && F.IsStunned(target.Uid)):
                        F.Push(target.Uid, SeatOf(by, e), Real(p, 1), Real(p, 2), p[3L] is "相对", Math.Max(1, At(5)));
                        break;
                    case 17L when p is not null && target.IsPlayer: F.Draw(target.Uid, SeenAs(by), Real(p, 3), Real(p, 2), Real(p, 4), At(1)); break;
                    case 18L when p is not null && target.IsPlayer: F.Draw(target.Uid, 0, Real(p, 2), Real(p, 3), Real(p, 4), At(1)); break;
                }
            }
        }

        static double Real(Lua.Table p, long n) => Lua.Number(p[n]) is { } v ? Lua.Real(v) : 0;
        /// <summary>From where an effect pushes: the thing on the ground it comes from, or whoever uses it.</summary>
        static Place SeatOf(Figure by, EffectAct e) => (e.Front != e.Owner ? e.Front : e.Owner.Dummy is null ? by : e.Owner).Spot is var at ? at.At(by.Map) : null!;
        static long SeenAs(Figure who) => who.Dummy is { Shown: false } ? who.Real.Uid : who.Uid;

        /// <summary>
        /// A healer takes away what can be driven out: the table of the buffs says how many stacks each loses that way, below zero all of them (stack_lose_on_driven_out). The
        /// program of the buff hears why it ends, some of them do something then. Everybody it concerns hears of each one (event 35): the buff, its kind, whom it was on, who had
        /// given it, who has driven it out and how many stacks.
        /// </summary>
        void DriveOut(Figure who, Figure by)
        {
            foreach (var b in F.Buffs.AllOf(who.Uid))
            {
                var row = BuffOf(b.Uid)?.Row ?? Row(b.From, "buff", b.Tid);
                if (Lua.Number(row?["stack_lose_on_driven_out"]) is not { } tells || (int)Lua.Real(tells) is not (not 0 and var loses) || F.Buffs.ByUid(who.Uid, b.Uid) is not { } now) continue;
                int gone = loses < 0 ? now.Stack : Math.Min(now.Stack, loses);
                F.Buffs.Alter(who.Uid, b.Uid, stack: now.Stack - gone, why: Buffs.DrivenOut);
                foreach (long uid in new[] { who.Uid, by.Uid, b.From }.Distinct()) Emit(uid, 35, b.Uid, (long)b.Tid, who.Uid, b.From, by.Uid, (long)gone);
            }
            if (who.IsPlayer) F.Pace(who.Uid);
        }

        /// <summary>Whoever is held by something is free again.</summary>
        void Free(Figure who) { foreach (var b in F.Buffs.AllOf(who.Uid)) if (Buffs.KindOf(b.Tid) is { Control: not 0 }) F.Buffs.Alter(who.Uid, b.Uid, stack: 0, why: Buffs.DrivenOut); }

        public void Give(long pid, int buff, long from, int ms, Lua.Table? along = null) => Safely($"buff {buff}", () => Give(Player(pid), buff, from, 1, ms, along));
        /// <summary>An enemy gives himself a buff, also one no skill leads to.</summary>
        public void Take(Enemy e, int buff, int ms, int stacks = 1) => Safely($"buff {buff}", () => { if (Of(e.Npc.Uid) is { } who) Give(who, buff, e.Npc.Uid, stacks, ms); });
        Lua.Table? _along; // what a program gives a buff along
        public Item? Give(Figure who, int tid, long from, int stack, int time, Lua.Table? custom = null, bool stays = false)
        {
            // Some of what belongs to a player for ever may come to one who has fallen, and some only to those who fight in one of the two ways of their class.
            if (who.IsGone && (who.Enemy is not null || Library.Row("buff", tid) is not { } gone || gone["die_clean"] is not (0L or null))) return null;
            if (tid == Combat.Rescue) { if (who.IsPlayer) F.RaisedByProgram(who.Uid, from); return null; }
            if (who.Real.Person is { } person && Lua.Number(Library.Row("buff", tid)?["owner_mastery"]) is { } way && Lua.Real(way) is not 0 and var only && only != person.Mastery + 1) return null;
            // These three are not buffs of the usual kind: he is lifted, thrown down or away.
            if (tid is 20 or 21 or 22)
            {
                if (who.Dummy is not null) return null;
                double With(string name) => Lua.Number(custom is null ? null : custom[name]) is { } v ? Lua.Real(v) : 0;
                bool useless = custom is not null && custom["bHasQTE"] is false;
                double Value(int n) => (tid, n) switch
                {
                    (21, 1) => With("Duration") is > 0 and var ms ? ms : time, (21, 2) => useless ? 1 : 0,
                    (22, 1) => With("Distance"), (22, 2) => With("Height"), (22, 3) => With("Duration"), (22, 4) => With("DownTime"), (22, 5) => With("YawOffset"), _ => 0,
                };
                F.Topple(who.Uid, (Of(from) ?? who).Spot.At(who.Map), tid - 19, Value);
                return null;
            }
            if (Buffs.KindOf(tid) is null)
            {
                if (Library.Buff(tid) is not { } kind) { Tell($"buff {tid} is not known"); return null; }
                Combat.Learn(tid, kind);
            }
            // The effect has said how much it breaks. The program of the buff gets the very table, with whatever is in it, the clients what can be written down.
            var before = _along;
            _along = custom;
            Buffs.Active? given;
            try { given = F.Bless(who.Uid, from, [new(tid, stack, time) { Values = custom is null ? null : Wired(custom, 0), Stays = stays }], dents: false); }
            finally { _along = before; }
            return given is null ? null : BuffOf(given.Uid)?.It as Item;
        }

        /// <summary>
        /// A program takes buffs away (combat/combat_interface of the client): one stack of each if it does not say how many (2), below 0 all of them, and for good if it says so (3).
        /// </summary>
        void TakeBuffs(long who, Func<Buffs.Active, bool> which, object?[] a)
        {
            int stacks = (int)Math.Clamp(N(a, 2, 1), -1, int.MaxValue);
            if (stacks == 0) return;
            foreach (var b in F.Buffs.AllOf(who).Where(which))
                if (F.Buffs.ByUid(who, b.Uid) is { } now) F.Buffs.Alter(who, b.Uid, stack: stacks < 0 ? 0 : now.Stack - stacks, why: Lua.True(V(a, 3)) ? Buffs.ForGood : Buffs.Taken);
        }

        /// <summary>The time of a buff that a program gives: how long it lasts (at), how long in all, or until when.</summary>
        static int TimeOf(object?[] a, int at) =>
            (int)Math.Clamp(N(a, at) != 0 ? N(a, at) : N(a, at + 1) != 0 ? N(a, at + 1) : N(a, at + 2) > 0 ? Math.Max(1, N(a, at + 2) - Now) : 0, 0, int.MaxValue);

        void Lasts(BuffAct buff, int ms, bool inAll)
        {
            if (ms > 0 && inAll && buff.Buff is { Ends: > 0 } b) ms = (int)Math.Max(1, ms - (b.Time - (b.Ends - Buffs.Now)));
            F.Buffs.Alter(buff.Owner.Uid, buff.Buff.Uid, time: ms);
        }

        /// <summary>Gives a buff. One that is still there does not begin anew, it lasts so much longer (AddBuffExtendTime, a function of the original server: read from those who call it).</summary>
        void Prolong(Figure who, int tid, long from, int stack, int time, Lua.Table? custom)
        {
            if (F.Buffs.Find(who.Uid, tid) is not { Ends: > 0 } there || Buffs.KindOf(tid) is not { } kind) { Give(who, tid, from, stack, time, custom); return; }
            long left = Math.Max(0, there.Ends - Buffs.Now) + (time > 0 ? time : kind.Time);
            F.Buffs.Alter(who.Uid, there.Uid, Math.Clamp(there.Stack + stack, 1, Math.Max(1, kind.Stacks)), (int)Math.Min(left, int.MaxValue));
        }

        /// <summary>A program notes something on a buff. The clients run its program as well and need numbers, texts and actors from it.</summary>
        void Noted(Act act, string key, object? value)
        {
            if (act is BuffAct { Over: false } b && value is long or double or bool or string or null && F.SceneOf(b.Owner.Uid) is { } scene && Buffs.KindOf(b.Tid) is { Shown: true, Script: true })
                F.Say(scene, b.Owner.Real.Uid, CloudriseReborn.World.BuffNote(b.Owner.Uid, b.Buff.Uid, key, value));
        }

        bool HasBuff(long who, object?[] a) => F.Buffs.AllOf(who).Any(b => b.Tid == N(a, 1) && b.Stack >= N(a, 2, 1) && (N(a, 3) == 0 || b.From == N(a, 3)));
        Item? BuffItem(long who, object?[] a) => F.Buffs.Find(who, (int)N(a, 1), N(a, 2)) is { } b ? ItemOf(who, b) : null;
        Item? ItemOf(long who, Buffs.Active b)
        {
            if (BuffOf(b.Uid) is { } act) return act.It as Item;
            // Given before the programs ran
            return Of(who) is { } owner && Library.Row("buff", b.Tid) is not null ? (_buffs[b.Uid] = new BuffAct(this, owner, b)).It as Item : null;
        }
        Lua.Table BuffsOf(long who) { var t = new Lua.Table(); foreach (var b in F.Buffs.AllOf(who)) if (ItemOf(who, b) is { } it) t[b.Uid] = it; return t; }

        // ---- Costs, cooldowns, charges ----

        void Pay(Figure who, Lua.Table row)
        {
            PayInBuffs(who, row);
            if (F.PurseOf(who.Uid) is not { } r) return;
            var costs = new List<Combat.Cost>();
            foreach (var (n, kind) in (row["cost_property"] as Lua.Table)?.Pairs() ?? [])
                if (Resources.Named(kind as string) is > 0 and var of && Lua.Number((row["cost_point_value"] as Lua.Table)?[n]) is { } value && Lua.Real(value) > 0)
                    costs.Add(new(of, (int)(Lua.Number((row["cost_point_type"] as Lua.Table)?[n]) is { } type ? Lua.Real(type) : 1), Lua.Real(value) * (of == Resources.OfQi ? Math.Max(0, 1 + F.Buffs.Sum(who.Uid, QiCost)) : 1)));
            if (costs.Count == 0) return;
            var before = costs.Select(c => c.Of).Distinct().Select(of => (Of: of, Was: r.Has(of))).ToArray();
            r.Pay([.. costs]);
            foreach (var (of, was) in before) if (was != r.Has(of)) Told(who, r, of, was);
            foreach (var c in costs) if (c.Of == Resources.OfHealth) F.Bleed(who.Uid, c.Kind switch { 1 => c.Value, 2 => who.Most * c.Value / 100, 3 => who.Health * c.Value / 100, _ => 0 });
        }

        /// <summary>
        /// Some skills use up what others have left behind: five petals for one, a blessing for the next (cost_buff_id, in the client's combat_require). A number of 0 means that
        /// the buff only has to be there. The client looks whether it is and takes it away on its own side, so without this the server would keep it and give it back with the next one.
        /// </summary>
        void PayInBuffs(Figure who, Lua.Table row)
        {
            if (row["cost_buff_id"] is not Lua.Table buffs) return;
            foreach (var (n, buff) in buffs.Pairs().ToArray())
                if (Lua.Number(buff) is { } id && Lua.Real(id) > 0 && Lua.Number((row["cost_buff_number"] as Lua.Table)?[n]) is { } count && Lua.Real(count) > 0)
                    F.Buffs.Lose(who.Uid, (int)Lua.Real(id), (int)Lua.Real(count));
        }

        void Told(Figure who, Resources r, int property, double was)
        {
            F.Send(who.Uid, CloudriseReborn.World.SyncUpdate, CloudriseReborn.World.Resource(who.Uid, r));
            Changes(who.Uid, property, was, r.Has(property));
        }

        void Post(Figure who, object?[]? message) { if (message is not null) F.Send(who.Uid, CloudriseReborn.World.ScriptFrame, Pickle.Pack(message)); }
        void Shift(Figure who, int skill, long by, bool start) => Post(who, F.Cooling.Shift(who.Uid, skill, by, start));

        Combat.Charge? RuleOf(Figure who, int group) => Row(who.Uid, "charge", group) is { } row && Lua.Number(row["max_layer_num"]) is { } most && Lua.Real(most) > 0
            ? new(group, (int)Lua.Real(most), (Lua.Number(row["layer_charge_time"]) is { } time ? Lua.Real(time) : 0) is var ms && ms < 0 ? -1 : Math.Max(500, (int)(ms * (Perks.Hastens(row) ? F.WaitOf(who.Uid) : 1))), 1) : null;
        void Recharge(Figure who, int group, int more, long by) { if (RuleOf(who, group) is { } rule) { Post(who, F.Cooling.Recharge(who.Uid, rule, more, by)); if (more != 0) ChargesChanged(who); } }
        void ChargesChanged(Figure who) => Changes(who.Uid, OfCharges, null, who.Property(OfCharges));
        /// <summary>A skill that has just begun still sees the charge it uses up, its program can ask whether all of them were there (1053006). Afterwards everybody hears of it.</summary>
        void Spent(SkillAct skill) { if (skill is { Aside: false, Owner.IsPlayer: true } && Lua.Number(skill.Row["group"]) is long group && RuleOf(skill.Owner, (int)group) is not null) ChargesChanged(skill.Owner); }
        SkillAct? _starts;
        const int OfCharges = 1396;
        Lua.Table? Charges(Figure who, int group)
        {
            if (RuleOf(who, group) is not { } rule) return null;
            var (left, end) = F.Cooling.Charged(who.Uid, rule);
            if (_starts is { Aside: false } now && now.Owner == who && Lua.Number(now.Row["group"]) is { } mine && Lua.Real(mine) == group && Lua.Number(now.Row["charge_cost"]) is { } cost) left = Math.Min(rule.Most, left + (int)Lua.Real(cost));
            return new() { ["curr_layer"] = (long)left, ["start_time"] = end == 0 ? 0 : end - rule.Time, ["end_time"] = end };
        }

        // ---- What every program can call by its name ----

        Lua.Table Basics()
        {
            var t = Lua.Basics(Dice);
            t["AI_SKILL_TEMPL_ARRAY_SIZE"] = 0L; // whoever a program puts there has no skills of its own to clear
            void Add(string name, Func<object?[], object?> does) => t[name] = (Lua.Native)(a => Answer(does(a)));
            // Some files were only on the original server. What they do is lost, but the program that asks for them goes on.
            object? Look(object?[] a)
            {
                if (V(a, 0) is not { } path) return null;
                string file = Path(Lua.Show(path));
                if (World(file) is { } known) return known[V(a, 1)];
                if (file == FishingFile && T(a, 1) == "OnPlayerFinishFishingRod") return (Lua.Native)Bites;
                if (file == Path(Shouts.Script)) return (Lua.Native)(v => [(V(v, 0) as Figure)?.Note(T(v, 1)) as string ?? ""]); // GetTeamShoutText
                return Served.GetValueOrDefault((file, T(a, 1))) is { } does ? v => { does(this, v); return Lua.None; } : (Lua.Native)(_ => Lua.None);
            }
            static string Path(string file) => file.StartsWith("scripts/", StringComparison.Ordinal) ? file[8..].Replace(".luac", "").Replace(".lua", "") : file;
            static Spot? At(object? v) => v as Spot ?? (v as Figure)?.Spot;
            static double Angle(Spot from, Spot to) => (Math.Atan2(to.Y - from.Y, to.X - from.X) * 180 / Math.PI + 360) % 360;
            // Places around another one, in as many parts of the circle as wanted: [part][number]
            Lua.Table Around(object?[] a, int first, bool sector)
            {
                var all = new Lua.Table();
                if (At(V(a, first)) is not { } at) return all;
                double least = D(a, first + 1), most = Math.Max(least, D(a, first + 2)), angle = sector ? D(a, first + 5, 90) : 360, turn = sector ? at.W + D(a, first + 6) : 0;
                int parts = (int)Math.Clamp(N(a, first + 3, 1), 1, 20), each = (int)Math.Clamp(Math.Ceiling(D(a, first + 4, 1) / parts), 1, 50);
                for (int p = 0; p < parts; p++)
                    all.Add(Lua.Table.Of([.. Enumerable.Range(0, each).Select(_ => (object?)Polar(at, turn - angle / 2 + (p + Dice.NextDouble()) * angle / parts, Math.Sqrt(least * least + Dice.NextDouble() * (most * most - least * least))))]));
                return all;
            }

            Add("IsServer", _ => true);
            foreach (var no in new[] { "IsClient", "IsSimulating", "IsGamePadMode", "IsDevelopEnviroment" }) Add(no, _ => false);
            foreach (var nothing in new[] { "FireEvent", "ComputeResultLock", "ComputeResultUnLock", "StartGlobalSlowMotion", "GetLocalPlayer", "GetSystemPreferenceByKey", "GetSceneUserDataByTID", "SetCurGravity", "SetWaitMovePosTime", "ServerPlayNewBeeFx", "ReleasePos" }) Add(nothing, _ => null);
            Add("GetCombatSimplifyLv", _ => 0L);
            Add("IsSimplifying", _ => false);
            Add("IsCommonLocale", _ => true); // the client of the West answers this, equipment is worth more for its bonuses here
            Add("GetSkillTransform", _ => null); // another body with a level of its own, none of those a player can have here
            Add("GetActorByUID", a => Of(N(a, 0)));
            Add("GetPlayerByUID", a => Of(N(a, 0)) is { IsPlayer: true } p ? p : null);
            Add("GetPlayerByActor", a => V(a, 0) is Figure { IsPlayer: true } p ? p : null);
            static Figure? Npc(object? v) => v is Figure f && (f.Gleams != 0 || f.Enemy is not null || f.Dummy is { Beast: not null }) ? f : null;
            Add("GetNpcByActor", a => Npc(V(a, 0)));
            Add("GetNpcByUID", a => Npc(Of(N(a, 0))));
            Add("LocalPosToWorldPos", a => At(V(a, 0)) is { } from && At(V(a, 1)) is { } off ? Ahead(from, off.X, off.Y, off.Z) : null);
            Add("GetDummyByActor", a => V(a, 0) is Figure { Dummy: { Beast: null } } d ? d : null);
            AddBeasts(Add);
            Add("CombatObjectIsInvalid", a => V(a, 0) switch { Item it => it.Act.Over, Act act => act.Over, null => true, _ => false });
            Add("GetNumberByEnum", a => Lua.Number(V(a, 0)));
            Add("GetSkillOriginalTempl", _ => new Lua.Table { Meta = new Lua.Table().With("__index", (Lua.Native)(a => [Library.Row("skill", (int)N(a, 1))])) }); // the rows without what changes them
            Add("GetTimeNow", _ => Now);
            Add("SceneLog", _ => null);
            // The extra values of an item: the first one is what rises from the water with a catch.
            Add("GetItemTemplateByTID", a => new Lua.Table { ["GetExtraValue"] = (Lua.Native)(_ => [new Lua.Table { [1L] = T(a, 0).Split('_') is [var g, var n] && int.TryParse(g, out int group) && int.TryParse(n, out int number) ? Fishing.IconOf(group << 24 | number) : null }]) });
            Add("GetCurrentTimeMS", _ => Now);
            Add("GetEffectTempl", a => Library.Row("effect", (int)N(a, 0)));
            Add("GetBuffTempl", a => Library.Row("buff", (int)N(a, 0)));
            Add("GetSkillTempl", a => Library.Row("skill", (int)N(a, 0)));
            foreach (var make in new[] { "CreatePos", "CreateFloat4" }) Add(make, a => new Spot(D(a, 0), D(a, 1), D(a, 2), D(a, 3)));
            Add("SetPos", a => { if (V(a, 0) is Spot p) (p.X, p.Y, p.Z, p.W) = (D(a, 1, p.X), D(a, 2, p.Y), D(a, 3, p.Z), D(a, 4, p.W)); return null; });
            Add("ModifyPos", a => { if (V(a, 0) is Spot p) (p.X, p.Y, p.Z, p.W) = (p.X + D(a, 1), p.Y + D(a, 2), p.Z + D(a, 3), p.W + D(a, 4)); return null; });
            Add("GetDistanceByPosition", a => At(V(a, 0)) is { } from && At(V(a, 1)) is { } to ? from.Way(to) : 0);
            Add("GetAngleByPosition", a => At(V(a, 0)) is { } from && At(V(a, 1)) is { } to ? Angle(from, to) : 0);
            Add("GetLookAtPointRotation", a => At(V(a, 0)) is { } from && At(V(a, 1)) is { } to ? Angle(from, to) : 0);
            Add("GetAngleByPositionLocal", a => At(V(a, 0)) is { } from && At(V(a, 1)) is { } to ? Angle(from, to) : 0);
            Add("GetPositionByPolarCoordinates", a => At(V(a, 0)) is { } from ? Polar(from, D(a, 1), D(a, 2)) : null);
            Add("CalculateIntersectionAngle", a => Math.Abs(((D(a, 1) - D(a, 0)) % 360 + 540) % 360 - 180));
            foreach (var name in new[] { "SelectRandomPositionInCircleGeneral", "SelectRandomPosInCircleGeneral" }) Add(name, a => Around(a, 0, false));
            Add("SelectRandomPositionInCircle", a => Around(a, 1, false));
            foreach (var name in new[] { "SelectRandomPositionInSectorGeneral", "SelectRandomPosInSectorGeneral" }) Add(name, a => Around(a, 0, true));
            Add("SelectRandomPositionInSector", a => Around(a, 1, true));
            Add("Random", a => Roll(a, 0));
            Add("Round", a => (long)Math.Floor(D(a, 0) + 0.5));
            Add("GetLaunchSpeedByTargetPos", a => At(V(a, 0)) is { } from && At(V(a, 1)) is { } to ? Throw(from, to, D(a, 2), D(a, 3, 1)) : null);
            Add("PlayBarrage", a => { Barrage(a); return null; });
            Add("IsRangedMastery", a => Combat.Shoots((int)N(a, 0), (int)N(a, 1)));
            Add("CopyTable", a => (V(a, 0) as Lua.Table)?.Copy(true) ?? V(a, 0));
            Add("ReadTable", a => V(a, 0));
            Add("LoadScriptFileElement", Look);
            Add("LocaleServerTraversal", a => Shouts.Say(T(a, 0)));
            Add("GetVocationTeamShoutSkill", a => new SkillList((int)N(a, 0)));
            Add("AddMessageBox", a => { Question(a); return null; });
            Add("ClientLoadScriptFileElement", Look);
            Add("InvokeScriptFileFunction", a => Look(a) is Lua.Function f ? Call(f, Path(T(a, 0)), a[2..]) : null);
            foreach (var text in new[] { "_L", "_N", "_LF" }) Add(text, a => V(a, 0) ?? "");
            // Elixirs: number, (nothing), level, class, what makes all of them stronger, name of a resource
            Add("GetMedicineBuffCoef", a => Elixirs.Strength((int)N(a, 0), (int)N(a, 2), D(a, 4), V(a, 5) as string ?? ""));
            Add("GetMedicineDescription", a => Elixirs.TextOf((int)N(a, 0), D(a, 1)));
            Add("GetMedicineCollectionIDByIndex", a => (long)(Elixirs.All.GetValueOrDefault((int)N(a, 0))?.Collection ?? 0));
            Add("GetCollectionTemplateByTID", a => Elixirs.ByCollection(N(a, 0)) is { } e ? new Lua.Table { ["GetName"] = (Lua.Native)(_ => [e.Name]) } : null);
            Add("GetMasteryType", a => (long)Combat.RoleOf((int)N(a, 0), (int)N(a, 1)));
            return t;
        }
    }
}
