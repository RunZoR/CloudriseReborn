# Implementationsplan

Für jede Aufgabe: was zu tun ist, wo man es findet, welche Fallen es gibt, welches Modell passt und was nebeneinander laufen kann.
Was heute geht und was geraten ist, steht in `STAND.md`. Datenformate stehen in `PROTOKOLL.md`, die Werkzeuge in `WERKZEUGE.md`.

**So beginnt eine neue Sitzung:** `AGENTS.md`, `STAND.md`, dann hier die Abschnitte „Regeln für Parallelarbeit“, „Wo was zu finden ist“
und die eigene Aufgabe. Wer eine Aufgabe beendet, streicht sie hier, ergänzt gefundene Nachrichten in `PROTOKOLL.md` und passt `STAND.md` an.

Herkunft der Angaben: Zahlen zu Tabellen, Modulen und Nachrichten sind am 25.12.2026 aus dem Client gezählt. Größen (klein, mittel, groß) und die
Wahl der Modelle sind Einschätzungen. „Vermutung“ heißt: beim Bauen zuerst prüfen.

## Reihenfolge und Aufteilung

Höchstens zwei bis drei Aufgaben gleichzeitig. Jede Spur arbeitet ihre Liste von oben nach unten ab.
Vorrang hat seit dem 25.12.2026 der Shop, siehe „Shop, Reiten und Datenbank“.

| Schritt | Spur A: Welt und Quests | Spur B: Miteinander | Spur C: Kampf und Technik |
|---|---|---|---|
| **0, allein** | ~~0.1 Code für Parallelarbeit teilen~~ erledigt | | |
| **1** | ~~A1 Quests mit eigenem Ablauf, Regel~~ erledigt | ~~B1 Gruppen~~ erledigt | ~~C1 Konten und Schutz~~ erledigt, zweite Prüfung offen |
| **2** | ~~A2 Rest dieser Quests~~ erledigt, ~~A3 Standorte~~ erledigt | ~~B2 Handel~~ erledigt, ~~B3 Post~~ gebaut | ~~C2 Mehrspieler-Feinschliff~~ gebaut, Test mit zwei Clients offen |
| **3** | ~~A4 Beute~~ gebaut | B4 Gilden: Kern gebaut, Rest (Sonnet) | C3 Kampf ausbauen (Opus) |
| **4** | A5 Berufe: Handwerk und Grundrezepte am Herd gebaut | B5 Auktionshaus (Sonnet) | ~~C4 Dungeons~~ Kern gebaut, C5 Bosse (Opus) |
| **5** | ~~A6 Ausrüstung verbessern~~ Kern gebaut, Edelsteine offen | B6 Housing (Opus) | C6 PvP (Opus) |
| **offen** | T Tests im Spiel (Sonnet), zwischen den Schritten | | |

Bei nur zwei Spuren zuerst A und B. C1 ist gebaut und ein zweites Mal geprüft. Für LAN unter Freunden reicht der heutige Stand
wahrscheinlich, das ist aber noch nie mit einem zweiten Rechner ausprobiert.

**Harte Abhängigkeiten:** 0.1 vor allem anderen. B1 vor C4 (Dungeons brauchen Gruppen). A1 vor A2. B4 vor Gildenbank und Gildenland. C3 vor C5 und C6.
C3 und A6 fassen beide `Equips.cs` und die Werte an und dürfen nicht gleichzeitig laufen. Ebenso A1/A2 und A3 (`Quests.cs`, `Content.cs`), C2 und C3 (`World.cs`, `Fight.cs`).

### Welches Modell wofür

- **Opus:** alles, bei dem man Listings des Clients deutet, neue Nachrichten zum ersten Mal beantwortet, Regeln erfindet oder an Verbindung, Bewegung
  und Kampf arbeitet. Dort kosten falsche Vermutungen am meisten Zeit.
- **Sonnet:** alles mit einem fertigen Vorbild im Code und einer klaren Prüfung, zum Beispiel Handel nach dem Muster der Läden und der Tasche.
- **Umschalten:** Kommt Sonnet nach zwei Versuchen am Client nicht weiter, Stand in `STAND.md` festhalten und die Frage an Opus geben.
- Korrektur zur ersten Schätzung: Die 1464 Quests mit eigenem Ablauf sind **nicht** 1464 Einzelarbeiten. Etwa 816 lassen sich vermutlich mit einer
  gemeinsamen Regel erledigen (siehe A1). Schadensformel und Heilung sind fertig.

## Regeln für Parallelarbeit

Eine Aufgabe, ein Arbeitszweig, eine eigene Arbeitskopie. Ausprobiert am 25.12.2026: Eine zweite Arbeitskopie baut, besteht den Selbsttest, findet das Spiel
selbst und läuft auf Port 8002 neben dem laufenden Server.

```powershell
git worktree add .worktrees/gruppen -b aufgabe/gruppen
cd .worktrees/gruppen
dotnet build server -c Release
dotnet run -c Release --project server -- --selftest
dotnet run -c Release --project server -- --port 8002 --data data
powershell -ExecutionPolicy Bypass -File start-client.ps1 -Gate 127.0.0.1:8002 -Account gruppen
```

| Was kollidiert | Lösung |
|---|---|
| Quelltext | Eigene Arbeitskopie in `.worktrees/<aufgabe>`. Nie in der Kopie einer anderen Aufgabe arbeiten |
| Port | Hauptordner 8001, Spur A 8011, Spur B 8012, Spur C 8013. Der Selbsttest nimmt sich selbst einen freien Port |
| Charaktere und `content` | Eigener Ordner `data` je Arbeitskopie. Nie `--data` auf den Hauptordner zeigen lassen, dort liegen die echten Charaktere |
| EXE gesperrt | Entfällt, weil jede Kopie eine eigene baut. In derselben Kopie vor dem Bauen den eigenen Server beenden |
| Spielfenster, Tastatur und Maus | **Nur eine Sitzung testet im Spiel.** Der Koordinator vergibt das Fenster. Alle anderen prüfen so lange mit Selbsttest und `--bot` |
| `CHANGELOG.md`, `STAND.md`, `PROTOKOLL.md` | Nur eigene Zeilen einfügen, nichts umsortieren. Bei Konflikten beide Seiten behalten |
| `Content.Version` | Beim Zusammenführen die höhere Zahl nehmen und noch einmal um 1 erhöhen |
| Entpackte Client-Daten (rund 520 MB) | Liegen nur im Hauptordner und fehlen in den Kopien. Analyse-Werkzeuge deshalb aus dem Hauptordner aufrufen, sie lesen nur. Nicht kopieren und nicht verlinken, sonst löscht das Entfernen der Kopie womöglich das Original |

**Zusammenführen, immer nur eine Aufgabe auf einmal:** im Zweig committen und pushen, `git fetch`, `git merge origin/main` in den eigenen Zweig, Konflikte lösen, Selbsttest
bestehen lassen. Dann im Hauptordner (`git status` muss leer sein) `git merge aufgabe/<name>`, Selbsttest, pushen, danach `git worktree remove .worktrees/<name>`.
Den laufenden Server des Projektinhabers nie ohne Ankündigung beenden. Nur Programme stoppen, die man selbst gestartet hat.

## Wo was zu finden ist

### Der schnellste Weg zu einer neuen Funktion

