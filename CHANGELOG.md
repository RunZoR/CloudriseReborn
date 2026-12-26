# Changelog

Neueste Einträge oben. „Bestätigt“ heißt: am echten Client gesehen.

## Unveröffentlicht

- New: **Skill choices, glyphs and ways of fighting.** Pick your skills and glyphs in the skill book and switch between the two ways of fighting of your class.
  Also the five configurations and skills for the mouse buttons. Everything is saved for each character. In the game client a bard switched the way of fighting, chose skills and put in glyphs; the configurations are tested with the self-test only.
  Skills stay at level 1, passive skills and glyphs do not change the damage yet, and seven glyph points for everybody are our own rule. The game data is read once more on the next start.
- Fixed: **Start after an update.** The server starts even if Windows does not let it replace the note about the game data.
  The note in `data/content` now has a name of its own for each version instead of `source.txt`.
- New: **Cooking at a kitchen.** Combine ingredients and fuel at a kitchen to make dishes.
  The server checks the ingredients and bag space before cooking and again when it finishes.
  The vegetable stew worked in the game client. The self-test also waits for the friendship fixtures to be written and accepts rare gathering drops.
- New: **Loot rolls and leader assignment.** Groups can roll "need or greed" for good finds, or the leader hands them out.
  The leader picks the mode and the quality in the group window; with everybody for themselves nothing changes. Who does not answer in time passes,
  and an unassigned find goes to somebody who can use it. `rollSeconds` and `assignSeconds` in `data/loot.json` set the times. Read from the client's scripts, tested with the self-test only.
- New: **Guild levels and abilities.** Guilds gain experience and guild tokens, and buy abilities with them.
  Levels, prices and tasks come from the game's own tables. Working: more members (up to 200 with all of them), more bank pages, more experience from enemies, free letters between members, more from gathering, a shorter wait for reviving on the spot and cheaper repairs. Abilities without an effect on this server cannot be bought. Members can recommend weekly abilities.
  `guild` in `server.json` sets how fast guilds grow. Database version 13, backed up before the update. The game data is read once more on the next start. Administrators try it with `!guild exp` and `!guild tokens`. Read from the client's scripts, tested with the self-test only.
- New: **Guild tasks.** Signing in, finished quests and new members bring the guild experience and tokens every week.
  A new week begins on Thursday at 6:00. Tasks for dungeons, arenas and the like do not count yet. Tested with the self-test only.
- New: **Guild bank.** Members share items in a chest, and the leader decides which rank may store and take them.
  60 slots a page, further pages come with guild abilities. The chest stands near the merchants. Bound items cannot go in, and a guild can only be disbanded when its bank is empty. Tested with several test players at once, not yet in the game.
- New: **Dungeons.** Enter 22 dungeons through their portals in the world; every group gets a dungeon of its own.
  Talk to the portal, choose a difficulty and enter, alone or with a group as the game asks for. A portal inside leads on once the boss next to it is defeated.
  `!leave`, the portal at the beginning, travel points and the window after a defeat lead out. Logging out, a lost connection or a restart put you in front of the entrance.
  The leader resets a dungeon that everybody has left. Whoever leaves the group is brought out after a minute, an empty dungeon stays for 10 minutes (`dungeons` in `server.json`).
  Administrators have `!dungeon`. Bosses still fight like ordinary enemies, and arrival points are our own choice. The game data is read once more on the next start. Tested with the self-test only.
- New: **Strengthen and enchant equipment.** Use materials and silver to make weapons and armour stronger, or put an enchantment on them.
  Prices, materials, limits and bonuses are the ones the game shows. Upgraded pieces are bound and keep everything in letters, auctions and trades. The chance to succeed (100 %) and the binding can be changed under `gear` in `server.json`.
  Administrators try it with `!kit`. Database version 12 (three new columns for items), backed up before the update. The game data is read once more on the next start. Read from the client's scripts, tested with the self-test only. Gems, refining and appraising are still missing.
- New: **Wear and repair.** Being defeated by an enemy wears out your equipment, and merchants repair it for silver.
  5 % for each defeat, a rule of this server (`gear.wearOnDeath`). At 0 % a piece gives no more stats until it is repaired. "Unstuck" costs nothing. The repair price is the one the game shows. Administrators try it with `!wear`. Tested with the self-test only.
- Improved: **Playing together.** You see whom other players and enemies are targeting, and jumps and charged skills of other players end properly.
  The place after a jump is told once more, so nobody stays hanging where a jump ended. Players who come into sight later learn the targets as well. Read from the client's program and scripts, tested with the self-test only.
- New: **Healing numbers.** Healing skills show how much they restore, for everybody in sight.
  Only what was really missing counts. Potions and natural recovery show no number. Tested with the self-test only.
- Improved: **Levels of friends and guild members.** A new level appears in both lists at once.
  Before, it took a map change. Tested with the self-test only.
