# Windows messages

[Protocol index](../PROTOCOL.md)

| ID or exchange | Starts at | Meaning |
|---|---|---|
| 467 | Client | RemoteInvokeToServer, allowlisted script and method |
| 714 | Server | RemoteInvokeToClient, exported handler |
| 714 | Server | DesignFunction.SetSceneZoneListVisible with {zone = bool}, shows and hides named parts of the current map. Read from the client scripts, not seen in the real client yet |
| 78 → 278 | Client | Hint for beginners: number, value. Answer number, how often seen, value |
| 284 → 690 | Client | Hint is over: number, broken off. Property 445 counts |
| 332 → 768 | Client | Card of another player |
| 230 → 496 | Client | Equipment worn by another player |
| 354 → 155, 386 → 534 | Client | Glyph pages, configurations |
| 516 → 404 | Client | Item from a line in the chat |
| 410 → 651, 716 | Client | Opens the own card. 651: `{about, {[part]=piece}, {[layer]=piece}, stickers}`, `{[kind]={[id]=true}}` with what can be used, whether it was saved. 716: the card, opens the window |
| 251 → 651 | Client | Saves the card in the same form |
| 458 | Client | Line about oneself, at most 65 letters. Everybody nearby gets property 108 |
| 510, 147, 358, 79 | Client | Slot and boolean: one piece of the outfit. Boolean: clothes from the wardrobe. 0 ears or 1 tail and boolean. Boolean: weapon away outside of a fight |
| 105 | Client | Dice: lowest and highest number. The answer is a line on channel 64 |
| 402 | Server | Name of the set of lights that shines, time to go over |
| 490, 733 | Server | Scene, `{[name]=value}`: values of the map, such as `Scene.AreaGroup.nDayNightPhase`, `szCurDayNight`, `szNextDayNight`, `qwDayNightChangeTimestamp` |

RevivePanel.Open uses szNotice and button tables with bIsEnable, szText, dwCD and dwCostMoney. OnPlayerClickReviveButton types 1 here, 3 travel point, 5 leave instance. Reset 300, 253 and 15. Gestures require collection 587 then 85 and scripted buff 30000 (EmotionAct.dwEmotionActTID and qwStartTimeMS). Finger guess uses collection 1454, prompt 656 tag finger_guess, EmotionChooseResponse values 30 paper, 31 scissors, 32 rock. The result is a 378 line on channel 69, which the client lists as a system line (derived from finger_guess and chat_setting). The original also showed a win, loss or draw hint and counted achievement 1375, neither is built.

The 467 registry in Game.Windows accepts only registered script/function pairs. ModifyQuest, OnHomeOperationGuide, OnHomeOpenCraftFrame and OnHomeOpenHotkeyFrame are accepted without changing state. AcceptGuideQuest requires 4875 and exactly the two successors 4876 and 4877. Eligibility is checked separately. See [housing](Housing.md) and [dungeon entry](Finder.md).
