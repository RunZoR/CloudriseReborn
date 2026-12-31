---
id: SYS-TRADING
type: system
implementation: partial
reviewed_at: 2026-12-31
source_digest: 8c725cedf22815d0ce65c3d62252d458a8e9a966fa2aa6f5de8c053223f7aa73
review_interval_days: 30
sources: [server/Trades.cs, server/Game.Trade.cs, server/SelfTest.Trade.cs]
tests: [S06]
---
# Trading

Each side may offer six item slots. Two clients lock, unlock, relock and confirm. Request within 10 m, expire after 30 seconds, cancel beyond 20 m. Clear reservations on disconnect, distance and map changes. Confirm item and silver conservation on both sides.

[Client checks](../CLIENT-TESTS.md) · [Wire reference](../04-Protocol/Trading.md)
