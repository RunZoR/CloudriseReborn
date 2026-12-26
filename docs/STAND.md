# Stand, Fahrplan und offene Fragen

## Am echten Client bestätigt

- Fähigkeitsbuch (Barde, 26.12.2026): Kampfart mehrmals gewechselt (492), vier Glyphen je Kampfart eingesetzt (294) und fünf Fähigkeiten je Kampfart ausgewählt (35). Der Spieler hat bestätigt, dass es geht. Andere Klassen sind am Client noch nicht ausprobiert.
- Kochen (Karte 3006, 26.12.2026): Am Herd mit F geöffnet, unter „Stew“ je eine Portion Wildgemüse und Chinakohl auf zwei Plätzen eingesetzt. Der Ladebalken lief, beide Zutaten und der Brennstoff wurden abgezogen, der Gemüseeintopf erschien als Ergebnis und kam in die Tasche. Zutaten für diesen Test mit Verwalterbefehlen bereitgestellt.
- Einstellungen und Fähigkeitenleiste je Figur (Datenbankversion 6): Auf Karte 3006 blieben nach Neustart von Server und Client der zusätzliche Chatreiter, die Chat-Zeitstempel-Einstellung, das angepasste HUD und die erste Schnellleiste mit neun Plätzen erhalten. Die über den Testspieler gesetzte Fähigkeit war in der zweiten Schnellleiste und im Feld für die rechte Maustaste sichtbar. Gesehen von Codex am 26.12.2026 mit einer Testfigur auf einem eigenen Testserver, noch nicht vom Projektinhaber.
- „Festgesteckt“ (im englischen Systemmenü „Unstuck“, 352): Auf Karte 3006 fiel eine Fox Mage nach Bestätigung um und hatte 0 LP. Nach fünf Sekunden lud der Server den Reisepunkt der Karte, die Figur hatte wieder volle LP und konnte springen. Der Client meldete beim Neuladen Fehler in den Ereignissen für Kartenwechsel, Fähigkeitenleiste und Sammlung. Der Selbsttest prüft zusätzlich Anfragen außerhalb der Welt, unerwartete Argumente und Wiederholungen. Seitdem kommt statt der fünf Sekunden das Fenster mit der Auswahl, das ist am Client noch offen.
- Ausweichen, Doppelsprung (auch ohne Ausweichen davor) und Hinsetzen. Mounts am Boden mit Bewegung. Die Frisuren in der Welt stimmen.
- Am 26.12.2026 vom Projektinhaber im Spiel bestätigt: Startfenster, Shopfenster samt Kaufen, Anziehen und Vorschaubildern, Münzen und Gekauftes je Konto,
  Shop-Verwaltung mit Preisänderung im laufenden Spiel, Verwalterbefehle im Chat (welche einzeln, ist nicht festgehalten), Stufe und Silber nach der Umstellung auf SQLite,
  Video an der Mauer in der ersten Quest.
- Verbindung, Verschlüsselung (XTEA), Kompression (Oodle Network), Anmeldung
- Startfenster (`launcher.cmd`), Weg „This PC“ ohne Passwort: baut und startet Server und Spiel, der Client meldet sich an (bis zur Charaktererstellung gesehen)
- Charakter erstellen, Charakterliste, Auswahl
- Eintritt in die Spielwelt auf Karte 5, Laufen, Lauftempo 100
- Lebenspunkte, normales Bild
- NPCs sichtbar, Dialog mit Originaltext und Zwischensequenz, Questanzeige rechts, Punktspur auf der Minikarte
- Quests 2932 bis 2936 durchgespielt, 2955 beginnt danach von selbst
- Quest 921 auf Karte 14 angenommen und abgegeben, stellvertretend für die Gesprächsquests
- Quest 1137 auf Karte 2: Objekt benutzt, Zähler und Wegmarke stimmen. Quest 1120: Ort erreicht und abgegeben
- Quests mit eigenem Ablauf: 3583 auf Karte 3000 (NPC ansprechen, derselbe NPC nimmt sie gleich ab) und 2573 auf Karte 3 (Ort erreichen, Wegpunkt mit
  Entfernung). Zähler und Belohnung stimmen, 2583 beginnt danach von selbst
- Kartenwechsel per Chatbefehl, auch auf dieselbe Karte (neuer Eintritt in etwa 0,5 Sekunden)
- Gespeicherte Position und Blickrichtung nach einem Neustart
- NPC-Namen und Titel übersetzt
- Mehrspieler: zwei Clients auf einem PC sehen einander mit Aussehen und Namen, der Chat (Umgebung) erscheint mit Sprechblase,
  Laufen anderer Spieler ist flüssig
- Quest 1117 auf Karte 2: Gegner besiegt und abgegeben, stellvertretend für die Quests mit Gegnern
- Kampf auf Karte 5 mit einem Testgegner (615): Startausrüstung und Schwert, Fähigkeitenleiste, Fähigkeiten auf Q und E, Schaden,
  Lebensbalken über dem Gegner, Tod, Rückkehr, Verfolgung, Gegenwehr mit Bewegung, Schadenszahlen, eigene Lebenspunkte sinken, Wiederbelebung nach dem Tod
- Tasche auf Karte 2 und 3005: Gegenstände bekommen, Trank benutzen, Waffe ablegen, Beutel als Erweiterung (24 auf 32 Plätze), Speichern
  und Laden, Umschalten der Ausrüstungssets
- Quest 3588 auf Karte 3005: Belohnung wird angezeigt, 500 Silber und drei Gegenstände kommen an
- Ausrüstungswerte: Zahlen im Charakterfenster und am Gegenstand, Waffe per Rechtsklick anlegen, Kampf damit, 20 Silber für den Gegner
- Läden auf Karte 14: Händler mit Symbol in der Welt und auf der Karte, Fenster mit Waren, kaufen, verkaufen, zurückkaufen
- Qi und Klassenpunkte (Klasse 2): Kosten, Rückgewinnung, Erholung, Fähigkeit mit Punktkosten wird benutzbar
- Abklingzeiten: Anzeige läuft über einen Kartenwechsel weiter, danach geht die Fähigkeit wieder
- Bank auf Karte 2: Lagerverwalter, einlagern, abholen, sortieren
- Stufen: Quest 2955 zeigt 80 Erfahrung als Belohnung und gibt sie, ein Gegner gibt 10, Balken, Stufe am Namen, Animation beim Aufstieg (per `!stufe`)
- Buffs: `!buff 1034052` zeigt Symbol und Restzeit, die Figur läuft rund ein Drittel schneller (Koordinaten verglichen), nach 20 Sekunden ist er weg
- Ladungen: nach einem Kartenwechsel zeigt der Client den Stand des Servers und lädt von dort weiter auf (R von 0 auf 4)
- Gruppen mit zwei Clients (Karten 5 und 2): Einladung über den Namen im Chat, Annahme, Gruppenfenster, Gruppenchat, Zeichen über dem Kopf, Leitung übergeben,
  Bestand nach einem Kartenwechsel, Austritt des Leiters und Auflösung der Gruppe
- Handel mit zwei Clients auf Karte 5: Anfrage über das Zielporträt, Anfragefenster, Handelsfenster, eine Waffe und Geld hineinlegen, beide sperren, entsperren, beide bestätigen, Tausch kommt an. Eine nicht angenommene Anfrage läuft ab (vom Projektinhaber nachgespielt)

- Anmeldung mit Passwort: `login.ps1` holt das Ticket, der Client meldet sich damit an und bekommt die Serverliste. Ohne gültiges Ticket weist der Server ihn ab,
  der Client meldet „Account authentication has failed. Please try again later.“ (`error auth-failed`). Das Ticket steht nicht in seinem Protokoll. Der Servername aus `data/server.json` steht im Fenstertitel und in der Charakterauswahl, auch mit Umlaut.
- Mounts am Boden (King, Karte 5, Mounts 2565 und 2528): Gegenstand schaltet frei, das Mount steht in der Liste, aufsteigen, reiten, absteigen. Seit dem 26.12.2026 bewegen sich auch die Tiere (vom Projektinhaber gesehen).
- Regeln beim Laufen, Springen, Kämpfen (Q, E, R) und Ansprechen eines NPC mit einem Verwalterkonto: ein Fehlalarm beim Sprung, behoben, danach nur im Selbsttest geprüft
- Minimap auf Karten mit Teilkarten (Eigenschaft 227, `server/Areas.cs`): Auf Karte 5 passt sie, vom Projektinhaber am 25.12.2026 gesehen. Andere Karten und die Grenzen zwischen den Teilkarten sind nicht geprüft.

- Shop mit Kleidung: Das Fenster öffnet sich, kaufen und anziehen funktioniert (vom Projektinhaber am 26.12.2026 gesehen, noch mit Guthaben je Figur). Zwei Waren hatten kein Vorschaubild.

## Gebaut, aber nur im Selbsttest geprüft

