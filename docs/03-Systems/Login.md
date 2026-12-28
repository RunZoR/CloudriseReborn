---
id: SYS-LOGIN
type: system
implementation: partial
reviewed_at: 2026-12-28
source_digest: 09e83ff4be7dd5bc63e32bc283266e564d904bbd7a57ea2520c0fc151366f906
review_interval_days: 30
sources: [server/Accounts.cs, server/LoginServer.cs, server/Limits.cs, server/Game.Characters.cs, server/Game.Rules.cs, server/ServerStatus.cs]
tests: [N01, N02, N03, N04, W06]
---
# Login

Passwords and tickets follow server mode. A password change invalidates outstanding tickets. Preserve the final administrator. Normalize names using NFC, case and edge whitespace. Existing duplicate names remain playable. Check ordinary accounts because administrators may bypass uncertain rules. See [hosting](../HOSTING.md).

[Client checks](../CLIENT-TESTS.md) · [Wire reference](../04-Protocol/Login.md)
