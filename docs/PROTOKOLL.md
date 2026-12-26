# Protokoll

Gelesen aus `gujianol.exe` und den darin gepackten Skripten. Was davon bestätigt ist, steht in `STAND.md`.
Maßgeblich ist im Zweifel der Code in `server/`.

## Verbindung

1. Der Server schickt 64 Bytes Begrüßung (`Hello` in `Crypto.cs`). Daraus entsteht der XTEA-Schlüssel.
2. Pakete vom Client: u16 Länge, mit einem laufenden Zähler verknüpft, dann verschlüsselte Daten. Länge 0 ist ein
   Ping mit 8 Bytes, der beantwortet werden muss.
3. Pakete zum Client sind zusätzlich mit Oodle Network komprimiert. Vor den Daten steht die Rohlänge
   (1 Byte, ab 0xFC: 0xFC und u16).
4. Darin liegen Rahmen: 4 Bytes Kopf (Länge 24 Bit, Typ verknüpft mit der Länge), dann der Inhalt.
5. Der erste Rahmen des Clients ist die Anmeldung (Typ 0): 16 Bytes Wörterbuch-Kennung, 6 Bytes Netzwerkadresse
   (wird nicht protokolliert), dann Pickle-Werte. Antwort: `ok`, danach Nachricht 414.

   Bei Ablehnung steht dort statt `ok` ein Text wie `error auth-failed`. Die Liste mit den Meldungen dazu steht im Skript
   `modules/net/net` (am Client gesehen: „Account authentication has failed.“). Das Ticket ist der erste Pickle-Wert, das Konto der dritte.

## Anmeldung vor dem Spielstart (eigene Erfindung, nicht vom Original)

TLS auf Spielport + 100, eigenes Zertifikat (`data/login-certificate.pfx`), geprüft über den SHA-256-Fingerabdruck. Eine Zeile JSON hin:
`{"op":"login","account":"…","password":"…"}`, `op` auch `register`. Eine Zeile zurück: `{"ok":true,"ticket":"…","account":"…"}` oder `{"ok":false,"error":"…"}`
mit `invalid`, `name`, `password`, `wait`, `taken`, `wrong`. Höchstens 1024 Bytes und 10 Sekunden, 10 falsche Versuche in 5 Minuten je Adresse.
Die Antwort auf eine gelungene Anmeldung nennt auch, ob das Spiel TLS braucht (`"tls":true`, nur im Internet-Modus).

Die eigene Verschlüsselung des Spiels schützt nicht gegen Mithörer: Der Schlüssel folgt aus der Begrüßung, die offen über die Leitung geht. Im Internet-Modus
spricht der Spielport deshalb nur TLS mit demselben Zertifikat. Darin läuft das unveränderte Protokoll. Beim Spieler übersetzt `tunnel.ps1`.

## Pakete ohne Oodle

Ist die gepackte Länge gleich der Rohlänge, liegt das Paket ungepackt vor. So schickt es auch die Oodle-DLL selbst, wenn Packen nichts bringt. Ohne die DLL
(Linux) schickt der Server alles so. Die DLL liest das fehlerfrei (20000 Pakete im Versuch). Am echten Client ist es für lange Pakete noch nicht gesehen.

## Rahmentypen

| Richtung | Typ | Bedeutung |
|---|---|---|
| beide | 0 | Skriptnachricht: Pickle mit Nummer und Werten |
| Client | 0xFF | Skriptnachricht an den Login-Teil |
| beide | 2 | Zeitabgleich |
| Client | 3 | Karte geladen, Spieler will eintreten |
| Client | 4 | Spielwelt verlassen, Antwort 330 |
| Client | 5 | `CTS_PROTOCOL_QUERY_ACTOR_POS`, 18 Bytes: i64 id eines NPCs, der Rest ist unbekannt |
| Client | 6 | Filter für Akteure: i32 Art, i32 Anzahl, dann i64 ids. Kommt auch beim normalen Eintritt, für weit entfernte NPCs. Deutung aus `net_manager_send_sync_filter` |
| Client | 8 | Bewegung, 200 Bytes: i64 Zeit, i32 x, y, z, ab Byte 25 vermutlich i16 Blickrichtung in Grad |
| Client | 9, 10 | Fähigkeit (siehe Kampf) und Ende des Aufladens, 165 Bytes. Anfang wie Typ 8 |
| Server | 7 | Akteur erscheint: i64 id, u8 Art (1 Spieler, 2 NPC), u8 255, u32 Vorlage, Eigenschaftsblock |
| Server | 8 | Akteur vollständig: i64 id |
| Server | 9 | Akteure verschwinden: nur i64 ids hintereinander |
| Server | 10 | Eigenschaften ändern: i64 id, dann ein Eigenschaftsblock. Bestätigt |
| Server | 13 bis 19 | Bewegungen anderer Akteure, siehe unten: 13 Richtung, 14 zu einer Position, 15 Kampf, 16 Sprung, 17 Halt, 18 Drehen, 19 Ende des Aufladens |
| Client | 10 | Ende einer gehaltenen Fähigkeit (`CTS_PROTOCOL_MOVE_FINISH_CHARGE`), 165 Bytes, nur der Kopf wie bei Typ 9. Laut `server.log` auch rund 30 ms nach jedem Sprung (1000011, 1000012) |

## Zwischensequenzen

Gelesen in `modules/cutscene/cutscene_priv`, am Client noch nicht geprüft.

- Server 289: Name aus der Tabelle `cutscene`, Länge in Millisekunden (0: die eigene), sofort starten, überspringbar. Geschlecht steckt im Namen (`_male`, `_female`).
- Server 153: abbrechen (ein Wahrheitswert).
- Client 303: die Sequenz ist zu Ende, `false` wenn abgebrochen.

## Pickle

Erstes Byte: Anzahl der Werte. Ist das oberste Bit gesetzt, folgen drei Bytes mit der Zahl geteilter Tabellen.
Eine Nachricht, die mit 0xFF beginnt, ist LZ4-gepackt.

Kennungen: 0 nil, 1 wahr, 2 falsch, 3 bis 6 Ganzzahl mit 1/2/4/8 Bytes, 7 double, 8/9/10 Text mit u8/u16/u32 Länge,
11 Tabelle (u32 Länge des Listenteils, Werte, dann Schlüssel und Wert bis nil), 12 NULL, 13 Objekt, 14/15/16
Verweis auf eine frühere Tabelle. Objekt `LString` plus Code wie `L("清渊")` ist ein Text, den der Client übersetzt.

## Teilkarten (Eigenschaft 227)

Manche Karten haben mehrere Bilder (Tabelle `submaps`, `mapResoure` ist `Bild_links_oben_Breite_Höhe`, oben ist das größte y). Welches die Minimap zeigt, sagt der
Server mit Eigenschaft 227: die unteren 12 Bit des Schlüssels in `areas`, bis zu fünf hintereinander. 0 ist die ganze Karte. Gelesen in `MapRaderEvent` und
`GetSubMapByLogicArea`, am Client auf Karte 5 bestätigt.

## Eigenschaftsblock

Je Eintrag u16 = Nummer | Kennung << 12, dann der Wert. **Die Kennungen sind andere als bei Pickle:**
1 falsch, 2 wahr, 3 bis 6 Ganzzahl, 7 double, 8 vier floats, 9/10/11 Text, 12/13/14 Pickle.
Eine abgelehnte Eigenschaft bricht den Rest des Blocks ab. Alle Namen: `node analyse/werkzeuge/eigenschaften.js`.

| Nr. | Bedeutung |
|---|---|
| 1, 45 | Name, Titel |
| 16 | Position x, y, z, Blickrichtung |
| 304, 300 | maximale Lebenspunkte, Anteil (double) |
| 305, 301 | maximales und aktuelles Mana |
| 466 | gesammelte Reittiere (Liste) |
| 468 | freigeschaltete Reisepunkte `{[id]=true}` |
| 15 | tot |
| 36, 222 | Waffenart, Ausrüstung `{[platz]=vorlage}`. Ohne Waffe meldet der Client „Unarmed“ und schickt keine Fähigkeit |
| 67, 70, 253 | Lebensbalken: im Kampf, immer, Figur ist im Kampf |
| 430 | Leisten `[meisterschaft 0/1][konfiguration][leiste][platz]={type=1, id=gruppe}`, dazu `singleBars` |
| 7 | Meisterschaft (Kampfart), 0 oder 1 |
| 491 | Glyphen `{study={[id]=true}, [meisterschaft 1/2][konfiguration]={point_used, [id]=true}}` |
| 492 | Glyphenpunkte |
| 494 | Auswahl im Fähigkeitsbuch `[meisterschaft 1/2][konfiguration]={[auswahl]=1 bis 3}` |
| 1015 | Meisterschaft darf gewechselt werden |
| 1386 | gewählte Konfiguration je Meisterschaft `{1 bis 5, 1 bis 5}` |
| 427, 428, 491, 496 | Gesichtsvorlagen (`maxCount`, `currentIndex`), Seiten, Namen der Konfigurationen. Fehlen sie, bricht die Oberfläche beim Eintritt ab |
| 490, 493 | aktive und passive Fähigkeiten `{[id]=stufe}` |
| 1221 | Verhältnis zum Spieler, -1 feindlich |
| 1098, 1099 | Art des Akteurs, Vorlage |
| 1325 | Lauftempo in Prozent |

## Nachrichten

### Anmeldung und Charaktere

| Nr. | Richtung | Bedeutung |
|---|---|---|
| 414 | Server | verbunden |
| 402 → 495 | Client → Server | Serverliste: `{[id]=Servername}`, `{[id]=Realmname}` (`group_list`), dann die Zuordnung, `homeland_groups`, eigene Server- und Benutzerkennung. `GetServerName` nimmt den Realmnamen und nur ohne ihn den Servernamen (gelesen). Fenstertitel und Charakterauswahl zeigten am Client trotzdem den Servernamen |
| 292 → 228 | Client → Server | Charakterliste |
| 304 → 628 | Client → Server | Charakter erstellen |
| 270 | Server | Fehlercode als i64, bei vergebenem Charakternamen 5391046069930669593 statt einer Erfolgsantwort 628. Gelesen in `modules/err/err` (EVENT_SERVER_ERROR) und `addons/ActorCreate/CreatePanel`, nur im Selbsttest geprüft. |
| 166 | Client | Charakter löschen |
| 10 → 772 | Client → Server | Charakter wählen, Karte laden |
| 392 | Client | Spiel beenden |

