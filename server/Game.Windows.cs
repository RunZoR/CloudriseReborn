namespace CloudriseReborn;

/// <summary>
/// The buttons of many windows share one message: 467 names a script of the original server, one of its functions and the values
/// (SYSTEM.RemoteInvokeToServer). Nothing is run by that name here. The names are only looked up in the list below, everything else is logged.
/// The way back is 714: a window of the client, one of the functions it offers, and the values.
/// </summary>
sealed partial class Game
{
    internal const int InvokeServer = 467;
    const int TargetChosen = 159;
    const string DungeonScript = "scripts/system_modules/system_utilities/dungeon_enter.lua";

    /// <summary>False if the values are not what the button sends.</summary>
    delegate Task<bool> WindowButton(Connection c, object?[] values, CancellationToken stop);

    Dictionary<(string Script, string Function), WindowButton>? _buttons;
    Dictionary<(string Script, string Function), WindowButton> Buttons => _buttons ??= new()
    {
        [("scripts/common/player.lua", "OnPlayerClickReviveButton")] = ReviveButton,
        [(ComplaintScript, "Complaint")] = ComplaintButton,
        [(FishingScript, "GetGDMFishBookInfo")] = FishInfoButton,
        [("scripts/emotionaction/finger_guess.lua", "EmotionChooseResponse")] = GuessButton,
        [("scripts/combat/buff/2015.lua", "OnFollowPlayer")] = FollowButton,
        [("scripts/common/dance_beili.lua", "OnPlayerDanceEnd")] = DanceButton,
        [("scripts/common/dance_beili.lua", "OnBeatSuccess")] = (_, _, _) => Task.FromResult(true), // one on the spot, the client counts them
        [("scripts/combat/zf_ride.lua", "OnInviteRide")] = RideButton,
        [(Shouts.Script, "SetShoutType")] = (c, v, s) => ShoutButton(c, "SetShoutType", v, s), [(Shouts.Script, "SelectPlan")] = (c, v, s) => ShoutButton(c, "SelectPlan", v, s),
        [(Shouts.Script, "SelectSkill")] = (c, v, s) => ShoutButton(c, "SelectSkill", v, s), [(Shouts.Script, "SavePlan")] = (c, v, s) => ShoutButton(c, "SavePlan", v, s),
        [(Shouts.Script, "OnEnablePlan")] = (c, v, s) => ShoutButton(c, "OnEnablePlan", v, s), [(Shouts.Script, "TransformCVValue")] = (c, v, s) => ShoutButton(c, "TransformCVValue", v, s),
        [("scripts/combat/zf_ride.lua", "OnResponse")] = (c, v, _) => AnswerButton(c, "zf_ride", v),
        [("scripts/combat/yf_ride.lua", "OnResponse")] = (c, v, _) => AnswerButton(c, "yf_ride", v),
        [("scripts/combat/yf_pet_smsumpet.lua", "OnResponse")] = (c, v, _) => AnswerButton(c, "yf_pet_smsumpet", v),
        [(Agenda.Script, "SendTableToClient")] = PracticeButton,
        [(CalendarScript, "RefreshRewardItem")] = CalendarListButton,
        [(CalendarScript, "OnPlaySomethingsSigninRequesting")] = SignInButton,
        [(RewardScript, "GetActivityRunReward")] = SignExtraButton,
        [(Agenda.Script, "SendSeosonGoalReward")] = GoalButton,
        [(Agenda.Script, "SendSeasonGoalProgress")] = PrizeButton,
        [(Agenda.Script, "SendSeasonGoalRewardTotal")] = PrizeButton,
        [(Agenda.Script, "SetExtendRedPoint")] = (_, _, _) => Task.FromResult(true),
        [(DungeonScript, "PlayerEnterDungens")] = EnterDungeonButton,
        [(DungeonScript, "PlayerResetDungens")] = ResetDungeonButton,
        [(DungeonScript, "ReplenishPlayer")] = RefillButton,
        [(LessonScript, "StartLesson")] = StartLessonButton,
        [(LessonScript, "OnClientClickStart")] = StartStepButton,
        [(LessonScript, "OnExitScene")] = LeaveLessonButton,
        [(LessonScript, "GetLessonReward")] = LessonRewardButton,
        [(TreasureScript, "MarkTreasureMap")] = MarkTreasureButton,
        [(TreasureScript, "ResetTreasureMap")] = ResetTreasureButton,
        [(TreasureScript, "DiscardTreasureMap")] = DiscardTreasureButton,
        [(TreasureHover, "OnTreasureHover")] = async (c, v, stop) => v is [long uid, ..] && (await TreasureTalk(c, uid, stop) || await HiddenTalk(c, uid, stop) || true),
        [(TreasureHover, "OnTreasureInit")] = (_, _, _) => Task.FromResult(true),
        [(HomeScript, "PlayerTransport")] = HomeTravelButton,
        [("scripts/activities/guide.lua", "AcceptGuideQuest")] = AcceptHomeGuide,
        [(HomeScript, "PlayerWaterSoil")] = WaterButton,
        [(HomeScript, "PlayerHomeUnStuck")] = (c, v, stop) => HomeOnly(true, () => HomeUnstuck(c, stop)),
        [(HomeScript, "PlayerClearDecorations")] = (c, v, stop) => HomeOnly(true, () => ClearHome(c, stop)),
        // A window opening alone is no proof of quest progress.
        [("scripts/common/home/guide/quest_custom.lua", "ModifyQuest")] = ResidenceSummary,
        [("scripts/common/home/home_quest.lua", "CheckSendReward")] = ResidenceReward,
        [("scripts/common/home/home_callback.lua", "OnHomeOperationGuide")] = (_, _, _) => Task.FromResult(true),
        [("scripts/common/home/home_callback.lua", "OnHomeOpenCraftFrame")] = (_, _, _) => Task.FromResult(true),
        [("scripts/common/home/home_callback.lua", "OnHomeOpenHotkeyFrame")] = (_, _, _) => Task.FromResult(true),
    };

