namespace CloudriseReborn;

/// <summary>
/// The dance of Madam Bei Li (map 1048). Fifty layers of her spell make somebody dance, and so does the skill with which she charms all of them. The window with the arrows is in the
/// client (MoreThanDance_beili): it is started with the points that are enough, counts them itself and tells how it went. Whoever fails goes over to her side.
/// The script that started it was on the original server only, the program of 3333283 asks for two of its functions.
/// </summary>
sealed partial class Fight
{
    const string DanceWindow = "MoreThanDance_beili", DanceFile = "common/dance_beili";
    const int Dancing = 3333283, TurnedOver = 3333284;
    const long DancePoints = 6; // guessed, that is two to four rounds. The client gives one point for a late or early beat and three for one on the spot
    const long DanceTune = 1, DanceMinutes = 1; // the only tune it has, with 105 beats a minute. After the last one the client says that it went wrong
    const int DanceMost = 65_000; // for a client that says nothing

    /// <summary>How long somebody has been dancing, in milliseconds. Null if nobody makes him.</summary>
    public long? DancesFor(long pid) { lock (_lock) return _stage?.DancesFor(pid); }

    /// <summary>The client of somebody says how the dance ended. When it was broken off the window says so as well, then there is nothing to do.</summary>
    public void DanceOver(long pid, bool well) { lock (_lock) _stage?.DanceOver(pid, well); }

    sealed partial class Stage
    {
        /// <summary>What programs ask of scripts that only the original server had, as far as it is known what those did. All others do nothing.</summary>
        static readonly Dictionary<(string File, string Function), Action<Stage, object?[]>> Served = new()
        {
            [(DanceFile, "StartDanceGameQuest")] = (s, a) => { if (V(a, 0) is Figure { IsPlayer: true } who) s.Dance(who, N(a, 1)); },
            [(DanceFile, "EndDanceGameQuest")] = (s, a) => { if (V(a, 0) is Figure { IsPlayer: true } who) s.BreakDance(who); },
        };

        readonly Dictionary<long, long> _dances = []; // who dances, and since when

        /// <summary>The number tells the client how many arrows there are in a round: 14 to 17 and 24 to 27, by the difficulty.</summary>
        void Dance(Figure who, long number)
        {
            long since = _dances[who.Uid] = Clock;
            Window(who, "StartNewGameDance", DanceTune, DanceMinutes, false, DancePoints, 0L, number);
            Later(DanceMost, () => { if (_dances.GetValueOrDefault(who.Uid) == since) DanceOver(who.Uid, false); });
        }

        void BreakDance(Figure who) { if (_dances.Remove(who.Uid)) Window(who, "EndSequence"); }

        void Window(Figure who, string function, params object?[] values) => Invoke(who, [who, DanceWindow, function, .. values]);

        public long? DancesFor(long pid) => _dances.TryGetValue(pid, out long since) ? Clock - since : null;

        public void DanceOver(long pid, bool well)
        {
            if (!_dances.Remove(pid) || F.Buffs.Find(pid, Dancing) is not { } spell) return;
            F.Buffs.Remove(pid, Dancing);
            if (!well && Of(pid) is { IsGone: false } who) Give(who, TurnedOver, spell.From, 1, 0);
        }
    }
}
