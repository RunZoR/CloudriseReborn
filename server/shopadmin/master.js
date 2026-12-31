'use strict';
// The key comes with the address the server prints. This browser remembers it, and it is never part of a request address.
if (location.hash.length > 1) { localStorage.setItem('shopKey', location.hash.slice(1)); history.replaceState(null, '', '/master'); }
const app = document.getElementById('app');
const $ = id => app.querySelector('#' + id); // the window may lie in another document, see the pin

const Words = {
  en: {
    title: 'Game master', who: 'Who takes part', strength: 'How hard enemies hit', strengthHint: 'Large dungeons are made for 5 to 20 players. For two of you less is fairer. Counts at once, until the server stops.',
    start: 'Start', dungeons: 'Dungeons', travel: 'Travel', things: 'Items', buffs: 'Buffs', own: 'Own dungeons', test: 'Test', more: 'More',
    ownHint: 'Put together a dungeon of your own: bosses, enemies, walls, portals and chests of the game, where you want them. Each is a file in data/dungeons that you can give to others.', ownName: 'Name of the new dungeon', ownCreate: 'Create and build',
    ownMap: 'Map', ownHere: 'where I stand', ownWith: 'Begins', ownEmpty: 'empty', ownFilled: 'with everything of "{0}"', ownList: 'Your dungeons', ownNone: 'None yet.', ownSize: '{0} pieces, {1} parts', ownPlay: 'Play', ownBuild: 'Build', ownRemove: 'Delete', ownSure: 'Really delete?', ownDoor: 'Entrance here', ownNoDoor: 'Remove entrance', ownDoorAt: 'Entrance: {0}',
    ownPlaying: 'You play "{0}": part {1} of {2}', ownOver: 'You play "{0}": everything is done', ownBuilding: 'You build "{0}"', ownBuildHint: 'Go where something shall be and press a button. It looks where you look. Nothing fights while you build, and everything is saved at once.',
    ownPart: 'Part', ownPartHint: 'When all enemies of a part have fallen and its switches are pulled its walls open, its portal and its chests appear, and the next part begins.', ownWall: 'Wall: one end here', ownWallEnd: 'Wall: other end here', ownPortal: 'Portal here', ownSwitch: 'Switch here', ownWalk: 'Walk to here and back', ownStand: 'Stand still', ownLater: 'Comes with its part', ownSooner: 'There from the start', pieceSwitch: 'Switch', ownStart: 'Players arrive here', ownStartPart: 'Part {0} begins here',
    ownWords: 'Text here', ownWordsBox: 'What players read when they come close', ownBosses: 'Bosses', ownEnemies: 'Enemies', ownChests: 'Chests', ownSeek: 'Search for a name or a dungeon', ownCount: 'How many', ownPieces: 'In part {0}', ownNothing: 'Nothing yet.', ownGo: 'Go there', ownMove: 'Move here', ownTake: 'Take away',
    ownTry: 'Try it out', ownLeave: 'Leave', ownHealth: 'Health', pieceWall: 'Wall', piecePortal: 'Portal to part {0}', pieceOut: 'Portal that leads out', pieceStart: 'Beginning of the part', pieceChest: 'Chest: {0}', pieceWords: 'Text: {0}',
    you: 'you', level: 'Level {0}', gear: 'gear {0}', noGear: 'no gear', loading: 'loading', fallen: 'has fallen', saved: 'saved {0}×', safeOn: 'cannot fall',
    bring: 'Bring here', visit: 'Go there', heal: 'Heal', safe: 'Cannot fall', warnings: 'Boss warnings', leave: 'Out of the dungeon', group: 'Form a group',
    again: 'Begin again', slay: 'Boss falls now', here: 'Go', defeated: 'defeated', hidden: 'comes later', phase: 'Jump to phase',
    readyAll: 'Get everybody ready', readyTwo: 'Get both ready', readyOne: 'Get {0} ready', readyHint: 'Level 73, a complete outfit, 50 potions, silver, flying and full health. What you wear goes into the bag.',
    tier: 'Equipment of level', strong: 'fully strengthened', fights: 'Fights as', damage: 'Damage', ranged: 'Ranged', melee: 'Melee', tank: 'Tank', healer: 'Healer',
    single: 'Only one of these', onlyLevel: 'Level 73', onlyGear: 'Equipment', onlySupplies: 'Potions and silver', onlyFly: 'Flying',
    party: 'Dungeons, 5 to 10', raid: 'Raids, 10 to 20', dungeonHint: 'One click forms a group of everybody you have chosen and takes all of you inside. The number is the level of equipment it is made for.', door: 'to the entrance', from: 'from level {0}',
    m1: 'Story', m2: 'Normal', m3: 'Hard', m4: 'Extreme', m5: 'Easy', m6: 'Challenge', m7: 'Adventure', searchPlace: 'Search for a place', wild: 'Bosses of the open world', wildBoss: 'Boss {0}, level {1}',
    searchItem: 'Search by name, also a part of it', give: 'Give', count: 'Count', results: '{0} found, the first {1} are shown', nothing: 'Nothing found.',
    searchBuff: 'Search by name or number', buffFor: 'For', onPlayers: 'the players chosen above', onTarget: 'your target in the game', lasts: 'Lasts', usual: 'as in the game', seconds: '{0} s', minutes: '{0} min', stays: 'stays',
    stacks: 'Stacks', upTo: 'up to {0} stacks', worn: 'On you right now', wornTarget: 'On your target right now', noBuffs: 'Nothing.', takeAway: 'Take away', noAimBuff: 'You have no target in the game.',
    testStart: 'Next test', works: 'Works', broken: 'Does not work', skip: 'Skip', note: 'What happened? One sentence is enough.', testHint: 'The test prepares everything, says what to do and asks one question. The answers are saved in data/test-results.txt.',
    noTests: 'There is no list of tests.', pair: 'for two', repeat: 'Start', open: 'open', yes: 'works', no: 'does not work', skipped: 'skipped',
    announce: 'Message to everybody', send: 'Send', command: 'Any command', commandHint: 'Everything the chat of the game knows, such as !find sword or !buff 1234. !help lists all.', run: 'Run', dummy: 'Practice post here', noDummy: 'Practice post away',
    trust: 'Rules for players', strict: 'strict', lax: 'only write them down', trustHint: 'The server refuses what looks like cheating. If that hits a friend by mistake, let it only be written into the log. Until the server stops.',
    refused: 'The server has refused something from {0} {1} times ({2}).', relax: 'Only write it down',
    walk: 'Travel points on the same map', walks: 'walk there', leaps: 'be there at once', walkHint: 'As in the original you walk or ride there by yourself, any key for walking stops it. Until the server stops.',
    limits: 'Loot of bosses', limited: 'as in the original', unlimited: 'every time', limitsHint: 'In the original everybody got something from each boss once a day or once a week, depending on the difficulty. Until the server stops. For good it is lootLimits under dungeons in data/server.json.',
    queue: 'Players for the dungeon finder', asBefore: 'as in the original', queueHint: 'The dungeon finder (main menu) begins when so many have signed up. In the original it was a full group of 10 or 20. Until the server stops. For good it is finderPlayers under dungeons in data/server.json.',
    fit: 'Equipment in dungeons', inFull: 'counts in full', fitting: 'as the dungeon asks for', fitHint: 'With equipment of level 285 the older bosses fall before they have shown everything. If it counts only up to the level the dungeon is made for, the fights last as long as they did back then. In story it is always like that. Counts at once, until the server stops. For good it is fitEquipment under dungeons in data/server.json.',
    health: 'Health of the bosses', healthHint: 'Counts for every dungeon that begins after this.', kick: 'Disconnect', kickSure: 'Really disconnect {0}?', shop: 'Manage the shop',
    times: 'Health', sized: 'Size', less: 'less health', moreLife: 'more health', arena: 'Arena', narrower: 'smaller arena', wider: 'larger arena', wall: 'Wall', middleHere: 'round: middle here', edgeHere: 'edge here', square: 'square', cornerHere: 'box: corner here', acrossHere: 'side opposite here', measured: 'as measured', look: 'Look of the wall', lookOf: '{0} of {1}', noLook: 'invisible', wallHint: '"Square" makes one of the size you have typed, turned like the ground. For everything else walk to the place and press. Round: stand in the middle, then at the edge. With corners: both corners of one side, then anywhere on the side opposite. Everybody sees the wall while the boss fights, and the server remembers it.', portals: 'Portals', portalHere: 'afterwards: here', portalBegin: 'the way there begins: here', portalOff: 'as before',
    portalHint: 'You remember where the portals were? Every boss above has buttons of its own for them. Stand on the place and press: the first is about the portal that opens after this boss, the second about where the way to him begins. For the first boss that is the entrance of the dungeon. It counts for every difficulty.',
    size: 'Size of your target', sizeOf: '{0}: {1} times its model', noAim: 'Choose a boss or an NPC as your target in the game.', smaller: 'smaller', larger: 'larger', sizeHint: 'The files of the game do not say how large something was. Set it by eye, everybody sees it at once. The server remembers it for all of this kind.',
    pin: 'Keep above the game', pinned: 'This window lies above the game now.', back: 'Bring it back',
    nobody: 'Nobody is in the game. Start it and go into the world with your character, then the buttons appear here.', noMaster: 'Only the character of an administrator can use this. Go into the world with yours.',
    gone: 'No connection to the server. This page goes on by itself as soon as it runs again.', done: 'Done: {0}', choose: 'Choose at least one player above.',
  },
  de: {
    title: 'Spielleitung', who: 'Wer macht mit?', strength: 'So stark schlagen Gegner zu', strengthHint: 'Große Dungeons sind für 5 bis 20 Spieler gemacht. Zu zweit ist weniger fairer. Gilt sofort, bis der Server beendet wird.',
    start: 'Start', dungeons: 'Dungeons', travel: 'Reisen', things: 'Gegenstände', buffs: 'Buffs', own: 'Eigene Dungeons', test: 'Test', more: 'Mehr',
    ownHint: 'Bau dir einen eigenen Dungeon: Bosse, Gegner, Wände, Portale und Truhen aus dem Spiel, wo du sie haben willst. Jeder ist eine Datei in data/dungeons, die du auch weitergeben kannst.', ownName: 'Name des neuen Dungeons', ownCreate: 'Anlegen und bauen',
    ownMap: 'Karte', ownHere: 'wo ich stehe', ownWith: 'Beginnt', ownEmpty: 'leer', ownFilled: 'mit allem aus „{0}“', ownList: 'Deine Dungeons', ownNone: 'Noch keiner.', ownSize: '{0} Teile, {1} Abschnitte', ownPlay: 'Spielen', ownBuild: 'Bauen', ownRemove: 'Löschen', ownSure: 'Wirklich löschen?', ownDoor: 'Eingang hier', ownNoDoor: 'Eingang weg', ownDoorAt: 'Eingang: {0}',
    ownPlaying: 'Du spielst „{0}“: Abschnitt {1} von {2}', ownOver: 'Du spielst „{0}“: alles geschafft', ownBuilding: 'Du baust „{0}“', ownBuildHint: 'Geh dorthin, wo etwas stehen soll, und drück einen Knopf. Es schaut dahin, wo du hinschaust. Beim Bauen kämpft niemand, und alles wird sofort gespeichert.',
    ownPart: 'Abschnitt', ownPartHint: 'Sind alle Gegner eines Abschnitts besiegt und seine Schalter gezogen, gehen seine Wände auf, sein Portal und seine Truhen erscheinen, und der nächste Abschnitt beginnt.', ownWall: 'Wand: ein Ende hier', ownWallEnd: 'Wand: anderes Ende hier', ownPortal: 'Portal hier', ownSwitch: 'Schalter hier', ownWalk: 'Bis hierher und zurück laufen', ownStand: 'Stehen bleiben', ownLater: 'Kommt erst mit dem Abschnitt', ownSooner: 'Von Anfang an da', pieceSwitch: 'Schalter', ownStart: 'Spieler kommen hier an', ownStartPart: 'Abschnitt {0} beginnt hier',
    ownWords: 'Text hier', ownWordsBox: 'Was Spieler lesen, wenn sie näher kommen', ownBosses: 'Bosse', ownEnemies: 'Gegner', ownChests: 'Truhen', ownSeek: 'Name oder Dungeon suchen', ownCount: 'Wie viele', ownPieces: 'In Abschnitt {0}', ownNothing: 'Noch nichts.', ownGo: 'Hingehen', ownMove: 'Hierher setzen', ownTake: 'Wegnehmen',
    ownTry: 'Ausprobieren', ownLeave: 'Verlassen', ownHealth: 'Leben', pieceWall: 'Wand', piecePortal: 'Portal zu Abschnitt {0}', pieceOut: 'Portal nach draußen', pieceStart: 'Anfang des Abschnitts', pieceChest: 'Truhe: {0}', pieceWords: 'Text: {0}',
    you: 'du', level: 'Stufe {0}', gear: 'Ausrüstung {0}', noGear: 'ohne Ausrüstung', loading: 'lädt', fallen: 'liegt am Boden', saved: '{0}× gerettet', safeOn: 'kann nicht sterben',
    bring: 'Zu mir holen', visit: 'Hingehen', heal: 'Heilen', safe: 'Kann nicht sterben', warnings: 'Boss-Ansagen', leave: 'Raus aus dem Dungeon', group: 'Gruppe bilden',
    again: 'Neu beginnen', slay: 'Boss fällt sofort', here: 'Hin', defeated: 'besiegt', hidden: 'kommt später', phase: 'Zu Phase springen',
    readyAll: 'Alle startklar machen', readyTwo: 'Beide startklar machen', readyOne: '{0} startklar machen', readyHint: 'Stufe 73, komplette Ausrüstung, 50 Tränke, Silber, Fliegen und volles Leben. Was ihr tragt, kommt in den Beutel.',
    tier: 'Ausrüstung der Stufe', strong: 'voll verstärkt', fights: 'Kämpft als', damage: 'Schaden', ranged: 'Fernkampf', melee: 'Nahkampf', tank: 'Tank', healer: 'Heilung',
    single: 'Nur eines davon', onlyLevel: 'Stufe 73', onlyGear: 'Ausrüstung', onlySupplies: 'Tränke und Silber', onlyFly: 'Fliegen',
    party: 'Dungeons, 5 bis 10', raid: 'Raids, 10 bis 20', dungeonHint: 'Ein Klick bildet aus allen Ausgewählten eine Gruppe und bringt euch zusammen hinein. Die Zahl ist die Stufe der Ausrüstung, für die er gemacht ist.', door: 'zum Eingang', from: 'ab Stufe {0}',
    m1: 'Story', m2: 'Normal', m3: 'Schwer', m4: 'Extrem', m5: 'Easy (Training)', m6: 'Herausforderung', m7: 'Abenteuer', searchPlace: 'Ort suchen', wild: 'Bosse der offenen Welt', wildBoss: 'Boss {0}, Stufe {1}',
    searchItem: 'Nach Namen suchen, ein Teil davon genügt', give: 'Geben', count: 'Anzahl', results: '{0} gefunden, die ersten {1} sind zu sehen', nothing: 'Nichts gefunden.',
    searchBuff: 'Nach Namen oder Nummer suchen', buffFor: 'Für', onPlayers: 'die ausgewählten Spieler', onTarget: 'dein Ziel im Spiel', lasts: 'Dauer', usual: 'wie im Spiel', seconds: '{0} s', minutes: '{0} Min.', stays: 'bleibt',
    stacks: 'Stapel', upTo: 'bis {0} Stapel', worn: 'Gerade auf dir', wornTarget: 'Gerade auf deinem Ziel', noBuffs: 'Nichts.', takeAway: 'Wegnehmen', noAimBuff: 'Du hast im Spiel kein Ziel gewählt.',
    testStart: 'Nächster Test', works: 'Klappt', broken: 'Klappt nicht', skip: 'Überspringen', note: 'Was ist passiert? Ein Satz genügt.', testHint: 'Der Test bereitet alles vor, sagt was zu tun ist und stellt eine Frage. Die Antworten stehen in data/test-results.txt.',
    noTests: 'Es gibt keine Liste mit Tests.', pair: 'zu zweit', repeat: 'Starten', open: 'offen', yes: 'klappt', no: 'klappt nicht', skipped: 'übersprungen',
    announce: 'Nachricht an alle', send: 'Senden', command: 'Beliebiger Befehl', commandHint: 'Alles, was der Chat im Spiel kennt, zum Beispiel !find sword oder !buff 1234. !help zeigt alle.', run: 'Ausführen', dummy: 'Übungspuppe hierher', noDummy: 'Übungspuppe weg',
    trust: 'Regeln für Mitspieler', strict: 'streng', lax: 'nur mitschreiben', trustHint: 'Der Server lehnt ab, was nach Schummeln aussieht. Trifft das einen Freund zu Unrecht, lass es ihn nur ins Protokoll schreiben. Gilt, bis der Server beendet wird.',
    refused: 'Der Server hat bei {0} schon {1}× etwas abgelehnt ({2}).', relax: 'Nur mitschreiben',
    walk: 'Reisepunkte auf derselben Karte', walks: 'hinlaufen', leaps: 'sofort dort', walkHint: 'Wie im Original läuft oder reitet man von selbst hin, jede Lauftaste bricht ab. Gilt, bis der Server beendet wird.',
    limits: 'Beute von Bossen', limited: 'wie im Original', unlimited: 'jedes Mal', limitsHint: 'Im Original bekam jeder von jedem Boss einmal am Tag oder einmal in der Woche etwas, je nach Schwierigkeit. Gilt, bis der Server beendet wird. Für immer: lootLimits unter dungeons in data/server.json.',
    queue: 'Spieler für die Dungeon-Suche', asBefore: 'wie im Original', queueHint: 'Die Dungeon-Suche (Hauptmenü) beginnt, sobald so viele angemeldet sind. Im Original war es eine volle Gruppe mit 10 oder 20. Gilt, bis der Server beendet wird. Für immer: finderPlayers unter dungeons in data/server.json.',
    fit: 'Ausrüstung im Dungeon', inFull: 'zählt voll', fitting: 'passend zum Dungeon', fitHint: 'Mit Ausrüstung der Stufe 285 fallen ältere Bosse, bevor sie alles gezeigt haben. Zählt sie nur bis zu der Stufe, für die der Dungeon gemacht ist, dauern die Kämpfe so lange wie damals. In Story ist das immer so. Gilt sofort, bis der Server beendet wird. Für immer: fitEquipment unter dungeons in data/server.json.',
    health: 'Leben der Bosse', healthHint: 'Gilt für jeden Dungeon, der danach beginnt.', kick: 'Verbindung trennen', kickSure: '{0} wirklich vom Server trennen?', shop: 'Shop verwalten',
    times: 'Leben', sized: 'Größe', less: 'weniger Leben', moreLife: 'mehr Leben', arena: 'Kampfplatz', narrower: 'kleinerer Kampfplatz', wider: 'größerer Kampfplatz', wall: 'Wand', middleHere: 'rund: Mitte hier', edgeHere: 'Rand hier', square: 'viereckig', cornerHere: 'eckig: Ecke hier', acrossHere: 'Gegenseite hier', measured: 'wie gemessen', look: 'Aussehen der Wand', lookOf: '{0} von {1}', noLook: 'unsichtbar', wallHint: '„Viereckig“ macht ein Quadrat mit der Größe, die beim Kampfplatz steht, gedreht wie der Boden. Für alles andere: Lauf an die Stelle und klick. Rund: erst in die Mitte stellen, dann an den Rand. Eckig: beide Ecken einer Seite, dann irgendwo an der Seite gegenüber. Zu sehen ist die Wand, solange der Boss kämpft, und der Server merkt sie sich.', portals: 'Portale', portalHere: 'danach: hier', portalBegin: 'der Weg dorthin beginnt: hier', portalOff: 'wie vorher',
    portalHint: 'Du weißt noch, wo die Portale waren? Jeder Boss oben hat dafür eigene Knöpfe. Stell dich auf die Stelle und klick: Der erste ist für das Portal, das nach diesem Boss aufgeht, der zweite dafür, wo der Weg zu ihm beginnt. Beim ersten Boss ist das der Eingang vom Dungeon. Es gilt für alle Schwierigkeitsgrade.',
    size: 'Größe deines Ziels', sizeOf: '{0}: {1}-mal so groß wie das Modell', noAim: 'Wähle im Spiel einen Boss oder NPC als Ziel.', smaller: 'kleiner', larger: 'größer', sizeHint: 'Wie groß etwas war, steht nicht in den Spieldateien. Stell es nach Augenmaß ein, alle sehen es sofort. Der Server merkt es sich für alle dieser Art.',
    pin: 'Über dem Spiel halten', pinned: 'Das Fenster liegt jetzt über dem Spiel.', back: 'Zurückholen',
    nobody: 'Niemand ist im Spiel. Starte es und geh mit deiner Figur in die Welt, dann erscheinen hier die Knöpfe.', noMaster: 'Das geht nur mit der Figur eines Verwalters. Geh mit deiner in die Welt.',
    gone: 'Keine Verbindung zum Server. Die Seite macht von selbst weiter, sobald er wieder läuft.', done: 'Erledigt: {0}', choose: 'Wähle oben mindestens einen Spieler aus.',
  },
};
// What the server says is English, like the chat. These are the answers one meets most.
const Answers = [
  [/^(.+) wears equipment of level (\d+)$/, '$1 trägt Ausrüstung der Stufe $2'], [/^(.+) has no room in the bag, (\d+) pieces are missing$/, 'Der Beutel von $1 ist voll, es fehlen $2 Teile'],
  [/^(.+) needs level (\d+) for this dungeon$/, '$1 braucht für diesen Dungeon Stufe $2'], [/^(.+) needs level (\d+) for this equipment$/, '$1 braucht für diese Ausrüstung Stufe $2'],
  [/^This dungeon takes (\d+) players at most$/, 'In diesen Dungeon passen höchstens $1 Spieler'], [/^All of you are in there already$/, 'Ihr seid schon alle drin'], [/^The dungeon begins again$/, 'Der Dungeon beginnt von vorn'],
  [/^(.+) is still loading a map, please try again$/, '$1 lädt noch eine Karte, bitte gleich noch einmal'], [/^This takes longer, the answer comes into the chat$/, 'Das dauert länger, die Antwort kommt in den Chat'], [/^You are not in a dungeon$/, 'Du bist in keinem Dungeon'], [/^This boss is not here any more$/, 'Dieser Boss ist nicht mehr da'], [/^There is no enemy nearby$/, 'Hier ist kein Gegner in der Nähe'],
  [/^NPC (\d+) has fallen$/, 'Der Boss ist gefallen'], [/^No boss with a file is fighting here$/, 'Hier kämpft gerade kein Boss'], [/^Phase (\d+): (.+)$/, 'Phase $1: $2'],
  [/^Something keeps this buff away$/, 'Dieser Buff hält hier nicht, etwas verhindert ihn'],
  [/^Choose a boss or an NPC as your target first$/, 'Wähle zuerst einen Boss oder NPC als Ziel'], [/^Choose a boss as your target first$/, 'Wähle zuerst einen Boss als Ziel'],
  [/^Nobody is chosen who is on a map right now$/, 'Von den Ausgewählten ist gerade niemand in der Welt'], [/^Somebody has just left$/, 'Jemand ist gerade gegangen, bitte noch einmal'],
  [/^There is no dungeon with this name$/, 'Einen Dungeon mit diesem Namen gibt es nicht'], [/^The dungeon needs a name$/, 'Der Dungeon braucht einen Namen'], [/^There is a dungeon with this name already$/, 'So heißt schon einer'],
  [/^No dungeon can be built on this map$/, 'Auf dieser Karte kann man nichts bauen'], [/^Nobody can travel to this map$/, 'Zu dieser Karte kommt niemand'], [/^(.+) is gone\. Its file stays in data\/dungeons with the ending \.removed$/, '$1 ist weg. Die Datei liegt noch in data/dungeons, mit der Endung .removed'],
  [/^The entrance has to stand in the open world$/, 'Der Eingang muss in der offenen Welt stehen'], [/^The entrance to (.+) stands here, for everybody$/, 'Der Eingang zu $1 steht jetzt hier, für alle'], [/^(.+) has no entrance any more$/, '$1 hat keinen Eingang mehr'],
  [/^Open a dungeon to build first$/, 'Öffne zuerst einen Dungeon zum Bauen'], [/^This boss has no chest$/, 'Dieser Boss hat keine Truhe'], [/^Both ends are at the same place\. Go to the other end first$/, 'Beide Enden sind am selben Platz. Geh zuerst zum anderen Ende'],
  [/^One end of the wall is here\. Go to the other end and press the button again$/, 'Ein Ende der Wand ist hier. Geh zum anderen Ende und drück den Knopf noch einmal'], [/^The players arrive here$/, 'Hier kommen die Spieler an'],
  [/^Write down first what the players shall read$/, 'Schreib zuerst auf, was die Spieler lesen sollen'], [/^A dungeon has room for (\d+) pieces$/, 'In einen Dungeon passen $1 Teile'], [/^This (?:cannot be put here|place cannot be used)$/, 'Das geht hier nicht'], [/^This cannot be done$/, 'Das geht nicht'],
  [/^No administrator is in the game right now$/, 'Gerade ist kein Verwalter im Spiel'], [/^Too many dungeons are open right now, please try again later$/, 'Gerade sind zu viele Dungeons offen'],
];