- New: **Professions.** Gather raw goods, learn recipes and craft at a crafting table.
  Clothing, talismans, medicine, dyes, gems and the recipes of the cooking group, with materials, prices and levels from the game's own tables. Gathering spots are on eleven maps, among them the start map of the fox mages; a crafting table and recipe teachers stand near the travel point of every map.
  Where they stand, how long gathering takes, how much it gives and when a spot is ready again are server rules (`crafting` in `server.json`). Database version 11 (`character_recipes`, `character_materials`), backed up before the update. The game data is read once more on the next start. Administrators test with `!learn` and `!material`. Tested with the self-test only.
- New: **Guilds.** Talk to a guild administrator to found a guild with its own ranks, guild chat, notice and member list.
  A guild administrator stands near the travel point of every map. Founding needs level 15 and 10000 silver, joining needs level 10, and there is room for 50 members.
  Invite players who are online or accept applications, also from players who are offline. The leader names the ranks, chooses their rights and can hand the guild to a deputy.
  Ignored players cannot invite you. The leader ends the guild with `!guild disband NAME` and cannot be deleted before. Database version 10 (`guilds`, `guild_ranks`, `guild_members`, `guild_applications`), backed up before the update.
  The game data is read once more on the next start. Guild levels, bank, tasks and land are still missing. Read from the client's scripts, tested with the self-test only.
- New: **Auction house.** Sell items to other players and bid or buy at the auctioneer; purchases and earnings arrive by mail.
  Listings of 12, 24 or 48 hours with deposit and tax as the game shows them, bids, buyout, cancel, search. Works while the seller or bidder is offline.
  Tested with the self-test only, not yet seen in the game.
- New: **Mail.** Talk to a mail carrier to send letters with items and silver, also to players who are offline.
  A mail carrier stands near the travel point of every map. You can ask for payment on delivery, send letters back and delete them. Postage is 30 silver per letter or per item in it, up to 8 items, 30 letters a day per account.
  What nobody takes within 30 days goes back to the sender. Ignored players cannot write to you. Items and money are saved in one step with the letter. Database version 8 (`letters`, `letter_items`), backed up before the update.
  The game data is read once more on the next start. Administrators send items with `!gift`. Read from the client's scripts, tested with the self-test only.
- Improved: **Quest NPCs and enemies.** Many NPCs stand in better places now, and over 100 more quests can be played.
  Places missing from the cutscenes now come from where the player stands in the talk scene, from camera positions or from the named
  area the client files an NPC under. Enemies a cutscene shows stand there; others move into their named area if it is close to the quest.
  Start maps and map 2 keep their enemies. Every place records its source. Tested with the self-test only.
- New: **Loot from enemies.** Bosses can drop items the game itself lists for them, and other enemies sometimes leave a healing potion.
  A group gets one roll per enemy, one member receives the find and the others are told. With a full bag the loot waits, at most 20 stacks. Chances and amounts are server rules in the new data/loot.json, rates.drops still applies. The game data is read once more on the next start. Tested with the self-test only.
- New: **Friends and ignore list.** Find players, become friends, see who is online and block messages, invitations and trades from people you ignore.
  Requests also reach players who are offline and wait there for up to 30 days. At most 200 friends and 200 ignored players. Database version 7 (`character_contacts`), backed up before the update. Read from the client's scripts, tested with the self-test only. Notes, friend groups and mood texts are still missing.
- New: **Choose how to revive.** When you fall, stand up on the spot or return to the travel point of the map.
  On the spot works once every three minutes. Without a choice you return to the travel point after one minute (it was five seconds). Also after "Unstuck". Tested with the self-test only.
- New: **Gestures.** Use 29 gestures from the Emotion page of the Skills window, and players nearby can see them.
  Laughing, sitting, dancing and more. Gestures that have to be unlocked and those whose server part is unknown stay off. The game data is read once more on the next start. Tested with the self-test only.
- New: **Rock-paper-scissors.** Select another player, pick the gesture and play a round together.
  Both have to stand within 10 metres. Walking away takes the invitation back. Tested with the self-test only.
- Improved: **Window buttons.** More buttons in the game windows can now be made to work, one after the other.
  They share message 467. The server only answers functions on its own list, checks the values and logs the rest ("Window button … is not answered yet").
- New: **Saved settings and quickbars.** Your interface settings, chat tabs and quickbar layout follow your character when you log in again.
  Existing characters keep the default layout until they make changes. The database backs itself up before the update. Loading after a restart was seen in the game (map 3006), dragging skills onto the bar is only covered by the self-test.
- Fixed: **Taking off with the space bar.** On flying mounts the space bar should now lift you up instead of ending in an error message.
  The client leaves the results of its buff scripts to the server. It now sends free movement (234), gravity (1330) and the jump and dodge switches (976 to 979, 981) while riding. Read from the scripts and the machine code, tested with the self-test only.
- Improved: **Shop management comes with the server.** The server window and the launcher now show its link.
  It starts and stops with the server and only listens on 127.0.0.1. Off with "shopPage": false in server.json. A service whose output goes into a log prints no link. Tested with the self-test and a local server.
- Improved: **English commit messages.** New changes are easier to follow in the Git history.
- New: **Stuck recovery.** Use the system menu to recover when your character gets stuck.
  Confirming the option knocks out the character and revives it after five seconds at the map's return point. Verified in the game on map 3006 and with the self-test.
