---
id: SYS-COLLECTIONS
type: system
implementation: partial
reviewed_at: 2026-12-31
source_digest: 972931e22809d2e707d4eda04dc0c4c96fe42a0338e1194ad593672212ff7e0a
review_interval_days: 30
sources: [server/Collectibles.cs, server/Game.Collectibles.cs, server/Content.Collectibles.cs]
tests: [W72, T22]
---
# Collections

The window for collections (藏品) lists curios, toys, books and a few tools. The server records what a character has, saves it and sends it to that window. [Biographies](Quests.md#biographies) ask for some of them. Self-test only, [W72](../CLIENT-TESTS.md) is open. Messages are in the [mounts protocol](../04-Protocol/Mounts.md#collections).

## What there is

The client table `collection` has 2701 rows. The export takes the 1227 the window shows, below version 3000, of the kinds 1 curios, 2 toys, 3 books and 7 tools, and the brush 2001 of kind 4. The flag `share` of the client decides whether one belongs to the character or to all characters of the account (304 of them). Later versions of the game shared more. Mounts, gestures, elixirs, the compass 1508, the seal 1035 and the lantern 1038 keep their own systems.

About 120 have a source here so far:

- Items with `Effect_collection`. Quests give 100 collections, merchants sell 6 and enemies drop 4. A second item of a collection one has is refused and not used up. Merchants do not sell it either.
- Items that raise a collection by a level or give it experience. Some collections grow by themselves, others wait for the button of the window.
- Twelve lie hidden in the world, those the biographies ask for. Only whoever lacks one sees it. The compass points at it while the player has it switched on, a click within 3.5 m takes it after three seconds.
- The mirror 95 comes with the quest of the class that carries its name, the token 1348 with quest 3629, the brush 2001 with the client's level 73 (shown as 37).
- The [pearl](Companions.md#the-pearl) 1796 comes with the quest about companions and is the only one of these with a lasting effect here.

## Which ones biographies ask for

36 biographies ask for one to three of 20 collections (`LimitCollection`): 27, 95, 134, 142, 143, 144, 292, 355, 503, 505, 726, 728, 1000, 1023, 1035, 1038, 1248, 1348, 1508 and 2001. Everybody has the compass and the seal here, so these conditions are always met. A biography of the day asks for none, as in the client's script. What runs or was finished stays open. The self-test checks that every class can get every collection its biographies need.

## Characters from before

On arrival a character gets what its finished quests would have given, if the item is no longer in its bag, bank or waiting. Whoever still has the item uses it. The mirror, the token, the brush and the pearl come the same way. Collections from merchants, drops and hidden places were never recorded and have to be found. A biography that was open but not started can therefore be locked now.

## Estimates

- The hidden places come from the pages of a Chinese player wiki, in metres on the map. Each was moved to the nearest ground one can walk to, mostly within 8 m. 1248 lies in water there and 45 m beside it here. Map 13 has no readable ground, so 503 and 505 lie 35 and 66 m away, where an enemy or a traveller stands.
- That the compass points at hidden ones without a condition, the reach and the three seconds are taken from the treasure maps.
- 27, 355, 726 and 1023 have no figure of their own name and look like a box (2520).
- Three classes (6, 7 and 9) have no quest for the mirror and own it from the start.
- That the token 1348 comes with the last step of its chain of quests.
- Reason 7 in message 277 opens a new book, read from the client's script.
- Prices are those of the client or the usual ones of a shop for coins.

## Not built

- What using a collection does, beyond opening books, which the client does itself, and the pearl, which works by itself. The server says that it has no effect yet.
- Values a collection adds. Only six of the shown ones have any.
- The other hidden places, and sources of about 1100 collections: events, achievements, fishing, the store.
- Music, cards and the other kinds of the table.

Administrators: `!collection ID (player)` gives one, `!collection find ID` leads to a hidden one, without a number it lists them.

Public sources, read on 2026-12-31: [藏品](https://wiki.biligame.com/gjqtwiki/藏品) (kinds and sources, of a later version) and the page of each collection such as [142](https://wiki.biligame.com/gjqtwiki/藏品:142) with map and coordinates. They agree with the hints in the client's table `biography`. English sources did not explain collections. For 1035, 1038 and 1508 the wiki has nothing.