const kept = (name, usual) => { try { return localStorage.getItem('master.' + name) ?? usual; } catch { return usual; } };
const keep = (name, value) => { try { localStorage.setItem('master.' + name, value); } catch { /* only a convenience */ } };
let language = kept('language', navigator.language.startsWith('de') ? 'de' : 'en'), tab = kept('tab', 'start'), kind = kept('kind', 'party');
let lists = null, classes = {}, state = null, built = false, last = Promise.resolve();
const waiting = new Map();
const chosen = new Map(), ways = new Map();

const t = (word, ...values) => values.reduce((s, v, i) => s.replace(`{${i}}`, v), Words[language][word]);
/** Names as the game of the administrator shows them, whatever language the window has. */
const named = n => (state?.language === 'de' ? n[2] || n[1] : n[1] || n[2]) || n[0];
const strengths = () => [1, 0.5, 0.25, 0.1, 0].map(x => button(percent(x), () => wish('strength', { value: x }, t('strength')), { 'data-strength': x }));
const both = n => [n[2], n[1], n[0]].join(' ').toLowerCase();
const percent = x => `${Math.round(x * 100)} %`;

function make(tag, about = {}, ...inside) {
  const e = app.ownerDocument.createElement(tag);
  for (const [name, value] of Object.entries(about))
    if (name.startsWith('on')) e.addEventListener(name.slice(2), value);
    else if (name in e && name !== 'list') e[name] = value;
    else e.setAttribute(name, value);
  e.append(...inside.filter(x => x !== null && x !== undefined));
  return e;
}
const button = (text, act, about = {}) => make('button', { type: 'button', textContent: text, onclick: act, ...about });

