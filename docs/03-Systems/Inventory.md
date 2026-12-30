---
id: SYS-INVENTORY
type: system
implementation: partial
reviewed_at: 2026-12-30
source_digest: cfb201c6b83d2755066f8336981ef098f9eb9aa123bba8270344e9d043680dd1
review_interval_days: 30
sources: [server/Items.cs, server/Bag.Sets.cs, server/Cooldowns.cs, server/Game.Items.cs, server/Equips.cs]
tests: [B06, B10, B11, W05]
---
# Inventory

Bag, personal bank, equipment sets and extensions persist. Trade offers reserve items in place. Validate source UID, quantity, binding and capacity. Health potions require combat. Attribute conversion is approximate and equipment above level 315 lacks client stats. Account storage remains open.

## Sets of equipment

A character has six sets, one of them is worn. The menu beside a worn piece has a check mark for each set. With it the piece belongs to that set as well: it stays where it is and comes along when the player changes to the other set, also out of the bag. What the other set had in that place goes into the bag. The client needs property 417 for this menu, `{[set] = {[place] = number of the item}}`. How many of a kind may be worn at once is only checked by the client.

## Items that rest

Each usable item has a pause of its own (`cd`) and can start shared ones (`pub_cd`), in which all items and skills of a kind rest together. The server refuses an item that still rests and tells the client the end. Pauses last over a change of the map and end with the server. Kinds of pauses from 2 on count uses by the day or the week, those are open.


[Client checks](../CLIENT-TESTS.md) · [Wire reference](../04-Protocol/Inventory.md)
