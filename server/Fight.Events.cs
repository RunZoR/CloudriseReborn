namespace CloudriseReborn;

/// <summary>The enemies of the events in the open world, see <see cref="HeroicEvents"/>: they come while one goes on and leave with its end.</summary>
sealed partial class Fight
{
    /// <summary>A new enemy stands there, with so many times its usual health. It does not come back after its defeat.</summary>
    public void Arise(Quests.Npc npc, int map, double times)
    {
        var e = Add(npc, map);
        lock (_lock)
        {
            e.Times *= times;
            e.Hp = e.MaxHp;
        }
        Enter(e);
    }

    /// <summary>More players take part, so the enemy has more health from here on. The share it has lost stays lost.</summary>
    public void Toughen(long uid, double times)
    {
        lock (_lock)
        {
            if (_enemies.GetValueOrDefault(uid) is not { Dead: false } e || e.Times >= times) return;
            double part = e.Hp / e.MaxHp;
            e.Times = times;
            e.Hp = e.MaxHp * part;
            frameToViewers(e.Scene, uid, World.SyncUpdate, World.Vigour(uid, e.MaxHp, part));
        }
    }

    /// <summary>It is gone at once, also out of a fight, and leaves nothing.</summary>
    public void Withdraw(long uid)
    {
        lock (_lock)
        {
            if (_enemies.GetValueOrDefault(uid) is not { Dead: false } e) return;
            SendAway(e);
            Dismiss(e);
        }
    }
}
