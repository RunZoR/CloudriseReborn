---
id: SYS-SPIRITS
type: system
implementation: partial
reviewed_at: 2026-12-31
source_digest: 356e49e6a0c9ed902135e3ad30b93f23e7aa050b1bd6ca66211b56d83557b215
review_interval_days: 30
sources: [server/Spirits.cs, server/Game.Lantern.cs, server/Content.Spirits.cs]
tests: [T53]
---
# Spirits

The Underworld Lantern (阎浮灯, collection 1038) leads from ten open maps into a second map with the same floor. Spirits stand there, and the client marks them on both maps.

## The lantern

- Quest 1715 on map 2521 gives it, a chain about the well of the village. It ends with the one who hands out the lantern, and the next quest asks to use it. That this is the moment is our reading. `!lantern` gives it without the quest.
- Used on an open map it leads to the same spot of the spirit realm, used there back to the body. Not in a fight, when fallen or on a copy of a map. Whoever rides gets off.
- The place of the body is what gets saved, so a new login begins there. Whoever falls stands up at the travel point, still in the realm. Nobody flies there, players wrote.
- It gathers experience and has ten levels. The first three decide about the rewards. Its bonuses for speed and revival are not applied.

| Open map | Realm | Spirits |
|---|---|---|
| 6, 13, 15, 16, 17 | 2539, 2543, 2540, 2538, 2537 | 14, 6, 7, 9, 10 |
| 19, 21, 25, 2521, 2526 | 2542, 2546, 2520, 2541, 2536 | 6, 8, 6, 7, 6 |

Spirit 5962 stands on each of them besides. Map 2554 with 36 more is not built, because no open map belongs to it.

## Spirits

Levels, chances of the difficulties and rewards come from the client table `jambu_bosses`. A difficulty from 1 to 3 is rolled each time a spirit appears.

- The table has no places. 37 spirits stand in or next to the area their hint names, the others at the beginning of a patrol, in a named area or, on map 2543, where enemies of the open map stand. All are estimates.
- Health is an estimate: that of an elite enemy, a boss and twice a boss outside of dungeons, for raids that of a world boss and more. Each difficulty hits a quarter harder. Those of a raid count as bosses.
- They return after 15 minutes, as players wrote. The map counts down to it. That one flees six minutes after the fight began is not built.

## Rewards

Everybody who fought and has the lantern gets their own reward. The client reckons the same way (`addons/MapBase/MapQingDengBoss`).

- In full as often in a week as the lantern has levels, at most three times and not more often than the difficulty. It gives 檀金钞, experience, reputation with faction 30 and experience for the lantern.
- After that the small one up to 99 times, 5, 2 and then 1 檀金钞. Spirit 5962 only gives this one.
- The table does not say when the counts end. A week from Sunday 6:00 is an estimate.
- Three spirits from Sunday or Thursday 6:00 on complete a mission for those from level 63 of the client's count. It gives 12.54 gold, 185 檀金钞, 70 步云令 and 45 飞钱珮·乾, as the client's text says. Two 秘文残片·动态 are left out, they have no effect here. It is one of the [activities](Quests.md#daily-and-weekly-activities), the reward is taken from their window.
- The merchant for 檀金钞 stands on map 14, see [Vendors](Vendors.md#merchants-for-coins).

Not built: the mission of one strong spirit a week, the soul value of a map and its bar, treasure and the small games along the paths of the realm.

Public sources: [Underworld guide of 2021](https://archive.cubinskyi.club/solo/swords-of-legends-online-underworld-guide), [青灯行者](https://wiki.biligame.com/gjqtwiki/青灯行者).

[Client checks](../CLIENT-TESTS.md) · [Wire reference](../04-Protocol/Loot.md#spirits-on-the-map)
