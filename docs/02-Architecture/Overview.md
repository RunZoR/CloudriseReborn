# Server architecture

[Dashboard](../00-Home/Dashboard.md) · [Decisions](../08-Decisions/Decisions.md) · [Protocol](../PROTOCOL.md)

## Startup and trust boundaries

launcher.cmd opens the PowerShell/XAML UI. start.cmd and start.ps1 get the server through get-server.ps1 (as delivered, built, or from the newest release), locate the game and query server-status.ps1. Program and Config own effective mode. Compare --start-info with --status for an existing process. login.ps1 obtains a ticket from LoginServer and Accounts. start-client.ps1 connects to the local game endpoint. Internet players use tunnel.ps1. See [setup](../SETUP.md) and [hosting](../HOSTING.md).

Connection, Crypto, Oodle and Pickle handle transport. Game dispatches frames to Game.* partials. Game.Rules, Limits, account permissions and handler-specific checks protect state. Check ordinary users separately. Never infer identity from a proxy source address. Game.Commands maps to [commands](../COMMANDS.md). ShopAdmin and ShopArt serve server/shopadmin through a separate loopback listener. shop.cmd can run it independently.

## Message routing and ownership

Game.HandleNative serializes native frames through the connection gate, trying WorldFrame before FightFrame. Script traffic follows a different path in Game.cs. Trade handling and chat commands run before the ordinary gate because they can affect another player. Selected expensive requests from ordinary password users wait for the work budget. Dispatch stops at the first matching handler. GestureMessage precedes MountMessage because both accept 85.

When a packet appears to have no effect, check the direction, frame type, handler order, in-world state and role before adding a handler. A recognized request may intentionally do nothing. Check Game.Windows.Buttons for 467, then the matching system page. Only unknown messages reach the generic unanswered-message log.

## Startup diagnostics

The server publishes a process-specific status record in the selected data directory. The starter uses this to detect a running instance. The address in ServerStatus is for the local starter and can read 127.0.0.1 even when Config.ListenOn uses all interfaces. Check the mode separately.

Content.Prepare compares the export version and installed index length and UTC write time against the source marker. Without an installed client, Content.IsReady checks only the version prefix of that marker. A matching marker alone cannot prove every catalog is intact. Transfer the complete generated directory together and keep it outside version control.

## Game pack

`--make-pack FILE` (pack.cmd) writes one ZIP from the installed game for servers without it, `--pack FILE` or the variable CLOUDRISE_PACK uses it, `--check-pack FILE` reads it once and compares every checksum. ClientArchive opens either the folder or the pack, so Content.Export is the same for both and both leave the same files and marker. Only Windows can make a pack, because the archive needs the Oodle DLL of the game. The pack holds unpacked files under Brotli and the program of the game for the skill programs.

GamePack.Large lists the kinds of files left out: pictures, films, sound, models, movements and fonts. All others go in, whether they are read today or not. An export that asks for a file the game has and the pack lacks fails at the end with its name, because many readers would otherwise quietly go on without it. When a new export reads such a kind, remove it from the list and tell owners to make the pack again. The export takes at least 3 to 4 GB of heap. A container on a home server peaked at 5.63 GB in total and took about 2 minutes. The time limit for exact heights only applies to the installed game, where the start script waits. The pack contains client data and never goes into Git, a download or an image.

## World and persistence

ClientFolder → ClientTables and Lzma → Content and Ground → local data/content → Travel, Areas, Quests, Combat and feature catalogs. On export changes increment Content.Version. Check the source marker and actual binary separately. See [tools](../TOOLS.md).

Game.World and World publish actors and properties. Fight coordinates actions, enemies, mounts, gestures and sprint. Instances maps logical places to private scenes. Use [systems](../00-Home/Dashboard.md) to find owners and corresponding protocol tables. Bot and SelfTest.* simulate peers without a client.

Game mutations → IStorage in Storage.cs → Database worker → SQLite. OldSaves imports legacy state. SafeFile protects file writes. Couple inventory changes with claims, mail, bank, auction or trade updates in one transaction. See [schema and recovery](../DATABASE.md).