- Fünf Konfigurationen je Kampfart (378) und Fähigkeiten auf den Maustasten je Konfiguration (487). Eine neue Konfiguration beginnt als Kopie der vorigen. Daten in `combat.json` (`choices`, `glyphs`) aus `skill_choice`, `skill_upgrade` und `remnant_page`.
- Gildenstufen, Fähigkeiten, Aufgaben und Gildenbank (`Guilds.Growth.cs`, `Guilds.Bank.cs`, `GuildRules.cs`, Daten in `guilds.json`, Datenbankversion 13, Nachrichten in `docs/PROTOKOLL.md`): Erfahrung bis zur Tagesgrenze, Gildenmarken, Fähigkeiten auf Dauer oder für eine Woche (höchstens vier im Voraus), Empfehlungen, Aufgaben mit Aktivität und Belohnungen, Lager mit 60 Plätzen je Seite und Rechten je Rang und Seite.
  Tasche und Lager werden in einem Schritt gespeichert. Geprüft mit mehreren Spielern zugleich: zwei nehmen denselben Stapel, einer bekommt ihn. Umbau an einer Kopie der echten Datenbank geprüft (Version 5 auf 13).
  Es wirken: Seiten (2, 7, 10, 13, 15), Mitglieder (4, 9, 12, 14, 16), Erfahrung für Gegner (1, 6), Briefe ohne Porto (11), Sammeln (101), kürzere Wartezeit am Ort (105), billigere Reparatur (113). Der Rest (3, 5, 8, 17–20, 102–104, 106–108, 111, 118) lässt sich nicht kaufen. Es zählen die Aufgaben 1 (Anmelden), 3 (Quest), 13 und 14 (Quests und Stufen neuer Mitglieder).
  **Am Client ist noch nichts davon gesehen.** Zum Testen in einer Gilde: `!guild exp 100000`, `!guild tokens 1000`, im Gildenfenster Fähigkeiten kaufen, dann `!npc 7753` und die Truhe „盟会仓库“ anklicken. Zuerst prüfen: steht die Truhe da und öffnet sie das Lager, lassen sich Sachen hinein- und herausziehen, teilen und stapeln, sieht der zweite Client es sofort, stimmen Stufe, Marken und Tageserfahrung, lässt sich eine Fähigkeit kaufen,
  stehen die Aufgaben mit Zählern da, lassen sich die Rechte je Seite einstellen, zeigt das Reparieren mit Fähigkeit 113 noch den vollen Preis (abgezogen werden 10 % weniger). Fehler in `gujianol.log` mit „guild“ notieren.
- Dungeons, Kern von C4 (`Instances.cs`, `Dungeons.cs`, `Game.Dungeons.cs`, Daten in `dungeons.json`, Nachrichten in `docs/PROTOKOLL.md`): 31 Dungeons, 22 davon mit Eingang in der offenen Welt, 96 Bosse. Jede Gruppe (oder ein Spieler allein) bekommt ihre eigene Kopie der Karte mit eigenen Gegnern.
  Eingänge, Stufen, Gruppengrößen, Schwierigkeiten und die Plätze der Bosse stehen im Client. Gespeichert wird immer der Platz vor dem Eingang: Abmelden, Verbindungsabbruch, Gruppenwechsel und Neustart setzen niemanden fest. Geprüft mit zwei Gruppen gleichzeitig.
  **Am Client ist noch nichts davon gesehen.** Zum Testen: `!level 40`, `!dungeon 1028` (führt zum Eingang auf Karte 2), Portal ansprechen, erste Schwierigkeit, betreten. Oder `!dungeon 1028 1` direkt hinein. Zuerst prüfen: steht das Portal, öffnet und schließt sich das Fenster, lädt die Karte, steht man auf dem Boden, stehen die Bosse,
  führt das Portal nach dem Boss weiter, geht `!leave`, erscheint nach dem Tod der dritte Knopf „Leave the dungeon“, geht das Zurücksetzen. Mit zwei Clients ohne Gruppe: im selben Dungeon sieht man sich nicht. Fehler in `gujianol.log` mit „dungeon“ oder „scene“ notieren.
- Ausrüstung aufwerten und reparieren (A6, `Forge.cs`, `Game.Forge.cs`, Datenbankversion 12, Nachrichten in `docs/PROTOKOLL.md`): Verstärken mit Silber und Material, Verzaubern, Abnutzung bei einer Niederlage gegen Gegner, Reparieren beim Händler. Preise, Material, höchste Stufe, Zuwachs und Reparaturpreis kommen aus dem Client.
  Bezahlen und Ergebnis werden in einem Schritt gespeichert. Stufe, Verzauberung und Abnutzung bleiben bei Handel, Post, Auktionshaus und Rückkauf am Stück. 18797 von 28786 Teilen lassen sich verstärken, 2134 Waffen und Rüstungen haben im Client nicht für jede Stufe einen Preis und enden dort.
  **Am Client ist noch nichts davon gesehen.** Zum Testen: `!level 73`, `!kit` (Waffe, Material, Silber, Verzauberung), dann im Fenster zum Verstärken und durch Benutzen der Verzauberung; `!wear 50`, danach bei einem Händler reparieren. Zuerst prüfen: wartet das Fenster nach dem Balken nicht ewig, steigen Stufe und grüner Zuwachs am Gegenstand, steht die Verzauberung im Hinweisfenster, stimmt der angezeigte Reparaturpreis mit dem abgezogenen, ändert sich das Symbol für die Haltbarkeit.
- Berufe (`Crafting.cs`, `Game.Crafting.cs`, Datenbankversion 11, Nachrichten in `docs/PROTOKOLL.md`): Rohstoffe an Sammelpunkten holen, in die Materialtasche umwandeln, Material veredeln, Rezepte beim Lehrer, aus Rollen oder durch Quests lernen, am Handwerkstisch (制造台) herstellen. Abziehen und Geben geschieht in einem Schritt, bei voller Tasche oder Weggehen passiert nichts.
  **Am Client ist noch nichts davon gesehen.** Zuerst prüfen, auf Karte 3006 (Start der Fox Mage): stehen die Sammelpunkte, der Tisch und der Lehrer beim Reisepunkt, läuft beim Anklicken der Ladebalken, landet der Rohstoff in der Tasche, lässt er sich in Material umwandeln, öffnet der Lehrer sein Fenster, stimmt die Materialanzeige, stellt der Tisch her.
  Zum Testen: `!learn 6012`, `!material 4011 10`, `!material 2021 10`, `!money 5000`, dann am Tisch herstellen. Offen sind Berufsstufen und ihre Erfahrung, größere Materialtasche und kritische Ergebnisse.
- Weitere Kochrezepte (`Cooking.cs`, Nachrichten in `docs/PROTOKOLL.md`): 119 Rezepteinträge aus den lokalen Tabellen. Der Selbsttest öffnet das Fenster, kocht einen Eintopf und prüft, dass ungültige Zutaten, ein fehlender Herd und fehlender Brennstoff abgewiesen werden. Für den Einstieg gibt es Brennstoff und Gemüse beim Gemischtwarenhändler (Laden 57).
  Unsere Regeln: ein Herd je Reisepunkt, maximal vier Zutaten ohne Brennstoff. Bei mehreren Treffern gewinnt das Rezept mit den meisten ausdrücklich verlangten Gegenständen, dann die kleinste Rezeptnummer. Zufällige Zusatzwerte (`cook_pool`), gelernte Kochrezepte, Farbstoffe und Angeln fehlen.
- Geraten bei den Berufen: Standorte von Tisch, Lehrern und Sammelpunkten (nahe dem Reisepunkt, im Original verteilt), Sammeldauer 3 s, 1 Stück, neu nach 60 s je Spieler, seltene Funde 5 %, Abbruch ab 1,5 m Bewegung. Ein Rezept, das Ruf verlangt, lässt sich nicht lernen.
- Gilden, Kern von B4 (`Guilds.cs`, `Game.Guilds.cs`, Datenbankversion 10, Nachrichten in `docs/PROTOKOLL.md`): gründen, einladen, bewerben, annehmen und ablehnen (auch Abgemeldete), austreten, entfernen, zehn Ränge mit Rechten, Notizen, Ankündigung, Werbetext, Gildenliste und Suche, Leitung übergeben, auflösen (`!guild disband NAME`), Gildenchat (Kanal 6), Name über dem Kopf (Eigenschaften 106 und 107).
  Jede Änderung liest die Gilde neu und speichert sie als Ganzes, auch wenn zwei zugleich etwas tun. Wer eine Gilde leitet, lässt sich nicht löschen. Umbau an einer Kopie der echten Datenbank geprüft (Version 5 auf 10), alle Charaktere gleich.
  **Am Client ist noch nichts davon gesehen.** Zuerst prüfen: steht der Gildenverwalter („盟会管理员“ oder „盟会管事“) bei den Händlern, öffnet er das Fenster zum Gründen, erscheint danach das Gildenfenster mit Mitgliedern und Rängen, erscheint die Einladung beim zweiten Client, kommt der Gildenchat an, stimmt „abgemeldet seit“, steht der Name über dem Kopf. Fehler in `gujianol.log` mit „guild“ notieren.
