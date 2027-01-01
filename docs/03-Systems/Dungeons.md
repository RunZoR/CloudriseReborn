---
id: SYS-DUNGEONS
type: system
implementation: partial
reviewed_at: 2027-01-01
source_digest: cebc8b6d320d291943ae9c2cd143a39e5538c070caf46a545b1aba397cd215f0
review_interval_days: 30
sources: [server/Instances.cs, server/Dungeons.cs, server/Game.Dungeons.cs, server/Game.Scenes.cs, server/Story.cs, server/Content.Scenes.cs, server/Progress.cs, server/Game.Progress.cs, server/Ground.Heights.cs, server/Content.Packs.cs, server/Content.Routes.cs, server/Content.Chests.cs]
tests: [D01, D02, D04, D12, D13, D62, D65, T54]
---
# Dungeons

C4 uses Place.Copy and Scene to isolate parties. Persist the return location so logout, restart or disconnect cannot trap players. Default empty lifetime 10 minutes, membership grace 60 seconds, cap 200. Of 31 dungeons, 30 have entrances. Use !dungeon 1064 D for the last one, see [Entrances](#entrances). An administrator can go straight from one dungeon into another. Packs are absent in 1013–1017 except 1015, 1064, 1033, 1040, 1050 and 1056. In 1009, 1021 and 1057, where the client keeps its ground to itself, three enemies stand at the beginning of each patrol. Check ground near inferred spawns. Figures who fight along are described in [Battle companions](Battle-Companions.md). Loot resets are independent of copy resets. Reward chests are described in [Loot](Loot.md).

## Entrances

The boss book gives the place of 22 entrances. Four raids are left out there. Each has two maps with a portal of its own, one for normal and hard, one for easy and extreme. The client holds these portals by name (new_npcs), without a place.

| Raid | Maps | Portals stand | Evidence |
|---|---|---|---|
| Horror of Huaixiu | 1008, 1007 | Huaixiu Village (2521) | Travel point 244 of the client carries the name of the raid. [A player's list of places](https://casualsolo.blogspot.com/2021/07/characters-and-places-in-swords-of.html) names the village. |
| Waves of Tempest | 1013, 1017 | Shanghuai Grassland (6), Barracks Ship Port | Travel point 226. [News of 2021-10-20](https://www.mmobomb.com/news/tomorrow-sword-of-legends-online-update-introduces-extreme-raids) names the portal at the port. |
| Ice World | 1014, 1016 | Baxian Plateau (2526) | Travel point 227, biography 98. [News of 2021-08-26](https://mmos.com/news/swords-of-legends-online-opens-new-ruins-of-nuowu-and-ice-world-raids-today) names the Rain Prayer Platform. |
| Ruins of Nuowu | 1026, 1029 | Zone in front of the raid (7) | The same news: a guide near the entrance of the Raging River Ruins (NPC 20413 on map 6) leads into a special zone with the portals. Quest 1458 gathers the raid at an NPC in that zone. |

Travel points of other dungeons stand 70 to 150 units in front of the portal and face it. The new ones were placed the same way, two side by side. All eight stand within 60 units of the ground in the height data. Estimates are the exact spot within a few meters, which of the two is on the left, the spot of the guide and that a click on it leads into the zone without a conversation. Nobody has confirmed that these entrances once asked for a finished quest.

**Open: Flight from the Heart Demon II (1064).** The Western [2.1.11 patch notes](https://store.steampowered.com/news/posts/?enddate=1661955362&feed=steam_community_announcements) list Part II separately on Normal and Hard for 5?10 players. Export 147 agrees (modes 2 and 3) and exposes both through the [finder](../04-Protocol/Finder.md) (search 256 and 258). The client names Dragonstar District (30) and portal template 16187. The export has no placement for it. Part I (1047) has its own placed portal (15006) on map 30. Quest 5667 describes going deeper after Part I.

The [Western announcement](https://steamcommunity.com/games/1418100/announcements/detail/3371528728082636841) and [Chinese launch coverage](https://gjol.17173.com/content/03262020/161453754.shtml?_platform=PC) place the crossover at Faith of Danschant in Dragonstar District. The latter predates the [December 2020 Chinese patch that split the dungeon in two](https://gjol.wangyuan.com/2020/12/23/017394.shtml). These sources leave the Western Part II portal, its interaction and any prerequisite unresolved. Was 16187 beside Part I on map 30, reached from inside Part I, or placed elsewhere? T06 needs evidence of the original interaction and the ordinary-account finder checks.

The 22 places of the boss book were compared on 2026-12-30 with the parent maps of the world map, the travel points, the height data and public sources. Nothing contradicts them. Where height data exists, every entrance stands within 50 units of the ground. A difference of zero can also mean that there is none nearby.

| Maps | Entrance on | Public source |
|---|---|---|
| 1028, 1002, 1001, 1003, 1010 | Heavenly Ridge (2), Chang'an (3), Weichuan Highlands (16), Jiangdu (4), Zhongnan Foothills (17) | [Player's list](https://casualsolo.blogspot.com/2021/07/characters-and-places-in-swords-of.html), zone only |
| 1011 | Shanghuai Grassland (6) | [News of 2021-08-26](https://mmos.com/news/swords-of-legends-online-opens-new-ruins-of-nuowu-and-ice-world-raids-today) |
| 1009, 1021 | Floral Palace (15) | [News of 2021-11-18](https://mmos.com/news/the-forbidden-court-update-officially-arrives-in-swords-of-legends-online), zone only |
| 2525 | Changhe Mountain (13) | [Article of 2022-02-16](https://worthplaying.com/article/2022/2/16/news/130724-swords-of-legends-online-the-firestone-legacy-expansion-introduce-new-dungeons-and-raid-screens-trailer): deep within the mountain. The text of map 99 also claims the entrance, the boss book and the world map say 13. |
| 1040, 1041 | Changfu Garden (19), Shanghuai Grassland (6) | [News of 2022-04-07](https://www.mmobomb.com/news/swords-of-legends-online-gets-two-challenging-dungeons-today): edge of the garden, Sand Island in the Southern Sea. That the island lies on map 6 comes from the client only. |
| 1033 | Taihua Mountain (25) | [News of 2022-04-22](https://mmos.com/news/swords-of-legends-online-opens-the-new-taihua-raid-and-kicks-off-battle-pass-season-7): at the edge of Qianlong Lake, after an intro quest from Lilane in Cloudrise |
| 1012, 1022, 1034, 1042, 1047, 1048, 1049, 1050, 1056, 1057 | 19, 99, 26, 13, 30 (the last six) | None found that names the entrance. Client data only. |

Since export 98 the entrances of 1009, 1033, 1034, 1049, 1050, 1056 and 1057 use the portal that carries their name instead of a generic one. Those of the Three-Legged Sea and the war domains are numbered gates 1, 3, 4 and 5. The client has two equal portals for 1009, why is open. The server asks for the level of the difficulty (54 to 109 inside the client). The intro quest of 1033 is not asked for, because its number and whether it was a condition are open.

## Ways and enemies

The client holds neither the arrival nor the places of ordinary enemies. RouteContent infers them from the waypoint net (slopes up to 0.8 count as walkable), the patrols in path_infos and the bosses. One starts beyond the farthest patrol before the first boss, otherwise up to 80 meters from it, and without a usable net close to it as before. Groups stand every 17 meters or more along the way. Those where a patrol begins are always there and walk its way (`Dungeon.Rounds`, `Fight.Patrols.cs`): points, waiting times and the kind of round are the client's, who walks it is ours, except for the spirits of water in 1001, whom the script of the way names. They may begin 10 m from a boss, other groups 18. `dungeons.groups` chooses how many there are in total for each 100 meters. Portals stay in every dungeon, because a connected net does not prove an open way. They open five meters beside the place of the defeated boss. After a defeat or on reentry one arrives at the start, later next to the last of the bosses defeated without a gap.

The export checks every start, portal landing and group against the exact heights of the map and places what cannot be reached from the boss anew. This moved whole legs of 1012 and 1047 and single groups elsewhere, and filled legs of 1022, 1041 and 1042 that were empty. The place of the second boss (11455) of 1040 has no floor in the height data, so that leg has no groups. Raids 1009, 1021, 1050, 1056 and 1057 have no height data. Kinds of enemies belong to a dungeon by their title or number, and to a stop by a title that names its boss or area. Enemies that quests want on another map are left out. The book names 11454 in 1040, a common enemy, and the export takes 11455 with the right name.

Yemo City (1028) has hand-set data in Routes. The way leads from the entrance area to Wu Yeyu. No way on foot connects both halves: after the cutscene of her escape everybody wakes up in front of the palace, where cutscene cg_d55_03 shows the player, and her chest stands there. Her portal leads to the same place. From Mengdu (5665) one walks to the last three. Ordinary enemies are 5712 to 5717, then 5718 to 5720. The neighbouring numbers used before were pirates and terracotta warriors of other places.

The minimap needs the picture of the right half in property 227. Areas knows both halves of 1028, and those of 1002 and 2525. In 1009 and 1033 such pictures lie above each other, there the first one stays.

A game master who remembers where a portal stood or led puts it there with `!portal` or a button (`OwnPortals`, `data/portals.json`). That also works where one walks to the next boss here.

The two portals out, at the start and next to the last bosses, appear when every boss of the difficulty is defeated. In 1028 the regular encounters end with Yi Siwen, Mona and Yi Jiatuo. Once a secret encounter has appeared, exits that are not open yet wait for its defeat. Exits that are open stay open. Before that !leave, the third death button and the travel points of the map lead out. Both are NPC 80, the white portal "Leave Map" of the original. Quest 2995 asks for it in 1028, a click counts for it before one is led out. Whoever only comes after the last bosses (`Later`: Yi Langxiangsi and the royal family) waits for the secret encounter as well.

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
- On difficulties with a secret encounter the clock starts with the first fight: 30 minutes, 45 in 1001 and 1011 (`progress.secretMinutes`). Only 100 percent in time brings it, the completion chest can still be reached later. It comes to the last arena, on 1049 and 1041 to its own one behind it.

Weights, share and the exact moment are estimates in loot.json. All of it is self-test only, see D13. Until 2026-12-30 the window had no lines in the real client, because they were sent under the wrong keys, see [Progress](../04-Protocol/Progress.md).

## Cutscenes and map changes

Game.Scenes plays the four cutscenes of Yemo City once per copy: 01 near Wu Yeyu, 02 after her defeat, 03 for each player in front of the palace, 04 after the palace trio. A defeat starts a three-second delay. Chests and the first passage wait for the viewer to finish, skip or time out. The timeout is the scene length plus five seconds. No enemy notices a player during one. Afterwards and on every entry the zones follow: banners `bai` until 02 and `hei` after it, the dragon `binglong` until 04 and `binglong01` after it. `texiao`, three effects at the dragon, stays hidden as in the map itself, because shown it is a surface that grows without end. The moments and the meaning of the zones are inferred from actors and places. The floor `diban`, hidden in 02, is always restored, since portal and chest stand there. The [Yemo guide](https://gjol.17173.com/content/08042018/080808318.shtml?_platform=PC) places transformed Wu Yeyu (5666) later in the palace. She appears after 04 when the progress reached 100 percent in time and no viewer is still watching. Ten maps have a book encounter without coordinates. The server stages it in the final arena on eligible modes. Positions and automatic activation are inferred. [Players reported time limits](https://www.reddit.com/r/SwordsOfLegends/comments/nktoee), a guide of 2018 names 30 and 45 minutes. Yi Langxiangsi and the dead of the royal house (5761, 5812 to 5814) only appear when the last fight is over. Transformation mechanics remain open.

Since export 90, 62 scenes of 23 dungeons play, listed in `Game.Scenes`. Three moments exist: near a boss before the fight, after its defeat, and when the secret enemy appears. Nine scenes introduce exactly the secret enemies of the boss book. The assignment follows actors, spoken lines and places and is inferred. Not used: 1047 scenes 2 and 3, whose enemies are not placed, a variant of the last scene of 1034, and scenes of maps that are no dungeon here.

## Places that do something

The scripts of the maps are not in the client, but some buffs belong to one map alone (`scene_restrict_list`) and their programs show what happened there. `Fight.Haunts` gives such a buff to whoever is in a place and takes it away outside. What comes from it is nobody's doing: it hurts everybody alike, no enemy, and starts no fight. So far the stones on the way to Mengdu (4210116 on map 1028) and the lake around the last place there (4210060, "may not be entered"). Water counts by the height of the feet: its surface is in the map of the client (`<waters>` in `maps/d55/elems.xml`), a haunt with `Under` only holds below it. The other two waters of the same kind on that map lie off every way and do nothing. An achievement of the client (1344) fails when one hits.

Chou Prison (1003) has a gate (`Barriers`). NPC 364 is the switch and 365 the iron gate, both under the category of this dungeon in the table `npcs`. The owner went to both switches: (-12700, 14000) at height 170 and (-12200, 8600) at 1840, one floor below and one above the hall of Li Xiaotang. Patrols 9, 10 and 11 of `path_infos` walk within 18 m of them. The heights show one way into her hall, a stair in the east between 820 and 1030, so the gate stands at its upper end. Its exact place, its size and whether the original locked a gate or let the stair down are open. A copy remembers `switch/1`, `switch/2` and `barrier/open`.

Where one arrives and where the ways begin comes from the net of ways and the patrols (`Content.Routes`). For 1001 and 1028 the owner stood at the beginning he remembers (`Starts`).

## No trial memories in version 2.1

The Memory Box (记忆之匣, addon TrailNew) let a group fight a single boss again from an item. It was closed in the Western version with 2.0, before the version this server is for, and nothing was found that reopened it. It is therefore not built.

- It came with the [Forbidden Court](https://store.steampowered.com/news/posts/?enddate=1637600000&feed=steam_community_announcements&appids=1418100) (notes of 2021-11-17): groups of 5 to 10, "Dusty Training Memories" from the Book of Mysteries, a higher tier after each success.
- The [notes of the Firestone Legacy](https://store.steampowered.com/news/posts/?enddate=1646900000&feed=steam_community_announcements&appids=1418100) (2.0, 2022-03-02) say: "The memory box has closed for patch 2.0. It might find its way back in future content updates."
- The notes on Steam from 2.0.4 to 2.0.14 and from 2.1.2 to 2.1.19 that were found do not mention it. None were found for 2.0.1 to 2.0.3, 2.1.1, 2.1.6, 2.1.15, 2.1.17 and 2.1.18. Those of 2.1 itself were a PDF that no longer loads, so they are unread. A return with 2.1 is unlikely, but not excluded by them.
- The installed client agrees. Its menu hides the entry when `IsCommonLocale` is true, and that function always returns true. `TrailNew.toc` is one of two addons of 258 marked as not loaded by default. The reward of a week ends at equipment level 120 (`newtrail_monster_level`), while 2.1 goes up to 270.
- In China it was still played in [May 2022](https://gjol.wangyuan.com/2022/05/26/017921.shtml). The [wiki](https://wiki.biligame.com/gjqtwiki/记忆之匣) of 2021 and the [notes of 2019](https://gjol.wangyuan.com/2019/08/28/012809.shtml) describe that version: memories from sign-ins and hard dungeons, the reward for the owner, a pearl for helpers. That says nothing about the Western one.

Three traces are left in the client and here. Row 71 of its activity guide still shows the Memory Box, and this server reports that guide as finished. NPC 2005 on map 14 offers the quests 5004, 6605 and 5006 about it, which only consist of talks. Two conditions of shops read the highest level reached. None of them leads to a fight.

## Instance lifecycle

The instance pool also serves housing planets. An existing solo instance can follow its owner into a party. With fullGroups enabled the minimum applies to a fresh direct entry. Finder matches, parties returning to their own started difficulty and members of somebody who has brought a started one along can enter below that minimum. Check the maximum separately, it counts only those who belong there. The last one of a group inherits its instances. Whoever enters while a boss fights at the usual place of return comes in at the start. A stop with a hidden last boss counts as cleared when that one has fallen, see [Bosses](Bosses.md). Reset and difficulty changes require an empty instance and, for parties, the leader. A reset closes the copy. A subsequent entry creates a new one.

[Client checks](../CLIENT-TESTS.md) · [Protocol index](../PROTOCOL.md)