1. `node analyse/werkzeuge/nachrichten.js` zeigt je Modul des Clients, wie viele Nachrichten es empfängt und sendet.
   `node analyse/werkzeuge/nachrichten.js trade` nennt sie einzeln mit Funktionsname und Zeile im Listing.
2. Im Listing `analyse/skripte/modules/<modul>/…luac.txt` an der Zeile lesen, welche Werte die Funktion erwartet. Das Fenster dazu liegt in `analyse/skripte/addons`.
3. Die Tabelle dazu mit `tabelle.js` ansehen (`WERKZEUGE.md`).
4. Im Spiel auslösen, in `data/server.log` nach „is not answered yet“ sehen, Antwort bauen, Selbsttest-Schritt ergänzen, am Client prüfen,
   danach `<Spielordner>\bin64\gujianol.log` nach neuen Fehlern absuchen.

Jede Richtung hat eigene Bedeutungen für dieselbe Zahl: 164 vom Client heißt „Gegenstand aus dem Handel nehmen“, 164 vom Server gehört zum Housing.
Das Werkzeug findet nur Module, die ihre Nachrichten auf die üblichen Arten anmelden. Fehlt etwas, mit `konstante-suchen.js <Zahl>` nachsehen.

### Vorbilder im eigenen Code

| Man braucht | Vorbild |
|---|---|
| Nachricht annehmen und beantworten | Eigene Methode je Thema, die `Game.Handle` fragt. Einfachstes Beispiel: `server/Game.Shops.cs` (29, 158, 287) mit `server/Shops.cs` |
| Geld oder Gegenstände ändern | `Bag` in `server/Items.cs`, danach immer `ItemNews` aufrufen. Das meldet, zeigt und speichert |
| Eigenschaft an alle in Sichtweite schicken | `World.Worn` samt Schleife in `Game.ItemNews` |
| Dauerhaft speichern | `Game.Store` mit einem Teil aus `IStorage`. Tabellen und Spalten in `server/Database.cs`, dort einen neuen Schritt an `Steps` anhängen, nie einen alten ändern |
| Daten aus Tabellen erzeugen | `server/Content.cs`: Tabelle mit Tiefe in `Depths`, eigene `Write…`-Methode, Zeile in `Export`, `Version` erhöhen |
| Etwas mit Zeit | `server/Cooldowns.cs`, `server/Buffs.cs` |
| Zwei Spieler im Test | Schritt mit `FromA()` in `server/SelfTest.World.cs` |
| Befehle im Spiel | `server/Game.Commands.cs`, Liste in `docs/COMMANDS.md`. Neue Befehle dort und in `Help` eintragen |

### Fallen, die schon Zeit gekostet haben

- Die Sackgassen am Ende von `STAND.md` gelten für alle Aufgaben.
- Die Namen in `share/enum_protocols` stehen **nicht** in der Reihenfolge der Nummern. Von einem Namen kommt man so nicht zur Zahl, nur über das Modul.
- Wahrheitswerte als echte Wahrheitswerte schicken. 0 gilt in Lua als wahr.
- Fehlt dem Client ein Wert in einer Tabelle, bricht oft die ganze Oberfläche ab. Alle Felder schicken, die das Listing liest.
- Bewegungen brauchen eine durch 16 teilbare Zeit. Sonst verwirft der Client sie ohne Meldung.
- `tabellen.js`: `T.read(p, tiefe)` gibt Wert **und** nächste Position zurück. Zeilen können leer sein. Verschachtelte Tabellen brauchen Tiefe 4 oder mehr.
- Der Selbsttest zeigt nur, dass der Server zu unserer Lesart passt. Dazwischen können Qi, Buff-Enden und andere Meldungen eintreffen.
- Nach dem Start des Clients ist das Bild oft erst schwarz. Fenster noch einmal nach vorn holen, bevor man tippt oder klickt.

## Vorarbeit

### 0.1 Code für Parallelarbeit teilen: erledigt am 25.12.2026

Selbsttest und erzeugte Spieldaten sind gleich wie vorher, der echte Client meldet sich an. Den Eintritt in die Welt, Chat und Kartenwechsel nach dem Umbau hat der Test von B1 am Client bestätigt.

So kommt eine neue Aufgabe in den Code, ohne den anderen Spuren in die Quere zu kommen:

- **Nachrichten:** eigene Datei `server/Game.<Thema>.cs` mit einer Methode, die `true` zurückgibt, wenn sie die Nachricht kennt (Vorbild `Game.Shops.cs`).
  Dazu eine Zeile in `Game.Handle`. Für Rahmen, die keine Skriptnachrichten sind, ebenso in `Game.HandleNative` (Vorbild `Game.Fight.cs`).
  Trifft die Bedingung hinter einem `case` nicht zu, wird das nächste Thema gefragt, am Ende steht „is not answered yet“ im Protokoll.
- **Zustand je Spieler:** ein Objekt je Thema in `Connection`, keine einzelnen Felder.
- **Speichern:** neuen Teil des Charakters auch in `IStorage.Parts` (`server/Storage.cs`) eintragen, sonst geht er an den Client. Dazu eigene Spalten oder Tabellen in `server/Database.cs`.
- **Selbsttest:** eigene Datei `server/SelfTest.<Thema>.cs` und eine Zeile in `SelfTest.Run`. Alle Schritte teilen sich eine Verbindung und laufen nacheinander,
  zusammen höchstens 60 Sekunden (heute etwa 15).
- **Spieldaten:** in `server/Content.cs` eine Methode je Ausgabedatei (`WriteItems` …), eine Zeile in `Export` und eine eigene Zeile in `Depths`.

## Spur A: Welt und Quests

### A1 Quests mit eigenem Ablauf: gemeinsame Regel, erledigt am 25.12.2026

1464 Quests hatten eigene Skripte auf dem Server, die der Client nicht enthält. `quest_target` nennt aber je Schritt NPCs oder ein Gebiet (`TargetCustomProgresses…`, siehe `PROTOKOLL.md`).

- **Regel:** Schritt erfüllt durch Ansprechen eines der NPCs oder Erreichen des Orts. Code: `Step` und `Goals` in `server/Content.cs`, Zielart `TargetCustom` mit `Goal.Step` in `server/Quests.cs`,
  Test `server/SelfTest.Scripted.cs`.
- **Zahlen:** geladen 2418 → 2940, spielbar 1415 → 1721, keine vorher spielbare Quest ist verloren. Von den 816 Quests beider Gruppen sind 516 geladen, dazu kamen 6 gewöhnliche. Die übrigen verlangen unter anderem ein Lager
  oder ein Ereignis, haben NPCs ohne bekannten Standort oder nichts, womit sie beginnen.
- **Für A2:** 275 geladene Quests haben weder Auftraggeber noch Vorgänger und beginnen deshalb nie. Hinter ihnen hängen viele andere, hinter 4699 allein 284, hinter 931 sind es 76, hinter 4745 sind es 67, hinter 1369 sind es 39.
  Dort zuerst ansetzen.
- `prop_npc_interactable` in `new_npcs` trennt Gesprächspartner nicht sauber von Gegnern. Auch NPCs, mit denen man redet, stehen dort oft auf 0.

### A2 Die übrigen eigenen Quests: erledigt am 25.12.2026

- Drei Datenregeln in `server/Content.cs`: Abgabe-NPC bietet an, was sonst nie beginnt; Quests ohne NPC mit Zielen beginnen und enden von selbst; unprüfbare Ziele entfallen.
- Ergebnis: geladen 3691, spielbar 3684 (vorher 2940 und 1721). Liste der Ersetzungen und Lücken in `docs/QUESTS.md`.
- Offen für A3: 847 Quests fehlt der Standort eines NPCs.

