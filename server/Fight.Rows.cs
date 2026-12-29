using Wire = CloudriseReborn.World;

namespace CloudriseReborn;

/// <summary>
/// The programs change rows of the tables for somebody as long as something lasts: with two notes ready a song of the Bard needs no time, with a star a skill costs less. The
/// clients run the same programs, but leave these changes to the server: AddPropScope does nothing there. The original server told them in message 523 which field of which
/// row is how much more now, and they count it themselves from their own table (client/combat_system, combat_durative). Without that this server let a skill happen at once
/// while the client still showed its long bar, and the client refused what the player could have afforded.
/// </summary>
sealed partial class Fight
{
    const long RowsChange = 523, CastsFaster = 711;
    // A skill that runs already goes on as it began. The client compares the step it is in with this one, and leaves the skill alone if its own comes before (process/base_skill).
    const long AfterEverything = 9;

    /// <summary>Sends to everybody who sees somebody, but not to himself.</summary>
    public Action<int, long, int, byte[]>? ToOthers { get; set; }

    readonly Dictionary<long, double> _haste = []; // what the clients know
    /// <summary>How much longer or shorter somebody casts because of his buffs. The rest of his haste is in the row of the skill already.</summary>
    void TellHaste(long who)
    {
        double now = Buffs.Sum(who, Stage.CastTime);
        if (now == _haste.GetValueOrDefault(who) || SceneOf(who) is not { } scene) return;
        if (now == 0) _haste.Remove(who); else _haste[who] = now;
        if (_stage is { } stage) stage.Tell(scene, who, times => [CastsFaster, who, 1.0, now, .. times]);
        else messageToViewers(scene, who, [CastsFaster, who, 1.0, now]);
    }

    sealed partial class Stage
    {
        /// <summary>Skill, passive, buff, thing, effect, charge, what flies, common cooldown.</summary>
        static bool IsShared(int prop, object[] path) => Config.Now.ShareRows && prop is >= 1387 and <= 1394 && path.Length >= (prop == 1394 ? 1 : 2) && path[0] is long;

        readonly Dictionary<long, Dictionary<string, (int Prop, object[] Path)>> _news = [];  // the clients have not heard of it yet
        readonly Dictionary<long, Dictionary<string, (int Prop, object[] Path)>> _heard = []; // what the client of a player was told since he came

        void HasNews(long owner, int prop, object[] path)
        {
            if (!IsShared(prop, path)) return;
            if (!_news.TryGetValue(owner, out var all)) _news[owner] = all = [];
            all[string.Join('|', path.Prepend(prop))] = (prop, path);
        }

        /// <summary>The clients hear what has changed since the last time. A player who is on his way to another map hears it when he arrives.</summary>
        public void Share()
        {
            if (_news.Count == 0) return;
            foreach (var (owner, news) in _news.ToArray())
            {
                bool player = !F._enemies.ContainsKey(owner);
                if (F.SceneOf(owner) is not { } scene) { if (!player || !_passives.ContainsKey(owner)) _news.Remove(owner); continue; }
                _news.Remove(owner);
                if (player)
                {
                    if (!_heard.TryGetValue(owner, out var heard)) _heard[owner] = heard = [];
                    foreach (var (key, what) in news) heard[key] = what;
                }
                var rows = Rows(owner, news.Values);
                Tell(scene, owner, times => [RowsChange, owner, rows, .. times]);
            }
        }

        /// <summary>
        /// Whoever is told about the skills of somebody has to know since when: the client waits until it has seen the skill itself that a change belongs to. His own client goes by its
        /// own clock, the others by what they were told.
        /// </summary>
        public void Tell(int scene, long who, Func<object?[], object?[]> message)
        {
            var (own, seen) = _figures.GetValueOrDefault(who)?.Began ?? default;
            byte[] Packed(long since) => Pickle.Pack(message(since == 0 ? [] : [since, AfterEverything, 0L]));
            if (F._enemies.ContainsKey(who) || F.ToOthers is null) { F.Show(scene, who, Wire.ScriptFrame, Packed(F._enemies.ContainsKey(who) ? seen : own)); return; }
            F.Send(who, Wire.ScriptFrame, Packed(own));
            F.ToOthers(scene, who, Wire.ScriptFrame, Packed(seen));
        }

        /// <summary>All that is changed at the moment, for whoever has not seen him before. For himself also what is as usual again, because his client keeps him from map to map.</summary>
        public void AllRows(long owner, bool himself, List<(int, byte[])> frames)
        {
            var all = new Dictionary<string, (int Prop, object[] Path)>();
            foreach (var s in _scopes.GetValueOrDefault(owner) ?? []) if (IsShared(s.Prop, s.Path)) all[string.Join('|', s.Path.Prepend(s.Prop))] = (s.Prop, s.Path);
            if (himself) foreach (var (key, what) in _heard.GetValueOrDefault(owner) ?? []) all.TryAdd(key, what);
            if (all.Count > 0) frames.Add((Wire.ScriptFrame, Pickle.Pack(RowsChange, owner, Rows(owner, all.Values))));
        }

        /// <summary>By kind, number of the row and field: how it is to be counted. A field can be a table itself.</summary>
        LuaTable Rows(long owner, IEnumerable<(int Prop, object[] Path)> which)
        {
            var all = new LuaTable();
            var now = _scopes.GetValueOrDefault(owner) ?? [];
            foreach (var (prop, path) in which)
            {
                var into = all;
                foreach (object step in path[..^1].Prepend((long)prop)) { if (into[step] is not LuaTable next) into.Set(step, next = new()); into = next; }
                if (into[path[^1]] is null) into.Set(path[^1], Change([.. now.Where(s => s.Prop == prop && s.Path.SequenceEqual(path))]));
            }
            return all;
        }

        /// <summary>The last one that replaces a value counts. Otherwise (value + add) * (1 + rat) * ex_rat, see <see cref="Sum"/>.</summary>
        static LuaTable Change(Scope[] scopes)
        {
            var told = new LuaTable();
            if (scopes.LastOrDefault(s => s.How == 2) is { } last) return Wired(last.Value) is { } value ? told.Set("overwrite", value) : told.Set("is_clear", true);
            if (scopes.Length == 0) return told.Set("is_clear", true);
            double rat = scopes.Where(s => s.How == 1).Sum(s => Lua.Real(s.Value)), times = scopes.Where(s => s.How == 6).Aggregate(1.0, (all, s) => all * (1 + Lua.Real(s.Value)));
            object? add = scopes.Where(s => s.How == 0).Select(s => s.Value).Aggregate((object?)null, (all, v) => all is null ? v : all is long a && v is long b ? a + b : all is string s ? s + v : Lua.Real(all) + Lua.Real(v));
            return told.Set("add", add ?? 0L).Set("rat", rat).Set("ex_rat", times);
        }
    }
}