async function api(path, body) {
  const answer = await fetch(path, { method: body ? 'POST' : 'GET', headers: { 'X-Shop-Key': localStorage.getItem('shopKey') || '', ...(body ? { 'Content-Type': 'application/json' } : {}) }, body: body && JSON.stringify(body) });
  const got = await answer.json().catch(() => ({}));
  if (!answer.ok) throw Object.assign(new Error(got.error || answer.statusText), { status: answer.status });
  return got;
}

function log(text, error = false) {
  const line = make('li', { textContent: text, className: error ? 'error' : '' });
  $('log').prepend(line);
  while ($('log').children.length > 3) $('log').lastChild.remove();
  setTimeout(() => line.remove(), error ? 12000 : 6000);
}

function notice(text, error = false) {
  $('notice').textContent = text;
  $('notice').className = error ? 'error' : '';
  $('notice').hidden = !text;
}

const mine = () => state.players.find(p => p.pid === state.me);
const picked = () => state.players.filter(p => chosen.get(p.pid));

/** Sends a wish. One after the other, and a second click on the same button while the first one is on its way counts as one. */
function wish(what, about = {}, name = '') {
  const order = { do: what, me: state.me, who: picked().map(p => p.pid), ...about }, text = JSON.stringify(order);
  if (waiting.has(text)) return waiting.get(text);
  const turn = last.then(async () => {
    app.classList.add('busy');
    let said = [];
    try {
      ({ said } = await api('/api/game', order));
      said = said.map(line => language === 'de' ? Answers.reduce((s, [en, de]) => s.replace(en, de), line) : line);
      if (said.length === 0) log(t('done', name || t(what)));
      for (const line of said) log(line);
    } catch (e) { log(e.message, true); }
    finally { waiting.delete(text); if (waiting.size === 0) app.classList.remove('busy'); }
    await look();
    return said;
  });
  waiting.set(text, turn);
  return last = turn;
}