### A3 Standorte von NPCs, Gegnern, Händlern und Objekten: erledigt am 26.12.2026

- Quellen und Anteile in `STAND.md`, Aufbau in `PROTOKOLL.md` unter „Standorte“. Code: `PlaceTheRest`, `AreaOf` und `HuntingGround` in `server/Content.cs`.
- Offen, falls genauere Orte gebraucht werden: Die Zwischensequenzen unter `asset/cutscene/*.xml` enthalten Figuren mit Position, erkennbar nur am Namen der
  Modelldatei. `path_infos` ist weiter keinem NPC zuzuordnen. Questobjekte und die meisten Gegner stehen geschätzt.

### A4 Beute: gebaut am 26.12.2026, Prüfung am Client offen

Gebaut in `Loot.cs` und `Game.Loot.cs`, Stand in `STAND.md`, Tabellen und Nachrichten in `PROTOKOLL.md` unter „Beute“. Würfeln und Zuteilen nach Einstellung der Gruppe sind gebaut (`Drops.cs`). Offen: am Client prüfen. Die Punkte unten waren die Vorgabe.


- `item_source` (8150 Zeilen, Feld `itemdrop_source`), `catalog_drops`, `trail_drop`, `items`. Mengen und Häufigkeit stehen meist nicht im Client, unsere Werte als geraten vermerken.
- Der Kampf gibt Beute heute direkt in die Tasche (`Items.Drop`). Fenster und Verteilung in der Gruppe: Module `drop` und `team` (Nachrichten 111 und 181), erst nach B1.
- **Fertig, wenn** ein besiegter Gegner am Client passende Beute gibt. Das hat dort noch nie jemand gesehen.
- Was fällt, steht als Daten in Tabellen, nicht im Code.

### A5 Berufe: Sammeln, Herstellen und Kochen am Herd gebaut am 26.12.2026

- Gebaut: `Crafting.cs`, `Game.Crafting.cs`, Nachrichten in `docs/PROTOKOLL.md`. Sammeln, Umwandeln, Veredeln, Lernen (Lehrer, Rolle, Quest) und Herstellen aller 340 angezeigten Rezepte aus `recipe`. Am Client noch nicht gesehen.
- Gebaut: freie Zutatenkombinationen im Kochfenster (`cook_recipe`, Nachricht 525), ein Herd neben den Handwerksstationen und Prüfung von Zutaten, Brennstoff und Platz vor und nach dem Ladebalken. Gemüseeintopf am echten Client hergestellt.
- Offen: Zusatzwerte beim Kochen (`cook_pool`), gelernte Kochrezepte (88 vom Client), Farbstoffe (18), Berufsstufen und Erfahrung (`craft_exp`, `master_exp`, `first_craft_exp`, Eigenschaft 405, Fenster `Life`), davon hängt die Größe der Materialtasche ab, sowie `upgrade` und kritische Ergebnisse. Prüfstand am echten Client in `docs/STAND.md`.

Ausgangspunkte:

- `recipe` (1299), `cook_recipe` (157), `cook_pool`, `material`, `upgrade`. Module `item/recipe`, `item/cook`, `item/material`, Fenster `RecipeStudy`, `Cook`, `Life`.
- Vorbild sind Läden und Tasche: Zutaten prüfen, abziehen, Ergebnis geben. Die Wirkzeit (`chant_time`) braucht den Balken `SingBar`.
- Der erste Durchstich (ein Rezept bis zum fertigen Gegenstand am Client) kann Hilfe von Opus brauchen.

### A6 Ausrüstung verbessern und reparieren: Kern gebaut am 26.12.2026

Gebaut: Verstärken (256), Verzaubern (369), Abnutzung und Reparieren (52) in `Forge.cs` und `Game.Forge.cs`, siehe `STAND.md` und `PROTOKOLL.md`. Am Client noch nicht gesehen.

Offen (Opus, mittel), in dieser Reihenfolge:

1. **Woher das Material kommt.** Spieler bekommen es bisher aus Quests (67116965), den Rezepten der Berufe und der Beute einiger Karten. Kein Händler verkauft es. `item_source` nennt für manche Verzauberungen den Laden 37 und für 67116967 den Laden 11, beide gibt es noch nicht. Für 263 der 628 Verzauberungen nennt der Client keine Quelle.
2. **Fassungen und Edelsteine:** Client 239 (Platz, Fach, {[Fassung]={…}}) für einfache und 547 für höhere, Antwort 351 ohne Werte. Unsere Ausrüstung hat noch keine Fassungen: `socket_prop` ist eine Liste von `{sock_mask}` und entsteht beim Erzeugen, Regeln in `equip_rand_mother` (`socket_distribution_idx`, `socket_count`). Tabellen `gems`, `gem_generics`, `gem_collection`, Grenzen `gem_enchant_lv_max.gem_max_lv`.
   `Upgrade` braucht dann ein weiteres Feld und die Datenbank eine Spalte in `character_items`, `letter_items` und `auctions`. Alte Stücke haben keine Fassungen: entscheiden, ob sie welche bekommen.
3. **Bestimmen** (69): Unsere Ausrüstung ist immer schon bestimmt. Erst nötig, wenn Beute unbestimmt fallen soll.
4. **Verfeinern** (`refine_cost`): Der Knopf des Clients sendet nichts, vermutlich nie fertig geworden. Zerlegen (`equip_breakinfo`) ist nicht untersucht.
5. Ausrüstung über Stufe 315 hat keine Werte in den Tabellen. Rechnung in `server/Equips.cs`, Erzeugung im Client in `share/item_logic/equipment_generate`.

## Spur B: Miteinander

### B1 Gruppen: erledigt am 25.12.2026

Offen geblieben: die Beuteverteilung wirkt noch nicht (siehe `drop`), geteilte Belohnung und Bitte um Aufnahme sind am Client ungeprüft.

- `nachrichten.js team`: 23 empfangen, 35 gesendet. Anfragen (195), Antwort (508), Austritt (131), auflösen (9), entfernen (420), Leitung (125).
  Der Client bekommt den Stand über 241 (`team_sync_msg`), 572 (gegründet), 557 (Anfrage), 39 (beigetreten), 739 (ausgetreten), 288 (entfernt), 702 (Leitung), 183 (Mitglied).
- Listing `modules/team/team.luac.txt` ist lang. Mit 241 anfangen, dort steht der Aufbau der Gruppe.
- Neue Datei `server/Teams.cs`. Danach Gruppenchat (Kanal 2), Punkte auf der Karte (747), geteilte Erfahrung und Questzähler, Zeichen über Gegnern (331 und 33).
- Offline-Mitglieder und Kartenwechsel mitdenken: Die Gruppe gehört zur Figur und nicht zur Verbindung.
- **Fertig, wenn** zwei Clients auf einem PC eine Gruppe bilden, sich im Gruppenfenster sehen, chatten und einer wieder austritt.

### ~~B2 Handel zwischen Spielern~~ erledigt

Am Client bestätigt ist der Tausch. Abbrechen (505), Ablehnen (290), Entsperren (314), Herausnehmen (164) und Kartenwechsel während des Handels kann ein Testlauf (T) nebenbei prüfen.

