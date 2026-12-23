// Copia di branch/percorso (U.copyText) e rimedio Home/Fine nei campi di testo (main.js).
import { test } from 'node:test';
import assert from 'node:assert/strict';
import vm from 'node:vm';
import { loadUi, read } from './helpers.mjs';

test('copyText: scrive negli appunti e mostra il toast "Copiato"', () => {
  const copied = [], toasts = [];
  const U = loadUi(['i18n', 'util'], { navigator: { clipboard: { writeText: t => { copied.push(t); return Promise.resolve(); } } }, document: {} });
  U.toast = m => toasts.push(m);
  U.copyText('branches/1.2', 'branch');
  assert.deepEqual(copied, ['branches/1.2']);
  assert.deepEqual(toasts, ['Copiato: branch']);
  U.copyText('C:\\src\\wc');   // senza etichetta: nessun toast
  assert.equal(toasts.length, 1);
});

// Carica keys.js con un DOM minimo e ritorna il gestore di keydown registrato sul documento.
function keysHandler(timers, extra = {}) {
  const on = {};
  const ctx = vm.createContext({ console, Event: class { constructor(t) { this.type = t; } }, setTimeout: f => timers.push(f), ...extra,
    document: { addEventListener: (n, f) => { on[n] = f; }, ...(extra.document || {}) } });
  ctx.window = ctx; ctx.SVNUI = { views: {}, copyText: t => (ctx.copied = ctx.copied || []).push(t) };
  keysHandler.last = ctx;
  vm.runInContext(read('src/SVNAssist.UI.Web/js/keys.js'), ctx);
  return [on.keydown, ctx.SVNUI, on, ctx];
}
// campo finto: il "browser" non fa nulla (come quando VS si prende il tasto)
const field = (value, a, b, tag = 'INPUT') => ({ tagName: tag, value, selectionStart: a, selectionEnd: b, selectionDirection: 'forward', isConnected: true, inputs: 0,
  setSelectionRange(s, e, d) { this.selectionStart = s; this.selectionEnd = e; this.selectionDirection = d || 'forward'; },
  setRangeText(t, s, e) { this.value = this.value.slice(0, s) + t + this.value.slice(e); this.selectionStart = this.selectionEnd = s + t.length; },
  dispatchEvent() { this.inputs++; } });
const press = (h, t, el, key, extra = {}) => { h({ key, target: el, defaultPrevented: false, ...extra }); t.splice(0).forEach(f => f()); };
const pos = el => [el.selectionStart, el.selectionEnd];

