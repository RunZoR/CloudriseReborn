---
id: SYS-INVENTORY
type: system
implementation: partial
reviewed_at: 2026-12-30
source_digest: ba5e2f6308a6a964ba058b9a64b7e5cf8411d4942c4a86de381268522daf2475
review_interval_days: 30
sources: [server/Items.cs, server/Bag.Sets.cs, server/Bag.Rest.cs, server/Cooldowns.cs, server/Game.Items.cs, server/Equips.cs]
tests: [B06, B10, B11, W05]
---
# Inventory

Bag, personal bank, equipment sets and extensions persist. Trade offers reserve items in place. Validate source UID, quantity, binding and capacity. Health potions require combat. Attribute conversion is approximate and equipment above level 315 lacks client stats. Account storage remains open.

## Sets of equipment

A character has six sets, one of them is worn. The menu beside a worn piece has a check mark for each set. With it the piece belongs to that set as well: it stays where it is and comes along when the player changes to the other set, also out of the bag. What the other set had in that place goes into the bag. The client needs property 417 for this menu, `{[set] = {[place] = number of the item}}`. How many of a kind may be worn at once is only checked by the client.

## What is saved where

Items, money and names of sets have tables of their own. The order of the sets, pieces in several sets, the values of the last meal, locks and which of the waiting items are bound have none: `Bag.Rest` puts them into the settings of the character (key `bag`), which are saved as a whole. `Game.Store` does so whenever the bag is stored and something of it has changed.

## Items that rest

Each usable item has a pause of its own (`cd`) and can start shared ones (`pub_cd`), in which all items and skills of a kind rest together. The server refuses an item that still rests and tells the client the end. Pauses last over a change of the map and end with the server. Kinds of pauses from 2 on count uses by the day or the week, those are open.


[Client checks](../CLIENT-TESTS.md) · [Wire reference](../04-Protocol/Inventory.md)