- Auktionshaus (B5, `AuctionHouse.cs`, `Game.Auction.cs`, `Goods.cs`, Datenbankversion 9, Nachrichten in `docs/PROTOKOLL.md`): anbieten, suchen, bieten, sofort kaufen, zurückziehen, Ablauf. Ware und Silber kommen immer per Post, auch bei Abgemeldeten. Tasche, Angebot und Brief werden in einem Schritt gespeichert. Wer etwas anbietet oder Höchstbietender ist, lässt sich nicht löschen. Einstellungen unter `auction` in `server.json`.
  **Am Client ist noch nichts davon gesehen.** Zuerst prüfen: steht der Auktionator („龙星商会“, Symbol auf der Karte geraten) bei den Händlern, öffnet er das Fenster, stimmen Suche, Kategorien und Sortierung, lässt sich ein Gegenstand einstellen (Pfand wie angezeigt), kommt nach dem Kauf der Brief.
- Post (`Mail.cs`, `Game.Mail.cs`, Datenbankversion 8, Nachrichten in `docs/PROTOKOLL.md`): Briefe mit Text, Geld und bis zu acht Gegenständen, auch an Abgemeldete, Nachnahme, zurückschicken, löschen, Briefe vom Server (`!gift`). Tasche und Brief werden in einem Schritt gespeichert, doppelte Klicks geben alles nur einmal, bei voller Tasche bleibt der Gegenstand im Brief.
  Umbau an einer Kopie der echten Datenbank geprüft. **Am Client ist noch nichts davon gesehen.** Zuerst prüfen: steht der Bote („信使“, neben den Händlern) auf der Karte, öffnet er das Fenster, lassen sich Gegenstände hineinlegen, verschwinden sie nach dem Senden, zeigt der Brief Gegenstände und Restzeit, geht „alles nehmen“.
- Beute (`Loot.cs`, `Game.Loot.cs`): Gegner mit Liste im Client geben einen Gegenstand daraus, alle anderen einen Heiltrank passend zur Stufe. Er liegt sofort in der Tasche. Eine Gruppe würfelt einmal je Gegner, ein Mitglied bekommt den Fund, die anderen sollen die Zeile des Clients dazu sehen (489). Bei voller Tasche wartet die Beute, höchstens 20 Stapel, der Rest ist weg. **Am Client offen:** kommt der Gegenstand an, erscheint die Zeile beim Mitspieler ohne Fehler in `gujianol.log`, erscheinen die Hinweise zur vollen Tasche.
  Zum Testen in `data/loot.json` bei `common` die Chance auf 100 setzen und Gegner ab Stufe 5 besiegen. 
- Würfeln und Zuteilen in der Gruppe (`Drops.cs`): Stellt der Leiter „Bedarf“ oder „Leiter verteilt“ ein, warten Funde ab der gewählten Güte auf die Entscheidung. Bedarf schlägt Gier, wer passt, bekommt nichts, antwortet niemand oder teilt der Leiter nicht zu, bekommt den Fund ein Mitglied, das ihn benutzen kann (unsere Regel).
  Offene Würfe stehen nur im Speicher, ein Neustart verwirft sie. **Am Client offen:** erscheinen Würfel- und Zuteilfenster, stimmen Zeitbalken und Namen, stehen die Chatzeilen, gehen die Fenster zu, stimmt die Güte-Einstellung. Zum Testen mit zwei Clients in einer Gruppe: im Gruppenfenster „Bedarf“ und Güte Grau wählen, in `data/loot.json` `common` auf 100, Gegner ab Stufe 5 besiegen. Fehler in `gujianol.log` mit „drop“ notieren.
- Freunde und Ignorierte (`Friends.cs`, `Game.Friends.cs`, Datenbankversion 7, Nachrichten in `docs/PROTOKOLL.md`): suchen, anfragen, annehmen, ablehnen, entfernen, online und abgemeldet, auch bei Abgemeldeten und nach einem Neustart. Ignorierte kommen
  mit Chat, Flüstern, Gruppeneinladung, Bitte um Aufnahme, Handel, Schere-Stein-Papier und Freundschaftsanfrage nicht durch. Umbau an einer Kopie der echten Datenbank geprüft (Version 5 auf 7), alle Charaktere gleich. **Am Client ist noch nichts davon gesehen.** Zuerst prüfen: erscheint das Anfragefenster,
  stehen Name, Stufe, Karte und „abgemeldet seit“ richtig in der Liste, kommt die Chatzeile beim An- und Abmelden. Eine neue Stufe kommt sofort an.
- Fensterknöpfe über 467 (`Game.Windows.cs`): Der Server kennt eine eigene Liste von Skript und Funktion, bisher zwei. Alles andere steht als „Window button … is not answered yet“ in `server.log`. Ein neuer Knopf ist eine Zeile in `Buttons` und eine Methode, die ihre Werte prüft.
- Wiederbelebung mit Auswahl: Nach dem Tod oder „Festgesteckt“ öffnet der Server das Fenster des Clients (714, `RevivePanel`) mit „Revive here“ und „Return to the travel point“. Wer nicht wählt, steht nach 60 Sekunden am Reisepunkt auf, auch wenn das Fenster nicht erscheint. **Am Client offen:** erscheint das Fenster, geht es wieder zu, steht die Figur am Ort richtig auf und lässt sich danach steuern, zählt der gesperrte Knopf herunter.
  Aus bleiben: gegen Geld, durch andere Spieler, Lager, Gefängnis, Zuschauen. Preise und Regeln dafür sind nicht bekannt.
- Gesten (`Gestures.cs`, `Fight.Gestures.cs`, Daten in `gestures.json`): 29 Gesten unter Skills > Emotion, dazu Schere, Stein, Papier mit einem anderen Spieler. **Am Client offen:** sind die Symbole hell, spielt die Bewegung, sieht sie ein zweiter Client, endet Hinsetzen beim Laufen, erscheint die Einladung, öffnen und schließen sich die Fenster. Der Satz im Chat („… lacht“) und die Kurzbefehle wie `/smile` fehlen.
  Aus bleiben: Grüße der Klassen und alles, was man freischalten muss (Quelle unbekannt), Umarmen und Tragen (Skripte fehlen im Client), Fingerherz (der Serverteil `EmotionChooseResponseBixin` fehlt) und das Kniekissen (braucht ein Paar-System).
- Schnellleiste (`Game.Preferences.cs`, `PlayerPreferences.cs`): Fähigkeiten mit der Maus auf die Leiste ziehen, Plätze leeren und die Leiste für Gegenstände. Beim Test am 26.12.2026 löste das automatische Ziehen im Spiel keine Nachricht aus, also von Hand prüfen.
  Nimmt der Server eine Einstellung nicht an (Form unbekannt oder über 16 KB), steht „Setting … is not saved“ in `server.log`. Die Einstellungen der Testfigur waren zusammen 4,7 KB groß.
- Datenbankversion 6 (Spalte `preferences`): Umbau an einer Kopie der echten Datenbank geprüft (Version 5 auf 6), alle Figuren, Gegenstände, Quests und Münzen blieben gleich.
- Startorte je Klasse (`Travel.BirthOf`): Klassen 6, 7, 9 beginnen auf Karte 3006 mit ihrer eigenen ersten Quest (4331, 4298, 6548), Figuren dieser Klassen ohne jede Quest ziehen beim nächsten Anmelden dorthin. Die Karte der Klasse 8 (3007) fehlt: Sie beginnt auf Karte 5 und zählt bei allen Quests der ersten sechs Klassen mit (geraten). Am Client offen.
- Sprint (70 % schneller, Buff 1090002): am Client offen. Beim Test am 26.12.2026 nahm ein Lesefehler den Buff nach wenigen Sekunden wieder weg.
- Die Meldung des Ausweichens (218 Bytes, Fähigkeit bei Byte 150) wurde falsch gelesen und nahm dem Sprint sofort den Buff. Behoben, am Client offen.
- Langsames Fallen (1000060): braucht laut `logic_move` den Sprint-Buff. Also Sprint einschalten (G, mittlere Maustaste oder außerhalb des Kampfs zweimal vorwärts, laut Skripten), springen, in der Luft Shift. Ohne Sprint gibt Shift ein Ausweichen. Ging am 26.12.2026 im Spiel noch nicht, seit der Korrektur beim Ausweichen neu zu prüfen. Das Gleiten mit der Leertaste
  (`CastGlideSkill`) ist im Client fest abgeschaltet, die Funktion kehrt sofort zurück.
