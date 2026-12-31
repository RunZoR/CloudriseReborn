# Database

*[Deutsche Fassung unten](#datenbank)*

Characters and accounts are stored in `data/players.db`, a normal SQLite file. You can look at it and change it with a program such as
[DB Browser for SQLite](https://sqlitebrowser.org/). The server brings its own SQLite, nothing has to be installed to play or host.

## Changing something safely

1. **Stop the server** (Ctrl+C in its window). This is the safest way.
2. Copy `data/players.db` to another place.
3. Open `data/players.db` in DB Browser, go to the tab "Browse Data", choose a table and change the value.
4. Click **"Write Changes"** and close the program. Then start the server.

You can also do it while the server runs, with two rules:

- The character must not be in the game. Go back to the character selection first. For the tables that begin with `account_` this goes for all characters of the account. The server keeps characters that are playing in memory and overwrites your change.
- Do not leave changes unwritten. As long as DB Browser shows "Write Changes" as active, the server cannot save. The game goes on, the changes wait in memory and the log shows a warning.
  If the server stops during that time, they are lost.

Never delete `players.db-wal` or `players.db-shm` while they are there. They belong to the file and contain the newest changes. For a copy, stop the server first.

## Tables

| Table | Content |
|---|---|
| `characters` | One row for each character: `account`, `name`, `class`, `level` (as shown in the game, 1 to 73), `experience` (since the last level), `money` (silver), `map`, `x`, `y`, `z`, `direction`, `may_fly` (1: an administrator allowed flying without the quest), `preferences` (packed by the server: interface settings, chat tabs, HUD and quickbars, and what has no column of its own, such as rewards of chapters, goals of the season, the sign-in of the day, long effects, locks on items and the order of the sets), `life_level` and `life_exp` (profession level 1 to 12 and the experience within it), `online_ms` (time online in milliseconds) |
| `account_shop` | Shop coins of an account: `account`, `coins`. The row appears when the account first plays on a server with a shop, with the starting coins |
| `account_bank_items` | Storage shared by the characters of an account: `account`, `slot` 1 to 16, the rest as in `character_items`. Only change them while the server is off |
| `account_exteriors` | Clothes from the shop window, for all characters of the account: `exterior_id`, `price` paid, `bought_at` (UTC) |
| `account_mounts` | Unlocked mounts, for all characters of the account: `mount_id`, `unlocked_at` (UTC) |
| `account_portraits` | Version 24. Stays empty. Main keeps unlocked portraits for the whole account here, this line keeps them with the settings of each character. |
| `character_outfits` | What a character wears of these clothes: `slot`, `exterior_id` |
| `character_favourite_mounts` | Mounts the mount key may take: `mount_id` |
| `character_contacts` | Friends and ignored players: `character_id`, `contact_id`, `relation` (`friend`, `requested` or `ignored`), `since` (UTC). A friendship has two rows, one for each side. A request has one, from the player who asks. The view `contacts_by_name` shows the same with names, it is only for reading |
| `letters` | The mailboxes: `recipient_id`, `sender_id` (empty for the server), `sender_name`, `kind` (`player` or `system`), `title`, `content`, `money` inside, `price` the recipient has to pay, `paid`, `read`, `sent_at`, `expires_at` (UTC). A letter written here by hand counts at once; `recipient_id`, `sender_name` and `title` are enough. The view `letters_by_name` shows them with names, it is only for reading |
| `letter_items` | Items in letters: `letter_id`, `slot` 1 to 8, the rest as in `character_items` |
| `character_recipes` | Learned recipes: `recipe_id`, `crafted` (how often made), `next_at` (seconds since 1970, not to be made before this) |
| `character_materials` | Pocket materials of the professions: `material_id`, `count` |
| `guilds` | `name`, `hobby` (1 PvE, 2 PvP, 4 both, added up), `recruitment` (text in the list of guilds), `notice`, `founded_at` (UTC). Changes made here count at once, players in the game see them after signing in again |
| `guild_ranks` | The ten ranks of a guild: `rank` 1 is the leader, `name`, `position` 1 (highest) to 10, `usable`, and one column for each right, 0 or 1. The last three rights have no effect yet |
| `guild_members` | `guild_id`, `character_id`, `rank`, `memo`, `joined_at` (UTC). A character can only be in one guild. Without a member of rank 1 the highest one leads, a guild without members is removed at the next start. The view `guild_members_by_name` shows names, it is only for reading |
| `guilds`, growth | `level`, `exp` (towards the next level), `tokens`, `day` and `day_exp` (what this day has brought), `week`, `activity`, `activity_kind` and `next_activity_kind` (1 PvE, 2 PvP, 0 as it is). In `guild_members`: `week_points` and `seen_day` |
| `guild_abilities` | Bought abilities: `ability_id`, `bought_at`, `ends_at` (UTC, empty: for good). `guild_ability_votes`: which member recommends which |
| `guild_tasks` | How often each task was done this week |
| `guild_bank_rights` | `rank`, `page`, `may_store`, `may_take`. The leader may do everything |
| `guild_bank_items` | Items in the bank: `page`, `slot` 1 to 60, the rest as in `character_items`. Only change them while the server is off |
| `guild_applications` | Open applications: `guild_id`, `character_id`, `applied_at` (UTC). They end after 30 days |
| `homes` | One row for each account with a home: `planet`, `island` (1 to 20, 0: given back), `name`, `owner_id`, `level`, `land_level`, `is_public`, `music`, `pond`. Change this and the next tables only while the server is off, it keeps the homes in memory |
| `home_stock` | What a home owns: `kind` (`resource`, `facility` with its level, `object` for furniture, `essence`, `recipe`), `id`, `count` |
| `home_furniture` | What stands there: `piece`, `object_id`, `parent` (the piece it stands on, 0 for the ground), place, turn, `scale`, `state` (doors and lamps), `is_model` (needs none from the stock) |
| `home_soils`, `home_guests`, `home_plans` | What grows, who may build there, and saved layouts (`kind` 0) and prefabs (1 to 4) |
| `auctions` | Offers in the auction house: `seller_id`, `seller_name`, `item_id`, `count`, `uid` and values as in `character_items`, `start_price`, `buyout_price` (0 for none), `deposit` paid, `bidder_id` (0 while nobody has bid), `bidder_name`, `bid` (the money of the highest bidder, held here), `anonymous`, `created_at` and `ends_at` (UTC). Setting `ends_at` into the past settles the offer within seconds |
| `character_items` | Bag, bank and equipment. `place`: 2 bag, 3 bank, 4 bag extensions, 5 bank extensions, 6 quest items, 7 currency, 8 items of a map, 9 to 14 the equipment sets 1 to 6. `strength_level` how often it was strengthened, `wear` lost durability (100000 is worn out), `enchant_item` the item it was enchanted with (0 for none), `gems` the items in its sockets in order, such as `67110865,0` (0 is an empty socket) |
| `character_cutscenes` | Cutscenes of the story a character has already seen |
| `character_biographies` | Biographies: how many times each was played to the end, and which one is running |
| `character_biography_steps` | Quests done in the current run of a biography |
| `character_biography_marks` | Version 26. Time online (`online_ms`) at the step a biography counts from, by `biography_id` |
| `character_biography_weeks` | Biographies of the day in this week, and the last day of one |
| `character_reputations` | Points with each faction |
| `character_reputation_rewards` | Chapters (kind 0) and biographies (kind 1) whose reputation was already given |
| `character_dungeon_loot` | Last personal claim period by character, map, difficulty and reward source |
| `character_waiting_items` | Items that found no room. They arrive when there is some |
| `character_equipment_sets` | Names of the equipment sets |
| `character_quests` | `status`: `accepted`, `ready` (can be handed in) or `done`. `goals_reached` has one bit for each goal |
| `character_residence_tasks` | Version 16. Day number, progress and reward claim per character and residence task. The server day starts at 06:00 |
| `character_properties` | Everything else the game client sent when the character was made, mostly the looks |
| `accounts` | Accounts with a password. `role`: `player` or `admin`. `banned`: 0 or 1 |
| `account_mutes` | Accounts that may not write in the chat: `account`, `until` (UTC), `muted_by`, `muted_at`. Only change them while the server is off |
| `player_reports` | Reports of players about others: `reported_at` (UTC), who sent it, who is meant, `reason`, `content` (sent along, not checked), `closed_at` and `closed_by`. Deleted after 90 days |
| `imported_files` | Which files from before the database have been taken over |

- **New item:** add a row to `character_items` with `character_id`, `place` 2, a free `slot` (from 1), `item_id` and `count`. Leave `uid`, `basic_values` and `random_values` empty (NULL), the server fills them in.
- **Move a character to another account:** change `account` in `characters`. Shop coins, clothes and mounts stay with the old account. Without passwords the account is called `local`. A value such as `#25BF8E1A…` is an account whose name is not known yet. It is replaced when that account logs in.
- **Passwords** cannot be read or typed in here, only a hash is stored. Use `CloudriseReborn.exe --set-password <name> --data data`.
- Impossible values, such as text for a level or negative money, are refused by the database.
- Do not share the file. It contains the accounts.

## Backups

- `data/backup/<date>` holds startup backups when a database or legacy saves exist. The server keeps the ten newest dated folders. These cover saves only. Back up other data separately. `data/backup/stuendlich` has one from the last hour with changes, made while the server runs.
- If `players.db` is damaged or missing, the server uses the newest good copy, keeps the damaged file as `players.db.defekt-…` and writes a warning to the log.
  If the database is damaged and no readable backup exists, preparation stops and leaves the file intact.
  To really start from nothing, move the folder `data/backup` and the old files away as well.
- To go back to a copy: stop the server, move `players.db`, `players.db-wal` and `players.db-shm` away, copy the file from the backup folder to `data`.
- The files from before the database (`actors_….bin`, `accounts.json`) are read once and then left alone.
- Opening the database can trigger upgrades even from a console command before server startup. Each migration commits its changes and `PRAGMA user_version` in one transaction. The copy from before is in `data/backup/vor-version-<number>`. An older server does not open a newer database.

---

# Datenbank

Charaktere und Konten liegen in `data/players.db`, einer gewöhnlichen SQLite-Datei. Ansehen und ändern kannst du sie mit einem Programm wie
[DB Browser for SQLite](https://sqlitebrowser.org/). Der Server bringt SQLite selbst mit, zum Spielen oder Hosten muss man nichts installieren.

## Sicher etwas ändern

1. **Server beenden** (Strg+C in seinem Fenster). Das ist der sicherste Weg.
2. `data/players.db` an einen anderen Ort kopieren.
3. `data/players.db` in DB Browser öffnen, Reiter „Daten durchsuchen“, Tabelle wählen, Wert ändern.
4. **„Änderungen schreiben“** anklicken und das Programm schließen. Danach den Server starten.

Es geht auch bei laufendem Server, mit zwei Regeln:

- Der Charakter darf nicht im Spiel sein. Geh vorher zurück zur Charakterauswahl. Bei den Tabellen, die mit `account_` beginnen, gilt das für alle Charaktere des Kontos. Charaktere im Spiel hält der Server im Arbeitsspeicher und überschreibt deine Änderung.
- Lass keine Änderungen ungeschrieben liegen. Solange „Änderungen schreiben“ in DB Browser aktiv ist, kann der Server nicht speichern. Das Spiel läuft weiter, die Änderungen warten im
  Arbeitsspeicher und im Protokoll steht eine Warnung. Endet der Server in dieser Zeit, sind sie verloren.

`players.db-wal` und `players.db-shm` nie löschen, solange sie da sind. Sie gehören zur Datei und enthalten die neuesten Änderungen. Für eine Kopie zuerst den Server beenden.

## Tabellen

| Tabelle | Inhalt |
|---|---|
| `characters` | Eine Zeile je Charakter: `account` Konto, `name`, `class` Klasse, `level` Stufe wie im Spiel angezeigt (1 bis 73), `experience` Erfahrung seit der letzten Stufe, `money` Silber, `map` Karte, `x`, `y`, `z`, `direction` Blickrichtung, `may_fly` (1: ein Verwalter erlaubt das Fliegen ohne die Quest), `preferences` (vom Server gepackt: Oberfläche, Chatreiter, HUD und Schnellleisten, dazu alles ohne eigene Spalte, etwa Belohnungen der Kapitel, Ziele der Saison, die Anmeldung des Tages, lange Effekte, Schlösser an Gegenständen und die Reihenfolge der Ausrüstungssätze), `life_level` und `life_exp` (Berufsstufe 1 bis 12 und die Erfahrung darin), `online_ms` (Onlinezeit in Millisekunden) |
| `account_shop` | Shop-Münzen eines Kontos: `account`, `coins`. Die Zeile entsteht mit dem Startguthaben, wenn das Konto zum ersten Mal auf einem Server mit Shop spielt |
| `account_bank_items` | Gemeinsames Lager der Charaktere eines Kontos: `account`, `slot` 1 bis 16, der Rest wie in `character_items`. Nur bei ausgeschaltetem Server ändern |
| `account_exteriors` | Kleidung aus dem Shopfenster, für alle Charaktere des Kontos: `exterior_id`, `price` bezahlter Preis, `bought_at` Zeit in UTC |
| `account_mounts` | Freigeschaltete Mounts, für alle Charaktere des Kontos: `mount_id`, `unlocked_at` Zeit in UTC |
| `account_portraits` | Version 24. Bleibt leer. Die Hauptlinie speichert hier freigeschaltete Porträts für das ganze Konto, diese Linie bei den Einstellungen jeder Figur. |
| `character_outfits` | Was ein Charakter von dieser Kleidung trägt: `slot` Platz, `exterior_id` |
| `character_favourite_mounts` | Mounts, die die Reittaste nehmen darf: `mount_id` |
| `character_contacts` | Freunde und Ignorierte: `character_id`, `contact_id`, `relation` (`friend` Freund, `requested` angefragt, `ignored` ignoriert), `since` Zeit in UTC. Eine Freundschaft hat zwei Zeilen, eine je Seite. Eine Anfrage hat eine, vom Fragenden. Die Ansicht `contacts_by_name` zeigt dasselbe mit Namen und ist nur zum Lesen da |
| `homes` | Eine Zeile je Konto mit Haus: `planet`, `island` (1 bis 20, 0: zurückgegeben), `name`, `owner_id` Besitzer, `level` Stufe, `land_level` Baugrund, `is_public` offen für Besucher, `music`, `pond` Teich. Diese und die nächsten Tabellen nur bei ausgeschaltetem Server ändern, er behält die Häuser im Speicher |
| `home_stock` | Was ein Haus besitzt: `kind` (`resource` Vorrat, `facility` Gebäude mit Stufe, `object` Möbel, `essence` Essenz, `recipe` Rezept), `id`, `count` |
| `home_furniture` | Was dort steht: `piece`, `object_id`, `parent` (das Stück darunter, 0: der Boden), Ort, Drehung, `scale` Größe, `state` (Türen und Lampen), `is_model` (braucht kein Stück aus dem Vorrat) |
| `home_soils`, `home_guests`, `home_plans` | Was wächst, wer private Inseln besuchen darf, dazu Baupläne (`kind` 0) und Vorlagen (1 bis 4) |
| `auctions` | Angebote im Auktionshaus: `seller_id`, `seller_name`, `item_id`, `count`, `uid` und Werte wie in `character_items`, `start_price` Startpreis, `buyout_price` Sofortkauf (0: keiner), `deposit` bezahltes Pfand, `bidder_id` (0, solange niemand geboten hat), `bidder_name`, `bid` (das Silber des Höchstbietenden, es liegt hier), `anonymous`, `created_at` und `ends_at` (UTC). Ein `ends_at` in der Vergangenheit rechnet das Angebot in Sekunden ab |
| `letters` | Die Briefkästen: `recipient_id` Empfänger, `sender_id` Absender (leer beim Server), `sender_name`, `kind` (`player` von einem Spieler, `system` vom Server), `title`, `content`, `money` Geld darin, `price` Preis für den Empfänger, `paid` bezahlt, `read` gelesen, `sent_at`, `expires_at` Zeiten in UTC. Ein von Hand eingetragener Brief gilt sofort, `recipient_id`, `sender_name` und `title` genügen. Die Ansicht `letters_by_name` zeigt sie mit Namen und ist nur zum Lesen da |
| `letter_items` | Gegenstände in Briefen: `letter_id`, `slot` 1 bis 8, der Rest wie in `character_items` |
| `character_recipes` | Gelernte Rezepte: `recipe_id`, `crafted` wie oft hergestellt, `next_at` Sekunden seit 1970, vorher nicht wieder herstellbar |
| `character_materials` | Materialtasche der Berufe: `material_id`, `count` Anzahl |
| `guilds` | Gilden: `name`, `hobby` Spielweise (1 PvE, 2 PvP, 4 beides, addiert), `recruitment` Text in der Gildenliste, `notice` Ankündigung, `founded_at` Zeit in UTC. Änderungen hier gelten sofort, wer gerade spielt, sieht sie nach neuem Anmelden |
| `guild_ranks` | Die zehn Ränge einer Gilde: `rank` 1 ist der Leiter, `name`, `position` 1 (oben) bis 10, `usable` benutzbar und eine Spalte je Recht, 0 oder 1. Die letzten drei Rechte wirken noch nicht |
| `guild_members` | `guild_id`, `character_id`, `rank`, `memo` Notiz, `joined_at` Zeit in UTC. Ein Charakter ist nur in einer Gilde. Fehlt der Rang 1, leitet das höchste Mitglied. Eine Gilde ohne Mitglieder verschwindet beim nächsten Start. Die Ansicht `guild_members_by_name` zeigt Namen und ist nur zum Lesen da |
| `guilds`, Wachstum | `level` Stufe, `exp` Erfahrung zur nächsten Stufe, `tokens` Gildenmarken, `day` und `day_exp` (was dieser Tag gebracht hat), `week` Woche, `activity` Aktivität, `activity_kind` und `next_activity_kind` (1 PvE, 2 PvP, 0 wie bisher). In `guild_members`: `week_points` und `seen_day` |
| `guild_abilities` | Gekaufte Fähigkeiten: `ability_id`, `bought_at`, `ends_at` (UTC, leer: für immer). `guild_ability_votes`: welches Mitglied welche empfiehlt |
| `guild_tasks` | Wie oft jede Aufgabe diese Woche erledigt wurde |
| `guild_bank_rights` | `rank`, `page` Seite, `may_store` einlegen, `may_take` herausnehmen. Der Leiter darf alles |
| `guild_bank_items` | Gegenstände im Lager: `page`, `slot` 1 bis 60, der Rest wie in `character_items`. Nur bei ausgeschaltetem Server ändern |
| `guild_applications` | Offene Bewerbungen: `guild_id`, `character_id`, `applied_at` Zeit in UTC. Sie enden nach 30 Tagen |
| `character_items` | Tasche, Bank und Ausrüstung. `place`: 2 Tasche, 3 Bank, 4 Taschenerweiterungen, 5 Bankerweiterungen, 6 Questgegenstände, 7 Währungen, 8 Gegenstände einer Karte, 9 bis 14 die Ausrüstungssets 1 bis 6. `strength_level` wie oft verstärkt, `wear` verlorene Haltbarkeit (100000 ist ganz abgenutzt), `enchant_item` der Gegenstand der Verzauberung (0: keine), `gems` die Gegenstände in den Fassungen der Reihe nach, etwa `67110865,0` (0 ist eine leere Fassung) |
| `character_cutscenes` | Zwischensequenzen der Geschichte, die ein Charakter schon gesehen hat |
| `character_biographies` | Biografien: wie oft jede zu Ende gespielt wurde und welche gerade läuft |
| `character_biography_steps` | Aufgaben, die im laufenden Durchgang einer Biografie erledigt sind |
| `character_biography_marks` | Version 26. Zeit online (`online_ms`) beim Schritt, ab dem eine Biografie zählt, je `biography_id` |
| `character_biography_weeks` | Biografien des Tages in dieser Woche und der letzte Tag davon |
| `character_reputations` | Punkte bei jeder Fraktion |
| `character_reputation_rewards` | Kapitel (kind 0) und Biografien (kind 1), deren Ruf schon vergeben ist |
| `character_dungeon_loot` | Letzter Beutezeitraum je Charakter, Karte, Schwierigkeit und Beutequelle |
| `character_waiting_items` | Gegenstände, für die kein Platz war. Sie kommen, sobald welcher frei ist |
| `character_equipment_sets` | Namen der Ausrüstungssets |
| `character_quests` | `status`: `accepted` angenommen, `ready` abgabebereit, `done` erledigt. `goals_reached` hat ein Bit je Ziel |
| `character_residence_tasks` | Version 16. Tagesnummer, Fortschritt und abgeholte Belohnung je Figur und Wohnaufgabe. Tagesbeginn um 6 Uhr Serverzeit |
| `character_properties` | Alles Übrige, was der Client beim Erstellen geschickt hat, vor allem das Aussehen |
| `accounts` | Konten mit Passwort. `role`: `player` Spieler oder `admin` Verwalter. `banned` gesperrt: 0 oder 1 |
| `account_mutes` | Konten, die nicht im Chat schreiben dürfen: `account`, `until` bis wann (UTC), `muted_by` von wem, `muted_at` seit wann. Nur bei ausgeschaltetem Server ändern |
| `player_reports` | Meldungen von Spielern über andere: `reported_at` Zeit (UTC), wer gemeldet hat, wer gemeint ist, `reason` Grund, `content` mitgeschickter Text (ungeprüft), `closed_at` und `closed_by`. Werden nach 90 Tagen gelöscht |
| `imported_files` | Welche Dateien aus der Zeit vor der Datenbank schon übernommen sind |

- **Neuer Gegenstand:** Zeile in `character_items` mit `character_id`, `place` 2, einem freien `slot` (ab 1), `item_id` und `count` anlegen. `uid`, `basic_values` und `random_values` leer lassen (NULL), die füllt der Server.
- **Charakter auf ein anderes Konto:** `account` in `characters` ändern. Ohne Passwörter heißt das Konto `local`. Ein Wert wie `#25BF8E1A…` ist ein Konto, dessen Name noch nicht bekannt ist. Er wird ersetzt, wenn sich das Konto anmeldet.
- **Passwörter** kann man hier weder lesen noch eintragen, gespeichert ist nur ein Hash. Dafür gibt es `CloudriseReborn.exe --set-password <Name> --data data`.
- Unmögliche Werte, etwa Text als Stufe oder negatives Geld, lehnt die Datenbank ab.
- Die Datei nicht weitergeben. Sie enthält die Konten.

## Sicherungen

- `data/backup/<Datum>` enthält Startsicherungen, sofern eine Datenbank oder alte Spielstände vorhanden sind. Die zehn neuesten datierten Ordner bleiben erhalten. Weitere Daten außerhalb der Spielstände separat sichern. `data/backup/stuendlich` enthält eine aus der letzten Stunde mit Änderungen, im laufenden Betrieb gemacht.
- Ist `players.db` beschädigt oder fehlt sie, nimmt der Server die neueste gute Kopie, hebt die beschädigte Datei als `players.db.defekt-…` auf und schreibt eine Warnung ins Protokoll.
  Ist die Datenbank beschädigt und keine lesbare Sicherung vorhanden, bricht die Vorbereitung ab und lässt die Datei unangetastet.
  Wer wirklich bei null anfangen will, muss auch den Ordner `data/backup` und die alten Dateien wegräumen.
- Zurück zu einer Kopie: Server beenden, `players.db`, `players.db-wal` und `players.db-shm` wegräumen, die Datei aus dem Sicherungsordner nach `data` kopieren.
- Die Dateien aus der Zeit vor der Datenbank (`actors_….bin`, `accounts.json`) werden einmal gelesen und bleiben danach unverändert liegen.
- Schon ein Konsolenbefehl, der die Datenbank öffnet, kann vor dem Serverstart ein Upgrade auslösen. Jeder Schritt schreibt seine Änderungen und `PRAGMA user_version` gemeinsam in einer Transaktion. Die Kopie davor liegt in `data/backup/vor-version-<Nummer>`. Ein älterer Server öffnet eine neuere Datenbank nicht.
