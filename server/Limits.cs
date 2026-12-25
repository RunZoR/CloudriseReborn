using System.Net;

namespace CloudriseReborn;

/// <summary>So many at once, then so many per second. Not for several threads at a time.</summary>
sealed class Bucket(double perSecond, double most)
{
    readonly double _most = most;
    double _left = most;
    long _at = Environment.TickCount64;

    public bool Take(double n = 1, double faster = 1)
    {
        long now = Environment.TickCount64;
        _left = Math.Min(_most, _left + (now - _at) / 1000.0 * perSecond * faster);
        _at = now;
        if (n > _left) return false;
        _left -= n;
        return true;
    }

    public void Fill() => _left = _most;
}

/// <summary>Counts what comes from an address: open connections, or tries within some minutes.</summary>
sealed class Doorman(int each, int all)
{
    readonly Dictionary<IPAddress, int> _inside = [];
    int _sum;

    /// <summary>The own computer may use all places, for tests with many players.</summary>
    public bool Enter(IPAddress a)
    {
        lock (_inside)
        {
            int n = _inside.GetValueOrDefault(a);
            if (_sum >= all || n >= each && !IPAddress.IsLoopback(a)) return false;
            _inside[a] = n + 1;
            _sum++;
            return true;
        }
    }

    public void Leave(IPAddress a)
    {
        lock (_inside)
        {
            if (!_inside.TryGetValue(a, out int n)) return;
            if (n == 1) _inside.Remove(a); else _inside[a] = n - 1;
            _sum--;
        }
    }
}

/// <summary>Tries of an address within a time. A try counts before it is checked, so that many at once do not slip through.</summary>
sealed class Tries(int most, TimeSpan within)
{
    readonly Dictionary<IPAddress, List<DateTime>> _tries = [];

    public bool Count(IPAddress a)
    {
        var now = DateTime.UtcNow;
        lock (_tries)
        {
            foreach (var (k, list) in _tries.ToArray()) { list.RemoveAll(t => t < now - within); if (list.Count == 0) _tries.Remove(k); }
            if (!_tries.TryGetValue(a, out var mine)) _tries[a] = mine = [];
            if (mine.Count >= most) return false;
            mine.Add(now);
            return true;
        }
    }

    /// <summary>The try was right and does not count. Earlier wrong ones still do.</summary>
    public void Forgive(IPAddress a) { lock (_tries) if (_tries.TryGetValue(a, out var mine) && mine.Count > 0) mine.RemoveAt(mine.Count - 1); }
}