- Fixed: **Music after the cliff video.** The area music should keep playing when you arrive at the top.
  Only message 772 is sent, the own actor stays (`LiftTo`). Read from the client scripts, tested with the self-test only.
- Fixed: **Flying.** Flying mounts should now take off on maps that allow it.
  The server never told the client to run the scripts of a buff (seventh value of message 567, `run_script_on_client` in the table `buff`), and flying happens in such a script (1090064). It now sends the value of the table for every buff, so other effects such as the sprint run their scripts too. Read from the client's scripts, tested with the self-test only.
- New: **Learning to fly.** You learn to fly in the main story, with the quest that gives you your flying sword.
  Quests 4891 or 3978, 4293 and 4288, by class. Characters who have done theirs already can fly at once. `!fly on` allows it without the quest, for administrators. Database version 5 (`may_fly`). Tested with the self-test only.
- Fixed: **Stuck after the cliff video.** You now arrive on open ground and can walk on.
  Arrival moved from the end of the cutscene to a waypoint node (`Travel.Lifts`). Cause assumed from the log, not confirmed in the client.
- Fixed: **Slow fall after sprinting.** A dodge no longer ends your sprint, and other players can now see you dodge.
  The dodge message carries the skill at byte 150, not 165 (`World.Cast`). Tested with the self-test only.
- Fixed: **First quest for every class.** Lyyf, Yifang and Lingying now start on their own first map, and the bow class gets the first quests on map 5.
  New characters appear at their class's birth place from vocation_templ (`travel.json`). The map of the bow class (3007) is gone from the client. A character of these classes without any quest moves there at the next login. Tested with the self-test only.
- New: **Shop settings.** Server owners can open or close the shop and set its coins in the shop management.
  Kept in data/shop-settings.json, counts without a restart. The two advertising areas of the shop front page can be prepared there too (pictures and goods), but are off until their pictures have been seen to work in the game. Tested with the self-test and in the browser.

- Fixed: **Clothes in the character selection.** Your characters now wear their equipment and shop clothes there too.
  Message 228 now has `prop_sys_equips` and the switches for each part, as the client's selection reads them. Read from the client's scripts, tested with the self-test only.
- Improved: **Shop coins and purchases for the whole account.** All your characters now share the shop coins, clothes and mounts.
  Every account gets the starting coins once. What a character wears and its favourite mounts stay its own, and clothes still have to fit body and class.
  Existing coins are combined: the starting coins count once, spending is taken from them first, earned coins stay. Nothing bought is lost. The database is backed up and updated at the next start (version 4). Tested with the self-test and a copy of a real database.
- Fixed: **Shop pictures.** Weapons in the shop window now have their picture instead of "???".
  The cards need another picture name (`qin040a_000`, not `wpn_qin040a_000`), found in the data at export time (`Content.cs`). Items the client has no large picture for are marked "no preview picture" in the shop management and left out of the example list.
- Fixed: **Opening the shop management.** It now starts while the game server is running, and a reload, a bookmark or a second start opens the page again.
- Fixed: **Taking off on flying mounts.** The game no longer answers "not learned" when you stand still on a mount and press Space.
  The client looks for the mount's jump (1000036) and landing (1000040) among the learned skills, `Combat.cs` did not list them. The boost needs no entry. Tested with the self-test only.
- Improved: **One update a day.** Changelog news now arrives here once a day, in the evening.
- Improved: **English launcher.** The start window, its error messages and the server window at the start are now in English.
  Also the start scripts, the login and the account commands. Messages the server writes while people play come separately. Tested with the self-tests and a server on one PC.
- Fixed: **Message about reading the game data.** The server now says why it reads the game data again, for example after an update.
  It already read the data only when needed, but the text always spoke of the first start, and several updates in a row needed new data (`Content.cs`).
- Fixed: **Faster sprint and slow fall.** Sprinting now makes you as fast as it should, which also makes the slow fall possible.
  Sprint, jump, then press Shift in the air. The server gives buff 1090002 (`Fight.Sprint.cs`). Tested with the self-test only.
- New: **Cutscene at the cliff.** In the first quest, the scene with Haocang now starts when you reach the edge, and you can skip it.
  Messages 289 and 303.
- Improved: **English server messages.** The shop management now opens in English, and the server log of the running game and the settings template are English.
  German stays selectable on the shop page. Text changes only, tested with the self-test. Launcher, start scripts and start-up messages follow separately.
- New: **Flying boost.** Double-tap forward or press Shift while flying forward to speed up for a while.
  49 of the 57 flying mounts have it. It uses up energy, which comes back afterwards, and needs a short rest (`Fight.Mounts.cs`). Rules read from the client's scripts, the maximum energy is a guess. Tested with the self-test only.
- Improved: **The cliff in the first quest.** Walk up to the edge and you are taken to Haocang on the platform above.
  The video that belongs there does not play yet.
- New: **Shop management in the browser.** Server owners can browse all items with pictures and decide what the shop sells, at which price and in which month.
  Start with `shop.cmd` or the launcher. It only listens on the own PC, and the running server takes changes over. Tested with the self-test and in the browser.
