---
id: SYS-FRIENDS
type: system
implementation: partial
reviewed_at: 2026-12-29
source_digest: 2630d8e454ae1510c50f5521eb83b0036cf5c62676c9c2a09e824cd4afdd8987
review_interval_days: 30
sources: [server/Friends.cs, server/Game.Friends.cs]
tests: [S01]
---
# Friends

Offers survive logout. Ignore blocks chat, whispers, trade, invites, finger guess and friend requests. Removing a friend is mutual. Limits of 200 each come from client data. Pending limit 50, 30 days and 20 search hits are local choices. Notes, groups, mood, mentoring and private friend chat remain open.

[Client checks](../CLIENT-TESTS.md) · [Wire reference](../04-Protocol/Friends.md)
