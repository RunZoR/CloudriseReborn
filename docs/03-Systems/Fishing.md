---
id: SYS-FISHING
type: system
implementation: partial
reviewed_at: 2026-12-31
source_digest: 647a33077c6a515aa072cc792ae2d44f26dda0c1aed94568cd852eb7aa0db5e9
review_interval_days: 30
sources: [server/Fishing.cs, server/Fight.Fishing.cs, server/Game.Fishing.cs, server/Content.Fishing.cs]
tests: [T18]
---
# Fishing

Rod, bait, float, bite and the ring that has to be stopped run through the client's own programs. The server decides about water, spots, bait and catch. Self-test only, nobody has seen it in the client with this server.

## From the rod to the fish

1. Buy bait and the first rod from merchant 2328 on map 14 (shop 39).
2. Use the rod in the bag. It goes into the hand and brings a bar of its own, using it again puts it away. Not in a fight, on a mount or during a scene.
3. Put bait on the hook with the bar, then cast towards the water. Without bait, without water or with a full bag the program refuses and tells the player why.
4. After a while something bites and the client shows the ring. Stopping it in the middle or in the marked part decides what is caught.
5. The catch lies in the bag, one bait is gone.

Moving away or stopping before the bite costs nothing. Bait, catch and spot change together at the very end, in one step under the lock of the player. A bag that filled up meanwhile costs neither bait nor spot.

## What bites

| Where | Worm 16777312 | Shrimp 16777313 | Scented bait 16777301 |
|---|---|---|---|
| Gleaming spot | Its special fish 75 or 85 percent, else its first list | Its special fish 40 or 50 percent, else its second list with the rare ones | Any special fish of the map |
| Open water | List 1, on map 14 list 18 | The same | What the client names for the map, else list 15 |
| Ring missed | List 20, junk | List 20 | List 20 |

The higher number counts for the middle of the ring. The worm only finds a special fish that is in the first list of the spot. In lists the better qualities are rarer.

Gleaming spots are personal: only their finder is told of them, each can be emptied once a week (Sunday 6:00, as other weekly limits). 121 lie on eight maps: 2, 3, 4, 6, 15, 16, 17 and 2526. By the client's program a missed ring uses up bait and spot as well.

15 special fish are sold for 5 to 20 fish bones (33554445) and reputation with faction 46, the four better rods cost fish bones. 44 of the 140 catches are ingredients of the [kitchen](Cooking.md), among them those of the pigments.

## What the server checks

- A rod in the hand, bait in the bag, a free place and water where the float lands. Water comes from the height data of 29 maps.
- Whether the player still stands within 1.5 m of the cast when the catch comes.
- The ring has one answer, and no more time can have passed in it than on the server (250 ms slack). Everything else counts as missed.
- Spots only while the player still has them this week, saved with the character without a step of the database.

## From the client

The program of skill 50 with its times and refusals, rods with their buffs and bar, the three kinds of bait, all lists of catches, 20 kinds of spots with the maps of their fish, what fish are sold for, the place of the merchant.

## Estimates

- All chances and the weights by quality, what the scented bait does in a spot, and every price: worm 30, shrimp 120 and scented bait 90 money, the first rod 500 money, the others 60, 120, 240 and 400 fish bones. The client only says that bait costs money and the rest fish bones.
- The first rod came from a quest that is not in the client. Here it is sold.
- How many spots there are (10 to 20 per map were named by players) and where, 7 m from ground that can be reached on foot. That each comes back weekly is from players, the day is the server's own.
- A player counts as standing in water from 90 units above the feet on.

## Not built

- Levels and talents of the angler, the energy that limited catches in a week (福泽), rods from quests, the cat that steals fish.
- Public golden spots that appeared about hourly, fishing at home and in dungeons, [matches](../05-Development/Tasks/FSH-003.md) and the [fish book](../05-Development/Tasks/FSH-002.md).
- Whether something stands between player and water is not checked. A map without height data has no water.
- Reputation for the catch itself.

Without [skill programs](Programs.md) for players (`skillPrograms` off) the rod stays in the bag with a message.

Public sources: [钓客](https://wiki.biligame.com/gjqtwiki/钓客) (bait, spots, talents), [fishing, English](https://gamesfuze.com/?p=1841) and [how to fish](https://xboxplay.games/swords-of-legends-online/swords-of-legends-online-how-to-fish-27667) (Western version, first rod, blue and golden spots, once a week). None names chances or prices.

[Client checks](../CLIENT-TESTS.md) · [Wire reference](../04-Protocol/Fishing.md) · [Task](../05-Development/Tasks/FSH-001.md)
