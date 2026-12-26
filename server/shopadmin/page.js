'use strict';
// The key comes with the address the start printed. This browser remembers it, and it is never part of a request address.
if (location.hash.length > 1) { localStorage.setItem('shopKey', location.hash.slice(1)); history.replaceState(null, '', '/'); }
let key = localStorage.getItem('shopKey') || '';
const $ = id => document.getElementById(id);
const PerPage = 60;

const Words = {
  en: {
    title: 'Shop management', shop: 'In the shop', catalog: 'All items', search: 'Search by name or number', everything: 'All categories', anyBody: 'All body types', anyClass: 'All classes', anyStatus: 'All states',
    sold: 'only what the original shop sold', fresh: 'only what is not in the shop', selectPage: 'select this page', selected: '{0} selected', add: 'Add to shop', edit: 'Edit', editSelected: 'Add or change selected', removeSelected: 'Remove selected from shop',
    price: 'Price (coins)', salePrice: 'Sale price (0 = none)', percent: 'Discount in % (0 = none)', period: 'For sale', month: 'Month', from: 'From', until: 'Until', saleFrom: 'Sale from', saleUntil: 'Sale until', home: 'On the first page', active: 'Sold at all', note: 'Note (only for you)',
    keep: 'unchanged', always: 'always', oneMonth: 'one month', range: 'from … until', yes: 'yes', no: 'no', save: 'Save', cancel: 'Cancel', remove: 'Remove from shop', utc: 'All times are UTC. The game shows changes when the shop window loads its list again.',
    live: 'on sale', later: 'planned', ended: 'ended', off: 'switched off', onSale: 'reduced', byQuality: 'empty: by quality', unchangedEmpty: 'empty: unchanged',
    saved: 'Saved.', changed: 'The list was changed elsewhere and has been loaded again. Please repeat your change.', gone: 'No connection. Start the shop management again and open the address it prints.', broken: 'shop.json has a mistake. Repair or delete the file, then reload this page. ', noPictures: 'No game folder here, so there are no pictures.',
    summary: 'Shop {0} · starting coins {1} · per quest {2} · per enemy {3}', open: 'open', closed: 'closed', confirmRemove: 'Remove {0} item(s) from the shop? Players keep what they bought.',
    nothing: 'Nothing here.', settingsTab: 'Settings', shopValues: 'Shop', shopOpen: 'Shop in the game', startCoins: 'Starting coins (new accounts)', questCoins: 'Coins per quest', enemyCoins: 'Coins per enemy', valuesHint: 'Counts without a restart. These values are kept in data/shop-settings.json and win over data/server.json.', areas: 'Advertising areas on the first page of the game shop', areasHint: 'Not working reliably yet: the pictures showed up blue in the game, and the fix has not been seen there. Both areas are therefore off and stay grey. The game shows a change the next time it loads the shop list, at the latest after restarting the game. An area that is switched off stays as it is until the game is restarted. A click tries on the chosen item. Each item can only be on one area.', area1: 'Upper area', area2: 'Lower area', shown: 'Show this area', forBody: 'Tried on by a click: {0}', nobody: '(nothing)', headline: 'Headline', subline: 'Second line', generate: 'Make picture from these items', upload: 'Upload your own picture', unsaved: 'The preview is not saved yet.', noPicture: 'No picture yet, the area stays grey.', chooseFirst: 'Choose at least one item first.', uploadHint: 'The picture is cut to {0} × {1} pixels.', badPicture: 'This file cannot be read as a picture.', newItems: 'New in the shop', newMount: 'New mount', tabs: { 1: 'Outfits', 2: 'Hair', 3: 'Pendants', 5: 'Mounts', 8: 'Weapons', 9: 'Robes', 10: 'Footprints' }, bodies: { 1: 'Male', 2: 'Female', 3: 'Small' }, number: 'No.', priceFirst: 'Please enter a price of at least 1.',
  },
  de: {
    title: 'Shop-Verwaltung', shop: 'Im Shop', catalog: 'Alle Gegenstände', search: 'Nach Name oder Nummer suchen', everything: 'Alle Kategorien', anyBody: 'Alle Körper', anyClass: 'Alle Klassen', anyStatus: 'Jeder Stand',
    sold: 'nur was der Originalshop verkauft hat', fresh: 'nur was nicht im Shop ist', selectPage: 'diese Seite auswählen', selected: '{0} ausgewählt', add: 'In den Shop', edit: 'Bearbeiten', editSelected: 'Auswahl aufnehmen oder ändern', removeSelected: 'Auswahl aus dem Shop nehmen',
    price: 'Preis (Münzen)', salePrice: 'Angebotspreis (0 = keiner)', percent: 'Rabatt in % (0 = keiner)', period: 'Im Verkauf', month: 'Monat', from: 'Von', until: 'Bis', saleFrom: 'Angebot von', saleUntil: 'Angebot bis', home: 'Auf der Startseite', active: 'Wird verkauft', note: 'Notiz (nur für dich)',
    keep: 'unverändert', always: 'immer', oneMonth: 'einen Monat', range: 'von … bis', yes: 'ja', no: 'nein', save: 'Speichern', cancel: 'Abbrechen', remove: 'Aus dem Shop nehmen', utc: 'Alle Zeiten in UTC. Das Spiel zeigt Änderungen, wenn das Shopfenster seine Liste neu lädt.',
    live: 'im Verkauf', later: 'geplant', ended: 'abgelaufen', off: 'abgeschaltet', onSale: 'reduziert', byQuality: 'leer: nach Qualität', unchangedEmpty: 'leer: unverändert',
    saved: 'Gespeichert.', changed: 'Die Liste wurde anderswo geändert und neu geladen. Bitte die Änderung wiederholen.', gone: 'Keine Verbindung. Die Shop-Verwaltung neu starten und die angezeigte Adresse öffnen.', broken: 'shop.json hat einen Fehler. Die Datei reparieren oder löschen und diese Seite neu laden. ', noPictures: 'Hier gibt es keinen Spielordner, deshalb keine Bilder.',
    summary: 'Shop {0} · Startguthaben {1} · je Quest {2} · je Gegner {3}', open: 'offen', closed: 'geschlossen', confirmRemove: '{0} Waren aus dem Shop nehmen? Gekauftes behalten die Spieler.',
    nothing: 'Hier ist nichts.', settingsTab: 'Einstellungen', shopValues: 'Shop', shopOpen: 'Shop im Spiel', startCoins: 'Startguthaben (neue Konten)', questCoins: 'Münzen je Quest', enemyCoins: 'Münzen je Gegner', valuesHint: 'Gilt ohne Neustart. Die Werte stehen in data/shop-settings.json und gehen data/server.json vor.', areas: 'Werbeflächen auf der Startseite des Shops im Spiel', areasHint: 'Funktioniert noch nicht zuverlässig: Die Bilder waren im Spiel blau, die Korrektur ist dort noch nicht gesehen. Beide Flächen sind deshalb aus und bleiben grau. Das Spiel zeigt eine Änderung, wenn es die Warenliste neu lädt, spätestens nach einem Neustart des Spiels. Eine abgeschaltete Fläche bleibt bis zum Neustart des Spiels, wie sie war. Ein Klick probiert die gewählte Ware an. Jede Ware kann nur auf einer Fläche stehen.', area1: 'Obere Fläche', area2: 'Untere Fläche', shown: 'Diese Fläche zeigen', forBody: 'Ein Klick probiert an: {0}', nobody: '(nichts)', headline: 'Überschrift', subline: 'Zweite Zeile', generate: 'Bild aus diesen Waren erzeugen', upload: 'Eigenes Bild hochladen', unsaved: 'Die Vorschau ist noch nicht gespeichert.', noPicture: 'Noch kein Bild, die Fläche bleibt grau.', chooseFirst: 'Zuerst mindestens eine Ware wählen.', uploadHint: 'Das Bild wird auf {0} × {1} Pixel zugeschnitten.', badPicture: 'Diese Datei lässt sich nicht als Bild lesen.', newItems: 'New in the shop', newMount: 'New mount', tabs: { 1: 'Kleidung', 2: 'Frisuren', 3: 'Anhänger', 5: 'Mounts', 8: 'Waffen', 9: 'Gewänder', 10: 'Fußspuren' }, bodies: { 1: 'Männlich', 2: 'Weiblich', 3: 'Klein' }, number: 'Nr.', priceFirst: 'Bitte einen Preis ab 1 eingeben.',
  },
};