### B3 Post: gebaut am 26.12.2026

- `Mail.cs`, `Game.Mail.cs`, Nachrichten in `docs/PROTOKOLL.md`. Am Client noch nicht gesehen.
- Für das Auktionshaus (B4): `Mail.FromServer` schickt Geld und Gegenstände an jeden, auch an Abgemeldete. Innerhalb von `IStorage.Together` aufgerufen, wird es mit dem Rest in einem Schritt gespeichert.
- Offen: Briefpapiere (75), Post an die Gilde, Sperre im Kampf.

### B4 Gilden: Kern, Stufen, Aufgaben und Bank gebaut am 26.12.2026, Rest offen (Sonnet)

- `nachrichten.js guild`: 78 empfangen, 54 gesendet, 14 Dateien. Der Aufruf heißt dort `__send`.
- Kern fertig: `Guilds.cs`, `Game.Guilds.cs`, `SelfTest.Guilds.cs`, Nachrichten in `docs/PROTOKOLL.md`. Am Client noch nicht gesehen, das zuerst prüfen.
- Neues baut darauf auf: `Guilds.Mine(c, Recht)` prüft Gilde und Recht, `Load` liest neu, `SaveGuild` speichert alles, `TellAll` sagt es den Mitgliedern. Ein neuer Wert braucht eine Spalte in `guilds` (neuer Datenbankschritt).
- Klein und einzeln machbar: umbenennen (333), Leiter absetzen (74), Übergabe mit Frist (155, 191), Lager (443), Post an die Gilde, ein neuer Stufenaufstieg sofort in der Liste.
- Stufen, Fähigkeiten, Aufgaben und Bank: gebaut am 26.12.2026 (`Guilds.Growth.cs`, `Guilds.Bank.cs`, `GuildRules.cs`). Neue Wirkung einer Fähigkeit: Nummer in `GuildRules.Works` aufnehmen und dort, wo sie zählt, `Guilds.Has` fragen. Neue Aufgabe: `Guilds.Count` mit ihrer Nummer aufrufen, etwa für Dungeons und Bosse.
- Offen (Sonnet): Protokoll (vom Client 355 und 289, vom Server 14 und 638), Reparaturkasse der Gilde (484, 708), Aufgaben für Dungeons, Arena und Land.
- Gildenland, Gildenboss und Gildenkrieg (`guild_land`, `guild_boss`, `guild_cannon`) erst nach C4 und C6.

### B5 Auktionshaus: gebaut am 26.12.2026

- `AuctionHouse.cs`, `Game.Auction.cs`, `Goods.cs`, Nachrichten in `docs/PROTOKOLL.md`. Am Client noch nicht gesehen.
- Offen: Zeitkarten (Spielzeit gegen Silber) und die Beuteverteilung, die der Client im selben Modul führt.

### B6 Housing (Opus, groß, in vier Schritten)

Umfang: 23 Dateien, rund 20000 Zeilen Listing, 64 Nachrichten zum Client, 43 vom Client. Jeder Schritt ist eine eigene Sitzung.

1. **Eigenes Grundstück betreten:** Modul `home/home` und `home/home_scene`. Kaufen 72 und 564, Eintritt in die Karte. Zuerst klären, welche Karte das Haus nutzt und
   ob ihre Umgebung im Archiv liegt (`homeland_templates`, `galaxy…`, `scene`). Davon hängt alles Weitere ab.
2. **Möbel stellen, drehen, entfernen, speichern:** Modul `home/itemplace`, hauptsächlich Nachricht 21. `home_objects` (1287) mit Größe und Grenzen.
3. **Herstellen und Ausbauen:** `home_recipe_templates` (2117), `home_recipe_learn_templates` (1026), 220 und 423, Lager und Stufen (`facility_templates`, `home_templates`), Anbau (414, 86, 99, `seed_templates`).
4. **Besuch und Vorlagen:** andere Spieler zulassen (495, 552), Baupläne (245, 555), Vorlagen (`home_prefab`), Türen und Licht (156, 493).

Schritt 3 kann nach 1 und 2 an Sonnet gehen. Mehrere Ausgaben derselben Karte gibt es seit C4: `Instances.Open("house:…", Ankunft, 0, …)` und dann `GoTo` mit `Place.Copy`. Sicht, Kampf, Chat und Handel trennen danach von selbst. Zu ändern sind für Häuser `Belongs` (wer bleiben darf), `scene_type` in `World.LoadScene` (bei Kopien fest 1) und das Wegräumen leerer Kopien.

## Spur C: Kampf und Technik

### C1 Konten, Passwörter, Schutz für den Internetbetrieb: gebaut am 25.12.2026

Aufbau in `AGENTS.md`, Stand und Lücken in `STAND.md`, Anmeldung in `PROTOKOLL.md`. Noch offen:

- Am echten Client bestätigt: Anmeldung, Abweisung mit Meldung, Laufen, Springen, ein Kampf und ein Kartenwechsel mit einem Verwalterkonto. Offen: einmal länger mit einem gewöhnlichen Konto spielen (Reittier, Läden, Bank, Quests, Gruppe) und die Zeilen „Rule: …“ in `server.log` durchsehen.
- ~~Zweite Prüfung des Codes, Internet-Modus, TLS für das Spiel, Linux~~ erledigt am 25.12.2026, Anleitung in `HOSTING.de.md`.
- Echtes Spiel über `tunnel.ps1` und gegen einen Linux-Server (ungepackte Pakete), danach zwei PCs in verschiedenen Netzen. Ports und Firewall nur mit dem Projektinhaber.
- LAN erfordert beim Start ausdrücklich `-Lan` bzw. `--lan`. Die Einstellung `lan: true` allein lässt den Server lokal mit Passwortpflicht laufen.
- Der Server bestimmt seinen Modus. Der Starter fragt `--status` oder vor dem ersten Start `--start-info` ab. Beim Test auch mit anderen Einstellungen als beim Start erneut beitreten.
- Neue Aufgaben (Handel, Post, Gilden) halten sich an Regel 10 in `AGENTS.md`.

### C2 Mehrspieler-Feinschliff (Opus, mittel)

- ~~Sichtweite statt ganzer Karte, eindeutige Namen, Test mit 50 Spielern~~ im Selbsttest bestanden. `Game.Sight.cs` führt Zellen je Karte. `SelfTest.Sight.cs` prüft alle 50 Spieler über eigene Verbindungen.
- **Offen mit zwei Clients:** Auf Karte 5 im Stand drehen, springen, über 120 Meter auseinander und wieder auf 100 Meter heranlaufen. Sichtbarkeit, Buffs und Umgebungschat prüfen, auf Abstand flüstern. Beim Erstellen einen bereits belegten Namen versuchen.
- ~~Typ 16 und 18 untersuchen~~ gelesen am 26.12.2026: Beide werden nicht gebraucht, 18 würde der Client nach unserem Typ 14 sogar verwerfen (`PROTOKOLL.md`, Bewegungen). Gefehlt hat das Ende von Sprung und Aufladen (Typ 19), das kommt jetzt an.
- ~~Ziel des Ziels, Heilzahlen, neue Stufe sofort bei Freunden und Gilde~~ gebaut, im Selbsttest bestanden.
- **Ebenfalls offen mit zwei Clients:** Endet der Sprung des anderen sauber, bricht eine aufgeladene Fähigkeit bei ihm rechtzeitig ab, zeigt das Zielfenster das Ziel des Ziels (Spieler und Gegner), schaut der andere sein Ziel an, erscheint die grüne Zahl beim Heilen.
- Nicht gebaut: Beute in der Gruppe würfeln und zuteilen, Lasttest über längere Zeit (nur nach Rückfrage beim Projektinhaber).

