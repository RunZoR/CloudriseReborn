# CloudriseReborn

[![Zum Discord](https://img.shields.io/badge/Discord-Mitmachen-5865F2?style=for-the-badge&logo=discord&logoColor=white)](https://discord.gg/7cFpNnJ6Nc)

**Komm auf unseren Discord** (auf Englisch): <https://discord.gg/7cFpNnJ6Nc>

*[English version](README.md)*

Inoffizieller MMO-Server von Fans für den Client von *Swords of Legends Online* (getestet mit Version 2.1.19.42851).
Spiel allein, mit Freunden im Heimnetz oder eröffne deine eigene Welt im Internet.
Das Projekt steht noch am Anfang.

> **Inoffizielles Fanprojekt.** Es besteht keine Verbindung zu Wangyuan Shengtang, Aurogon oder Gameforge, und keine dieser
> Firmen unterstützt oder billigt das Projekt. Namen und Marken gehören ihren Inhabern. Dieses Projekt enthält keine Dateien,
> Texte oder Bilder des Spiels. Du brauchst eine eigene Installation des Spiels.

## Was schon geht

Im echten Spiel ausprobiert:

- Charaktere erstellen und die Welt betreten, laufen, Doppelsprung, Ausweichen, Sprint und Hinsetzen
- Mit Mounts am Boden reiten
- Mit Figuren reden, Quests machen, kämpfen, Stufen aufsteigen
- Tasche, Ausrüstung, Geld, Läden und Bank
- Gruppen und Handel, und zwei Spiele auf einem PC sehen einander
- Ein Shopfenster, in dem man mit Münzen Kleidung kauft, und eine Shop-Verwaltung für den Betreiber
- Chatbefehle für Verwalter ([docs/COMMANDS.md](docs/COMMANDS.md), englisch)

Offene Punkte

- Fliegen und Gleiten wurden im Spiel beobachtet. Boost und die erste Zwischensequenz müssen noch geprüft werden.
- Grundstückskauf und Inselreise sind in einzelnen Fällen bestätigt. Möbelplatzierung und Herstellung sind noch offen.
- Fähigkeitsstufen und Gildenland fehlen.
- LAN und Internet sind noch nie zwischen zwei PCs ausprobiert worden

Vieles mehr ist gebaut, aber nur mit dem automatischen Test geprüft. Einzelheiten stehen in [docs/STATUS.md](docs/STATUS.md).

## Was du brauchst

- Windows 10 oder 11, 64 Bit
- Swords of Legends Online, über Steam installiert oder als vorhandener Spielordner

## In drei Schritten

**1. Herunterladen.** `CloudriseReborn-windows-x64.zip` aus dem [neuesten Release](https://github.com/RunZoR/CloudriseReborn/releases/latest) holen und den ganzen Ordner entpacken. Dort erscheint jeden Abend eine neue Version, wenn sich etwas geändert hat. Lieber selbst bauen? Siehe [aus dem Quelltext](docs/SETUP.de.md#aus-dem-quelltext).

**2. Startfenster öffnen.** Im Ordner **`launcher.cmd`** doppelklicken.

**3. Wählen, wie du spielen willst.** Das Fenster ist auf Englisch:

| Knopf | Wofür |
|---|---|
| **This PC** (dieser PC) | Allein spielen. Kein Konto, kein Passwort |
| **Host LAN** (LAN eröffnen) | Freunde im selben Netz spielen bei dir mit |
| **Host internet** (Internet eröffnen) | Freunde von überall spielen bei dir mit |
| **Join** (beitreten) | Beim Server eines anderen mitspielen |

Der Spielordner wird meist von selbst gefunden. Der erste Start dauert einige Minuten, weil der Server die Spieldaten aus deinem Client liest. Der Download selbst enthält keine Spieldaten.
Warnt Windows vor einem unbekannten Herausgeber, liegt das daran, dass das Programm nicht signiert ist: „Weitere Informationen“ → „Trotzdem ausführen“.

### Allein spielen

„This PC“ ausgewählt lassen und **Start game** (Spiel starten) drücken. Der Server öffnet sich in einem eigenen Fenster, danach startet das Spiel. Dort eine Taste drücken,
einen Charakter erstellen und „Enter Game“ wählen. Zum Beenden erst das Spiel schließen, dann im Serverfenster Strg+C drücken.

### Für andere eröffnen

<img src="docs/assets/launcher-lan.png" width="430" alt="Startfenster mit LAN eröffnen und der Einladung zum Kopieren">

1. Läuft schon ein Server auf deinem PC, beende ihn zuerst: in sein Fenster klicken, Strg+C drücken.
2. „Host LAN“ oder „Host internet“ wählen.
3. Beim ersten Mal ein Passwort festlegen. Dein Konto wird Verwalter. Mit dem Kontonamen `local` behältst du die Figuren, mit denen du allein gespielt hast.
4. **Start game** drücken, oder vorher „Start the server only“ (nur den Server starten) ankreuzen.
5. Unten erscheint eine **Einladung**. „Copy“ drücken und sie deinen Mitspielern schicken, am besten im privaten Chat.

Fragt Windows nach der Firewall, im LAN nur private Netzwerke erlauben. Für das Internet musst du außerdem zwei Ports in deinem Router freigeben, siehe [docs/HOSTING.de.md](docs/HOSTING.de.md).

### Einem Freund beitreten

<img src="docs/assets/launcher-join.png" width="430" alt="Startfenster mit Beitreten und eingefügter Einladung">

1. „Join“ wählen und die Einladung in das erste Feld einfügen.
2. Beim ersten Mal „Register a new player account“ (neues Spielerkonto) ankreuzen und dir Kontonamen und Passwort ausdenken. Jeder braucht einen eigenen Namen.
3. **Log in and play** (anmelden und spielen) drücken.

Nach einem erfolgreichen Start oder einer Anmeldung merkt sich das Fenster deine Eingaben, für Hosten und Beitreten getrennt, und trägt sie beim nächsten Mal ein. Das Passwort liegt verschlüsselt für dein Windows-Konto auf dem PC. Nimm den Haken bei „Remember the password on this PC“ weg, um es zu löschen. Öffnet sich ein kleines minimiertes Fenster, lass es offen: Es gehört zur sicheren Verbindung.

## Wenn etwas nicht klappt

| Problem | Lösung |
|---|---|
| „Host LAN“ oder „Host internet“ startet nicht | Es läuft noch ein Server in einer anderen Betriebsart. In sein Fenster klicken und Strg+C drücken |
| „The fingerprint does not match“ | Den Betreiber um eine neue Einladung bitten. Dein Passwort wurde nicht gesendet |
| Spielordner wird nicht gefunden | Im Startfenster „Browse …“ drücken |
| „The server is missing“ | Die ganze ZIP-Datei entpacken, das Startfenster nicht darin öffnen |
| „The finished server could not be downloaded“ | Internetverbindung prüfen und neu starten. Das kommt nur mit dem Quelltext und ohne .NET SDK vor |
| Port 8001 ist belegt | [Einen anderen Port nehmen](docs/SETUP.de.md#kommandozeile) |
| Das Spiel startet, verbindet aber nicht | Über das Startfenster starten, nicht über Steam. In `data\server.log` nachsehen |

Kommst du nicht weiter? Frag im [Discord](https://discord.gg/7cFpNnJ6Nc).

## Neue Version holen

Server beenden, das [neueste Release](https://github.com/RunZoR/CloudriseReborn/releases/latest) in einen neuen Ordner entpacken und den alten Ordner `data` hineinkopieren. Darin liegen deine Charaktere.
Mit Git: Server beenden, `git pull` ausführen und `launcher.cmd` wieder starten.

## Mehr dazu

- [docs/SETUP.de.md](docs/SETUP.de.md): Fingerabdruck, Kommandozeile, Konten, Shop, Servereinstellungen und was mit deinem Spiel passiert (keine Spieldatei wird geändert)
- [docs/HOSTING.de.md](docs/HOSTING.de.md): im Internet, unter Linux oder mit [Docker](docs/HOSTING.de.md#docker) betreiben, Sicherungen
- [docs/DATABASE.md](docs/DATABASE.md#datenbank): wo Konten und Charaktere gespeichert sind
- [CHANGELOG.md](CHANGELOG.md): was sich geändert hat

## Mitentwickeln

Öffne docs als Obsidian-Vault oder nutze die [Projektübersicht](docs/00-Home/Dashboard.md) auf GitHub.

- [AGENTS.md](AGENTS.md): Einstieg und Regeln, auch für KI-Programme
- [docs/PROTOCOL.md](docs/PROTOCOL.md): Nachrichten und Datenformate
- [docs/TOOLS.md](docs/TOOLS.md): Client-Skripte und Tabellen lesen

Selbsttest ohne Spiel: `dotnet run -c Release --project server -- --selftest`

## Lizenz

[GNU Affero General Public License v3.0](LICENSE). Wer eine veränderte Fassung für andere betreibt, muss ihnen den Quelltext anbieten.
Die Lizenz gilt nur für Code und Dokumentation in diesem Repository, nicht für das Spiel.
