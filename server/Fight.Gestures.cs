namespace CloudriseReborn;

/// <summary>
/// Gestures. What ends one is read from the client's script of buff 30000: its time, a fight, a skill or jump, death, and for some of them walking.
/// Rock-paper-scissors follows the client's scripts/emotionaction/finger_guess.
/// </summary>
sealed partial class Fight
{
    const double GuessRange = 1000; // 10 metres, our own rule
    const int GestureRest = 300;    // milliseconds. The table says 500, but messages do not always travel equally fast
    const int GuessRest = 3000;     // until the next invitation, our own rule: each one opens a box at the other player

    // Rival and Choice belong to rock-paper-scissors, Box is the invitation that is still open at the rival.
    sealed class Acting(Gestures.Gesture gesture, Place at)
    {
        public readonly Gestures.Gesture Gesture = gesture;
        public readonly Place At = at;
        public long Rival;
        public int Choice, Box;
    }

    readonly Dictionary<long, Acting> _acting = [];
    readonly Dictionary<long, (long Gesture, long Guess)> _gestured = []; // when the last ones began
    int _lastGuessBox = 2_000_000; // apart from the boxes of the groups and the trades

    /// <summary>The player does a gesture, or ends one that lasts by asking for it again. False if it is not possible now.</summary>
    public bool Gesture(long pid, Gestures.Gesture gesture)
    {
        lock (_lock)
        {
            if (!CanAct(pid)) return false;
            if (gesture.Time <= 0 && _acting.TryGetValue(pid, out var old) && old.Gesture.Act == gesture.Act) { StopActing(pid); return true; }
            _gestured[pid] = (Environment.TickCount64, _gestured.GetValueOrDefault(pid).Guess);
            Act(pid, gesture);
            return true;
        }
    }

    bool CanAct(long pid) => where(pid) is not null && !_fallen.ContainsKey(pid) && !Buffs.IsHelpless(pid)
        && (!_gestured.TryGetValue(pid, out var last) || Environment.TickCount64 - last.Gesture >= GestureRest);

    Acting Act(long pid, Gestures.Gesture gesture, long rival = 0)
    {
        StopActing(pid); // a new buff each time: the client starts the movement when one begins
        Halt(pid);
        var values = new LuaTable().Set("EmotionAct.dwEmotionActTID", gesture.Act).Set("EmotionAct.qwStartTimeMS", DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());
        if (rival != 0) values.Set("EmotionAct.qwTargetUID", rival);
        var acting = _acting[pid] = new(gesture, where(pid)!) { Rival = rival };
        Buffs.Give(pid, Gestures.Buff, 1, gesture.Time, pid, values);
        return acting;
    }

    public void StopGesture(long pid) { lock (_lock) StopActing(pid); }

    void StopActing(long pid)
    {
        if (!_acting.Remove(pid, out var acting)) return;
        Buffs.Remove(pid, Gestures.Buff);
        if (acting.Gesture.Act != Gestures.Waiting) return;
        Invoke(pid, "CloseFingerGuess");
        if (acting.Box != 0) frameToPlayer(acting.Rival, World.ScriptFrame, Pickle.Pack(Trades.BoxGone, acting.Box));
    }

    /// <summary>Those whose time is up. The buff is gone already.</summary>
    void EndActs() { foreach (long pid in _acting.Keys.ToArray()) if (!Buffs.Has(pid, Gestures.Buff)) StopActing(pid); }

    /// <summary>The player reported its position.</summary>
    void WalkedWhileActing(long pid, Place at)
    {
        if (_acting.TryGetValue(pid, out var acting) && acting.Gesture.Stops && Math.Abs(at.X - acting.At.X) + Math.Abs(at.Y - acting.At.Y) > 30) StopActing(pid);
    }

    void Invoke(long pid, string function, params object?[] values) =>
        frameToPlayer(pid, World.ScriptFrame, Pickle.Pack([World.InvokeClient, "QuickAction", function, .. values]));

    bool InGuessRange(long pid, long rival) => where(pid) is { } a && where(rival) is { } b && a.Scene == b.Scene
        && Math.Pow(a.X - b.X, 2) + Math.Pow(a.Y - b.Y, 2) + Math.Pow(a.Z - b.Z, 2) <= GuessRange * GuessRange;

    bool Waits(long pid) => _acting.TryGetValue(pid, out var a) && a.Gesture.Act == Gestures.Waiting;

    /// <summary>Invites the other player to rock-paper-scissors. Card says who asks, for the box the other one gets.</summary>
    public bool Challenge(long pid, long rival, LuaTable card)
    {
        lock (_lock)
        {
            long now = Environment.TickCount64;
            if (rival == pid || !CanAct(pid) || Waits(pid) || Waits(rival) || _fallen.ContainsKey(rival) || !InGuessRange(pid, rival)) return false;
            if (_acting.Values.Any(a => a.Box != 0 && a.Rival == rival)) return false; // one invitation at a time
            if (_gestured.TryGetValue(pid, out var last) && now - last.Guess < GuessRest) return false;
            _gestured[pid] = (now, now);
            var waiting = Gestures.Guess[Gestures.Waiting];
            var acting = Act(pid, waiting, rival);
            acting.Box = ++_lastGuessBox;
            Invoke(pid, "OpenFingerGuess", rival);
            frameToPlayer(rival, World.ScriptFrame, Pickle.Pack(Trades.Box, new LuaTable(new LuaTable().Set("msg_id", acting.Box).Set("tag", "finger_guess")
                .Set("timeout", waiting.Time).Set("func", true).Set("pinfo", card))));
            return true;
        }
    }

    /// <summary>One of the two has chosen. Only counts for those who play with each other, and once both have chosen they show it.</summary>
    /// <param name="answer">What the rival has chosen once the round is over, 0 before.</param>
    public bool Choose(long pid, long rival, int choice, out int answer)
    {
        answer = 0;
        lock (_lock)
        {
            if (choice is not (Gestures.Paper or Gestures.Scissors or Gestures.Rock) || rival == pid || _fallen.ContainsKey(pid) || !InGuessRange(pid, rival)) return false;
            var theirs = _acting.GetValueOrDefault(rival) is { Gesture.Act: Gestures.Waiting } t && t.Rival == pid ? t : null;
            if (Waits(pid))
            {
                if (_acting[pid].Rival != rival) return false;
                _acting[pid].Choice = choice;
            }
            else
            {
                if (theirs is null || Buffs.IsHelpless(pid)) return false; // nobody has asked
                theirs.Box = 0; // the client has closed it itself
                Act(pid, Gestures.Guess[Gestures.Waiting], rival).Choice = choice;
            }
            if (theirs is not { Choice: > 0 }) return true;
            answer = theirs.Choice;
            Act(pid, Gestures.Guess[choice]);
            Act(rival, Gestures.Guess[answer]);
            return true;
        }
    }
}