### C3 Kampf ausbauen (Opus, groß)

- Eigene Angriffe je Gegner statt 2154 für alle. `monster_action` (1387) enthält Bewegungen, `ai_data` in der Übersicht nur Nummern. Welcher Gegner welche Fähigkeit hat, wurde noch nicht gefunden. Suchstellen: `new_npcs`, `combat/skill`.
- Buffs von Gegnern, Schaden und Heilung über Zeit, Schilde, Bedingungen (`condition_type`), Geschosse (`projectile`, 578).
- Fähigkeiten lernen: 273 aktiv, 523 passiv (35 Auswahl ist gebaut). Tabellen `skill_upgrade` (596), `skill_choice` (104), `passive_skill` (2007). Leiste umlegen: Modul `shortcuts`, Eigenschaft 430.
- Lesbar im Client: `combat/compute_result_system`, `combat/buff/<Nr>`, `combat/skill/<Nr>`, `combat/recovery`. Wie Attribute zu Werten werden, steht dort nicht.
- Der Buff aus „Gravitational Pull“ ist ein gutes Beispiel für Wirkungen aus Skripten.
- Einfaches Monsterverhalten als Daten in Tabellen, nicht im Code.

### C4 Dungeons: Kern gebaut am 26.12.2026

- Gebaut: Kopien der Karte je Gruppe (`Instances.cs`), Eingänge, Betreten, Verlassen, Zurücksetzen, Tod, Rückkehr vor den Eingang. Stand und Test in `STAND.md`, Nachrichten in `PROTOKOLL.md`. Am Client noch nicht gesehen.
- Offen, in dieser Reihenfolge: am Client prüfen, vor allem Ankunftspunkte und Boden; Beute je Schwierigkeit (`Loot` nimmt immer die niedrigste); gewöhnliche Gegner (ihre Plätze stehen nicht im Client); Bosse ohne Platz im Client.
- Nicht begonnen: Gruppensuche (Modul `queue`, `dungeon_enter` mit `ReplenishPlayer` und `QueueStatusSyncOff`), Begleiter (viertes Feld beim Betreten), Sperrzeiten und gespeicherter Fortschritt für Raids. Stärke und Verhalten der Bosse gehören zu C5.
- Nicht möglich: 1051, 1053, 1055, 1059, 1060, 1061 und 1071 haben ihren Eingang auf Karte 33, deren Umgebung im Client fehlt.

### C5 Bosse (Opus für die ersten zwei, danach Sonnet, groß)

- Die Abläufe der Bosse lagen auf dem Server. Im Client liegen Namen, Beschreibungen (`catalog_boss_list`, `catalog_skill_list`), Fähigkeiten und Warnungen (`CombatEventMonitor`). Die Abläufe müssen wir nachbauen, sie werden nicht originalgetreu.
- Eine Beschreibung in Daten (Phasen bei Lebensprozent, Fähigkeiten, Abstände), zwei Bosse als Vorlage. Weltbosse stehen in `world_boss` (29) mit Karte und Koordinaten und eignen sich als erste.
- Auch das Verhalten einfacher Gegner gehört in diese Daten, nicht in den Code.

### C6 PvP (Opus, mittel)

- Zuerst das Duell: Modul `duel` (5 empfangen), dann Angriffe zwischen Spielern in `Fight.cs`. Die Formel nimmt dort `pvpratio1`.
- Arena danach: `arena_queue` (262), `pvprank`, `pvp5v5rank`, Modul `queue`. Braucht C4 (Instanzen).

## Shop, Reiten und Datenbank

Vom Projektinhaber freigegeben am 25.12.2026. Reihenfolge: SQLite, dann S1, S2, S3. Der Lasttest kommt später. Alles am Shop ist **pro Server
einstellbar** (an oder aus, Waren, Preise, Startguthaben, wie man Währung verdient), Vorgabe für das Startguthaben ist 2000. **Keine Anbindung an echte
Bezahldienste.** Namen, Preise oder Bilder aus dem Client kommen nie ins Repository.

Stand der Funde: am 25.12.2026 aus Skripten und Tabellen gelesen, **nichts davon am Client ausprobiert**. „Vermutung“ heißt: beim Bauen zuerst prüfen.

### D0 SQLite als Speicher: erledigt am 25.12.2026

Charaktere und Konten stehen in `data/players.db`, Beschreibung in `docs/DATABASE.md`. Guthaben und Käufe aus S1 gehören als neuer Schritt in `Database.Steps`. Was zwei Dinge zugleich ändert
(Geld weg, Ware da), kommt in einen Teil oder in `Together()`. **Weltdaten** (Quests, NPCs, Beute, Waren) kommen nicht in diese Datei, sondern später in eine eigene.

### S1 Shopfenster mit Waren, Guthaben und Kleidung: gebaut am 25.12.2026, Prüfung am Client offen

Gebaut in `Mall.cs` und `Game.Mall.cs`, Nachrichten in `PROTOKOLL.md` unter „Shopfenster und Kleiderschrank“, dort steht der neuere Stand als hier. Offen ist nur der Versuch am Client (Liste in `STAND.md`).
Für S2: Reittiere brauchen Reiter 5 und eine eigene Prüfung in `Mall.Check`, das neue Feld gehört in `Mall.Good`. Für S3: `Mall.Parse` prüft die Warenliste, geladen wird sie bisher nur beim Start.

Ziel: Das originale Shopfenster zeigt die Waren des Servers, jede Figur hat ihr Startguthaben, man kauft ein Kleidungsstück, behält es und zieht es an.

**Wo was im Client steht**

- Die Warenliste mit Preisen schickte früher der Server. Im Client wurde keine Warentabelle gefunden.
- Logik in `modules/shoppingmall` (vor allem `mall_updata.lua`, dazu `shoppingmall.toc` mit allen Exporten, `exterior_equip.lua`), Anzeige in `addons/ShoppingMall`,
  Aussehen allgemein in `modules/exterior`.

**Nachrichten**

| Richtung | Nummer | Bedeutung | Sicherheit |
|---|---|---|---|
| Client → Server | 177 (mit `Version`), 317, 339, 28, 31 | `requestGoodsList`, zusammen geschickt. 28 auch für Gutscheine | gelesen |
| Server → Client | 778 | Warenliste, fünf Werte: Waren, zwei Tabellen (vermutlich Kaufzähler), Version, Tauschliste der Punkte | Vermutung (aus der Reihenfolge der Funktionen) |
| Server → Client | 745 | Kaufzähler | Vermutung |
| Client → Server | 34 | `SubmitOrderList`: 1, zu zahlender Betrag, gebundene Münzen, Liste (`id`, `num`, `price`, `customID`, `item_class`, `class2`, `face_data`), Gutschein, Geschenkziel | gelesen |
| Server → Client | 306 | Ergebnis der Bestellung, 0 ist Erfolg, Fehlernummern stehen am Anfang von `mall_updata.lua` | gelesen, Nummer am Client prüfen |
| Server → Client | 140 | Werbebanner (`on_banner_list`) | gelesen |
| Server → Client | 414 | Anmeldung mit `coins_remain` und `bind_coins_remain`. Wir schicken heute 0 (`Game.Characters.cs`) | gelesen |
| Server → Client | 368 | Guthaben ändern (`modules/net`): 2. Wert Münzen, 5. Wert gebundene Münzen | gelesen |
| Client → Server | 90, 322, 429, 170, 327 | Anprobieren, Anlegen und Speichern des Aussehens (`exterior_equip`, `exterior_control`) | gelesen |
| Server → Client | 102, 371, 736, 56, 705, 177, 437, 263, 355 | Stand des Aussehens (`exterior_updata`) | Bedeutung noch nicht gelesen |