// ---- what changes all the time: players, fight ----

/** Keeps the rows that are there, so that nothing jumps under the mouse. */
function rows(list, all, idOf, create, update) {
  const there = new Map([...list.children].map(e => [e.dataset.id, e]));
  for (const x of all) {
    const id = String(idOf(x));
    let row = there.get(id);
    if (!row) { row = create(x); row.dataset.id = id; }
    there.delete(id);
    list.append(row);
    update(row, x);
  }
  for (const old of there.values()) old.remove();
}

const dungeonName = map => { const d = lists.dungeons.find(x => x.id === map); return d ? named(d.name) : ''; };
const placeName = p => p.copy ? `${dungeonName(p.map)}` : named(p.mapName ?? ['', '', '']);

function showPlayers() {
  rows($('players'), state.players, p => p.pid, p => {
    if (!chosen.has(p.pid)) chosen.set(p.pid, true);
    const tick = make('input', { type: 'checkbox', checked: chosen.get(p.pid), onchange: e => { chosen.set(p.pid, e.target.checked); showWork(); } });
    return make('li', {}, make('label', { className: 'player' }, tick, make('span', { className: 'name' }), make('span', { className: 'move' }), make('span', { className: 'bar' }, make('i')), make('span', { className: 'about' })));
  }, (row, p) => {
    const me = p.pid === state.me, box = row.firstChild;
    box.className = 'player' + (p.fallen ? ' fallen' : '');
    box.querySelector('.name').replaceChildren(p.name, make('small', { textContent: [me && t('you'), p.leads && state.players.length > 1 && '♛'].filter(Boolean).join(' ') }));
    box.querySelector('.bar i').style.width = percent(p.fallen ? 0 : p.life);
    const about = [named(['', ...(classes[p.vocation] ?? ['', ''])]), t('level', p.level), p.gear ? t('gear', p.gear) : t('noGear'), p.there ? p.fallen ? t('fallen') : placeName(p) : t('loading')].filter(Boolean).join(', ');
    box.querySelector('.about').replaceChildren(about, p.kept === null ? '' : make('span', { className: 'saved', textContent: `, ${p.kept ? t('saved', p.kept) : t('safeOn')}` }));
    const move = box.querySelector('.move');
    if (!me && move.dataset.for !== language) {
      move.dataset.for = language;
      move.replaceChildren(button(t('visit'), e => { e.preventDefault(); wish('visit', { target: p.pid }, t('visit')); }, { className: 'quiet' }));
    }
    if (me) move.replaceChildren();
  });
  const stopped = state.players.find(p => p.refused > 0), rule = state.rules.trust || !stopped ? '' : t('refused', stopped.name, stopped.refused, stopped.rule);
  if ($('rule').dataset.now !== rule) {
    $('rule').dataset.now = rule;
    $('rule').hidden = !rule;
    $('rule').replaceChildren(rule + ' ', button(t('relax'), () => wish('trust', { on: true }, t('trust')), { className: 'quiet' }));
  }
  const all = picked(), safe = all.length > 0 && all.every(p => p.kept !== null), warned = all.length > 0 && all.every(p => p.warnings);
  for (const [id, off] of [['bring', all.every(p => p.pid === state.me)], ['heal', !all.length], ['safe', !all.length], ['warnings', !all.length], ['leave', !all.some(p => p.away)], ['group', all.length < 2]]) $('care-' + id).disabled = off;
  $('care-safe').classList.toggle('on', safe);
  $('care-safe').onclick = () => wish('safe', { on: !safe });
  $('care-warnings').classList.toggle('on', warned);
  $('care-warnings').onclick = () => wish('warnings', { on: !warned });
}

function showFight() {
  const f = state.fight;
  $('fight').hidden = !f;
  if (!f) return;
  $('fightTitle').textContent = `${dungeonName(f.map)}, ${modeName(f.map, f.mode)}`;
  if ($('walls').lang !== language) {
    $('walls').lang = language;
    $('walls').replaceChildren(make('span', { textContent: t('look') }), button('◀', () => wish('look', { value: -1 }, t('look'))), make('b', { id: 'look' }), button('▶', () => wish('look', { value: 1 }, t('look'))), make('p', { className: 'hint', textContent: t('wallHint') }));
  }
  $('look').textContent = f.look ? `${t('lookOf', f.lookNumber, f.looks)} (${f.look.split('/').pop()})` : t('noLook');
  rows($('bosses'), f.bosses, b => b.tid + ':' + language, b => make('li', { className: 'boss' }, make('span', { className: 'name' }), make('span', { className: 'share' }),
    button(t('here'), () => wish('boss', { target: Number(b.uid) }, b.name)), make('span', { className: 'bar' }, make('i')), make('div', { className: 'phases' }),
    make('div', { className: 'size' },
      ...[['times', tougheners, 'times'], ['sized', sizers, 'scale'], ['arena', fencers, 'arena']].map(([word, dials, shown]) => make('span', { className: 'dial' },
        make('span', { textContent: t(word) }), ...dials(() => state.fight?.bosses.find(o => o.tid === b.tid)), typed(shown, word, () => state.fight?.bosses.find(o => o.tid === b.tid))))),
    make('div', { className: 'size walls' }, make('span', { textContent: t('wall') }),
      ...[['square', 'square'], ['middleHere', 'middle'], ['edgeHere', 'edge'], ['cornerHere', 'corner'], ['acrossHere', 'across'], ['measured', 'measured']].map(([word, text]) =>
        button(t(word), () => wish('wall', { target: Number(state.fight?.bosses.find(o => o.tid === b.tid)?.uid || 0), text }, t(word)), { className: text, title: t('wallHint') }))),
    make('div', { className: 'size gates' }, make('span', { textContent: t('portals') }),
      ...[['portalHere', '', 'opens'], ['portalBegin', 'begin', 'begins'], ['portalOff', 'off', 'usual']].map(([word, text, name]) => button(t(word), () => wish('portal', { id: b.tid, text }, t(word)), { className: name, title: t('portalHint') })))), (row, b) => {
    const live = b.uid !== 0, started = live && (b.life < 1 || b.phase);
    row.className = 'boss' + (live ? '' : ' gone');
    row.querySelector('.name').textContent = b.name || `NPC ${b.tid}`;
    row.querySelector('.share').textContent = live ? started ? percent(b.life) : '' : b.hidden ? t('hidden') : t('defeated');
    const go = row.querySelector('button');
    go.hidden = !live;
    go.onclick = null;
    row.querySelector('.bar').hidden = !live;
    for (const e of row.querySelectorAll('.size')) e.hidden = !live;
    row.querySelector('.gates').hidden = b.stop < 0; // of those who have fallen as well
    for (const name of ['opens', 'begins']) row.querySelector('.' + name).classList.toggle('on', b[name]);
    row.querySelector('.usual').disabled = !b.opens && !b.begins;
    for (const [shown, value] of [['scale', b.size], ['times', b.times], ['arena', b.arena]]) {
      const field = row.querySelector('.' + shown);
      if (field !== field.ownerDocument.activeElement) field.value = number(value);
    }
    row.querySelector('.middle').classList.toggle('on', b.shape === 'round');
    row.querySelector('.square').classList.toggle('on', b.shape === 'box');
    row.querySelector('.corner').classList.toggle('on', b.marks > 0);
    row.querySelector('.corner').textContent = `${t('cornerHere')} ${b.marks ? `(${b.marks}/2)` : ''}`.trim();
    row.querySelector('.across').disabled = b.marks !== 2;
    row.querySelector('.bar i').style.width = percent(b.life);
    const phases = row.querySelector('.phases'), shown = b.phase && b.phases.length > 1 ? b.phases : [];
    if (phases.children.length !== shown.length) phases.replaceChildren(...shown.map((p, i) => button(p, () => wish('phase', { text: String(i + 1) }, p), { title: t('phase') })));
    [...phases.children].forEach((e, i) => e.classList.toggle('on', shown[i] === b.phase));
  });
}

