# AGENTS.md

Einstieg für jedes KI-Programm und jeden Menschen, der hier weiterarbeitet. Zuerst diese Datei lesen,
dann `docs/STAND.md` (was geht, was fehlt, was als Nächstes kommt).

## Immer, für jedes KI-Programm

1. **Vor jeder Arbeit lesen:** diese Datei und `docs/STAND.md`, beide ganz. Auch bei kleinen Aufgaben und nach einem neuen Kontext.
2. **Jede fertige Änderung committen und pushen.** Nichts uncommittet liegen lassen. Nach Änderungen am Server vorher den Selbsttest
   ausführen, er muss bestehen. Was bei Schluss noch nicht läuft, steht in der Antwort und in `docs/STAND.md`.
3. **`CHANGELOG.md` und `docs/STAND.md` gehören in denselben Commit** wie die Änderung, die sie beschreiben.
4. **Nur ein KI-Programm arbeitet gleichzeitig in einem Ordner.** Laufen mehrere Aufgaben nebeneinander, bekommt jede ihre eigene Arbeitskopie
   und ihren eigenen Zweig, höchstens drei zugleich. Wie das geht, steht in `docs/PLAN.md` unter „Regeln für Parallelarbeit“. Im Spiel testet immer nur einer. Vor dem Anfangen `git status` ansehen. Liegen dort fremde Änderungen,
   nicht überschreiben oder verwerfen, sondern den Projektinhaber fragen.

## Worum es geht

Eigener Server für den installierten Client von *Swords of Legends Online* (2.1.19.42851). Die
westlichen Server sind seit dem 30.06.2023 aus. Ziel ist ein vollständiger Server mit allen
Funktionen, auch Housing. Der Projektinhaber schreibt Deutsch, Antworten bitte auf Deutsch.

## Wo was liegt

| Pfad | Inhalt |
|---|---|
| `server/` | Der Server, C# / .NET 10. Einziges Fremdpaket ist SQLite (`Microsoft.Data.Sqlite.Core` mit `SQLitePCLRaw`) |
| `start.cmd`, `start.ps1` | Baut und startet Server und Spiel, findet den Spielordner |
| `shop.cmd`, `shop.ps1` | Shop-Verwaltung im Browser (`--shop-admin`), Seite in `server/shopadmin/` |
| `launcher.cmd`, `launcher.ps1`, `launcher.xaml` | Startfenster. Ruft `start.ps1 -Fenster` auf, Prüfung mit `launcher.ps1 -Selbsttest` (braucht `-STA`). Bilder davon in `docs/bilder/`, nach Änderungen am Aussehen erneuern |
| `start-client.ps1` | Startet nur den Client gegen den lokalen Server |
| `login.ps1` | Meldet ein Konto mit Passwort an und holt das Ticket für den Spielstart |
| `tunnel.ps1` | Läuft im Internet-Modus beim Spieler: nimmt das Spiel auf 127.0.0.1 an und reicht es über TLS an den Server weiter |
| `server.example.json` | Vorlage für `data/server.json`: Namen, Ports, LAN, Raten. Gelesen von `server/Config.cs` und `start.ps1` |
| `data/shop-settings.json`, `data/banners/` | Was im Bereich „Settings“ der Shop-Verwaltung eingestellt ist: Shop, Münzen, Werbebilder. Nicht im Git |
| `data/loot.json` | Chancen und eigene Listen für die Beute der Gegner. Entsteht beim ersten Start, gehört dem Betreiber, nicht im Git |
| `data/shop.json` | Waren im Shopfenster. Entsteht beim ersten Start als Beispiel aus dem eigenen Client, gehört dem Betreiber, nicht im Git |
| `docs/STAND.md` | Stand, Fahrplan, offene Fragen, Sackgassen |
| `docs/PLAN.md` | Alle kommenden Aufgaben mit Fundstellen, Fallen, passendem Modell und Reihenfolge. Vor einer neuen Aufgabe ihren Abschnitt lesen |
| `docs/PROTOKOLL.md` | Alles Bekannte über Nachrichten und Datenformate |
| `docs/COMMANDS.md` | Die Verwalterbefehle im Chat (englisch), gehört zu `server/Game.Commands.cs` |
| `docs/SETUP.md`, `docs/SETUP.de.md` | Alles Technische aus der README: Fingerabdruck, Kommandozeile, Konten, Shop, Einstellungen. Die README bleibt kurz. Immer beide Sprachen ändern |
| `docs/HOSTING.md`, `docs/HOSTING.de.md` | Anleitung für einen Server im Internet, Windows und Linux. Immer beide Sprachen ändern |
| `docs/DATABASE.md` | Die Datenbank der Spieler: Tabellen, sicher ändern, Sicherungen (englisch und deutsch) |
| `docs/WERKZEUGE.md` | Wie man Skripte und Tabellen des Clients liest |
| `CHANGELOG.md` | Was sich wann geändert hat |
| `analyse/werkzeuge/` | Die Analyse-Werkzeuge |
| `analyse/skripte/`, `analyse/arbeitsdaten/` | Entpackte Client-Inhalte, nicht im Git, neu erzeugbar |
| `data/` | Charaktere, `server.log`, erzeugte Spieldaten (`content/`), gefundener Spielordner. Nicht im Git |