let language = localStorage.getItem('shopLanguage') || 'en';
let view = 'shop', page = 0, data = null, sprites = {}, editing = [];
let items = new Map(), goods = new Map();
const picked = new Set();

const t = (word, ...values) => values.reduce((s, v, i) => s.replace(`{${i}}`, v), Words[language][word]);
const idOf = x => x.mount ? 'm' + x.mount : 'e' + x.exterior;
const nameOf = x => (language === 'de' ? x.de || x.en : x.en) || x.zh;

async function api(path, options = {}) {
  key = localStorage.getItem('shopKey') || key;
  const answer = await fetch(path, { ...options, headers: { 'X-Shop-Key': key, ...options.headers } });
  if (!answer.ok) throw Object.assign(new Error((await answer.json().catch(() => ({}))).error || answer.statusText), { status: answer.status });
  return answer;
}

function say(text, error = false) {
  $('message').textContent = text;
  $('message').className = error ? 'error' : '';
  $('message').hidden = !text;
}

async function load() {
  data = await (await api('/api/state')).json();
  items = new Map(data.items.map(x => [idOf(x), x]));
  goods = new Map(data.goods.map(g => [idOf(g), g]));
}

// ---- pictures: the sheets are compressed textures, the graphics card unpacks them ----

const sheets = new Map();
let gl = null, formats = null;

