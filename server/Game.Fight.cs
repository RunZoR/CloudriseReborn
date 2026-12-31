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
                if (_fight.DeathOf(Pid(c.Selected!)) is not null) break;
                // Jumps and dashes get no answer, so only this line shows whether the client really used one. Not for everybody, that would flood the log.
                if (Trusted(c)) c.Log($"← Skill {cast.Skill}, {p.Length} bytes: {Convert.ToHexString(p)}");
                _fight.Pressed(Pid(c.Selected!), cast.Skill);
                await Use(c, cast, Travel.Face(p), false, stop);
                break;
            default:
                return false;
        }
        return true;
    }

    /// <summary>
    /// A skill is used. The client begins most of them by itself and only tells the server. From the back of a mount, in another body (the wolf of the Reaper, the fox of the Fox
    /// Mage) and for the few it must not foresee it asks instead (message 112, client/combat_system, use_skill_sync). Then it waits for the frame everybody else gets, and nothing
    /// happens for the player without it.
    /// </summary>
    async Task Use(Connection c, World.Cast cast, double? look, bool asked, CancellationToken stop)
    {
        long me = Pid(c.Selected!);
        if (!KnowsSkill(c, cast.Skill)) return;
        // The programs may make a skill cheaper at the moment it starts.
        if (!Allowed(c, _fight.HasPrograms || c.Resources?.Affords(c.Perks.Costs(cast.Skill)) != false, $"not enough qi or points for skill {cast.Skill}"))
        {
            await c.SendFrame(World.SyncUpdate, World.Resource(me, c.Resources!), stop); // it counts from what is really there
            return;
        }
        if (look is { } face) c.Place = c.Place with { Face = face };
        if (Fishing.Decides(cast.Skill))
        {
            // Here the client asks the program of the server first. It has told the player why not, and his own client may have begun already.
            PackTackle(c);
            if (!_fight.MayBegin(me, cast.Skill)) { await c.Send(stop, 694, me, 3L); return; }
        }
        object?[]? Rest() => _cooldowns.Use(me, cast.Skill, c.Perks, c.Perks.HasBar(cast.Skill));
        object?[]? refusal;
        if (Combat.HeartOf(cast.Skill) is { } heart)
        {
            if (!Allowed(c, Combat.RoleOf(c.Items!.Vocation, WayOf(c)) == (heart.Damage ? Combat.Damager : Combat.Healer), "Blade Heart of another way of fighting")) return;
            if (!_fight.SpendHeart(me, cast, heart, Rest, out refusal) && refusal is null) return;
        }
        else refusal = Rest();
        if (refusal is not null)
        {
            c.Log($"Skill {cast.Skill} is not ready yet");
            await c.Send(stop, (int)refusal[0]!, refusal[1..]);
            return;
        }
        if (!Mounts.IsRidersSkill(cast.Skill) && _fight.Dismount(me)) c.Log("Dismounted to use a skill");
        if (Combat.RescueOf(cast.Skill) is not null) Rescuing(c, cast.Target);
        if (cast.Skill is 1000060 or Combat.GlideSkill)
        {
            if (_fight.BeginGlide(me) && c.Admin) c.Log("Glide started");
            return;
        }
        long began = World.Moment;
        if (asked) cast = cast with { Time = began }; // his own client knows the skill by the same moment as all others
        var casting = World.Casting(me, c.Place, cast, began);
        lock (_world) foreach (var o in Viewers(me)) if (o != c || asked) o.Post(World.MoveCombat, casting);
        (c.Motion.Held, c.Motion.Jumped, c.Motion.Landed, c.Motion.SettleAt) = (true, Jumps.Contains(cast.Skill), false, 0);
        if (c.Motion.Jumped) c.Motion.JumpedAt = Environment.TickCount64;
        _fight.StopGesture(me);
        _fight.Sprint(me, cast.Skill);
        _fight.Cast(me, c.Place, cast, began);
        _fight.Soar(me, cast.Skill);
        await LessonCast(c, cast, stop);
    }

    /// <summary>
    /// 112: skill, target, the chosen place or nothing, where the player stands, what the program gets along, when. 14: the button that ends another body. 461: the player has
    /// broken off his skill, and how.
    /// </summary>
    async Task<bool> FormMessage(Connection c, int msg, object?[] a, CancellationToken stop)
    {
        if (!c.InWorld || msg is not (112 or 14 or 461)) return false;
        long me = Pid(c.Selected!);
        if (_fight.DeathOf(me) is not null) return true;
        if (msg == 14) return _fight.LeaveForm(me);
        if (msg == 461) { if (a.FirstOrDefault() is long and >= 0 and <= 20 and var how) _fight.BreakOff(me, (int)how); return true; }
        static Place? At(object? v) => (v is Float4 f ? [f.X, f.Y, f.Z, f.W] : v is LuaTable { Array: { Count: >= 3 } t } ? [.. t.Take(4).Select(Lua.Number).Select(n => n is null ? double.NaN : Lua.Real(n))] : (double[]?)null) is { } p
            && p.All(double.IsFinite) && p.All(x => Math.Abs(x) < 1e7) ? new(0, p[0], p[1], p[2], p.Length > 3 ? p[3] : 0) : null;
        if (a.ElementAtOrDefault(0) is long and > 0 and < 10_000_000 and var id && At(a.ElementAtOrDefault(3)) is { } from)
            await Use(c, World.Cast.Asked((int)id, a.ElementAtOrDefault(1) as long? ?? 0, At(a.ElementAtOrDefault(2)), from, a.ElementAtOrDefault(4) as LuaTable, (ushort)Random.Shared.Next(1, 10001)), from.Face, true, stop);
        return true;
    }

    static void Present(Connection to, Enemy e)
    {
        if (e.Unseen) return;
        to.Show(e.Npc.Uid);
        // It enters with one point more: the client passes over a value that stays the same, and its health is told once more after the plate
        to.Post(World.SyncEnter, World.EnterNpc(e.Npc, e.Hp / e.MaxHp, e.MaxHp + 1, e.RisesUntil > Environment.TickCount64));
        to.Post(World.SyncEnterFinish, World.EnterFinish(e.Npc.Uid));
        foreach (var part in World.Plate(e.Npc, e.MaxHp, e.Hp / e.MaxHp)) to.Post(World.SyncUpdate, part);
        if (e.MostShell > 0) to.Post(World.SyncUpdate, World.Shell(e.Npc.Uid, e.Shell, e.MostShell, !e.ShellBroken));
        if (e.Aim != 0)
        {
            to.Post(World.SyncUpdate, World.Health(e.Npc.Uid, e.Hp / e.MaxHp, true));
            to.Post(World.SyncUpdate, World.Aim(e.Npc.Uid, e.Aim));
            if (e.Form is null && Combat.StanceOf(e.Npc.Tid) is > 0 and var stance) to.Post(World.SyncUpdate, World.Stance(e.Npc.Uid, stance));
        }
        if (e.Form is not null) Dress(to, e);
        foreach (var (property, value) in e.Seen.ToArray()) to.Post(World.SyncUpdate, World.Look(e.Npc.Uid, property, value));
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