- Erste Quest, die Wand: Video, Hochsetzen und Weiterlaufen sind am Client bestätigt, die Musik blieb danach aus (vom Projektinhaber gesehen, nach neuem Anmelden
  wieder da). Ursache laut Skripten: Der Server nahm die eigene Figur weg und baute sie neu, der Client stoppt dabei die Gebietsmusik und startet sie erst bei anderer Musik.
  Jetzt kommt nur noch die Nachricht 772 (`LiftTo`), der Client versetzt die Figur selbst. Am Client offen: Fällt sie, bleibt die Musik. Andere Versetzungen auf derselben
  Karte (`!map`, `!npc`, Wiederbeleben) laden die Figur weiter neu und haben den Fehler vermutlich auch.
- Startfenster (seit 26.12.2026 englisch): „Host internet“ mit „Start the server only“ und „Join“ sind mit echtem Server auf 127.0.0.1 und einem Platzhalter statt des Spiels geprüft (neues Konto, Einladung, fehlender und falscher Fingerabdruck, zweites Mal ohne Fingerabdruck, Ende des Servers). „Host LAN“ nur über die Eingaben, sonst nichts davon mit dem echten Spiel. Läuft schon ein Server in anderer Betriebsart, erklärt das Fenster, dass er zuerst beendet werden muss.
- Der Server bestimmt die Betriebsart. `--start-info` meldet die geplanten Einstellungen, `--status` den tatsächlich laufenden Server zum Datenordner. Der Starter übernimmt lokale Anmeldung, Passwortpflicht oder LAN und die Ports daraus. Im Selbsttest sind die Statusabfrage, die Sperre gegen einen zweiten Server und das Ende der Anzeige geprüft. Ein Wechsel der Betriebsart braucht weiter einen Neustart.
- Verwalterbefehle im Chat (`Game.Commands.cs`, Liste in `docs/COMMANDS.md`): Stufe, Gegenstände, Silber, Heilen, Teleport, Holen, Ansage, Kicken, Sperren. Die Rolle wird bei jedem Befehl neu geprüft. Die Befehle sind am Client benutzt worden. Ob jeder einzelne, auch die Ansage (Weltchat, Kanal 5), geprüft ist, ist nicht festgehalten. Gesperrt wird das Konto (Tabelle `accounts`), nicht die Person.
- Sichtweite zwischen Spielern (`Game.Sight.cs`), Umgebungschat nur in Sichtweite. Kartenchat und Flüstern funktionieren im Test auch auf Abstand. Beim Wiedersehen kommen Buff und Tempo wieder an. NPCs und Gegner bleiben kartenweit sichtbar. Der Selbsttest startet den Testserver neu und prüft auf Karte 5 für alle 50 Verbindungen, wen sie sehen, erst zusammen, dann zweimal 25 und wieder zusammen. Die großen Schritte dürfen die Testspieler als Verwalter machen. Das ist kein Dauertest.
- Drehen im Stand mit Typ 14 und gleichem Start und Ziel. Beim Sprung kommen Fähigkeit 1000011 (Typ 15) und die gemeldeten Höhen (Typ 14) an. Ob der zweite Client die Drehung und Sprunganimation zeigt, ist offen. Die Sonderrahmen 16 und 18 braucht es laut Programmcode nicht.
- Zusammenspiel (C2, 26.12.2026): Ende von Sprung und Aufladen für die anderen (Typ 10 des Clients wird zu Typ 19), Landeplatz nach dem Sprung noch einmal, das gewählte Ziel von Spielern und das Ziel von Gegnern (Eigenschaft 185), auch für Hinzukommende, Heilzahlen für alle in Sichtweite. Geprüft mit mehreren Testspielern.
  **Am Client ist noch nichts davon gesehen.** Zuerst mit zwei Clients prüfen: Endet der Sprung des anderen sauber und steht er am richtigen Ort, zeigt das Zielfenster das Ziel des Ziels, erscheint beim Heilen eine grüne Zahl. Fehler in `gujianol.log` mit „target“ notieren.
- Neue Charakternamen sind kontenübergreifend eindeutig. Beim Vergleich entfallen äußere Leerzeichen, Groß- und Kleinschreibung und Unterschiede der Unicode-Darstellung (NFC). Alte Doppelungen bleiben spielbar, erst nach dem Löschen der letzten Figur wird der Name frei. Die Anzeige des Fehlers 270 beim Erstellen ist am Client offen.
- Handel: Abbrechen, Ablehnen, Herausnehmen, Abbruch durch Kartenwechsel, Abmelden oder Abstand, volle Tasche. Ebenso, dass gebundene Gegenstände nicht gehen.
  Bei Abstand und Abmelden prüft der Selbsttest auch, dass beide Figuren ihre Gegenstände wieder aus der Tasche entfernen können und ihr Silber behalten.
- Realmname aus `data/server.json`. Laut Skripten nimmt ihn `GetServerName`. Gesehen haben wir ihn nirgends: Fenstertitel und Charakterauswahl zeigen den Servernamen.
  Die übrigen Einstellungen (Raten, Grenzen) sind am Client nicht geprüft.
- Konten: `login.ps1` ist gegen einen laufenden Server geprüft (falsches Passwort, neues Konto, falscher Fingerabdruck).
- Lokale Kontoverwaltung mit `--list-accounts`, `--grant-admin` und `--revoke-admin`. Geprüft sind die Metadaten der Liste, Rollenwechsel ohne Passwortänderung und der Schutz des letzten Verwalterkontos. Aktive Spielverbindungen übernehmen eine neue Rolle bei der nächsten Anmeldung, ein Entzug gilt für Befehle sofort.
- Speicherung in SQLite (`data/players.db`, `docs/DATABASE.md`): Charaktere und Konten in lesbaren Tabellen, Übernahme der alten Dateien, Schreiben in einem eigenen Faden, Sicherung beim Start und stündlich, Ersatz einer
  beschädigten Datei, Umbau älterer Versionen. Dazu von Hand geprüft: Übernahme einer Kopie der echten Charaktere, Testspieler, harter Abbruch des Servers, Konsolenbefehle für Konten unter Linux (WSL). Bei einem Absturz fehlen höchstens die letzten Augenblicke.
  Am Client bestätigt sind Stufe und Silber nach der Umstellung. Offen: Bearbeiten mit DB Browser selbst (geprüft ist dasselbe mit einer zweiten Verbindung), das ganze Spiel unter Linux.
- Server und Konsolenbefehle greifen gleichzeitig auf die Datenbank zu. Ein Passwortwechsel über die Konsole entwertet bereits ausgestellte Tickets beim Einlösen.
- Der Betreiber legt mit `--create-admin <Name> --data <Ordner>` ein neues Verwalterkonto an. Bei belegtem Kontonamen endet der Befehl mit Code 3 und erhält das vorhandene Konto. Umgeleitete Passworteingabe erfolgt als UTF-8 ohne BOM.
- Regeln für gewöhnliche Spieler (`Game.Rules.cs`): Tempo, Entfernung zu NPCs, fremde Fähigkeiten, Chatmenge, Zurücksetzen der Figur. Ob eine davon den echten Client zu Unrecht trifft, zeigen die Zeilen
  „Rule: …“ in `server.log`, die auch im Betrieb ohne Passwörter erscheinen. Noch nicht mit einem gewöhnlichen Konto am Client gespielt, auch nicht mit Reittier, Läden und Bank. Vor einem öffentlichen Betrieb durchsehen.
- Zweite Sicherheitsprüfung (25.12.2026): Versuche je Konto begrenzt (30 in 15 Minuten, bekannte Adressen ausgenommen), Aufträge mit Dateizugriff gebremst (`IsHeavy`), Protokollzeilen und wartende Daten je Verbindung begrenzt.
  Fähigkeiten gehen nur noch geprüft an andere Clients (`World.Cast.Checked`). Passt eine nicht zum gelesenen Aufbau, bekommen die anderen eine vom Server gebaute. Ob das den echten Client je trifft, ist offen: Dann sähen andere die Fähigkeit ohne Zielpunkt.
- Internet-Modus (`--internet`, `start.cmd -Internet`, Startfenster „Host internet“): nur ausdrücklich, immer mit Passwort, Spiel nur über TLS. `server.json` allein öffnet ihn nicht. Geprüft auf 127.0.0.1:
  Ein Testspieler ist von Windows über `start.ps1`, `login.ps1` und `tunnel.ps1` einem Server unter Linux beigetreten. Falscher Fingerabdruck und Verbindungen ohne TLS werden abgewiesen. **Offen:** das echte Spiel über `tunnel.ps1`,
  zwei PCs in verschiedenen Netzen, ein öffentlich erreichbarer Server, viele Spieler über lange Zeit. Öffnen über `start.ps1 -Internet` ist auf 127.0.0.1 geprüft, über das Startfenster ebenso.
- Linux ohne Fenster und ohne Spiel: Selbsttest auf Ubuntu 24.04 (WSL2) bestanden, dazu Dienst unter systemd mit eigenem Benutzer, Neustart nach Absturz, sauberes Ende, Sperre gegen einen zweiten Server, Dateirechte.
  `data/content` kommt von einem Windows-PC. Pakete gehen dort ungepackt hinaus, das ist am echten Client noch nicht gesehen.