function setupGraphics() {
  const canvas = document.createElement('canvas');
  gl = canvas.getContext('webgl', { premultipliedAlpha: false, preserveDrawingBuffer: true });
  if (!gl) return;
  const bptc = gl.getExtension('EXT_texture_compression_bptc'), s3tc = gl.getExtension('WEBGL_compressed_texture_s3tc');
  formats = {
    98: bptc && [bptc.COMPRESSED_RGBA_BPTC_UNORM_EXT, 16], 99: bptc && [bptc.COMPRESSED_RGBA_BPTC_UNORM_EXT, 16],
    DXT1: s3tc && [s3tc.COMPRESSED_RGBA_S3TC_DXT1_EXT, 8], DXT3: s3tc && [s3tc.COMPRESSED_RGBA_S3TC_DXT3_EXT, 16], DXT5: s3tc && [s3tc.COMPRESSED_RGBA_S3TC_DXT5_EXT, 16],
    71: s3tc && [s3tc.COMPRESSED_RGBA_S3TC_DXT1_EXT, 8], 77: s3tc && [s3tc.COMPRESSED_RGBA_S3TC_DXT5_EXT, 16],
  };
  const program = gl.createProgram();
  for (const [type, source] of [[gl.VERTEX_SHADER, 'attribute vec2 p; varying vec2 v; void main() { v = vec2(p.x + 1.0, 1.0 - p.y) / 2.0; gl_Position = vec4(p, 0.0, 1.0); }'],
    [gl.FRAGMENT_SHADER, 'precision mediump float; varying vec2 v; uniform sampler2D s; uniform bool swap; void main() { vec4 c = texture2D(s, v); gl_FragColor = swap ? c.bgra : c; }']]) {
    const shader = gl.createShader(type);
    gl.shaderSource(shader, source);
    gl.compileShader(shader);
    gl.attachShader(program, shader);
  }
  gl.linkProgram(program);
  gl.useProgram(program);
  gl.bindBuffer(gl.ARRAY_BUFFER, gl.createBuffer());
  gl.bufferData(gl.ARRAY_BUFFER, new Float32Array([-1, -1, 3, -1, -1, 3]), gl.STATIC_DRAW);
  gl.enableVertexAttribArray(0);
  gl.vertexAttribPointer(0, 2, gl.FLOAT, false, 0, 0);
  gl.swapUniform = gl.getUniformLocation(program, 'swap');
}

async function decode(number) {
  const buffer = await (await api('/api/atlas?' + number)).arrayBuffer(), head = new DataView(buffer);
  const height = head.getUint32(12, true), width = head.getUint32(16, true);
  const code = String.fromCharCode(...new Uint8Array(buffer, 84, 4)), flags = head.getUint32(80, true);
  const kind = code === 'DX10' ? head.getUint32(128, true) : code, start = code === 'DX10' ? 148 : 128;
  const texture = gl.createTexture();
  gl.bindTexture(gl.TEXTURE_2D, texture);
  for (const [name, value] of [[gl.TEXTURE_MIN_FILTER, gl.NEAREST], [gl.TEXTURE_MAG_FILTER, gl.NEAREST], [gl.TEXTURE_WRAP_S, gl.CLAMP_TO_EDGE], [gl.TEXTURE_WRAP_T, gl.CLAMP_TO_EDGE]]) gl.texParameteri(gl.TEXTURE_2D, name, value);
  let swap = false;
  if (formats[kind]) {
    const [format, block] = formats[kind];
    gl.compressedTexImage2D(gl.TEXTURE_2D, 0, format, width, height, 0, new Uint8Array(buffer, start, Math.ceil(width / 4) * Math.ceil(height / 4) * block));
  } else if (kind === 28 || kind === 87 || (!(flags & 4) && head.getUint32(88, true) === 32)) {
    swap = kind === 87 || (code !== 'DX10' && head.getUint32(92, true) === 0xff0000);
    gl.texImage2D(gl.TEXTURE_2D, 0, gl.RGBA, width, height, 0, gl.RGBA, gl.UNSIGNED_BYTE, new Uint8Array(buffer, start, width * height * 4));
  } else throw new Error('unknown picture format ' + kind);
  gl.canvas.width = width;
  gl.canvas.height = height;
  gl.viewport(0, 0, width, height);
  gl.uniform1i(gl.swapUniform, swap);
  gl.drawArrays(gl.TRIANGLES, 0, 3);
  gl.deleteTexture(texture);
  return createImageBitmap(gl.canvas);
}

