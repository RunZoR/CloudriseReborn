---
id: SYS-MOVEMENT
type: system
implementation: partial
reviewed_at: 2026-12-31
source_digest: f318dbc025026063861499218f7aac07b70ae568d7e964d59c5f1d25363b74bd
review_interval_days: 30
sources: [server/World.cs, server/Game.World.cs, server/Game.Sight.cs, server/Fight.Sprint.cs, server/Game.Rules.cs, server/Travel.cs, server/Areas.cs, server/Game.Fight.cs, server/Game.Traffic.cs, server/Mounts.cs]
tests: [K01, K08, K17, W02, W63]
---
# Movement

Use 100 as normal running speed. Up to 60 walks. Sight enters at 100 m and leaves beyond 120 m in 3D. NPCs remain map-wide. Map 5 blocks flight. Submaps use the smallest containing rectangle ignoring elevation. Compare stationary turns, late arrival, landing, target updates and healing on two clients. Between maps the client keeps its own character (92) and the server confirms every arrival with frame 8. Test the wall cutscene after LiftTo for music and input. LiftTo also sets the player down at the door of the mausoleum on map 5, see [Quests](Quests.md). A 50-peer split and reunite is a short self-test only.

## How others see a walk

- On the ground others get a goal 0.9 seconds ahead, 0.3 for the first step, with the switches 2, 4 and 8 of [frame 14](../04-Protocol/Combat.md#walking). The next message comes when the player is more than 30 units or 8 degrees off that way, after 0.6 seconds at the latest, or once it has stood still for 50 ms. Every message sets the figure down anew, so few of them look smoother.
- The pace (1325) follows each of them at once and again 80 ms later, because the client looks for the steps when it changes.
- Jumps, flights, glides, falls and leaps of skills keep the switch 0x20 for the air, with a goal 1.5 steps ahead about every 110 ms. It shows no steps.
- The client does not say outright whether a player is on the ground. But there it names whole layers of height, 10 units each, and in the air any height (`Floor.Holds`). A speed of more than 1.4 times the usual counts as air as well, an estimate. Swimming is not recognized.

An enemy that runs after somebody aims 0.8 seconds ahead if that player moves away, an estimate. All of this is self-test only.

## Sprint and glide

Skill 1000001 starts sprint buff 1090002 for a living, unmounted player. During a sprint, requests 1000060 and 1000065 can start a glide if the player is still eligible and is not already descending. Viewers receive skill 1000065 in frame 15. The player receives buff 1090017 and a gravity update.

The server restores gravity after three seconds or when `Fight.Sprint` processes another skill. Landing skill 1000061 during the glide also grants buff 1090040. Check the owner's fall speed and a second player's view separately.

The program of a sprint ends it as soon as the player stands still. So the server keeps property 1322 (moves) and 1321 (0 on the ground, 3 in the air) of each player for the programs (`Tread`). While a Summoner flies, the beast stays behind.

## Walking to a travel point

A click on a travel point (262) gave the buff "Navigation" (10201) on the original server, and its program there looked for the way, moved the player along it and ended at the point or with the first key for walking. The client carries that program too, but it only runs on a server. `Game.Traffic` does the same on one map: buff, one frame 14 to the player's own client with way 1, which lets the client find the way as it does for any other walk (`find_new_path`, 140171810), and a look twice a second. The buff ends within 3 m of the point, with message 96, in a fight that stops him, or on another map. Whoever has not moved for a second and a half is sent again, after four seconds he is set down at the point. Nobody has seen in the game yet whether the client obeys, see W56.

Travel points on other maps are reached at once. Which one leads to which map stood in functions of the original server only (`GetTrafficNextStations`). While flying, on copies and for the leap of a Summoner (262 with true) one is there at once as well.

## After another player

"Follow" in the menu of a player gives buff 2015 and leads the character after the other one, to one metre behind him, with the same message as every other walk. It begins within 10 metres and ends beyond 30, on another map, with a duel or a fall. A key for walking ends it as well: the client gives the buff back itself (message 96). How often the original led somebody anew is not known, here it is twice a second.

## On the ground and below it

Others see a player with ground under the feet through a frame 14 with the flag for the ground and a height inside the highest layer (`Floor.Under`), otherwise the figure plays the moves for flying. The lowest height of a map is `zlimit` in the client's scene table. Some maps have people or quest places far below it, such as map 25, so the limit is never higher than 30 m below the lowest of them. What the client does there with its own `zlimit` has not been seen. Whoever reports a height below it dies, and lies at the last place where the same height was reported twice with ground under it (`OutOfTheWorld`). The lowest 15 m above that limit do not count as such a place: far below an island the client lets one walk on the sky. What the client still reports of a fall during the next three seconds belongs to it, and a second fall within ten seconds leads to the travel point.

[Client checks](../CLIENT-TESTS.md) · [Protocol index](../PROTOCOL.md)
