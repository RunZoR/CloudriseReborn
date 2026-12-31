# Windows messages

[Protocol index](../PROTOCOL.md)

| ID or exchange | Starts at | Meaning |
|---|---|---|
| 467 | Client | RemoteInvokeToServer, allowlisted script and method |
| 714 | Server | RemoteInvokeToClient, exported handler |
| 467 | Client | Report a player: `scripts/common/complaint.lua`, Complaint with reason, pid, name and for `advertisement` and `rude` the source text of the chat line, if there is one. Reasons: negative, afk, advertisement, rude, waigua (cheating), gongzuoshi (gold farming). `custom` has reason, pid, text. No answer is known, the server writes a chat line. Read from the client scripts, not seen in the real client yet |
| 714 | Server | DesignFunction.SetSceneZoneListVisible with {zone = bool}, shows and hides named parts of the current map. Read from the client scripts, not seen in the real client yet |
| 467 → 714 | Client | Calendar: play_somethings_scheduler.RefreshRewardItem asks for ActivityRun.SetSignRewardTables with {{ID, szName, szTitle, szSignHelps, tSignRewards = {{tid, count}, ...}}}, number 0 for a day without a reward |
| 467 → 744 | Client | Calendar: play_somethings_scheduler.OnPlaySomethingsSigninRequesting signs in, activity_run.GetActivityRunReward("DailySign_1", day) takes an extra reward. Answer: SignDaily.bTodaySign, SignDaily.FirstSignTime (ms), Almanac.good1.dwBuffTID, ActivityRun.DailySign_1.Start, .State (days) and .GetReward.day, with the event AR_SignUpdate |
| 714 | Server | Calendar: ActivityRun.OpenUI(1) opens the window |
| 78 → 278 | Client | Hint for beginners: number, value. Answer number, how often seen, value |
| 284 → 690 | Client | Hint is over: number, broken off. Property 445 counts |
| 332 → 768 | Client | Card of another player |
| 230 → 496 | Client | Equipment worn by another player |
| 354 → 155, 386 → 534 | Client | Glyph pages, configurations |
| 516 → 404 | Client | Item from a line in the chat |
| 461 | Server | All titles: {[id] = {content?, start_time?, exist_time?}}, times in ms, both added are the end. Empty for one that lasts |
| 242, 661, 751 | Server | Title gained (id, info), lasts longer (id, info), gone (id) |
| 500, 184 | Client | Wear a title (id), take off the one at a place (1 over the head, 2 beside the name). Answered by property 175 |

RevivePanel.Open uses szNotice and button tables with bIsEnable, szText, dwCD and dwCostMoney. OnPlayerClickReviveButton types 1 here, 3 travel point, 5 leave instance. Reset 300, 253 and 15. Gestures require collection 587 then 85 and scripted buff 30000 (EmotionAct.dwEmotionActTID and qwStartTimeMS). Finger guess uses collection 1454, prompt 656 tag finger_guess, EmotionChooseResponse values 30 paper, 31 scissors, 32 rock. The result is a 378 line on channel 69, which the client lists as a system line (derived from finger_guess and chat_setting). The original also showed a win, loss or draw hint and counted achievement 1375, neither is built.

The 467 registry in Game.Windows accepts only registered script/function pairs. ModifyQuest, OnHomeOperationGuide, OnHomeOpenCraftFrame and OnHomeOpenHotkeyFrame are accepted without changing state. AcceptGuideQuest requires 4875 and exactly the two successors 4876 and 4877. Eligibility is checked separately. See [housing](Housing.md) and [dungeon entry](Finder.md).

## Lessons

Read from the client scripts, not seen in the real client yet. Script `scripts/common/skilltrain/lesson.lua`, module SkillTrain.

| ID | Sender | Content |
|---|---|---|
| 467 | Client | StartLesson(lesson), OnClientClickStart(lesson, step), OnExitScene(nil, nil), GetLessonReward(lesson, or below 0 the group) |
| 714 | Server | StartTrainTrace(lesson), StartStep(lesson, step), UpdateTrace(lesson, step, count), CompleteLesson(), UpdateLessonState(lesson) |
| 744 | Server | SkillTrain.CurrentLesson, SkillTrain.CurrentStep, SkillTrain.Complete with the lesson, SkillTrain.Reward with the lesson or the group below 0 |

The client sends OnClientClickStart only if both values match its window, so they go before StartStep.
