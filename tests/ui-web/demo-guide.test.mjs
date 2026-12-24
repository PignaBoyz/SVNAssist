// Scenari dei visitatori della demo: revisioni in arrivo, merge con conflitti di testo e ad albero, Azure DevOps, shelve.
import test from 'node:test';
import assert from 'node:assert/strict';
import { contract, validate, loadDemo } from './helpers.mjs';

async function guide() {
  const { run, bridge } = await loadDemo(), B = bridge(), got = [], win = { frameElement: { isConnected: true } }, tick = () => new Promise(r => setImmediate(r));
  B.attach(win, m => got.push(JSON.parse(JSON.stringify(m))));
  await run("S = freshState('guide'); autoDetect()", 't');
  B.postMessage({ v: 1, type: 'ready', view: 'changes', id: null }, win); await tick();
  let n = 0;
  const last = () => got.filter(m => m.type === 'state').at(-1).state;
  const send = async (name, args = {}) => {
    B.postMessage({ v: 1, id: ++n, type: 'cmd', name, args }, win); for (let i = 0; i < 30; i++) await tick();
    assert.deepEqual(validate(contract('changes-state.schema.json'), last()), [], name);
    return last();
  };
  return { run, send, last };
}

test('guida: Update mostra tre revisioni in arrivo, il riassunto su richiesta, poi aggiorna senza conflitti', async () => {
  const { run, send } = await guide(), mine = run("fileBy('Web\\\\Controllers\\\\CartController.cs').text", 't');
  let s = await send('update');
  assert.equal(s.incoming.count, 3); assert.equal(s.incoming.items.length, 3); assert.equal(s.incoming.ai.state, 'idle');
  s = await send('incomingSummarize'); assert.equal(s.incoming.ai.state, 'done'); assert.match(s.incoming.ai.text, /gverdi/);
  s = await send('incomingUpdate'); assert.equal(s.incoming, undefined);
  assert.equal(run("S.wcRev + '|' + S.files.filter(f => f.st === 'C').length", 't'), '127|0');
  assert.equal(run("fileBy('Web\\\\Controllers\\\\CartController.cs').text", 't'), mine);   // le modifiche locali restano
});

test('guida: il merge di feature-payments lascia un conflitto di testo e due ad albero', async () => {
  const { run } = await guide();
  run("const f = fileBy('Web\\\\Controllers\\\\CartController.cs'), files = MG['branches/feature-payments'].flatMap(r => r.files); cartMerge(f)", 't');
  assert.match(run('f.text', 't'), /<<<<<<< \.working\n.*View\("Cart", order\);\n=======\n.*order \?\? new Order\(\).*\n>>>>>>> \.merge-right\.r116/);
  assert.equal(run("files.filter(x => x[0] === 'T').length + '|' + files.filter(x => x[0] === 'C').length", 't'), '2|1');
  assert.equal(run("files.filter(x => 'TCU'.includes(x[0])).every(x => fileBy(x[1]))", 't'), true);   // esistono nel progetto della guida
});

test('guida: Azure DevOps mette il work item in cima al messaggio e la AI lo conserva', async () => {
  const { run, send } = await guide();
  await send('azWizardOpen'); let s = await send('azCheck', { org: 'https://dev.azure.com/acme', project: 'Shop', auth: 'cli' });
  assert.equal(s.azure.wizard.canEnable, true); assert.ok(s.azure.wizard.checks.every(c => c.ok));
  await send('azOption', { key: 'azEnabled', on: true }); s = await send('azWizardClose'); assert.equal(s.azure.ready, true);
  s = await send('azLink', { id: 482, text: '' }); assert.equal(s.azure.linked[0].id, 482); assert.match(s.commit.text, /^User Story 482 - /); assert.ok(s.commit.textSeq);
  await send('azState', { state: 'Resolved' });
  s = await send('genAi', {}); assert.match(s.commit.text, /^User Story 482 - .*\nhttps:.*\/482\n\n.*Coupon/);
  assert.match(run("azCommitted(azLinked(S.vm.commitMsg))", 't'), /#482/);
  assert.equal(run("azItems()[0].state", 't'), 'Resolved');
  s = await send('azUnlink', { id: 482, text: s.commit.text }); assert.doesNotMatch(s.commit.text, /482/);
});

test('guida: Shelve e Unshelve ridanno le modifiche come erano', async () => {
  const { run, send } = await guide(), all = "JSON.stringify(S.files.filter(f => f.st !== 'N').map(f => [f.path, f.st, f.text]).sort())", before = run(all, 't');
  await send('shelve', { key: 'section:changes', name: 'x', keep: false });
  assert.equal(run("S.files.filter(f => f.st !== 'N').map(f => f.path).join()", 't'), 'docs\\notes.txt');
  await send('unshelve', { id: run('S.shelves[0].id', 't'), keep: false });
  assert.equal(run(all, 't'), before);
});