- Fixed: **Stiff mounts.** Mounts now move when they stand, walk, run and turn.
  All 96 mounts. The server named the wrong set of moves (message 542, `Content.cs`). It also no longer sends the flying speed, which made the client drop the switches for moves in the air.
  Found in the logs of the first test in the real game, where riding on the ground worked.
- New: **One invitation to join.** Hosts copy one line from the launcher, and players paste it to join.
  It holds address, ports and fingerprint (`cloudrise:address:port:login port:fingerprint`). The launcher remembers the last server. The README now starts with the launcher and explains the fingerprint.
- Fixed: **LAN and internet buttons in the launcher.** They no longer do nothing while a local server is running: the launcher says what to do and continues when that server has stopped.
  They were disabled without looking like it. A new account is now preselected when the account has no password yet. Tested with a server on one PC and a stand-in for the game.
- Fixed: **Hairstyles in the world.** Characters with certain hairstyles no longer turn into a black bald head once they enter the game.
  Affected characters do not need to be created again. The server dropped appearance data containing '|' (`World.cs`).
- New: **Mounts.** Use a mount item to unlock it, then ride or fly it from Skills > Mounts.
  Speeds and flying come from the client's data, some maps do not allow flying. Others see you ride. A hit, a combat skill or death ends the ride, a map change does not.
  The shop window has mounts too, hosts add them in `data/shop.json` with `mount` instead of `exterior`. Riding works in the game, flying not yet.
- New: **Sprint and sitting.** Double-tap forward outside of combat to sprint, and your character can now sit down to rest.
  All classes, and a second attempt at the double jump without a dash.
- New: **Slow fall.** While sprinting, press Shift in the air to float down.
  The server switches the move on. Tested with the self-test only.
- New: **Shop window.** Spend shop coins on clothes, hairstyles, pendants and weapon looks. Every character starts with 2000 coins.
  What you buy stays with the character, and others see what you wear. Quests give a few coins, admins can give more with `!coins`. The coins only exist in the game, there is no real money.
  Hosts choose goods, prices, limited offers and rewards in `data/shop.json` and `data/server.json`, or turn the shop off. Mounts are not in the shop yet.
- Improved: **Server log.** It now shows the skills an administrator uses, to find out why the double jump does not work yet.
  With the raw bytes, `Game.Fight.cs`.
- Fixed: **Minimap on multi-level maps.** The minimap now switches to the level you are on, so your arrow should stay in the middle.
  For example on the mountain at the start.
- Accounts used on the server's own PC without a password can no longer be claimed by other players, whatever the spelling. Only the host can give them a password. Please update before hosting for others.
- New: dash (Shift), double jump and triple jump (Space again in the air) for all classes. The server now switches these moves on for your character. Dash and double jump work in the game.
- New: internet mode. Start a server that anyone can join with "Internet eröffnen" in the launcher, `start.cmd -Internet`, or `--internet` on Linux. Login and game are encrypted and passwords are always required. Without this choice the server stays on your own PC. The guide covers ports, firewall, admins, backups and joining: docs/HOSTING.md (English) and docs/HOSTING.de.md (German). Tested with a test player only, not yet with the real game or players from other networks, so start small.
- New: the server runs on Linux without a window and without the game installed. Tested on Ubuntu 24.04.
- Characters and accounts are now stored in an SQLite database (`data/players.db`) that you can open and edit yourself, for example with DB Browser for SQLite. Existing characters and accounts are taken over automatically at the first start, the old files stay as a backup. How to edit it safely: docs/DATABASE.md. Tested with the self-test and in the game.
- Second security review of accounts, login and network code, with stricter limits for guessing passwords, for what a single player can demand of the server, and for what is passed on to other players. If you host for others, please update.
- New admin commands in the chat line: set level, give items and silver, heal, teleport to players or summon them, announce, kick, ban and unban. Type `!help` in the game or read docs/COMMANDS.md.
- New: a start window. Double-click `launcher.cmd` to play on your own PC, open a LAN game or join one, without typing commands. The window is in German for now.

- CloudriseReborn is now public on GitHub, licensed under the AGPL-3.0.
- The project is now licensed under the AGPL-3.0. If you run a modified server for others, you have to share its source code too.

- Our Discord server is set up. New changelog entries are now posted here automatically.

- Der Server heißt jetzt CloudriseReborn: Projekt, EXE (`CloudriseReborn.exe`), Namensraum, Zertifikatsname, READMEs und die Vorgabe für Server- und Realmname (bisher „Localhost“). Die Umgebungsvariable für den Spielordner heißt `CLOUDRISE_CLIENT`. Spielstände bleiben unverändert. Ältere Einträge hier nennen noch die alten Namen.

