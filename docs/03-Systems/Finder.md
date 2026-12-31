---
id: SYS-FINDER
type: system
implementation: partial
reviewed_at: 2026-12-31
source_digest: 49f9f52c3b2352bbaf411e0532e3f7f52751e6fd9afa8df734659ad93ff454ff
review_interval_days: 30
sources: [server/Finder.cs, server/Game.Finder.cs, server/Dungeons.cs]
tests: [D05, D07, W65]
---
# Finder

A solo applicant must be ungrouped and select a role. A party leader queues the whole party with everyone online. Any member already queued or inside a copy, including a housing planet, prevents registration. The server caps a positive finderPlayers override at the queue's original target. The window of the game master changes it until the server stops. Select roles and confirm the match. Server role window 20 s versus 15 in the UI. A rejection releases the signing party while other candidates retain order. Largest party supplies leader. No in-progress refill or equipment rating enforcement.

## One of several dungeons

The client shows "a random small dungeon" (1069) as an entrance of its own without a map, for example from the button beside the [dungeon of the day](Quests.md#daily-and-weekly-activities). Its search is a row of kind 10 in `arena_queue`: 165 leads into 1042 or 1049 on normal. The table lists it together with the searches for these two as `associated_ids`, so whoever goes anywhere also fills up a group for one of them, and that decides where it goes. Everybody hears only of the number of their own search. Two more rows of this kind belong to raids that never opened in the west.

While the roles are chosen the client asks which are wanted (467 `QueueStatusSyncOn` and `QueueStatusSyncOff`, answer 714 `OnGetQueueStatus` with 1 for tank, 2 for healer, 4 for damage). It would show a gift beside them. There is no such gift here, so it gets no answer.

[Client checks](../CLIENT-TESTS.md) · [Wire reference](../04-Protocol/Finder.md)
