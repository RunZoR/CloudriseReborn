---
id: SYS-INVENTORY
type: system
implementation: partial
reviewed_at: 2026-12-31
source_digest: 771e691c80975a50f3ca5b2aefbd926becb9022a35187527d58ebe3d075bdcc1
review_interval_days: 30
sources: [server/Items.cs, server/Bag.Sets.cs, server/Bag.Rest.cs, server/Cooldowns.cs, server/Game.Items.cs, server/Equips.cs, server/SharedBank.cs, server/Game.SharedBank.cs]
tests: [B06, B51, B52, W05, T28, T33]
---
# Inventory

Bag, personal bank, equipment sets and extensions persist. Trade offers reserve items in place. Validate source UID, quantity, binding and capacity. Health potions require combat. Attribute conversion is approximate and equipment above level 315 lacks client stats.

## Dismantling

The button in the bag and the feeding page of the companion take equipment apart. 5217 pieces can be, for energy of the companion.

- **From the client:** which pieces, their energy, the material that comes back and the limit of energy (8000 at the lowest companion level). The client asks before dismantling and prints the energy itself. From item level 345 gems come back, above level 3 one level lower.
- **Our own choice:** the rule for gems counts for every companion level, and returned items are bound if the piece was. Failed attempts and enchantment charms do not come back.
- **Safety:** only from the bag, or the bank at a warehouse. Nothing worn or offered in a trade. With a full bag nothing happens at all.
- **Left out:** the extra yields of equip_breakinfo, the weekly fragment and growth of the companion level, which only serve the Arcane Codex. Clothes and mounts for Stardust are refused, their shop is missing.

English and Chinese searches on 2026-12-30 found no description, and [a guide on upgrades](https://mein-mmo.de/en/swords-of-legends-everything-about-equipment-upgrades-and-sockets,679924) does not mention it. Self-test only.

## Shared storage

All characters of an account share a storage of 16 slots beside their own. The warehouse keeper asks which of the two to open. Whoever clicks the keeper again within ten seconds without an answer gets the own one.

- **From the client:** the window, 16 slots, the messages, and that nothing bound goes in. Surplus slots can only be emptied.
- **Our own choice:** the question at the keeper. The client does not say who opened this storage. Items that do not fit into the personal bank are refused here as well, and always the whole stack moves. Dropping an item on a different one is refused instead of swapped.
- **Left out:** a second bank of the client for all regions of the original. One server has no use for it.
- **Safety:** the server asks for the account, never for a character in the message. Only at a warehouse keeper, bag and storage are saved in one step. Two characters of an account who play at the same time see each other's changes, and only one of them gets an item both take. The contents stay when a character is deleted.

Public sources name only the personal bank with its extensions ([Biligame wiki](https://wiki.biligame.com/gjqtwiki/背包扩容)) and say that clothes of an account are shared ([17173, June 2021](https://news.17173.com/content/06252021/163755652.shtml)). Nothing was found about this storage itself. Self-test only.

## Sets of equipment

A character has six sets, one of them is worn. The menu beside a worn piece has a check mark for each set. With it the piece belongs to that set as well: it stays where it is and comes along when the player changes to the other set, also out of the bag. What the other set had in that place goes into the bag. The client needs property 417 for this menu, `{[set] = {[place] = number of the item}}`. How many of a kind may be worn at once is only checked by the client.

## What is saved where

Items, money and names of sets have tables of their own. The order of the sets, pieces in several sets, the values of the last meal, locks and which of the waiting items are bound have none: `Bag.Rest` puts them into the settings of the character (key `bag`), which are saved as a whole. `Game.Store` does so whenever the bag is stored and something of it has changed.

## Items that rest

Each usable item has a pause of its own (`cd`) and can start shared ones (`pub_cd`), in which all items and skills of a kind rest together. The server refuses an item that still rests and tells the client the end. Pauses last over a change of the map and end with the server. Kinds of pauses from 2 on count uses by the day or the week, those are open.


[Client checks](../CLIENT-TESTS.md) · [Wire reference](../04-Protocol/Inventory.md)