Aufbau von `server/`: `Program` (Start, ohne Schalter nur 127.0.0.1), `Connection` (Verschlüsselung, Kompression,
Rahmen), `Config` (Einstellungen), `Accounts` (Konten, Tickets), `LoginServer` (Anmeldung über TLS), `Limits` (Mengen je Zeit und Adresse), `Storage` (was das Spiel vom Speicher braucht), `Database` (dasselbe mit SQLite), `OldSaves` (übernimmt die Dateien von früher), `SafeFile` (absturzsichere Dateien, Sicherungen), `Game.Rules` (was der Server dem Client nicht glaubt), `Crypto`, `Oodle`, `Pickle` (Datenformat), `Game` (Verteilung der Nachrichten, Speichern; je Thema eine Datei `Game.<Thema>.cs`),
`World` (Eintritt in die Welt, Eigenschaften, Bewegung), `Bot` (Testspieler ohne Fenster), `ClientFolder` (Spielordner finden), `ClientTables` (Archiv und Tabellen des
Clients lesen), `Lzma`, `Ground` (begehbare Punkte einer Karte), `Content` (Spieldaten daraus erzeugen), `Travel` (Karten und Reisepunkte), `Areas` (Teilkarten für die Minimap), `Quests`, `Combat` (Fähigkeiten und Ausrüstung aus den Daten), `Cooldowns` (Abklingzeiten), `Resources` (Qi und Klassenpunkte), `Buffs` (Wirkungen auf Zeit), `Fight` (Treffer, Tod und Verhalten der Gegner), `Items` (Tasche, Ausrüstung, Geld, Belohnungen), `Equips` (Werte der Ausrüstung, Attribute), `Loot`, `Drops` und `Game.Loot` (was Gegner fallen lassen und wie die Gruppe es verteilt, Regeln in `data/loot.json`), `Levels` (Erfahrung und Stufen), `Shops` (Läden), `Mall` (Shopfenster mit Shop-Münzen und Kleiderschrank, Waren in `data/shop.json`), `PlayerPreferences` (Oberfläche, Chatfenster, HUD und Schnellleisten je Figur, dazu `Game.Preferences`), `Banners` (Werbeflächen der Startseite), `ShopSettings` (Einstellungen aus der Verwaltung), `Wallet` (was dem ganzen Konto gehört: Shop-Münzen, Kleidung, Mounts), `ShopAdmin` und `ShopArt` (Verwaltungsseite nur auf 127.0.0.1, Namen und Bilder aus dem Client), `Mounts` (Mounts aus den Daten und Besitz, dazu `Fight.Mounts` für das Reiten), `Game.Windows` (Verteiler für die Fensterknöpfe über 467, Wiederbelebung mit Auswahl, Gesten), `Gestures` und `Fight.Gestures` (Gesten aus den Daten, Schere, Stein, Papier), `Teams` (Gruppen), `Trades` (Handel), `Friends` (Freunde und Ignorierte, dazu `Game.Friends`), `Mail` (Post, auch Briefe vom Server selbst, dazu `Game.Mail`), `AuctionHouse` (Auktionshaus, dazu `Game.Auction`; `Goods` kennt Namen, Güte und Art der Gegenstände für die Suche), `Guilds` (Gilden, dazu `Guilds.Growth` für Stufen, Fähigkeiten und Aufgaben, `Guilds.Bank`, `GuildRules` mit den Daten und `Game.Guilds`), `Crafting` (Sammeln, Materialtasche, Rezepte, dazu `Game.Crafting`), `Forge` (Verstärken, Verzaubern, Abnutzung und Reparatur, dazu `Game.Forge`), `Instances` (eigene Kopien einer Karte, `Place.Copy` und `Place.Scene`, auch für Housing gedacht), `Dungeons` (Dungeons aus den Daten, dazu `Game.Dungeons`), `SelfTest` (Ablauf; die Schritte je Thema in `SelfTest.<Thema>.cs`).

