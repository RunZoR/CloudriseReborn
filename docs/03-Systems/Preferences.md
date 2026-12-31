---
id: SYS-PREFERENCES
type: system
implementation: partial
reviewed_at: 2026-12-31
source_digest: 0f024c5dd9a50cdd943148e8a9c10189571a9b03377c91c7a5a54a873a6f056c
review_interval_days: 30
sources: [server/PlayerPreferences.cs, server/Game.Preferences.cs, server/Combat.cs, server/Portraits.cs, server/Game.Portraits.cs, server/Content.Portraits.cs, server/Honors.cs, server/Game.Honors.cs]
tests: [K05, K06, W05, T39]
---
# Preferences

Store chat, HUD, settings, bars, both sets of own keys, holding and targeting per skill group and names of configurations per character. Game, chat and HUD settings require plain values, at most 3000 visited values, nesting depth at most seven and packed size at most 16384 bytes. The separate item bar accepts a MessagePack container prefix and a length of 1–4096 bytes for binary input or characters for string input. It is stored without interpreting its contents. Check the server log for rejected settings. Each mastery has five configurations. A new configuration begins as a copy. Inspect mouse assignments and separate item bars after a restart.

[Client checks](../CLIENT-TESTS.md) · [Wire reference](../04-Protocol/Preferences.md)

## Portraits and frames

The portrait window combines an avatar image and a frame. The 2.1 client tables provide starter images by vocation and body, the default frame, portrait restrictions and items that grant images or frames through `Effect_portrait`. The export maps 280 vouchers to 268 portraits and frames. The exported quest reward lists include six vouchers and 17 merchant catalogs carry 32 distinct vouchers. Merchants keep their usual price, currency and reputation rules. Unlocks belong to the account, while the visible choice belongs to the character. A duplicate or incompatible voucher stays in the bag.

The right-click route on the character icon and the original quest and vendor sources are described by [players on Reddit](https://www.reddit.com/r/SwordsOfLegends/comments/ovsvsm). The [avatar and frame guide](https://fayiette.com/guides/solo-avatar/) also describes account-wide use on one realm with class restrictions. The [Underworld guide](https://archive.cubinskyi.club/solo/swords-of-legends-online-underworld-guide) lists merchant avatars and frames. These are historical references. Exact prices here follow the existing merchant estimates.

The server enables the client switches for choosing and adding portraits on world entry because the original activation conditions are unknown. Characters are neutral while [faction membership](../05-Development/Tasks/CMP-001.md) is pending, so the two faction-specific quest vouchers require that system. Other routes tied to unsupported activities may still be missing. The client script module `head_icon` renders overhead effects for quests and markers. Collectible avatars and frames use the portrait table and protocol for both slots.

The branch of pull request 7 kept portraits per character under `honors` in the settings. On entering they move to the account (`MovePortraits`), and the shown one stays, even if it was free there and has no source here.

The server self-test covers this move, a merchant purchase, both voucher types, a locked choice, switching back, updates to another peer, reconnect and database persistence. [T39](../CLIENT-TESTS.md) still needs two real clients.
