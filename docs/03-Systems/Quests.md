---
id: SYS-QUESTS
type: system
implementation: partial
reviewed_at: 2027-01-02
source_digest: e3ffccad8e9716332a12134388907dd68822ab65dd61f3d4a92cb68a6eb81374
review_interval_days: 30
sources: [server/Content.cs, server/OnlineTime.cs, server/Quests.cs, server/Quests.Doubles.cs, server/Quests.Things.cs, server/SelfTest.Props.cs, server/Crowd.cs, server/Quests.Talks.cs, server/Game.Quests.cs, server/Game.Mausoleum.cs, server/Content.Scenes.cs, server/Story.cs, server/Game.Story.cs, server/Levels.cs, server/Travel.cs, server/SelfTest.Quests.cs, server/Biographies.cs, server/Game.Biographies.cs, server/Content.Biographies.cs, server/SelfTest.Biographies.cs, server/SelfTest.Stories.cs, server/SelfTest.Walker.cs, server/SelfTest.MainStory.cs, server/SelfTest.Spots.cs, server/Content.Friendship.cs, server/Friendship.cs, server/Game.Friendship.cs, server/SelfTest.Friendship.cs, server/Items.cs, server/Chapters.cs, server/Game.Chapters.cs, server/Game.Signs.cs, server/Secluded.cs, server/Game.Secluded.cs]
tests: [W01, W02, W10, W11, W12, W13, W14, W16, W17, W18, W19, W20, W21, W22, W52, W53, W64]
---
# Quests

See [quest inventory](../QUESTS.md). A1 approximates missing scripts by reaching or speaking to traced targets. A2 starts eligible chains at the submitter or automatically, omits unsupported objectives and keeps recognizable combat-only work out. A3 prefers cutscene actors, dialogue, camera, area then guesses. Whoever is placed by an area stands on the spot of the waypoint net nearest to its middle, because the middle itself can lie inside a building or a rock. Missing predecessors are replaced by earlier links. Quest amounts and many region radii are approximations. Signs above givers, takers and goals come from `Quests.SignOf`. NPC 8465 on map 5 receives sign 3. Its sign was missing in one client test and appeared when the owner retested, see [QST-002](../05-Development/Tasks/QST-002.md). Quests the developers had put aside are left out.

Internal level 37 displays as 1. Experience approximates three same-level quests or 25 kills per level. Test class 6/7/9 starts on 3006 with 4331/4298/6548 and class 8 fallback on map 5. Confirmed examples include dialogue 921, object 1137, location 1120, monster 1117, custom 3583 and 2573, rewards 3588 and chain 2932–2936 into 2955.

On map 5 the scene zones `huangling` and `gear_260` (the mausoleum) occupy the place of the sword terrace. The cutscene script of the client switches between the two. The server hides the mausoleum on entry. While one of the quests 2941 to 2944, 2946 to 2948 or 2952 to 2955 is active it shows the mausoleum, hides the terrace and sets the player down at the door. This begins within 15 m of the door or of a figure of the hall. The seven enemies are sent only during the vision, and outside of it they neither notice a player nor can be hit. The phantom 5637 of 2944 is one of them (`Goal.Hunt`). The client calls its goal a scripted one, but has it as an elite of a hostile faction and without any words, so it is defeated here. That is our reading. A fall leads back to the door and leaves the terrace visible as well.

The hall goes on behind the last enemy 5633: north, then east, under a roof until 80 m before the swords of 2952 to 2954 at (45573, -45186). The height map has a floor all the way (`Game.Hall`). About 25 m of it, around (31000, -54500), lie in filled space 26 m high whose purpose is unknown, perhaps the gate the hint of 2946 names. Whether the client lets one through has not been seen. Behind the roof the terrace is shown again, because the platform of the swords may be one of the hidden parts. The vision ends there after 2955. NPC 5615 of 2956 stands 770 m lower, so the server takes the player down once the scene after 2955 is over. That a script did so in the original is our conclusion. Places of the enemies and of the phantom in this hall are set by hand from the height map (source `hand` in the export), since export 135 along the dry corridor from the door to 5652. The places to reach in 2946 and 2947 are those of their enemies, because the texts say to go on. Beside the corridor are ponds. The height map has a floor at their surface too, told apart only by its mask: bit 1 is ground, bit 2 without it is filled space such as water, but also the inside of houses on map 3. The server does not use the mask yet, so ways of enemies can lead over water. It is assumed that zones are visible by default and that collision follows visibility. The lighting of the hall is not switched.

