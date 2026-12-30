---
id: SYS-MAIL
type: system
implementation: partial
reviewed_at: 2026-12-30
source_digest: 7706fbc438f92c9e4b42cb0b2da6bde80e44ed507315a4eca411b358d979aee8
review_interval_days: 30
sources: [server/Mail.cs, server/Game.Mail.cs]
tests: [S02]
---
# Mail

Send offline with up to eight attachments. Read anywhere, mutate near a courier. Transfers commit with the bag and repeated clicks cannot duplicate rewards. Player inbox cap 100. At 30 days return once then expire. Player send limits use a rolling 24-hour window of 30 letters per account, held in memory until restart. System letters do not count toward the player inbox cap. A COD letter needs an attachment. Payment renews its 30-day claim period and sends the proceeds by separate letter. Guild members sharing the free-mail ability pay no postage. Check COD and full bags.

[Client checks](../CLIENT-TESTS.md) · [Wire reference](../04-Protocol/Mail.md)