### Welt

| Nr. | Richtung | Bedeutung |
|---|---|---|
| 772 | Server | Karte laden: pid, `{scene_uid, scene_tid, scene_lv, scene_type, is_pvp, is_switch, is_load}`, `{x, y, z, richtung}`, 4706187382722034291 |
| 330 | Server | abgemeldet |
| 97 | Client | Position `{x, y, z}`, jedes Bild |
| 262 | Client | Reise zu einem Punkt: id, optional wahr für das Klassentalent. Antwort 190 nur bei Fehlern |
| 352 | Client | „Festgesteckt“, ohne Argumente. `UIOption` fragt, ob die Figur schwer verletzt werden soll, danach sendet `extra.KillMyselfPlease` die Nachricht. |
| 115 | Client | Chat: Kanal, Text, weitere Daten. Texte mit `/` wertet der Client selbst aus |
| 159 | Client | Ziel: 1 das gewählte Ziel oder 2 der Akteur unter der Maus, dann die uid, 0 für keines (gelesen in `modules/target/target`, im Protokoll gesehen). Die anderen erfahren das gewählte Ziel über Eigenschaft 185 (`prop_sys_target_select`, uid): Zielfenster („Ziel des Ziels“), Raid- und PvP-Leisten und die Blickrichtung des Kopfs lesen sie. Der Server schickt sie für Spieler und Gegner, nur gelesen |

Bewegungen anderer Akteure (Rahmentyp 13 bis 19, aus dem Programmcode gelesen): Alle beginnen mit i64 id, u8 Art des Kopfes. Ist diese größer als 0,
folgen i64 Zeit in Millisekunden, i32 x, y, z und i16 Blickrichtung. **Die Zeit muss durch 16 teilbar sein**, sonst
verwirft der Client die Bewegung ohne Meldung. Danach kommt der eigene Teil, und der Rahmen muss genau aufgehen:

- 14 (zu einer Position): i64 x, y, z, Blickrichtung, i16 Tempo, i16 unbekannt, u16 Schalter, u8 Art (1 mit Wegsuche), i32 Wegnummer (-1 keine), u8 unbekannt.
  Bestätigt mit Tempo 500 (Laufen, Einheiten je Sekunde), Schalter 0x20, Wegnummer -1 und Zielpunkt einen Schritt voraus.
  Im Selbsttest kommt auch das Drehen im Stand mit gleicher Start- und Zielposition und neuer Blickrichtung an. Beim Sprung wird die Fähigkeit 1000011 über Typ 15 weitergegeben. Typ 14 übernimmt die Höhe aus Nachricht 97 ohne Vorausberechnung. Ob das die Animationen auslöst, ist am Client offen.
  Bewegungsfähigkeiten: Der Client verweigert sie still, solange der passende Schalter nicht über 0 steht: `prop_switch_jump` (975), `_dodge` (976), `_double_jump` (977), `_triple_jump` (978), `_fall_down` (982, für 1000060 bis 1000062), gelesen aus `combat/combat_require`. Welche Fähigkeit je Klasse gemeint ist, steht in seiner Tabelle `vocation_dodge_templ` (Sprung 1000011, Doppelsprung 1000012, Dreifachsprung 1000018, Ausweichen je Klasse).
  Schalter 4 schaltet die Wegsuche ein, 0x20 überspringt eine Prüfung. 0x80 und 0x400 hängen weitere Werte an.
- 19 (Ende des Aufladens): kein eigener Teil, der Kopf genügt. Bei anderen Akteuren beendet es die gehaltene Fähigkeit (`on_finish_charging`).
- Was der Client gerade ausführt, entscheidet, was danach noch gilt (Tabelle 142EFBA90 im Programm, nur gelesen). Während eines Sprungs verwirft er Typ 14, deshalb schickt der Server den Landeplatz 0,5 Sekunden nach dem Anhalten noch einmal.
  Typ 18 gilt nur im Stillstand oder nach Typ 13, nach Typ 14, 15 und 17 verwirft er es. Drehen im Stand bleibt deshalb bei Typ 14. Bewegungen, die älter sind als die letzte ausgeführte, verwirft er ebenfalls.
- 17 (Halt): u8 Art
- 13 (Richtung): u8 Richtung, dann fünf i16: Blickrichtung, Abweichung, Neigung und Tempo-Anteile. Die Reihenfolge der letzten drei ist nicht gesichert.

Kampf: Rahmentyp 9 hat 165 Bytes Kopf (Zeit, Position, Richtung ab Byte 25, der Rest unbekannt), dann i32 Fähigkeit, i64 Ziel (0 ohne Ziel), u8 Schalter
und bei gesetztem Schalter vier floats, dann drei floats Zielpunkt, float Richtung, u16 unbekannt, u16 Länge und Zusatztabelle, zwei floats, i64. Rahmentyp 15 ist
derselbe Teil hinter dem üblichen Kopf der Bewegungen. Trefferform in `instant_effect`: `range_type` 1 Einzelziel, 2 Kreis, 3 Sektor (Radius,
Winkel), 4 Rechteck (Länge, Breite). `effect_type` 1 bis 4 Schaden, 5 Heilung, 9 Mana. Nummer 348 (Server) meldet den Treffer: wer, wen, immun, verfehlt, kritisch, gekontert (echte Wahrheitswerte, denn 0 gilt in Lua als wahr; die Änderung der Lebenspunkte ist bei Schaden negativ, positiv erscheint sie als grünes „+…“, gelesen in `addons/Combat/CombatConsoleStyleNumber`),
Änderung der Lebenspunkte (negativ), Art und Nummer der Quelle, zwei unbekannte, Dauer und Richtung eines schweren Treffers, geteilter Schaden, drei
unbekannte, Effekt (muss es geben, sonst Skriptfehler), eins unbekannt.

Chat: Der Client schickt 115 (Kanal, Text, Ziel). Der Server verteilt 378 (Kanal, Absender, Text, Empfänger), auch an den Absender. Absender ist
` [link type="player" pid="…" name="…" vocation="…" gid="1"] `, Sonderzeichen im Namen als `\ddd` (dezimal). Kanäle: 0 Umgebung, 1 Flüstern,
2 Gruppe, 3 Instanz, 4 Karte, 5 Welt, 6 Gilde.

Für andere Spieler verwendet der Server auch während des Laufens 7 und 8 zum Einblenden und 9 zum Ausblenden. Nur Kanal 0 folgt dieser Sichtweite. Die Entfernungen sind eigene Serverregeln.

Quests nach Klasse: `vocation` ist eine Bitmaske, Bit 0 ist Klasse 0.

Ablauf des Kartenwechsels: Der Server entfernt mit Rahmentyp 9 alle Akteure, auch den Spieler selbst. Fehlt das, behält der
Client die alte Figur an den alten Koordinaten und meldet Rahmentyp 3 zweimal. Dann schickt der Server 772, der Client lädt und meldet Rahmentyp 3, der Server schickt
Spieler und NPCs wie beim ersten Eintritt. Positionen, die dazwischen eintreffen, gehören zur alten Karte.

Für 352 schickt der Server den schwer verletzten Zustand über Typ 10 (Lebensanteil 0 und Eigenschaft 15 auf 1). Danach kommt das Fenster zur Wiederbelebung, siehe „Fensterknöpfe“. Am Reisepunkt geht es über 772 weiter und der Server speichert die neue Position. Bei fehlendem Rückkehrpunkt verwendet der Server den Startort der Klasse. Karte 2050 sperrt der Client im Menü, der Server prüft das ebenfalls. Zuschauer und bestimmte Raid-Instanzen prüft bisher der Client. Der Ablauf nach der Anfrage ist eine eigene Serverregel. Auf Karte 3006 am Client bestätigt, damals noch mit automatischer Wiederbelebung nach fünf Sekunden.

### Oberfläche und Schnellleisten

| Nr. | Richtung | Bedeutung |
|---|---|---|
| 274 | Client | Die Spieleinstellungen als Tabelle mit `Version` und unter anderem `tShortcutBar`. Eigenschaft 388. |
| 422 | Client | Chatfenstereinstellungen als Tabelle mit `version` und `tabSetting`. Eigenschaft 389. |
| 390 | Client | HUD-Profil wählen, mit einem Wahrheitswert. Eigenschaft 460. |
| 462 | Client | HUD-Profil speichern: zweites Profil (Wahrheitswert), Layouttabelle. Eigenschaften 461 und 462. |
| 109 | Client | Die separate Gegenstandsleiste als MessagePack-String. Eigenschaft 422. |
| 334 → 139 | Client → Server → Client | Meisterschaft (0 oder 1), Leiste (1–23), Platz (1–12), Eintrag oder `nil` zum Leeren, gemeinsam genutzte Leiste (Wahrheitswert). |
| 487 | Client | Meisterschaft (0 oder 1), Maustaste (1 oder 2), Fähigkeitsgruppe. Eigenschaft 426 `[Meisterschaft 1/2][Konfiguration][Taste]`. |
| 35 → 326 | Client → Server → Client | Auswahl im Fähigkeitsbuch: Auswahl, Nummer (1 bis 3), Meisterschaft (1 oder 2), Konfiguration. 326 trägt dasselbe und muss vor der Änderung von 494 kommen. |
| 294 | Client | Glyphe an oder aus: Nummer, Wahrheitswert, Meisterschaft (1 oder 2), Konfiguration (der Client schickt `nil`), NPC. Antwort ist Eigenschaft 491. |
| 492 | Client | Meisterschaft wechseln (1 oder 2). Antwort ist Eigenschaft 7. |
| 378 → 479 | Client → Server → Client | Konfiguration wechseln: Meisterschaft (1 oder 2), Konfiguration (1 bis 5). |