const number = x => x.toLocaleString(language, { maximumFractionDigits: 2 });
/** What can be typed in for a boss: its size, its health and the place of its fight. A comma is as good as a point. */
const limits = { scale: ['size', 0.2, 20], times: ['times', 0.05, 100], arena: ['arena', 10, 55] };
const typed = (shown, word, of) => make('input', { className: shown, type: 'text', inputMode: 'decimal', size: 5, 'aria-label': t(word), onchange: e => {
  const [act, least, most] = limits[shown], o = of(), wanted = Number(e.target.value.replace(',', '.').replace(/[^0-9.]/g, ''));
  if (o?.uid && wanted > 0) wish(act, { target: Number(o.uid), value: Math.min(most, Math.max(least, wanted)) }, t(word));
  e.target.blur();
}, onkeydown: e => { if (e.key === 'Enter') e.target.blur(); } });
/** Two buttons that make something larger or smaller, a tenth at a time. What it is about is asked for with each click. */
const sizers = of => [['smaller', '−', 1 / 1.1], ['larger', '+', 1.1]].map(([word, sign, by]) => button(sign, () => {
  const o = of();
  if (o?.uid) { o.size = Math.min(20, Math.max(0.2, o.size * by)); wish('size', { target: Number(o.uid), value: o.size }, t('size')); }
}, { title: t(word), 'aria-label': t(word) }));

/** Two buttons that make the place of a boss fight smaller or larger, two metres at a time. */
const fencers = of => [['narrower', '−', -2], ['wider', '+', 2]].map(([word, sign, by]) => button(sign, () => {
  const o = of();
  if (o?.uid) { o.arena = Math.min(55, Math.max(10, o.arena + by)); wish('arena', { target: Number(o.uid), value: o.arena }, t('arena')); }
}, { title: t(word), 'aria-label': t(word) }));

const lives = [0.1, 0.25, 0.5, 0.75, 1, 1.5, 2, 3, 4, 5, 7.5, 10, 15, 20, 30, 50, 100];
/** Two buttons that give a boss less or more health, in steps that grow. */
const tougheners = of => [['less', '−', lives.toReversed(), (x, now) => x < now - 0.001], ['moreLife', '+', lives, (x, now) => x > now + 0.001]].map(([word, sign, steps, fits]) => button(sign, () => {
  const o = of(), next = o?.uid ? steps.find(x => fits(x, o.times)) : 0;
  if (next) { o.times = next; wish('times', { target: Number(o.uid), value: next }, t('times')); }
}, { title: t(word), 'aria-label': t(word) }));

function showAim() {
  const line = $('aim');
  if (!line) return;
  line.textContent = state.aim ? t('sizeOf', aimName(), number(state.aim.size)) : t('noAim');
  for (const b of $('aimSizes').children) b.disabled = !state.aim;
}
const aimName = () => state.fight?.bosses.find(b => b.tid === state.aim.tid)?.name || `NPC ${state.aim.tid}`;

const time = s => s < 120 ? t('seconds', number(s)) : t('minutes', number(Math.round(s / 60)));
/** What is on the administrator and on the target, with a button that takes it away. */
function showBuffs() {
  if (!$('worn')) return;
  for (const [list, all, target] of [[$('worn'), state.buffs.mine, false], [$('wornTarget'), state.buffs.target, true]]) {
    const none = all?.length ? '' : t(all ? 'noBuffs' : 'noAimBuff');
    if (none) { list.replaceChildren(make('li', { className: 'hint', textContent: none })); continue; }
    rows(list, all, b => `${b.id}:${language}`, () => make('li', {}, make('span', { className: 'name' }), make('small'), button(t('takeAway'), () => {}, { className: 'quiet' })), (row, b) => {
      row.querySelector('.name').textContent = named(b.name.length ? b.name : ['', '', '']) || `Buff ${b.id}`;
      row.querySelector('.name').classList.toggle('harms', b.harms);
      row.querySelector('small').textContent = [String(b.id), b.stacks > 1 ? `${b.stacks}×` : '', b.left ? time(b.left) : ''].filter(Boolean).join(', ');
      row.querySelector('button').onclick = () => wish('buff', { id: b.id, on: false, strong: target, who: [state.me] }, t('takeAway'));
    });
  }
}

function showStrength() {
  for (const e of app.querySelectorAll('[data-strength]')) e.classList.toggle('on', Number(e.dataset.strength) === state.rules.damage);
  for (const e of $('panes').querySelectorAll('[data-health]')) e.classList.toggle('on', Number(e.dataset.health) === state.rules.health);
  for (const e of $('panes').querySelectorAll('[data-trust]')) e.classList.toggle('on', (e.dataset.trust === 'yes') === state.rules.trust);
  for (const e of $('panes').querySelectorAll('[data-walk]')) e.classList.toggle('on', (e.dataset.walk === 'yes') === state.rules.walk);
  for (const e of $('panes').querySelectorAll('[data-queue]')) e.classList.toggle('on', Number(e.dataset.queue) === state.rules.queue);
  for (const e of $('panes').querySelectorAll('[data-fit]')) e.classList.toggle('on', (e.dataset.fit === 'yes') === state.rules.fit);
  for (const e of $('panes').querySelectorAll('[data-limits]')) e.classList.toggle('on', (e.dataset.limits === 'yes') === state.rules.limits);
}

// ---- the tabs ----

/** Dungeons that exist several times for their difficulties are one entry. */
const entries = raid => {
  const all = new Map();
  for (const d of lists.dungeons.filter(d => d.raid === raid)) {
    const e = all.get(d.name[0]) ?? { name: d.name, modes: [], bosses: [], ids: [] };
    e.ids.push(d.id);
    if (d.door) e.door = d.id;
    e.modes.push(...d.modes.map(m => ({ ...m, map: d.id })));
    e.bosses = [...new Set([...e.bosses, ...d.bosses])];
    // Practice is the easiest, whatever its number is
    e.modes.sort((a, b) => (a.name === 5 ? 1.5 : a.name) - (b.name === 5 ? 1.5 : b.name) || a.id - b.id);
    all.set(d.name[0], e);
  }
  return [...all.values()];
};
function modeName(map, mode) {
  const d = lists.dungeons.find(x => x.id === map);
  const name = d?.modes.find(m => m.id === mode)?.name;
  return name ? t('m' + name) : '';
}

function showWork() {
  if (!lists || !state) return;
  const all = picked();
  for (const e of $('panes').querySelectorAll('[data-needs]')) e.disabled = all.length === 0;
  const ready = $('panes').querySelector('#ready');
  if (ready) ready.textContent = all.length === 1 ? t('readyOne', all[0].name) : all.length === 2 ? t('readyTwo') : t('readyAll');
  const roles = $('panes').querySelector('#roles');
  if (roles) {
    const now = all.map(p => [p.pid, p.vocation, ways.get(p.pid) ?? p.way].join(':')).join(' ');
    if (roles.dataset.now !== now) {
      roles.dataset.now = now;
      roles.replaceChildren(...all.flatMap(p => [make('span', { textContent: p.name }), make('div', { className: 'switch', role: 'group' }, ...lists.ways[p.vocation].map((w, i) =>
        button(t(w), () => { ways.set(p.pid, i); showWork(); }, { className: (ways.get(p.pid) ?? p.way) === i || lists.ways[p.vocation].length === 1 ? 'on' : '' })))]));
    }
  }
}

