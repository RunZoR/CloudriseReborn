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

[Client checks](../CLIENT-TESTS.md) · [Wire reference](../04-Protocol/Shop.md)