Eigenschaft 430 enthält `[Meisterschaft][Kampfkonfiguration][Leiste][Platz]` und `singleBars[Leiste][Platz]`. Welche Kampfkonfiguration aktiv ist, steht in 1386. Einträge tragen `type` und je nach Art `id`, `uid` oder `nSlot`. Einstellungen erscheinen nur beim eigenen Akteur. Alle Änderungen stehen je Figur in `characters.preferences` und kommen beim Welteintritt zurück. Grenzen des Servers (eigene Regel): 274, 422 und 462 je höchstens 16 KB, 3000 Werte und 7 Ebenen, 109 höchstens 4 KB. Einträge der Leiste prüft er auf Art, Platz und Klasse. 334 wird nur bei Annahme mit 139 beantwortet.

### Quests

Status: 0 unbekannt, 1 nicht annehmbar, 2 annehmbar, 3 angenommen, 4 abgabebereit, 5 abgegeben.

| Nr. | Richtung | Bedeutung |
|---|---|---|
| 154 | Server | aktive Quests und Bitfeld der erledigten |
| 379 → 546 | Client → Server | verfügbare Quests einer Karte `{[id]={npc}}` |
| 11 | Client | NPC ansprechen oder Objekt benutzen: uid |
| 356 | Server | Dialog: `quest_accept` oder `quest_submit`, id, Name, Symbol, uid, Vorlage, Text, Belohnung |
| 307 → 636 | Client → Server | annehmen |
| 100 | Server | Fortschritt |
| 172 → 480, 231 | Client → Server | abgeben |
| 382 → 528 | Client → Server | Wegpunkte |
| 345 | Client | Dialog geschlossen |

Ziele stehen in der Questvorlage als `<Art><Nummer>` mit `Num`, `Description`, `Hint`, `TraceScene` und im Fortschritt als
`{[Art]={Stand je Nummer}}`. Arten: `TargetMonster`, `TargetDialog`, `TargetItem`, `TargetItemUse`, `TargetGear` (Objekt),
`TargetRegion` (Ort), `TargetCustom` (Serverskript, bis zu vier, Zielwert in `Max` statt `Num`). Bestätigt sind `TargetGear`, `TargetRegion` und `TargetCustom`. Die Zielwerte stehen in der Tabelle
`quest_target`, je Art bis zu drei. Schritte der Serverskripte heißen dort `TargetCustomProgressesTrace…`: `Npcs` mit Vorlagen unter 1 (unter 2 Namen einzelner Figuren),
`Scene` und `Triggers` mit dem Namen eines Gebiets, in wenigen Fällen mit Koordinaten `x,y`. Die Gebiete selbst (`data/tables/maps/<Karte>/triggers.tab`) fehlen im Client. Einen erreichten Ort erkennt der Server selbst aus Nachricht 97.

NPC-Kennungen im Spiel (uid) sind bei uns 100000 + Vorlage.

### Gegenstände

Umsetzung in `server/Items.cs`. Kennung einer Vorlage: `Art << 24 | Nummer` (5 Waffe, 6 Rüstung, 7 Schmuck, 8 Taschenerweiterung). Datensatz: `ver`,
`uid`, `tid`, `count`, `level`, `bind` (2 gebunden), bei Ausrüstung `equip_prop`.

Plätze: 1 aktuelle Ausrüstung, 2 Tasche, 3 Bank, 4 Taschenerweiterungen, 5 Bankerweiterungen, 6 Questgegenstände, 7 Währungen, 8 Gegenstände der Karte,
9 bis 18 Ausrüstungssets, 19 Bonustasche, 20 Kartenausrüstung, 24 virtuell.

| Nummer | Richtung | Zweck |
|---|---|---|
| 399, 494 | Server | ganze Tasche, ganze Bank |
| 12 | Server | Änderungen `{loc, slot, ins, crt/add}`: 0 neu, 1 Anzahl ändern, 2 entfernen, 8 Meldung |
| 1 | Server | Bank öffnen: uid des Lagerverwalters |
| 646 | Server | Größe der Bank |
| 611, 752, 446 | Server | tauschen, zusammenlegen, teilen |
| 96, 35 | Server | Größe der Tasche, getragenes Set |
| 258 | Client → Server | verschieben (uid, von, Platz, nach, Platz) |
| 434, 395 | Client → Server | anlegen, ablegen |
| 222, 198, 140, 502 | Client → Server | teilen, zusammenlegen, wegwerfen, benutzen |
| 127, 298 | Client → Server | Set wechseln, Set benennen |
| 69 | Client → Server | Ausrüstung identifizieren (Ort, Platz), noch ohne Antwort |

Bestätigt sind 399, 12, 611, 96, 35, 395, 258, 502 und 127, der Rest ist gelesen. Beim Verschieben heißt Platz -1: der Server wählt. Sortieren ist beim Client eine Folge von 258. Eigenschaften: 222 sichtbare Ausrüstung, 369 Geld in Silber
(1000 Silber sind 1 Gold), 401 nutzbare Sets als Bitmaske, 416 Namen der Sets.

### Beute

Die Tabellen des Clients nennen Beute nur für 270 Gegner (vor allem Bosse): `item_source.scene_source` („Karte*Schwierigkeit:npc_id={…}“) und
`catalog_drops` (`difficulty`, `npc_id`, `tidlist` als „Art_Nummer“) decken dieselben NPCs ab. Der Server nimmt `scene_source` und je Gegner die
niedrigste Schwierigkeit, weil er keine Schwierigkeiten kennt. Von den 675 Arten von Gegnern, die heute stehen, haben 19 eine solche Liste.
Wie oft und wie viel fällt, steht nicht im Client. Unsere Regeln: `server/Loot.cs`, `data/loot.json`.

| Nummer | Richtung | Zweck |
|---|---|---|
| 489 | Server | `pid, {uid, tid, num}`: der Client schreibt „X erhält Gegenstand ×n“, nur bei Mitgliedern der eigenen Gruppe (`drop_pick_msg`). Mit `uid` 0 gibt es keinen Gegenstand am Boden. Gelesen, am Client offen |
| 37 | Server | Würfelfenster: `{uid, tid, num, bind, state, roll_time, disp_time, operate_time, roll_end, disp_end}`, Zeiten in ms, `*_end` als Serverzeit (`drop_roll_msg`) |
| 160 | Client → Server | `uid, Wahl`: 0 passen, 1 Bedarf, 2 Gier. Bei Zeitablauf schickt der Client selbst 0 |
| 178 | Server | `pid, {uid, tid}, Wahl, Punkte`: Chatzeile zu jeder Antwort |
| 777 | Server | `pid des Gewinners, {uid, tid, num}` |
| 28 | Server, an den Leiter | Zuteilfenster: `Gegenstand, pid des Verteilers, [pids], {pid: {index, voc, name}}`; `index` ist der Platz in der Gruppe |
| 138 | Client → Server | `uid, pid`: zuteilen |
| 55 | Server | `{uid, tid, num}, pid`: zugeteilt; pid 0 heißt, niemand nimmt ihn, das Fenster geht zu |
| 753, 352, 170 | Server | Besitzerhinweis, leer im Client, Gegenstände am Boden. Werden nicht gesendet |

Einstellungen der Gruppe (`Teams`): `drop_type` 1 jeder für sich, 2 verteilen; `disp` 2 Würfeln, 3 Leiter verteilt; `roll` ist die Güte (0 grau bis 6 orange), ab der entschieden wird.
Alles aus den Skripten gelesen, am Client noch nicht gesehen.

### Läden

Umsetzung in `server/Shops.cs`. Waren je Laden stehen in der Tabelle `item_source` (`shop_source`), Preise in `items`.

| Nummer | Richtung | Zweck |
|---|---|---|
| 606 | Server | Laden öffnen: `{name, type, repair_coef, purchase_restrictions_info, repurchase_items, is_debris_shop, goods}`, uid, Laden. Ware: `{id, tid, price, shop_id, bundle}` |
| 29 | Client → Server | kaufen: uid, Laden, Ware, Anzahl, Platz oder -1, Preis |
| 158 | Client → Server | verkaufen: uid, Laden, Gegenstand, **Platz in der Tasche** (immer der ganze Stapel) |
| 340, 219 | Server | Rückkaufliste: vorne anfügen, Eintrag entfernen |
| 287 | Client → Server | zurückkaufen: uid, Laden, Eintrag, Platz |
| 219 → 53, 361 → 82 | Client → Server | Händler und andere Orte einer Karte |
| 52, 447, 141 | Client → Server | reparieren, Laden öffnen, Rufwaren. Noch ohne Antwort |

Bestätigt sind 606, 29, 158, 340, 219, 287 und 53. `npc_function` nennt die Symbole: 1 Waffen, 2 Rüstung, 3 Essen, 4 Gemischtwaren, 7 Lager, 8 Bote.

### Shopfenster und Kleiderschrank

Alles aus `modules/shoppingmall`, `modules/exterior` und `modules/net` gelesen, **am Client noch nicht geprüft**.

| Nummer | Richtung | Bedeutung |
|---|---|---|
| 177 → 778 | Client → Server | Warenliste, beim Eintritt. Antwort: {[Nr]=Ware}, Kaufzähler {[Nr]=Anzahl}, Rabattgruppen, Version, Tauschliste (nil) |
| 266, 268 → 368 | Client → Server | Guthaben, 268 alle 30 Sekunden bei offenem Fenster. Antwort: Spielzeit, Münzen, nil, nil, gebundene Münzen, Ende der Karte |
| 28, 31, 90, 317, 339 | Client → Server | Gutscheine, Banner, Statistik, andere Shops. Keine Antwort nötig |
| 34 → 306 | Client → Server | Bestellung: 1, Betrag, gebundene Münzen, Liste {id, num, price, customID, …}, Gutschein, Geschenkziel. 306 mit 0 leert den Einkaufswagen |
| 745 | Server → Client | Kaufzähler |
| 102 | Server → Client | Kleiderschrank: {[Nr]=Eintrag}, private, {[Platz]=Nr}. Muss vor 371 kommen |
| 371, 437 | Server → Client | Stück freigeschaltet, Stück anlegbar (Nr, Eintrag). Nach 437 schickt der Client 429, wenn das Stück beim Kauf anprobiert war |
| 429 → 263 | Client → Server | anziehen: Platz, Nr, Stelle |
| 322 → 355 | Client → Server | ausziehen: Platz |

