// Segnale "cambiato anche sul server" sulla riga (serverChanged).
import { test } from 'node:test';
import assert from 'node:assert/strict';
import { readJson, contract, validate, loadUi } from './helpers.mjs';

test('albero: serverChanged = segnale con tooltip (escapato), assente = nessun segnale, schema valido', () => {
  const U = loadUi(), s = readJson('src/SVNAssist.UI.Web/contract/fixtures/changes.json');
  assert.doesNotMatch(U.treeHTML(s.sections, null), /ic srv/);
  const sec = s.sections.find(x => x.rows.some(r => r.kind === 'file'));
  sec.rows.find(r => r.kind === 'file').serverChanged = 'Cambiato <anche> sul "server"';
  assert.deepEqual(validate(contract('changes-state.schema.json'), s), []);
  const html = U.treeHTML([sec], null);
  assert.equal((html.match(/ic srv/g) || []).length, 1);
  assert.match(html, /<span title="Cambiato &lt;anche&gt; sul &quot;server&quot;"><svg class="ic srv"[^>]*><use href="#i-down"/);
});