    async Task<bool> WindowMessage(Connection c, int msg, object?[] a, CancellationToken stop)
    {
        switch (msg)
        {
            case InvokeServer when a is [string script, string function, ..]:
                if (!Buttons.TryGetValue((script, function), out var button)) c.Log($"Window button {Pickle.Dump(function)} is not answered yet");
                else if (c.InWorld && c.Selected is not null && Holds(c) && !await button(c, a[2..], stop)) c.Log($"Window button {function}: unexpected values");
                break;
            case InvokeServer:
                c.Log("Window button without a name");
                break;
            case TargetChosen: // 1: the chosen target, 2: what is under the mouse
                if (a is [1L, long target, ..] && target != c.Target)
                {
                    long before = c.Target;
                    c.Target = target;
                    if (c.InWorld) _fight.Chose(Pid(c.Selected!), before, target);
                }
                break;
            default:
                return false;
        }
        return true;
    }

    // Ctrl+J names the first quest and its two successors. Only the server starts follow-ups.
    async Task<bool> AcceptHomeGuide(Connection c, object?[] values, CancellationToken stop)
    {
        if (values is not [4875L, LuaTable { Array: [4876L, 4877L], Hash.Count: 0 }] || c.Quests is not { } q) return false;
        if (!q.CanAccept(4875))
        {
            if (!q.Active.ContainsKey(4875) && !q.Done.Contains(4875) && c.Watch.Lines.Take())
                await Tell(c, "You do not meet the requirements for Home in the Clouds yet.", stop);
            return true;
        }
        await Quests.Accept(c, q, 4875, stop);
        await SaveQuests(c, stop);
        return true;
    }

    async Task<bool> WaterButton(Connection c, object?[] values, CancellationToken stop)
    {
        if (values is not [long planet, long island, long soil]) return false;
        if (Allowed(c, c.Watch.Home.Take(), "too many messages about homes")) await Water(c, planet, island, soil, stop);
        return true;
    }

    // ---- getting up again

    const int ReviveHere = 1, ReviveAtStation = 3; // the numbers of the buttons in addons/RevivePanel
    const int HereRest = 180_000;                  // until the next time on the spot, our own rule
    /// <summary>Whoever does not choose stands up at the travel point after this time, in milliseconds. The self-test makes it shorter.</summary>
    internal static int LongestFall { get => OwnLongestFall.Now; set => OwnLongestFall.Now = value; }
    static readonly Setting<int> OwnLongestFall = new(60_000);
    readonly System.Collections.Concurrent.ConcurrentDictionary<long, long> _hereAgain = []; // by player, in ticks

