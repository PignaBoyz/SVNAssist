// Demo in inglese: nessun testo italiano rimasto. Controlla i testi scritti nel codice della demo (passati a tr) e gli snapshot mandati alle viste.
import test from 'node:test';
import assert from 'node:assert/strict';
import { loadDemo, read } from './helpers.mjs';

const IT = /[àèìòù]|\b(il|lo|gli|della|delle|dello|degli|dei|nel|nella|sulla|per|con|non|una|uno|sono|premi|nessun[ao]?|modific(?:a|he|at[oiae])|aggiunt\w+|elimina\w*|annulla\w*|chiudi|apri|errore|corso|completat[ao]|revisione|revisioni|elementi|risolt\w+|conflitt\w+|cartella|messaggio|serve|oppure|prima|dopo|scegli|scarica\w*|accedi|corregge|aggiorna\w*|rimuove|migliora)\b/i;
// solo nel pannello simulazione, nel menu File o nel VSIX: i visitatori non li vedono (pagina aperta con #free)
const HIDDEN = ['renderSim', 'renderSplash', 'vsixFlow', 'openSolDlg', 'optionsDlg', 'renderMenu', 'PROV_HINT', 'SETDEF', 'restartVS', 'autoDetect'];

function blocks(src) {   // pezzi di primo livello: [nome, testo]
  const out = []; let cur = ['', ''];
  for (const l of src.split('\n')) { const m = /^(?:async )?(?:function|const|let) (\w+)/.exec(l); if (m) { out.push(cur); cur = [m[1], '']; } cur[1] += l + '\n'; }
  return out.concat([cur]);
}
// letterali passati alle funzioni che mostrano testo; ${...} diventa un segnaposto
function shown(code) {
  const out = [], re = /(?:setStatus|confirmBox|prompt|toast|vmRefresh|done|new Error|prqLaunch\([^,]+,|(?:msg|error|label|title|detail|instr|feedback|blocked)\s*[:=])\s*\(?\s*(`(?:\\.|\$\{(?:[^{}]|\{[^{}]*\})*\}|[^`\\$])*`|'(?:\\.|[^'\\])*'|"(?:\\.|[^"\\])*")/g;
  for (const m of code.matchAll(re)) {
    if (/^.\$\{L\(/.test(m[1])) continue;   // gia' in due lingue
    let s = m[1]; if (s[0] === '`') s = s.replace('${scope}', '').replace(/\$\{(?:[^{}]|\{[^{}]*\})*\}/g, '7');
    out.push(Function('return ' + s)());
  }
  return out;
}

test('demo: i testi scritti nel codice hanno la traduzione inglese', async () => {
  const { bridge } = await loadDemo(); bridge().setLang('en');
  const left = new Set();
  for (const [name, code] of blocks(read('docs/demo/src/demo.js'))) if (!HIDDEN.includes(name)) for (const s of shown(code)) { const en = bridge().tr(s); if (IT.test(en)) left.add(name + ': ' + en); }
  assert.deepEqual([...left], []);
});

test('demo: ogni voce del dizionario viene applicata e non lascia italiano', async () => {
  const { ctx, bridge } = await loadDemo(); bridge().setLang('en');
  const bad = ctx.__demoEn.filter(([it]) => IT.test(bridge().tr(it.replace(/\{\d\}/g, '7')))).map(([it]) => it);
  assert.deepEqual([...bad], []);
});

test('demo: gli snapshot in inglese non contengono italiano', async () => {
  const { run, bridge } = await loadDemo(); bridge().setLang('en');
  const bad = JSON.parse(run(`(() => { const o = []; for (const m of ['free', 'guide']) { S = freshState(m); prqRefresh(); S.recentMsgs = S.recentMsgs || []; o.push(...S.log.map(e => __mockBridge.tr(e.msg)), ...S.recentMsgs.map(TR), ...prqCompute().items.flatMap(i => [i.title, i.detail, i.instr, i.p1, i.p2]).filter(Boolean).map(TR)); } return JSON.stringify(o); })()`, 'snap')).filter(s => IT.test(s));
  assert.deepEqual([...new Set(bad)], []);
});
