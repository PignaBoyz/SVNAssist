'use strict';
/* Presentazione guidata: si guarda come un video. Un cursore finto usa la vera interfaccia dell'estensione mentre una didascalia spiega cosa succede.
   Non cambia mai lo stato da sola: preme i pulsanti veri (unica eccezione, il collega che committa). Usa le funzioni di demo.js. */
const GUIDE = { run: 0, on: false, paused: false };
const STOP = {};
const G_FILES = { order: 'Core/Services/OrderService.cs', coupon: 'Core/Models/Coupon.cs', cart: 'Web/Controllers/CartController.cs' };
const panelDoc = () => { const f = $('#dock iframe'); return f && f.contentDocument; };
const mainDoc = () => { const f = $$('#docFrames iframe').find(x => !x.hidden); return f && f.contentDocument; };
const inPanel = sel => () => { const d = panelDoc(); return d && d.querySelector(sel); };
const inMain = sel => () => { const d = mainDoc(); return d && d.querySelector(sel); };
const rowOf = (sec, f) => inPanel(`.tr[data-key="${sec}:${f}"]`);
const rowBtn = (sec, f, cmd) => inPanel(`.tr[data-key="${sec}:${f}"] [data-cmd="${cmd}"]`);

function rectOf(el) {
  const r = el.getBoundingClientRect(), fr = el.ownerDocument.defaultView.frameElement, o = fr ? fr.getBoundingClientRect() : { left: 0, top: 0 };
  return { x: r.left + o.left, y: r.top + o.top, w: r.width, h: r.height };
}
// attese della presentazione: si fermano in pausa e finiscono subito se si esce o si ricomincia
async function gWait(ms, run) {
  let left = ms;
  while (left > 0 || GUIDE.paused) { await new Promise(r => setTimeout(r, 50)); if (run !== GUIDE.run) throw STOP; if (!GUIDE.paused) left -= 50; }
}
async function gUntil(fn, run, what) {
  for (let t = 0; t < 12000; t += 100) { const v = fn(); if (v) return v; await gWait(100, run); }
  throw new Error('Guida: non trovo ' + what);
}
let ringOf = null;   // funzione che ritrova l'elemento: l'interfaccia si ridisegna, il riquadro lo segue
setInterval(() => {
  const ring = $('#g-ring'); if (!ring) return;
  const el = ringOf && ringOf(), r = el && rectOf(el);
  ring.style.opacity = r && r.w ? 1 : 0; if (!r || !r.w) return;
  Object.assign(ring.style, { left: r.x - 4 + 'px', top: r.y - 4 + 'px', width: r.w + 8 + 'px', height: r.h + 8 + 'px' });
}, 100);

function gBar(text, frac, end) {
  const b = $('#guide'); b.hidden = false;
  if (!b.firstChild || b.dataset.end !== String(!!end)) {
    b.dataset.end = !!end;
    b.innerHTML = `<div class="bar"></div><p class="say" aria-live="polite"></p><div class="ctl">${end
      ? `<button class="btn primary" data-act="guideExit">${L('Prova tu', 'Try it yourself')}</button><button class="btn" data-act="guide">${L('Rivedi', 'Watch again')}</button><a class="btn" href="https://github.com/PignaBoyz/SVNAssist/releases/latest" target="_blank" rel="noopener">${L('Scarica gratis', 'Download for free')}</a>`
      : `<button class="btn" data-act="guidePause"></button><button class="btn" data-act="guide">${L('Da capo', 'Restart')}</button><button class="btn" data-act="guideExit">${L('Esci e prova tu', 'Exit and try it')}</button>`}</div>`;
  }
  b.querySelector('.say').textContent = text; b.querySelector('.bar').style.width = Math.round(frac * 100) + '%'; gPauseLabel();
}
function gPauseLabel() { const p = $('#guide [data-act="guidePause"]'); if (p) p.textContent = GUIDE.paused ? L('▶ Riprendi', '▶ Resume') : L('❚❚ Pausa', '❚❚ Pause'); }

// g: strumenti di ogni scena
function guideTools(run) {
  const move = (x, y) => { $('#g-cur').style.transform = `translate(${x}px,${y}px)`; };
  const g = {
    look: async (fn, what) => { const el = await gUntil(fn, run, what); el.scrollIntoView({ block: 'nearest' }); ringOf = fn; },
    click: async (fn, what, over) => {   // over: dove portare il cursore se il pulsante si vede solo al passaggio del mouse
      const el = await gUntil(() => { const e = fn(); return e && !e.disabled && e; }, run, what), at = over || fn;
      (over ? over() : el).scrollIntoView({ block: 'nearest' });
      if (over) { const row = over(), acts = row.querySelector('.acts'); if (acts) acts.style.display = 'flex'; }
      ringOf = at; const r = rectOf(fn() || el); move(r.x + r.w / 2, r.y + r.h / 2);
      await gWait(1000, run);
      const c = $('#g-cur'); c.classList.add('hit'); await gWait(250, run); c.classList.remove('hit');
      const now = fn(); if (!now) throw new Error('Guida: sparito ' + what); now.click(); await gWait(350, run);
    },
    type: async (fn, after, add) => {   // scrive una lettera alla volta, come una persona
      for (let k = 0; k < add.length; k++) {
        const ta = fn(), at = ta.value.indexOf(after) + after.length + k;
        ta.value = ta.value.slice(0, at) + add[k] + ta.value.slice(at); ta.dispatchEvent(new Event('input', { bubbles: true })); await gWait(90, run);
      }
    },
    until: (fn, what) => gUntil(fn, run, what), wait: ms => gWait(ms, run),
    read: t => gWait(Math.max(3000, t.split(/\s+/).length * 290), run),
    view: v => { S.ui.view = v; S.ui.seOpen = false; render(); },   // schermi stretti: un riquadro alla volta
  };
  return g;
}

