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

- The character must not be in the game. Go back to the character selection first. The server keeps characters that are playing in memory and overwrites your change.
- Do not leave changes unwritten. As long as DB Browser shows "Write Changes" as active, the server cannot save. The game goes on, the changes wait in memory and the log shows a warning.
  If the server stops during that time, they are lost.

Never delete `players.db-wal` or `players.db-shm` while they are there. They belong to the file and contain the newest changes. For a copy, stop the server first.

## Tables

| Table | Content |
|---|---|
| `characters` | One row for each character: `account`, `name`, `class`, `level` (as shown in the game, 1 to 73), `experience` (since the last level), `money` (silver), `map`, `x`, `y`, `z`, `direction`, `shop_coins` (empty until the character first plays on a server with a shop, then it gets the starting coins) |
| `character_exteriors` | Clothes from the shop window: `exterior_id`, `price` paid, `bought_at` (UTC), `worn_slot` (empty: not worn) |
| `character_mounts` | Unlocked mounts: `mount_id`, `unlocked_at` (UTC), `favourite` (1: the mount key may take it) |
| `character_items` | Bag, bank and equipment. `place`: 2 bag, 3 bank, 4 bag extensions, 5 bank extensions, 6 quest items, 7 currency, 8 items of a map, 9 to 14 the equipment sets 1 to 6 |
| `character_waiting_items` | Items that found no room. They arrive when there is some |
| `character_equipment_sets` | Names of the equipment sets |
| `character_quests` | `status`: `accepted`, `ready` (can be handed in) or `done`. `goals_reached` has one bit for each goal |
| `character_properties` | Everything else the game client sent when the character was made, mostly the looks |
| `accounts` | Accounts with a password. `role`: `player` or `admin`. `banned`: 0 or 1 |
| `imported_files` | Which files from before the database have been taken over |

- **New item:** add a row to `character_items` with `character_id`, `place` 2, a free `slot` (from 1), `item_id` and `count`. Leave `uid`, `basic_values` and `random_values` empty (NULL), the server fills them in.
- **Move a character to another account:** change `account` in `characters`. Without passwords the account is called `local`. A value such as `#25BF8E1A…` is an account whose name is not known yet. It is replaced when that account logs in.
- **Passwords** cannot be read or typed in here, only a hash is stored. Use `CloudriseReborn.exe --set-password <name> --data data`.
- Impossible values, such as text for a level or negative money, are refused by the database.
- Do not share the file. It contains the accounts.

## Backups

- `data/backup/<date>` has a copy from each start of the server, the newest ten stay. `data/backup/stuendlich` has one from the last hour with changes, made while the server runs.
- If `players.db` is damaged or missing, the server uses the newest good copy, keeps the damaged file as `players.db.defekt-…` and writes a warning to the log.
  To really start from nothing, move the folder `data/backup` and the old files away as well.
- To go back to a copy: stop the server, move `players.db`, `players.db-wal` and `players.db-shm` away, copy the file from the backup folder to `data`.
- The files from before the database (`actors_….bin`, `accounts.json`) are read once and then left alone.
- A newer server updates the database at its start. The copy from before is in `data/backup/vor-version-<number>`. An older server does not open a newer database.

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

- Der Charakter darf nicht im Spiel sein. Geh vorher zurück zur Charakterauswahl. Charaktere im Spiel hält der Server im Arbeitsspeicher und überschreibt deine Änderung.
- Lass keine Änderungen ungeschrieben liegen. Solange „Änderungen schreiben“ in DB Browser aktiv ist, kann der Server nicht speichern. Das Spiel läuft weiter, die Änderungen warten im
  Arbeitsspeicher und im Protokoll steht eine Warnung. Endet der Server in dieser Zeit, sind sie verloren.

`players.db-wal` und `players.db-shm` nie löschen, solange sie da sind. Sie gehören zur Datei und enthalten die neuesten Änderungen. Für eine Kopie zuerst den Server beenden.

## Tabellen

