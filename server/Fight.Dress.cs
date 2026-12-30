namespace CloudriseReborn;

/// <summary>
/// What a fight wants to know of the equipment. The passives of tanks and healers count the pieces that are made for them: with a full set they hit harder, more so with better equipment.
/// Mastery strengthens the skills those passives name.
/// </summary>
sealed partial class Fight
{
    const int Clothes = 222, GearLevel = 295, MostGearLevel = 1084;

    /// <summary>Without the programs no passive says which skills mastery is for, so it counts half for all of them.</summary>
    double Mastered(Stats stats) => _stage is null ? stats.Power : 1;

    readonly Dictionary<long, Stats> _clothes = []; // what each player wore the last time his passives have looked

    readonly Dictionary<long, (double, double, double, double)> _trained = []; // what the window of each player shows
    void TellTraining(long who)
    {
        var now = (Buffs.Sum(who, Buffs.TanksAttack) + Buffs.Sum(who, Buffs.HealersAttack), Buffs.Sum(who, Buffs.MoreArmour), Buffs.Sum(who, Buffs.TanksThreat), Buffs.Sum(who, Buffs.Healing));
        if (_trained.GetValueOrDefault(who) == now) return;
        _trained[who] = now;
        frameToPlayer(who, World.SyncUpdate, World.Trained(who, now.Item1, now.Item2, now.Item3, now.Item4));
    }

    /// <summary>Looks whether somebody has changed his equipment, and tells the programs. Called with the lock held.</summary>
    void SeeClothes(long who)
    {
        TellTraining(who);
        TellMight(who);
        var (now, was) = (statsOf(who), _clothes.GetValueOrDefault(who));
        if (now == was) return;
        _clothes[who] = now;
        if (_stage is not { } stage || was is null) return;
        if (now.Shown(331) == was.Shown(331) && now.Pieces.SequenceEqual(was.Pieces)) return;
        stage.Changes(who, GearLevel, was.Shown(GearLevel), now.Shown(GearLevel));
        stage.Changes(who, Clothes, null, new Lua.Table());
    }

    sealed partial class Stage
    {
        /// <summary>A worn piece as the programs see it.</summary>
        sealed class Piece(Stage s, int ways, bool pvp) : Thing(s)
        {
            /// <summary>Every kind of fighter, for pieces of which the client does not say it.</summary>
            const long Anybody = 30;
            protected override Dictionary<string, Lua.Native> All => Own;
            static readonly Dictionary<string, Lua.Native> Own = Methods<Piece>(new()
            {
                ["IsTreasure"] = (_, _) => false, ["GetRecommendMastery"] = (p, _) => p.Ways, ["IsPVPEquipment"] = (p, _) => p.Pvp,
            });
            long Ways => ways > 0 ? ways : Anybody;
            bool Pvp => pvp;
        }

        /// <summary>1 is what somebody wears.</summary>
        Lua.Table PiecesOf(long who, long where) => where == 1 ? Lua.Table.Of([.. F.StatsOf(who).Pieces.Select(p => (object?)new Piece(this, p.Ways, p.Pvp))]) : new();
    }
}