let queue = Promise.resolve();
function sheet(number) {
  let known = sheets.get(number);
  if (known) sheets.delete(number); // to the end: the ones not used for longest are dropped
  else known = queue = queue.catch(() => { }).then(() => decode(number));
  sheets.set(number, known);
  if (sheets.size > 24) sheets.delete(sheets.keys().next().value);
  return known;
}

async function picture(box, item) {
  const body = +$('body').value || [1, 2, 3].find(b => item.bodies >> b & 1) || 1;
  const place = sprites[item.icons[body] || item.icons[0]] || sprites[item.icons[0]];
  if (!place || !gl) return;
  const [number, x, y, w, h] = place;
  try {
    const bitmap = await sheet(number);
    if (!box.isConnected) return;
    const canvas = document.createElement('canvas');
    canvas.width = w;
    canvas.height = h;
    canvas.getContext('2d').drawImage(bitmap, x, y, w, h, 0, 0, w, h);
    box.append(canvas);
  } catch (e) { console.warn(e); }
}

// ---- the list ----

const now = () => new Date().toISOString().slice(0, 16).replace('T', ' ');
const minute = time => !time ? '' : time.length === 10 ? time + ' 00:00' : time.slice(0, 16);
function stateOf(g) {
  if (!g.active) return 'off';
  if (g.until && minute(g.until) <= now()) return 'ended';
  return g.from && minute(g.from) > now() ? 'later' : 'live';
}
const reducedNow = g => g.salePrice > 0 && (!g.saleFrom || minute(g.saleFrom) <= now()) && (!g.saleUntil || minute(g.saleUntil) > now());

function listed() {
  const words = $('search').value.trim().toLowerCase();
  const category = +$('category').value, body = +$('body').value, vocation = $('vocation').value, status = $('status').value;
  const source = view === 'shop' ? [...goods.keys()].map(id => items.get(id)).filter(Boolean) : data.items;
  return source.filter(x =>
    (!words || [x.en, x.de, x.zh, String(x.exterior || x.mount), goods.get(idOf(x))?.note || ''].some(s => s.toLowerCase().includes(words))) &&
    (!category || x.tab === category) && (!body || x.bodies >> body & 1) && (vocation === '' || x.classes >> +vocation & 1) &&
    (view !== 'shop' || !status || stateOf(goods.get(idOf(x))) === status) &&
    (view === 'shop' || ((!$('sold').checked || x.sold) && (!$('fresh').checked || !goods.has(idOf(x))))));
}

function element(tag, text, kind) {
  const e = document.createElement(tag);
  if (text !== undefined) e.textContent = text;
  if (kind) e.className = kind;
  return e;
}

function card(item) {
  const id = idOf(item), good = goods.get(id);
  const box = element('article', undefined, 'card' + (picked.has(id) ? ' picked' : ''));
  const tick = element('input');
  tick.type = 'checkbox';
  tick.checked = picked.has(id);
  tick.setAttribute('aria-label', nameOf(item));
  tick.onchange = () => { tick.checked ? picked.add(id) : picked.delete(id); box.classList.toggle('picked', tick.checked); counted(); };
  const art = element('div', undefined, 'picture');
  const classes = Object.entries(data.vocations).filter(([n]) => item.classes >> +n & 1);
  const who = [1, 2, 3].filter(b => item.bodies >> b & 1);
  box.append(tick, art, element('div', nameOf(item), 'name q' + item.quality),
    element('div', [Words[language].tabs[item.tab], !item.mount && who.length < 3 ? who.map(b => Words[language].bodies[b]).join(', ') : '',
      classes.length && classes.length < 3 ? classes.map(([, n]) => n[language === 'de' ? 1 : 0]).join(', ') : '', `${t('number')} ${item.exterior || item.mount}`].filter(Boolean).join(' · '), 'small'));
  if (!item.card) box.append(element('span', t('noCard'), 'badge ended'));
  if (good) {
    const state = stateOf(good);
    box.append(element('span', t(state), 'badge ' + state));
    const price = element('div', undefined, 'coins');
    if (reducedNow(good)) price.append(element('s', good.price), element('span', `${good.salePrice} · ${t('onSale')}`));
    else price.textContent = good.price;
    box.append(price);
    if (good.from || good.until) box.append(element('div', `${minute(good.from) || '…'} → ${minute(good.until) || '…'}`, 'small'));
    if (good.note && good.note !== item.zh && !item.zh.includes(good.note)) box.append(element('div', good.note, 'small'));
  }
  const button = element('button', good ? t('edit') : t('add'));
  button.onclick = () => openEditor([id]);
  box.append(button);
  picture(art, item);
  return box;
}

