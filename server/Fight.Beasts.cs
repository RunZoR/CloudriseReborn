using Wire = CloudriseReborn.World;

namespace CloudriseReborn;

/// <summary>
/// The spirit beasts of the summoners: a tiger that fights and a being that heals. A buff of the player calls one and looks every second whether it is still there
/// (combat/buff/1050041 and 1050042), and his skills tell it what to do. The clients see somebody with a master (property 28), and the master knows its number (30). How it
/// walks and what it does by itself was only on the original server: it stays beside its master, bites whom it has been set on and heals whom it has been sent to.
/// The Fox Mages have one as well: the spirit of a creature they have caught, in its shape (combat/buff/1082001). Whatever it does comes from a buff it carries (1080007): waves
/// around itself that hurt enemies or heal friends, as long as its master fights. So all it has to do is to be in the right place.
/// </summary>
sealed partial class Fight
{
    // Beast, master. Those who tell what leaves the sight of a player read it without the lock.
    readonly System.Collections.Concurrent.ConcurrentDictionary<long, long> _beasts = [];
    public IEnumerable<long> BeastsOf(long pid) => _beasts.IsEmpty ? [] : _beasts.Where(b => b.Value == pid).Select(b => b.Key);
    /// <summary>The buffs that mark its prey and a master it only follows. The program that gives them is not one of a skill, so the export would not find them.</summary>
    public static readonly (string Kind, int Id)[] MarksOfBeasts = [("buff", MarkOfPrey), ("buff", MarkOfFollowing), ("buff", MarkOfSpirit)];
    const int MarkOfPrey = 1050006, MarkOfFollowing = 1050008, MarkOfSpirit = 1082002;
    static readonly int[] CallsBeast = [1050041, 1050042];
    const int CallsSpirit = 1082001;
    const string CaughtLast = "Combat.Vocation.dwSpecialTargetTID"; // as combat/skill/1083012 writes it down
    /// <summary>A Fox Mage has caught a creature. He keeps it until he catches another one.</summary>
    public Action<long, int>? Caught { get; set; }
    /// <summary>A passive teaches somebody a skill, or takes it away again.</summary>
    public Action<long, int, bool>? Taught { get; set; }

    /// <summary>What the programs have put somewhere, and whose it is.</summary>
    readonly System.Collections.Concurrent.ConcurrentDictionary<long, long> _things = [];
    /// <summary>Whoever sees the master sees the beast, and whatever a program of his has put somewhere: an animal of a Summoner gets its body from a buff on such a thing.</summary>
    long SeenWith(long who) => _beasts.TryGetValue(who, out long master) || _things.TryGetValue(who, out master) ? master : who;

    readonly Dictionary<long, int> _waits = []; // the buff of a beast that stays behind
    /// <summary>While its master may fly a beast stays behind, afterwards it comes again (combat/buff/1090064).</summary>
    void Tether(long pid, bool flies)
    {
        if (flies)
            foreach (int tid in CallsBeast) { if (Buffs.Find(pid, tid) is not null) { _waits[pid] = tid; Buffs.Lose(pid, tid, 0); } }
        else if (_waits.Remove(pid, out int again) && !_fallen.ContainsKey(pid)) Bless(pid, pid, [new(again, 1, 0)]);
    }

    sealed partial class Stage
    {
        const int Tiger = 10000086, Healer = 10000087, Spirit = 13265;
        static bool IsBeast(long tid) => tid is Tiger or Healer or Spirit;

        /// <summary>The beast a player calls is there from now on, one for each player.</summary>
        Figure? CallBeast(Figure master, int tid, Spot at, double face)
        {
            if (F.PlaceOf(master.Uid) is null) throw new Lua.Pause(); // he is on his way to another map, and the program asks again
            if (Combat.Create(tid, at.At(master.Map)) is not { } npc) { Tell($"there is no NPC {tid} to call"); return null; }
            foreach (var old in master.Things.Where(d => d is { Beast: not null, Stands: false }).ToArray()) old.GiveWay();
            var act = new DummyAct(this, master, tid, new Lua.Table { ["ID"] = (long)tid, ["run_script_on_client"] = true }, new(at.X, at.Y, Floor.At(master.Map, at.X, at.Y, at.Z), face), null, 0, null) { Beast = npc };
            act.Begin();
            return act.Body;
        }

