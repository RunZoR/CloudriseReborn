namespace CloudriseReborn;

/// <summary>Skills, enemies on the map and getting up again.</summary>
sealed partial class Game
{
    async Task<bool> FightFrame(Connection c, int type, byte[] p, CancellationToken stop)
    {
        switch (type)
        {
            case 9 when c.InWorld && p.Length <= World.Cast.Most && World.Cast.From(p) is { } cast: // a skill
                long me = Pid(c.Selected!);
                if (_fight.DeathOf(me) is not null) break;
                // Jumps and dashes get no answer, so only this line shows whether the client really used one. Administrators only, others would flood the log.
                if (c.Admin) c.Log($"← Skill {cast.Skill}, {p.Length} bytes: {Convert.ToHexString(p)}");
                if (!KnowsSkill(c, cast.Skill)) break;
                if (Travel.Face(p) is { } look) c.Place = c.Place with { Face = look };
                if (_cooldowns.Use(me, cast.Skill) is { } refusal)
                {
                    c.Log($"Skill {cast.Skill} is not ready yet");
                    await c.Send(stop, (int)refusal[0]!, refusal[1..]);
                    break;
                }
                if (!Mounts.IsRidersSkill(cast.Skill) && _fight.Dismount(me)) c.Log("Dismounted to use a skill");
                var casting = World.Casting(me, c.Place, cast);
                lock (_world) foreach (var o in Viewers(me)) if (o != c) o.Post(World.MoveCombat, casting);
                _fight.Sprint(me, cast.Skill);
                _fight.Cast(me, c.Place, cast);
                _fight.Soar(me, cast.Skill);
                break;
            default:
                return false;
        }
        return true;
    }

    /// <summary>A fallen player stands up again at the travel point of the map. The client's own dialog for this is not answered yet.</summary>
    async Task Revive(Connection c, long pid, long death)
    {
        await Task.Delay(5000);
        await c.Gate.WaitAsync();
        try
        {
            if (!c.InWorld || c.Selected is not { } actor || Pid(actor) != pid || !Holds(c) || _fight.DeathOf(pid) != death) return;
            var fallback = Travel.BirthOf(c.Items!.Vocation);
            await GoTo(c, Travel.Command($"!karte {c.Place.Map}", 0) ?? fallback, CancellationToken.None);
            SavePlace(c);
        }
        finally { c.Gate.Release(); }
    }

    static void Present(Connection to, Enemy e)
    {
        to.Show(e.Npc.Uid);
        to.Post(World.SyncEnter, World.EnterNpc(e.Npc, e.Hp / e.MaxHp));
        to.Post(World.SyncEnterFinish, World.EnterFinish(e.Npc.Uid));
    }
}