- Der Selbsttest bricht gesperrte Handelsangebote durch Abstand und Abmelden ab. Er prüft für beide Figuren, dass ihre Gegenstände wieder frei und ihre Silberguthaben erhalten sind.
- Server und Konsolenbefehle koordinieren Zugriffe auf die Kontodatei über eine gemeinsame Sperrdatei. Nach einem Passwortwechsel sind ältere Tickets ungültig. Eine serverseitige Funktion legt neue Verwalterkonten an und erhält vorhandene Konten.
- Der lokale Befehl `--create-admin` legt neue Verwalterkonten an. Bei umgeleiteter Eingabe liest er das Passwort aus der Standardeingabe als UTF-8.
- Der Starter fragt den laufenden Server nach Betriebsart, Adresse und Ports. Dazu hält der Server eine lokale Statusdatei ohne Zugangsdaten offen und sperrt seinen Datenordner gegen einen zweiten Server. Kein zusätzlicher Netzwerkport.
- Der Selbsttest prüft die Bitte um Gruppenaufnahme samt Ablehnung und Annahme mit drei Spielern. Antworten ohne gültigen Wert lassen die Bitte offen.
- Lokale Kontoverwaltung über `--list-accounts`, `--grant-admin` und `--revoke-admin`. Die Liste zeigt Name, Rolle und Erstellungszeit. Das letzte Verwalterkonto behält seine Rolle.
- LAN erfordert jetzt ausdrücklich `start.cmd -Lan` oder `SoloServer.exe --lan`. Mit `lan: true` allein bleibt der Server lokal und verlangt ein Passwort. Das Startskript meldet abweichende Einstellungen eines bereits laufenden Servers.
- Spieler erscheinen bis 100 Meter und verschwinden jenseits von 120 Metern. Umgebungschat, Bewegungen und Kampfmeldungen zu Spielern folgen der Sichtweite. Beim Wiedersehen kommen Ausrüstung, Buffs, Tempo und laufende Kampfwerte mit. Auch Drehungen im Stand werden übertragen. Bei Sprüngen wird die Höhe nicht mehr über die Landung hinaus vorausberechnet. Nur im Selbsttest geprüft, darunter 50 gleichzeitige Testspieler auf einer Karte.
- Neue Charakternamen sind über alle Konten hinweg eindeutig. Bei einem belegten Namen meldet der Server den Fehler an den Client. Bestehende Figuren behalten ihre Namen. Nur im Selbsttest geprüft.
- Handel zwischen Spielern (`server/Trades.cs`): anfragen, annehmen, Gegenstände und Geld hineinlegen, sperren, bestätigen, abbrechen. Getauscht wird in einem Schritt, wenn beide denselben Stand bestätigt haben. Angebotene Gegenstände sind gesperrt, Kartenwechsel und Abmelden brechen ab. Am Client bestätigt: anfragen, annehmen, Gegenstand und Geld, sperren, bestätigen, Tausch. Abbrechen und Kartenwechsel nur im Selbsttest.
- Ziele, die der Server nicht prüfen kann (Gegenstand benutzen, Minispiel, Schritt mit nur der Karte), entfallen bei Quests mit Abgabe-NPC: Man nimmt sie an und gibt sie ab (363 Quests, Liste in `docs/QUESTS.md`). Geladen sind 3721, spielbar 3713. Nur im Selbsttest geprüft.
- Einstellungen in `data/server.json`: Name von Server und Realm, Ports, LAN, Passwörter, eigene Anmeldung, Zahl der Verbindungen, Raten für Erfahrung, Geld und Beute. Ohne die Datei gilt die bisherige Vorgabe.
  Vorlage mit Erklärungen: `server.example.json`. Tippfehler meldet der Server beim Start. Der Client zeigt den Servernamen im Fenstertitel und in der Charakterauswahl (bestätigt), den Realmnamen haben wir noch nirgends gesehen.
- **Konten mit Passwort.** Mit `-Lan` immer, sonst mit `-Konten`. `login.ps1` meldet sich verschlüsselt (TLS) an und bekommt ein Ticket, das einmal, drei Minuten lang und nur vom selben Rechner gilt.
  Gespeichert wird nur ein PBKDF2-Hash. Neue Spieler legen ihr Konto mit `-NeuesKonto` an. Am echten Client bestätigt: Anmeldung mit Passwort und Ticket, Abweisung ohne Ticket mit Meldung.
- Behoben: Die Regel „nur Fähigkeiten der eigenen Klasse“ hätte bei gewöhnlichen Spielern jeden Sprung abgelehnt (1000011). Am echten Client aufgefallen.
- **Schutz gegen böswillige Nachrichten.** Eine einzelne kleine Nachricht konnte den Server bisher beenden (endlos verschachtelte Objekte). Das und weitere Fälle sind behoben. Grenzen für Datenmenge, Nachrichten
  und Verbindungen, 15 Sekunden Zeit bis zur Anmeldung.