let shown = [];
function render() {
  const all = listed(), pages = Math.max(1, Math.ceil(all.length / PerPage));
  page = Math.min(page, pages - 1);
  shown = all.slice(page * PerPage, (page + 1) * PerPage);
  $('grid').replaceChildren(...shown.map(card));
  if (!shown.length) $('grid').append(element('p', t('nothing'), 'muted'));
  $('page').textContent = `${page + 1} / ${pages} (${all.length})`;
  $('previous').disabled = page === 0;
  $('next').disabled = page >= pages - 1;
  $('tabShop').textContent = `${t('shop')} (${goods.size})`;
  $('tabCatalog').textContent = `${t('catalog')} (${items.size})`;
  $('tabSettings').textContent = t('settingsTab');
  counted();
}

function counted() {
  $('count').textContent = t('selected', picked.size);
  $('bulkEdit').disabled = !picked.size || !!data.broken;
  $('bulkRemove').disabled = ![...picked].some(id => goods.has(id)) || !!data.broken;
  $('all').checked = shown.length > 0 && shown.every(x => picked.has(idOf(x)));
}

// ---- changing ----

function options(select, list, value) {
  select.replaceChildren(...list.map(([v, text]) => new Option(text, v)));
  select.value = value ?? select.options[0]?.value;
}

const toField = time => minute(time).replace(' ', 'T');
const fromField = value => value.replace('T', ' ');
const monthRange = month => {
  const [y, m] = month.split('-').map(Number);
  return [`${month}-01 00:00`, new Date(Date.UTC(y, m, 1)).toISOString().slice(0, 10) + ' 00:00'];
};
const priceByQuality = q => q >= 6 ? 1000 : q === 5 ? 600 : 300;

function periodChanged() {
  $('monthBox').hidden = $('period').value !== 'month';
  $('rangeBox').hidden = $('period').value !== 'range';
}

function openEditor(ids) {
  if (data.broken) return;
  editing = ids;
  const many = ids.length > 1, good = many ? null : goods.get(ids[0]), item = items.get(ids[0]);
  $('editorTitle').textContent = many ? t('selected', ids.length) : nameOf(item);
  $('price').value = good ? good.price : many ? '' : priceByQuality(item.quality);
  $('price').placeholder = many ? t('byQuality') : '';
  $('salePriceBox').hidden = $('saleBox').hidden = $('noteBox').hidden = many;
  $('percentBox').hidden = !many;
  $('percent').value = '';
  $('percent').placeholder = t('unchangedEmpty');
  $('salePrice').value = good?.salePrice || 0;
  const keep = many ? [['', t('keep')]] : [];
  options($('period'), [...keep, ['always', t('always')], ['month', t('oneMonth')], ['range', t('range')]], many ? '' : good && (good.from || good.until) ? 'range' : 'always');
  const next = new Date();
  next.setUTCMonth(next.getUTCMonth() + 1, 1);
  $('month').value = next.toISOString().slice(0, 7);
  for (const field of ['from', 'until', 'saleFrom', 'saleUntil']) $(field).value = toField(good?.[field]);
  options($('home'), [...keep, ['no', t('no')], ['yes', t('yes')]], many ? '' : good?.home ? 'yes' : 'no');
  options($('active'), [...keep, ['yes', t('yes')], ['no', t('no')]], many ? '' : good && !good.active ? 'no' : 'yes');
  $('note').value = good?.note || '';
  $('remove').hidden = !good;
  $('editorError').hidden = true;
  periodChanged();
  $('editor').showModal();
}