test('Home/Fine: se il browser non muove il cursore, lo sposta la pagina', () => {
  const t = [], [h] = keysHandler(t), el = field('percorso/della/wc', 5, 5);
  press(h, t, el, 'Home'); assert.deepEqual(pos(el), [0, 0]);
  press(h, t, el, 'End'); assert.deepEqual(pos(el), [17, 17]);
  const sel = field('abcdef', 3, 3);
  press(h, t, sel, 'Home', { shiftKey: true }); assert.deepEqual([...pos(sel), sel.selectionDirection], [0, 3, 'backward']);
});
test('Home/Fine: nella textarea senza Ctrl vale la riga, con Ctrl il testo intero', () => {
  const t = [], [h] = keysHandler(t), ta = field('uno\ndue\ntre', 6, 6, 'TEXTAREA');
  press(h, t, ta, 'Home'); assert.equal(ta.selectionStart, 4);
  press(h, t, ta, 'End'); assert.equal(ta.selectionStart, 7);
  press(h, t, ta, 'Home', { ctrlKey: true }); assert.equal(ta.selectionStart, 0);
  press(h, t, ta, 'End', { ctrlKey: true }); assert.equal(ta.selectionStart, 11);
});
test('Ctrl+Sinistra/Destra: salto di parola come Windows (anche con Maiusc)', () => {
  const t = [], [h] = keysHandler(t), el = field('foo bar.baz  qux', 0, 0);
  const seq = []; for (let i = 0; i < 5; i++) { press(h, t, el, 'ArrowRight', { ctrlKey: true }); seq.push(el.selectionStart); }
  assert.deepEqual(seq, [4, 7, 8, 13, 16]);   // foo_ | bar | . | baz__ | qux | fine
  press(h, t, el, 'ArrowLeft', { ctrlKey: true }); assert.equal(el.selectionStart, 13);
  press(h, t, el, 'ArrowLeft', { ctrlKey: true, shiftKey: true }); assert.deepEqual([...pos(el), el.selectionDirection], [8, 13, 'backward']);
});
test('Ctrl+Backspace / Ctrl+Canc cancellano la parola e avvisano con "input"', () => {
  const t = [], [h] = keysHandler(t), el = field('uno due  tre', 8, 8);
  press(h, t, el, 'Backspace', { ctrlKey: true }); assert.equal(el.value, 'uno  tre'); assert.equal(el.inputs, 1);   // via "due", restano gli spazi
  press(h, t, el, 'Delete', { ctrlKey: true }); assert.equal(el.value, 'uno tre'); assert.equal(el.inputs, 2);       // via gli spazi fino alla parola dopo
  const sel = field('abcdef', 1, 4); press(h, t, sel, 'Backspace', { ctrlKey: true }); assert.equal(sel.value, 'aef');
  const ro = field('abc', 3, 3); ro.readOnly = true; press(h, t, ro, 'Backspace', { ctrlKey: true }); assert.equal(ro.value, 'abc');
});
test('Ctrl+A seleziona tutto il campo; senza Ctrl o con Maiusc non fa nulla', () => {
  const t = [], [h] = keysHandler(t), el = field('abcdef', 2, 2);
  press(h, t, el, 'a'); assert.deepEqual(pos(el), [2, 2]);
  press(h, t, el, 'a', { ctrlKey: true }); assert.deepEqual(pos(el), [0, 6]);
});
test('se il browser ha gia\' agito, o l\'evento e\' gestito, la pagina non interviene', () => {
  const t = [], [h] = keysHandler(t), el = field('abcdef', 3, 3);
  h({ key: 'Home', target: el, defaultPrevented: false });
  el.setSelectionRange(0, 0);   // il browser ha fatto il suo
  t.splice(0).forEach(f => f()); assert.equal(el.selectionStart, 0);
  const el2 = field('abcdef', 3, 3); h({ key: 'Home', target: el2, defaultPrevented: true }); assert.equal(t.length, 0);
  const alt = field('abcdef', 3, 3); h({ key: 'Home', target: alt, altKey: true }); assert.equal(t.length, 0);
});
test('Pagina su/giu\' nel Log: salta di una pagina e si ferma ai bordi', () => {
  const U = loadUi(); const revs = [10, 9, 8, 7, 6, 5, 4, 3, 2, 1];
  assert.equal(U.logKey('PageDown', revs, 10, 4), 6);
  assert.equal(U.logKey('PageDown', revs, 3, 4), 1);
  assert.equal(U.logKey('PageUp', revs, 6, 4), 10);
});

