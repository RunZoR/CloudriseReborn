namespace CloudriseReborn;

/// <summary>Skills and enemies on the map. Getting up again is in Game.Windows.cs.</summary>
sealed partial class Game
{
    async Task<bool> FightFrame(Connection c, int type, byte[] p, CancellationToken stop)
    {
        switch (type)
        {
            case World.ClientChargeEnd when c.InWorld:
                if (_fight.DeathOf(Pid(c.Selected!)) is not null) break;
                if (Travel.Face(p) is { } way) c.Place = c.Place with { Face = way };
                LetGoOfSkill(c, Pid(c.Selected!));
                break;
            case World.ClientCast when c.InWorld && p.Length <= World.Cast.Most && World.Cast.From(p) is { } cast: // a skill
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
                (c.Motion.Held, c.Motion.Jumped, c.Motion.SettleAt) = (true, Jumps.Contains(cast.Skill), 0);
                _fight.StopGesture(me);
                _fight.Sprint(me, cast.Skill);
                _fight.Cast(me, c.Place, cast);
                _fight.Soar(me, cast.Skill);
                break;
            default:
                return false;
        }
        return true;
    }

    static void Present(Connection to, Enemy e)
    {
        to.Show(e.Npc.Uid);
        to.Post(World.SyncEnter, World.EnterNpc(e.Npc, e.Hp / e.MaxHp));
        to.Post(World.SyncEnterFinish, World.EnterFinish(e.Npc.Uid));
        if (e.Aim != 0) to.Post(World.SyncUpdate, World.Aim(e.Npc.Uid, e.Aim));
    }
}