Only the 16 nearest NPCs show their sign, and the server exchanges them while the player walks. The client has room for 36 at once and would leave out some close by on the busiest map, see [QST-002](../05-Development/Tasks/QST-002.md).

## Quest offers on the map

The [map reply](../04-Protocol/Quests.md) lists quests the character can accept from a giver on the requested map. Each point uses that NPC's coordinates and the submap at that position. The limit of 16 nearby signs applies only above characters in the world.

On map 5, quest 2932 starts at NPC 5595. After handing in 2933, NPC 5597 offers 2934. Accepting it removes its offer while the quest is still active. The connection test compares automatic updates and fresh requests. The two map views and their filters still need a client comparison in [W02](../CLIENT-TESTS.md).

## Opponents for one step

Some quests end in a fight with somebody who otherwise stands there in peace: the masters of the classes on Cloudrise test their pupils, a friend has gone mad. The script of the quest called an opponent for it. An enemy with the name of a peaceful person on the same map, whom exactly one goal of one quest names alone, is such an opponent (`Quests.Npc.Rival`, 22 of them, custom rule). `Game.Rivals` lets him come at the place of the goal when somebody with that step is on the map, and he leaves when nobody needs him any more. Everybody on the map can see him and help. He does not attack first.

## Places without a road

The maps of games (`Travel.IsPlayground`, the snowball fight 2018 and the fight of the ducks 2547) count as such places although the table has travel points for them. 37 maps with quests have no travel point and are no dungeon with an entrance: visions, memories, hidden caves, the first map and the training platform (`Secluded`). On the original server the script of the quest set the player down there, many descriptions say so ("touch the core to enter the vision"). Here the server asks with the client's own window, message 656 with the tag `scene`: "Enter ...?" (custom rule for when it asks, the window is the original one).

- It asks when the next step of a quest is on such a map, when the one who gives the following quest stands there, and from there when nothing is left to do or the quest goes on elsewhere. After a login it asks once for the quests that are open.
- One arrives in front of the person or thing that is meant, 9 m or more from enemies, or right at the place that has to be reached.
- Talking again to whoever sent the player there asks again. So does `!story`, for one place after the other, at last also for places where quests begin that nothing leads to. `!leave` leads back to where the player was before, without that to the travel point closest to the next step. Whoever falls there gets up where he arrived.

A simulated Bard went through the whole story over the network on 2026-12-29 with nothing but these ways, the travel points and the entrances of the three dungeons one can enter alone, a Berserker as well: 2841 and 2819 quests, level 1 to 73, the window asked 118 times and nothing got stuck. What stays closed to a single player are 18 quests that lead into dungeons for five or ten, with about 100 behind them.

Steps of the running biography are the exception: there the server takes the player along without asking, and the way back is the same.

`!quest ID` lets administrators begin anywhere.

## Places of goals

A goal without coordinates or NPC takes the first of these that is known and can be reached on foot from the NPC of the quest: a person named in the name of the region, the stage of the cutscene of the quest (unless a named part of the map is more than 200 m away from it), the named part of the map, the taker or giver on that map, a part of the map named in the hint, then the nearest predecessor. Measured on goals with a known place, a named person is about 10 m off, a part of the map about 50 m. Objects and enemies follow the stage of the cutscene only if the quest leads to no place. NPCs of talks in the middle of a quest have the source `dialog`. The start chain on map 5 up to 2937 is unchanged.

A giver without a known place is left out if a quest comes before: the quest then begins by itself. A taker without a known place is left out if there is something to do: the quest then ends by itself. This adds 114 quests, 64 of the main story. Whoever is already past such a quest has it done without a reward (`Quests.State.CatchUp`).

## The same person under several numbers

The client gives a person a number of its own in almost every chapter, and the cutscenes put them on nearly the same spot. All of them used to stand there at once: in Cloudrise 25 people within six meters, Lilane twice and Kunwuzi in the hall as well as on the way to the homes. Since 2026-12-30 a player sees each person once (`Quests.Doubles.cs`). Same name on the same map means the same person.