        /// <summary>What somebody sees who meets the master.</summary>
        public void Introduce(long owner, bool himself, List<(int, byte[])> frames)
        {
            Reveal(owner, himself, frames);
            foreach (byte[] pose in _figures.GetValueOrDefault(owner)?.Pose() ?? []) frames.Add((Wire.SyncUpdate, pose));
            foreach (var beast in _figures.GetValueOrDefault(owner)?.Things.Where(d => d.Beast is not null) ?? []) beast.Introduce(frames);
        }

        public sealed partial class DummyAct
        {
            const int Often = 200, Beside = 200, Late = 800, Lost = 5000, Bite = 250, FromAfar = 1500, HealsUpTo = 3000, Rest = 300;
            const int Wave = 490, InWave = 350; // the spirit of a Fox Mage stays 3 to 4.9 metres from its enemy, its waves reach 5 (combat/buff/1082001, effect 12340168)
            const int Selected = 1, Marked = 4, Followed = 6; // kinds of targets: for the next skill, the enemy it has been set on, whom it stays with
            const int Red = 1050053; // the tiger fights from afar

            /// <summary>Who it is, if it goes with a player.</summary>
            public Quests.Npc? Beast { get; init; }
            readonly Dictionary<long, long> _aims = [];
            readonly Queue<int> _orders = [];
            Spot? _walksTo;
            long _toldAt, _rests;

            byte[] Entrance => Stands ? Wire.EnterHelper(Body.Uid, Tid, Here(Spot), Owner.Uid, Owner.Person?.Level ?? 1, false, OwnHealth, Seen) : Wire.EnterBeast(Body.Uid, Beast!, Here(Spot), Owner.Uid, Owner.Person?.Level ?? 1, Owner.Most, Seen);
            /// <summary>What the programs have changed in how it looks, by property.</summary>
            public readonly SortedDictionary<int, object> Seen = [];
            /// <summary>The creature whose shape it has.</summary>
            public int Like { get; set; }
            long _strikes;

            void Appear()
            {
                S._figures[Body.Uid] = Body;
                Owner.Things.Add(this);
                S.F._beasts[Body.Uid] = Owner.Uid;
                S.Note(() => $"  beast {Tid} of {Owner.Uid}");
                Tell(Wire.SyncEnter, Entrance);
                Tell(Wire.SyncEnterFinish, Wire.EnterFinish(Body.Uid));
                if (!Stands) Live();
            }

            public void Introduce(List<(int, byte[])> frames)
            {
                frames.Add((Wire.SyncLeave, Wire.Leave([Body.Uid]))); // a client may still have it from before
                frames.Add((Wire.SyncEnter, Entrance));
                frames.Add((Wire.SyncEnterFinish, Wire.EnterFinish(Body.Uid)));
                if (!Stands) frames.Add((Wire.SyncUpdate, Wire.Look(Owner.Uid, 30, Body.Uid)));
                foreach (var m in S.F.Buffs.Of(Body.Uid)) frames.Add((Wire.ScriptFrame, Pickle.Pack(m)));
            }

            bool _another;
            /// <summary>Another one takes its place.</summary>
            public void GiveWay() { _another = true; End(); }

            /// <summary>
            /// It goes. If its master is on his way to another map or has called the next one its programs do not hear of that: they would take away the buff that calls it.
            /// </summary>
            void Depart()
            {
                if (Tid == Spirit && !_another && S.F.PlaceOf(Owner.Uid) is null) S.ComeAlong(Owner.Uid, 60);
                if (_another || S.F.PlaceOf(Owner.Uid) is null)
                    foreach (var b in S.F.Buffs.AllOf(Body.Uid).ToArray()) if (S._buffs.Remove(b.Uid, out var act)) act.End();
                S.F.Buffs.Clear(Body.Uid);
                S._listeners.Remove(Body.Uid);
                S.F._beasts.TryRemove(Body.Uid, out _);
            }

            void Live()
            {
                Wait(Often, (Action)Live, null, "live");
                LetGo();
                if (S.F.PlaceOf(Owner.Uid)?.Scene != _scene || Body.Using is { Over: false } || Clock < _until) return; // it is busy
                Settle();
                if (_orders.TryDequeue(out int next)) Use(next, true);
                else if (!Habit()) Walk();
            }

