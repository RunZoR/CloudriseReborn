---
id: SYS-DUNGEONS
type: system
implementation: partial
reviewed_at: 2026-12-29
source_digest: fc8a1f8fa72fc5188b04be82b92cf9b46a0682386e18948f718a550a8c74ae8e
review_interval_days: 30
sources: [server/Instances.cs, server/Dungeons.cs, server/Game.Dungeons.cs, server/Content.Packs.cs]
tests: [D01, D02, D04]
---
# Dungeons

C4 uses Place.Copy and Scene to isolate parties. Persist the return location so logout, restart or disconnect cannot trap players. Default empty lifetime 10 minutes, membership grace 60 seconds, cap 200. Of 31 dungeons, 22 have entrances. Use !dungeon N D for 1007, 1008, 1013, 1014, 1016, 1017, 1026, 1029 and 1064. An administrator can go straight from one dungeon into another. Packs are absent in 1013–1017 except 1015, 1064, 1009, 1021, 1033, 1040, 1050, 1056 and 1057. Check ground near inferred spawns. Companions and lockouts remain open.

## Instance lifecycle

The instance pool also serves housing planets. An existing solo instance can follow its owner into a party. With fullGroups enabled the minimum applies to a fresh direct entry. Finder matches and parties returning to their own started difficulty can enter below that minimum. Check the maximum separately. A stop with a hidden last boss counts as cleared when that one has fallen, see [Bosses](Bosses.md). Reset and difficulty changes require an empty instance and, for parties, the leader. A reset closes the copy. A subsequent entry creates a new one.

[Client checks](../CLIENT-TESTS.md) · [Protocol index](../PROTOCOL.md)