const SCENES = [
  { it: 'Questo è Visual Studio. Il pannello evidenziato è SVNAssist: elenca i file che hai modificato oggi.', en: 'This is Visual Studio. The highlighted panel is SVNAssist: it lists the files you changed today.',
    go: async g => { g.view('dock'); await g.look(() => $('#dock'), 'pannello'); } },
  { it: 'Questo pulsante, o un doppio click sul file, mostra cosa è cambiato: in rosso com\'era, in verde com\'è adesso.', en: 'This button, or a double-click on the file, shows what changed: the old version in red, the new one in green.',
    go: async g => { const f = G_FILES.order; await g.click(rowBtn('changes', f, 'showDiff'), 'differenze', rowOf('changes', f)); await g.until(() => mainDoc() && S.ui.active === '__diff:' + f.replace(/\//g, '\\'), 'diff'); await g.look(() => $('#docBody'), 'diff'); } },
  { it: 'Con il + scegli i file pronti da consegnare. Gli altri restano sul tuo computer.', en: 'Press + on the files that are ready to hand in. The others stay on your computer.',
    go: async g => { g.view('dock'); for (const f of [G_FILES.order, G_FILES.coupon]) { await g.click(rowBtn('changes', f, 'stage'), 'più', rowOf('changes', f)); await g.until(rowOf('staged', f), 'file scelto'); } } },
  { it: 'Ogni consegna ha un messaggio per i colleghi. Può scriverlo l\'AI leggendo le modifiche, oppure lo scrivi tu.', en: 'Every delivery has a message for your colleagues. AI can write it by reading your changes, or you write it yourself.',
    go: async g => { await g.click(inPanel('[data-cmd="genAi"]'), 'Genera con AI'); await g.until(() => S.vm.commitMsg && !S.vm.aiBusy, 'messaggio'); await g.look(inPanel('#msg'), 'messaggio'); } },
  { it: 'Commit manda i file scelti sul server. Da adesso li può avere tutta la squadra.', en: 'Commit sends the chosen files to the server. From now on the whole team can get them.',
    go: async g => { const r = S.headRev; await g.click(inPanel('[data-cmd="commit"]'), 'Commit'); await g.until(() => S.headRev > r && !S.vm.loading, 'commit'); await g.look(() => $('#dock'), 'pannello'); } },
  { it: 'Show Log è la storia del progetto: chi ha cambiato cosa, quando e perché. In cima c\'è il tuo commit.', en: 'Show Log is the history of the project: who changed what, when and why. Your commit is at the top.',
    go: async g => { await g.click(inPanel('[data-cmd="showLog"]'), 'Show Log'); const row = inMain(`.lr[data-rev="${S.headRev}"]`); await g.until(row, 'riga del log'); await g.click(row, 'riga del log'); } },
  { it: 'Intanto anche un collega ha fatto un commit: in basso il numero diventa arancione. SVN Update porta da te le sue modifiche.', en: 'Meanwhile a colleague committed too: the number at the bottom turns orange. SVN Update brings those changes to you.',
    go: async g => { g.view('dock'); S.env.colleague = true; S.headRev = S.wcRev + 1; render(); await g.look(inPanel('.rev'), 'revisione'); await g.wait(3500); await g.click(inPanel('[data-cmd="update"]'), 'SVN Update'); await g.until(() => S.files.some(f => f.st === 'C') && S.prog && !S.prog.running, 'conflitto'); await g.wait(900); await g.click(inPanel('[data-cmd="progressClose"]'), 'chiusura avanzamento'); } },
  { it: 'Avete cambiato la stessa riga tutti e due. In SVN si chiama conflitto: SVNAssist ti mostra quale file sistemare.', en: 'You both changed the same line. SVN calls this a conflict: SVNAssist shows you which file to fix.',
    go: async g => { await g.look(inPanel('.cfl'), 'conflitto'); } },
  { it: 'L\'editor di merge si apre al centro: sopra le due versioni, sotto il risultato. Scegli la tua riga e aggiungi la parte del collega.', en: 'The merge editor opens in the middle: the two versions on top, the result below. Pick your line and add your colleague\'s part.',
    go: async g => {
      await g.click(inPanel('[data-cmd="conflictOp"][data-args*="edit"]'), 'editor di merge'); await g.look(() => $('.mrg-top'), 'due versioni'); await g.wait(3500);
      await g.click(() => $('#mrg .mine [data-mrg]'), 'la tua versione'); await g.look(() => $('#mrg .res'), 'risultato'); await g.wait(800);
      await g.type(() => $('#mrgText'), 'View("Cart", order', ' ?? new Order()');
    } },
  { it: 'Accetti il merge e segni il file come risolto: il conflitto è chiuso.', en: 'You accept the merge and mark the file as resolved: the conflict is closed.',
    go: async g => {
      await g.click(() => $('#mrgOk'), 'accetta'); await g.click(inPanel('[data-cmd="conflictOp"][data-args*="resolved"]'), 'risolto'); await g.until(() => !S.files.some(f => f.st === 'C') && !S.vm.loading, 'conflitto risolto'); await g.look(() => $('#dock'), 'pannello');
    } },
];

function guideStop() {
  GUIDE.run++; GUIDE.on = false; GUIDE.paused = false; ringOf = null;
  ['#g-ring', '#g-cur', '#g-shield'].forEach(s => { const e = $(s); if (e) e.remove(); });
  const b = $('#guide'); b.hidden = true; b.innerHTML = '';
}
async function guideStart() {
  guideStop(); const run = GUIDE.run; GUIDE.on = true;
  startMode('guide'); openStatus();
  document.body.insertAdjacentHTML('beforeend', '<div id="g-shield"></div><div id="g-ring" style="opacity:0"></div><div id="g-cur" aria-hidden="true"><svg viewBox="0 0 24 24" width="26" height="26"><path d="M3 2l7 19 2.6-7.4L20 11z" fill="#fff" stroke="#000" stroke-width="1.5" stroke-linejoin="round"/></svg></div>');
  $('#g-cur').style.transform = `translate(${innerWidth / 2}px,${innerHeight / 2}px)`;
  $('#g-shield').addEventListener('click', guidePause);
  const g = guideTools(run);
  try {
    gBar(L(SCENES[0].it, SCENES[0].en), 0);
    await g.until(rowOf('changes', G_FILES.cart), 'elenco dei file');
    for (let i = 0; i < SCENES.length; i++) {
      const text = L(SCENES[i].it, SCENES[i].en), t0 = Date.now();
      gBar(text, i / SCENES.length); await SCENES[i].go(g);
      await gWait(Math.max(1500, Math.max(3000, text.split(/\s+/).length * 290) - (Date.now() - t0)), run);
    }
    guideStop(); GUIDE.on = true;
    gBar(L('Fatto: modifiche consegnate, conflitto risolto, e non sei mai uscito da Visual Studio. Ora prova tu, partendo da qui.', 'Done: changes delivered, conflict solved, and you never left Visual Studio. Now try it yourself, from here.'), 1, true);
  } catch (e) {
    if (e === STOP) return;
    console.error(e); guideStop();   // mai bloccare il visitatore: si torna all'uso libero
  }
}
function guidePause() { if (!$('#g-shield')) return; GUIDE.paused = !GUIDE.paused; gPauseLabel(); }

const base0 = { reset: ACT.reset, lang: ACT.lang };
Object.assign(ACT, {
  guide: () => guideStart(), guidePause, guideExit: () => guideStop(),
  reset: () => { guideStop(); base0.reset(); },
  lang: a => { const was = GUIDE.on, ended = was && !$('#g-shield'), hello = mstack.some(m => m.el.querySelector('.hello')); if (hello) mstack[mstack.length - 1].close('lang'); base0.lang(a); if (was && !ended) guideStart(); else if (ended) guideStop(); if (hello) welcome(); },
});
document.addEventListener('keydown', e => { if (e.key === 'Escape' && $('#g-shield')) { e.stopImmediatePropagation(); guideStop(); } }, true);

async function welcome() {
  const r = await modal({
    title: L('Benvenuto', 'Welcome'), cancel: 'free',
    body: `<div class="hello"><p>${L('<b>SVN</b> (Subversion) è il sistema con cui molte squadre conservano su un server tutte le versioni dei loro file. <b>SVNAssist</b> lo porta dentro Visual Studio: vedi cosa hai cambiato, lo consegni e ricevi il lavoro degli altri, senza cambiare programma.', '<b>SVN</b> (Subversion) is the system many teams use to keep every version of their files on a server. <b>SVNAssist</b> brings it into Visual Studio: you see what you changed, hand it in and get your colleagues\' work, without switching programs.')}</p><p>${L('La demo mostra una normale giornata di lavoro. Va avanti da sola e dura circa un minuto.', 'The demo shows an ordinary working day. It plays by itself and takes about a minute.')}</p></div>`,
    buttons: [{ label: L('▶ Guarda la demo', '▶ Watch the demo'), value: 'guide', primary: true }, { label: L('Provo da solo', 'I\'ll try it myself'), value: 'free' }],
  });
  if (r === 'guide') guideStart();
}
if (location.hash === '#free') $('#btnPanel').hidden = false;
else { startMode('guide'); openStatus(); welcome(); }
