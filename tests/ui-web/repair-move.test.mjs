// "Ripara spostamento" nel menu della selezione multipla di Changes: solo con un mancante e un non versionato.
import { test } from 'node:test';
import assert from 'node:assert/strict';
import { contract, validate, loadUi } from './helpers.mjs';

const U = loadUi(['i18n', 'util', 'diff', 'tree', 'prereq', 'changes', 'log']);
const cmds = contract('commands.schema.json');
const menu = (...statuses) => {
  const rows = statuses.map((status, i) => ({ key: 'changes:f' + i, status, can: {} }));
  return U.changesHTML.multiMenu(rows.map(r => r.key), { sections: [{ id: 'changes', rows }] }).filter(i => i.cmd === 'repairMove');
};

test('Ripara spostamento: compare con esattamente un ! e un ?, con comando valido', () => {
  for (const m of [menu('!', '?'), menu('?', '!')]) {
    assert.equal(m.length, 1);
    assert.equal(m[0].label, 'Ripara spostamento');
    assert.deepEqual(validate(cmds, { name: m[0].cmd, args: m[0].args }), []);
  }
});

test('Ripara spostamento: assente negli altri casi', () => {
  for (const s of [['!', '!'], ['?', '?'], ['M', '?'], ['!', 'A'], ['!', '?', '?']])
    assert.equal(menu(...s).length, 0, s.join(' '));
});