- Usually the number with the most quests stands there. One outside of a crowd is preferred, unless it has less than a fifth of the quests.
- Another number takes its place while a quest needs it: first to hand in, then to go on, then to accept. Farther apart than 50 m both can be there. The last one needed stays until another is needed or the map is entered again.
- Merchants, trainers, respawn points and those of the homes always stand there.
- No quest loses its giver. The self-test asks for every number alone, and the 94 biographies wait for each person to appear over the connection.

Different people a cutscene puts closer than 1.5 m step a few meters aside, the one with the most quests keeps the spot (`Crowd.Spread`). Places from the guide of the client and places set by hand never move. Things keep their own numbers side by side. The self-test fails if more than nine figures stand within 4 m or two within 1 m of each other on any map. That the original showed each number only in its chapter is likely but not proven: a search of public guides on 2026-12-30 found nothing about it or about places inside of Cloudrise. The order and the distances are our own.

## Things for one step

Chests, footprints, bodies on the ground and the like that exist only as the target of a quest appear for a player once a running quest asks for them, and vanish when they were used, the quest is given up or handed in. On the first map these are seven. Others see them by their own quests. Always there are those who also give or take quests or talk, those that lead to another place, merchants, and those who speak in an acted talk, because such a talk can come after the step. In a dungeon a thing that waits for a boss still does.

Which things these are comes from the quests. When they come and go is our own reading, the scripts of the original server are lost. The client looks at the running quests when somebody appears, so a thing that comes late should shine like any other. Opponents of the open world are shared by all players and stay visible.

## Cutscenes of the story

The client table `cutscene_replay` names the quests of each story scene. 146 of its scenes are in this client and have a quest, 135 of them a loaded one. The place comes from the scene file for 113. Encrypted files are left alone, their scenes play without a known place. `Story.Due` decides the moment, which is our own rule: near the stage once everything else in the quest is done, on arriving if the quest leads there, at the latest on submission. Each plays once per character, saved in `character_cutscenes`. 2956 leads on to map 1 and 943 to map 14 after their scene. Whoever leaves during such a scene, or handed the quest in before export 90, gets it again on that map until a later quest is done. 791 begins with the flight to its landing place. Parts of the map that a scene switches are the business of the client. On map 5 the server restores its own state afterwards.

Open: about 20 scenes that are missing in this client, and the exact moments.

## Chapters

The window with the storyline (`addons/QuestChapter`) has the chapters of the story for each class, from the client table `quest_chapter`. The client works out the progress by itself, but it shows nothing before it knows which rewards were taken. A chapter can have one reward for its quests and one for everything it asks for: level, quests, biographies. The server checks the same conditions (`Chapters`). What asks for reputation, an achievement or one of the two camps stays closed, because the server does not check these for chapters. Reputation as a reward is left out.

## The main story from end to end

The self-test group hauptgeschichte plays all main quests with each of the ten classes over the connection, in the order they open (`SelfTest.MainStory.cs`). It uses only the ways a player has: travel points, guides, dungeons with an entrance, and wherever the server brings somebody. A fault is noted, the step is taken by force and the story goes on, so one run finds all. `KnownStoryFaults` lists them with their classes. A new one fails the test, and so does a line that is no longer true. On 2026-12-31 it found 41, and 37 of them were repaired on the same day. What is left are 4 scenes that never play, because the client files them under another map than the one where their quest ends (1845, 2643, 4325 twice).

The test prints where the story goes on another map after a quest was handed in and the player travels alone. Whether the original brought the player there is not known for most.

The test starts at the highest level, puts the player next to each goal and ends the fights itself. Dungeons are entered by command. It does not know whether all acted talks come, the levels on the way or what the client shows. See [QST-004](../05-Development/Tasks/QST-004.md).

### Acted talks

The client table `quest_dialog` has short talks that play without a window, 2026 in all: 782 after accepting, 786 after the last goal and 458 after handing in. The export has 1544 of them for the loaded quests (`Quest.Acts`), except texts with a line the client cannot read. `Quests.Talks.cs` sends them with [message 643](../04-Protocol/Quests.md). On 2026-12-31 the owner saw both lines of side quest 3605 right above the skill bar and in the chat.

The client starts each text at once, so two would run into each other. Each player therefore has a queue: a text begins with the next look around, once the one before and any scene are over. Its length is the sum of its times and waits, plus half a second. A voice that lasts longer than its line is not counted. Whoever leaves the map misses what waited there. A quest without a goal plays its first two texts one after the other.

