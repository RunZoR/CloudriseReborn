---
id: SYS-SHOP
type: system
implementation: partial
reviewed_at: 2026-12-31
source_digest: 71bfc2d6a2f7b4975a1b81ddf7c31c63afa9f60e966819e97b2961debfcd0299
review_interval_days: 30
sources: [server/Mall.cs, server/Game.Mall.cs, server/Wallet.cs, server/ShopAdmin.cs, server/ShopSettings.cs, server/ShopArt.cs, server/Banners.cs]
tests: [W03, W04, W05]
---
# Shop

Wallet shares coins, clothing and mounts across an account. Worn outfits and favorites are character-specific. Operator data/shop.json can reload prices live. Settings in data/shop-settings.json override server configuration. Starting balance affects new accounts only. Banner positions default to off. A purchase locks the account wallet and saves payment and unlocks together. Every order ends with message 667, which unlocks the window for the next purchase. A stale price or unavailable item triggers a refreshed catalog. Shop management runs on loopback with a private key, normally game port + 200. Never publish admin URLs. Check banner refresh after restart. Gifts, coupons, bound currency and extra accessory slots remain incomplete.

## Dyeing

**Not built, because the client of this version has no way to colour clothing** ([DYE-001](../05-Development/Tasks/DYE-001.md), read on 2027-01-01, not seen in any client):

- Among its windows, message names and script names nothing chooses, previews or applies a colour of clothing. The only pigment window [makes pigments](Cooking.md#pigments).
- The looks of the wardrobe (`exteriors`) name no colour and no dyeable part. Nothing in the client's tables asks for a pigment item.
- Dyeing in the Chinese original came with the expansion of April 2022 as 天衣织造, free choice of colours on two new outfits of the shop ([announcement](https://ol.gamersky.com/news/202204/1472880.shtml)). It names no pigments and no cost. This client has both outfits (looks 3519 to 3524 among them), but only as ordinary looks in one colour.

No source was found saying that the Western version ever offered dyeing. Searches in English and Chinese on 2027-01-01 found nothing about pigments either.

[Client checks](../CLIENT-TESTS.md) · [Wire reference](../04-Protocol/Shop.md)
