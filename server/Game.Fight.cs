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
                _fight.Release(Pid(c.Selected!));
                break;
            case World.ClientCast when c.InWorld && p.Length <= World.Cast.Most && World.Cast.From(p) is { } cast: // a skill
                long me = Pid(c.Selected!);
                if (_fight.DeathOf(me) is not null) break;
                // Jumps and dashes get no answer, so only this line shows whether the client really used one. Administrators only, others would flood the log.
                if (c.Admin) c.Log($"← Skill {cast.Skill}, {p.Length} bytes: {Convert.ToHexString(p)}");
                if (!KnowsSkill(c, cast.Skill)) break;
                // The programs may make a skill cheaper at the moment it starts.
                if (!Allowed(c, _fight.HasPrograms || c.Resources?.Affords(c.Perks.Costs(cast.Skill)) != false, $"not enough qi or points for skill {cast.Skill}"))
                {
                    await c.SendFrame(World.SyncUpdate, World.Resource(me, c.Resources!), stop); // it counts from what is really there
                    break;
                }
                if (Travel.Face(p) is { } look) c.Place = c.Place with { Face = look };
                object?[]? StartCooldown() => _cooldowns.Use(me, cast.Skill, c.Perks);
                object?[]? refusal;
                if (Combat.HeartOf(cast.Skill) is { } cost)
                {
                    if (!Allowed(c, Combat.Knows(c.Items!.Vocation, cast.Skill) &&
                        Combat.RoleOf(c.Items.Vocation, (int)Combat.MasteryOf(c.Selected![IStorage.PreferenceKey] as LuaTable)) ==
                        (cost.Damage ? Combat.Damager : Combat.Healer), "wrong Blade Heart class or mastery")) break;
                    if (!_fight.UseHeart(me, cast, cost, StartCooldown, out refusal) && refusal is null) break;
                }
                else refusal = StartCooldown();
                if (refusal is not null)
                {
                    c.Log($"Skill {cast.Skill} is not ready yet");
                    await c.Send(stop, (int)refusal[0]!, refusal[1..]);
                    break;
                }
                if (!Mounts.IsRidersSkill(cast.Skill) && _fight.Dismount(me)) c.Log("Dismounted to use a skill");
                if (Combat.RescueOf(cast.Skill) is not null) Rescuing(c, cast.Target);
                if (cast.Skill is 1000060 or Combat.GlideSkill)
                {
                    if (_fight.BeginGlide(me) && c.Admin) c.Log("Glide started");
                    break;
                }
                var casting = World.Casting(me, c.Place, cast);
                lock (_world) foreach (var o in Viewers(me)) if (o != c) o.Post(World.MoveCombat, casting);
                (c.Motion.Held, c.Motion.Jumped, c.Motion.Landed, c.Motion.SettleAt) = (true, Jumps.Contains(cast.Skill), false, 0);
                _fight.StopGesture(me);
                _fight.Sprint(me, cast.Skill);
                _fight.Cast(me, c.Place, cast);
                _fight.Soar(me, cast.Skill);
                await LessonCast(c, cast, stop);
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
        if (e.MostShell > 0) to.Post(World.SyncUpdate, World.Shell(e.Npc.Uid, e.Shell, e.MostShell, !e.ShellBroken));
        if (e.Aim != 0)
        {
            to.Post(World.SyncUpdate, World.Health(e.Npc.Uid, e.Hp / e.MaxHp, true));
            to.Post(World.SyncUpdate, World.Aim(e.Npc.Uid, e.Aim));
            if (e.Form is null && Combat.StanceOf(e.Npc.Tid) is > 0 and var stance) to.Post(World.SyncUpdate, World.Stance(e.Npc.Uid, stance));
        }
        if (e.Form is not null) Dress(to, e);
    }

    /// <summary>Shows the body a boss has at the moment, and who sits on it.</summary>
    static void Dress(Connection to, Enemy e)
    {
        var form = e.Form!;
        if (e.RiderBefore != 0 && to.Hide(e.RiderBefore)) to.Post(World.SyncLeave, World.Leave([e.RiderBefore]));
        to.Post(World.SyncUpdate, World.Body(e.Npc.Uid, form.Model, form.Weapon, form.Moves));
        if (e.Rider is not { } rider) return;
        to.Show(rider.Uid);
        to.Post(World.SyncEnter, World.EnterRider(rider with { X = e.Npc.X, Y = e.Npc.Y, Z = e.Npc.Z, Face = e.Npc.Face }, form.Rider!.Model is { Length: > 0 } model ? model : rider.Text("prop_base_model_id"), form.Rider.Moves));
        to.Post(World.SyncEnterFinish, World.EnterFinish(rider.Uid));
        to.Post(World.ScriptFrame, Pickle.Pack(World.Seat(rider.Uid, e.Npc.Uid, form.Rider.Bind)));
    }
}