- **Der Server glaubt dem Client weniger:** Tempo, Entfernung zu NPCs, Fähigkeiten der eigenen Klasse, Menge im Chat. Testbefehle nur noch für Verwalter. Ohne Passwörter ist jeder Verwalter, dann steht nur „Regel: …“ im Protokoll.
- Behoben: Wer den Charakter wechselte, ohne den alten zu verlassen, konnte dessen Tasche mitnehmen. Ein Charakter lässt sich nicht mehr zweimal zugleich spielen und nicht löschen, solange er im Spiel ist.
- Speichern übersteht Absturz und Stromausfall, die vorige Fassung bleibt als `.bak`. Bei jedem Start entsteht eine Kopie in `data/backup`, die letzten zehn bleiben. `server.log` wird bei 50 MB beiseitegelegt.
- Der Selbsttest hat zwei Teile, die gleichzeitig laufen.
- Ziele, die der Server nicht prüfen kann (Gegenstand benutzen, Minispiel, Schritt mit nur der Karte), entfallen bei Quests mit Abgabe-NPC: Man nimmt sie an und gibt sie ab (333 Quests, Liste in `docs/QUESTS.md`). Ist sonst nichts zu tun und nennt der Text einen Kampf oder eine Instanz, bleibt die Quest weg (30). Geladen sind 3691, spielbar 3684. Nur im Selbsttest geprüft.
- Quests ganz ohne NPC, aber mit Zielen, werden geladen: Sie beginnen nach der Quest davor und enden von selbst, auch beim nächsten Eintritt für schon weiter gespielte Figuren. Geladen sind 3343 statt 2940, spielbar laut Selbsttest 3337. Nur im Selbsttest geprüft.
- Quests ohne Auftraggeber und ohne Vorgänger bietet jetzt der NPC an, der sie abnimmt (vorher begannen sie nie). Laut Selbsttest sind damit 2934 statt 1721 Quests spielbar. Nur im Selbsttest geprüft.
- Quests mit eigenem Ablauf: 516 sind neu geladen, dazu 6 gewöhnliche, deren Ort jetzt bekannt ist. Ein Schritt gilt als erfüllt, wenn man den genannten NPC anspricht oder den genannten Ort erreicht.
  Laut Selbsttest sind jetzt 1721 statt 1415 Quests spielbar, geladen sind 2940 statt 2418. Bestätigt an 3583 (NPC ansprechen) und 2573 (Ort erreichen).
- Nimmt der NPC eines Schritts die Quest auch ab, öffnet sich das Abgabefenster gleich nach dem Ansprechen.
- Höhen unter null im Wegenetz werden richtig gelesen. Auf Karten wie Jiangdu stehen Gegner und Questobjekte dadurch auf begehbarem Boden.
- Gruppen (`server/Teams.cs`): einladen, beitreten, austreten, entfernen, Leitung, Plätze, Einstellungen, Bereitschaft, Zeichen über Zielen, Standorte auf der Karte und Gruppenchat. Die Gruppe bleibt über Kartenwechsel und Abmelden bestehen, aber nicht über einen Neustart des Servers. Mitglieder in der Nähe teilen sich Geld, Erfahrung und Questzähler. Der Testspieler `Bot` nimmt Einladungen an. Mit zwei Clients bestätigt: Einladung, Gruppenfenster, Chat, Zeichen, Leitung, Kartenwechsel, Austritt.
- Servercode für Parallelarbeit geteilt: `Game` und `SelfTest` haben je Thema eine Datei, `Content` je Ausgabedatei eine Methode. Das Verhalten ist gleich geblieben. Der Selbsttest darf jetzt 60 statt 20 Sekunden dauern.
- `docs/PLAN.md`: Plan für alle kommenden Aufgaben. Werkzeug `nachrichten.js` zeigt die Nachrichten eines Client-Moduls.
- Aufladbare Fähigkeiten: Der Server zählt die Ladungen mit, lehnt ohne Ladung ab und stellt den Stand nach einem Kartenwechsel wieder her.
- Feste Regeln für jedes KI-Programm oben in `AGENTS.md`: erst lesen, immer committen. `QWEN.md` und `GEMINI.md` verweisen darauf.
- Buffs: 147 Fähigkeiten geben sie, mit Dauer, Stapeln und Anzeige. Schutz, Rüstung brechen, Angriff, Tempo, Heilung, Verlangsamen, Festhalten und Betäuben wirken. Testbefehl `!buff <Nummer>`.
- Schaden: Grundwert der Fähigkeit und Verteidigung der Gegner zählen jetzt mit, in der Reihenfolge der originalen Formel.
- Quests, die einem Räuber oder Tier etwas abnehmen lassen: Diese NPCs sind jetzt Gegner statt Figuren zum Anklicken.
- Qi und Klassenpunkte: Fähigkeiten kosten und geben, was in den Tabellen steht, beides erholt sich mit der Zeit. Heilende Fähigkeiten
  wirken auf einen selbst, das Ziel oder die Umgebung.
- Abklingzeiten: Der Server lehnt Fähigkeiten ab, die noch nicht bereit sind, und stellt laufende Abklingzeiten nach einem Kartenwechsel
  wieder her. Fähigkeiten mit Ladungen und Verkürzung durch Tempo fehlen noch.
- Bank: Auf jeder Karte mit Reisepunkt steht ein Lagerverwalter. Einlagern, abholen und sortieren bestätigt, bis zu acht Erweiterungen nur im
  Selbsttest. Zugriff nur beim Lagerverwalter. Inhalt wird gespeichert.
