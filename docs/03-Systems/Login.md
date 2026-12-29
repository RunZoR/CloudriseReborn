---
id: SYS-LOGIN
type: system
implementation: partial
reviewed_at: 2026-12-29
source_digest: ffd947dc67b7ccda7306b828c17f7a410cd46863c4f1f4d289cc5d6392c581bb
review_interval_days: 30
sources: [server/Accounts.cs, server/LoginServer.cs, server/Limits.cs, server/Game.Characters.cs, server/Game.Commands.cs, server/Game.Rules.cs, server/ServerStatus.cs]
tests: [N01, N02, N03, N04, W06]
---
# Login

Passwords and tickets follow server mode. A password change invalidates outstanding tickets. Preserve the final administrator. Normalize names using NFC, case and edge whitespace. Existing duplicate names remain playable. Check ordinary accounts because administrators may bypass uncertain rules. See [hosting](../HOSTING.md).

Administrator chat role changes use the same persistent account roles as the command line. The role transaction rechecks the caller and preserves the last active administrator. See [the admin commands](../COMMANDS.md#becoming-an-administrator).

[Client checks](../CLIENT-TESTS.md) · [Wire reference](../04-Protocol/Login.md)