            /// <summary>
            /// It forgets whoever has fallen or is too far from its master. A fallen enemy comes back under its old number: the beast stayed there and struck it again and again,
            /// and its master never got out of the fight, however far away.
            /// </summary>
            void LetGo()
            {
                foreach (var (kind, uid) in _aims.ToArray())
                {
                    if (S.Of(uid) is { IsGone: false } f && f.Scene == _scene && !IsLost(f)) continue;
                    Aim(kind, 0);
                    if (kind == Marked) S.F.Buffs.Lose(uid, Tid == Spirit ? MarkOfSpirit : MarkOfPrey, 0);
                }
            }

            /// <summary>Too far from its master to fight for him, as far as the beast itself may be before it is put back beside him. The distance is our own choice.</summary>
            bool IsLost(Figure who) => who.Uid != Owner.Uid && Owner.Spot.Way(who.Spot) > Lost;

            /// <summary>The way a program has sent it is over.</summary>
            void Settle() { var here = Spot; (_at.X, _at.Y, _at.Z, _at.W, _moves, _to, _follows) = (here.X, here.Y, here.Z, here.W, 0, null, null); }

            Figure? Alive(long kind) => S.Of(_aims.GetValueOrDefault(kind)) is { IsGone: false } f && f.Scene == _scene ? f : null;
            /// <summary>As in the client: whom it has been set on comes before whom it has chosen.</summary>
            public Figure? AimOf(long kind) => kind == Selected ? Alive(Marked) ?? Alive(Selected) : Alive(kind);
            public void Aim(long kind, long uid)
            {
                if (uid == 0) _aims.Remove(kind); else _aims[kind] = uid;
                if (kind is Selected or Marked) Tell(Wire.SyncUpdate, Wire.Aim(Body.Uid, AimOf(Selected)?.Uid ?? 0));
            }

            bool Heals => Tid == Healer || Tid == Spirit && Owner.Person is { } who && Combat.RoleOf(who.Vocation, who.Mastery) == Combat.Healer;
            Figure? Quarry => !Heals && (AimOf(Selected) ?? (Tid == Spirit && Owner.Fights ? Owner.Target : null)) is { IsGone: false } prey && prey.Scene == _scene && !IsLost(prey) && Body.Relation(prey) < 0 ? prey : null;
            Figure Friend => Alive(Followed) is { } friend && Body.Relation(friend) > 0 ? friend : Owner;
            bool IsRed => S.F.Buffs.Find(Body.Uid, Red) is not null;

            /// <summary>What it does by itself: it bites, throws flames as long as it is red, or heals. False if there is nothing to do or it is too far away.</summary>
            bool Habit()
            {
                if (Clock < _rests) return false;
                if (Tid == Spirit) return Quarry is { } foe && _at.Way(foe.Spot) <= foe.Wide + Wave && Strike(foe);
                if (Tid == Healer)
                {
                    if (Friend is not { IsGone: false } friend || !(friend.Fights || friend.Health < friend.Most) || _at.Way(friend.Spot) > HealsUpTo) return false;
                    _aims[Selected] = friend.Uid;
                    return Use(1054026, false);
                }
                return Quarry is { } prey && _at.Way(prey.Spot) <= prey.Wide + (IsRed ? FromAfar + 300 : Bite + 100) && Use(IsRed ? 1054033 : 1054011, false);
            }

            /// <summary>
            /// The spirit of a creature strikes as the creature does. That is only to be seen: its program takes every effect out of that blow (combat/buff/1080007, SetAlert).
            /// How long it waits between two of them is our own estimate.
            /// </summary>
            bool Strike(Figure foe)
            {
                if (Clock < _strikes || Combat.AttacksOf(Like).FirstOrDefault(a => a.Kind == "basic") is not { } blow) return false;
                var aim = foe.Spot;
                if (_at.Way(aim) > 1) _at.W = Math.Atan2(aim.Y - _at.Y, aim.X - _at.X) * 180 / Math.PI;
                _walksTo = null;
                Tell(Wire.MoveCombat, Wire.Casting(Body.Uid, Here(_at), blow.Skill, foe.Uid, Here(aim), Wire.Moment, (ushort)S.Dice.Next(1, 65536), null));
                _rests = Clock + blow.Sing + blow.Lasts;
                _strikes = _rests + 1500;
                return true;
            }

