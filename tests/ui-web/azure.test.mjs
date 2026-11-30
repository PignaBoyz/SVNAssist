import test from 'node:test';
import assert from 'node:assert/strict';
import { loadUi, read } from './helpers.mjs';

const A = loadUi(['i18n', 'util', 'azure']).azure;

test('Invio: un numero scritto non prende una voce vecchia della tendina', () => {
  const list = [{ id: 81018 }, { id: 81020 }];
  assert.equal(A.enterId(list, 0, '5'), 5);
  assert.equal(A.enterId(list, 0, '810'), 81018);
  assert.equal(A.enterId(list, 0, '8101'), 8101);
  assert.equal(A.enterId(list, 1, '8102'), 81020);
  assert.equal(A.enterId(list, 0, '81018'), 81018);
  assert.equal(A.enterId(list, 1, 'parole'), 81020);
  assert.equal(A.enterId(null, 0, '42'), 42);
  assert.equal(A.enterId([], 0, 'parole'), 0);
});

test('la scheda Azure c\'e\' solo con l\'integrazione attiva, altrimenti si torna a Changes', () => {
  assert.equal(A.tabHTML(null, 'trunk'), '');
  assert.equal(A.tabHTML({ ready: false }, 'trunk'), '');
  const js = read('src/SVNAssist.UI.Web/js/changes.js');
  assert.match(js, /if \(!azOn\) tab = 'changes'/);
  assert.match(js, /!azOn \? '' : `<button[^`]*data-tab="azure"/);
});
