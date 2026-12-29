namespace CloudriseReborn;

sealed partial class Fight
{
    // The party display has separate switches for the gold heart and the rescue count.
    // One encounter per private copy, including fights with several bosses.
    internal sealed class Hearts
    {
        public Hearts(int count) => Left = Maximum = count < 8 ? 1 : count < 16 ? 2 : 3;
        public readonly int Maximum;
        public int Left { get; private set; }
        long _ready;
        public long Singer;
        public bool Launch(long pid, long now)
        {
            if (pid != Singer || now >= _ready) return false;
            Singer = 0;
            return true;
        }
        public bool Ready(long now) => now >= _ready;
        public bool CanSpend(Combat.HeartCost cost, long now) => cost.Damage ? Ready(now) && cost.Points == 1 : cost.Points > 0 && Left >= cost.Points;
        public bool Spend(Combat.HeartCost cost, long now)
        {
            if (!CanSpend(cost, now)) return false;
            if (cost.Damage) _ready = now + 480_000;
            else Left -= cost.Points;
            return true;
        }
    }

    readonly Dictionary<int, Hearts> _hearts = [];
    readonly Dictionary<long, (int Scene, bool Ready, int Left, int Maximum)> _shownHearts = [];

    static bool HeartBoss(Enemy e) => e.Npc.Boss && !e.Npc.Dummy && !e.Dead && e.Scene != e.Map &&
        e.Attackers.Count > 0 && Dungeons.All.ContainsKey(e.Map);

    // Only the accepted cast in this copy can launch the group effect.
    long[] HeartTargets(long pid, int scene)
    {
        if (!_hearts.TryGetValue(scene, out var pool) || !pool.Launch(pid, Environment.TickCount64) ||
            !_enemies.Values.Any(e => e.Scene == scene && HeartBoss(e)) || _fallen.ContainsKey(pid)) return [];
        return playersOn(scene);
    }

    void ShowHearts(int scene, Hearts pool, long now, long[] players)
    {
        var state = (scene, pool.Ready(now), pool.Left, pool.Maximum);
        foreach (long pid in players)
        {
            if (_shownHearts.GetValueOrDefault(pid) == state) continue;
            _shownHearts[pid] = state;
            frameToPlayer(pid, World.SyncUpdate, World.BladeHearts(pid, true, pool.Ready(now), pool.Left, pool.Maximum));
        }
    }

    void UpdateHearts(HashSet<int> active, long now)
    {
        foreach (int scene in _hearts.Keys.Where(s => !active.Contains(s)).ToArray()) _hearts.Remove(scene);
        foreach (var (pid, old) in _shownHearts.ToArray())
            if (!active.Contains(old.Scene) || where(pid)?.Scene != old.Scene)
            {
                _shownHearts.Remove(pid);
                frameToPlayer(pid, World.SyncUpdate, World.AllRescues(pid));
            }
        foreach (int scene in active)
        {
            var players = playersOn(scene);
            if (!_hearts.TryGetValue(scene, out var pool)) _hearts[scene] = pool = new(players.Length);
            ShowHearts(scene, pool, now, players);
        }
    }

    // Reserve at accepted cast start. The cooldown and the shared point must succeed together.
    public bool UseHeart(long pid, World.Cast cast, Combat.HeartCost cost, Func<object?[]?> cooldown, out object?[]? refusal)
    {
        lock (_lock)
        {
            refusal = null;
            if (where(pid) is not { } at || _fallen.ContainsKey(pid)) return false;
            if (!_enemies.Values.Any(e => e.Scene == at.Scene && HeartBoss(e)))
            {
                if (cost.Damage) return false;
                refusal = cooldown();
                if (refusal is null) frameToPlayer(pid, World.SyncUpdate, World.AllRescues(pid));
                return refusal is null;
            }
            var players = playersOn(at.Scene);
            if (!players.Contains(pid)) return false;
            if (!_hearts.TryGetValue(at.Scene, out var pool)) _hearts[at.Scene] = pool = new(players.Length);
            long now = Environment.TickCount64;
            if (!cost.Damage && Combat.RescueOf(cast.Skill) is not null &&
                (!_fallen.ContainsKey(cast.Target) || !TeamOf(pid).Contains(cast.Target) || Buffs.Has(cast.Target, Combat.Rescue) ||
                where(cast.Target) is not { } target || target.Scene != at.Scene ||
                Math.Abs(target.X - at.X) > HelpReach || Math.Abs(target.Y - at.Y) > HelpReach)) return false;
            if (!pool.CanSpend(cost, now) || cost.Damage && _stage?.Library.Row("skill", cast.Skill) is null) return false;
            refusal = cooldown();
            if (refusal is not null || !pool.Spend(cost, now)) return false;
            if (cost.Damage) pool.Singer = pid;
            ShowHearts(at.Scene, pool, now, players);
            return true;
        }
    }
}
