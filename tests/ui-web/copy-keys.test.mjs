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
function keysHandler(timers) {
  let onKey = null;
  const ctx = vm.createContext({ console, Event: class { constructor(t) { this.type = t; } }, setTimeout: f => timers.push(f),
    document: { addEventListener: (n, f) => { if (n === 'keydown') onKey = f; } } });
  ctx.window = ctx; ctx.SVNUI = { views: {} };
  vm.runInContext(read('src/SVNAssist.UI.Web/js/keys.js'), ctx);
  return [onKey, ctx.SVNUI];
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