            /// <summary>A skill of its master wants something of it. At once: whatever it does by itself ends.</summary>
            public void Order(int skill, bool atOnce)
            {
                if (!atOnce) { if (_orders.Count < 5) _orders.Enqueue(skill); return; }
                Body.Using?.Finish(3);
                Settle();
                Use(skill, true);
            }

            public bool Use(int skill, bool told, long target = 0, Lua.Table? with = null)
            {
                if (S.Row(Owner.Uid, "skill", skill) is null) { S.Tell($"skill {skill} has no row"); return false; }
                var to = target != 0 ? S.Of(target) : AimOf(Selected) ?? (Tid == Healer ? Friend : Owner.Target is { } own && Owner.Relation(own) < 0 ? own : null);
                var aim = to?.Spot ?? _at.Copy();
                if (_at.Way(aim) > 1) _at.W = Math.Atan2(aim.Y - _at.Y, aim.X - _at.X) * 180 / Math.PI;
                _walksTo = null;
                long began = Wire.Moment;
                var seed = (ushort)S.Dice.Next(1, 65536);
                Tell(Wire.MoveCombat, Wire.Casting(Body.Uid, Here(_at), skill, to?.Uid ?? 0, Here(aim), began, seed, with is null ? null : Wired(with, 0)));
                var act = S.Start(Body, skill, to?.Uid ?? 0, aim, with, began, began, seed);
                if (told && Tid == Healer) _aims.Remove(Selected); // that was for this once
                _rests = Clock + Rest;
                return act is not null;
            }

            void Walk()
            {
                var prey = Quarry;
                var by = (prey ?? (Heals ? Friend : Owner)).Spot;
                double away = prey is null ? Beside : prey.Wide + (Tid == Spirit ? InWave : IsRed ? FromAfar : Bite - 50);
                // To its prey on the shortest way, otherwise to the left of whom it stays with, as its program does when it comes.
                double turn = prey is null ? (by.W + 90) * Math.PI / 180 : Math.Atan2(_at.Y - by.Y, _at.X - by.X);
                var to = new Spot(by.X + Math.Cos(turn) * away, by.Y + Math.Sin(turn) * away, by.Z);
                to.Z = Floor.At(_map, to.X, to.Y, by.Z);
                double way = _at.Way(to);
                if (way > Lost) { to.W = by.W; _walksTo = null; Put(to); return; }
                if (way < (_walksTo is null ? prey is null ? 150 : 60 : 30)) { _walksTo = null; return; }
                double pace = Speed * 1.25 * S.F.PaceOf(Owner.Uid) * (way > Late ? 1.8 : 1), step = Math.Min(way, pace * Often / 1000), turned = Math.Atan2(to.Y - _at.Y, to.X - _at.X);
                to.W = turned * 180 / Math.PI;
                if (_walksTo is null || _walksTo.Way(to) > 60 || Clock - _toldAt > 1000)
                {
                    Tell(Wire.MoveToPosition, Wire.MoveTo(Body.Uid, Here(_at), Here(to), pace, true));
                    (_walksTo, _toldAt) = (to, Clock);
                }
                (_at.X, _at.Y, _at.W) = (_at.X + Math.Cos(turned) * step, _at.Y + Math.Sin(turned) * step, to.W);
                _at.Z = Floor.At(_map, _at.X, _at.Y, _at.Z);
            }
        }

        // ---- What the programs of a summoner's skills call (combat/extra_global_interface.share) ----