const Panes = {
  start() {
    const tier = make('select', { id: 'tier', onchange: e => keep('tier', e.target.value) }, ...[...lists.tiers].reverse().map(x => make('option', { value: x, textContent: x })));
    tier.value = kept('tier', String(lists.tiers.at(-1)));
    if (!tier.value) tier.value = String(lists.tiers.at(-1));
    const strong = make('input', { type: 'checkbox', checked: kept('strong', '') === 'yes', onchange: e => keep('strong', e.target.checked ? 'yes' : '') });
    const about = () => ({ id: Number(tier.value), strong: strong.checked, ways: Object.fromEntries(picked().map(p => [p.pid, ways.get(p.pid) ?? p.way])) });
    return [
      button('', e => wish('ready', about(), e.target.textContent), { id: 'ready', className: 'main big', 'data-needs': '' }),
      make('p', { className: 'hint', textContent: t('readyHint') }),
      make('div', { className: 'choose' }, make('label', { className: 'tick' }, t('tier'), tier), make('label', { className: 'tick' }, strong, t('strong'))),
      make('h3', { textContent: t('fights') }), make('div', { id: 'roles', className: 'roles' }),
      make('h3', { textContent: t('single') }),
      make('div', { className: 'buttons' }, button(t('onlyGear'), () => wish('gear', about(), t('onlyGear')), { 'data-needs': '' }), button(t('onlyLevel'), () => wish('level', { id: 73 }, t('onlyLevel')), { 'data-needs': '' }),
        button(t('onlySupplies'), () => wish('supplies', {}, t('onlySupplies')), { 'data-needs': '' }), button(t('onlyFly'), () => wish('fly', { on: true }, t('onlyFly')), { 'data-needs': '' })),
    ];
  },
  dungeons() {
    const list = make('div');
    const fill = () => list.replaceChildren(...entries(kind === 'raid').map(e => make('div', { className: 'entry' },
      make('div', {}, named(e.name), ' ', e.door && button(t('door'), () => wish('door', { id: e.door }, named(e.name)), { className: 'link', 'data-needs': '' }), make('small', { textContent: e.bosses.join(', ') })),
      make('div', { className: 'buttons' }, ...e.modes.map(m => make('button', { type: 'button', onclick: () => wish('dungeon', { id: m.map, mode: m.id }, named(e.name)), 'data-needs': '', title: `${t('from', m.level)}, !together ${m.map} ${m.id}` }, modeName(m.map, m.id), ' ', make('small', { textContent: m.gear })))))));
    const choice = make('div', { className: 'switch', role: 'group' }, ...['party', 'raid'].map(k => button(t(k), e => {
      keep('kind', kind = k);
      for (const b of e.target.parentNode.children) b.classList.toggle('on', b === e.target);
      fill(); showWork();
    }, { className: k === kind ? 'on' : '' })));
    fill();
    return [make('p', { className: 'hint', textContent: t('dungeonHint') }), choice, list,
      make('h3', { textContent: t('fit') }), make('div', { className: 'switch', role: 'group' }, button(t('inFull'), () => wish('fit', { on: false }, t('fit')), { 'data-fit': 'no' }), button(t('fitting'), () => wish('fit', { on: true }, t('fit')), { 'data-fit': 'yes' })),
      make('p', { className: 'hint', textContent: t('fitHint') }),
      make('h3', { textContent: t('queue') }), make('div', { className: 'switch', role: 'group' }, ...[0, 1, 2, 3, 5].map(x => button(x ? String(x) : t('asBefore'), () => wish('queue', { value: x }, t('queue')), { 'data-queue': x }))),
      make('p', { className: 'hint', textContent: t('queueHint') }),
      make('h3', { textContent: t('strength') }), make('div', { className: 'switch', role: 'group' }, ...strengths()), make('p', { className: 'hint', textContent: t('strengthHint') })];
  },
  travel() {
    const list = make('div');
    const fill = text => {
      const maps = new Map();
      for (const p of lists.places.filter(p => both([...p.name, ...p.mapName].reduce((a, n, i) => (a[i % 3] += ' ' + n, a), ['', '', ''])).includes(text.toLowerCase()))) maps.set(p.map, [...(maps.get(p.map) ?? []), p]);
      list.replaceChildren(...[...maps.values()].flatMap(places => [make('h3', { textContent: named(places[0].mapName) }), make('div', { className: 'places' }, ...places.map(p => button(named(p.name), () => wish('place', { id: p.id }, named(p.name)), { 'data-needs': '' })))]));
      showWork();
    };
    fill('');
    return [
      make('input', { type: 'search', placeholder: t('searchPlace'), 'aria-label': t('searchPlace'), oninput: e => fill(e.target.value.trim()) }), list,
      make('h3', { textContent: t('wild') }), make('div', { className: 'places' }, ...lists.bosses.map(b => button(`${named(b.mapName)}: ${t('wildBoss', b.number, b.level)}`, () => wish('worldboss', { id: b.number }, t('wildBoss', b.number, b.level)), { 'data-needs': '' }))),
    ];
  },
  things() {
    const found = make('div'), count = make('input', { type: 'number', min: 1, max: 1000, value: 1, 'aria-label': t('count') });
    let typed = 0;
    const seek = async text => {
      const turn = ++typed;
      await new Promise(go => setTimeout(go, 250));
      if (turn !== typed) return;
      if (text.length < 2) { found.replaceChildren(); return; }
      const { all, items } = await api('/api/game/items?' + encodeURIComponent(text)).catch(e => { log(e.message, true); return { all: 0, items: [] }; });
      if (turn !== typed) return;
      found.replaceChildren(make('p', { className: 'hint', textContent: all ? t('results', all, items.length) : t('nothing') }), ...items.map(i => make('div', { className: 'entry' },
        make('div', {}, make('span', { className: 'q' + i.quality, textContent: named(i.name) }), make('small', { textContent: [i.gear ? t('gear', i.gear) : '', i.vocations ? Object.entries(classes).filter(([v]) => i.vocations >> v & 1).map(([, n]) => named(['', ...n])).join(', ') : '', i.id].filter(Boolean).join(', ') })),
        button(t('give'), () => wish('item', { id: i.id, count: Number(count.value) || 1 }, named(i.name)), { 'data-needs': '' }))));
      showWork();
    };
    return [make('input', { type: 'search', placeholder: t('searchItem'), 'aria-label': t('searchItem'), oninput: e => seek(e.target.value.trim()) }), make('label', { className: 'tick' }, t('count'), count), found];
  },
  buffs() {
    const found = make('div'), stacks = make('input', { type: 'number', min: 1, max: 100, value: 1, 'aria-label': t('stacks') });
    const pick = (name, options, usual) => {
      const box = make('select', { onchange: e => keep(name, e.target.value) }, ...options.map(([value, text]) => make('option', { value, textContent: text })));
      box.value = kept(name, usual);
      if (!box.value) box.value = usual;
      return box;
    };
    const whom = pick('buffFor', [['players', t('onPlayers')], ['target', t('onTarget')]], 'players');
    const lasts = pick('buffLasts', [['0', t('usual')], ['60', t('minutes', 1)], ['600', t('minutes', 10)], ['3600', t('minutes', 60)]], '0');
    let typed = 0;
    const seek = async text => {
      const turn = ++typed;
      await new Promise(go => setTimeout(go, 250));
      if (turn !== typed) return;
      if (text.length < 2) { found.replaceChildren(); return; }
      const { all, buffs } = await api('/api/game/buffs?' + encodeURIComponent(text)).catch(e => { log(e.message, true); return { all: 0, buffs: [] }; });
      if (turn !== typed) return;
      found.replaceChildren(make('p', { className: 'hint', textContent: all ? t('results', all, buffs.length) : t('nothing') }), ...buffs.map(b => make('div', { className: 'entry' },
        make('div', {}, make('span', { className: b.harms ? 'harms' : '', textContent: named(b.name) }), make('small', { textContent: [`!buff ${b.id}`, b.time ? time(b.time) : t('stays'), b.stacks > 1 ? t('upTo', b.stacks) : ''].filter(Boolean).join(', ') }),
          named(['', ...b.says]) ? make('small', { textContent: named(['', ...b.says]) }) : null),
        button(t('give'), () => wish('buff', { id: b.id, on: true, strong: whom.value === 'target', count: Number(stacks.value) || 1, value: Number(lasts.value) }, named(b.name))))));
    };
    return [make('input', { type: 'search', placeholder: t('searchBuff'), 'aria-label': t('searchBuff'), oninput: e => seek(e.target.value.trim()) }),
      make('div', { className: 'choose' }, make('label', { className: 'tick' }, t('buffFor'), whom), make('label', { className: 'tick' }, t('lasts'), lasts), make('label', { className: 'tick' }, t('stacks'), stacks)), found,
      make('h3', { textContent: t('worn') }), make('ul', { id: 'worn', className: 'worn' }), make('h3', { textContent: t('wornTarget') }), make('ul', { id: 'wornTarget', className: 'worn' })];
  },
  own() { return [make('div', { id: 'own' })]; },
  test() { return [make('div', { id: 'trial' }), make('p', { className: 'hint', textContent: t('testHint') }), make('div', { id: 'trials' })]; },
  more() {
    const output = make('ul', { className: 'output' });
    const line = (name, word, act, hint) => {
      const box = make('input', { id: name, 'aria-label': t(word), onkeydown: e => { if (e.key === 'Enter') act(box); } });
      return [make('h3', { textContent: t(word) }), make('div', { className: 'line' }, box, button(t(name === 'command' ? 'run' : 'send'), () => act(box))), hint && make('p', { className: 'hint', textContent: hint })];
    };
    return [
      ...line('command', 'command', box => {
        if (box.value.trim()) wish('line', { text: box.value.trim().replace(/^!?/, '!') }, box.value).then(said => { output.replaceChildren(...said.map(s => make('li', { textContent: s }))); box.select(); });
      }, t('commandHint')), output,
      ...line('announce', 'announce', box => { if (box.value.trim()) wish('say', { text: box.value }, t('announce')).then(() => { box.value = ''; }); }),
      make('h3', { textContent: t('size') }), make('p', { id: 'aim' }), make('div', { id: 'aimSizes', className: 'buttons' }, ...sizers(() => state.aim),
        ...[1, 1.5, 2, 3, 4].map(x => button(`${number(x)}×`, () => { if (state.aim) wish('size', { target: Number(state.aim.uid), value: x }, t('size')); }))),
      make('p', { className: 'hint', textContent: t('sizeHint') }),
      make('h3', { textContent: t('trust') }), make('div', { className: 'switch', role: 'group' }, button(t('strict'), () => wish('trust', { on: false }, t('trust')), { 'data-trust': 'no' }), button(t('lax'), () => wish('trust', { on: true }, t('trust')), { 'data-trust': 'yes' })),
      make('p', { className: 'hint', textContent: t('trustHint') }),
      make('h3', { textContent: t('walk') }), make('div', { className: 'switch', role: 'group' }, button(t('walks'), () => wish('walk', { on: true }, t('walk')), { 'data-walk': 'yes' }), button(t('leaps'), () => wish('walk', { on: false }, t('walk')), { 'data-walk': 'no' })),
      make('p', { className: 'hint', textContent: t('walkHint') }),
      make('h3', { textContent: t('limits') }), make('div', { className: 'switch', role: 'group' }, button(t('limited'), () => wish('limits', { on: true }, t('limits')), { 'data-limits': 'yes' }), button(t('unlimited'), () => wish('limits', { on: false }, t('limits')), { 'data-limits': 'no' })),
      make('p', { className: 'hint', textContent: t('limitsHint') }),
      make('h3', { textContent: t('health') }), make('div', { className: 'switch', role: 'group' }, ...[0.1, 0.25, 0.5, 1, 2].map(x => button(percent(x), () => wish('health', { value: x }, t('health')), { 'data-health': x }))),
      make('p', { className: 'hint', textContent: t('healthHint') }),
      make('div', { className: 'buttons' }, button(t('dummy'), () => wish('dummy', { on: true })), button(t('noDummy'), () => wish('dummy', { on: false }, t('noDummy'))),
        button(t('kick'), e => {
          const all = picked().filter(p => p.pid !== state.me), names = all.map(p => p.name).join(', ');
          if (e.target.dataset.sure === names && names) { wish('kick', { who: all.map(p => p.pid) }); e.target.dataset.sure = ''; e.target.textContent = t('kick'); return; }
          if (names) { e.target.dataset.sure = names; e.target.textContent = t('kickSure', names); }
        }, { className: 'danger', 'data-needs': '' }),
        button(t('shop'), () => window.open('/', '_blank'))),
    ];
  },
};

