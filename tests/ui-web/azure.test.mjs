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

const wiz = o => ({ wizard: { org: 'https://dev.azure.com/a', project: 'P', hasPat: false, busy: false, checks: [], canEnable: false, enabled: false, linkOnCommit: true, comment: false, auth: 'cli', clientId: '', tenant: '', feedback: '', orgs: [], projects: [], who: '', ...o } });

test('procedura Azure: un controllo non ancora fatto non gira all\'infinito, e dopo un errore si capisce cosa resta', () => {
  const checks = [{ id: 'org', label: 'Org', ok: false, detail: 'accesso scaduto' }, { id: 'project', label: 'Prog', ok: null, detail: '' }];
  const idle = A.wizardHTML(wiz({ checks }));
  assert.match(idle, /class="pi ko"/);
  assert.match(idle, /class="pi todo"/);
  assert.match(idle, /az-dot/);
  assert.doesNotMatch(idle, /class="spin"/, 'a procedura ferma nessuna rotella');
  const busy = A.wizardHTML(wiz({ checks, busy: true }));
  assert.match(busy, /class="pi run"/);
});

test('procedura Azure: mentre legge organizzazioni e progetti c\'e\' un messaggio centrale che blocca, con progress indeterminata', () => {
  const html = A.wizardHTML(wiz({ busy: true, feedback: 'Accesso come Mario' }));
  assert.match(html, /class="az-block" role="alertdialog" aria-modal="true" aria-busy="true"/);
  assert.match(html, /role="progressbar"/);
  assert.match(html, /Accesso come Mario/);
  assert.doesNotMatch(A.wizardHTML(wiz({ busy: false })), /az-block/);
  assert.match(read('src/SVNAssist.UI.Web/css/panel.css'), /\.az-block\{position:absolute;inset:0/);
});

test('procedura Azure: progetto, token e client id si salvano e si verificano da soli quando cambiano', () => {
  const js = read('src/SVNAssist.UI.Web/js/azure.js');
  assert.match(js, /\['az-proj', 'az-pat', 'az-cid', 'az-ten'\]\.includes\(e\.target\.id\)\) A\.check\(/);
  assert.match(js, /A\.autoRecheck\(root, getState\)/, 'ricontrollo al ritorno nella finestra: niente riavvii dopo az login');
});

test('procedura Azure: il ricontrollo automatico vale solo mentre si aspetta un accesso o un\'installazione', () => {
  assert.equal(A.waiting(null), false);
  assert.equal(A.waiting({ auth: 'cli', who: '', checks: [] }), true);
  assert.equal(A.waiting({ auth: 'cli', who: 'Mario', checks: [{ ok: false, fix: { action: '' } }] }), false);   // scrittura negata: non si ripete all'infinito
  assert.equal(A.waiting({ auth: 'pat', who: '', checks: [{ ok: false, fix: { action: 'patpage' } }] }), false);
  assert.equal(A.waiting({ auth: 'sso', who: '', checks: [{ ok: false, fix: { action: 'signin' } }] }), true);
});

test('procedura Azure: il ridisegno non rimette nei campi il vecchio testo (il progetto scelto dal backend non si perde)', () => {
  const js = read('src/SVNAssist.UI.Web/js/azure.js');
  assert.match(js, /i\.dataset\.dirty === '1' \|\| i === document\.activeElement/);
  assert.doesNotMatch(js, /forEach\(i => \{ keep\[i\.id\] = i\.value; \}\)/);
});

test('procedura Azure: il ricontrollo automatico non copre i pulsanti con il messaggio centrale', () => {
  A.quiet = true;
  assert.doesNotMatch(A.wizardHTML(wiz({ busy: true })), /az-block/);
  A.quiet = false;
  assert.match(A.wizardHTML(wiz({ busy: true })), /az-block/);
});