About 540 lines belong to a figure the client looks up by its nickname (property 3). Which figure had which one is lost, so it is the one with the name the line gives on the map of the quest: giver or taker first, then the nearest. That fits 450 lines. 69 name somebody who is not there and 24 give no name, the client leaves those out and waits as long. A figure gets its nickname when the player sees it, for a running quest or else the next one not done. 98 figures need several, so one that needs another now leaves and comes again with it right before the talk.

The queue, the choice of the figure and the order with scenes are our own choice. The self-test covers all of it for a few quests, figures that speak have not been seen in the client.

### Places without a travel point

Twelve maps of the main story have no travel point: 1, 5, 20, 24, 1019, 1020, 1023, 1030, 1031, 2001, 2535 and 2550 beside the dungeons, map 5 being the first map of the older classes. The way there is the one for all quests (`Secluded`, described above): the server asks with the client's own window as soon as the next step is there, and after the last one whether to go back. Main built a second way for the main story on 2026-12-31 (`Game.StoryWays.cs`). It is left out here so that there is only one, but what it knew about the way back is in.

`!story` asks again after leaving. If quests wait in several such places, type it again for the next one.

Evidence: the texts of the quests on 1019, 1030 and 1031 say that whoever leaves can touch the core of fire, metal or water on map 17 again. Those are the things 4262, 4274 and 4280, which quests 496, 464 and 470 touch right before. For 2001 they name meditation at the stone of the swordsmen (4705 on 3002) and playing for the master of class 3 (3343 on 3003). A click on them asks as well while a quest waits there (`Story.Gates`). That the server takes the player to the other maps, when it does so, the place of arrival next to the goal, the hint and the command are our own choice.

Class 8 has no first map of its own in this client. The export lets it take part in everything the first six classes can do, since export 130 also in their cutscenes. With the scene after quest 2956 comes the journey to map 1.

Quests the export takes out because a place is unknown used to cut the chain behind them. 27 quests, 12 of them of the main story, were therefore offered without what comes before them. They follow on the last one that is left now, and 16 of them begin on their own again, as the client says.

## Biographies

Side stories apart from the main story, started in their own window (Ctrl+L, tab for biographies). The button there hands out the first quest. Only one runs at a time, starting another gives up the first. Each can be repeated, the reward comes only the first time. The client table `biography` has 121, of which 94 are released and have at least one quest here, 822 of their 902 quests. Quests that are missing here count as done with the one in front of them. The unreleased ones (version from 3000) are not offered, their quests stay ordinary ones.

Conditions checked: level, class, quests and earlier biographies, and since 2026-12-31 (`Biographies.Allows`):

