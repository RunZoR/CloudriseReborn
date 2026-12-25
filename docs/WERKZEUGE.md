# Analyse-Werkzeuge

Liegen in `analyse/werkzeuge`, brauchen Node.js und das .NET 10 SDK. Sie lesen nur aus dem Spielordner, den der
Server beim ersten Start gefunden hat (`data/client-path.txt`). Ein anderer geht über `$env:CLOUDRISE_CLIENT`. Alle Befehle dort im Ordner ausführen.

## Einmal einrichten (etwa eine Minute, rund 400 MB in `analyse/arbeitsdaten`)

```powershell
mkdir ..\arbeitsdaten
node skripte-auspacken.js
dotnet run -c Release --project archiv -- index ..\arbeitsdaten\index.txt
dotnet run -c Release --project archiv -- get data/caches/all_tables.new_cache ..\arbeitsdaten\tabellen.bin
node --max-old-space-size=8000 skripte-export.js ..\skripte 0 1
```

Die beiden Zahlen am Ende sind Teil und Anzahl der Teile. Mit `0 6` bis `5 6` laufen sechs Teile nebeneinander.

## Skripte

Der Client enthält Lua-5.3-Bytecode. Die Listings sind Befehlslisten, kein Quelltext: `R1` sind Register,
`if … skip` überspringt die nächste Zeile, `up:R3` ist eine Variable der umgebenden Funktion.

| Befehl | Zweck |
|---|---|
| `node skripte-suchen.js find <regex> [Dateimuster]` | Text in allen Skripten |
| `node skripte-suchen.js dis <Name>` | Listing eines Skripts |
| `node konstante-suchen.js 262` | Funktionen, die eine Zahl benutzen, gut für Nachrichtennummern |
| `node zahlen-index.js` | baut einen Index, danach nennt `node zahlen-index.js 921` sofort alle Skripte mit dieser Zahl |
| `node eigenschaften.js` | alle Eigenschaften mit Nummer, Name, Typ |

Welche Nachrichten ein Modul empfängt und sendet, zeigt `node nachrichten.js trade`, mit Funktionsnamen und Zeilen. Ohne Modul kommt eine Übersicht.
Die Namen in `share/enum_protocols` stehen nicht in der Reihenfolge der Nummern und helfen deshalb nicht beim Zuordnen.

## Tabellen

Große Tabellen brauchen Speicher: `node --stack-size=4000 --max-old-space-size=8000 …`

| Befehl | Zweck |
|---|---|
| `tabellenliste.js quest` | Tabellennamen nach Muster |
| `tabelle.js scene 5 4` | ein Eintrag, Tiefe 4 |
| `tabelle.js scene "~太华山" 3` | Einträge nach Muster. Die Ausgabelänge setzt `$env:W` |
| `zwischensequenz.js 2932` | NPCs und Positionen in den Zwischensequenzen einer Quest |
| `quests-zaehlen.js` | erzeugt `analyse/quests-uebersicht.json` (nicht im Git) |

Wichtige Tabellen: `quest_name`, `quest_target`, `quest`, `quest_dialog`, `quest_camera`, `new_npcs`, `npcs`, `scene`,
`maps`, `traffic`, `vocation_templ`, `items`, `item_source` (woher ein Gegenstand kommt), `equip_pool` (Ausrüstungswerte).

## Export für den Server

Macht der Server selbst: `server/Content.cs` liest die Tabellen beim ersten Start und schreibt nach `data/content`.

## Maschinencode und Spielfenster

- `maschinencode.js 0x14029BE20` zeigt eine Funktion der EXE. Braucht `dumpbin.exe` aus Visual Studio, Pfad in `$env:DUMPBIN`.
- `verweise.js <Text oder 0xAdresse>` sucht, wo etwas benutzt wird.
- `spielfenster.ps1 -Out bild.png` fotografiert nur das Spielfenster.
- Alternativ [rea](https://github.com/morluto/rea), nur zum Analysieren. Ist nicht installiert und wurde bisher nicht gebraucht.