function edited() {
  const many = editing.length > 1, next = new Map(goods);
  for (const id of editing) {
    const item = items.get(id), old = goods.get(id);
    const good = old ? { ...old } : { exterior: item.exterior, mount: item.mount, price: priceByQuality(item.quality), salePrice: 0, saleFrom: '', saleUntil: '', from: '', until: '', home: false, active: true, note: '' };
    if ($('price').value !== '') good.price = Number($('price').value);
    else if (!many) throw new Error(t('priceFirst'));
    const period = $('period').value;
    if (period === 'always') good.from = good.until = '';
    if (period === 'month' && $('month').value) [good.from, good.until] = monthRange($('month').value);
    if (period === 'range') [good.from, good.until] = [fromField($('from').value), fromField($('until').value)];
    if (!many) {
      good.salePrice = Number($('salePrice').value);
      [good.saleFrom, good.saleUntil] = [fromField($('saleFrom').value), fromField($('saleUntil').value)];
      good.note = $('note').value;
    } else if ($('percent').value !== '') {
      const percent = Math.min(99, Math.max(0, Number($('percent').value)));
      good.salePrice = percent ? Math.floor(good.price * (100 - percent) / 100) : 0;
      [good.saleFrom, good.saleUntil] = percent ? [good.from, good.until] : ['', ''];
    }
    // A sale price from before must stay below a new price.
    if (many && good.salePrice >= good.price) good.salePrice = 0;
    if ($('home').value) good.home = $('home').value === 'yes';
    if ($('active').value) good.active = $('active').value === 'yes';
    next.set(id, good);
  }
  return next;
}

async function store(next) {
  const list = [...next.values()].map(g => {
    const row = { price: g.price, active: g.active, home: g.home };
    if (g.mount) row.mount = g.mount; else row.exterior = g.exterior;
    for (const field of ['salePrice', 'saleFrom', 'saleUntil', 'from', 'until', 'banner', 'note']) if (g[field]) row[field] = g[field];
    return row;
  });
  const answer = await (await api('/api/goods', { method: 'POST', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify({ revision: data.revision, goods: list }) })).json();
  data.revision = answer.revision;
  goods = next;
}

async function change(next) {
  try {
    await store(next);
    $('editor').close();
    picked.clear();
    say(t('saved'));
    render();
  } catch (e) {
    if (e.status === 409) {
      $('editor').close();
      await load();
      render();
      say(t('changed'), true);
    } else if ($('editor').open) {
      $('editorError').textContent = e.status ? e.message : t('gone');
      $('editorError').hidden = false;
    } else say(e.status ? e.message : t('gone'), true);
  }
}

function removeFromShop(ids) {
  const there = ids.filter(id => goods.has(id));
  if (!there.length || !confirm(t('confirmRemove', there.length))) return;
  const next = new Map(goods);
  there.forEach(id => next.delete(id));
  change(next);
}

// ---- settings ----

const json = body => ({ method: 'POST', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify(body) });
const fits = (item, body) => item.mount || item.bodies >> body & 1;

function fillSettings() {
  const s = data.settings;
  $('tabSettings').textContent = t('settingsTab');
  $('tabCatalog').textContent = `${t('catalog')} (${items.size})`;
  options($('enabled'), [['yes', t('open')], ['no', t('closed')]], s.enabled ? 'yes' : 'no');
  for (const field of ['startCoins', 'questCoins', 'enemyCoins']) $(field).value = s[field];
  $('areas').replaceChildren(...data.banners.map((area, i) => areaPanel(area, i + 1)));
}

const settingsBody = (changes = {}) => {
  const { enabled, startCoins, questCoins, enemyCoins, topOff, bottomOff } = { ...data.settings, ...changes };
  return { enabled, startCoins, questCoins, enemyCoins, topOff, bottomOff };
};

async function saveSettings(changes) {
  await api('/api/settings', json(settingsBody(changes)));
  Object.assign(data.settings, changes);
  words();
}

const failed = e => say(e.status ? e.message : t('gone'), true);

async function saveValues() {
  const changes = { enabled: $('enabled').value === 'yes' };
  for (const field of ['startCoins', 'questCoins', 'enemyCoins']) changes[field] = Math.max(0, Math.floor(Number($(field).value) || 0));
  try { await saveSettings(changes); say(t('saved')); } catch (e) { failed(e); }
}