        void AddBeasts(Action<string, Func<object?[], object?>> add)
        {
            void Free(DummyAct beast) { if (beast.AimOf(4) is { } prey) F.Buffs.Lose(prey.Uid, MarkOfPrey, 0); }
            void Order(object?[] a, bool atOnce) { if (V(a, 0) is Figure { Dummy: { Beast: not null } beast }) beast.Order((int)N(a, 1), atOnce); }
            add("PetCommandAttack", a =>
            {
                if (V(a, 0) is not Figure master || V(a, 1) is not Figure { Dummy: { Beast: not null } beast } || V(a, 2) is not Figure prey || master.Relation(prey) >= 0) return null;
                F.Buffs.Lose(master.Uid, MarkOfFollowing, 0);
                Free(beast);
                beast.Aim(4, prey.Uid);
                Give(prey, MarkOfPrey, beast.Body.Uid, 1, 0, null);
                return null;
            });
            add("PetCommandAssist", a =>
            {
                if (V(a, 0) is not Figure master || V(a, 1) is not Figure { Dummy: { Beast: not null } beast }) return null;
                F.Buffs.Lose(master.Uid, MarkOfFollowing, 0);
                Free(beast);
                beast.Aim(4, 0);
                return null;
            });
            add("PetCommandFollow", a =>
            {
                if (V(a, 0) is not Figure master || V(a, 1) is not Figure { Dummy: { Beast: not null } beast }) return null;
                Free(beast);
                beast.Aim(4, 0);
                beast.Aim(1, 0);
                Give(master, MarkOfFollowing, beast.Body.Uid, 1, 0, null);
                return null;
            });
            // The same three for the spirit of a Fox Mage: it goes for an enemy, or stays beside a friend and heals there.
            void FreeSpirit(DummyAct beast) { if (beast.AimOf(4) is { } prey) F.Buffs.Lose(prey.Uid, MarkOfSpirit, 0); }
            add("PetCommandAttackYF", a =>
            {
                if (V(a, 0) is not Figure master || V(a, 1) is not Figure { Dummy: { Beast: not null } beast } || V(a, 2) is not Figure prey || master.Relation(prey) >= 0) return null;
                FreeSpirit(beast);
                beast.Aim(4, prey.Uid);
                Give(prey, MarkOfSpirit, beast.Body.Uid, 1, 0, null);
                return null;
            });
            add("PetCommandAssistYF", a =>
            {
                if (V(a, 1) is not Figure { Dummy: { Beast: not null } beast }) return null;
                FreeSpirit(beast);
                beast.Aim(4, 0);
                beast.Aim(6, 0);
                return null;
            });
            add("PetCommandFollowYF", a =>
            {
                if (V(a, 0) is not Figure friend || V(a, 1) is not Figure { Dummy: { Beast: not null } beast }) return null;
                beast.Aim(6, friend.Uid);
                Note(() => $"  beast {beast.Tid} stays with {friend.Uid}");
                return null;
            });
            // A creature of the maps is not among those the programs call themselves.
            add("GetNpcTemplate", a => (int)N(a, 0) is var tid && (Combat.Create(tid, new Place(0, 0, 0, 0, 0)) ?? Quests.Enemies.Values.SelectMany(n => n).FirstOrDefault(n => n.Tid == tid)) is { } npc ? new Kind(this, npc) : null);
            add("PetCommandCastSkill", a => { if (V(a, 0) is Figure beast && Watched(beast.Real.Uid)?.Now is { } tried) tried.Beast = true; Order(a, true); return null; });
            add("PetCommandAddSkill", a => { Order(a, false); return null; });
        }

        /// <summary>What the tables say of an NPC, for the programs that give somebody its shape.</summary>
        sealed class Kind(Stage s, Quests.Npc npc) : Thing(s)
        {
            protected override Dictionary<string, Lua.Native> All => Own;
            static readonly Dictionary<string, Lua.Native> Own = Methods<Kind>(new() { ["GetPropertyValue"] = (k, a) => k.Of((int)N(a, 1)) });
            object? Of(int property)
            {
                string? Text(string name) => npc.Text(name) is { Length: > 0 } text && text != "nil" ? text : null;
                return property switch
                {
                    2 => Text("prop_base_model_id"),
                    72 => Text("prop_npc_weapon_right"),
                    73 => Text("prop_npc_weapon_left"),
                    1116 => npc.Scale.ToString(System.Globalization.CultureInfo.InvariantCulture), // between which sizes it is drawn. The program makes nobody larger than usual
                    _ => null,
                };
            }
        }

        /// <summary>The spirit of a Fox Mage comes along to the next map. Its program calls it only once, so its buff begins there anew for the rest of its time.</summary>
        void ComeAlong(long pid, int patience) => Later(500, () =>
        {
            if (F.Buffs.Find(pid, CallsSpirit) is not { } buff || _figures.GetValueOrDefault(pid)?.Things.Any(d => d is { Beast: not null, Stands: false }) == true) return;
            if (F.PlaceOf(pid) is null) { if (patience > 0) ComeAlong(pid, patience - 1); return; }
            long left = buff.Ends - Buffs.Now;
            F.Buffs.Lose(pid, CallsSpirit, 0);
            if (left > 1000) F.Bless(pid, pid, [new(CallsSpirit, 1, (int)left)]);
        });
    }
}