| Tabelle | Inhalt |
|---|---|
| `characters` | Eine Zeile je Charakter: `account` Konto, `name`, `class` Klasse, `level` Stufe wie im Spiel angezeigt (1 bis 73), `experience` Erfahrung seit der letzten Stufe, `money` Silber, `map` Karte, `x`, `y`, `z`, `direction` Blickrichtung, `shop_coins` Shop-Münzen (leer, bis der Charakter zum ersten Mal auf einem Server mit Shop spielt, dann bekommt er das Startguthaben) |
| `character_exteriors` | Kleidung aus dem Shopfenster: `exterior_id`, `price` bezahlter Preis, `bought_at` Zeit in UTC, `worn_slot` Platz (leer: nicht angezogen) |
| `character_mounts` | Freigeschaltete Mounts: `mount_id`, `unlocked_at` Zeit in UTC, `favourite` (1: die Reittaste darf es nehmen) |
| `character_items` | Tasche, Bank und Ausrüstung. `place`: 2 Tasche, 3 Bank, 4 Taschenerweiterungen, 5 Bankerweiterungen, 6 Questgegenstände, 7 Währungen, 8 Gegenstände einer Karte, 9 bis 14 die Ausrüstungssets 1 bis 6 |
| `character_waiting_items` | Gegenstände, für die kein Platz war. Sie kommen, sobald welcher frei ist |
| `character_equipment_sets` | Namen der Ausrüstungssets |
| `character_quests` | `status`: `accepted` angenommen, `ready` abgabebereit, `done` erledigt. `goals_reached` hat ein Bit je Ziel |
| `character_properties` | Alles Übrige, was der Client beim Erstellen geschickt hat, vor allem das Aussehen |
| `accounts` | Konten mit Passwort. `role`: `player` Spieler oder `admin` Verwalter. `banned` gesperrt: 0 oder 1 |
| `imported_files` | Welche Dateien aus der Zeit vor der Datenbank schon übernommen sind |

- **Neuer Gegenstand:** Zeile in `character_items` mit `character_id`, `place` 2, einem freien `slot` (ab 1), `item_id` und `count` anlegen. `uid`, `basic_values` und `random_values` leer lassen (NULL), die füllt der Server.
- **Charakter auf ein anderes Konto:** `account` in `characters` ändern. Ohne Passwörter heißt das Konto `local`. Ein Wert wie `#25BF8E1A…` ist ein Konto, dessen Name noch nicht bekannt ist. Er wird ersetzt, wenn sich das Konto anmeldet.
- **Passwörter** kann man hier weder lesen noch eintragen, gespeichert ist nur ein Hash. Dafür gibt es `CloudriseReborn.exe --set-password <Name> --data data`.
- Unmögliche Werte, etwa Text als Stufe oder negatives Geld, lehnt die Datenbank ab.
- Die Datei nicht weitergeben. Sie enthält die Konten.

## Sicherungen

- `data/backup/<Datum>` enthält eine Kopie von jedem Serverstart, die neuesten zehn bleiben. `data/backup/stuendlich` enthält eine aus der letzten Stunde mit Änderungen, im laufenden Betrieb gemacht.
- Ist `players.db` beschädigt oder fehlt sie, nimmt der Server die neueste gute Kopie, hebt die beschädigte Datei als `players.db.defekt-…` auf und schreibt eine Warnung ins Protokoll.
  Wer wirklich bei null anfangen will, muss auch den Ordner `data/backup` und die alten Dateien wegräumen.
- Zurück zu einer Kopie: Server beenden, `players.db`, `players.db-wal` und `players.db-shm` wegräumen, die Datei aus dem Sicherungsordner nach `data` kopieren.
- Die Dateien aus der Zeit vor der Datenbank (`actors_….bin`, `accounts.json`) werden einmal gelesen und bleiben danach unverändert liegen.
- Ein neuerer Server bringt die Datenbank beim Start auf seinen Stand. Die Kopie davor liegt in `data/backup/vor-version-<Nummer>`. Ein älterer Server öffnet eine neuere Datenbank nicht.