function areaPanel(area, place) {
  const box = element('section', undefined, 'panel'), { width, height } = area;
  const canvas = element('canvas');
  canvas.width = width;
  canvas.height = height;
  const state = element('p', area.picture ? '' : t('noPicture'), 'muted');
  let pending = false;
  const preview = drawn => {
    canvas.getContext('2d').drawImage(drawn, 0, 0);
    pending = true;
    state.textContent = t('unsaved');
  };
  if (area.picture) api('/api/banner?' + area.name).then(a => a.blob()).then(createImageBitmap).then(b => { if (!pending) canvas.getContext('2d').drawImage(b, 0, 0, width, height); }).catch(failed);

  const shown = element('input');
  shown.type = 'checkbox';
  shown.checked = !data.settings[area.name + 'Off'];
  const tick = element('label', undefined, 'tick');
  tick.append(shown, element('span', t('shown')));

  const choices = element('div', undefined, 'row');
  const selects = [1, 2, 3].map(body => {
    const select = element('select');
    const there = [...goods.keys()].map(id => items.get(id)).filter(x => x && fits(x, body)).sort((a, b) => nameOf(a).localeCompare(nameOf(b)));
    const chosen = there.filter(x => goods.get(idOf(x)).banner === place).sort((a, b) => bodyCount(a) - bodyCount(b))[0];
    options(select, [['', t('nobody')], ...there.map(x => [idOf(x), `${nameOf(x)} (${t('number')} ${x.exterior || x.mount})`])], chosen ? idOf(chosen) : '');
    const label = element('label');
    label.append(element('span', t('forBody', Words[language].bodies[body])), select);
    choices.append(label);
    return select;
  });

  // The picture is for players, its text is English like everything the game shows of this server.
  const headline = element('input'), subline = element('input'), lines = element('div', undefined, 'row');
  headline.maxLength = subline.maxLength = 60;
  for (const [input, word] of [[headline, 'headline'], [subline, 'subline']]) {
    const label = element('label');
    label.append(element('span', t(word)), input);
    lines.append(label);
  }

  const picks = () => [...new Set(selects.map(s => s.value).filter(Boolean))].map(id => items.get(id));
  const generate = element('button', t('generate'));
  generate.type = 'button';
  generate.disabled = !(data.pictures && gl);
  generate.onclick = async () => {
    const chosen = picks();
    if (!chosen.length) return say(t('chooseFirst'), true);
    const mounts = chosen.every(x => x.mount);
    if (!headline.value) headline.value = mounts ? Words.en.newMount : Words.en.newItems;
    if (!subline.value && chosen.length === 1) subline.value = chosen[0].en || chosen[0].zh;
    try { preview(await compose(chosen, width, height, headline.value, subline.value)); say(''); } catch (e) { console.warn(e); say(e.message, true); }
  };

  const file = element('input');
  file.type = 'file';
  file.accept = 'image/png,image/jpeg,image/webp';
  file.onchange = async () => {
    if (!file.files[0]) return;
    try {
      const bitmap = await createImageBitmap(file.files[0]);
      const drawn = element('canvas');
      drawn.width = width;
      drawn.height = height;
      const scale = Math.max(width / bitmap.width, height / bitmap.height), w = bitmap.width * scale, h = bitmap.height * scale;
      drawn.getContext('2d').drawImage(bitmap, (width - w) / 2, (height - h) / 2, w, h);
      preview(drawn);
      say('');
    } catch (e) { console.warn(e); say(t('badPicture'), true); }
  };
  const upload = element('label');
  upload.append(element('span', `${t('upload')}. ${t('uploadHint', width, height)}`), file);

  const save = element('button', t('save'), 'primary');
  save.type = 'button';
  save.disabled = !!data.broken;
  save.onclick = async () => {
    try {
      if (pending) {
        const png = await new Promise(done => canvas.toBlob(done, 'image/png'));
        await api('/api/banner?' + area.name, { method: 'POST', headers: { 'Content-Type': 'image/png' }, body: png });
        area.picture = true;
        pending = false;
      }
      const chosen = new Set(picks().map(idOf));
      const next = new Map(goods);
      for (const [id, good] of goods) {
        if (chosen.has(id)) next.set(id, { ...good, banner: place });
        else if (good.banner === place) next.set(id, { ...good, banner: 0 });
      }
      await store(next);
      await saveSettings({ [area.name + 'Off']: !shown.checked });
      state.textContent = area.picture ? '' : t('noPicture');
      say(t('saved'));
    } catch (e) {
      if (e.status !== 409) return failed(e);
      await load();
      fillSettings();
      say(t('changed'), true);
    }
  };

  box.append(element('h2', t('area' + place)), canvas, state, tick, choices, lines, generate, upload, save);
  return box;
}

const bodyCount = item => item.mount ? 3 : [1, 2, 3].filter(b => item.bodies >> b & 1).length;