function showTrial() {
  const box = $('panes').querySelector('#trial'), list = $('panes').querySelector('#trials');
  if (!box) return;
  const now = JSON.stringify([state.trial, state.trials]);
  if (box.dataset.now === now) return;
  box.dataset.now = now;
  const say = text => wish('test', { text }, t('test')), trial = state.trial;
  if (trial) {
    const note = make('input', { placeholder: t('note'), 'aria-label': t('note') });
    box.replaceChildren(make('div', { className: 'trial' }, make('h3', { textContent: `${trial.number}. ${trial.title}` }), ...trial.words.map(w => make('p', { textContent: w })), make('p', { className: 'question', textContent: trial.question }), note,
      make('div', { className: 'buttons' }, button(t('works'), () => say('yes ' + note.value), { className: 'main' }), button(t('broken'), () => { if (note.value.trim()) say('no ' + note.value); else note.focus(); }), button(t('skip'), () => say('skip'), { className: 'quiet' }))));
  } else box.replaceChildren(state.trials.length ? button(t('testStart'), () => say('test'), { className: 'main big' }) : make('p', { textContent: t('noTests') }));
  list.replaceChildren(...state.trials.map(x => make('div', { className: 'entry' },
    make('div', {}, `${x.number}. ${x.title}`, make('small', { className: 'answer-' + x.answer, textContent: [x.pair && t('pair'), t(x.answer || 'open'), x.note].filter(Boolean).join(', ') })), button(t('repeat'), () => say('test ' + x.number)))));
}

// ---- dungeons of somebody's own ----

let choices = null, part = 1, sort = 'bosses';
const own = (what, about = {}, name = '') => wish('own', { text: what, value: part, ...about }, name);
const option = (value, text) => make('option', { value, textContent: text });

function showOwn() {
  const box = $('panes').querySelector('#own');
  if (!box || !state?.own || !lists) return;
  const here = state.own.here, view = JSON.stringify([language, here?.name, here?.building]), now = JSON.stringify([state.own, part]);
  if (box.dataset.view !== view) {
    box.dataset.view = view;
    part = 1;
    box.replaceChildren(...(here?.building ? builder(here) : shelf()));
  } else if (box.dataset.now === now) return;
  box.dataset.now = now;
  if (here?.building) showPieces(box, here); else showPlans(box, here);
  showWork();
}

/** What there is, and a new one. */
function shelf() {
  const name = make('input', { maxLength: 40, placeholder: t('ownName'), 'aria-label': t('ownName'), onkeydown: e => { if (e.key === 'Enter') create(); } }), like = make('select');
  const map = make('select', { onchange: () => like.replaceChildren(option(0, t('ownEmpty')), ...(lists.dungeons.find(d => d.id === Number(map.value))?.modes ?? []).map(m => option(m.id, t('ownFilled', modeName(Number(map.value), m.id) || m.id)))) },
    option(0, t('ownHere')), ...[...lists.dungeons].sort((a, b) => named(a.name).localeCompare(named(b.name))).map(d => option(d.id, named(d.name))));
  const create = () => { if (name.value.trim()) own('new', { name: name.value, id: Number(map.value), mode: Number(like.value), on: like.value !== '0' }, name.value); else name.focus(); };
  like.append(option(0, t('ownEmpty')));
  return [make('p', { className: 'hint', textContent: t('ownHint') }), make('div', { id: 'ownNow' }), make('div', { className: 'line' }, name, button(t('ownCreate'), create)),
    make('div', { className: 'choose' }, make('label', { className: 'tick' }, t('ownMap'), map), make('label', { className: 'tick' }, t('ownWith'), like)), make('h3', { textContent: t('ownList') }), make('div', { id: 'ownPlans' })];
}

function showPlans(box, here) {
  box.querySelector('#ownNow').replaceChildren(...(here ? [make('p', { textContent: here.part > here.parts ? t('ownOver', here.name) : t('ownPlaying', here.name, here.part, here.parts) }),
    make('div', { className: 'buttons' }, button(t('again'), () => wish('again')), button(t('ownBuild'), () => own('build', { name: here.name }, here.name)))] : []));
  box.querySelector('#ownPlans').replaceChildren(...(state.own.plans.length ? state.own.plans.map(p => make('div', { className: 'entry' },
    make('div', {}, p.name, make('small', { textContent: [named(p.mapName), t('ownSize', p.pieces, p.parts), p.door && t('ownDoorAt', named(p.door))].filter(Boolean).join(', ') })),
    make('div', { className: 'buttons' }, button(t('ownPlay'), () => own('play', { name: p.name, on: true }, p.name), { className: 'main' }), button(t('ownBuild'), () => own('build', { name: p.name }, p.name)), button(t(p.door ? 'ownNoDoor' : 'ownDoor'), () => own('door', { name: p.name, on: !p.door }, p.name)),
      button(t('ownRemove'), e => { if (e.target.dataset.sure) own('remove', { name: p.name }, p.name); else { e.target.dataset.sure = 'yes'; e.target.textContent = t('ownSure'); } }, { className: 'danger' })))) : [make('p', { textContent: t('ownNone') })]));
}

