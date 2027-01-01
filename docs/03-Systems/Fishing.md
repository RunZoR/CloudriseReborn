---
id: SYS-FISHING
type: system
implementation: partial
reviewed_at: 2026-12-31
source_digest: 63398775ae32c4c004947f34066a4a0433c00cc27890130b5addee5d549a3e1b
review_interval_days: 30
sources: [server/Fishing.cs, server/Fight.Fishing.cs, server/Game.Fishing.cs, server/Game.FishBook.cs, server/Content.Fishing.cs]
tests: [T18, T19]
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

15 special fish are sold for 5 to 20 fish bones (33554445) and reputation with faction 46, the four better rods cost fish bones. 44 of the 140 catches are ingredients of the [kitchen](Cooking.md). [Pigments](Cooking.md#pigments) are not made from fish in the original.

## The fish book

The client has its own window for this (`addons/FishBook`, "四海生金图鉴"). It is not one of the [collections](Collections.md). It reads values of the character (message 744) and names no reward.

| Shown | Value of the client | Here |
|---|---|---|
| Products in total | `nTotalFishNum` | Every item that came out of the water, junk and the extra one of the set included |
| Entry of a fish or rod | `bHas` | Set with the first catch, for a rod once the character has it |
| Heaviest this week, in 两 | `nWeight` | Since Sunday 6:00, else 0 |
| Heaviest ever, bar against 50 两 | `nCurMaxWeight` | Kept |
| Heaviest of the week on this server | Asked on a click (`GetGDMFishBookInfo`) | Weight, name, class and guild of the holder among the saved characters |

- The pages list the fish of the first page (bounty and other fish), the fish sold for fish bones on the second, and the five rods. All fish listed there can be caught here.
- The book belongs to the character and is stored with its items (claims), without a step of the database or an export.
- What was caught before is stored nowhere and fish can be traded, so the book starts empty. Only the rods the character owns are entered on arrival.
- A full bag books nothing.

## The set for fishing

The [set](Equipment.md#set-bonuses) of item level 45 counts in fishing:

| Pieces | Value | Effect |
|---|---|---|
| 2 | `prop_num_rat_fish_no_cost` 10% | Chance that the bait stays, with a message |
| 4 | `prop_num_rat_fish_extra` 15% | Chance of a second one of the catch |
| 6 | `prop_num_rat_fish_time_reduce` 10% | Property 887: the program of the cast shortens the wait |

## What the server checks

- A rod in the hand, bait in the bag, a free place and water where the float lands. Water comes from the height data of 29 maps.
- Whether the player still stands within 1.5 m of the cast when the catch comes.
- The ring has one answer, and no more time can have passed in it than on the server (250 ms slack). Everything else counts as missed.
- Spots only while the player still has them this week, saved with the character without a step of the database.
- A click in the book is answered only for a fish the book lists. Weights are drawn by the server.

## From the client

The program of skill 50 with its times and refusals, rods with their buffs and bar, the three kinds of bait, all lists of catches, 20 kinds of spots with the maps of their fish, what fish are sold for, the place of the merchant.

## Estimates

- All chances and the weights by quality, what the scented bait does in a spot, and every price: worm 30, shrimp 120 and scented bait 90 money, the first rod 500 money, the others 60, 120, 240 and 400 fish bones. The client only says that bait costs money and the rest fish bones.
- The first rod came from a quest that is not in the client. Here it is sold.
- How many spots there are (10 to 20 per map were named by players) and where, 7 m from ground that can be reached on foot. That each comes back weekly is from players, the day is the server's own.
- A player counts as standing in water from 90 units above the feet on.
- Fish book: the client names no weight, only the bar of 50. Here 1 to 50 alike, the better of two after a ring stopped in the middle.
- Fish book: that rods count by owning them (the client marks them itself by achievements, which the server does not count), that the week is the server's usual one, that the name in brackets is the guild, and that a weight of the week counts only while its character exists.
- Set: the second catch comes only from a stopped ring and only if the bag has room. That it is exactly one more is our reading of the text.

## Not built

- Levels and talents of the angler, the energy that limited catches in a week (福泽), rods from quests, the cat that steals fish.
- Public golden spots that appeared about hourly, fishing at home and in dungeons and [matches](../05-Development/Tasks/FSH-003.md). The ranking by points of the golden spots with its title is part of those.
- Enchantments of the set pieces for a second catch and a wider ring (`prop_num_rat_fish_double`, `_accurate`). Those for the shorter wait arrive with property 887.
- Whether something stands between player and water is not checked. A map without height data has no water.
- Reputation for the catch itself.

Without [skill programs](Programs.md) for players (`skillPrograms` off) the rod stays in the bag with a message.

Public sources: [钓客](https://wiki.biligame.com/gjqtwiki/钓客) (bait, spots, talents), [fishing, English](https://gamesfuze.com/?p=1841) and [how to fish](https://xboxplay.games/swords-of-legends-online/swords-of-legends-online-how-to-fish-27667) (Western version, first rod, blue and golden spots, once a week). None names chances or prices. About the book and the set no source says anything about weights: the page about anglers lists the same three set values as the client and only mentions a catalogue of fish. A search in English on 2026-12-31 found nothing about the book.

[Client checks](../CLIENT-TESTS.md) · [Wire reference](../04-Protocol/Fishing.md) · [Task](../05-Development/Tasks/FSH-001.md) · [Fish book task](../05-Development/Tasks/FSH-002.md)