**Felder je Ware** (Funktion, die 778 liest): `id`, `name`, `icon`, `tips`, `class` (Reiter), `class2`, `customID` (Aussehen, Reittier, Begleiter oder Möbel),
`itemID`, `item_class`, `price`, `discount_price`, `price_desc`, `BuyMoneyType` (Vorgabe 1), `sort`, `theme_sort`, `home_sort`, `marks` (mit `#` getrennt),
`max_count`, `limit_count`, `can_present`, `can_pay`, `disable_bind`, `gifts`, `relate_ids`, `extra_param`, `stars_price`, `restrict_coupon`,
`show_date_start`, `show_date_end`, `discount_count`, `discount_group`, `discount_date_start`, `discount_date_end`, `theme_date_start`, `theme_date_end`.
Ohne Preis über 0 lässt der Client die Ware weg.

Reiter (`class`): -1 Themen, 0 Startseite, 1 Outfits, 2 Frisuren, 3 Anhänger, 4 Gesicht, 5 Reittiere, 6 Sonstiges, 7 Wohnsitz, 8 Waffen, 9 Festkleidung,
10 Fußspuren, 11 Begleiter.

Währungen laut Client: Münzen (通宝), gebundene Münzen, Punkte (积分, eigener Punkteshop, Eigenschaft 373), Kristallstaub (尘晶, eigener Shop, Eigenschaft 329,
Bestellung 286). Punkte bestellt man mit 533.

**Kleidung in den Tabellen:** `exteriors` (3431 Zeilen, `klass` ist der Platz, `suite_ids` fasst Sets zusammen, dazu Geschlecht und Klasse).
In `items` steht beim Kleidungsstück `effects.Effect_exterior` = Nummer des Aussehens. Zeilen erben über `__index`, vor dem Lesen zusammenführen.

**Zu bauen:** Waren als Daten im Datenordner (nur Nummern und Preise), Einstellungen je Server, Guthaben je Figur oder Konto mit 2000 Start,
Verwalterbefehl zum Vergeben, Verdienstregeln, Kauf prüfen (Regel 10: Preis, Guthaben und Besitz rechnet der Server), Besitz speichern, Aussehen an alle in Sichtweite.

**Fertig, wenn** am Client ein Kleidungsstück gekauft, getragen und nach einem Neustart noch vorhanden ist und ein zweiter Client es sieht.

### S2 Reiten und Fliegen, danach Mounts in den Shop (Opus, groß, am unsichersten)

**Gebaut am 25.12.2026** in `Mounts.cs`, `Game.Mounts.cs` und `Fight.Mounts.cs`, Mounts im Shop über `mount` in `data/shop.json`. Der neuere Stand steht in `PROTOKOLL.md` unter „Mounts“. Offen ist der Versuch am Client (Liste in `STAND.md`).

- Module `item/collection` und `bind`. Client → Server 85 benutzen, 53 aufwerten. Server → Client 63, 245, 215, 773, 261, 558, 277, 41, 713, 587, 471 (Sammlung),
  484, 542, 770 (Binden). Welche davon zum Aufsteigen nötig sind, zuerst lesen.
- Reittiere: Tabelle `collection` mit `klass` 8 (99 Zeilen, Name in `hierarchy`, `ride_buff`, `ui_show`), `ride_action` (71). `subklass` 802 ist vermutlich
  flugfähig, 801 am Boden. Der Gegenstand dazu hat `effects.Effect_mount` = Nummer in `collection`.
- Aufsitzen setzt den Buff `ride_buff`, sein Skript liegt in `combat/buff/<Nr>`. Vermutung: `!buff <Nr>` zeigt schon etwas, das ist der billigste erste Versuch.
- `Game.Rules.cs` begrenzt das Tempo mit geratenen Werten. Beim Fliegen mit einem gewöhnlichen Konto nach „Rule: …“ in `server.log` sehen.
- **Fertig, wenn** ein gekauftes Reittier am Client läuft und fliegt und ein zweiter Client es sieht. Erst danach Reittiere als Waren anbieten.

### S3 Shop-Verwaltung im Browser mit Monatsangeboten: gebaut am 26.12.2026

Start mit `shop.cmd`, Code in `ShopAdmin.cs`, `ShopArt.cs` und `server/shopadmin/`, Stand in `STAND.md`. Die Punkte unten waren die Vorgabe.

- Oberfläche für den Serverbetreiber: Waren mit Namen und Bild sehen, in den Shop legen, Preise und Zeiträume setzen. Nur lokal erreichbar und mit Verwalteranmeldung.
- Zeitlich begrenzte Angebote kennt das Fenster selbst (`show_date_*`, `discount_date_*`, `limit_count`).
- Deutsche und englische Namen: `data/tables/locale/de.tab` und `en.tab` im Archiv (Spalten Nummer, Original, Übersetzung). Schlüssel ist der Text in `L("…")`.
- Bilder: Atlanten `asset/interface/Resource/image/bigicon_exterior*.xml` mit `.dds` (TexturePacker), für Reittiere `bigicon_ridebg*`. In welchem Atlas die
  kleinen Symbole der Gegenstände liegen, ist noch zu suchen. Alles wird beim Betreiber aus seinem Client erzeugt, nach `data/`.

### L Lasttest mit 300 und mehr simulierten Spielern (Opus, mittel, später)

Vorbilder sind `server/Bot.cs` und `server/SelfTest.Sight.cs` (50 Verbindungen). Messen: Antwortzeiten, Speicher, Schreiblast der Datenbank, viele Spieler an einem Ort.

Zuerst messen, dann umbauen. Kandidaten, die beim Lesen aufgefallen sind (nicht gemessen), stehen unter „Konzepte aus TrinityCore“, Zeilen Raster und Parallel.

### Sackgassen zum Shop

- Keine Warenliste und keine Preise im Client suchen.
- Eine fehlende Herkunft in `item_source` kennzeichnet keine Shopware. Von 700 Kleidungssets haben nur 10 eine Herkunft. Bei Reittieren ist es nur ein Hinweis.
- `exterior_config` ist keine Tabelle. Die Tabellen heißen `exteriors`, `collection`, `collection_item_source`, `exterior_chip_sheets`, `exterior_random_box`, `ride_action`.

## Weitere Vorgaben

- **Admin-Befehle:** ein paar Ränge (etwa Spieler, Helfer, Spielleiter, Verwalter), jeder Befehl nennt seinen Mindestrang (heute nur Verwalter oder nicht, `Game.Commands.cs`, `Accounts.cs`).
- **Datenbank:** Schema mit Versionen und automatischer Aktualisierung, erledigt mit D0 (`Database.Steps`).

## Konzepte aus TrinityCore

