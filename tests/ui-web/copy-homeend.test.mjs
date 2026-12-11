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

// Carica main.js con un DOM minimo e ritorna il gestore di keydown registrato sul documento.
function homeEndHandler(timers) {
  let onKey = null;
  const doc = { documentElement: { dataset: {}, style: {} }, getElementById: () => ({}), addEventListener: (n, f) => { if (n === 'keydown') onKey = f; } };
  const ctx = vm.createContext({ console, document: doc, location: { search: '' }, URLSearchParams, setTimeout: f => timers.push(f), clearTimeout() { } });
  ctx.window = ctx;
  const U = ctx.SVNUI = { views: { changes: { mount() { } } }, t: s => s, bridge: { onMessage() { }, ready() { }, send() { } } };
  vm.runInContext(read('src/SVNAssist.UI.Web/js/main.js'), ctx);
  return onKey;
}
// campo finto: il "browser" non sposta il cursore (come quando VS si prende il tasto)
const field = (value, a, b, tag = 'INPUT') => ({ tagName: tag, value, selectionStart: a, selectionEnd: b, selectionDirection: 'forward', isConnected: true,
  setSelectionRange(s, e, d) { this.selectionStart = s; this.selectionEnd = e; this.selectionDirection = d || 'forward'; } });
const press = (h, timers, el, key, extra = {}) => { h({ key, target: el, defaultPrevented: false, ...extra }); timers.splice(0).forEach(f => f()); };

test('Home/Fine: se il browser non muove il cursore, lo sposta la pagina', () => {
  const t = [], h = homeEndHandler(t);
  const el = field('percorso/della/wc', 5, 5);
  press(h, t, el, 'Home'); assert.deepEqual([el.selectionStart, el.selectionEnd], [0, 0]);
  press(h, t, el, 'End'); assert.deepEqual([el.selectionStart, el.selectionEnd], [17, 17]);
  const sel = field('abcdef', 3, 3);
  press(h, t, sel, 'Home', { shiftKey: true }); assert.deepEqual([sel.selectionStart, sel.selectionEnd, sel.selectionDirection], [0, 3, 'backward']);
});
test('Home/Fine: nella textarea senza Ctrl vale la riga, con Ctrl il testo intero', () => {
  const t = [], h = homeEndHandler(t);
  const ta = field('uno\ndue\ntre', 6, 6, 'TEXTAREA');
  press(h, t, ta, 'Home'); assert.equal(ta.selectionStart, 4);
  press(h, t, ta, 'End'); assert.equal(ta.selectionStart, 7);
  press(h, t, ta, 'Home', { ctrlKey: true }); assert.equal(ta.selectionStart, 0);
  press(h, t, ta, 'End', { ctrlKey: true }); assert.equal(ta.selectionStart, 11);
});
test('Home/Fine: se il browser ha gia\' mosso il cursore o l\'evento e\' gestito, non fa nulla', () => {
  const t = [], h = homeEndHandler(t);
  const el = field('abcdef', 3, 3);
  h({ key: 'Home', target: el, defaultPrevented: false });
  el.setSelectionRange(0, 0);   // il browser ha fatto il suo
  t.splice(0).forEach(f => f()); assert.equal(el.selectionStart, 0);
  const el2 = field('abcdef', 3, 3);
  h({ key: 'Home', target: el2, defaultPrevented: true }); assert.equal(t.length, 0);
});