/** What can be put where one stands. */
function builder(here) {
  const found = make('div', { id: 'ownFound' }), count = make('input', { type: 'number', min: 1, max: 10, value: 3, 'aria-label': t('ownCount') }), words = make('input', { maxLength: 200, placeholder: t('ownWordsBox'), 'aria-label': t('ownWordsBox') });
  const seek = make('input', { type: 'search', placeholder: t('ownSeek'), 'aria-label': t('ownSeek'), oninput: () => find() });
  const many = make('label', { className: 'tick', hidden: sort !== 'enemies' }, t('ownCount'), count);
  const kinds = make('div', { className: 'switch', role: 'group' }, ...[['bosses', 'ownBosses'], ['enemies', 'ownEnemies'], ['chests', 'ownChests']].map(([k, word]) => button(t(word), e => {
    sort = k;
    for (const b of e.target.parentNode.children) b.classList.toggle('on', b === e.target);
    many.hidden = k !== 'enemies';
    find();
  }, { className: k === sort ? 'on' : '' })));
  async function find() {
    choices ??= await api('/api/game/own').catch(e => { log(e.message, true); return null; });
    if (!choices) return;
    const text = seek.value.trim().toLowerCase(), map = mine()?.map, all = (sort === 'enemies' ? choices.enemies : choices.bosses).map(x => ({ ...x, modes: sort === 'chests' ? x.chests : x.modes })).filter(x => x.modes.length);
    const fits = all.filter(x => text ? both(x.name).includes(text) || dungeonName(x.map).toLowerCase().includes(text) : x.map === map), shown = (fits.length || text ? fits : all).slice(0, 30);
    found.replaceChildren(...(shown.length ? shown.map(x => make('div', { className: 'entry' }, make('div', {}, named(x.name), make('small', { textContent: dungeonName(x.map) })),
      make('div', { className: 'buttons' }, ...x.modes.map(m => button(modeName(x.map, m) || String(m), () => own({ bosses: 'boss', enemies: 'pack', chests: 'chest' }[sort], { id: x.tid, mode: m, target: x.map, count: Number(count.value) || 1 }, named(x.name))))))) : [make('p', { textContent: t('nothing') })]));
  }
  find();
  return [
    make('h3', { textContent: t('ownBuilding', here.name) }), make('p', { className: 'hint', textContent: t('ownBuildHint') }),
    make('div', { className: 'choose' }, make('span', { textContent: t('ownPart') }), make('div', { id: 'ownParts', className: 'switch', role: 'group' })), make('p', { className: 'hint', textContent: t('ownPartHint') }),
    make('div', { className: 'buttons' }, button('', () => own('wall', {}, t('pieceWall')), { id: 'ownWall' }), button(t('ownPortal'), () => own('portal', {}, t('ownPortal'))), button(t('ownSwitch'), () => own('switch', {}, t('ownSwitch'))), button('', e => own('start', {}, e.target.textContent), { id: 'ownStart' })),
    make('div', { className: 'line' }, words, button(t('ownWords'), () => { if (words.value.trim()) own('words', { name: words.value }, t('ownWords')).then(() => { words.value = ''; }); else words.focus(); })),
    kinds, make('div', { className: 'choose' }, seek, many), found,
    make('h3', { id: 'ownTitle' }), make('div', { id: 'ownPieces' }),
    make('div', { className: 'buttons' }, button(t('ownTry'), () => own('play', { name: here.name, on: true }, here.name), { className: 'main' }), button(t('ownLeave'), () => wish('leave', { who: [state.me] }, t('ownLeave')))),
  ];
}

function showPieces(box, here) {
  const parts = Math.max(here.parts, part);
  box.querySelector('#ownParts').replaceChildren(...Array.from({ length: Math.min(parts + 1, 12) }, (_, i) => i + 1).map(n => button(n > parts ? '+' : String(n), () => { part = n; showOwn(); }, { className: n === part ? 'on' : '' })));
  box.querySelector('#ownWall').textContent = t(here.begun ? 'ownWallEnd' : 'ownWall');
  box.querySelector('#ownStart').textContent = part === 1 ? t('ownStart') : t('ownStartPart', part);
  box.querySelector('#ownTitle').textContent = t('ownPieces', part);
  const what = p => p.kind === 'boss' ? named(p.name) : p.kind === 'pack' ? `${p.count}× ${named(p.name)}` : p.kind === 'chest' ? t('pieceChest', named(p.name)) : p.kind === 'words' ? t('pieceWords', p.text) : p.kind === 'wall' ? t('pieceWall') : p.kind === 'switch' ? t('pieceSwitch') : p.kind === 'start' ? t('pieceStart') : p.part >= here.parts ? t('pieceOut') : t('piecePortal', p.part + 1);
  const all = here.pieces.filter(p => p.part === part);
  box.querySelector('#ownPieces').replaceChildren(...(all.length ? all.map(p => make('div', { className: 'entry' },
    make('div', {}, what(p), p.from ? make('small', { textContent: `${dungeonName(p.from)}, ${modeName(p.from, p.mode)}` }) : null),
    make('div', { className: 'buttons' }, ...(p.kind === 'boss' || p.kind === 'pack' ? [health(p), button(t(p.later ? 'ownLater' : 'ownSooner'), () => own('later', { id: p.id, on: !p.later }, what(p)))] : []), p.kind === 'pack' ? button(t(p.walks ? 'ownStand' : 'ownWalk'), () => own(p.walks ? 'stand' : 'walk', { id: p.id }, what(p))) : null, button(t('ownGo'), () => own('go', { id: p.id }, what(p))), button(t('ownMove'), () => own('move', { id: p.id }, what(p))), button(t('ownTake'), () => own('take', { id: p.id }, what(p)))))) : [make('p', { textContent: t('ownNothing') })]));
}

function health(p) {
  const now = p.health || 1, box = make('select', { 'aria-label': t('ownHealth'), onchange: () => own('health', { id: p.id, value: Number(box.value) }, t('ownHealth')) }, ...[...new Set([0.1, 0.25, 0.5, 1, 2, 3, 5, 10, now])].sort((a, b) => a - b).map(x => option(x, `${t('ownHealth')} ${number(x)}×`)));
  box.value = String(now);
  return box;
}

function showTab() {
  for (const e of $('tabs').children) e.setAttribute('aria-selected', e.dataset.tab === tab);
  $('panes').replaceChildren(make('div', { className: 'pane' }, ...Panes[tab]()));
  showWork(); showTrial(); if (state) { showStrength(); showAim(); showBuffs(); showOwn(); }
}

/** Everything that depends on the language. */
function build() {
  app.ownerDocument.documentElement.lang = language;
  document.title = 'CloudriseReborn · ' + t('title');
  for (const e of app.querySelectorAll('[data-t]')) e.textContent = t(e.dataset.t);
  $('language').value = language;
  $('pin').textContent = t('pin');
  $('care').replaceChildren(...['bring', 'heal', 'safe', 'warnings', 'group', 'leave'].map(w => button(t(w), () => wish(w), { id: 'care-' + w })));
  $('fightButtons').replaceChildren(button(t('again'), () => wish('again')), button(t('slay'), () => wish('slay')));
  $('portalHint').textContent = t('portalHint');
  $('strengths').replaceChildren(...strengths());
  $('tabs').replaceChildren(...Object.keys(Panes).map(name => button(t(name), () => { keep('tab', tab = name); showTab(); }, { role: 'tab', 'data-tab': name })));
  $('players').replaceChildren();
  showTab();
}

async function look() {
  try {
    const before = state?.language;
    state = await api('/api/game?' + (state?.me || 0));
    if (!lists) ({ lists, classes } = await api('/api/game/lists'));
    if (before !== state.language || !built) { built = true; build(); }
  } catch (e) {
    notice(e.status === 401 || e.status === 503 ? e.message : t('gone'), true);
    $('desk').hidden = true;
    return;
  }
  const master = state.me !== 0;
  notice(master ? '' : t(state.players.some(p => p.there) ? 'noMaster' : 'nobody'));
  $('desk').hidden = !master;
  if (!master) return;
  showPlayers(); showFight(); showStrength(); showAim(); showBuffs(); showOwn(); showWork(); showTrial();
}

// ---- above the game: browsers of the Chrome family can keep a small window in front of everything ----

if ('documentPictureInPicture' in window) {
  $('pin').hidden = false;
  $('pin').addEventListener('click', async () => {
    const small = await documentPictureInPicture.requestWindow({ width: 440, height: 760 });
    small.document.head.append(Object.assign(small.document.createElement('link'), { rel: 'stylesheet', href: location.origin + '/master.css' }));
    small.document.title = document.title;
    small.document.body.append(app);
    $('pin').hidden = true;
    const away = document.getElementById('away');
    away.replaceChildren(t('pinned') + ' ', Object.assign(document.createElement('button'), { textContent: t('back'), onclick: () => small.close() }));
    away.hidden = false;
    small.addEventListener('pagehide', () => { document.body.prepend(app); $('pin').hidden = false; away.hidden = true; });
  });
}

$('language').addEventListener('change', e => { keep('language', language = e.target.value); build(); look(); });
(async () => { for (;;) { if (waiting.size === 0) await look(); await new Promise(go => setTimeout(go, 1000)); } })();
