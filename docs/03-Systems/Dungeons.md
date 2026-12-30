---
id: SYS-DUNGEONS
type: system
implementation: partial
reviewed_at: 2026-12-30
source_digest: 892cae756a45f41c394bbb35a5b0c5c70b74b8e9eb3854cc78bfa5c24ada1267
review_interval_days: 30
sources: [server/Instances.cs, server/Dungeons.cs, server/Game.Dungeons.cs, server/Game.Scenes.cs, server/Story.cs, server/Content.Scenes.cs, server/Progress.cs, server/Game.Progress.cs, server/Ground.Heights.cs, server/Content.Packs.cs, server/Content.Routes.cs, server/Content.Chests.cs]
tests: [D01, D02, D04, D12, D13, D62, D65]
---
# Dungeons

C4 uses Place.Copy and Scene to isolate parties. Persist the return location so logout, restart or disconnect cannot trap players. Default empty lifetime 10 minutes, membership grace 60 seconds, cap 200. Of 31 dungeons, 22 have entrances. Use !dungeon N D for 1007, 1008, 1013, 1014, 1016, 1017, 1026, 1029 and 1064. An administrator can go straight from one dungeon into another. Packs are absent in 1013–1017 except 1015, 1064, 1033, 1040, 1050 and 1056. In 1009, 1021 and 1057, where the client keeps its ground to itself, three enemies stand at the beginning of each patrol. Check ground near inferred spawns. Companions remain open. Loot resets are independent of copy resets. Reward chests are described in [Loot](Loot.md).

## Ways and enemies

The client holds neither the arrival nor the places of ordinary enemies. RouteContent infers them from the waypoint net (slopes up to 0.8 count as walkable), the patrols in path_infos and the bosses. One starts beyond the farthest patrol before the first boss, otherwise up to 80 meters from it, and without a usable net close to it as before. Groups stand every 17 meters or more along the way. Those on a patrol always stand, `dungeons.groups` chooses how many in total for each 100 meters. Portals stay in every dungeon, because a connected net does not prove an open way. They open five meters beside the place of the defeated boss. After a defeat or on reentry one arrives at the start, later next to the last of the bosses defeated without a gap.

The export checks every start, portal landing and group against the exact heights of the map and places what cannot be reached from the boss anew. This moved whole legs of 1012 and 1047 and single groups elsewhere, and filled legs of 1022, 1041 and 1042 that were empty. The place of the second boss (11455) of 1040 has no floor in the height data, so that leg has no groups. Raids 1009, 1021, 1050, 1056 and 1057 have no height data. Kinds of enemies belong to a dungeon by their title or number, and to a stop by a title that names its boss or area. Enemies that quests want on another map are left out. The book names 11454 in 1040, a common enemy, and the export takes 11455 with the right name.

Yemo City (1028) has hand-set data in Routes. The way leads from the entrance area to Wu Yeyu. Her portal leads in front of the palace, where cutscene cg_d55_03 shows the player, because no way on foot connects both halves. From Mengdu (5665) one walks to the last three. Ordinary enemies are 5712 to 5717, then 5718 to 5720. The neighbouring numbers used before were pirates and terracotta warriors of other places.

The minimap needs the picture of the right half in property 227. Areas knows both halves of 1028, and those of 1002 and 2525. In 1009 and 1033 such pictures lie above each other, there the first one stays.

A game master who remembers where a portal stood or led puts it there with `!portal` or a button (`OwnPortals`, `data/portals.json`). That also works where one walks to the next boss here.

The two portals out, at the start and next to the last bosses, appear when every boss of the difficulty is defeated. In 1028 the regular encounters end with Yi Siwen, Mona and Yi Jiatuo. Once a secret encounter has appeared, exits that are not open yet wait for its defeat. Exits that are open stay open. Before that !leave, the third death button and the travel points of the map lead out.

## Names of the difficulties

The numbers say nothing by themselves: 7 is extreme (豪侠) in a small dungeon and the form for practice (体验) in a raid, which the western version called easy. `dungeon_process.szDifficultyText` has the names, they are exported as `Mode.Name` and shown by `!dungeon` and the window of the game master. Until export 95 the practice of the raids was called extreme there.

The book of bosses leaves out the extreme form of the raids 1007, 1016, 1017, 1029 (5), 1033, 1034, 1048, 1050, 1056, 1057 (6) and of 1047 and 1064 (7), although other tables name it. Where the list of the dungeons has it open, it is played with the bosses and fights of the closest form (`Mode.Like`). Its strength is guessed if `lv_templates` has none: 10 levels above hard in a raid, 25 in a small dungeon.