    /// <summary>The character fell: shows the choice, and does not wait for it forever.</summary>
    async Task Fallen(Connection c, long pid, long death)
    {
        int patience = LongestFall;
        bool copy = c.Place.Copy is { Map: not HomeRules.Map };
        // Holds the gate, so that a late message does not open the window again after the player has risen.
        async Task<bool> Offer(bool free, bool again = false)
        {
            await c.Gate.WaitAsync();
            try
            {
                if (!StillFallen(c, pid, death)) return false;
                if (!again) ShowRespawnPoints(c);
                else if (_offers.TryGetValue(pid, out var raised) && raised.Death == death && raised.Until > Environment.TickCount64) return true; // somebody helps already
                else await CloseRevivePanel(c, CancellationToken.None);
                double rest = Math.Max(0, _hereAgain.GetValueOrDefault(pid) - Environment.TickCount64);
                var choice = new LuaTable().Set("szNotice", free ? "You are badly hurt." : "You are badly hurt. Your group can raise you.")
                    .Set("tSelfRevive", new LuaTable().Set("bIsEnable", free).Set("szText", "Revive here").Set("dwCD", (long)Math.Ceiling(rest / 1000)))
                    .Set("tCampRevive", new LuaTable().Set("bIsEnable", free).Set("szText", copy ? "Return to the beginning" : "Return to the travel point"));
                if (copy) choice.Set("tExitRevive", new LuaTable().Set("bIsEnable", true).Set("szText", "Leave the dungeon"));
                await c.Send(CancellationToken.None, World.InvokeClient, "RevivePanel", "Open", choice);
                if (!again) await ShowHint(c, Hints.Revival, CancellationToken.None);
                return true;
            }
            finally { c.Gate.Release(); }
        }
        // While the others fight a boss, only they can help. When that is over, everything is offered.
        bool battle = copy && _fight.IsBattle(c.Place.Scene);
        if (!await Offer(!battle)) return;
        if (battle)
        {
            while (StillFallen(c, pid, death) && _fight.IsBattle(c.Place.Scene)) await Task.Delay(500);
            if (!await Offer(true, again: true)) return;
        }
        await Task.Delay(copy && _teams.SizeOf(pid) > 1 ? patience * 5 : patience); // the others may still win, or raise it
        while (_offers.TryGetValue(pid, out var offer) && offer.Death == death && offer.Until - Environment.TickCount64 is > 0 and var left) await Task.Delay((int)left);
        await c.Gate.WaitAsync();
        try { if (StillFallen(c, pid, death)) await ReviveAway(c, CancellationToken.None); }
        finally { c.Gate.Release(); }
    }

    bool StillFallen(Connection c, long pid, long death) => c.InWorld && c.Selected is { } actor && Pid(actor) == pid && Holds(c) && _fight.DeathOf(pid) == death;

    async Task ReviveAway(Connection c, CancellationToken stop)
    {
        await CloseRevivePanel(c, stop);
        await GoTo(c, c.Place.Copy is { } copy ? BackTo(copy) : RealmStart(c.Place.Map) ?? CampOf(c) ?? Travel.Command($"!karte {c.Place.Map}", 0) ?? Travel.BirthOf(c.Items!.Vocation), stop);
        SavePlace(c);
        await RefillElixirs(c, stop);
    }

    static Task CloseRevivePanel(Connection c, CancellationToken stop) => c.Send(stop, World.InvokeClient, "RevivePanel", "Close");

    /// <summary>The template of the "Open World Respawn Point". As soon as it appears, the client puts a green marker on it (addons/ScreenFocusTracker/SpecialTIDsTracker).</summary>
    internal const int RespawnPoint = 88;

    /// <summary>Only the fallen see respawn points, and whoever has a quest to use one.</summary>
    bool SeesRespawnPoints(Connection c) => c.Selected is { } actor && _fight.DeathOf(Pid(actor)) is not null || UsesRespawnPoints(c);

    static bool UsesRespawnPoints(Connection c) => c.Quests is { } s && Quests.SignOf(s, c.Place.Map, RespawnPoint) == Quests.Asked;

    /// <summary>Called whenever that may have changed: after a fall, a revival and a change of the quests.</summary>
    void ShowRespawnPoints(Connection c)
    {
        if (!c.InWorld) return;
        foreach (var point in Quests.On(c.Place.Map).Where(n => n.Tid == RespawnPoint))
            if (SeesRespawnPoints(c)) Present(c, point);
            else if (c.Hide(point.Uid)) c.Post(World.SyncLeave, World.Leave([point.Uid]));
    }

    /// <summary>An administrator raises somebody on the spot. The wait of the button neither counts nor begins again. The gate of the player is held.</summary>
    async Task<bool> ReviveByCommand(Connection t, CancellationToken stop)
    {
        if (!t.InWorld || t.Selected is not { } actor || !_fight.Rise(Pid(actor))) return false;
        _offers.TryRemove(Pid(actor), out _);
        t.Log("The character stands up on the spot by command");
        ShowRespawnPoints(t);
        await CloseRevivePanel(t, stop);
        return true;
    }

    const int DanceLeast = 4000; // ms. The first beat that counts comes later than this

