---
id: SYS-HEROIC-EVENTS
type: system
implementation: partial
reviewed_at: 2027-01-01
source_digest: 0000000000000000000000000000000000000000000000000000000000000000
review_interval_days: 30
sources: [server/HeroicEvents.cs, server/Game.Events.cs, server/Fight.Events.cs, server/Content.Events.cs]
tests: [T14]
---
# Heroic Events

Public events of the open world, 侠义事件 or 步云任侠 in the client (`modules/areaquest`), "Heroic Event" in the English one. Whoever comes to the place takes part without asking, everything counts for all who are there, and everybody who did something gets the reward. Built for [EXP-004](../05-Development/Tasks/EXP-004.md), tested by the self-test only.

## What is known

| From | What it says |
|---|---|
| Table `areaquest` | Number, name, text, map and the quests needed before. No goals, places, times or rewards |
| Scripts `modules/areaquest`, `AQTrace`, `AreaQuestTip`, `MapSceneAreaQuest` | The [messages](../04-Protocol/Quests.md#heroic-events), four kinds of play with an icon each, a list beside the map, a mark with a countdown, "？？？？" for those never done, and the locked ones |
| Table `new_npcs` | Enemies and things made for the events, recognized by their names |
| The seven quests of the daily activity 步云任侠 | Lead to maps 6, 13, 15, 19, 32, 2521 and 2526 |
| [Notes of 2021-07-08](https://steamstore-a.akamaihd.net/news/externalpost/steam_community_announcements/4032392655115312899) | Events of map 2526 open after its main quests and give half as much experience again |
| Notes of 2.1.2, [June 2022](https://steamstore-a.akamaihd.net/news/externalpost/steam_community_announcements/4474904295751628071) | Two more on map 32, on three days a week |
| [Player glossary](https://casualsolo.blogspot.com/2021/07/characters-and-places-in-swords-of.html) | "Daily event quests you can complete for rewards" |

So they were part of 2.1. No source names amounts, chances, times or how many were open.

## How it works here

- 58 events on six maps: 25 on map 6, 8 on 13, 3 on 15, 7 on 19, 8 on 2521, 7 on 2526. 8 on map 2521 need no quest, the others the one the client names.
- Three are open at a time on a map with players. Each lasts 15 minutes. A minute after one has ended another one opens, not next to an open one and not the same again. One that somebody there can take part in comes first.
- The enemies or things appear with the first player in the circle of 25 m, eight at most at a time, and new ones follow until the number is reached.
- Who stands in the circle takes part. Following an enemy up to 10 m out of it is allowed. Members of the group count as in any fight if they stand in the circle as well.
- Leaving, another map, falling or a lost connection end taking part. What somebody did before still counts, and the reward waits ten minutes for the next step in the world. After that, or after a restart of the server, it is lost.
- Somebody who joins later sees how far it is. During a cutscene nothing is told, it follows afterwards.
- For each further player in the circle the enemies get half of their health more. The share they have lost stays lost.
- Things are gathered in 2.5 seconds from 3.5 m away. Two at the same thing: the first one counts.
- What those outside, too weak or without the quest defeat counts for nobody, and another enemy comes.
- At the end, done or not, all figures leave.
- Reward once per event and day until six in the morning: experience of half a quest of its level, 1.2 to 1.5 gold by its level, 5 Cloudrise Tokens, 10 for the strong ones. Whoever had it may still help. The enemies also leave what ordinary ones do.
- Three different ones in a day complete the [activity](Quests.md#daily-and-weekly-activities) 步云任侠.
- More than ten levels below an event the client does not hear of it.
- `!event` lists them, opens one and leads there, or ends those of a map. All numbers above are under `events` in `data/server.json`, `enabled` false switches it off.

## Estimates

Which figures belong to an event and how many, every place and the size of the circle, levels taken from the enemies of the map, times, health, all rewards and the day as the limit, three for the activity and its reward (6 gold and 30 tokens). The name of an area in the text decides the place if there is one. In event 250 a visible egg stands for the original one, which has no model.

Map 13 has no floor the server can read, because the file with its position is protected in the installed client and left alone. Its events stand on three flat places between enemies the client puts there, and only one of each place is open at a time.

## Missing

- All 20 and more events of map 32, among them the two of 2.1.2. Its floor cannot be read either, and every known place lies in its camp.
- Events that lead somebody, protect something, use a machine or follow a course, and those whose things have no model: 106, 113 to 127, 199, 200, 221, 222, 226, 239, 244, 252, 253, 256, 259, 269, 276, 342 to 344, 347, 349, 351 to 353, 355, 357, 359 to 362, 515, 518, 519, 525 and 528.
- 267, 268 and 363, which found no room, and 517 and 529, whose ruins on map 13 have no known place.
- Maps 23, 33 and 2554, which the daily activity does not use.
- Reputation and experience against players. Placeholder items show that both existed, neither the faction nor an amount is known.

[Client checks](../CLIENT-TESTS.md) · [Wire reference](../04-Protocol/Quests.md#heroic-events)
