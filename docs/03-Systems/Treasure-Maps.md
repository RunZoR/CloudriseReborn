---
id: SYS-TREASURE-MAPS
type: system
implementation: partial
reviewed_at: 2026-12-31
source_digest: 0eb402bf0a21832dd18c326003ba9a3b51e30456fffb6174db3620200c449dd8
review_interval_days: 30
sources: [server/Treasures.cs, server/Game.Treasures.cs, server/Content.Treasures.cs]
tests: [T11]
---
# Treasure maps

The Natural History Academy (博物学会, faction 49) sells treasure maps. The compass 嗅宝罗盘 (collection 1508) surveys them, then the map shows a square and a chest only the owner sees lies buried in it. Self-test only, nobody has seen it in the client with this server.

## From the merchant to the chest

1. Buy a map at a merchant of the academy, shop 36. It goes to the tab for treasure maps of the bag, not to a slot.
2. Use the compass at a Dragonstar (within 15 m). It surveys all maps of that place at once. Moving interrupts it.
3. The world map shows the square and lets the player mark it. Within reach the compass points at the chest.
4. Click the chest within 3.5 m. Digging takes three seconds and works once, then map, square and chest are gone.
5. Sell the finds to the academy for its coins (博物币 33554441) and reputation, or use the tokens for better maps.

Away from a Dragonstar the compass only switches its pointing on and off (buff 454). A reset moves a surveyed map to another spot, only on its own map and five times a day until 6:00. A map can also be discarded.

| Map | Leads to | Price |
|---|---|---|
| 16784211 green | The map where it is bought | 1,500 money |
| 16781200 green | Map 14, 3 or 4 | 1,500 money |
| 16777463 blue | Any of the 15 maps | Token 16778038 and 20 coins |
| 16777464 purple | Any of the 15 maps | Token 16778039 and 40 coins |
| 16777465 red | Any of the 15 maps | Token 16778040 and 80 coins |
| 16778098, 16778099 boxes | 5 or 10 maps of the first kind | Link 16778100 or 16778101 |

`merchants.prices` multiplies money and coins. The box stays closed without room for all its maps.

## From the client

- The 15 maps, how many maps of each place one can carry (5 to 12), 50 altogether, five resets a day.
- A set of equipment for treasure hunters adds to the compass, see [Set bonuses](Equipment.md#set-bonuses).
- The twelve levels of the compass with experience, faster survey, smaller square, better finds, more resets and more maps.
- What the academy pays for 36 fragments, 49 hoards and 163 pictures, and how much reputation. The same table lists 856 things some merchant exchanges. The server pays that wherever they are sold, and they cannot be bought back. A test makes sure no built shop sells one of them.
- The survey needs a Dragonstar, a reset needs a surveyed map, digging works within three meters.

## Estimates

- Contents: players named the shares of tokens, links and hoards for green, blue, purple and red maps, see the sources. How many fragments a map holds, the pictures, tokens in purple maps and the bonuses (5 percent twice the fragments, 5 percent better chances) are ours. On average a find sells for 26, 42, 78 and 119 coins.
- Prices and the number of coins, the experience of the compass per map (20, 60, 120, 250), the seconds for more than one map and how far the chest lies from the middle of the square.
- Places: up to 40 on each map, taken from ground that can be reached on foot, away from travel points and from each other. Map 13 has no readable ground, its nine places are those of enemies.
- Merchants: only 2837 on map 14 has a known place. Fourteen more belong to the academy, one for each other map in the order of their numbers. That is our reading, and they stand around the travel point.
- Everybody has the compass, because the quests that gave it are missing here. The shop asks for no reputation.

## Not built

- The weekly reward 万宝归藏, the wandering trader 沈幂尚, the mirror (buff 776) and the bonus that lets the compass follow the place.
- Pictures as finds of their own. Hoards that belong to a [collection](Collections.md) can be used for it since 2026-12-31, the others can only be sold.
- Maps from world bosses, spirits and quests, and other goods for the coins of the academy.

`!compass` uses the compass if the window does not offer it, for every player. `!treasure N (player)` gives a map of this place, `!treasure go` leads next to a surveyed one.

Public sources: [嗅宝罗盘](https://wiki.biligame.com/gjqtwiki/嗅宝罗盘) (survey, shares of tokens, links and hoards), [treasure hunting, English](https://gamesfuze.com/?p=1888) (merchants sell only the lowest tier, better maps come from digging), [guide of 2021](https://www.3loumao.org/2942.html) (survey, reset, exchange of tokens). A guide of 2020 on 17173 was only seen as an excerpt of a search: green maps cost silver, others a token and coins, merchants on maps 14, 3 and 4. None gives amounts for the prices.

[Client checks](../CLIENT-TESTS.md) · [Wire reference](../04-Protocol/Loot.md#treasure-maps) · [Task](../05-Development/Tasks/EXP-001.md)