- Erfahrung und Stufen. Punkte je Stufe und Mindeststufe jeder Quest stammen aus dem Client, die Stufen reichen dort von 37 („Beginner 1“)
  bis 109. Quests und Gegner geben Erfahrung, Lebenspunkte und Angriff wachsen mit der Stufe, höhere Quests öffnen sich beim Aufstieg.
  Bestätigt: Anzeige der Belohnung, „XP received“, Balken, Animation beim Aufstieg. Wie viel es gibt, ist eine eigene Regel.
- Gegner haben die Stufe der Quest, die nach ihnen fragt, mit passenden Lebenspunkten und Schaden.
- Alte Charaktere bekommen die Erfahrung ihrer erledigten Quests einmal nachgetragen.
- Läden: Auf jeder Karte mit Reisepunkt stehen vier Händler (Waffen, Rüstung, Essen, Gemischtwaren) mit den Waren und Preisen aus den
  Client-Tabellen. Kaufen, verkaufen, zurückkaufen und die Symbole auf der Karte: bestätigt. Die Standorte sind eigene Werte.
- Chatbefehl `!stufe <1 bis 73>` zum Testen. `!gegner` stellt den Gegner jetzt vor die Figur statt immer nach Osten.
- Ausrüstung hat Werte, gezogen nach den Regeln und Tabellen des Clients. Daraus entstehen Lebenspunkte, Angriff, kritische Treffer und
  Schutz, und der Kampf rechnet damit. Wie die Werte umgerechnet werden, ist eine eigene Regel. Anzeige und Anlegen per Rechtsklick bestätigt.
- Lebenspunkte und Schaden der Gegner stammen aus der Client-Tabelle `fight_npc_prop`.
- Tasche: 47112 Gegenstände aus den Client-Tabellen. Bekommen, benutzen (Trank), Waffe ablegen und die Tasche mit einem Beutel von 24 auf
  32 Plätze erweitern: bestätigt. Verschieben, Stapeln, Teilen und Wegwerfen sind nur im Selbsttest geprüft.
- Questbelohnungen: Geld und Gegenstände, für 513 Quests stehen Gegenstände in den Tabellen. Bestätigt an Quest 3588.
  Der Betrag (500 Silber je Quest) ist ein eigener Wert.
- Sechs Ausrüstungssets. Umschalten bestätigt, Umbenennen ungeprüft.
- Besiegte Gegner geben Geld (bestätigt) und manchmal Gegenstände (nur im Selbsttest). Betrag und Häufigkeit sind eigene Werte.
- Chatbefehl `!item <Vorlage> [Anzahl]` zum Testen.
- Tasche, Geld und Sets werden mit dem Charakter gespeichert. Alte Speicherstände bekommen die Startausrüstung.
- Analyse: 58 große Client-Skripte fehlten bisher, weil sie im Client in Stücke geteilt sind. Jetzt lesbar, darunter Gegenstände,
  Gruppen und Housing.
- Schadenszahlen erscheinen, auch auf der eigenen Figur. Der Server schickte „immun“ statt „nicht immun“. Bestätigt.
- Gegner schlagen mit sichtbarer Bewegung zu. Bestätigt an einem Gegner. Jeder zehnte Treffer ist kritisch und macht 50 % mehr Schaden (eigene Werte).
- Gegner und Questobjekte stehen auf begehbaren Punkten aus dem Wegenetz des Clients, Gegner etwa 12 Meter vom NPC der Quest entfernt.
  Neun Karten haben kein lesbares Wegenetz, dort bleibt die Schätzung ohne Boden.
- 54 Karten ohne Umgebung im Client (Szene „test“ oder fehlender Ordner) und ihre 231 Quests sind entfernt. Dort war nur Himmel zu sehen.
  Es bleiben 2418 Quests, 1415 davon laut Selbsttest erreichbar, und 391 Gegner auf 55 Karten.
- Kampf: Figuren tragen die Startausrüstung samt Waffe, kennen alle Fähigkeiten ihrer Klasse auf Stufe 1 und haben sie in der Leiste.
  Der Server berechnet Treffer nach Form und Reichweite aus den Client-Tabellen. Gegner verlieren Lebenspunkte, sterben, kehren nach
  15 Sekunden zurück, verfolgen Angreifer und schlagen zurück. Bestätigt. Angriffswert, Lebenspunkte und Zeiten sind eigene Werte.
- Fällt eine Figur, steht sie nach 5 Sekunden am Reisepunkt der Karte wieder auf.
- Quests mit Gegnern: zunächst 2649 Quests, dazu 462 Gegner auf 64 Karten. Wer mitgekämpft hat,
  bekommt den Fortschritt. Standorte der Gegner sind geschätzt.
- Chatbefehl `!gegner <Vorlage>` stellt zum Testen einen Gegner vor die Figur.
- Questziele: Orte erreichen, Objekte benutzen und bestimmte NPCs ansprechen. Damit sind 2338 Quests geladen (vorher 1190), laut
  Selbsttest sind 1204 davon erreichbar. Bestätigt mit Quest 1137 (Objekt) und 1120 (Ort) auf Karte 2, einzeln geprüft ist sonst keine.
  Standorte der Objekte und Grenzen der Orte stehen nicht im Client und sind geschätzt, siehe `docs/STAND.md`.
