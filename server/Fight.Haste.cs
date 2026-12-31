using Wire = CloudriseReborn.World;

namespace CloudriseReborn;

/// <summary>
/// Haste. The client multiplies its times with four numbers that only the server knows: cooldowns with 244, casts with 1366, what comes again and again with 488 and the wait for qi with
/// 487. By the names of the properties the haste is turned into one number (1365), and each of the four can take away more. Nothing in this version gives more, so all of them are the same
/// here: 1 / (1 + haste), as the programs reckon when they need it themselves (buff/1034139). Without the programs nobody is faster, the times of the tables go by themselves then.
/// </summary>
sealed partial class Fight
{
    const long CastsFaster = 711;
    const int Haste = 835, HasteToo = 1524, WaitForSkills = 244, WaitForQi = 487, WaitForBeats = 488, WaitForCasts = 1366;
    /// <summary>What buffs, passives and programs add to it.</summary>
    static readonly string[] Hastes = ["prop_combat_cd_buff1_accelerate", "prop_combat_cd_buff2_accelerate", "prop_combat_cd_buff3_accelerate", "prop_combat_cd_skill_accelerate", "prop_combat_cd_add_accelerate"];

    double HasteOf(long who) => (_enemies.ContainsKey(who) ? 0 : statsOf(who).Haste) + Hastes.Sum(p => Buffs.Sum(who, p));

    /// <summary>How long somebody waits for something that takes a second without haste.</summary>
    public double WaitOf(long who) { lock (_lock) return _stage is null ? 1 : 1 / Math.Clamp(1 + HasteOf(who), 0.2, 5); }

    readonly Dictionary<long, (double Haste, double Longer)> _haste = []; // what the clients know
    /// <summary>
    /// Tells everybody how fast somebody casts now, and himself all of it. Longer: what makes the casts alone longer or shorter, a song of the Bard for example. What changes single skills is
    /// in their rows, see <see cref="Stage.Share"/>.
    /// </summary>
    void TellHaste(long who)
    {
        var (now, was) = ((HasteOf(who), Buffs.Sum(who, Stage.CastTime)), _haste.GetValueOrDefault(who));
        if (now == was || SceneOf(who) is not { } scene) return;
        if (now == default) _haste.Remove(who); else _haste[who] = now;
        double wait = WaitOf(who);
        frameToPlayer(who, Wire.SyncUpdate, Wire.Haste(who, now.Item1, wait));
        if (_stage is not { } stage) { messageToViewers(scene, who, [CastsFaster, who, wait, now.Item2]); return; }
        stage.Tell(scene, who, times => [CastsFaster, who, wait, now.Item2, .. times]);
        if (now.Item1 == was.Haste) return;
        double before = 1 / Math.Clamp(1 + was.Haste, 0.2, 5);
        foreach (int n in (int[])[Haste, HasteToo]) stage.Changes(who, n, was.Haste, now.Item1);
        foreach (int n in (int[])[WaitForSkills, WaitForQi, WaitForBeats, WaitForCasts]) stage.Changes(who, n, before, wait);
    }

    /// <summary>For somebody who has not seen him before, and for himself on another map.</summary>
    void ShowHaste(long owner, bool himself, List<(int, byte[])> frames)
    {
        if (!_haste.TryGetValue(owner, out var now)) return;
        if (himself) frames.Add((Wire.SyncUpdate, Wire.Haste(owner, now.Haste, WaitOf(owner))));
        frames.Add((Wire.ScriptFrame, Pickle.Pack(CastsFaster, owner, WaitOf(owner), now.Longer)));
    }
}