## Equipment that counts

Each difficulty is made for a level of equipment (`Dungeons.GearFor`, the highest of its bosses in `lv_templates`). In story equipment counts only up to that level. A recording shows it, 1660 health for a character of level 14 whose own equipment gives more, and the client has the property for it (1084). For the other difficulties the original rule is unknown. `dungeons.fitEquipment` in server.json or the switch in the window of the game master does the same there: then an old boss lasts as long as it did when it was new. Equipment below that level is not raised.

## Progress

The client has a window for it and the lines of every dungeon and difficulty (`pubquest_target`): one for each stop, in small dungeons one more for the ordinary enemies, in raids only the bosses. Numbers and weights are not in the client. Players reported about 18 percent for the last boss and that some of the ordinary enemies are enough.

- Each stop with bosses counts 18 percent, the ordinary enemies the rest (`progress.bossWeight`).
- 80 percent of the ordinary enemies of the copy are needed (`progress.enemyShare`). Quest enemies count too but are not needed. Without ordinary enemies, as in 1064 or with `dungeons.groups` 0, the bosses alone are 100 percent.
- At 100 percent the completion chest appears next to the last boss, or where the last ordinary enemy fell. It belongs to everybody who helped against at least one boss.
- If the bosses are done first, whoever leaves and enters again, or falls, begins at the start. The portals stay open.
- 100 percent must always be possible. If all bosses are defeated and no enemy has fallen for `progress.gatherMinutes` minutes (0 by default, then none come: the original had nothing like it), up to four of the missing ones come to the place of the last boss, again and again until it is done. Never more are asked for than still live, once that shortage has lasted for half a second, because enemies that fall together are counted one after the other.
- On difficulties with a secret encounter the clock starts with the first fight: 30 minutes, 45 in 1001 and 1011 (`progress.secretMinutes`). Only 100 percent in time brings it, the completion chest can still be reached later.

Weights, share and the exact moment are estimates in loot.json. All of it is self-test only, see D13.

## Cutscenes and map changes

Game.Scenes plays the four cutscenes of Yemo City once per copy: 01 near Wu Yeyu, 02 after her defeat, 03 for each player in front of the palace, 04 after the palace trio. A defeat starts a three-second delay. Chests and the first passage wait for the viewer to finish, skip or time out. The timeout is the scene length plus five seconds. No enemy notices a player during one. Afterwards and on every entry the zones follow: banners `bai` until 02 and `hei` after it, the dragon `binglong` and `texiao` until 04 and `binglong01` after it. The moments and the meaning of the zones are inferred from actors and places. The floor `diban`, hidden in 02, is always restored, since portal and chest stand there. The [Yemo guide](https://gjol.17173.com/content/08042018/080808318.shtml?_platform=PC) places transformed Wu Yeyu (5666) later in the palace. She appears after 04 when the progress reached 100 percent in time and no viewer is still watching. Ten maps have a book encounter without coordinates. The server stages it in the final arena on eligible modes. Positions and automatic activation are inferred. [Players reported time limits](https://www.reddit.com/r/SwordsOfLegends/comments/nktoee), a guide of 2018 names 30 and 45 minutes. Yi Langxiangsi and the dead of the royal house (5761, 5812 to 5814) only appear when the last fight is over. Transformation mechanics remain open.

Since export 90, 62 scenes of 23 dungeons play, listed in `Game.Scenes`. Three moments exist: near a boss before the fight, after its defeat, and when the secret enemy appears. Nine scenes introduce exactly the secret enemies of the boss book. The assignment follows actors, spoken lines and places and is inferred. Not used: 1047 scenes 2 and 3, whose enemies are not placed, a variant of the last scene of 1034, and scenes of maps that are no dungeon here.

## Instance lifecycle

The instance pool also serves housing planets. An existing solo instance can follow its owner into a party. With fullGroups enabled the minimum applies to a fresh direct entry. Finder matches and parties returning to their own started difficulty can enter below that minimum. Check the maximum separately. A stop with a hidden last boss counts as cleared when that one has fallen, see [Bosses](Bosses.md). Reset and difficulty changes require an empty instance and, for parties, the leader. A reset closes the copy. A subsequent entry creates a new one.

[Client checks](../CLIENT-TESTS.md) · [Protocol index](../PROTOCOL.md)