- Teilfortschritt von Quests wird gespeichert. Alte Speicherstände bleiben lesbar.
- Mehrspieler: Spieler auf derselben Karte sehen einander mit richtigem Aussehen, Bewegungen und Chat (Umgebung, Karte, Welt,
  Flüstern). Aussehen, Umgebungschat und flüssige Bewegung am Client bestätigt, die anderen Kanäle nur im Selbsttest.
- Kennungen der Charaktere sind jetzt über alle Konten eindeutig. Alte Speicherstände werden beim Start angepasst, mit Sicherung.
- Meldet sich ein Charakter ein zweites Mal an, wird die erste Verbindung getrennt.
- LAN-Betrieb mit `start.cmd -Lan` (Server: `--lan`), Mitspieler mit `start.cmd -Server <Adresse> -Account <Name>`. Nur Adressen aus
  privaten Netzen. Vorgabe bleibt 127.0.0.1. Noch nicht mit einem zweiten PC geprüft.
- Alle Nachrichten an einen Client laufen durch eine Warteschlange. Vorher konnten sich Zeitabgleich und andere Nachrichten vermischen.
- Testspieler ohne Spielfenster: `SoloServer --bot --account <Name>` läuft am Startort im Kreis.
- 1190 Gesprächsquests auf 61 Karten samt ihrer 670 NPCs aus den Client-Tabellen geladen, vorher fünf. Laut Selbsttest sind
  577 davon erreichbar, die übrigen hängen an Vorgängern, die noch fehlen. Belohnungen gibt es noch nicht.
  Bestätigt mit Quest 921 auf Karte 14, die anderen sind einzeln nicht geprüft.
- Alle fünf Startquests (2932 bis 2936) am Client durchgespielt, die Folgequest 2955 beginnt von selbst. Bestätigt.
- Kartenwechsel mit `!karte 3` und zurück, gespeicherte Position nach einem Neustart und übersetzte NPC-Namen. Bestätigt.
- Chatbefehl `!npc <Vorlage>` bringt die Figur zu einem NPC, zum Testen.
- README auf Englisch (`README.md`) und Deutsch (`README.de.md`). Ziel ist ein Mehrspieler-Server, auch fürs LAN und Internet.
- `start.cmd` baut und startet alles in einem Schritt. Der Spielordner wird über Steam gefunden oder erfragt.
- Spieldaten liegen nicht mehr im Projekt. Der Server erzeugt sie beim ersten Start aus dem eigenen Client
  (`data/content`). Inhalt gegen die alten Dateien geprüft: gleich, nur die zwei geschätzten Objektplätze weichen um wenige Einheiten ab.
- README mit Anleitung für andere und Hinweis auf das inoffizielle Fanprojekt.
- Kartenwechsel: Der Server entfernt vorher alle Akteure (Rahmentyp 9). Vorher blieb die Figur an den alten Koordinaten und
  fiel vom Himmel.
- Befehl `!map <Nummer>` als zweite Schreibweise für `!karte`.
- Gespeicherte Position: beim Verlassen, beim Verbindungsabbruch und alle 30 Sekunden.
- Kartenwechsel über die Reisepunkte der Karte (Nachricht 262) und über Chatbefehle `!karte <Nummer>` und
  `!start`. Alle 334 Reisepunkte gelten als freigeschaltet. Nur im Selbsttest geprüft.
- NPCs und Quests erscheinen nur noch auf ihrer eigenen Karte.
- Analyse-Werkzeuge liegen jetzt im Projekt (`analyse/werkzeuge`).
- Projekt unter Git-Versionierung gestellt.
- `AGENTS.md`, `docs/` und dieses Changelog angelegt.

## 2026-12-25

- Quests: Alle 6712 Quests des Clients nach benötigten Systemen gezählt (`analyse/quests-uebersicht.json`).
- NPCs stehen an den Orten aus den Zwischensequenzen statt an von Hand gewählten Stellen. NPC-Namen werden als
  übersetzbarer Text geschickt. Beides noch nicht bestätigt.
- Erste fünf Quests (2932 bis 2936) mit Dialog, Annahme, Fortschritt, Abgabe und Speicherung.
  2932 und 2933 bestätigt.
- Lauftempo von 600 auf 100 gesetzt (Prozentwert). Bestätigt.
- Graues Bild und fehlende Lebenspunkte behoben: Maximum (304) und Anteil (300) schicken. Bestätigt.
- Lesbare Listings aller Client-Skripte erzeugt (`analyse/skripte`).
- Eintritt in die Spielwelt auf Karte 5. Bestätigt.
- Charakter erstellen, auflisten, auswählen. Bestätigt.
- Erster Prototyp: Begrüßung, Verschlüsselung, Kompression, Anmeldung. Der Client verbindet sich über
  Umgebungsvariablen mit `127.0.0.1:8001`, ohne geänderte Client-Datei. Bestätigt.
