namespace CloudriseReborn;

/// <summary>
/// Music for the fights against bosses. The original server told it every player through a property, so did the programs of two bosses that came with the client.
/// Which boss had which music is not in the client, so it stands in the file of the boss or, for all others, in the settings.
/// </summary>
sealed partial class Fight
{
    readonly Dictionary<long, string> _music = []; // what the clients play, by player
    long _playedAt;

    /// <summary>Refresh boss music and the party heart display together, even for bosses without music.</summary>
    void Play(long now)
    {
        if (now - _playedAt < 500) return;
        _playedAt = now;
        var active = new HashSet<int>();
        var wanted = new Dictionary<long, string>();
        foreach (var e in _enemies.Values)
        {
            if (!e.Npc.Boss || e.Dead || e.Attackers.Count == 0) continue;
            if (HeartBoss(e)) active.Add(e.Scene);
            string music = e.Run?.Music is { Length: > 0 } own ? own : OtherMusic ?? Config.Now.Bosses.Music;
            if (music == "") continue;
            foreach (long pid in e.Returns ? Fighters(e, true) : playersOn(e.Scene)) wanted[pid] = music;
        }
        UpdateHearts(active, now);
        foreach (long pid in _music.Keys.Where(pid => !wanted.ContainsKey(pid)).ToArray())
        {
            _music.Remove(pid);
            frameToPlayer(pid, World.SyncUpdate, World.Music(pid, ""));
        }
        foreach (var (pid, music) in wanted)
        {
            if (_music.GetValueOrDefault(pid) == music) continue;
            _music[pid] = music;
            frameToPlayer(pid, World.SyncUpdate, World.Music(pid, music));
        }
    }

    /// <summary>Only for the self-test, whose parts run side by side.</summary>
    internal string? OtherMusic;
}
