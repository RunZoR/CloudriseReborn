---
id: SYS-MOVEMENT
type: system
implementation: partial
reviewed_at: 2026-12-29
source_digest: a7ed54149750a878cca89d4d11ac443d5ad78031f0fbbad2fa1ff5657d761bfe
review_interval_days: 30
sources: [server/World.cs, server/Game.World.cs, server/Game.Sight.cs, server/Fight.Sprint.cs, server/Game.Rules.cs, server/Travel.cs, server/Areas.cs, server/Game.Fight.cs]
tests: [K01, K08, K17, W02]
---
# Movement

Use 100 as normal running speed. Up to 60 walks. Sight enters at 100 m and leaves beyond 120 m in 3D. NPCs remain map-wide. Map 5 blocks flight. Submaps use the smallest containing rectangle ignoring elevation. Compare stationary turns, late arrival, landing, target updates and healing on two clients. Between maps the client keeps its own character (92) and the server confirms every arrival with frame 8. Test the wall cutscene after LiftTo for music and input. LiftTo also sets the player down at the door of the mausoleum on map 5, see [Quests](Quests.md). A 50-peer split and reunite is a short self-test only.

## How others see a walk

- On the ground others get a goal 0.9 seconds ahead, 0.3 for the first step, with the switches 2, 4 and 8 of [frame 14](../04-Protocol/Combat.md#walking). The next message comes when the player is more than 30 units or 8 degrees off that way, after 0.6 seconds at the latest, or once it has stood still for 50 ms. Every message sets the figure down anew, so few of them look smoother.
- The pace (1325) follows each of them at once and again 80 ms later, because the client looks for the steps when it changes.
- Jumps, flights, glides, falls and leaps of skills keep the switch 0x20 for the air, with a goal 1.5 steps ahead about every 110 ms. It shows no steps.
- The client does not say whether a player is on the ground. A slope above 1.2 or a speed of more than 1.4 times the usual counts as air, both estimates. Swimming is not recognized.

An enemy that runs after somebody aims 0.8 seconds ahead if that player moves away, an estimate. All of this is self-test only.

## Sprint and glide

Skill 1000001 starts sprint buff 1090002 for a living, unmounted player. During a sprint, requests 1000060 and 1000065 can start a glide if the player is still eligible and is not already descending. Viewers receive skill 1000065 in frame 15. The player receives buff 1090017 and a gravity update.

The server restores gravity after three seconds or when `Fight.Sprint` processes another skill. Landing skill 1000061 during the glide also grants buff 1090040. Check the owner's fall speed and a second player's view separately.

[Client checks](../CLIENT-TESTS.md) · [Protocol index](../PROTOCOL.md)