- Ein dauerhaft gekauftes Stück hat den Eintrag `{formal_act=true, act_uids={}, rubbing_info={}}`.
- Codes von 306: 0 gut, 2 zu wenig Münzen, 4 unbekannt, 20 nicht verschenkbar, 22 nicht im Verkauf, 23 falscher Preis, 24 zu viele, 25 keine gebundenen Münzen, 101 leer, 110 Shop geschlossen, 306 passt nicht, 308 schon vorhanden, 1015 falsche Summe.
- Ware: `id` und `price` müssen Zahlen sein, sonst bricht der Client die ganze Liste ab. `marks` und `relate_ids` müssen Text sein, `class` und `sort` Zahlen. `home_sort` stellt sie zusätzlich auf die Startseite.
  Zeiten als `JJJJ-MM-TT hh:mm:ss` in UTC. Der Angebotspreis gilt beim Client sofort, der Beginn wird nicht beachtet.
- Plätze: 24 Waffe, 25 Kopf, 26 Brust, 27 Hände, 28 Füße, 29 und 30/31 Anhänger, 32 Anhänger (Typ 8), 33 Umhang, 34 Festkleidung, 35 Fußspuren. Der Platz folgt aus `klass` in der Tabelle `exteriors`.
  `gender_restriction`: Bit 1 bis 3 für den Körperbau (`prop_base_skeleton`), `vocation_restriction`: Bit je Klasse.
- In der Charakterauswahl liest der Client dasselbe mit Namen aus jedem Eintrag von 228: `prop_sys_equips`, `prop_sys_show_equip_<Teil>`, `prop_sys_show_exterior` (`pregame_actor`, `UpdataActorModel`). Was fehlt, gilt als „nicht zeigen“.
  Für Umhang, Festkleidung und Fußspuren (141, 143, 144) gibt er dort nichts weiter.
- Sichtbar wird es über Eigenschaft 222 mit denselben Plätzen, dazu 145 (Kleidung zeigen) und 128 bis 144 (Teil zeigen).
- Eigenschaft 377 (Sicherheitssperre): ohne Bit 31 verlangt der Client vor dem Kauf eine Prüfung, die es hier nicht gibt. Wir schicken 2147483648: bekannt, keine Sperre gesetzt.

### Mounts

Aus `modules/item/collection`, `modules/traffic/ride`, `addons/SkillBook/Ride` und `combat/default/buff_default` gelesen. Am Client bestätigt (Karte 5): freischalten, Liste, Favorit, auf- und absteigen, Reiten am Boden. Für den Client sind Mounts Sammlungen (Tabelle `collection`, `klass` 8).

| Nummer | Richtung | Bedeutung |
|---|---|---|
| 713, 587, 471 | Server → Client | beim Eintritt: Sammlung leeren, Liste aus {Nr, Eintrag}, fertig. Eintrag: `clv` 1, `exp` 0, `count` 1, `stamp` Zeit |
| 277, 41 | Server → Client | neu freigeschaltet (Nr, Eintrag, Grund), entfernt (Nr, nicht benutzt) |
| 85 | Client → Server | Sammlung benutzen (Nr): aufsteigen, im Sattel absteigen, oder eine Geste. Die Nummer entscheidet |
| 96 | Client → Server | Buff von Hand beenden (Kennung). Die Reittaste schickt es für den Buff des Mounts |
| 167 → 466 | Client → Server | Favorit an oder aus. Antwort ist Eigenschaft 466, eine Liste von Nummern. Aus ihr wählt die Reittaste zufällig, leer tut sie nichts |
| 542 | Server → Client | auf ein Modell setzen: Figur, Nummer in `model_binds_client`, Bewegungsliste, mit Bewegung, nil. Mit 0 und 0 wieder herunter |

- Aufsteigen schickt nacheinander: Eigenschaften, Buff `ride_buff`, 542, Buff 10105 und bei flugfähigen auf erlaubten Karten 1090064, dann das Tempo. 10105 braucht als eigenen Wert (dritter Eintrag von 567) `{["buff.dwBindID"]=Modell}`.
- Die Bewegungsliste in 542 landet in Eigenschaft 224 und ist eine Nummer aus `monster_action` (Stehen, Gehen, Laufen, Drehen), im Original meist 149. Gelesen aus `asm/state_machines/mount/asm_mount`: Der Reiter spielt
  zum Beispiel `ride_y02_b`, und `model_binds_action_client` nennt unter der `action_id` des Modells die Bewegung des Tiers dazu. Die `action_id` selbst gehört nicht in 542: Dann findet der Client keine Bewegung („not find action set“) oder eine ohne Tier, und es bleibt starr.
  `Content.cs` nimmt die Liste, deren Namen das Tier am besten kennt. Beim Fliegen sucht der Client die Bewegungen selbst (`fly_action`).
- `buff.ride_params`: 1 Modell, 2 Tempo am Boden (Vorgabe 0,8 dazu), 3 Tempo in der Luft (0), 4 Kunststück (1), 5 Ausweichen (0), 6 Spurt (1). Die letzten drei gehen in Eigenschaft 479 bis 481. Das Tempo in der Luft gehört nach dem Skript in 1328 (`prop_move_fly_speed_base`), die lehnt der Client aber ab („unpack prop … set failed“).
- Fliegen lernt man durch eine Quest. Gesichert aus den Tabellen: `item_source` nennt für das Flugschwert (Gegenstand 16777886, Mount 2537) genau die Quests 4891 und 3978 (Klassen 0 bis 5 und 8, sie schließen einander aus), 4293 (6 und 9), 4288 (7) und 5547 (8, auf der fehlenden Karte 3007). `collection` 1331 heißt wie diese Quests und schaltet das Fliegen frei (`prop_switch_add_fly`). Geschlossen: dass die Quest beides gibt. Der Server leitet es aus den erledigten Quests ab (`Mounts.Lessons`, `Game.LearnToFly`).
- Queststufe 38 ist im Spiel als Stufe 2 zu sehen (37 ist die erste). Bis zur Flugquest sind es 32 Quests (Klassen 0 bis 5), 22 (6 und 9), 19 (7) und 17 (8).
- Das Flugskript 1090064 läuft nur, wenn das siebte Feld von 567 true ist. Es setzt 234 und 1331, beobachtet den Zustand 1321 und setzt in der Luft 232, darauf wechselt die Bewegung auf „fly“.
- Eigenschaft 984 schaltet das Fliegen frei, 477 verbietet es auf der Karte (`scene.is_ban_fly`). Bewegungen in der Luft sind 1000115 bis 1000118.
- Abheben (gelesen in `control_move.jump` und im Maschinencode von `move_actor_can_do_jump`): Ist Eigenschaft 234 (freie Bewegung) über 0, heißt die Leertaste „steigen“, sonst springt die Figur. Die Schwerkraft nimmt der Client aus 1330 (normal 20, im Flug 0).
- Abgeleitete Eigenschaften rechnet der Client nicht selbst aus, das ist Sache des Servers. Die Buff-Skripte ändern beim Client nur die Anteile: 1331 zu 1330, 2335 bis 2341 zu den Schaltern 976 bis 981. Beleg vom 26.12.2026: Das Skript von 10105 lief (Absprung 1542 statt 1342), der Doppelsprung blieb trotzdem erlaubt und die Schwerkraft normal.
- Der Server schickt deshalb beim Aufsteigen 976 bis 979 und 981 als 0, mit dem Flugbuff 234 = 1 und 1330 = 0, am Ende wieder 1, 0 und 20.
- „Cannot be used in the current state“ hat drei Fehlercodes: ein Buff sperrt, die Figur ist an ein Modell gebunden, eine Emotion läuft. Auf dem Mount ist es der zweite: Der Doppelsprung 1000012 hat kein `cast_can_be_bind`.
- „not learned“ kommt aus `combat/combat_require`: Die Fähigkeit muss in Eigenschaft 490 stehen, zu `GetSkillTypeInControlMove` gehören oder in ihren Daten `dispense_learn` haben. 1000036 und 1000040 (Landen auf dem Mount) brauchen den Eintrag, 1000115 bis 1000118, 1000124, 1000129 und 2004 nicht.
- Boost im Flug, gelesen aus `control/logic_move`, `combat/skill/1000115`, `combat/buff/1090056` und `combat/recovery`: Vorwärts doppelt oder Ausweichen (Shift) nach vorn schickt Fähigkeit 1000115, wenn Eigenschaft 481 über 0 ist. Der Server gibt darauf Buff 1090056
  (Flugtempo plus 2, also etwa dreifach). Er endet mit 1000116 (Bremsen), 1000124 (am Boden) oder 96 (noch einmal Shift). Er kostet 2 Ausdauer je halbe Sekunde (Eigenschaft 772, Maximum 778), danach ruht 1000115 für 3 Sekunden, bei leerer Ausdauer 5 (Nachricht 548). Ohne Boost kommen je Sekunde 10 % zurück.
- Der Gegenstand nennt die Sammlung in `effects.Effect_mount`. Im Shop ist ein Mount eine Ware mit Reiter 5 und der Sammlung als `customID`. Die Nummern überschneiden sich mit denen der Kleidung, deshalb zählt `id` bei Mounts ab 1000000.

### Fensterknöpfe, Wiederbelebung und Gesten