Am 25.12.2026 gezielt im Code gelesen (Stand `9ad22a3`, nichts gebaut oder ausgeführt). TrinityCore steht unter GPL: **nur Ideen, keinen Code und
keine Datenbankinhalte kopieren.** King will nur das Gute übernehmen und, wo es etwas Moderneres gibt, das Modernere.

| Thema | Dort | Bei uns | Urteil |
|---|---|---|---|
| Raster | `Grids/`: Gitter von 533 m mit 8×8 Zellen, nur Gebiete um Spieler sind aktiv. Sichtbarkeit wird gesammelt in Abständen geprüft, nicht bei jedem Schritt (`Map::ProcessRelocationNotifies`) | Spieler haben schon Zellen (`Game.Sight.cs`). NPCs und Gegner gehen kartenweit an jeden, `Fight.Reached` durchsucht bei jedem Treffer die Gegner aller Karten | **Moderner:** kein zweites Gitter. Gegner je Karte ablegen, dann nach Messung NPCs in dieselben Zellen. Laden und Entladen von Gebieten weglassen, unsere Daten passen in den Speicher |
| Parallel | `MapUpdater`: Threadpool, eine Aufgabe je Karte, danach warten alle aufeinander. Vorgabe ist 1 Thread. Jede Nachricht ist als thread-sicher eingestuft oder nicht | Verbindungen laufen schon auf mehreren Kernen, aber `Game._world`, `Fight._lock` und `Game._lock` gelten für alle Karten | **Moderner, nur bei Bedarf:** Sperren je Karte oder eine Nachrichtenschlange je Karte (`Channel`), kein eigener Threadpool mit gemeinsamem Takt. Hilft nicht, wenn alle am selben Ort stehen |
| Datenbankversionen | `Updater/`: SQL-Dateien, eine Tabelle merkt sich Name und Prüfsumme | SQLite in Arbeit (D0) | **Moderner:** `PRAGMA user_version` und nummerierte Schritte im Server, jeder in einer Transaktion, vorher die Datei sichern. Prüfsummen weglassen |
| Welt und Spieler getrennt | Eigene Datenbanken für Konten, Charaktere, Welt | `data/content` wird aus dem Client erzeugt, Charaktere liegen getrennt | **Übernehmen, schon fast da:** Welt bleibt erzeugte Dateien, in SQLite nur Spielerdaten. Eigene Werte (Beute, Bosse) in eigene Dateien, die ein neues `Content.Version` nicht überschreibt |
| Beute | `Loot/LootMgr`: Zeilen mit Chance, Gruppe (höchstens eines daraus), Menge von bis, Verweis auf gemeinsame Listen, nur mit Quest, Raten je Güte | 30 % auf genau einen Gegenstand (`Items.Drop`) | **Übernehmen** (A4), als JSON mit Feldnamen, nur Nummern |
| Bedingungen | `Conditions/`: ein Format für Beute, Dialoge und mehr | Je Stelle eigene Prüfung | **Klein übernehmen:** wenige Arten (Quest läuft, Stufe, Klasse), erst wenn die zweite Stelle sie braucht |
| Monsterverhalten | `SmartAI`: Zeilen aus Ereignis, Aktion, Ziel und Phase | Alle Gegner gleich (`Fight.Act`) | **Moderner** (C3, C5): wenige Ereignisse (Kampfbeginn, Leben unter x %, alle x Sekunden) und Aktionen (Fähigkeit, Helfer rufen, Text), lesbares JSON statt nummerierter Parameterspalten. Schwere Bosse dürfen C# sein |
| Standorte | Spawnpunkte mit Wiederkehrzeit, Gruppen und Zufallsauswahl | Geraten, feste Zeit | **Übernehmen** (A3): Wiederkehrzeit je Punkt. Gruppen und Zufall erst für seltene Gegner |
| Instanzen | Karte plus Kopienummer (`MapManager::CreateMap`), Fortschritt getrennt davon (`InstanceLockMgr`) | Karte plus Kopie, leere werden weggeräumt | **Übernommen** (C4). Sperrzeiten und gespeicherten Fortschritt erst für Raids |
| Rechte | `Accounts/RBAC`: Rollen, einzelne Rechte, verbieten und erlauben, je Realm | Verwalter oder nicht | **Weglassen**, stattdessen Ränge (siehe oben). RBAC lohnt erst mit einem größeren Team |
| Grenzen je Nachricht | `WorldSession::DosProtection`: Höchstzahl je Nachricht und Sekunde, dann protokollieren, trennen oder sperren | Grenzen für Datenmenge, Chat und Fähigkeiten, teure Nachrichten werden gebremst (`IsHeavy` in `Game.cs`) | **Schon da:** neue teure Nachrichten (Post, Auktion) dort eintragen |

Passt nicht: Klassenbaum der Spielobjekte, Aktualisierungsfelder und Nachrichten (alles WoW), MySQL, DBC-Dateien, Wegfindung aus eigenen Kartendaten
und das C++-Skriptsystem.

## Tägliche Quests (niedrige Priorität, klein bis mittel, Einschätzung)

Offen. Knopf und Fenster für tägliche Quests, wie es sie im Spiel normalerweise gibt. Mögliche Einnahmequelle für die Shop-Währung (S1). Noch nicht untersucht.

## T Tests im Spiel (Sonnet, klein, immer nur einer)

Offene Prüfungen stehen in `STAND.md` unter „Gebaut, aber nur im Selbsttest geprüft“. Wichtigste zuerst:

1. Beute von Gegnern, Heilzauber, Betäubung im Kampf
2. Eine Sammelquest mit Gegnern und eine Quest „NPC ansprechen“
3. Tasche: teilen, stapeln, wegwerfen. Gegner über Stufe 37
4. Kartenwechsel über die Reisepunkte, Chatkanäle Karte, Welt und Flüstern
5. LAN mit einem zweiten Rechner, nur mit dem Projektinhaber

Vor jedem Test `gujianol.log` leer oder die letzte Zeile merken, danach neue Fehler vergleichen. Bekannte Meldungen stehen in `STAND.md`.

## Vergessene Funktionen (Bestandsaufnahme 25.12.2026)

Aus Menü, Tastenbelegung, Modulen und Nachrichten des Clients, abgeglichen mit dem Server und `server.log`. **Nur gelesen, nichts am Client probiert.**
Größe und Modell sind Einschätzungen. Nummern sind Nachrichten vom Client, wenn nichts anderes dabeisteht.

### Zwei Befunde, die viel erklären

- **Laufen und Sitzen hängen an zwei Dingen:** einem Schalter (wie beim Gleiten) und, mindestens beim Sprint, dem Eintrag in den gelernten Fähigkeiten (Eigenschaft 490).
  `combat/combat_require` nennt 979 für den Sprint (1000001, 1000002, 1000019), 981 für das Sitzen (1000003) und 982 für das langsame Fallen (1000060 bis 1000062).
  980 ist dem Namen nach der Sprint auf dem Wasser, 984 das Fliegen. `Combat.Learned` enthält 1000001, 1000003, 1000060 und auch die Sprünge 1000011 und 1000012 nicht.
  **Vermutung:** Geht das langsame Fallen oder der Doppelsprung nicht, zuerst diese Einträge ergänzen. Der Sprint in `control/logic_move` prüft 490 nachweislich, und nur außerhalb des Kampfs. Eingebaut am 25.12.2026 (Einträge und Schalter 979 bis 982), am Client noch nicht geprüft.