test('clipKey: i tasti degli appunti e di annulla/ripeti come in Windows', () => {
  const [, U] = keysHandler([]);
  const k = (key, c, sh) => U.clipKey(key, c, sh);
  assert.deepEqual(['c', 'x', 'v', 'z', 'y', 'Insert'].map(x => k(x, true, false)), ['copy', 'cut', 'paste', 'undo', 'redo', 'copy']);
  assert.equal(k('Z', true, true), 'redo'); assert.equal(k('Insert', false, true), 'paste'); assert.equal(k('Delete', false, true), 'cut');
  assert.equal(k('c', false, false), null); assert.equal(k('Delete', false, false), null);
});
test('Ctrl+C / Ctrl+X: se il browser non copia, copia la pagina; il taglio toglie anche il testo', () => {
  const t = [], [h, , , ctx] = keysHandler(t), el = field('uno due tre', 4, 7);
  press(h, t, el, 'c', { ctrlKey: true }); assert.deepEqual(ctx.copied, ['due']); assert.equal(el.value, 'uno due tre');
  press(h, t, el, 'x', { ctrlKey: true }); assert.deepEqual(ctx.copied, ['due', 'due']); assert.equal(el.value, 'uno  tre');
  const none = field('abc', 1, 1); press(h, t, none, 'c', { ctrlKey: true }); assert.equal(ctx.copied.length, 2);   // niente selezionato
});
test('Ctrl+C: se il browser ha gia\' copiato (evento "copy"), la pagina non copia due volte', () => {
  const t = [], [h, , on, ctx] = keysHandler(t), el = field('uno due', 0, 3);
  h({ key: 'c', ctrlKey: true, target: el }); on.copy(); t.splice(0).forEach(f => f());
  assert.equal(ctx.copied, undefined);
});
test('Ctrl+V / Maiusc+Ins: incolla dagli appunti se il browser non lo fa (campo a riga singola senza a capo)', async () => {
  const t = [], [h] = keysHandler(t, { navigator: { clipboard: { readText: () => Promise.resolve('uno\r\ndue') } } }), el = field('ab', 1, 1);
  press(h, t, el, 'v', { ctrlKey: true }); await new Promise(r => setImmediate(r));
  assert.equal(el.value, 'auno dueb');
  const ta = field('ab', 1, 1, 'TEXTAREA'); press(h, t, ta, 'Insert', { shiftKey: true }); await new Promise(r => setImmediate(r));
  assert.equal(ta.value, 'auno\r\ndueb');
});
test('Ctrl+Z / Ctrl+Y: se il browser non reagisce, usa il comando undo/redo; non se ha gia\' agito', () => {
  const cmds = [], t = [], [h, , on] = keysHandler(t, { document: { execCommand: c => { cmds.push(c); return true; } } }), el = field('abc', 3, 3);
  press(h, t, el, 'z', { ctrlKey: true }); press(h, t, el, 'y', { ctrlKey: true }); press(h, t, el, 'Z', { ctrlKey: true, shiftKey: true });
  assert.deepEqual(cmds, ['undo', 'redo', 'redo']);
  h({ key: 'z', ctrlKey: true, target: el }); on.input(); t.splice(0).forEach(f => f());
  assert.equal(cmds.length, 3);
});
test('campo password: il contenuto non finisce mai negli appunti e il taglio non lo cancella', () => {
  const t = [], [h, , , ctx] = keysHandler(t), el = field('segreto', 0, 7); el.type = 'password';
  press(h, t, el, 'c', { ctrlKey: true }); press(h, t, el, 'x', { ctrlKey: true }); press(h, t, el, 'Delete', { shiftKey: true });
  assert.equal(ctx.copied, undefined); assert.equal(el.value, 'segreto');
});
test('tasto gestito da un elenco (preventDefault dopo): la pagina non muove il cursore', () => {
  const t = [], [h] = keysHandler(t), el = field('abcdef', 3, 3), e = { key: 'Home', target: el, defaultPrevented: false };
  h(e); e.defaultPrevented = true; t.splice(0).forEach(f => f());
  assert.deepEqual(pos(el), [3, 3]);
});
test('Home a inizio testo resta li\' anche se la prima riga e\' vuota', () => {
  const t = [], [h] = keysHandler(t), ta = field('\nuno', 0, 0, 'TEXTAREA');
  press(h, t, ta, 'Home'); assert.deepEqual(pos(ta), [0, 0]);
});
test('Ctrl+V: se intanto il cursore e\' passato a un altro campo non incolla', async () => {
  const t = [], [h] = keysHandler(t, { navigator: { clipboard: { readText: () => Promise.resolve('x') } } }), el = field('ab', 1, 1);
  h({ key: 'v', ctrlKey: true, target: el }); t.splice(0).forEach(f => f()); keysHandler.last.document.activeElement = {};
  await new Promise(r => setImmediate(r)); assert.equal(el.value, 'ab');
});
test('la cancellazione di parola passa dal comando del browser (resta nella cronologia di Ctrl+Z)', () => {
  const cmds = [], t = [], [h] = keysHandler(t, { document: { execCommand: c => { cmds.push(c); return true; } } }), el = field('uno due', 7, 7);
  press(h, t, el, 'Backspace', { ctrlKey: true }); assert.deepEqual(cmds, ['delete']); assert.deepEqual(pos(el), [4, 7]);   // selezionata la parola, la cancella il comando
});
