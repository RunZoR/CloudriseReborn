---
id: SYS-DUNGEONS
type: system
implementation: partial
reviewed_at: 2026-12-29
source_digest: 2386548812e2c17dc9177968169a7038684604f8128a5c1522a8a7e53debf4ee
review_interval_days: 30
sources: [server/Instances.cs, server/Dungeons.cs, server/Game.Dungeons.cs, server/Game.Scenes.cs, server/Content.Packs.cs, server/Content.Routes.cs, server/Content.Chests.cs]
tests: [D01, D02, D04, D12]
---
# Dungeons

C4 uses Place.Copy and Scene to isolate parties. Persist the return location so logout, restart or disconnect cannot trap players. Default empty lifetime 10 minutes, membership grace 60 seconds, cap 200. Of 31 dungeons, 22 have entrances. Use !dungeon N D for 1007, 1008, 1013, 1014, 1016, 1017, 1026, 1029 and 1064. An administrator can go straight from one dungeon into another. Packs are absent in 1013–1017 except 1015, 1064, 1033, 1040, 1050 and 1056. In 1009, 1021 and 1057, where the client keeps its ground to itself, three enemies stand at the beginning of each patrol. Check ground near inferred spawns. Companions and lockouts remain open. Reward chests are described in [Loot](Loot.md).

## Ways and enemies

The client holds neither the arrival nor the places of ordinary enemies. RouteContent infers them from the waypoint net (slopes up to 0.8 count as walkable), the patrols in path_infos and the bosses. One starts beyond the farthest patrol before the first boss, otherwise up to 80 meters from it, and without a usable net close to it as before. Groups stand every 17 meters or more along the way. Those on a patrol always stand, `dungeons.groups` chooses how many in total for each 100 meters. Portals stay in every dungeon, because a connected net does not prove an open way. They open five meters beside the place of the defeated boss. After a defeat or on reentry one arrives at the start, later next to the last of the bosses defeated without a gap.

Yemo City (1028) has hand-set data in Routes. The way leads from the entrance area to Wu Yeyu. Her portal leads in front of the palace, where cutscene cg_d55_03 shows the player, because no way on foot connects both halves. From Mengdu (5665) one walks to the last three. Ordinary enemies are 5712 to 5717, then 5718 to 5720. The neighbouring numbers used before were pirates and terracotta warriors of other places.

## Cutscenes and map changes

Game.Scenes plays the four cutscenes of Yemo City once per copy: 01 near Wu Yeyu, 02 after her defeat, 03 for each player in front of the palace, 04 after the last fight. No enemy notices a player during one. Afterwards and on every entry the zones follow: banners `bai` until 02 and `hei` after it, the dragon `binglong` and `texiao` until 04 and `binglong01` after it. The moments and the meaning of the zones are inferred from actors and places. The floor `diban`, hidden in 02, is always restored, since portal and chest stand there. The mutated Wu Yeyu (5666) of the higher difficulties comes after the last fight, see [Bosses](Bosses.md). Yi Langxiangsi and the dead of the royal house (5761, 5812 to 5814) only appear when it is over. Other dungeons have cutscenes too, their moments are unknown.

## Instance lifecycle

The instance pool also serves housing planets. An existing solo instance can follow its owner into a party. With fullGroups enabled the minimum applies to a fresh direct entry. Finder matches and parties returning to their own started difficulty can enter below that minimum. Check the maximum separately. A stop with a hidden last boss counts as cleared when that one has fallen, see [Bosses](Bosses.md). Reset and difficulty changes require an empty instance and, for parties, the leader. A reset closes the copy. A subsequent entry creates a new one.

[Client checks](../CLIENT-TESTS.md) · [Protocol index](../PROTOCOL.md)
