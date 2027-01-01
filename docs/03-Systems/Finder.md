---
id: SYS-FINDER
type: system
implementation: partial
reviewed_at: 2027-01-01
source_digest: 9a9949d92b35597d8a0e314c4f99a267c39b1368adcc338eb668d901455b6bb2
review_interval_days: 30
sources: [server/Finder.cs, server/Game.Finder.cs, server/Dungeons.cs, server/Teams.cs]
tests: [D05, D07, T36, W65]
---
# Finder

A solo applicant must be ungrouped and select a role. A party leader queues the whole party with everyone online. Any member already queued or inside a copy, including a housing planet, prevents registration. The server caps a positive finderPlayers override at the queue's original target. The window of the game master changes it until the server stops. Select roles and confirm the match. Server role window 20 s versus 15 in the UI. A rejection releases the signing party while other candidates retain order. Largest party supplies leader. No equipment rating enforcement.

## New members for a running group

Somebody leaves a group that the finder has brought into a dungeon, and the leader lets the server look for another one. Nobody has seen this in the client with this server ([T36](../CLIENT-TESTS.md)).

Evidence from the installed client, read on 2027-01-01. It shows what the client was made for, nobody has a recording of it:

- `arena_queue.is_replenish` is 2 in every search for a small dungeon on normal or hard, 1 for raids and 0 for the search by chance (165). `CheckTeamAddMemberBtn` in RaidGrid_Messages shows its button only for 2, in a group of type 1 that is smaller than `team_player_num`.
- The entrance window has a tick for it, on by default and without a switch for other countries. The Western texts are translated: "Allow Drop-in Matchmaking", and "A player has left the team. You can click the red button on the left-hand side of the team menu to find a new teammate." A guide of the client explains the button.
- Three searches of the web on 2027-01-01 found no word of players about it, and no note that says it was closed. A summary of the [notes of 1.0.12](https://updatecrazy.com/swords-of-legends-online-update-1-0-12-patch-notes-sep-29-2021/) says that something in 2021 could only be entered by hand, the page itself was not read. Our conclusion: it was very likely active in 2.1 for small dungeons on normal and hard, not for raids and not for the search by chance.

Rules of this server. The client gives the dungeons, the message and the tick, everything else is our own choice:

- Only the leader may ask. The original showed the button to everybody in the group. He has to be inside, a place has to be free by the size of the search, and something has to be left to do. Ordinary groups, raids and groups of the search by chance are refused.
- An offline member still holds his place. The leader puts him out first.
- Asked are those who search for the same dungeon and difficulty with the tick, longest wait first, before new groups are formed. Level and refusals are those of every search. They are told that the group has begun.
- If the tank or the healer of the first group has left, the place is kept for that role for a minute, then anybody may have it.
- Nobody is called while a boss fights. If a fight begins before the answer, the new one comes in at the start instead of beside the last fallen boss. On maps whose first boss fights right at the start the new one waits outside until the end.
- The new one joins the same group and the same copy. Chests belong to those who were in that fight, so bosses that fell before leave nothing. Whoever has beaten no boss gets neither the last chest nor the record of a finished dungeon. Whoever left keeps what was taken, and the claim of the period still counts in the next copy.
- A found member who stands outside after a lost connection comes back through the entrance, or by signing up again for the same dungeon. 1064 has no entrance, so there it is the only way.

The client shows the button only to a group of type 1, and then its menu no longer lets the leader put anybody out or leave, because the original had a vote for that. So the server tells the type only to the leader, and only while a place is free and nobody is offline. The vote is not built.

If only one is left the group ends. He keeps the dungeon and can invite somebody by hand, see [Parties](Parties.md).

## One of several dungeons

The client shows "a random small dungeon" (1069) as an entrance of its own without a map, for example from the button beside the [dungeon of the day](Quests.md#daily-and-weekly-activities). Its search is a row of kind 10 in `arena_queue`: 165 leads into 1042 or 1049 on normal. The table lists it together with the searches for these two as `associated_ids`, so whoever goes anywhere also fills up a group for one of them, and that decides where it goes. Everybody hears only of the number of their own search. Two more rows of this kind belong to raids that never opened in the west.

While the roles are chosen the client asks which are wanted (467 `QueueStatusSyncOn` and `QueueStatusSyncOff`, answer 714 `OnGetQueueStatus` with 1 for tank, 2 for healer, 4 for damage). It would show a gift beside them. There is no such gift here, so it gets no answer.

[Client checks](../CLIENT-TESTS.md) · [Wire reference](../04-Protocol/Finder.md)