- Charakterauswahl: Die Liste (228) nennt jetzt Ausrüstung und Shop-Kleidung samt Frisur und Waffe (`Outfit.Show`), vorher stand die Vorschau ohne da (vom Projektinhaber gesehen). Am Client offen, vor allem Umhang, Festkleidung und
  Fußspuren: Deren Schalter liest die Auswahl des Clients nicht aus der Liste, sie könnten dort fehlen.
- Shop je Konto (`Wallet.cs`, Datenbank Version 4): Münzen, Kleidung und Mounts gehören allen Figuren eines Kontos, auch die aus Gegenständen freigeschalteten Mounts. Was eine Figur trägt und ihre Favoriten bleiben ihre eigenen.
  Der Kleiderschrank zeigt nur, was der Figur passt. Sind mehrere Figuren des Kontos im Spiel, bekommen alle Käufe und Münzen sofort. Umbau an einer Kopie der echten Datenbank geprüft. Guthaben und Gekauftes je Konto sind am Client bestätigt.
- Shopfenster und Kleiderschrank (`Mall.cs`, `Game.Mall.cs`, Waren in `data/shop.json`): Waren mit Reiter, Startseite, Angebotspreis und Zeitraum, Startguthaben 2000 je Konto, geprüfter Kauf, anziehen und ausziehen, für andere sichtbar,
  nach erneuter Anmeldung noch da, `!coins`, Münzen für Quests und auf Wunsch für Gegner. Datenbank auf Version 2 erweitert. Kaufen und Anziehen sind am Client bestätigt. Dort noch
  offen: sieht ein zweiter Client die Kleidung, ist sie nach einem Neustart noch da, laufen Angebote richtig ab, stimmt die Frisur auf dem Kopf (Eigenschaften 109 und 128).
- Werbeflächen auf der Startseite (`Banners.cs`, Nachrichten 140, 341, 411): Bilder `data/banners/top.png` und `bottom.png`, in `shop.json` legt `"banner": 1` oder `2` fest, was ein Klick anprobiert. **Ab Werk aus** (`topOff`, `bottomOff`), sie bleiben dann grau. Am 26.12.2026 vom Projektinhaber im Spiel gesehen: beide Flächen blau, nach einem Klick grau, in `gujianol.log` „VTextureLoader::ReadPNG … File is broken“. Ursache, im Maschinencode gelesen: `ui_set_web_picture` entschlüsselt die Daten als Base64, wir schickten die rohen Bytes. Seitdem kommt Base64. **Am Client offen:** erscheinen die Bilder jetzt, stimmt die Größe (462×230 und 462×140, geschätzt), tut der Klick etwas. Zum Prüfen in der Shop-Verwaltung unter „Settings“ einschalten und das Spiel neu starten (Server neu bauen).
- Bereich „Settings“ in der Shop-Verwaltung (`ShopSettings.cs`): Shop offen oder zu, Startguthaben (gilt für neue Konten), Münzen je Quest und Gegner, je Werbefläche Waren für die drei Körper, Bild erzeugen oder hochladen, Vorschau, abschalten. Steht in `data/shop-settings.json`, geht `server.json` vor und gilt ohne Neustart. Geprüft im Selbsttest und im Browser mit einer Kopie der Daten. Am Client offen: wann er geänderte Bilder neu lädt. Eine abgeschaltete Fläche behält ihr Bild bis zum Neustart des Spiels.
- Shop-Verwaltung neben dem Server (seit 26.12.2026, `ShopAdmin.Beside`, `"shopPage"` in `server.json`): startet mit dem Spielserver auf 127.0.0.1, Spielport + 200, Link im Serverfenster (nie in `server.log`), im Startfenster „Manage shop“ und der Link zum Kopieren. Ist der Port belegt (etwa `shop.cmd`), läuft der Server normal und übernimmt die Seite, sobald er frei ist. Geprüft im Selbsttest und mit einem Testserver mit umgeleiteter Ausgabe. Das Serverfenster und die neuen Knöpfe im Startfenster hat noch niemand im Betrieb gesehen, Linux nicht geprüft.
- Shop-Verwaltung: Der Schlüssel bleibt gleich (`data/shop-key.txt`), `shop.cmd` baut nach `server/bin/Shop` und läuft so auch neben dem laufenden Server.
- Shop-Verwaltung im Browser (`ShopAdmin.cs`, `ShopArt.cs`, `server/shopadmin/`, Start mit `shop.cmd`, im Startfenster „Manage shop“ oder `--shop-admin`): 3507 Gegenstände mit Name (de, en) und Bild aus dem eigenen Client
  (Bilder für 5340 von 5649 gesuchten Namen), aufnehmen, ändern, herausnehmen, Zeiträume und Rabatt, auch für mehrere zugleich. Nur 127.0.0.1, mit Schlüssel. Geprüft im Selbsttest und im Browser mit Testdaten. Die Seite erscheint auf Englisch, Deutsch ist dort wählbar, und die Meldungen des laufenden Spiels in `server.log` sind englisch.
  Der laufende Server liest `shop.json` nach einer Änderung neu. Eine Preisänderung kommt im laufenden Spiel an (bestätigt). Mit Firefox oder unter Linux nicht gesehen. Eine Stückzahlbegrenzung gibt es nicht: Jedes Konto kauft jedes Teil ohnehin nur einmal.
- Mounts (`Mounts.cs`, `Game.Mounts.cs`, `Fight.Mounts.cs`, Datenbank Version 3 und 5): Gegenstand benutzen schaltet frei, Liste unter Skills > Mounts, Favoriten für die Reittaste, auf- und absteigen, Tempo am Boden, Fliegen, Sicht für andere,
  Kauf im Shop. Ein Kartenwechsel lässt die Figur im Sattel, ein Treffer, eine Kampffähigkeit, der Tod und das Abmelden nicht. Reiten am Boden ist bestätigt, der Rest nur gelesen.
  Fliegen lernen (`Game.LearnToFly`): erst mit der Quest der Klasse (4891 oder 3978, 4293, 4288), auch rückwirkend, oder mit `!fly on`. Jede Klasse erreicht ihre Quest laut Selbsttest. Dass sie das Fliegen freischaltet, ist aus Flugschwert, Questnamen und Schalter geschlossen. Klasse 8 nimmt 4891, ihre eigene (5547) liegt auf der fehlenden Karte 3007.
  Der Server startete die Skripte der Buffs beim Client nie (siebtes Feld von 567), deshalb gab es kein Fliegen. Seit dem 26.12.2026 kommt der Wert aus der Tabelle, für alle Buffs. **Am Client offen:** das Abheben, und ob andere Buffs mit Skript (Sprint) sich anders verhalten.
  Abheben, am Client offen: Zuletzt sprang die Figur auf dem Mount nur, der zweite Druck auf die Leertaste gab „cannot be used in the current state“. Laut Skripten und Maschinencode fehlten freie Bewegung (234) und Schwerkraft 0 (1330), die der Server ausrechnen muss, und der Doppelsprung blieb erlaubt. Seit dem 26.12.2026 schickt er alle drei. Einzelheiten in `docs/PROTOKOLL.md`.
  Boost im Flug (vorwärts doppelt oder Shift nach vorn) mit Ausdauer und Pause: nur im Selbsttest geprüft. Kein Mount hat das Ausweichen in der Luft, 49 der 57 fliegenden haben den Boost.
  Zuerst prüfen: geht auf Karte 2 das Abheben, mit gehaltener Leertaste (auf Karte 5 verbietet der Client das Fliegen), wie schnell fliegt man, sieht ein zweiter Client es auch, wenn er erst später dazukommt.
- Das Konto `local` und jeder Name mit vorhandenen Charakteren lassen sich nicht über das Netz anlegen, egal wie sie geschrieben sind. Ein Passwort bekommen sie nur am Server (`--create-admin`, `--set-password`, Start mit `-Internet`, `-Lan` oder `-Konten`).
- Grenzen für Datenmenge und Verbindungen, Störversuche mit zufälligen Bytes, absturzsicheres Speichern
- Gruppen: ablehnen, Bitte um Aufnahme (557) mit Annahme, Ablehnung und Prüfung ungültiger Antworten, entfernen, auflösen, Einstellungen, Plätze, Bereitschaft, Standorte auf der Karte, abgemeldete Mitglieder und geteilte Belohnung.
- Tasche: Verschieben, Stapeln, Teilen, Wegwerfen, Sets umbenennen. Beute von Gegnern.
- Gegner über Stufe 37
- Gegner und Objekte auf Punkten des Wegenetzes, und dass andere Spieler die Fähigkeiten sehen (Rahmentyp 15)
- Quests mit eigenem Ablauf außer den beiden bestätigten: 428 führen zu NPCs, 101 zu einem Ort. Ebenso die Quests ohne NPC, die von selbst beginnen und enden.
- Die übrigen Quests: 3814 sind geladen, 3803 davon laut Selbsttest erreichbar. Die drei Regeln aus A2 sind nie am Client geprüft, Übergabe in `docs/QUESTS.md`. Ziele der Art „NPC ansprechen“ sind nie am Client geprüft.
- Standorte aus Gesprächsszenen und benannten Gebieten (26.12.2026, `PlaceTheRest` in `server/Content.cs`): 122 NPCs und 17 Gegner mehr, 123 Quests mehr geladen (3814, davon
  3803 im Selbsttest spielbar). Am Client offen: Steht ein NPC aus der Gesprächsszene richtig auf dem Boden und schaut er den Spieler an, findet man die Gegner in ihrem Gebiet.
  Zum Ansehen mit einem Verwalterkonto `!npc <Nummer>`; welche NPCs eine neue Herkunft haben, steht in `data/content/quests.json` bei `from` (`talk`, `camera`, `area`).
