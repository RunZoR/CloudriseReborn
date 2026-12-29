---
id: SYS-AUCTION
type: system
implementation: partial
reviewed_at: 2026-12-29
source_digest: 5eda9c84014d00d786fcbe0cb365fa961470cb35986f0b41f672b45a53b39b46
review_interval_days: 30
sources: [server/AuctionHouse.cs, server/Game.Auction.cs, server/Goods.cs]
tests: [S03]
---
# Auction

Items and proceeds arrive by mail. Active seller and highest bidder characters cannot be deleted. Increment at least one silver. Bids at or above buyout trigger a sale at the buyout price. Buy Now compares the displayed price and refuses a mismatch. Late bids extend the remaining time to at least auction.extendMinutes (default 10). A sale returns the deposit plus proceeds after tax. Withdrawal and unsold expiry forfeit the deposit. Auction mail uses auction.letterDays (default 365). Search scans listings. Time cards are unsupported.

[Client checks](../CLIENT-TESTS.md) · [Wire reference](../04-Protocol/Auction.md)