Gelesen in `addons/RevivePanel`, `addons/SkillBook/Emotion`, `addons/QuickAction`, `modules/emotion`, `emotionaction` und `combat/buff/30000`. Am Client noch nicht gesehen.

| Nummer | Richtung | Bedeutung |
|---|---|---|
| 467 | Client → Server | `RemoteInvokeToServer`: Skriptdatei, Funktion, Werte |
| 714 | Server → Client | `RemoteInvokeToClient`: Addon oder Modul, Funktion, Werte. Geht nur für Funktionen, die in der `.toc` unter `Exports` stehen |

- Wiederbelebung öffnen: 714 `"RevivePanel", "Open", {szNotice, tSelfRevive, tCampRevive, …}`, jeder Knopf mit `bIsEnable`, `szText`, wahlweise `dwCD` (Sekunden, bis er geht) und `dwCostMoney`. Zu mit `"Close"`. Das Fenster schließt sich auch selbst, sobald die Figur nicht mehr tot ist.
- Der Klick schickt 467 `"scripts/common/player.lua", "OnPlayerClickReviveButton", {nReviveType}`: 1 am Ort, 2 am Ort gegen Geld, 3 am Lager (bei uns der Reisepunkt), 4 durch andere, 5 Szene verlassen, 6 zuschauen, 7 bis 13 Sonderorte.
- Am Ort aufstehen: Eigenschaft 300 auf 1, 253 aus, 15 auf 0. Die Bewegung verlässt den Zustand „dead“, wenn sich 15 ändert (`asm_common`, `after_prop_base_dead`).
- Eine Geste ist eine Sammlung (`klass` 5, `subklass` 501) mit `emotionact_id` in die Tabelle `emotion_act`. Sie muss in 587 stehen, sonst bleibt ihr Symbol grau. Benutzt wird sie mit 85.
- Gezeigt wird sie durch Buff 30000 mit laufendem Skript (siebtes Feld von 567) und den eigenen Werten `EmotionAct.dwEmotionActTID` und `EmotionAct.qwStartTimeMS`. Er endet nach `duration`, im Kampf, beim Tod, bei jeder Fähigkeit und bei `stop_when_move` = 1 auch beim Laufen. Ohne Dauer endet er bei erneuter Wahl.
- Schere, Stein, Papier (Sammlung 1454, Bewegung 23): Der Einladende wartet mit dem Wert `EmotionAct.qwTargetUID` und bekommt 714 `"QuickAction", "OpenFingerGuess", uid`. Der andere bekommt 656 mit `tag` `finger_guess` und öffnet das Fenster selbst.
  Die Wahl kommt als 467 `"scripts/emotionaction/finger_guess.lua", "EmotionChooseResponse", uid, 30` (Papier), 31 (Schere) oder 32 (Stein). Haben beide gewählt, zeigen beide diese Bewegung, dazu 714 `"CloseFingerGuess"`. Beim Ablehnen schickt der Client nur 104 (gelesen).

### Gruppen

Gelesen in `modules/team/team` und `modules/msgbox/msgbox`, am Client bestätigt sind 195, 24, 131, 125, 331, 656, 569, 572, 580, 702, 739, 759, 241 (`mem`) und 25. pid ist die Kennung des Charakters.

| Vom Client | Werte | Bedeutung |
|---|---|---|
| 195 | pid | einladen, oder um Aufnahme bitten, wenn der andere schon eine Gruppe hat |
| 24 | Fenster, 0 ja / 1 nein | Antwort auf ein Nachrichtenfenster |
| 508 | pid, 0 ja / 1 nein | der Anführer antwortet auf eine Bitte um Aufnahme. Bei fehlender oder ungültiger Antwort bleibt die Bitte offen |
| 131, 9, 420, 125 | –, –, pid, pid | austreten, auflösen, entfernen, Leitung übergeben |
| 455 | pid, Platz | Platz tauschen |
| 263, 111, 181, 187, 403 | Wert | Einstellungen `disp`, `roll`, `drop_type`, `is_locked`, `ban_ob` |
| 186, 393 | –, „Yes“/„No“/„StartBattle“ | Bereitschaft fragen, antworten |
| 331 | Zeichen 1 bis 41, Tabelle oder nil | Zeichen setzen, 41 ist die Karte |
| 283 | – | Gruppe noch einmal schicken |
| 356 | 300, eigene pid, pid | Standort eines Mitglieds, alle 3 Sekunden bei offener Karte |
| 506 | 0 oder 1 | Rolle in der Gruppe |

| Vom Server | Werte | Bedeutung |
|---|---|---|
| 656 / 569 | Liste von Fenstern / Fenster | Einladung zeigen / schließen. Ohne `func` = true schickt der Client keine Antwort |
| 572 / 580 | Gruppe | gebildet / ganzer Stand, nach jedem Eintritt in eine Karte |
| 183, 739, 288 | Gruppe, dann Mitglied / pid / pid, von wem | beigetreten, ausgetreten, entfernt |
| 702, 759 | Gruppe, pid / false | neue Leitung, aufgelöst |
| 557, 424 | Gruppe, Bittsteller / pid | Bitte um Aufnahme beim Anführer zeigen / wegnehmen |
| 559 | Gruppe oder nil, pid, Name | abgelehnt |
| 241 | Gruppe, Schlüssel, Wert | einzelne Änderung: `mem`, `slots` oder eine Einstellung |
| 747 | pid, x, y, z, Blickrichtung | Standort |
| 93, 189 | Gruppe, Name / Gruppe, pid, Antwort | Bereitschaft |
| 25 | Gruppe, Zeichen, Tabelle oder nil | Zeichen gesetzt |

Eigenschaft 102 ist die Nummer der Gruppe. Fehlt sie beim Eintritt, verwirft der Client seine Gruppe. Der Aufbau von Gruppe und Mitglied steht in
`Team.Detail` und `Teams.Refresh`. Fehlt ein Zahlenfeld eines Mitglieds, bricht das Skript des Clients ab.

### Dungeons (gelesen in `dungeon_enter`, `EntranceToDungeonsNew`, `addons/RevivePanel`, am Client offen)

- Eingang ansprechen (11), Antwort 714 `"EntranceToDungeonsNew", "CrashDungeonsDoor", Karte, Kennung des Portals`. Das Fenster schließt sich ab 5 m Abstand zum Portal oder wenn es fehlt.
- Knöpfe über 467, Skript `scripts/system_modules/system_utilities/dungeon_enter.lua`: `PlayerEnterDungens(Karte, Schwierigkeit, Portal[, Begleiter])` und `PlayerResetDungens(Karte, Name)`.
- 772 in einem Dungeon: `scene_uid` Nummer der Kopie (bei uns ab 1000001, sonst die Karte), `scene_tid` Karte, `scene_lv` Schwierigkeit, `scene_type` 1. In der Gruppe steht `scene` = `{uid, tid, Schwierigkeit}`.
- Wiederbelebung: Knopf `tExitRevive` ist `nReviveType` 5 (Szene verlassen), der Client fragt vorher nach.
- Chatkanal 3 geht an alle in derselben Kopie.
- Tabelle `dungeons`: `difficulty` (Platz zu Nummer), `level`, `array` („1-10“, Gruppengröße), `open_time` („0“ zu, „1“ offen, Datum: offen seit). `catalog_boss_list`: Zeilen mit `isBoss` nennen den Eingang (`MapID`, `Position`), die anderen die Bosse und ihre Plätze im Dungeon.

### Handel

Gelesen in `modules/trade/trade`, `addons/Trade` und `addons/MsgBox`. Dieselbe Zahl hat je Richtung eine eigene Bedeutung.

| Nummer | Richtung | Inhalt |
|---|---|---|
| 415 | Client → Server | Handel anfragen: Kennung des anderen |
| 81 / 290 | Client → Server | annehmen / ablehnen: Kennung des Anfragenden |
| 656 / 569 | Server → Client | Fenster der Anfrage wie bei Gruppen, mit `tag`="trade" / Fenster schließen |
| 384 | Server → Client | Anfrage: Kennung, Name. Löst nur den Ton aus |
| 512 | Server → Client | abgelehnt: Kennung, Name |
| 51 | Server → Client | Handel beginnt: Kennung und Name des anderen |
| 512 | Client → Server | Gegenstand hinein: Ort·65536 + Platz in der Tasche, Fach 1 bis 6 |
| 207 / 204 | Server → Client | beim Besitzer: Fach, Ort, Platz (der Client sperrt den Platz) / beim anderen: Fach, Gegenstand, Ort, Platz |
| 164 | Client → Server | Gegenstand heraus: Fach |
| 647 / 167 | Server → Client | beim Besitzer / beim anderen: Fach ist leer |
| 460 | Client → Server | eigenes Geld: Betrag |
| 16 / 443 | Server → Client | Betrag, beim Besitzer / beim anderen |
| 43 / 314 | Client → Server | sperren / entsperren |
| 486 / 497 | Server → Client | gesperrt, selbst / der andere |
| 198 / 20 | Server → Client | entsperrt, selbst / der andere |
| 243 | Client → Server | bestätigen: was der andere laut Client anbietet, {[Fach]={uid, loc, slot, count}}, und dessen Geld |
| 706 | Server → Client | der andere hat bestätigt |
| 505 | Client → Server | abbrechen |
| 685 / 29 / 774 | Server → Client | abgebrochen / gelungen / gescheitert. Der Client schließt das Fenster und gibt seine Plätze frei |
| 584 | Server → Client | größter Abstand für die Anfrage. Ohne sie gilt 500 (5 Meter). Schicken wir nicht |

Der Handelsknopf wird erst frei, wenn beide gesperrt haben. Ändert der andere etwas, nachdem man selbst gesperrt hat, zeigt der Client vor
dem Bestätigen eine Übersicht. Handelbar sind nach dem Client alle nicht gebundenen Gegenstände (`bind` kleiner 2).

### Post

Gelesen in `modules/mail` und `addons/Mail`, am Client noch nicht gesehen. Das Fenster öffnet nur der Server (432), der Client schließt es ab 5 Metern Abstand zum Boten.