/** An advertising picture out of the pictures of the chosen goods. */
async function compose(chosen, width, height, headline, subline) {
  const canvas = element('canvas');
  canvas.width = width;
  canvas.height = height;
  const g = canvas.getContext('2d'), back = g.createLinearGradient(0, 0, width, height);
  back.addColorStop(0, '#16324f');
  back.addColorStop(1, '#5a2a4e');
  g.fillStyle = back;
  g.fillRect(0, 0, width, height);
  const tall = height > 180;
  const size = tall ? 134 : Math.min(124, Math.floor(230 / chosen.length));
  const left = width - chosen.length * (size + 12) - 2;
  for (const [i, item] of chosen.entries()) {
    const body = [1, 2, 3].find(b => item.bodies >> b & 1);
    const place = sprites[item.icons[item.mount ? 0 : body]] || sprites[item.icons[0]];
    if (!place) continue;
    const [number, x, y, w, h] = place, scale = Math.min(size / w, size / h);
    const at = tall ? 14 + i * 150 : left + i * (size + 12);
    const top = tall ? height - size - 14 : (height - size) / 2;
    g.drawImage(await sheet(number), x, y, w, h, at + (size - w * scale) / 2, top + (size - h * scale) / 2, w * scale, h * scale);
  }
  const room = tall ? width - 28 : left - 28;
  g.shadowColor = 'rgba(0, 0, 0, .8)';
  g.shadowBlur = 4;
  g.fillStyle = '#f3dfae';
  g.font = '600 24px Georgia, serif';
  g.fillText(headline, 14, tall ? 40 : 62, room);
  g.fillStyle = '#ffffff';
  g.font = '600 15px Georgia, serif';
  g.fillText(subline, 14, tall ? 66 : 90, room);
  return canvas;
}

// ---- the page ----

function words() {
  document.documentElement.lang = language;
  document.querySelectorAll('[data-t]').forEach(e => e.textContent = t(e.dataset.t));
  $('search').placeholder = t('search');
  $('bulkEdit').textContent = t('editSelected');
  $('bulkRemove').textContent = t('removeSelected');
  const w = Words[language];
  options($('category'), [['0', t('everything')], ...Object.entries(w.tabs)], $('category').value || '0');
  options($('body'), [['0', t('anyBody')], ...Object.entries(w.bodies)], $('body').value || '0');
  options($('vocation'), [['', t('anyClass')], ...Object.entries(data.vocations).map(([n, names]) => [n, names[language === 'de' ? 1 : 0]])], $('vocation').value);
  options($('status'), [['', t('anyStatus')], ...['live', 'later', 'ended', 'off'].map(s => [s, t(s)])], $('status').value);
  const s = data.settings;
  $('summary').textContent = t('summary', t(s.enabled ? 'open' : 'closed'), s.startCoins, s.questCoins, s.enemyCoins) + (data.pictures && gl ? '' : ' · ' + t('noPictures'));
  if (data.broken) say(t('broken') + data.broken, true);
}

function show(which) {
  view = which;
  page = 0;
  picked.clear();
  $('tabShop').classList.toggle('on', view === 'shop');
  $('tabCatalog').classList.toggle('on', view === 'catalog');
  $('tabSettings').classList.toggle('on', view === 'settings');
  $('settingsView').hidden = view !== 'settings';
  for (const id of ['filters', 'bulk', 'grid']) $(id).hidden = view === 'settings';
  document.querySelector('footer').hidden = view === 'settings';
  say('');
  if (view === 'settings') { $('tabShop').textContent = `${t('shop')} (${goods.size})`; fillSettings(); return; }
  $('soldLabel').hidden = $('freshLabel').hidden = view === 'shop';
  $('status').hidden = view !== 'shop';
  render();
}

async function start() {
  try {
    await load();
    if (data.pictures) {
      setupGraphics();
      sprites = await (await api('/api/sprites')).json();
    }
  } catch (e) { say(e.status ? e.message : Words[language].gone, true); return; }
  $('language').value = language;
  $('language').onchange = () => { language = $('language').value; localStorage.setItem('shopLanguage', language); words(); view === 'settings' ? show(view) : render(); };
  $('tabShop').onclick = () => show('shop');
  $('tabCatalog').onclick = () => show('catalog');
  $('tabSettings').onclick = () => show('settings');
  $('saveValues').onclick = saveValues;
  for (const id of ['search', 'category', 'body', 'vocation', 'status', 'sold', 'fresh']) $(id).addEventListener('input', () => { page = 0; render(); });
  $('previous').onclick = () => { page--; render(); };
  $('next').onclick = () => { page++; render(); };
  $('all').onchange = () => { shown.forEach(x => $('all').checked ? picked.add(idOf(x)) : picked.delete(idOf(x))); render(); };
  $('bulkEdit').onclick = () => openEditor([...picked]);
  $('bulkRemove').onclick = () => removeFromShop([...picked]);
  $('period').onchange = periodChanged;
  $('remove').onclick = () => removeFromShop(editing);
  $('save').onclick = () => { try { change(edited()); } catch (e) { $('editorError').textContent = e.message; $('editorError').hidden = false; } };
  $('editor').querySelector('form').onkeydown = e => { if (e.key === 'Enter' && e.target.tagName === 'INPUT') { e.preventDefault(); $('save').click(); } };
  words();
  show(goods.size ? 'shop' : 'catalog');
}
start();
