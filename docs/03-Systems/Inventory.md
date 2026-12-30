---
id: SYS-INVENTORY
type: system
implementation: partial
reviewed_at: 2026-12-29
source_digest: 15f5ab824847acc5dcf3b6ace15600cbb17ef1926a26c5c08eff1a75631ba21f
review_interval_days: 30
sources: [server/Items.cs, server/Game.Items.cs, server/Equips.cs, server/SharedBank.cs, server/Game.SharedBank.cs]
tests: [B06, W05, T33]
---
# Inventory

Bag, personal bank, equipment sets and extensions persist. Trade offers reserve items in place. Validate source UID, quantity, binding and capacity. Health potions require combat. Attribute conversion is approximate and equipment above level 315 lacks client stats.

## Shared storage

All characters of an account share a storage of 16 slots beside their own. The warehouse keeper asks which of the two to open. Whoever clicks the keeper again within ten seconds without an answer gets the own one.

- **From the client:** the window, 16 slots, the messages, and that nothing bound goes in. Surplus slots can only be emptied.
- **Our own choice:** the question at the keeper. The client does not say who opened this storage. Items that do not fit into the personal bank are refused here as well, and always the whole stack moves. Dropping an item on a different one is refused instead of swapped.
- **Left out:** a second bank of the client for all regions of the original. One server has no use for it.
- **Safety:** the server asks for the account, never for a character in the message. Only at a warehouse keeper, bag and storage are saved in one step. Two characters of an account who play at the same time see each other's changes, and only one of them gets an item both take. The contents stay when a character is deleted.

Public sources name only the personal bank with its extensions ([Biligame wiki](https://wiki.biligame.com/gjqtwiki/背包扩容)) and say that clothes of an account are shared ([17173, June 2021](https://news.17173.com/content/06252021/163755652.shtml)). Nothing was found about this storage itself. Self-test only.

[Client checks](../CLIENT-TESTS.md) · [Wire reference](../04-Protocol/Inventory.md)