- NPC-Standorte aus `quest_camera`. Offen ist, ob der Weg hinauf zu NPC 5597 zu Fuß begehbar ist.
- Kartenwechsel über die Reisepunkte der Karte (262)
- Chatkanäle Karte, Welt und Flüstern. Beim Flüstern ist die Kennung des Ziels als dritter Wert angenommen.
- LAN-Betrieb nur mit ausdrücklichem `-Lan` bzw. `--lan`. Mit `lan: true` allein bleibt es bei 127.0.0.1 mit Passwortpflicht. Beim Wechsel der Betriebsart den bisherigen Server zuerst beenden. Im Selbsttest sind Adresse und Passwortpflicht geprüft. Ein Versuch mit einem zweiten Rechner steht aus.
- Charakter löschen (166). Der Client bekommt danach die neue Liste statt der eigentlichen Antwort 84.

- Abklingzeiten: Ablehnung zu früher Fähigkeiten (548). Der Client hält sie sonst selbst ein, deshalb kam die Ablehnung dort noch nicht vor.

- Quests mit Gegnern, denen man einen Questgegenstand abnimmt (`TargetInterNpcIDs`). Dass man sie besiegen muss, schließen wir aus Namen und
  Questtexten. Ein paar davon sind Menschen, mit denen man vielleicht nur reden soll. Questgeber bleiben friedlich.
- Ladungen: Ablehnung ohne Ladung (460). Der Client verhindert den Einsatz vorher selbst.
- Buffs: Anzeige für andere Spieler. Rechenregeln für Schutz, Rüstung und Kontrolle sind einzeln geprüft. Ob ein betäubter Gegner
  im Kampf wirklich stillhält und der Schaden sinkt, hat noch kein Test gezeigt.
- Heilende Fähigkeiten, auch auf andere Spieler. Die Heilzahl (348 mit positivem Wert) zählt nur, was wirklich fehlte. Tränke und Erholung zeigen keine.

## Geraten

- Glyphen: Alle Glyphen der Klasse gelten als gelernt, und jede Figur hat sieben Punkte. Wie viele es auf welcher Stufe waren, steht nicht im Client. Ohne eigene Wahl liegen auf den Maustasten die ersten zwei Fähigkeiten der Kampfart, bevorzugt ohne Abklingzeit.
- Dungeons, eigene Regeln (`dungeons` in `server.json`): Eine leere Kopie bleibt 10 Minuten, wer nicht mehr zur Gruppe gehört, wird nach 60 Sekunden hinausgebracht, höchstens 200 Kopien. Wer allein beginnt und dann eine Gruppe gründet, nimmt seine Kopie mit. Besiegte Gegner bleiben weg, bis zurückgesetzt wird.
  Ankunft etwa 15 m vor dem ersten Boss und die Portale von Boss zu Boss sind unsere, im Client steht dazu nichts. Bei Karten mit verschlüsseltem oder fehlendem Wegenetz (1009, 1021, 1033, 1034, 1040, 1050, 1056, 1057, dazu einzelne Bosse in 1022, 1041, 1042, 1048) sind es 4 m neben dem Boss auf seiner Höhe, dort kann man in einer Wand stehen.
  Eine Stufe aus `dungeons` lesen wir wie die Stufe des Spielers (49 ist angezeigt 13).
- Aufwerten, eigene Regeln (`gear` in `server.json`): Verstärken gelingt immer; schlägt es bei kleinerer Chance fehl, sind Silber und Material weg und das Stück bleibt gleich. Eine Niederlage gegen einen Gegner kostet 5 % Haltbarkeit, „Festgesteckt“ nichts. Bei 0 gibt ein Stück keine Werte mehr. In den Skripten haben wir keine Regel dafür gefunden, nur die Anzeige.
  Dass Verstärken bindet, sagt der Text des Clients. Beim Verzaubern gilt dasselbe. „Alles reparieren“ nimmt die Teile aller Sets, wie der angezeigte Preis.
- Gilden, eigene Regeln: Einladungen gelten 60 Sekunden, nach einem Nein darf dieselbe Gilde erst danach wieder fragen, höchstens 5 offene je Spieler. Höchstens 5 Bewerbungen je Spieler und 50 je Gilde, 30 Tage lang. Die Leitung wechselt sofort, und der alte Leiter bekommt den Rang des neuen.
  Eine kleine Gilde löst sich nicht von selbst auf. Die ersten fünf Ränge (Leader, Deputy, Officer, Member, Recruit) und ihre Rechte sind unsere. Beitreten ab angezeigter Stufe 10 ist aus dem Fehlertext „初窥10层“ geschlossen. Standorte der Gildenverwalter wie bei den Händlern.
  Wachstum: Welche Quests zählen, steht im Client nicht, bei uns jede abgeschlossene. Neu ist ein Mitglied eine Woche lang. Was über das Ziel einer Aufgabe hinausgeht, zählt noch zur Aktivität, sie endet bei 1000. Erfahrung über der Tagesgrenze (5000) ist verloren. Der Tag beginnt um 6 Uhr, die Woche donnerstags um 6 Uhr, nach der Uhr des Servers.
  Gildenbank: Stellvertreter und Offiziere legen anfangs auf Seite 1 ein und nehmen heraus, Mitglieder und Rekruten legen nur ein. Standort und Kartensymbol der Truhe (NPC 7753) sind geraten. Beim Tausch zweier Plätze braucht man die Rechte beider Seiten. Mit vollem Lager lässt sich eine Gilde nicht auflösen.
- Auktionshaus, eigene Regeln: ein Gebot braucht mindestens 1 Silber mehr als das letzte; wer Höchstbietender ist, kann nur noch sofort kaufen; ein Gebot in den letzten 10 Minuten verlängert auf 10 Minuten; die Post des Hauses wartet 365 Tage, danach verfällt sie. Das Pfand bleibt beim Zurückziehen und beim Ablauf weg (so der Regeltext des Clients).
  Angenommen: die Güte in der Suche ist genau die gewählte, die Sortierung ist gerade aufsteigend, der Auktionator sind die NPCs mit dem Titel „龙星商会“, sein Kartensymbol ist Typ 4.
- Post: Standorte der Boten (wie bei den Händlern), höchstens 100 Briefe von Spielern im Kasten, 30 Tage Frist, danach geht der Inhalt einmal zurück und verfällt nach weiteren 30 Tagen. Nur ganze Stapel aus der Tasche. Die 30 Briefe am Tag zählen je Konto und beginnen mit einem Neustart des Servers neu.
  Lesen geht überall, alles andere nur beim Boten. Zahlt jemand für die Ware eines gelöschten Absenders, bekommt das Geld niemand.
- Freunde: Eine offene Anfrage steht beim Fragenden schon in der Liste (im Client „Bekanntschaft“, `is_mutual` falsch), ohne Ort und immer als abgemeldet. Ablehnen nimmt sie ohne Text wieder weg. Entfernen gilt für beide. Ignorieren beendet Freundschaft und Anfragen.
  Für Ignorierte sieht man in der Suche abgemeldet aus. Eigene Grenzen: 50 offene Anfragen an einen Charakter, 30 Tage Gültigkeit, 20 Treffer, Suche ab 2 Zeichen, eine Aktion je Sekunde nach 15 auf einmal. Die 200 Freunde und 200 Ignorierten sind die Vorgabe des Clients.