| Vom Client | Werte | Bedeutung |
|---|---|---|
| 363 | | ganze Liste, nur solange der Client noch keine hat |
| 165 | Brief | Inhalt, nur beim ersten Öffnen |
| 296 | Empfänger, Titel, Text, Geld, Preis, {[1–8]={Platz, uid, Anzahl, Ort}}, Papier | verschicken. Text höchstens 1536 Bytes, Geld und Preis schließen sich aus |
| 218 / 98 | Brief | Preis bezahlen / Geld herausnehmen |
| 190 | Brief, Fach 1–8 | Gegenstand herausnehmen. „Alles nehmen“ schickt 98 und 190 einzeln alle 10 ms |
| 50 / 44 | Brief | zurückschicken / löschen |
| 130 | Brief | Boten rufen. Kommt nur vor, wenn man Briefe ohne Boten liest. Nicht beantwortet |

| Vom Server | Werte | Bedeutung |
|---|---|---|
| 432 | uid | Fenster beim Boten öffnen |
| 129 / 220 | Liste / Brief | alle Briefe, neueste zuerst / ein neuer. 220 schreibt eine Meldung mit dem Titel |
| 205 | Brief, Frist | Inhalt. Setzt den Brief auf gelesen |
| 15 | Empfänger, Titel | verschickt. Beides genau so, wie der Client es geschickt hat, sonst findet er seinen Brief nicht. Vor den Änderungen der Tasche schicken |
| 23 | Brief | bezahlt, der Preis wird -1 |
| 323 / 740 | Brief, Frist / Brief, Fach, Frist | Geld / Gegenstand herausgenommen |
| 47 / 563 | Brief | zurückgeschickt / gelöscht |
| 577, 75 | | Bote kommt, Briefpapiere. Schicken wir nicht |

Brief: `mail_id`, `type` (1 von einem Spieler, sonst Text in der Schreibweise des Clients), `status` (`free` ungelesen, `read`), `title`, `sender_name`, `remit` Geld, `charge` Preis, `stationery` (1 Spieler, 2 System), `timestamp`, `deadline` in Millisekunden,
`appendixes` {[Fach]=…}: in der Liste {Vorlage, Anzahl}, im Inhalt der ganze Gegenstand. `content` nur im Inhalt. `remit` und `charge` müssen Zahlen sein.
Zurückschicken lässt der Client nur Briefe von Spielern, die noch etwas enthalten und nicht bezahlt sind, löschen nur leere. Porto: `mail_fee` und `mail_affix_fee`, je 30, also 30 × Gegenstände, mindestens 30. Höchstens 30 am Tag (`mail_daily_max`).
`mail_capacity_max` (5) und `mail_lag` (30) sind nicht geklärt. Die Fehler (270) stehen in `server/Mail.cs`.

### Auktionshaus

Gelesen in `modules/auction` und `addons/Auction`, am Client noch nicht gesehen. Das Fenster öffnet nur der Server (590) mit der uid des NPC. Der Client sperrt Kaufen und Verkaufen, solange die Eigenschaften 1018 und 1017 der eigenen Figur nicht über 0 sind.

| Vom Client | Werte | Bedeutung |
|---|---|---|
| 404 | Version, Name, Sortierung, erste Zeile, Stufe von, Stufe bis, Güte, Arten, nur Benutzbares | suchen, 50 Zeilen je Seite. Stufen und Güte sind `nil`, wenn nichts gewählt ist |
| 229 / 357 | | eigene Angebote / eigene Gebote |
| 310 | {uid}, Anzahl der Angebote, Stück je Angebot, Startpreis, Sofortkauf, Laufzeit 1–3 (12, 24, 48 Stunden), anonym | anbieten. Preise gelten für ein ganzes Angebot |
| 376 / 308 | Angebot, Preis | bieten / sofort kaufen |
| 232 | Angebot | zurückziehen |
| 30 | Vorlage | Marktpreis fragen |
| 387, 406, 431, 485, 249, 134, 117, 82 | | Zeitkarten und Verteilung. Nicht beantwortet |

| Vom Server | Werte | Bedeutung |
|---|---|---|
| 590 | uid | Fenster beim Auktionator öffnen |
| 234 | {total, from, auction_list, qob} | Liste. `qob` 88 eigene Angebote, 89 eigene Gebote, ohne: Suche |
| 456 | Vorlage, Preis | niedrigster Preis je Stück, 0 ohne Angebot |
| 172 | Angebot | hat sich geändert, der Client fragt neu, wenn er es zeigt |

Eintrag: `id`, `item` (wie in der Tasche), `price` und `bid_price` (Höchstgebot, sonst Startpreis), `buyout` (weglassen, wenn keiner; 0 würde als 0 angezeigt), `deadline` in Millisekunden, `owner_name` (bei anonymen für andere leer), `bidder_name` (leer, wenn niemand; der Client vergleicht ihn mit dem eigenen Namen), `anony`.

Sortierung: gerade Zahl aufsteigend, ungerade absteigend (aus dem Aufbau geschlossen): 0/1 Restzeit, 2/3 Name, 6/7 Stufe, 8/9 Gebot je Stück, 10/11 Sofortkauf je Stück.
Arten: vier 64-Bit-Zahlen. Der Client nummeriert alle vorkommenden `(Vorlage >> 24) << 8 | klass` der Tabelle `items` aufsteigend ab 1, Bit `Nummer % 64` in Zahl `Nummer / 64`. `auction_list` fasst sie zu den 31 Rubriken zusammen.
Aus `global_config`: `auction_deposit_min` 10, Pfandsätze 0,01 / 0,02 / 0,04, `auction_sale_max` 50, `auction_tax_rate` 0,05. Pfand je Angebot: aufgerundet `max(Sofortkauf, sonst Startpreis; 10 × Stück) × Satz`. Laut Regeltext des Clients kommt es nur nach einem Verkauf zurück, die Steuer geht vom Erlös ab. `auction_delay_after_bid` („10“) hat keine bekannte Einheit. Die Fehler (270) stehen in `server/AuctionHouse.cs`.

### Ausrüstung aufwerten und reparieren

Gelesen in `modules/item` (`forge`, `equip`, `item_shop`), `share/item_logic/item_category` und `addons/Blacksmith`, am Client noch nicht gesehen.

| Vom Client | Werte | Bedeutung |
|---|---|---|
| 256 | Ort, Fach | verstärken, nach einem Balken von 2 Sekunden. Kein NPC nötig |
| 369 | Ort, Fach, Ort und Fach der Verzauberung | verzaubern |
| 52 | uid des NPC, Laden, Art, Ort, Fach | reparieren. Art 0 und 1 alles, 2 nur ein Stück (nur dann mit Ort und Fach) |
| 239, 547, 69 | | Edelsteine, Bestimmen. Nicht beantwortet |

| Vom Server | Werte | Bedeutung |
|---|---|---|
| 618 | uid, {{Feld, Wert}, …} | Felder eines Gegenstands neu setzen, hier `equip_prop` und `bind`. 43 (uid, Feld, Wert) tut dasselbe für eines |
| 146 / 401 | | verstärkt / nicht verstärkt. Beendet das Warten des Fensters, nach 618 schicken |
| 38 | Fach, Haltbarkeit | Haltbarkeit eines getragenen Stücks |
| 515 | uid | Fenster beim Schmied öffnen. Schicken wir nicht |

`equip_prop`: `durability` (neu 100000), `strengthen_level`, `basic_prop` und `hyper_prop` (drittes Feld jedes Werts ist der Zuwachs durch Verstärken: Betrag × `strengthen_bonus[Eigenschaft][Stufe]`),
`enchant_prop` {[1]={Eigenschaft, Betrag}, `enchant_id`, `enchant_level`, `material_id`}.
Verstärken: `strengthen_cost[Art << 24 | klass << 16 | Güte << 8 | jetzige Stufe][pve oder pvp][templ_lv]` = {`money`, `mats` {{Vorlage, Anzahl}}}, höchste Stufe `strengthen_level_max` des Gegenstands, sonst `str_max_lvs[templ_lv]` der Stufe 0. Schmuck geht nur mit klass 17.
Verzaubern (`_check_enchant`): Wert aus `enchant_prop_table[enchant_id].numeric[enchant_lv]`, dazu `part_mask`, `vocation_restriction`, `target_restriction` (0 pve, 1 pvp, 2 beides), `extra_values[1]` als höchste Ausrüstungsstufe und `gem_enchant_lv_max` (die nächstniedrigere vorhandene Stufe gilt).
Reparieren: aufgerundet `repair_coef × buy_price × 0,01 × fehlender Anteil` je Stück. `repair_coef` 0 in Nachricht 606 blendet die Knöpfe aus. Schmuck und sechs Waffen haben keine Haltbarkeit.

### Gilden

Gelesen in `modules/guild` und `addons/Guild`, am Client noch nicht gesehen. Das Fenster zum Gründen öffnet nur der Server (675) mit der uid des NPC. Kartensymbol des Gildenverwalters laut `npc_function`: 22.

