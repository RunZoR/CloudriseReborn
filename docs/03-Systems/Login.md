---
id: SYS-LOGIN
type: system
implementation: partial
reviewed_at: 2026-12-28
source_digest: 0207e88a1c3ee0c31b6af78afabd409115b3f84a1040b95c1cc5d1a77cf78f9a
review_interval_days: 30
sources: [server/Accounts.cs, server/LoginServer.cs, server/Limits.cs, server/Game.Characters.cs, server/Game.Rules.cs, server/ServerStatus.cs]
tests: [N01, N02, N03, N04, W06]
---
# Login

Passwords and tickets follow server mode. A password change invalidates outstanding tickets. Preserve the final administrator. Normalize names using NFC, case and edge whitespace. Existing duplicate names remain playable. Check ordinary accounts because administrators may bypass uncertain rules. See [hosting](../HOSTING.md).

[Client checks](../CLIENT-TESTS.md) · [Wire reference](../04-Protocol/Login.md)