- Wiederbelebung: am Ort mit vollen Lebenspunkten, höchstens alle 3 Minuten. Nach 60 Sekunden ohne Wahl geht es zum Reisepunkt.
- Schere, Stein, Papier: Einladung bis 10 Meter, 20 Sekunden lang, je Spieler nur eine zugleich und die nächste frühestens nach 3 Sekunden. Eine Ablehnung meldet der Client nicht, der andere wartet dann bis zum Ende der Zeit.
- Welche Teilkarte gilt: das kleinste Rechteck eines Kartenbilds, in dem die Figur steht (nur x und y, ohne Höhe). Wo sich Bilder überlappen, kann die falsche erscheinen.
- Landeplatz nach einem Sprung: noch einmal 0,5 Sekunden nach dem Anhalten. Ein neues Ziel melden wir den anderen höchstens alle 0,2 Sekunden.
- Sichtweite in drei Dimensionen, Einblenden bis einschließlich 100 Meter, Ausblenden über 120 Meter. Dazwischen bleibt der bisherige Zustand bestehen.
- Grenzen der Regeln: höchstens 20 Meter je Sekunde und 60 Meter auf einmal, Gespräch bis 15 Meter, 6 Fähigkeiten je Sekunde, Hilfe für andere bis 50 Meter
- Gruppen: höchstens 40 Mitglieder, jedes darf einladen, Einladungen gelten 60 Sekunden. Eine Gruppe ohne angemeldete Mitglieder endet nach 10 Minuten, eine mit nur einem Mitglied sofort.
  Belohnung: Mitglieder im Umkreis von 80 Metern bekommen alle den Questzähler. Geld, Erfahrung und Beutechance werden geteilt, je Begleiter gibt es 10 % mehr.
- Handel: Anfrage bis 10 Meter Abstand, sie gilt 30 Sekunden. Ab 20 Metern Abstand bricht der Handel ab. Hat einer zu wenig Platz oder das Geld nicht mehr, scheitert er.
- Buffs: verlangsamte Gegner laufen halb so schnell. Mehrere Schutzwirkungen mindern nacheinander den Rest.
- Qi: Maximum 100, Erholung 5 % je Sekunde. Klassenpunkte: Maximum aus `mastery_templ.KpExchange`, ein Punkt je 5 Sekunden. Wer wann
  erholt, steht in `combat/recovery`. Reicht das Qi nicht, lehnt der Server noch nicht ab, das prüft nur der Client.
- Wirkungen ohne Zeitangabe lösen wir immer aus. Manche davon gehören vermutlich zu Passiven oder Sets und dürften nur bedingt kommen.
- Heilwert: so hoch wie der Angriff.

- Aufbau der Serverliste in Nachricht 495, Werte für Guthaben und Benutzernummer
- 10000 Lebenspunkte, 100 Mana
- Standorte der zwei Questobjekte 5624 und 5628. In der Zwischensequenz steht die Lampe woanders, 5628 ist also wohl falsch.
- Quests mit eigenem Ablauf: Ansprechen oder Hingehen ersetzt das verlorene Serverskript. In den Questtexten steht oft mehr: gegen den NPC kämpfen, ihn malen,
  grüßen, eine Frage beantworten oder ein Gerät benutzen. Nennt ein Schritt mehrere NPCs, genügt einer. NPCs ohne bekannten Standort stehen etwa 4 Meter neben dem der Quest.
- Herkunft der Standorte (Stand 26.12.2026): Von 2827 NPCs und Objekten stehen 1485 wie in einer Zwischensequenz (`scene`), 66 vor der Stelle des Spielers in der
  Gesprächsszene (`talk`, an bekannten NPCs im Mittel 0,25 m daneben, in neun von zehn Fällen höchstens 1 m), 3 vor der Kamera (`camera`, rund 1 bis 3 m),
  20 in der Mitte ihres benannten Gebiets (`area`, grob, an bekannten NPCs im Mittel über 100 m daneben) und **1253 (44 %) sind geraten** (`guess`, vor allem Questobjekte,
  Gesprächsziele und Händler). Von 692 Gegnern stehen 18 wie in einer Sequenz, 77 bei ihrem benannten Gebiet und **597 (86 %) geraten**. Wer eine Quest gibt oder annimmt,
  ist nie geraten.
- Gegner im benannten Gebiet: nur, wenn dessen Mitte höchstens 80 m vom Quest-NPC entfernt ist, und nicht auf den Startkarten und Karte 2 (dort sind Kämpfe im Spiel geprüft).
- Standorte der übrigen Questobjekte: 3 Meter um den NPC, zu dem die Quest führt, sonst um den Auftraggeber oder den ersten Reisepunkt der
  Karte. Im Original liegen sie woanders.
- Questorte: Mittelpunkt wie bei den Objekten, Umkreis 10 Meter. Der Client nennt nur Namen oder Nummern der Gebiete.
- Mounts: Ausdauer für den Boost höchstens 100, das reicht für etwa 25 Sekunden. Verbrauch und Erholung stehen im Client. Aufsteigen ohne Wartezeit. Im Flug erlaubt der Server das Dreifache des Tempos am Boden. Ohne Angabe in `ride_params` gelten die Vorgaben aus `OnRideBuffStart` (80 % schneller).
- Shop, Umbau auf Konten: Ausgaben zählen zuerst gegen das Startguthaben, was darüber lag, gilt als verdient. Der Preis alter Mounts war nicht gespeichert, er wird aus den fehlenden Münzen geschlossen.
- Shop: Preise 300, 600 und 1000 Münzen nach Qualität, 5 Münzen je Quest, Auswahl der Beispielwaren (die neuesten Stücke, die der Client selbst als Shopware führt)
- Geld: 500 Silber je Quest, 20 je Gegner.
- Beute: 30 % für Gegner mit Liste im Client, 10 % für alle anderen, je ein Stück. Dass gewöhnliche Gegner Heiltränke (Klasse 3, bis Qualität 3) geben, ist ganz unsere Regel. Von mehreren Schwierigkeiten zählt die niedrigste.
- Geforderte Mengen: immer 1, auch bei Gegnern
- Erfahrung (`server/Levels.cs`): 3 Quests oder 25 Gegner der eigenen Stufe füllen eine Stufe. Laut Selbsttest reichen die Quests damit für 58 der 72
  Aufstiege (zwei Klassen haben deutlich weniger oder andere Quests), den Rest müssen Kämpfe bringen. Höhere Quests und Gegner zählen wie solche der eigenen Stufe.
- Stufe der Gegner: die der niedrigsten Quest, die nach ihnen fragt
- Läden: welcher NPC welchen Laden führt und wo er steht. Ruf-, Ereignis- und Arenaläden fehlen, sie brauchen andere Währungen.
- Umrechnung der Attribute in Lebenspunkte, Angriff und Schutz (`Stats` in `server/Equips.cs`), ein Schlag alle
  1,5 Sekunden, Verfolgung bis 30 Meter
- Standorte der übrigen Gegner: etwa 12 Meter um den NPC der Quest, auf einem Punkt des Wegenetzes
- Fähigkeiten, die nur Geschosse oder Skripte auslösen, treffen ihr Ziel einmal mit einfachem Angriffswert
- Questbedingung `pre_op` 1 gilt als „einer der Vorgänger reicht“
- Quests, die nichts auslöst (kein Auftraggeber, kein Vorgänger): Der Abgabe-NPC bietet sie an. Verlangen sie eine unerreichbare Stufe (143, 999), gilt die der ersten Quest danach, sonst die höchste.
- 333 Quests haben ein Ziel weniger als im Original, weil es sich nicht prüfen lässt. Sie werden nur abgegeben (Liste in `docs/QUESTS.md`).
- Quest 2933 verlangt im Original wohl das Erreichen eines Gebiets. Hier ist sie sofort erfüllt.

## Name

Der Server heißt CloudriseReborn (seit 25.12.2026, Repository `RunZoR/CloudriseReborn`). Der bisherige lokale Ordnername bleibt. Der neue Name ist am Client noch nicht angesehen.

## Bekannte Fehler und Lücken

