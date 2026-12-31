namespace CloudriseReborn;

using Wire = World;

/// <summary>
/// Players with another body. The table of the buffs says what one makes of its owner: transform_params with the model and its sets of moves, and action_bar_params with a bar
/// that takes the place of his own ones as long as it lasts (skill_transform). On the original server the common program of all buffs did that (combat/default/buff_default,
/// Transform and ActionBarChange). The fox of the Fox Mage has such a bar with three skills, one of them ends it: without the bar she cannot do anything any more, because
/// the client allows no other skill in this form.
/// </summary>
sealed partial class Fight
{
    /// <summary>A player leaves the form with the button beside its bar, if the bar has one. False if he has no such bar.</summary>
    public bool LeaveForm(long pid) { lock (_lock) return _stage?.LeaveForm(pid) == true; }

    /// <summary>Which bar a player has in place of his own, 0 for none.</summary>
    internal int BarOf(long pid) { lock (_lock) return _stage?.BarOf(pid) ?? 0; }

    sealed partial class Stage
    {
        /// <summary>What the buffs make of somebody. Moves and InFight are rows of monster_action, By is the buff the bar belongs to.</summary>
        sealed record Shape(string Model, long Moves, long InFight, int Bar, int By);
        static readonly Shape Own = new("", 0, 0, 0, 0);
        readonly Dictionary<long, (Shape What, long Moves)> _shapes = [];
        const long Transforms = 10; // the type of the buffs that change the body
        // A companion waits while its master has another body.
        static readonly int[] Companions = [1050041, 1050042, 1082001];
        // What cannot stay on another body, if the buff says so.
        static readonly int[] OfOwnBody = [1081001, 1081021, 1081022, 1034139, 1034141];
        readonly Dictionary<long, int[]> _waiting = []; // by the number of the buff

        static object? In(Lua.Table row, string name, long at) => (row[name] as Lua.Table)?[at];

        /// <summary>A buff has begun, or it has ended.</summary>
        void Forms(long pid, Buffs.Active b, bool begins)
        {
            if (Closed || F._enemies.ContainsKey(pid) || Library.Row("buff", b.Tid) is not { } row) return;
            bool body = row["type"] is Transforms && (row["transform_params"] as Lua.Table)?.Pairs().Any() == true, bar = In(row, "action_bar_params", 1) is long and > 0;
            if (!body && !bar) return;
            Reshape(pid);
            if (!body) return;
            if (begins)
            {
                int[] waits = [.. Companions.Where(c => F.Buffs.Has(pid, c))];
                if (waits.Length > 0) _waiting[b.Uid] = waits;
                foreach (int tid in In(row, "transform_params", 18) is 1L ? waits.Concat(OfOwnBody) : waits) F.Buffs.Lose(pid, tid, 0);
            }
            else if (_waiting.Remove(b.Uid, out var waits) && Of(pid) is { IsGone: false } who)
                foreach (int tid in waits) Give(who, tid, pid, 1, 0);
        }

        /// <summary>What the buffs a player has now make of him. Asked whenever one of them begins or ends and when a fight does.</summary>
        public void Reshape(long pid)
        {
            if (Closed) return;
            var now = Own;
            foreach (var b in F.Buffs.AllOf(pid))
            {
                if (Library.Row("buff", b.Tid) is not { } row) continue;
                if (row["type"] is Transforms)
                {
                    long moves = In(row, "transform_params", 2) as long? ?? 0;
                    if (In(row, "transform_params", 1) is string { Length: > 0 } model) now = now with { Model = model };
                    if (moves != 0) now = now with { Moves = moves, InFight = In(row, "transform_params", 12) as long? ?? moves };
                }
                if (In(row, "action_bar_params", 1) is long and > 0 and var bar && SkillsOf((int)bar).Length > 0) now = now with { Bar = (int)bar, By = b.Tid };
            }
            var (before, did) = _shapes.TryGetValue(pid, out var known) ? known : (Own, 0);
            long does = F._players.ContainsKey(pid) ? now.InFight : now.Moves;
            if (now == before && does == did) return;
            if (now == Own) _shapes.Remove(pid); else _shapes[pid] = (now, does);
            if (F.PlaceOf(pid) is not { } at) return;
            if (now.Model != before.Model) F.Show(at.Scene, pid, Wire.SyncUpdate, Wire.Shape(pid, now.Model, does));
            else if (does != did) F.Show(at.Scene, pid, Wire.SyncUpdate, Wire.Stance(pid, (int)does));
            if (now.Bar != before.Bar) F.Send(pid, Wire.SyncUpdate, Wire.OtherBar(pid, now.Bar, SkillsOf(now.Bar)));
        }

        /// <summary>For somebody who meets him, or for himself on another map.</summary>
        void Reveal(long owner, bool himself, List<(int, byte[])> frames)
        {
            if (!_shapes.TryGetValue(owner, out var shape)) return;
            if (shape.What.Model != "") frames.Add((Wire.SyncUpdate, Wire.Shape(owner, shape.What.Model, shape.Moves)));
            else if (shape.Moves != 0) frames.Add((Wire.SyncUpdate, Wire.Stance(owner, (int)shape.Moves)));
            if (himself && shape.What.Bar != 0) frames.Add((Wire.SyncUpdate, Wire.OtherBar(owner, shape.What.Bar, SkillsOf(shape.What.Bar))));
        }

        public int BarOf(long pid) => _shapes.TryGetValue(pid, out var shape) ? shape.What.Bar : 0;
        public bool IsTransformed(long pid) => _shapes.TryGetValue(pid, out var shape) && shape.What.Model != "";

        /// <summary>The skills of a bar by their places. The table also has the way back from skill to place.</summary>
        long[] SkillsOf(int bar) => bar == 0 || Library.Row("bar", bar) is not { } row ? [] : [.. Enumerable.Range(1, MostPlaces).Select(place => In(row, "skill_list", place)).OfType<long>()];
        const int MostPlaces = 12;

        /// <summary>A skill of the bar he has now. He need not have learned it.</summary>
        bool OnBar(long pid, int skill) => BarOf(pid) is not 0 and var bar && SkillsOf(bar).Contains(skill);

        public bool LeaveForm(long pid)
        {
            if (BarOf(pid) is 0) return false;
            var shape = _shapes[pid].What;
            if (Library.Row("bar", shape.Bar)?["exit_enabled"] is true) { F.Buffs.Remove(pid, shape.By); F.Pace(pid); }
            return true;
        }

        /// <summary>Whether a player may end a buff by a click on it.</summary>
        public bool MayEnd(int tid) => Library.Row("buff", tid)?["allow_manully_remove"] is true;
    }
}