    /// <summary>The window of a dance says how it ended (Fight.Dance.cs). The client counts the points, so there is only the time to go by.</summary>
    Task<bool> DanceButton(Connection c, object?[] values, CancellationToken stop)
    {
        if (values is not [LuaTable end, ..] || end["bResult"] is not bool well) return Task.FromResult(false);
        long me = Pid(c.Selected!);
        if (Allowed(c, !well || _fight.DancesFor(me) is null or >= DanceLeast, "a dance that is over too soon")) _fight.DanceOver(me, well);
        return Task.FromResult(true);
    }

    async Task<bool> ReviveButton(Connection c, object?[] values, CancellationToken stop)
    {
        if (values is not [LuaTable choice] || choice["nReviveType"] is not long kind) return false;
        long pid = Pid(c.Selected!), now = Environment.TickCount64;
        if (_fight.DeathOf(pid) is null) return true; // a second click
        if (kind is ReviveHere or ReviveAtStation && c.Place.Copy is { Map: not HomeRules.Map } && _fight.IsBattle(c.Place.Scene))
        {
            await Tell(c, "Only your group can raise you while the boss fights", stop);
            return true;
        }
        switch (kind)
        {
            case ReviveHere:
                if (now < _hereAgain.GetValueOrDefault(pid) - 1000) { c.Log("Revival on the spot is not ready yet"); break; }
                if (!_fight.Rise(pid)) break;
                _hereAgain[pid] = now + (_guilds.Has(pid, GuildRules.FasterRevival) ? HereRest / 2 : HereRest);
                c.Log("The character stands up on the spot");
                ShowRespawnPoints(c);
                await CloseRevivePanel(c, stop);
                break;
            case ReviveByFriend:
                if (!_offers.TryRemove(pid, out var offer) || offer.Death != _fight.DeathOf(pid) || now > offer.Until + 1000 || !_fight.Rise(pid, RescuedHealth)) break;
                c.Log($"The character stands up with the help of {offer.By}");
                ShowRespawnPoints(c);
                await CloseRevivePanel(c, stop);
                break;
            case ReviveAtStation:
                await ReviveAway(c, stop);
                break;
            case ReviveLeave when c.Place.Copy is not null:
                await CloseRevivePanel(c, stop);
                await LeaveDungeon(c, stop);
                break;
            default:
                return false; // the other buttons are never shown
        }
        return true;
    }

    // ---- gestures

    async Task<bool> GestureMessage(Connection c, int msg, object?[] a, CancellationToken stop)
    {
        // The window sends the same message for gestures and mounts, the number tells them apart.
        if (msg != 85 || !c.InWorld || At(a, 0) is not { } id || id is < 1 or > int.MaxValue || Gestures.Find((int)id) is not { } gesture) return false;
        if (!Allowed(c, c.Watch.Casts.Take(), "too many skills at once")) return true;
        long pid = Pid(c.Selected!);
        if (id != Gestures.GuessId) { if (!_fight.Gesture(pid, gesture)) c.Log($"Gesture {id} is not possible now"); }
        else if (c.Target == 0 || !IsPlayer(c.Target) || !c.Sees(c.Target)) await Tell(c, "Choose another player as your target first", stop);
        else if (IgnoredBy(c.Target, pid) || !_fight.Challenge(pid, c.Target, Teams.Card(c))) await Tell(c, "Rock-paper-scissors is not possible with this player right now", stop);
        return true;
    }

    bool IsPlayer(long id) { lock (_world) return _online.ContainsKey(id); }
    bool IgnoredBy(long id, long pid) { lock (_world) return _online.GetValueOrDefault(id)?.Ignores(pid) == true; }

    Task<bool> GuessButton(Connection c, object?[] values, CancellationToken stop)
    {
        if (values is not [long rival, long choice] || choice is < Gestures.Paper or > Gestures.Rock) return Task.FromResult(false);
        long pid = Pid(c.Selected!);
        if (!_fight.Choose(pid, rival, (int)choice, out int answer)) c.Log("Rock-paper-scissors: nobody is waiting for this choice");
        else if (answer != 0) TellGuess(c, pid, (int)choice, rival, answer);
        return Task.FromResult(true);
    }

    /// <summary>Whoever sees one of the two reads the result once. The original server used channel 69 as well: a system line of the chat.</summary>
    void TellGuess(Connection c, long pid, int choice, long rival, int answer)
    {
        lock (_world)
        {
            if (!_online.TryGetValue(rival, out var other)) return;
            var line = Pickle.Pack(World.ChatMessage, 69L, "", Gestures.Outcome(NameOf(c), choice, NameOf(other), answer), null);
            foreach (var o in Viewers(pid).Union(Viewers(rival)).ToArray()) o.Post(World.ScriptFrame, line);
        }
    }
}