- [Reputation](Reputation.md), only with factions that bosses of dungeons give again and again (`Reputations.CanEarn`). Factions 30, 47 and 49 are paid once by chapters and biographies, so asking for them could lock a biography for good. They stay waived.
- [Collections](Collections.md#which-ones-biographies-ask-for), all it names.
- [Achievements](Windows.md#achievements-for-biographies), only one the character can earn on this server. Twelve biographies name one.
- [Friendship with the masters](#friendship-with-the-masters), biography 103.
- The own conditions, whose text the client has but no rule: 15 hours online after quest 138 for biography 35, 2 hours after biography 44 for biography 45, and a visit to the map 渭川塬 (16) for biography 49. The server notes the counter value at that step (`character_biography_marks`, database step 26). For a step taken before, the wait begins when the server first sees it, an earlier visit of the map is not known. Which map the text means is inferred from its name.

| Biography | Achievement | Here |
| --- | --- | --- |
| 47 | 902, all goals of the dungeon on map 1001, difficulty 2 (level 73, five players) | checked |
| 53 | 58, all 19 named areas of map 3 | checked |
| 77 | 352, 15 bounties for one player or a group | checked |
| 85 | 871, the boss of the raid on map 1026, difficulty 1 (ten players) | checked |
| 92 | 108, all 13 named areas of map 2526 | checked |
| 25, 34 | 250, first visit of 长安城 | checked since export 144 |
| 58 | 251, first visit of 江都城 | checked since export 144 |
| 59 | 136, all 19 named areas of map 4 | checked since export 144 |
| 62 | 27, four star arrays | waived: a script of the original server |
| 78 | 827, eating charcoal | waived: a script of the original server |
| 82 | 41633, reading a book of the collections (320) | waived: collections do not count for achievements yet |

Class 10 is in no achievement's list of classes in the client table, so 53, 58, 59, 77 and 85 are waived for it. The [client's window](Windows.md#achievements-for-biographies) still shows a waived condition as missing, while the server lets the biography start. That has not been seen.

A biography that runs or was played to the end stays open. One of the day needs neither reputation, friendship, collections nor achievements, because the client's script (`modules/biography`, `GetBiographyLimit`) leaves them out then. The own conditions still count. A condition on a quest that is missing here stays waived. Rewards are experience, money and up to four bound items. Reputation comes with them. Self-test only, W21 is open.

Online time is kept as milliseconds per character, apart from the quests (`OnlineTime`, database step 23), from first world entry through map loads until logout or disconnection. It is saved on logout and on position-driven checkpoints roughly 30 seconds apart. A crash can lose time since the last checkpoint, and a client that sends no positions can leave a longer gap. The client data asks for the time after a step: biography 35 for 15 hours after main quest 138 (水牢剑影), biography 45 for 2 hours after biography 44. Play from before this counter cannot be recovered. A [player guide](https://gameskeys.net/game-basics-level-1-37-guide-swords-of-legends-online/) and a [second guide](https://massivelyop.com/2021/07/10/four-winds-massivelyops-guide-to-getting-started-in-swords-of-legends-online/) mention biographies without explaining their time conditions. W18 is open.

What was done before there were biographies counts in the first run, and a quest that was active stays active. If everything was done already, starting it brings the end and the reward at once.

Three of the day (以文入道): the client's script for the window names 16 groups of two or three biographies. One group is up each day, playing one of it to the end pays 9800 experience and 15 of item 1_12022, as the guide of the client says, once a day and three times a week from Thursday 6:00. Such a biography needs only level and class. The original gave the task through an NPC in Jiangdu, whose data is not in the client, here it is there by itself.

Thirteen maps of biographies have no travel point (memories, visions). The server takes the player there when the next step is there, once for each quest. `!biography` leads back after leaving.

The client only names the biography of a scene. 45 scenes were given to quests by place and order, a few carry the number of the quest in their name. They play again in a new run.

The self-test group geschichten plays each of the 94 with one class that may play it, over the connection: every talk has to open with the right quest, every thing and place has to count, every enemy has to be there, strike back and count, and all 45 scenes have to be sent. It found that a step for one class only opened the end of a story at its beginning, and that quest 2992 wanted the secret enemy of dungeon 1028, which only comes at the higher difficulties. At the others it now stands at the place of the quest for whoever has it (`BringWanted`). The test puts the player next to each goal and ends the fights itself, so ways, looks and difficulty stay with the client check.

The scripts of the original server are not in the client. 108 of the goals had one. Here such a step is done by talking to its person or reaching its place, which replaces whatever happened there. 184 offers and 43 endings have no text in the client, their window opens without one.

The client ranks enemies as ordinary, elite and boss. Of the 121 enemies of biographies 6 are bosses and 29 elites. Outside of dungeons they have more health, see [Enemies](Enemies.md).

Estimates: finished quests stay done when a first run is given up, a repeated run starts over. The order of the groups of the day and whether their reward was meant for each one. The quests of the scenes.

Public sources, read 2026-12-29: [official guide](https://gjol.wangyuan.com/2022/12/14/019202.shtml) (what unlocks one, Ctrl+L, the button accepts the first quest), [player wiki](https://wiki.biligame.com/gjqtwiki/列传) (one at a time, reward once, three of the day, three a week), [Steam discussion](https://steamcommunity.com/app/1418100/discussions/0/5197701062324764889/) (requirements in the hint of a locked one). None says what happens to progress on giving up.

## Friendship with the masters

[Gamepur's Destiny guide](https://www.gamepur.com/guides/how-to-raise-affection-with-npcs-in-swords-of-legends-online) describes meeting story characters through quests, giving presents in the Book of Aeons and unlocking pictures and interactions. The [Steam news archive](https://steamcommunity.com/app/1418100/announcements/) did not establish exact rates. The installed Favorite scripts open the gift picker at level 3 and start with three gifts left. The book works remotely. No visit to the NPC is required.

Export 132 reads ten masters from npcfav_templ, ten level costs from npcfav_lv, 318 positive Effect_fav_value items and npclvup_reward. The character's completed quests and biographies supply 254 and 54 of 706 favor_reward rows respectively. Matching the source by exact title is inferred. For 45 rows several IDs share the name and any one counts once. Old completions count, replays give no extra points. Other sources including achievements and collections are not counted. Master 10 is hidden by the client's IsCommonLocale branch in some locales and has only 13 matched points here. Check visibility and whether each class can reach 115 points with the others.

Estimates include enabling the book on arrival, carrying excess points to the next level, stopping gifts at ten, doubling preferred gifts and counting one unit per selected stack up to three per master per day from 06:00. The bag saves points from gifts, day, count, last reward level and selected picture with the items. Level rewards are taken in order, bound items go straight to the bag instead of mail. The client handles its own pictures and dialogue. Invitations and voting are outside this task.

Only biography 103 of the released set asks for friendship (master 5 level 3 and master 3 level 2). The raw table also names 106, 110 and 119. `Friendship.Meets` checks it before the biography opens. [W19](../CLIENT-TESTS.md) is open. See [messages](../04-Protocol/Quests.md#book-of-aeons).

## Daily and weekly activities

The window for practice (问道修行) lists activities with a reset. Those the server has something for begin on their own with the level, and their reward is taken from the window. They only show there: the client leaves quests with `Repeat` 2 out of its list of quests and out of the lines beside the map. That the original marked these so is an estimate: the rows of the client only hold names, goals and conversations.

| Activity | Reset at 6:00 | What to do |
|---|---|---|
| 秘境讨伐 | daily | Bring the dungeon of the day to 100 percent |
| 血露薇悬赏 | Thursday and Sunday | Defeat the three bounty bosses named |
| 血露薇悬赏·周常 | Sunday | Defeat one bounty boss for a raid |
| 青灯渡魂 | Thursday and Sunday | Lead three [spirits](Spirits.md) away |
| 以文入道 | Thursday | Play a biography to its end |
| 妖魔试炼 | Sunday | Defeat a world boss, without a quest |

Levels, resets and rewards come from the client's table `daily_practice`, goals of the bounties from `quest_target`. From level 74 of the client's count on (38 on the display) each has its usual form, below that one for the journey (历程), except the raid bounty. The reward comes once per reset. One that was forgotten is paid with the next reset. Two 秘文残片·动态 are left out, they have no use here.

The quest texts name the dungeons: 天荒魔渚 and 鼎湖 for grown characters, 乌诏夜摩城, 梦魇慈恩寺 and 清凉道 on the journey. The first two need the highest level, so until then one of five other small ones comes up. Which one is up depends on day and level, so that a group gets the same.

步云任侠 counts three different [Heroic Events](Heroic-Events.md) in a day. The client names no reward for it, 6 gold and 30 步云令 are an estimate.

Estimates: the order of dungeons and bounties, one biography and three spirits as the number needed, that any difficulty and any biography counts, that the whole sum of the text is paid at the end (part of it came from events within the dungeon), paying forgotten rewards. The client resets world bosses twice a week, here they pay once.

The window is empty until the server fills it. The client asks for the list only after `UpdateActivityDate` has told it of a new day, so the server sends it on arrival, with a new level, after a defeated world boss and at six in the morning.

The button of the dungeon of the day opens the [search for one of several dungeons](Finder.md#one-of-several-dungeons). The dungeon counts however one gets there.

Left out: arenas, battlefields, small games, seasonal events and bounties on map 33, which has no travel point. The window shows them all the same, with the text of the quest they had. For ten of them the server sends that text and nothing else (`Activities.OnlyDescribed`), no quest is accepted and no reward is promised.

Public sources, read 2026-12-30: [player wiki on 秘境讨伐](https://wiki.biligame.com/gjqtwiki/秘境讨伐) (daily, one random small dungeon to 100 percent, new at 6:00), [on 问道修行](https://wiki.biligame.com/gjqtwiki/问道修行) (general). Nothing was found on the weekly ones.

[Client checks](../CLIENT-TESTS.md) · [Wire reference](../04-Protocol/Quests.md)
