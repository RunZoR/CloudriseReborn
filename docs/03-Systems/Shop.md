---
id: SYS-SHOP
type: system
implementation: partial
reviewed_at: 2026-12-30
source_digest: ecea4bfda002cb1db9e2678b350b080f711fc80c6d8f1e1b0f71591ba75d6a78
review_interval_days: 30
sources: [server/Mall.cs, server/Game.Mall.cs, server/Wallet.cs, server/ShopAdmin.cs, server/ShopSettings.cs, server/ShopArt.cs, server/Banners.cs]
tests: [W03, W04, W05]
---
# Shop

Wallet shares coins, clothing and mounts across an account. Worn outfits and favorites are character-specific. Operator data/shop.json can reload prices live. Settings in data/shop-settings.json override server configuration. Starting balance affects new accounts only. Banner positions default to off. A purchase locks the account wallet and saves payment and unlocks together. A stale price or unavailable item triggers a refreshed catalog. Shop management runs on loopback with a private key, normally game port + 200. Never publish admin URLs. Check banner refresh after restart. Gifts, coupons, bound currency and extra accessory slots remain incomplete.

[Client checks](../CLIENT-TESTS.md) · [Wire reference](../04-Protocol/Shop.md)