| Vom Client | Werte | Bedeutung |
|---|---|---|
| 554 | Name, Lager, Spielweise | gründen, 10000 Silber |
| 534 / 56 | pid / Name | einladen |
| 433 | pid des Einladenden, 1 oder 0, Fenster | Antwort auf die Einladung. Schließt der Spieler das Fenster ohne Antwort, kommt nur 104 |
| 37 / 450 | Gilde / pid, 1 oder 0 | bewerben / Bewerber annehmen oder ablehnen |
| 470 / 20 / 155 | / pid / pid | austreten / entfernen / Leitung übergeben (nur an jemanden auf Platz 2) |
| 539 / 55 | pid, Rang / pid, Text | Rang / Notiz (20 Zeichen) |
| 340 | Rang, {[Recht]=bool} | Rechte eines Rangs |
| 119 | {benutzbar}, {Namen}, {Plätze}, je 1–10 | Ränge |
| 60 / 36 / 133 | Text / Text / Zahl | Ankündigung (130) / Werbetext (100) / Spielweise |
| 288 / 75 | Seite, Spielweise / Name, true | Liste mit 15 je Seite / Suche |
| 351 / 383 | Fähigkeit / Fähigkeit, bool | kaufen / wöchentliche empfehlen oder zurücknehmen |
| 107 | 0, 1 oder 2 | Art der Aufgaben ab nächster Woche: PvE, PvP |
| 398 | Ort, Platz, Seite, Fach, uid und Zahl dort oder nil, Menge oder nil | aus der Tasche ins Lager. Ohne Menge alles |
| 176 | Seite, Fach, uid, Zahl, Ort, Platz (-1 egal), Menge oder nil | aus dem Lager in die Tasche |
| 148 | Seite, Fach, uid, Zahl, Seite, Fach, uid und Zahl dort oder nil, Menge | im Lager verschieben, teilen, stapeln, tauschen |
| 33 / 12 | Rang, {[Seite]=Bits} / | Rechte am Lager (1 einlegen, 2 herausnehmen) / Lager geschlossen |

| Vom Server | Werte | Bedeutung |
|---|---|---|
| 683 | Gilde, {id, title}, {[Rang]=Bits}, {[Rang]={[Seite]=Bits}}, {} | die eigene Gilde. Felder in `Guilds.SendAll`. Der Client ändert später nur Felder, die schon da waren |
| 161 | {[pid]=Mitglied} | Mitglieder. Ergänzt nur, deshalb vor einem neuen Stand 193 schicken |
| 193 | | alles zur Gilde vergessen |
| 180 / 568 / 511 | Name / wer / Gilde, Name | aufgenommen / entfernt worden / aufgelöst |
| 350 / 118 / 332 | Gilde und Mitglied / pid / {pid, Name}, {pid, Name} | dazugekommen / gegangen / entfernt. 350 nimmt auch die Bewerbung weg |
| 552 | Gilde, {pid, geänderte Felder} | Mitglied geändert, auch online |
| 649 / 436 | Gilde, Feld, Wert / Gilde, Rang, {[Recht]=bool} | Feld der Gilde / alle Rechte eines Rangs |
| 390 / 510 / 463 | Gilde, Bewerber / Liste / Gilde, pid | neuer Bewerber / alle / Bewerber weg |
| 648 / 26 | x, {wer, Gilde} / x, Name | Bewerbung / Einladung abgelehnt |
| 481, dann 782 | Gilde, alt, neu, neuer Rang des alten / Gilde, alt, neu | Leitung gewechselt |
| 127 / 787 | Gilde, Erfahrung, heute noch möglich / | neue Erfahrung / neuer Tag |
| 210 / 652 | {[Fähigkeit]=Stand} / Gilde, Fähigkeit, Stand | alle (auch nicht gekaufte) / eine. Stand: `activate_time`, `buy_time`, `usable_time` (bezahlte Dauer), in Millisekunden, 0 für nein |
| 530 / 112 | {[Fähigkeit]={support_num, is_support}} / Gilde, eine | Empfehlungen |
| 188 | Gilde, Aktivität PvE, PvP, {[Aufgabe]=Zahl}, {[Belohnung]=true} | Aufgaben der Woche |
| 107 / 276 / 317 / 691 | Gilde, Aufgabe, Zahl / Gilde, Art, Aktivität / Belohnung / | Zähler / Aktivität / Belohnung erreicht / neue Woche |
| 285, 295 / 389 | {{Seite, Fach, Gegenstand}}, öffnen, uid / {{Seite, Fach, Gegenstand oder nil}} | Lager zeigen / Änderungen |
| 599 / 79 | x, Seiten / Gilde, {[Rang]={[Seite]=Bits}} | Seiten / Rechte am Lager |
| 302 / 175 | Liste, Seite, Seiten / Liste, 0, Name, true | Gildenliste / Suchergebnis |
| 656 / 569 | {{msg_id, tag="guild", timeout, func, pinfo={pid, Name, Gilde, 0}}} / Fenster | Einladung zeigen / schließen |

Rechte: 1 Ränge vergeben, 2 Bewerber und Einladungen, 3 entfernen, 4 sprechen, 5 Ankündigung, 6 Werbetext und Spielweise, 7 Notizen, 8 Fähigkeiten, 9 Land, 10 Veranstaltungen. Als Zahl ist Recht n das Bit `1 << n`. Bei 1, 3 und 7 muss der eigene Platz höher sein.
In 683 ist `daily_exp` die heute noch mögliche Erfahrung und `vitality` die Zahl der Gildenmarken. `round_vitality` eines Mitglieds trägt die Nummer der Woche in den oberen Bits (<< 48), gezählt ab dem 2.1.2018, 4 Uhr. Das Lagerfenster schließt sich ab 5 Metern selbst.
Spielweise: 1 PvE, 2 PvP, 4 beides, addiert. `offline_time` und `time` sind Zeitpunkte in Millisekunden. Gildenchat ist Kanal 6, Eigenschaft 106 die Nummer und 107 der Name der Gilde.
Nicht beantwortet: 333 umbenennen, 443 Lager, 74 und 191 (Leiter absetzen, Übergabe abbrechen), 355 und 289 (Protokoll), 484 (Reparaturkasse) und alles zum Land. Die Fehler (270) stehen in `server/Guilds.cs`.

### Freunde und Ignorierte

Gelesen in `modules/social`, `addons/Social` und `addons/MsgBox`, am Client noch nicht gesehen. pid ist die Kennung des Charakters.

| Vom Client | Werte | Bedeutung |
|---|---|---|
| 7 | Name, Art | suchen. Art nil: Spieler, 1: Kampfgruppe. Der Name kann `@Server` enthalten |
| 503 | pid | Freundschaft anfragen, auch das „Ja“ auf eine Anfrage |
| 104 | Fenster | Nachrichtenfenster erledigt. Nach „Ja“ kommt erst 503, bei „Nein“ nur 104. Ist die Anfrage dann noch offen, ist sie abgelehnt |
| 401 | pid | Freund entfernen |
| 396 / 375 | pid | ignorieren / nicht mehr ignorieren |
| 435 | pid | der Client hat ein Fenster eines Ignorierten selbst verworfen |
| 458, 531, 553, 463, 280, 480, 25 | | Stimmung, Vorschläge, Notiz, Gruppe anlegen, löschen, zuordnen, umbenennen. Nicht beantwortet |

| Vom Server | Werte | Bedeutung |
|---|---|---|
| 665 | {[pid]=Angaben} | wer die anderen sind. Muss vor 370 und 313 kommen |
| 370 | {[pid]=Freund}, {[Gruppe]=Name} | ganze Freundesliste. Die zweite Tabelle darf leer sein, aber nicht fehlen |
| 313 / 541 | Freund / pid | Freund dazu / weg. 313 schreibt eine Chatzeile |
| 657 | pid, Schlüssel, Wert | eine Angabe geändert. `is_online` löst bei Freunden die Chatzeile aus und setzt `offline_time` |
| 387 | {[pid]=Eintrag}, Höchstzahl | ganze Liste der Ignorierten |
| 109 / 328 | pid, Eintrag / pid | Ignorierter dazu / weg |
| 434 | Art, Liste von Angaben | Treffer der Suche |
| 656 / 569 | wie bei Gruppen, mit `tag`="friend" | Anfragefenster zeigen / schließen |
| 270 | Fehlernummer | der Client zeigt seinen eigenen Text aus der Tabelle `errors` (`ERR_SOCIAL_…`) |

- Angaben: `pid`, `name`, `lv`, `vocation`, `portrait`, `gid`, `is_online`, `scene_tid` (Karte), `offline_time` (Millisekunden, der Client vergleicht sie mit 0), `mood`, `guild_name`, `social_rank_list` (muss eine Tabelle sein, sonst bricht das Skript ab).
- Freund: `pid`, `is_mutual`, `group_id` (0 ist die Grundgruppe), `value`, `lv`, `memo`. Bei `is_mutual` falsch spricht der Client von einer Bekanntschaft und zeigt den Ort nicht.
- Eintrag der Ignorierten: `name`, `portrait`, `vocation`, `gid`. Chatzeilen von Ignorierten blendet auch der Client aus.
- Höchstzahlen stehen im Client auf 200, 742 könnte sie ändern.

### Abklingzeiten

| Nummer | Richtung | Inhalt |
|---|---|---|
| 336 | Server | alle Abklingzeiten der eigenen Figur: { [Fähigkeit] = Ende }, ersetzt Eigenschaft 1395 |
| 406 | Server | wie 336, ergänzt nur (gelesen) |
| 548 | Server | Spieler, Fähigkeit, Ende, vierter Wert unbekannt (gelesen) |

Das Ende ist die Serverzeit in Millisekunden. Der Client startet die Abklingzeiten der eigenen Figur selbst (`skill.cd`). Fähigkeiten mit
`charge_cost` laufen über Ladungen (Eigenschaft 1396, Nachrichten 149 und 460), noch nicht gebaut.

### Qi, Klassenpunkte und Heilung

Eigenschaften: 301 Qi, 305 Maximum, 768 Klassenpunkte („KP“), 785 Maximum. Der Server schickt sie dem Besitzer bei jeder Änderung.
Kosten: `skill.cost_property` (MP, KP), `cost_point_type` 1 Betrag, 2 Prozent vom Maximum, 3 Prozent vom Rest, 5 Vielfaches des
Grundwerts (Eigenschaft 837). Wirkungen in `instant_effect`: `effect_type` 5 Heilung, 9 Rückgewinnung. `resource` 1 Leben, 4 Qi,
5 KP, 6 KP2, 12 Schild. `property1` sagt, wovon `ratio1` genommen wird: 11 eigenes Maximum an Leben, 13 Qi, 14 KP, 95 Heilwert, 1001 Leben
und 1011 Qi des Ziels. `target_relation` 5 ist man selbst.