## Befehle

```powershell
dotnet build server -c Release
dotnet run -c Release --project server -- --selftest            # alle Teile zugleich, einzeln: --selftest spiel, schutz, post, auktion, gilden, schmiede oder dungeons
dotnet run -c Release --project server -- --data data
powershell -ExecutionPolicy Bypass -File start-client.ps1
```

Läuft der Server gerade, ist die EXE gesperrt. Zum Testen daneben in einen anderen Ordner bauen:
`dotnet build server -c Release -o <Ordner>` und dort `CloudriseReborn.exe --selftest` starten.

## Regeln

1. **Den Spielordner nicht verändern.** Bisher war das nie nötig. Falls doch: vorher fragen und sichern.
   Kein Schutz des Clients wird umgangen.
2. **Nichts als gesichert ausgeben, was nur gelesen oder geraten ist.** Der Selbsttest prüft nur, ob der
   Server zu unserer Lesart passt. Bestätigt ist etwas erst am echten Client. Die Einteilung steht in
   `docs/STAND.md` und wird mit jeder Änderung gepflegt.
3. **Nach jeder Änderung am Server** den Selbsttest ausführen. Neue Nachrichten bekommen dort einen Schritt.
4. **Danach die Dokumente mitpflegen:** `CHANGELOG.md` immer, `docs/STAND.md` und `docs/PROTOKOLL.md`, wenn
   sich Wissen oder Stand geändert haben.
5. **`data/` nicht löschen.** Dort liegen die Charaktere. Vor Änderungen am Speicherformat sichern.
   Alte Speicherstände müssen lesbar bleiben (siehe `Place.From`, `Quests.State.From`, `OldSaves`).
   Tabellen ändert nur ein neuer Schritt am Ende von `Database.Steps`. In `players.db` gehören nur Daten der Spieler, keine Weltdaten.
6. **Daten statt Einzelcode:** Inhalte erzeugt `server/Content.cs` beim ersten Start aus den Tabellen des installierten
   Clients nach `data/content`. Nicht von Hand in den Code schreiben. Ändert sich der Export, dort `Version` erhöhen.
7. **Vorgabe bleibt 127.0.0.1**, dort ohne Passwörter. LAN nur auf ausdrücklichen Start mit `-Lan`, und dann
   nur private Adressen und immer mit Passwörtern. Internet nur auf ausdrücklichen Start mit `-Internet`, dann immer mit Passwörtern
   und das Spiel nur über TLS. Dafür keine Schalter zum Abstellen einbauen, und `server.json` allein öffnet nie etwas. Auf dem PC des Projektinhabers keine Ports oder Firewallregeln ändern.
