---
id: SYS-LOGIN
type: system
implementation: partial
reviewed_at: 2026-12-31
source_digest: c557c5b98fe547a282c985df70e50c5f8d02f73f5ab5f53de282bcf7a88e9d5c
review_interval_days: 30
sources: [server/Connection.cs, server/Accounts.cs, server/Moderation.cs, server/Game.Moderation.cs, server/LoginServer.cs, server/Limits.cs, server/Game.Characters.cs, server/Game.Commands.cs, server/Game.Rules.cs, server/ServerStatus.cs]
tests: [N01, N02, N03, N04, N05, N06, W06, T63]
---
# Login

Passwords and tickets follow server mode. A password change invalidates outstanding tickets. Preserve the final administrator. Normalize names using NFC, case and edge whitespace. Existing duplicate names remain playable. Check ordinary accounts because administrators may bypass uncertain rules. See [hosting](../HOSTING.md).

Administrator chat role changes use the same persistent account roles as the command line. The role transaction rechecks the caller and preserves the last active administrator. See [the admin commands](../COMMANDS.md#becoming-an-administrator).

A second sign-in with the same character, `!kick`, `!ban` and quitting the game close the connection with a reason the client can show. The character is saved and nothing the client still sends counts. The server then waits up to two seconds for the reason to arrive. Every refused creation of a character is answered. See [reasons and refusals](../04-Protocol/Login.md#closing-with-a-reason).

## Reports and mutes

The client offers "report player" in the menu of a name, in the chat line and in some result windows, with six fixed reasons and one with a text of 5 to 40 characters. The server takes the name and account of the reported character from its own records. Only the text comes from the client, so it proves nothing. The reporter gets an answer in the chat, administrators in the game a line with the number. `!reports` lists, shows and closes them.

Our own rules, not taken from the original: reports are deleted after 90 days (the owner's decision of 2026-12-31), closed or not. An account can send 20 in 24 hours, and the same one only once in that time. Nobody can report a character of the own account. Reports never appear in `server.log`. Copies of the database in `data/backup` can hold them longer, until those are replaced.

`!mute` stops every chat channel of an account for a time, whispers included. It survives a new login and a restart. The client has its own text for it, with the time left. Administrators cannot be muted. Letters, the texts of advertised groups and guilds are not covered.

No public source on the reports or mutes of this game was found on 2026-12-31. How the original handled them stays open. Everything here is covered by the self-test only.

[Client checks](../CLIENT-TESTS.md) · [Wire reference](../04-Protocol/Login.md)