- Dungeons: Verhalten und Stärke der Bosse (C5), gewöhnliche Gegner, Beute je Schwierigkeit, Gruppensuche, Begleiter und Sperrzeiten fehlen. Bosse ohne Platz im Client fehlen. Kein Eingang bekannt: 1007, 1008, 1013, 1014, 1016, 1017, 1026, 1029, 1064 (nur `!dungeon N D`).
- Gilden: ein Teil der Fähigkeiten und Aufgaben (oben), Protokoll, Reparaturkasse, Umbenennen, Lager (camp), Absetzen des Leiters, Gildenland, Boss und Krieg fehlen. Der Server beantwortet diese Nachrichten nicht.
- Auktionshaus: keine Zeitkarten. Briefe des Hauses sind englisch. Die Suche geht alle Angebote durch und ist für sehr viele Angebote nicht gebaut.
- Freunde: Notizen (553), Gruppen (463, 280, 480, 25), Stimmung (458), Vorschläge (531), Freundschaftspunkte, der eigene Chat unter Freunden (169) sowie Meister und Schüler fehlen. Der Server beantwortet diese Nachrichten nicht.
- Nach dem Video an der Mauer in der ersten Quest war die Steuerung blockiert. Eine Korrektur ist eingebaut, am Client noch offen.
- Fliegen auf Mounts ging im Spiel zuletzt nicht. Eine dritte Korrektur ist eingebaut, am Client noch offen. Langsames Fallen ist nach der letzten Korrektur ungeprüft.
- Selbsttest: Liegt in `%TEMP%\cloudrise-none` eine Datenbank aus einem neueren Zweig, scheitert der Teil Schutz. Dann mit anderem `TEMP` starten.
- Selbsttest: Der Teil Schutz hat zwei Minuten Zeit für die gesamte Prüfung. Der Freundestest wartet vor direkten SQL-Anweisungen auf die Testfiguren in der Datenbank. Beim Sammeltest ist ein seltener Fund ein gültiges Ergebnis und die Umwandlung wird anschließend mit einem Rohstoff geprüft.
- Im LAN ist das Spiel selbst nur schwach verschlüsselt: Wer den Weg dazwischen mitliest, sieht den Chat und könnte eine laufende Verbindung verändern. Das Passwort sieht er nicht. Im Internet-Modus schützt TLS beides.
- Der Internet-Modus kennt nur IPv4. Gegen große Datenfluten (DDoS) hilft nur der Anbieter.
- Der Server lehnt Fähigkeiten ohne genug Qi noch nicht ab.
- Verliert der Client die Verbindung, braucht er ein neues Ticket, also einen neuen Start über `start.cmd`.
- Wer einen Tunnel oder Proxy vor den Server stellt, lässt alle als „dieser Rechner“ erscheinen. Dann greifen die Grenzen je Adresse nicht richtig.
- Beim Eintritt meldet der Client in `gujianol.log`: alle 10 Sekunden `SetRotation` mit ungültigem Wert. Ursache unbekannt, das Spiel läuft weiter.
- Fast alle Anfragen des Clients nach dem Eintritt bleiben unbeantwortet, siehe `server.log`.
- Kampf: Alle Gegner benutzen denselben Standardangriff (2154). Ob jedes Modell dazu eine Bewegung hat, ist offen. Verkürzung der Abklingzeit durch Tempo und Angriffe zwischen
  Spielern prüft der Server noch nicht. Fähigkeiten bleiben auf Stufe 1, Glyphen und die meisten passiven Fähigkeiten verändern den Kampf noch nicht.
- Buffs: Schaden oder Heilung über Zeit, Schilde, Unverwundbarkeit und Buffs aus Skripten oder Passiven fehlen. „Gravitational Pull“
  soll 5 Sekunden betäuben und heranziehen, bei uns hält es 0,8 Sekunden fest. Gegner geben noch keine Buffs.
- Nach einem Kartenwechsel meldet der Client beim Aufbau der Fähigkeitenleiste „actor already freed“ (`SHORTCUTS.EVENT_SKILL_SLOT_UPDATE`).
  Beim Verlassen der Karte kommen `UpdateSynRangeLine` und `CloseOrOpenSceneEquip` mit fehlendem Akteur dazu. Ursache unbekannt, das Spiel läuft weiter.
- Shop: Geschenke, Gutscheine, gebundene Münzen, Themenseite, Gesichter, Begleiter und Möbel fehlen. Drei zusätzliche Anhängerplätze (36 bis 38), Verschieben von Anhängern (170), andere Formen (327) und
  die Schalter zum Verbergen (147, 510) beantwortet der Server nicht. Ein Angebot, das während des Spielens beginnt, zeigt der Client erst nach neuem Laden der Warenliste.
- Mounts: Aufwerten (53), eigene Bewegungen (`ride_action`) und Mounts für zwei Reiter fehlen. Drei Mounts ohne Modell und die zwei für ein Lager (camp) gibt es nicht. Eine Shopliste von früher bekommt keine Mounts dazu.
  Beim Eintritt meldet `gujianol.log` einen Fehler in `ITEM.EVENT_COLLECTION_INIT` („arithmetic on a nil value“). Welches Fenster ihn auslöst, ist offen, die Liste der Mounts erscheint trotzdem.
- Die Rückkaufliste der Läden wird nicht gespeichert.
- Gruppen: „Jeder für sich“ gibt jeden Fund an ein zufälliges Mitglied, das ihn benutzen kann, statt für jeden einzeln zu würfeln.
- Beute: Die Grenze „nur einmal besitzen“ (`max_own`) prüft der Server nicht. Sprachchat, Zusatznachrichten der Addons (473) und Gruppensuche fehlen.
- Ausrüstung über Stufe 315 hat keine Werte, die Tabellen des Clients enden dort. Fassungen und Edelsteine, Verfeinern, Bestimmen und besondere Werte fehlen.
- Heiltränke wirken nur im Kampf. Kontobank fehlt.
- „Quit Game“ schickt 392 und beendet das Spiel nach etwa 5 Sekunden von selbst. Das ist kein Serverfehler.

## Release-Vorarbeit

Ziel ist, das Projekt später sauber zu veröffentlichen. Bis der Projektinhaber es sagt, bleibt das Repository privat.

- Erledigt: Start mit `start.cmd`, keine festen Pfade, Anleitung und Hinweis in der README.
- Neue Commit-Nachrichten werden auf Englisch geschrieben, wie die neuen Changelog-Einträge.
- Geprüft am 25.12.2026 per Mustersuche, auch im alten Verlauf: keine Geheimnisse und keine E-Mail-Adresse außer der von GitHub vergebenen.
  Im aktuellen Stand keine Dateien, Questtexte oder Bilder des Spiels. Die aus den Tabellen erzeugte `analyse/quests-uebersicht.json` ist seitdem nicht mehr im Git.
  Ein frischer Klon baut, besteht den Selbsttest, findet das Spiel, und der Client meldet sich an (auf dem PC des Projektinhabers).
- Erledigt am 25.12.2026: Lizenz AGPL-3.0. Neues Repository ohne den alten Verlauf, das alte heißt `RunZoR/cloudrise-tools` und bleibt immer
  privat, denn dort liegen Questtexte. Regeln dazu in `AGENTS.md` unter „Git“.
- Öffentlich schaltet nur der Projektinhaber.
- Offen: Test auf einem fremden Rechner.

## Fahrplan

Die Aufgaben mit Fundstellen, Reihenfolge und Aufteilung stehen in `docs/PLAN.md`. Kurzfassung:

1. Mehrspieler mit zwei Clients prüfen: Springen und Drehen im Stand, Sichtgrenzen, Flüstern und Namensfehler. Dazu Ende des Sprungs, Ziel des Ziels und Heilzahlen.
2. Internetbetrieb: gebaut und geprüft, es fehlt der Test mit dem echten Spiel und mit Mitspielern aus anderen Netzen
3. Kampf ausbauen: eigene Angriffe je Gegner, Fähigkeiten lernen
4. Ruf und seine Läden, Edelsteine (Rest von A6)
5. Quests ohne NPC-Standort und ohne prüfbares Ziel, siehe `docs/QUESTS.md`
6. Übrige Systeme: Gruppen, Gilden, Handel, Berufe, PvP, Bosse, Housing. Umfang siehe `docs/PLAN.md`.

## Was der Client nicht enthält

- Wie aus Attributen (Stärke, Verteidigungsstufe) die fertigen Werte werden. In Skripten und Tabellen nicht gefunden, unsere Regel in `Stats`
  ist geraten. Die Schadensformel danach steht dagegen lesbar in `combat/compute_result_system`.
Geldbeträge der Belohnungen, geforderte Mengen, Grenzen der Questgebiete, Standorte der Questobjekte und die Serverskripte der
1464 Quests mit eigenem Ablauf wurden in den Questtabellen nicht gefunden. Das müssen wir nachbauen oder festlegen. Woher unsere Standorte
kommen, steht oben unter „Geraten“.

54 Karten stehen nur noch in der Tabelle `scene`, ihre Umgebung fehlt (`map` ist `test`, oder den Ordner in `asset/maps` gibt es nicht), zum Beispiel
33, 1005 und 3007. Der Server lässt sie samt ihren Quests weg.

Dateien mit der Markierung 0xFF im Archiv sind verschlüsselt, darunter das Wegenetz von neun Karten (m01, m13, m56, m65, m100, d42 und andere).
Wir lassen sie in Ruhe.

## Sackgassen, die man nicht wiederholen muss

- Aktuelle Lebenspunkte (1458) nicht schicken. Der Client berechnet sie selbst.
- Eigenschaften 1097 und 1328 nicht schicken. Der Client lehnt sie ab und liest den Rest des Blocks nicht mehr.
- Lauftempo ist ein Prozentwert, 600 ist viel zu schnell. Bis 60 gilt als Gehen.
- Namen von NPCs nicht als einfachen Text `L("…")` schicken, sonst steht genau das im Spiel.
- `gate_dictionary.bin` fehlt in dieser Installation und wird nicht gebraucht. `Oodle.cs` baut denselben Ersatz.
- Ohne `--fs=data:_index:_index` beendet sich der Client sofort mit Code 1.
- Questtabellen speichern Karten als `Karte << 4 | Teil`, also ist 80 die Karte 5.
