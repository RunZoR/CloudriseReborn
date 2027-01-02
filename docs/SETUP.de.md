# Einrichtung im Detail

*[English version](SETUP.md)*

Alles, was über die drei Schritte in der [README](../README.de.md) hinausgeht: der Fingerabdruck, die Kommandozeile, Konten, der Shop,
die Servereinstellungen und was mit deinem Spiel passiert. Das Betreiben im Internet oder unter Linux steht in [HOSTING.de.md](HOSTING.de.md).

## Was ist der Fingerabdruck?

Der Ausweis des Servers: 64 Zeichen, die nur zu diesem einen Server gehören. Damit merkt dein PC, ob er wirklich beim Server deines Freundes gelandet ist, **bevor** er dein Passwort schickt.

- **Muss ich etwas eingeben?** Nein. Er steckt schon in der Einladung. Wer den Server eröffnet, gibt ihn nie irgendwo ein.
- **Muss er übereinstimmen?** Ja, genau. Es gibt aber nur einen, den des Servers. Dein PC vergleicht ihn mit dem aus der Einladung.
- **Und wenn er fehlt oder nicht passt?** Dann wird nichts gesendet und du siehst, warum. Kennt dein PC den Server schon, brauchst du ihn nicht noch einmal.
- **Ändert er sich?** Nur wenn der Betreiber seinen Ordner `data` verliert oder neu anlegt. Dann schickt er eine neue Einladung.

## Aus dem Quelltext

