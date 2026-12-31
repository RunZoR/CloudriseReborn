---
id: SYS-LOGIN
type: system
implementation: partial
reviewed_at: 2026-12-31
source_digest: 551c9976fa567e6d5866b3f88e3f1b251613a62337ca14279c44e2a135324944
review_interval_days: 30
sources: [server/Connection.cs, server/Accounts.cs, server/LoginServer.cs, server/Limits.cs, server/Game.Characters.cs, server/Game.Commands.cs, server/Game.Rules.cs, server/ServerStatus.cs]
tests: [N01, N02, N03, N04, N05, N06, W06]
---
# Login

Passwords and tickets follow server mode. A password change invalidates outstanding tickets. Preserve the final administrator. Normalize names using NFC, case and edge whitespace. Existing duplicate names remain playable. Check ordinary accounts because administrators may bypass uncertain rules. See [hosting](../HOSTING.md).

Administrator chat role changes use the same persistent account roles as the command line. The role transaction rechecks the caller and preserves the last active administrator. See [the admin commands](../COMMANDS.md#becoming-an-administrator).

A second sign-in with the same character, `!kick`, `!ban` and quitting the game close the connection with a reason the client can show. The character is saved and nothing the client still sends counts. The server then waits up to two seconds for the reason to arrive. Every refused creation of a character is answered. See [reasons and refusals](../04-Protocol/Login.md#closing-with-a-reason).

[Client checks](../CLIENT-TESTS.md) · [Wire reference](../04-Protocol/Login.md)
