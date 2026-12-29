---
id: SYS-VENDORS
type: system
implementation: partial
reviewed_at: 2026-12-29
source_digest: d626d183a7cab58246c80c1f8a3e05fd5a52b7adb1f55199d8f2c81efdeb74fc
review_interval_days: 30
sources: [server/Shops.cs, server/Game.Shops.cs]
tests: [B05, W02]
---
# Vendors

Map 14 trading, selling and repurchasing were observed. Buyback is session-only. NPC to shop assignments are inferred. Reputation, event and arena currencies need further work.

[Client checks](../CLIENT-TESTS.md) · [Wire reference](../04-Protocol/Vendors.md)
