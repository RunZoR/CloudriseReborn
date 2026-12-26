# CloudriseReborn

*[English version](README.md)*

[![Zum Discord](https://img.shields.io/badge/Discord-Mitmachen-5865F2?style=for-the-badge&logo=discord&logoColor=white)](https://discord.gg/7cFpNnJ6Nc)

**Komm auf unseren Discord** (auf Englisch): <https://discord.gg/7cFpNnJ6Nc>

Inoffizieller MMO-Server von Fans für den Client von *Swords of Legends Online* (getestet mit Version 2.1.19.42851).
Ziel ist ein vollständiger Mehrspieler-Server, den man zu Hause, auf einer LAN-Party oder im Internet betreiben kann.
Er steht noch am Anfang, siehe [Aktueller Stand](#aktueller-stand).

> **Inoffizielles Fanprojekt.** Es besteht keine Verbindung zu Wangyuan Shengtang, Aurogon oder Gameforge, und keine dieser
> Firmen unterstützt oder billigt das Projekt. Namen und Marken gehören ihren Inhabern. Dieses Projekt enthält keine Dateien,
> Texte oder Bilder des Spiels. Du brauchst eine eigene Installation des Spiels.

## Was du brauchst

- Windows 10 oder 11, 64 Bit
- Swords of Legends Online, über Steam installiert oder als vorhandener Spielordner
- [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0) (das SDK, nicht nur die Runtime)
- Wenn du magst, [Git](https://git-scm.com/download/win) für einfachere Updates

## Los geht es mit dem Startfenster

1. Projekt holen: auf GitHub „Code“ → „Download ZIP“ wählen und entpacken. Mit Git geht auch `git clone https://github.com/RunZoR/CloudriseReborn.git`.
2. Im Ordner **`launcher.cmd`** doppelklicken.
3. Oben wählen, was du möchtest. Das Fenster ist auf Englisch:

| Knopf | Wofür |
|---|---|
| **This PC** (dieser PC) | Allein spielen. Kein Konto, kein Passwort |
| **Host LAN** (LAN eröffnen) | Freunde im selben Netz spielen bei dir mit |
| **Host internet** (Internet eröffnen) | Freunde von überall spielen bei dir mit |
| **Join** (beitreten) | Beim Server eines anderen mitspielen |

Der Spielordner wird meist von selbst gefunden. Der erste Start dauert etwas länger, weil der Server gebaut wird und die Spieldaten aus deinem Client liest.

### Allein spielen

„This PC“ ausgewählt lassen und **Start game** (Spiel starten) drücken. Der Server öffnet sich in einem eigenen Fenster, danach startet das Spiel. Dort eine Taste drücken,
einen Charakter erstellen und „Enter Game“ wählen. Zum Beenden erst das Spiel schließen, dann im Serverfenster Strg+C drücken.

### Einen Server für andere eröffnen

<img src="docs/bilder/launcher-lan.png" width="430" alt="Startfenster mit LAN eröffnen und der Einladung zum Kopieren">

1. Läuft schon ein Server auf deinem PC, beende ihn zuerst: in sein Fenster klicken, Strg+C drücken. Das Startfenster sagt dir das auch.
2. „Host LAN“ oder „Host internet“ wählen.
3. Beim ersten Mal ein Passwort festlegen. Dein Konto wird Verwalter. Mit dem Kontonamen `local` behältst du die Figuren, mit denen du allein gespielt hast.
4. **Start game** drücken, oder vorher „Start the server only“ (nur den Server starten) ankreuzen.
5. Unten erscheint eine **Einladung**. „Copy“ drücken und sie deinen Mitspielern direkt schicken, am besten im privaten Chat.

Fragt Windows nach der Firewall, im LAN nur private Netzwerke erlauben. Für das Internet musst du außerdem zwei Ports in deinem Router freigeben.
Wie das geht, steht in [docs/HOSTING.de.md](docs/HOSTING.de.md), ebenso Linux, Sicherungen und das Aktualisieren.

### Beim Server eines anderen mitspielen

<img src="docs/bilder/launcher-beitreten.png" width="430" alt="Startfenster mit Beitreten und eingefügter Einladung">

1. „Join“ wählen und die Einladung in das erste Feld einfügen.
2. Beim ersten Mal „Register a new player account“ (neues Spielerkonto) ankreuzen und dir Kontonamen und Passwort ausdenken. Jeder braucht einen eigenen Namen.
3. **Log in and play** (anmelden und spielen) drücken.

Beim nächsten Mal merkt sich das Fenster den Server. Du gibst nur noch dein Passwort ein. Öffnet sich ein kleines minimiertes Fenster, lass es offen: Es gehört zur sicheren Verbindung.

### Was ist der Fingerabdruck?

Der Ausweis des Servers: 64 Zeichen, die nur zu diesem einen Server gehören. Damit merkt dein PC, ob er wirklich beim Server deines Freundes gelandet ist, **bevor** er dein Passwort schickt.

- **Muss ich etwas eingeben?** Nein. Er steckt schon in der Einladung. Wer den Server eröffnet, gibt ihn nie irgendwo ein.
- **Muss er übereinstimmen?** Ja, genau. Es gibt aber nur einen, den des Servers. Dein PC vergleicht ihn mit dem aus der Einladung.
- **Und wenn er fehlt oder nicht passt?** Dann wird nichts gesendet und du siehst, warum. Kennt dein PC den Server schon, brauchst du ihn nicht noch einmal.
- **Ändert er sich?** Nur wenn der Betreiber seinen Ordner `data` verliert oder neu anlegt. Dann schickt er eine neue Einladung.

### Neue Version holen

Server beenden, `git pull` ausführen und `launcher.cmd` wieder starten. Ohne Git: neu herunterladen und den alten Ordner `data` in den neuen kopieren. Darin liegen deine Charaktere.

### Was noch nicht ausprobiert ist

LAN und Internet haben wir bisher nur auf einem PC geprüft, den Internet-Modus auch noch nicht mit dem echten Spiel. Fang mit Leuten an, die du kennst.

## Alternative: Kommandozeile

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
.\server\bin\Release\net10.0\CloudriseReborn.exe --list-accounts --data data
.\server\bin\Release\net10.0\CloudriseReborn.exe --set-password <Name> --data data
.\server\bin\Release\net10.0\CloudriseReborn.exe --grant-admin <Name> --data data
.\server\bin\Release\net10.0\CloudriseReborn.exe --revoke-admin <Name> --data data
```

`--set-password` hilft bei vergessenen Passwörtern. Das letzte Verwalterkonto behält seine Rolle. Bei laufenden Spielverbindungen gilt eine neue Rolle nach der nächsten Anmeldung.

## Den Server einstellen

Der laufende Server entscheidet über die Anmeldung. `start.cmd` fragt seinen Modus ab und übernimmt auch die Ports. Du kannst den Stand im Projektordner mit `.\server\bin\Release\net10.0\CloudriseReborn.exe --status` ansehen. `local` bedeutet lokaler Testbetrieb, `accounts` lokal mit Passwort, `lan` Heimnetz mit Passwort und `internet` für alle, mit Passwort und Verschlüsselung. Ohne laufenden Server liefert die Abfrage den Rückgabewert 3.

Mit `start.cmd -Konten -Account <Name>` verlangst du auch auf dem eigenen PC ein Passwort. Der Kontoname bestimmt, welche Charaktere du siehst. Deine bisherigen Figuren aus dem Standardstart gehören zu `local`.

Nur `start.cmd -Lan` oder direkt `CloudriseReborn.exe --lan` startet den Server für andere Rechner. Wenn `lan` in der Datei auf `true` steht, bleiben bei einem Start ohne diesen Schalter die Passwörter Pflicht und die Verbindung lokal. Vor einem Wechsel der Betriebsart den laufenden Server beenden.

`server.example.json` als `data\server.json` speichern und ändern: Name von Server und Realm, Ports, LAN, Raten für Erfahrung, Geld und
Beute. Die Datei erklärt jeden Eintrag. Danach den Server neu starten. Angaben beim Start wie `-Port` gehen vor.

## Wenn etwas nicht klappt

| Problem | Lösung |
|---|---|
| „Host LAN“ oder „Host internet“ startet nicht | Es läuft noch ein Server in einer anderen Betriebsart. In sein Fenster klicken und Strg+C drücken |
| „The fingerprint does not match“ | Den Betreiber um eine neue Einladung bitten. Dein Passwort wurde nicht gesendet |
| Spielordner wird nicht gefunden | Im Startfenster „Browse …“ drücken, oder `.\start.cmd -Client "D:\Pfad\zu\Swords of Legends Online"` |
| „Es fehlt das .NET 10 SDK“ | SDK installieren, danach ein neues Fenster öffnen |
| Port 8001 ist belegt | `.\start.cmd -Port 8002` |
| Das Spiel startet, verbindet aber nicht | Über `start.cmd` starten, nicht über Steam. In `data\server.log` nachsehen |
| Nur den Server starten | `.\start.cmd -NurServer` |

## Aktueller Stand

**Es geht:** Charakter erstellen, Welt betreten, laufen, Karten wechseln, Kämpfen, Quests mit Gesprächen, Objekten, Orten und Gegnern und Mehrspieler. Spieler in der Nähe sehen einander laufen und können im Umgebungschat schreiben. Es gibt eine Tasche mit Gegenständen, Geld, Ausrüstung mit Werten, Questbelohnungen, Läden, Bank und Stufen.

Gruppen, Handel und erste Buffs funktionieren ebenfalls. Fähigkeiten lernen, Gilden und Housing fehlen noch.

**Als Nächstes:** mehr Tiefe im Kampf und weitere Quests.

Was bestätigt und was nur geraten ist, steht in [docs/STAND.md](docs/STAND.md).

Verwalter haben Chatbefehle für Stufe, Gegenstände, Silber, Teleport, Heilen, Kicken, Sperren und Servernachrichten.
`!help` im Spiel zeigt sie, die Beschreibung (englisch) steht in [docs/COMMANDS.md](docs/COMMANDS.md).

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
Charaktere, Protokoll und die erzeugten Spieldaten liegen in `data\`. Charaktere und Konten stehen in einer SQLite-Datenbank, [docs/DATABASE.md](docs/DATABASE.md#datenbank) erklärt, wie man sie ansieht und ändert. Bitte `data\content` nicht weitergeben, dort stehen Texte des Spiels.

## Mitentwickeln

- [docs/HOSTING.de.md](docs/HOSTING.de.md): Einen Server ins Internet stellen
- [AGENTS.md](AGENTS.md): Einstieg und Regeln, auch für KI-Programme
- [docs/PROTOKOLL.md](docs/PROTOKOLL.md): Nachrichten und Datenformate
- [docs/WERKZEUGE.md](docs/WERKZEUGE.md): Client-Skripte und Tabellen lesen
- [CHANGELOG.md](CHANGELOG.md)

Selbsttest ohne Spiel: `dotnet run -c Release --project server -- --selftest`

## Lizenz

[GNU Affero General Public License v3.0](LICENSE). Wer eine veränderte Fassung für andere betreibt, muss ihnen den Quelltext anbieten.
Die Lizenz gilt nur für Code und Dokumentation in diesem Repository, nicht für das Spiel.
