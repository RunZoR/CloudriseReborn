---
id: SYS-LOGIN
type: system
implementation: partial
reviewed_at: 2026-12-29
source_digest: df05707eb3cf270099ef3d2e4c560643a6067adcec7cf617c4cf27130abe9332
review_interval_days: 30
sources: [server/Accounts.cs, server/LoginServer.cs, server/Limits.cs, server/Game.Characters.cs, server/Game.Rules.cs, server/ServerStatus.cs]
tests: [N01, N02, N03, N04, W06]
---
# Login

Passwords and tickets follow server mode. A password change invalidates outstanding tickets. Preserve the final administrator. Normalize names using NFC, case and edge whitespace. Existing duplicate names remain playable. Check ordinary accounts because administrators may bypass uncertain rules. See [hosting](../HOSTING.md).

[Client checks](../CLIENT-TESTS.md) · [Wire reference](../04-Protocol/Login.md)