8. Entpackte Client-Inhalte gehören dem Hersteller und nicht in ein öffentliches Repository. Das gilt auch
   für `data/content`, das Questtexte und Namen enthält. Keine festen Pfade eines Rechners in den Code schreiben.
9. Ein Neustart des Servers trennt den laufenden Client. Vorher Bescheid sagen.

10. **Dem Client nichts glauben.** Neue Nachrichten prüfen Werte, Entfernung (`CanTalk`) und Besitz auf dem Server. Eine Regel, die auch
   den echten Client treffen könnte, läuft über `Allowed`: Verwalter dürfen trotzdem, und im Protokoll steht „Rule: …“.
   Neue Dateien nur mit `SafeFile` schreiben, Daten der Spieler über `IStorage`.

## Changelog

Die neuen Einträge aus `CHANGELOG.md` auf `main` werden einmal am Tag als Nachricht an die Spieler gepostet (das Werkzeug dafür liegt nicht in
diesem Repository).
**Neue Einträge in `CHANGELOG.md` immer auf Englisch** (ältere bleiben deutsch). Kurz und verständlich schreiben, ohne Geheimnisse, Adressen oder
persönliche Angaben.

**Format jedes neuen Eintrags:** erste Zeile `- New:`, `- Improved:` oder `- Fixed:`, dann ein fetter Kurztitel und höchstens ein einfacher Satz
für Spieler. Nur diese erste Zeile wird gepostet (gleiche Titel nur einmal), ohne Dateinamen, Klassennamen, Commit-Kennungen oder Prüfhinweise. Einzelheiten stehen
eingerückt darunter. Ältere Einträge nicht umformulieren, sonst werden sie noch einmal gepostet.

```markdown
- New: **Double jump.** Press Space again in the air to jump higher.
  All classes. The server switches the move on in `World.cs`. Tested with the self-test only.
```

## Git

**Der alte Verlauf darf nie hierher.** Dieses Repository begann am 25.12.2026 neu und soll öffentlich werden. Der Verlauf davor enthält Questtexte des
Spiels und liegt nur im privaten `RunZoR/cloudrise-tools` und im Ordner `.archiv` (nicht im Git). Deshalb hier nie dieses Repository als Remote
eintragen, nichts daraus holen, zusammenführen oder hochladen und es nie öffentlich schalten. Wird von dort etwas gebraucht, nur die einzelne
Datei ansehen und den geprüften Inhalt als neuen Commit übernehmen. Die Arbeitskopien `gruppen`, `handeltest`, `launcher`, `quests2` und `schutz` in
`.worktrees` gehören zum Archiv: dort nicht weiterarbeiten, neue Aufgaben bekommen eine neue Kopie aus dem jetzigen `main`.
Alles, was hier hochgeladen wird, gilt als öffentlich.

Lizenz AGPL-3.0 (`LICENSE`). Hauptzweig `main`. Nach jeder geprüften Änderung ein eigener Commit mit kurzer englischer
Beschreibung. In einer eigenen Arbeitskopie gehen Commits auf ihren Zweig und kommen danach geprüft nach `main`. Vorher `git status` ansehen: `data/`, `analyse/skripte` und `analyse/arbeitsdaten` dürfen nie
hinein. Keine Commits, deren Selbsttest fehlschlägt. Verlauf auf `main` nicht überschreiben. Nach einem frischen Klon fehlen die
entpackten Client-Daten. Der Server läuft trotzdem, zum Analysieren hilft `docs/WERKZEUGE.md`.

## Vorgehen, das sich bewährt hat

1. Im Spiel etwas auslösen und in `data/server.log` nachsehen, welche Nachricht kommt
   („is not answered yet“).
2. Mit `konstante-suchen.js <Nummer>` das Skript finden, das sie sendet, und das, das die Antwort verarbeitet.
3. Listing in `analyse/skripte` lesen, passende Tabelle mit `tabelle.js` ansehen.
4. Antwort einbauen, Selbsttest erweitern, am Client prüfen. Fehler des Clients stehen in
   `<Spielordner>\bin64\gujianol.log`.