Die Windows-ZIP-Datei auf der [Release-Seite](https://github.com/RunZoR/CloudriseReborn/releases/latest) enthält den fertigen Server samt .NET-Laufzeit. Entpacke die ganze ZIP-Datei. Wenn du den Server selbst bauen willst, installiere das [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0) und klone das Repository.

```powershell
git clone https://github.com/RunZoR/CloudriseReborn.git
```

Öffne `launcher.cmd` im geklonten Ordner `CloudriseReborn`. Mit einem passenden SDK baut der Launcher den Server aus diesem Ordner. Fehlt das passende SDK, prüft ein Klon des Original-Repositorys das neueste Windows-Release auf GitHub und lädt bei Bedarf den fertigen Server herunter. Ist GitHub nicht erreichbar, kann der Launcher eine vorhandene Server-EXE verwenden. Für die Ersteinrichtung ohne Internet entpacke eine bereits heruntergeladene Windows-ZIP-Datei.

## Kommandozeile

Alles geht auch ohne Fenster, mit `start.cmd` im Projektordner:

```powershell
.\start.cmd
.\start.cmd -Lan -Account <Name>
.\start.cmd -Internet -Account <Name>
.\start.cmd -Server <Adresse> -Account <eigener Name> -NeuesKonto -Fingerprint <vom Betreiber>
```

Das ist allein spielen, LAN eröffnen, Internet eröffnen und beitreten. Ab dem zweiten Beitritt reichen `-Server` und `-Account`. Eine Einladung hat die Form
`cloudrise:<Adresse>:<Spielport>:<Login-Port>:<Fingerabdruck>`, daraus kannst du die Angaben ablesen.

Konten verwaltet der Betreiber auf dem PC mit dem Server:

```powershell
.\server\bin\Release\net10.0\CloudriseReborn.exe --create-admin <Name> --data data
.\server\bin\Release\net10.0\CloudriseReborn.exe --list-accounts --data data
.\server\bin\Release\net10.0\CloudriseReborn.exe --set-password <Name> --data data
.\server\bin\Release\net10.0\CloudriseReborn.exe --grant-admin <Name> --data data
.\server\bin\Release\net10.0\CloudriseReborn.exe --revoke-admin <Name> --data data
```

`--create-admin` legt ein neues Verwalterkonto an und endet bei einem vergebenen Namen mit Code 3. Für vorhandene Konten verwende `--grant-admin`, für ein neues Passwort `--set-password`. Neue Verwalter melden sich erneut an. Ein Entzug greift ab dem nächsten Verwalterbefehl im Chat. Das letzte Verwalterkonto behält seine Rolle.

Mit `-NurServer` startest du nur den Server und mit `-Port` wählst du einen anderen Port. Wenn der Launcher nach dem Spielordner fragt, wähle den Ordner, der sowohl `bin64\gujianol.exe` als auch `data\_index` enthält. Setze den vollständigen Pfad für `start.cmd` in Anführungszeichen.

```powershell
.\start.cmd -NurServer
.\start.cmd -Port 8002
.\start.cmd -Client "D:\Pfad\zu\Swords of Legends Online"
```

## Der Shop

Die Shop-Verwaltung startet mit dem Server, nur auf diesem PC. Das Serverfenster zeigt ihren Link (`Shop management: http://127.0.0.1:…`), das Startfenster hat
„Manage shop“ und den Link zum Kopieren. Ohne laufenden Server startet `shop.cmd` sie allein. `"shopPage": false` in `data/server.json` schaltet die Seite neben dem Server ab.
 Du siehst jedes Outfit, jede Frisur, jede Waffe und jedes Mount mit Name und Bild,
nimmst es in den Shop, legst Preis und Rabatt fest und wählst, von wann bis wann es verkauft wird, zum Beispiel einen Monat. Der laufende Server übernimmt Änderungen ohne Neustart.
Spieler sehen sie, wenn das Shopfenster seine Liste neu lädt.

Die Seite ist nur auf dem PC erreichbar, auf dem sie läuft, auch bei offenem Internetspiel, und sie braucht den Schlüssel in der Adresse, die beim Start ausgegeben wird.
Namen und Bilder kommen aus deinem eigenen Spielordner. Unter Linux: `./CloudriseReborn --shop-admin --data data --no-browser`, siehe [HOSTING.de.md](HOSTING.de.md).
Die Waren stehen in `data/shop.json`.

## Das Fenster der Spielleitung

Neben der Shop-Verwaltung gibt es eine Seite mit Knöpfen für alles, was man zum Ausprobieren braucht: Mitspieler startklar machen (Stufe, Ausrüstung, Tränke, Fliegen),
zusammen in einen Dungeon gehen, reisen, zueinander springen, heilen, einen Boss neu beginnen oder umfallen lassen, Gegenstände und Buffs suchen und geben, Bosse größer oder kleiner machen, eigene Dungeons bauen und den geführten Test. Sie öffnet
sich mit „Game master“ im Startfenster, mit `gamemaster.cmd` oder mit `!master` im Chat. Die Knöpfe erscheinen, sobald deine Figur in der Welt ist. In Chrome und Edge hält
„Über dem Spiel halten“ sie als kleines Fenster vor dem Spiel, wenn dieses im Fenster oder randlos läuft. Für die Seite gilt dasselbe wie für die Shop-Verwaltung: nur auf diesem PC, nur mit ihrem Schlüssel.

`enemies.damage` in `data/server.json` sagt, wie stark Gegner und Bosse zuschlagen. 1 ist das Übliche, mit 0.25 schaffen auch zwei Spieler einen großen Dungeon. `enemies.warnings` auf true zeigt allen die großen Zeilen, die sagen, was gegen einen Boss zu tun ist, sonst entscheidet jeder selbst mit `!warnings on`.

Mitspieler ohne Verwalterrechte bremst der Server, wenn etwas nach Schummeln aussieht, zum Beispiel ein zu weiter Sprung. Trifft das jemanden zu Unrecht, zeigt es das Fenster an.
Mit `"trustPlayers": true` in `data/server.json` oder „nur mitschreiben“ im Fenster steht es dann nur noch in `data/server.log`. Nur für Runden mit Leuten, die du kennst.

## Den Server einstellen

Der laufende Server entscheidet über die Anmeldung. `start.cmd` fragt seinen Modus ab und übernimmt auch die Ports. Du kannst den Stand im Projektordner mit `.\server\bin\Release\net10.0\CloudriseReborn.exe --status` ansehen. `local` bedeutet lokaler Testbetrieb, `accounts` lokal mit Passwort, `lan` Heimnetz mit Passwort und `internet` für alle, mit Passwort und Verschlüsselung. Ohne laufenden Server liefert die Abfrage den Rückgabewert 3.

Mit `start.cmd -Konten -Account <Name>` verlangst du auch auf dem eigenen PC ein Passwort. Der Kontoname bestimmt, welche Charaktere du siehst. Deine bisherigen Figuren aus dem Standardstart gehören zu `local`.

Verwende `start.cmd -Lan` für das Heimnetz oder `start.cmd -Internet` für das Internet. Die EXE akzeptiert `--lan` oder `--internet`, jeweils einzeln. Wenn `lan` in der Datei auf `true` steht, bleiben bei einem Start ohne diesen Schalter die Passwörter Pflicht und die Verbindung lokal. Vor einem Wechsel der Betriebsart den laufenden Server beenden.

`server.example.json` als `data\server.json` speichern und ändern: Name von Server und Realm, Ports, LAN, Raten für Erfahrung, Geld und
Beute. Die Datei erklärt jeden Eintrag. Danach den Server neu starten. Angaben beim Start wie `-Port` gehen vor.

Übernimm die Schreibweise der Schlüssel aus der Vorlage. Unbekannte Einträge werden abgelehnt. Schreibe jeden Kommentar mit `//` in eine eigene Zeile. Nach einem Release-Build kannst du im Projektordner die Einstellungen prüfen, ohne einen zweiten Server zu starten.

```powershell
.\server\bin\Release\net10.0\CloudriseReborn.exe --check-config --data data
.\server\bin\Release\net10.0\CloudriseReborn.exe --start-info --data data
```

Der erste Befehl prüft server.json (Code 0 bei Erfolg, 4 bei Konfigurationsfehler). Der zweite zeigt die für die angegebenen Startschalter geplante Betriebsart und Ports. Den laufenden Prozess zeigt `--status`. Bei Anmeldeport 0 gilt Spielport plus 100. Beide effektiven Ports müssen verschieden sein und zwischen 1024 und 65535 liegen.

Unter `housing` kostet das erste Grundstück je Konto standardmäßig 200000 Silber (`firstPrice`), nach Rückgabe kostet ein neues 50000 (`nextPrice`). Beide Werte dürfen zwischen 0 und 1000000000 liegen. Das Spiel zeigt weiterhin seine eigenen Preise an und kann auch bei gesenktem Preis das ursprüngliche Guthaben verlangen.

Das Auktionshaus steht in `server.json` unter `auction`: an oder aus, Pfand, Steuer, höchste Zahl an Angeboten je Figur, wie weit ein spätes Gebot
ein Angebot verlängert und wie lange seine Post im Briefkasten wartet. Pfand, Steuer und die Zahl der Angebote zeigt das Spiel den Spielern mit
seinen eigenen Werten, mit anderen stimmen seine Zahlen nicht mehr.

Das Sammeln steht unter `crafting`: wie lange es dauert, wie viel es gibt, wann derselbe Spieler einen Sammelpunkt wieder nutzen kann, wie oft
seltene Funde kommen und wie viele Sammelpunkte einer Art eine Karte hat. Das sind Regeln dieses Servers. Rezepte, Materialien und Preise kommen
aus dem Spiel.

`skillsByLevel` bestimmt, wann die Fähigkeiten einer Klasse kommen: mit `true`, der Voreinstellung, nach und nach mit der Stufe der Figur und mit manchen
Aufträgen, wie im Original. Mit `false` sind alle von Anfang an da.

Ausrüstung steht unter `gear`: die Chance beim Verstärken, wie viel Haltbarkeit eine Niederlage kostet, ob aufgewertete Stücke an die Figur
gebunden sind und ob Beute von Dungeonbossen an den gebunden ist, der sie bekommt (`bindBossLoot`). Das sind Regeln dieses Servers. Preise, Material und Grenzen kommen aus dem Spiel.

Die Händler für Taumünzen und die Währungen der Weltbosse stehen unter `merchants`: `enabled` und `prices`, ein Faktor für alle ihre Preise.
Waren und Plätze kommen aus dem Spiel, die Preise sind Schätzungen. Der Faktor gilt auch für die Händler der Fraktionen, aber nie
unter dem Preis, den das Spiel nennt.

Gilden stehen unter `guild`: Faktoren für ihre Erfahrung und ihre Gildenmarken und die höchste Erfahrung je Tag (das Spiel selbst zeigt 5000).

Dungeons stehen unter `dungeons`: wie lange ein leerer bleibt, wie er ist, wann jemand hinausgebracht wird, der die Gruppe verlassen hat, wie viele
es gleichzeitig geben darf und ob die kleinste Gruppengröße des Spiels gilt. Mit `fullGroups` auf `false` entfällt die Mindestgruppengröße beim direkten Eintritt. Stufe und Schwierigkeit werden weiterhin geprüft. `mostCopies` zählt auch aktive Housing-Planeten.
`groups` (0 bis 6) bestimmt, wie viele Gruppen gewöhnlicher Gegner auf je 100 Metern Weg zu einem Boss warten, oder vor dem Boss, wo der Weg unbekannt ist. `groupSize` (1 bis 5) ist die Zahl der Gegner in einer Gruppe. `finderPlayers` ist die Zahl der Spieler, die
die Gruppensuche zusammenbringt: 0 heißt wie im Spiel (10, große Dungeons 20), für einen kleinen Server passen 2 bis 5. Ein positiver Wert kann die Zielgröße der Warteschlange nur verkleinern.
`companions` sind Figuren der Geschichte, die mitkämpfen: `on` schaltet sie ein oder aus, `strength` ist ein Faktor für Leben, Angriff und Heilung, ab Stufe `fromLevel` (30) hat ein Charakter sie, `level` (160) sagt, wie stark sie werden, und mit `fit` sind sie nie stärker, als der Dungeon es verlangt. Mit einem von ihnen zählt die kleinste Gruppengröße nicht. Siehe [Battle companions](03-Systems/Battle-Companions.md).

Gegner stehen unter `enemies`: `attack` und `stroll` sagen, ob sie von selbst angreifen und umherlaufen, `sight` ist ein Faktor für ihre Sichtweite. `elite` (3) und `boss` (10) sagen, wie viel mal so viel Leben diese außerhalb der Dungeons haben wie normale Gegner.

Die Lebenspunkte eines Dungeonbosses richten sich nach der Zahl der Spieler im Dungeon, schon ab einem Spieler. Mit viel besserer Ausrüstung fallen seine Bosse schnell: `fitEquipment` unter `dungeons` lässt Ausrüstung nur bis zu der Stufe zählen, für die der Dungeon gemacht ist. In Story ist das immer so.
Bosse stehen unter `bosses`: `health` ist ein Faktor für die Lebenspunkte aller Bosse, `byDifficulty` (an als Vorgabe) macht jede Form eines Dungeons so stark wie im Original, nach der Ausrüstungsstufe, die in den Tabellen des Spiels für sie steht, `world` schaltet die Bosse der offenen Welt an oder aus und
`returnMinutes` sagt, wie lange diese nach einer Niederlage wegbleiben (20). `music` spielt in allen Kämpfen, deren Datei in `data\bosses` keine nennt, zum
Beispiel `event:/bgm/2_2/bgm_temp_swhx_judabosszhandou`. Weitere Namen nennt im Spiel `!music`. `walls` (an als Vorgabe) zeigt rund um den Platz eines Bosskampfs eine Wand aus Licht.

Der Server erstellt beim ersten Start `data\loot.json`. Im Dungeon öffnet jeder berechtigte Spieler seine eigene Truhe. Pro Boss gibt es eine Chance auf Material oder Marken (`boss`, 100 %), auf gelistete Ausrüstung oder eine Kiste (`gear`, 50 %) und auf einen weiteren Gegenstand (`extra`, 5 %). Für die Abschlusstruhe gilt statt der Ausrüstungschance `completion` (100 %). Unter `progress` steht, was für 100 Prozent eines Dungeons zählt und wie lange der versteckte Gegner erreichbar ist und nach wie vielen Minuten fehlende Gegner zum Platz des letzten Bosses kommen (`gatherMinutes`, 0 schaltet das aus), unter `fairness` die Raids mit sicherer Ausrüstung, die Garantie nach Pech, die Klassengrenzen und der Vorzug für neue Teile, unter `tokens` die Zahl der Marken. Die Standardwerte sind Schätzungen. Pro erfolgreichem Wurf gibt es einen Gegenstand, sofern die Liste ihn vorsieht. Vorhandene Einstellungen haben Vorrang. Je nach Schwierigkeit gibt es täglich, donnerstags oder sonntags um 6 Uhr Serverzeit erneut Beute. Ein Zurücksetzen des Dungeons ändert daran nichts. `lootLimits` unter `dungeons` in `server.json` schaltet diese Grenzen ab, dann gibt jede Truhe und jeder Weltboss jedes Mal etwas.

Für andere Gegner gelten `listed` und `common` (Heiltränke ab Stufe 5). Bei gemeinsamer Beute bestimmen `rollSeconds` (60) und `assignSeconds` (120) die Dauer für „Bedarf vor Gier“ und „Leiter verteilt“. Unter `field` steht, was Gegner außerhalb der Dungeons hinterlassen: die Chancen für `packages` und `gear` bei normalen Gegnern, Elite und Bossen, `specials`, `mostItemLevel`, die Faktoren `worthElite` und `worthBoss` für Erfahrung und Geld sowie `worldRare`, `worldGear` und `worldItemLevel` für Weltbosse. Eigene Listen ersetzen die Regeln der jeweiligen Quelle. `rates.drops` in `server.json` multipliziert alle Chancen. Nach Änderungen den Server neu starten.

## Was mit deinem Spiel passiert

Es wird keine Datei des Spiels geändert. `start-client.ps1` setzt nur für den einen Programmstart drei Umgebungsvariablen,
die der Client von sich aus auswertet:

| Variable | Inhalt |
|---|---|
| `gj_uinfo` | `Gruppe:Zone:Servername:Kontotyp:Konto:Benutzernummer` |
| `gj_gates` | `127.0.0.1:8001` |
| `gj_ticket` | Ticket aus der Anmeldung, ohne Passwörter ein beliebiger Text |

Dazu kommt `--fs=data:_index:_index`, dasselbe Argument, das auch Steam übergibt. Ein normaler Start über Steam verhält sich
unverändert. Der Client legt beim Start selbst `settings\`, `ExportFace\`, `ExportPrefab\`, `bin64\gujianol.log` und
`bin64\Log_gujianol.htm` an. Die Oodle-DLL wird aus der Installation geladen und nicht mitgeliefert.

Der Server lauscht nur auf `127.0.0.1`. Mit `-Lan` lässt er das eigene Netz zu und nur mit `-Internet` alle. Ports im Router nur für einen
mit `-Internet` gestarteten Server weiterleiten. Bitte `data\` nicht weitergeben, dort liegen auch die Konten.
Charaktere, Protokoll und die erzeugten Spieldaten liegen in `data\`. Charaktere und Konten stehen in einer SQLite-Datenbank, [DATABASE.md](DATABASE.md#datenbank) erklärt, wie man sie ansieht und ändert. Bitte `data\content` nicht weitergeben, dort stehen Texte des Spiels.
