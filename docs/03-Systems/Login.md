---
id: SYS-LOGIN
type: system
implementation: partial
reviewed_at: 2026-12-31
source_digest: b90b4ea35263c97c3c333b0cb230505ee7e35df834bae458cc3946fbba7e8e8c
review_interval_days: 30
sources: [server/Connection.cs, server/Accounts.cs, server/Moderation.cs, server/Game.Moderation.cs, server/LoginServer.cs, server/Limits.cs, server/Game.Characters.cs, server/Game.Commands.cs, server/Game.Rules.cs, server/ServerStatus.cs]
tests: [N01, N02, N03, N04, N05, N06, W06, T62, T63]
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

## Load tests

[OPS-001](../05-Development/Tasks/OPS-001.md) requires owner approval for each run. Use a separate checkout with its own data and content. Run `dotnet run -c Release --project server -- --selftest load-50-spread` there. The last two fields accept 50, 100, 200 or 300 and spread or dense. The test creates a fresh temporary database and an ephemeral loopback listener. It never connects to a running server. The temporary directory is printed and retained. Keep logs private.

On 2027-01-01, export 147, five groups of ten on one map ran for 1800.7 seconds after entry. Pairs moved, traded one silver and duelled using a basic attack. Local administrator bots received 100 test silver each and had level-based skill gating off. The initial attempt without silver stopped early and is excluded.

- 89,400 replies, 745 trades, 250 duel starts, 17,903 combat results between partners, no lost connections or reported server faults.
- Median 0.48 ms, p95 1.26 ms, p99 11.69 ms, maximum 1707.28 ms. Each sample covers one bot's work through the time sync reply, including draining earlier messages. A slow bot delays the next round for everyone. The cause of the longest delay is unknown.
- Average 0.132 CPU cores and peak sampled working set 865 MiB for server and bots combined. At most ten pending database entries sampled after rounds, excluding writes already in progress. Sampling about once per second can miss peaks.

This measures neither internet latency nor login capacity. The dense layout, larger populations and real clients remain unverified. Keep the existing limit until the remaining T62 runs establish a capacity.