- **Nachricht 467 ist ein Sammelkanal** (`RemoteInvokeToServer`: Skriptdatei, Funktionsname, Werte). Rund 280 Funktionen der Fenster laufen darüber, etwa Antworten auf Partnergesten
  und Reitangebote, Wiederbelebungsknopf, Dungeon betreten, „im Wohnsitz festgesteckt“, Lehrstunden und Ereignisse. Der Verteiler steht seit dem 26.12.2026 in `server/Game.Windows.cs` und schreibt unbekannte Funktionen ins Protokoll.
  Beantwortet sind der Wiederbelebungsknopf und die Wahl bei Schere, Stein, Papier. Weitere kommen einzeln dazu, wenn ihr Ablauf belegt ist.

### Liste

Stand: **geht**, **teilweise**, **fehlt**, **offen** (nicht geprüft, ob der Client es allein kann). Was schon eine Aufgabe hat, steht nur mit Verweis da.

| Funktion | Stand | Größe | Modell | Fundstelle |
|---|---|---|---|---|
| Sprint (Dauerlauf außerhalb des Kampfs) | fehlt | klein | Sonnet | Schalter 979, Eigenschaft 490, `control/logic_move` |
| Sitzen und Meditieren (Erholung) | fehlt | klein, Erholung mittel | Sonnet | Schalter 981, Fähigkeiten 1000003/1000004, `control_skill` (`rest`) |
| Langsames Fallen, Doppelsprung | teilweise | klein | Sonnet | siehe oben, `vocation_dodge_templ` |
| „Festgesteckt“: sich selbst zurücksetzen | erledigt, am Client bestätigt | klein | Sonnet | 352, Bestätigung im Systemmenü (`UIOption`) |
| Einstellungen merken (Oberfläche, Chatfenster, HUD) | erledigt, am Client bestätigt | klein | Sonnet | 274, 422, 462, 390, Eigenschaften 388, 389 und 460–462 |
| Fähigkeitenleiste umlegen und merken | gebaut, Laden am Client bestätigt | klein | Sonnet | 109, 334, 487, Antwort 139, Eigenschaften 422, 426 und 430 |
| Tutorial und Hilfen merken | fehlt | klein | Sonnet | 78, 284 (**Vermutung:** sie kommen sonst immer wieder) |
| Gesten und Emotes (`/…` im Chat, Menü) | gebaut (29 Gesten und Schere, Stein, Papier), am Client offen | klein bis mittel | Sonnet | `emotion_act`, `modules/emotion`, Schalter 2329/2332. Offen: `/smile` und der Satz im Chat, Freischalten der Klassengrüße. Umarmen, Tragen, Fingerherz und Kniekissen sind nicht belegbar, siehe `STAND.md` |
| Foto, Bildschirmfoto, Spieler und NPCs ausblenden | offen | klein | Sonnet | Tasten in `input_default_keys`, vermutlich rein im Client |
| Wiederbelebung mit Auswahl | gebaut (am Ort, am Reisepunkt), am Client offen | klein | Sonnet | `RevivePanel`, 467 `OnPlayerClickReviveButton`. Offen: gegen Geld, durch andere Spieler, Lager |
| Freunde, Ignorieren | gebaut, am Client offen | mittel | | `Friends.cs`, siehe „Freunde und Ignorierte“ in `PROTOKOLL.md` |
| Notizen und Gruppen für Freunde, Stimmung | fehlt | klein | Sonnet | 553, 463, 280, 480, 25, 458 |
| Titel | fehlt | klein bis mittel | Sonnet | `title`, 500, 184, Eigenschaften 436, 175, 176 |
| Porträts und Visitenkarte | fehlt | klein bis mittel | Sonnet | 4, `visitingcard` 410, 332, 251, Eigenschaften 105, 394 |
| Rangliste | fehlt | mittel | Sonnet | `ranklist`, Fenster `RankList` |
| Erfolge | fehlt | groß | Opus | `achieve`, `achieve_list`, Eigenschaften 437 bis 440 |
| Ruf und seine Läden | fehlt | mittel | Sonnet | `repute`, `reputation`, 141, 447 |
| Reparieren | gebaut | klein | | 52, siehe A6 |
| Zerlegen, Herausziehen | fehlt | klein bis mittel | Sonnet | 437, 519, 329 |
| Kontobank | fehlt | klein | Sonnet | 17, 421, 546, Vorbild Bank |
| Sterne-Talente (Stufenfortschritt) | fehlt | groß | Opus | `galaxy` 408, 492, `galaxy_sheets` |
| Meisterschaft wechseln, Kernfähigkeiten, Restseiten | gebaut, Wirkung der Glyphen im Kampf fehlt | mittel | Opus | `combat` 35, 294, 378, 492; 535 fehlt, gehört zu C3 |
| Tägliche Aufgaben, Aktivitätskalender, Belohnungen | fehlt | groß | Sonnet nach dem 467-Verteiler | `PracticeRouteNew`, `ActivityRun`, siehe „Tägliche Quests“ |
| Begleiter und Haustiere | fehlt | groß | Opus | `pet` (11 Nachrichten), `pets` |
| Würfeln um Beute | gebaut, am Client offen | klein bis mittel | Sonnet | `drop` 160, 138, nach A4 |
| Gruppensuche, Schlachtzug, Abstimmungen | fehlt | mittel | Sonnet | `party`, `commando`, `team_vote` über 467 |
| Meister und Schüler | fehlt | mittel | Sonnet | `social` 83, 207, 365, `Mentoring` |
| Angeln, Rangliste der Fische | fehlt | mittel | Sonnet | `fishing` 524, `player_fishing` |
| Sammlung „Zehn Inseln“, Bücher, Biografien, Musik | fehlt | mittel | Sonnet | `collection`, `book`, `biography` 490/228, `Gramophone` |
| Nachrichtenmarken in der Welt, Flaschenpost, Fingerherz | fehlt | je klein bis mittel | Sonnet | `shadow_point`, `drift_bottle`, `finger_heart` |
| Kartenspiel, Geheimreiche, Kampf-NPCs, Erkundung, Ereignisse | fehlt | groß | später | `consolecard`, `fairyland`, `fightnpc`, `explorer`, `activities/` über 467 |
| Mounts | Reiten und Bewegung der Tiere bestätigt, Fliegen am Client offen | | | S2 |
| Frisuren | in Arbeit | | | eigene Aufgabe |
| Post | gebaut, am Client offen | | | B3 |
| Auktion, Gilden, Housing, Dungeons, Duell, Arena, Berufe | Auktion und Berufe gebaut, Dungeons im Kern gebaut, Rest fehlt | groß | | B4, B5, B6, C4, C6, A5 |

### Empfohlene ersten fünf

1. Sprint und Sitzen, dabei langsames Fallen und Doppelsprung mit prüfen.
2. ~~„Festgesteckt“ (352)~~ am Client bestätigt, siehe `STAND.md`.
3. ~~Einstellungen und Fähigkeitenleiste merken~~ gebaut. Ablegen per Ziehen am Client noch offen, siehe `STAND.md`.
4. ~~Verteiler für 467 mit Protokoll, danach Wiederbelebungsfenster und Partnergesten~~ gebaut, am Client offen, siehe `STAND.md`.
5. ~~Freunde- und Ignorierliste~~ gebaut, am Client offen, siehe `STAND.md`.

## Noch nicht geplant

Entscheidungen für den Projektinhaber: Lizenz, Veröffentlichung, Internetbetrieb.