### Ladungen

149 setzt alle, 460 einzelne: `{ [Gruppe] = { curr_layer, start_time, end_time } }`, Zeiten in Serverzeit (ms), das Ende ist der Zeitpunkt der
nächsten Ladung (Eigenschaft 1396). Regeln in `skill_combo` nach `skill.group`: `max_layer_num`, `layer_charge_time`, je Einsatz
`skill.charge_cost`. Unter 0 laden nur andere Fähigkeiten nach, das zählt der Server noch nicht. Der Client zählt selbst mit.

### Buffs

| Nummer | Richtung | Inhalt |
|---|---|---|
| 567 | Server → Client | Buff beginnt: Besitzer, Strahlen {}, eigene Werte {}, Dauer in ms, Ende (Serverzeit in ms), Skript des Buffs beim Client ausführen (`run_script_on_client`, fast immer true, bei false laufen `OnBuffStart` und `OnBuffEnd` dort nicht), Quelle (0, Bedeutung offen), Verursacher, Stapel, Vorlage, Kennung |
| 612 | Server → Client | Buff endet: Besitzer, Kennung |
| 262, 602 | Server → Client | Stapel oder Zeit geändert (nur gelesen). Der Server schickt stattdessen 567 mit derselben Kennung, der Client macht daraus beides selbst |

Dauer 0 heißt ohne Ende. Welche Wirkung einen Buff gibt, steht in `instant_effect`: `addition_result1..4` = 2, `addition_params` = Vorlage,
Stapel, Dauer (leer = Dauer aus `buff`). `condition_type1` = 6 heißt: nicht auf Ziele, die den genannten Buff schon haben, damit
verhindern Fähigkeiten Mehrfachtreffer. In `buff` ändert `duration_effects_type` 11 eine Eigenschaft (Name, Wert, Vielfaches je Stapel),
`crowd_controls` sind Bits: 1/32 langsam, 2/64 betäubt, 4 eingefroren, 8/128 festgehalten, 16/256 stumm, 512/1024 Schlaf, 2048/4096 bezaubert,
8192/16384 kein Sprung. `sync_type` 0 deuten wir als „der Client erfährt nichts davon“. Regelmäßige Wirkungen (`interval_time`) liefen
in Skripten des Servers. Das Lauftempo ist Eigenschaft 1325 in Prozent.

### Schadensformel (gelesen in `combat/compute_result_system`)

(`basic_value` + Angriff × `ratio1`, Waffe streut ±10 %) × Schadensfaktor der Fähigkeit × (1 − allgemeine Verteidigung 303)
× (1 − Verteidigung 799 bei `effect_type` 2, 800 bei 3) × (1 + Kritbonus). `effect_type` 1 und 4 weichen davon ab. Gegen Spieler gilt
`pvpratio1`, dazu kommen 801 und 1522. Der Server rechnet davon Grundwert, Angriff, Streuung, eine Verteidigung und Krit. Die Verteidigung
der Gegner kommt aus `fight_npc_prop`, der Kritfaktor 1,5 ist geraten. Bedingungen (`condition_type`) und Flächenabzüge fehlen.

### Stufen

Eigenschaft 9 ist die Stufe (37 bis 109, angezeigt ab 1), 353 die Erfahrung seit dem letzten Aufstieg. Der Bedarf steht in `player_course_lv`, die
Mindeststufe der Quests in `quest_level`. Den Aufstieg zeigt der Client von selbst, sobald sich Eigenschaft 9 ändert.
Daneben gibt es Stufen für PvE und PvP (10, 11, Erfahrung 355, 356), noch ungenutzt.

### Berufe (gelesen in `item/recipe`, `item/material`, `item_main`, `dialog`, am Client offen)

Vom Client:

| Nummer | Werte | Bedeutung |
|---|---|---|
| 16 | | Rezepte anfragen |
| 137 | | Materialtasche anfragen |
| 38 | Rezept | herstellen |
| 481 | Rezept, NPC-Kennung, NPC-Nummer | beim Lehrer lernen |
| 469 | Material, Anzahl | Material aus niedrigeren veredeln |
| 519 | Gegenstand-Kennung, Ort, Platz, Anzahl | Rohstoff aus der Tasche in Material umwandeln |
| 329 | Gegenstand-Nummer, Anzahl | dasselbe ohne Platz |
| 11 | NPC-Kennung | Sammelpunkt, Handwerkstisch oder Lehrer ansprechen |

An den Client:

| Nummer | Werte | Bedeutung |
|---|---|---|
| 150 | {Rezept → {count, next_sec}}, Orte der Tische | gelernte Rezepte |
| 447 | Rezept | neu gelernt |
| 565 | Rezept, Anzahl gesamt, nächste Zeit | hergestellt |
| 290 | Rezept, Fehler (0: ohne Text) | nicht hergestellt |
| 468 | 0 | Herstellfenster öffnen |
| 159 | NPC-Kennung, NPC-Nummer | Lernfenster beim Lehrer öffnen |
| 673 | Liste {tid, num, waiting_num, capacity_add} | Materialtasche |
| 554 | ein solcher Eintrag | Material geändert, die Chatzeile schreibt der Client selbst |
| 519 | 0, 0, Dauer in ms, Text, false, false, false | Ladebalken starten |
| 544 | 0 | Ladebalken beenden |

Den Knopf zum Herstellen gibt der Client nur frei, wenn ein Akteur mit Eigenschaft 1098 = 2 und 1099 = Nummer des Tischs (7999) innerhalb von 5 m steht,
sobald das Rezept `npc_restriction` hat. Rohstoffe nennt `items.pocket_material`, Sammelpunkte `item_source.collect_source`, Rollen
`effects.Effect_master_recipe`.

### Kochen (gelesen in `item/cook` und `addons/Cook`)

| Nummer | Richtung | Werte |
|---|---|---|
| 11 | Client | Kennung des Herds beim Ansprechen |
| 400 | Server | Kennung des Herds, öffnet das Kochfenster |
| 525 | Client | Liste aus `{tid, number}`. Der Client fügt am Ende den Brennstoff (16837324) hinzu. |
| 88 | Server | Nummer des Ergebnisses in `cook_recipe`, optionaler Titel (der Client nimmt sonst den Namen aus der Tabelle) |

Der Server vergleicht die Zutaten mit `element_1` bis `element_4`. Diese Felder enthalten entweder eine Gegenstandsnummer oder eine Kategorie aus `items.cook_material_category`.
Er prüft die Entfernung zum Herd (500 Einheiten), Besitz von Zutaten und Brennstoff, Silber und Platz in der Tasche. Fertige Gerichte kommen als gewöhnliche Gegenstände in die Tasche.

### Gesehen, Bedeutung offen

370, 496, 422 (wohl Chat-Einstellungen), 284, 343, 28, 447, 413, 361, 219, 141 und weitere, siehe `server.log`.

## Archiv und Wegenetz

Kopf jeder Datei `dataNNN`: 12 Bytes, dann je Datei 32 Bytes (sha1, u32 Position, u32 gepackte Größe, u32 Schalter, oberstes Byte 0xFF heißt
verschlüsselt). Große Dateien sind mit Oodle gepackt, viele andere mit LZMA, beides in Blöcken zu 512 KB. Aufbau in `ClientArchive.Unpack`.

`asset/hmaps/<karte>/waypoints.graph` enthält begehbare Punkte (Zelle x, y zu 25 Einheiten, Höhe zu 10), `info.block` ab Byte 9 den
Ursprung. Aufbau in `server/Ground.cs`. Geprüft an bekannten NPC-Standorten auf vier Karten, die Höhe passt meist auf 10 Einheiten.
Die übrigen `.block`-Dateien (genaue Höhen) sind noch nicht verstanden.

## Werbeflächen im Shop (gelesen, am Client offen)

| Nachricht | Richtung | Werte |
|---|---|---|
| 140 | Server | Liste aus Tabellen: `position` (1 oben, 2 unten auf der Startseite, 3 in den Reitern), `image` (Name), `link` (Reiter), `show_goods` (`"a#b#c"`, eine Ware je Körperbau) |
| 341 | Client | Name, Nummer des Stücks ab 0, gewünschte Größe (131072). Kommt über `send_gateway`, bei uns als gewöhnliche Nachricht erwartet |
| 411 | Server | Name, Stück des PNG als Base64-Text, Nummer, letztes Stück (wahr/falsch) |

Die Stücke werden aneinandergehängt und von `ui_set_web_picture` (EXE 0x140234FB0, Entschlüsseln in 0x1400BD7A0) als Base64 gelesen, die Länge muss ein Vielfaches von 4 sein. Rohe Bytes ergeben „File is broken“ und eine blaue Fläche (am Client gesehen).

Der Client legt das Bild unter `interface/resource/downloads/<name>.png` an und fragt denselben Namen bis zum Neustart nicht noch einmal, deshalb steht ein Prüfwert des Inhalts im Namen.

## Standorte

Der Client enthält keine Spawnliste. Brauchbare Quellen, an 3822 bekannten NPCs verglichen (26.12.2026):

| Quelle | Inhalt | Abweichung (Mitte, 9 von 10) | `from` |
|---|---|---|---|
| `quest_camera` → `tNpcs`, Figur mit `tMove` | Position des NPC selbst | Ausgangswert | `scene` |
| dieselbe Szene, Figur mit `dwTID` 1 | Spieler; der NPC steht 170 Einheiten in seiner Blickrichtung (`tOri[1]`, Grad) | 25, 101 | `talk` |
| `quest_camera` → `tCameras.镜头.tMove` | Kamera | 126, 263 | `camera` |
| `npcs.category` (Ordner, oft ein Gebietsname) → `areas.centerPoint` (`x#y`, Karte `map_id`) | Mitte des Gebiets | 11458, 33327 | `area` |

100 Einheiten sind etwa 1 Meter. `TargetRegionID` nennt meist Auslösernamen ohne Koordinaten. `world_boss` hat Koordinaten im Text, ist hier nicht benutzt.
