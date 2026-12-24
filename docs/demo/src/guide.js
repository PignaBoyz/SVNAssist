'use strict';
/* Presentazione guidata: si guarda come un video. Un cursore finto usa la vera interfaccia dell'estensione mentre una didascalia spiega cosa succede.
   Preme i pulsanti veri (unica eccezione, i colleghi che committano). E' divisa in capitoli: ognuno riparte da capo, quindi si guardano in ordine o uno solo. Usa le funzioni di demo.js. */
const GUIDE = { run: 0, on: false, paused: false, ch: 0 };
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
  const key = end ? 'end' : 'c' + GUIDE.ch;
  if (!b.firstChild || b.dataset.key !== key) {
    b.dataset.key = key;
    b.innerHTML = `<div class="bar"></div>${gChapters(end ? -1 : GUIDE.ch)}<p class="say" aria-live="polite"></p><div class="ctl">${end
      ? `<button class="btn primary" data-act="guideExit">${L('Prova tu', 'Try it yourself')}</button><button class="btn" data-act="guide" data-arg="0">${L('Rivedi', 'Watch again')}</button><a class="btn" href="https://github.com/PignaBoyz/SVNAssist/releases/latest" target="_blank" rel="noopener">${L('Scarica gratis', 'Download for free')}</a>`
      : `<button class="btn" data-act="guidePause"></button><button class="btn" data-act="guide" data-arg="${GUIDE.ch}">${L('Rivedi capitolo', 'Replay chapter')}</button><button class="btn" data-act="guideExit">${L('Esci e prova tu', 'Exit and try it')}</button>`}</div>`;
  }
  b.querySelector('.say').textContent = text; b.querySelector('.bar').style.width = Math.round(frac * 100) + '%'; gPauseLabel();
}
const gChapters = cur => `<nav class="ch" aria-label="${L('Capitoli', 'Chapters')}">${CHAPTERS.map((c, i) => `<button class="btn" data-act="guide" data-arg="${i}" aria-current="${i === cur}">${i + 1}. ${L(c.it, c.en)}</button>`).join('')}</nav>`;
function gPauseLabel() { const p = $('#guide [data-act="guidePause"]'); if (p) p.textContent = GUIDE.paused ? L('▶ Riprendi', '▶ Resume') : L('❚❚ Pausa', '❚❚ Pause'); }

// g: strumenti di ogni scena
function guideTools(run) {
  const move = (x, y) => { $('#g-cur').style.transform = `translate(${x}px,${y}px)`; };
  const g = {
    look: async (fn, what) => { const el = await gUntil(fn, run, what); el.scrollIntoView({ block: 'nearest' }); ringOf = fn; },
    click: async (fn, what, over, fire) => {   // over: dove portare il cursore se il pulsante si vede solo al passaggio del mouse
      const el = await gUntil(() => { const e = fn(); return e && !e.disabled && e; }, run, what), at = over || fn;
      (over ? over() : el).scrollIntoView({ block: 'nearest' });
      if (over) { const row = over(), acts = row.querySelector('.acts'); if (acts) acts.style.display = 'flex'; }
      ringOf = at; const r = rectOf(fn() || el); move(r.x + r.w / 2, r.y + r.h / 2);
      await gWait(1000, run);
      const c = $('#g-cur'); c.classList.add('hit'); await gWait(250, run); c.classList.remove('hit');
      const now = fn(); if (!now) throw new Error('Guida: sparito ' + what); if (fire) fire(now); else now.click(); await gWait(350, run);
    },
    rclick: (fn, what, line) => g.click(fn, what, null, el => {   // tasto destro; line: riga dell'editor
      const r = el.getBoundingClientRect(), W = el.ownerDocument.defaultView;
      el.dispatchEvent(new W.MouseEvent('contextmenu', { bubbles: true, cancelable: true, clientX: r.left + Math.min(r.width / 2, 160), clientY: line == null ? r.top + r.height / 2 : r.top + 8 + (line + 1) * 18 - el.scrollTop }));
    }),
    menu: async (open, item, what) => {   // apre un menu e sceglie una voce; se il menu si chiude (pausa, finestra che perde il focus) lo riapre
      for (let t = 0; ; t++) { await open(); try { return await g.click(item, what); } catch (e) { if (e === STOP || t > 3) throw e; } }
    },
    more: text => g.menu(() => g.click(inPanel('[data-menu="more"]'), 'menu ⋯'), menuItem(text), text),
    write: async (fn, text) => {   // scrive in una casella, una lettera alla volta
      for (const c of text) { const el = fn(); el.value += c; el.dispatchEvent(new Event('input', { bubbles: true })); await gWait(80, run); }
    },
    choose: async (fn, v) => { await g.look(fn, 'elenco'); await gWait(700, run); const el = fn(); el.value = v; el.dispatchEvent(new Event('change', { bubbles: true })); await gWait(500, run); },
    ok: () => g.click(() => $('#overlay .modal .btn.primary'), 'conferma'),
    prog: async (where = inPanel) => { await gUntil(() => S.prog && !S.prog.running, run, 'fine operazione'); await gWait(900, run); await g.click(where('[data-cmd="progressClose"]'), 'chiusura avanzamento'); },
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

const menuItem = text => () => { const d = panelDoc(); return d && [...d.querySelectorAll('.menu button')].find(b => b.textContent.includes(text)); };
const openOrder = () => $('#seTree [data-act="openFile"][data-arg$="OrderService.cs"]');
const select = (from, to) => { const ta = $('#edtext'), a = ta.value.indexOf(from), z = to ? ta.value.indexOf(to, a) + to.length : a; ta.focus(); ta.setSelectionRange(a, z); return edLine(ta.value, a); };
const noConflicts = kind => () => !S.files.some(f => f.st === 'C' && (kind === 'all' || !f.tree)) && !S.vm.loading;

const CHAPTERS = [
  { it: 'Le basi', en: 'The basics', scenes: [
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
  ] },
  { it: 'Update e AI', en: 'Update and AI', scenes: [
    { it: 'Intanto i colleghi hanno mandato tre modifiche: il numero in basso diventa arancione.', en: 'Meanwhile your colleagues sent three changes: the number at the bottom turns orange.',
      go: async g => { g.view('dock'); guideIncoming(); render(); await g.look(inPanel('.rev'), 'revisione'); } },
    { it: 'SVN Update può mostrarti prima cosa sta per entrare: chi, quando, perché e quali file. È un\'opzione da accendere in Tools > Options.', en: 'SVN Update can first show you what is about to come in: who, when, why and which files. It is an option to turn on in Tools > Options.',
      go: async g => { await g.click(inPanel('[data-cmd="update"]'), 'SVN Update'); await g.look(inPanel('.inc-list'), 'revisioni in arrivo'); } },
    { it: 'Tre revisioni da leggere? L\'AI te le riassume in parole semplici, solo quando lo chiedi tu.', en: 'Three revisions to read? AI sums them up in plain words, only when you ask.',
      go: async g => { await g.click(inPanel('[data-cmd="incomingSummarize"]'), 'riassunto'); await g.until(inPanel('.inc-sum'), 'testo del riassunto'); await g.look(inPanel('.inc-ai'), 'riassunto'); await g.wait(5000); } },
    { it: 'Aggiorna ora, e il lavoro dei colleghi è anche sul tuo computer. Le tue modifiche restano al loro posto.', en: 'Update now, and your colleagues\' work is on your computer too. Your own changes stay where they are.',
      go: async g => { await g.click(inPanel('[data-cmd="incomingUpdate"]'), 'Aggiorna ora'); await g.prog(); await g.look(() => $('#dock'), 'pannello'); } },
  ] },
  { it: 'Merge e conflitti', en: 'Merge and conflicts', scenes: [
    { it: 'Un ramo è una linea di lavoro separata. Con SVN Merge ne riporti le modifiche nel tuo: scegli il ramo da unire.', en: 'A branch is a separate line of work. SVN Merge brings its changes into yours: choose the branch to merge.',
      go: async g => { g.view('dock'); await g.more('SVN Merge'); await g.until(inPanel('.sw-row'), 'elenco dei rami'); await g.write(inPanel('#sw-q'), 'payments'); await g.click(inPanel('.sw-row[data-sw="branches/feature-payments"]'), 'ramo'); await g.click(inPanel('[data-sw-ok]'), 'Merge…'); } },
    { it: 'Ecco le revisioni del ramo che ti mancano. L\'anteprima dice quali file toccano e dove ci saranno conflitti, senza cambiare niente.', en: 'These are the branch revisions you do not have yet. The preview tells which files they touch and where conflicts will be, without changing anything.',
      go: async g => { await g.until(inMain('.lr[data-rev="116"]'), 'revisioni da unire'); await g.click(inMain('[data-cmd="mergePreview"]'), 'Anteprima'); await g.look(inMain('.mres'), 'anteprima'); } },
    { it: 'Hai modifiche non ancora consegnate? SVNAssist ti avvisa e ne salva una copia prima di unire.', en: 'Do you have changes you have not committed? SVNAssist warns you and saves a copy before merging.',
      go: async g => { await g.click(inMain('[data-cmd="mergeAll"]'), 'Merge tutto'); await g.look(() => $('#overlay .modal'), 'avviso'); await g.wait(3500); await g.ok(); await g.prog(inMain); } },
    { it: 'Il merge lascia due tipi di conflitto: uno nel testo di un file, e due "ad albero", cioè su file spostati o cancellati.', en: 'The merge leaves two kinds of conflict: one in the text of a file, and two "tree" conflicts, about files that were moved or deleted.',
      go: async g => { g.view('dock'); await g.click(inPanel('[data-cfl-tree]'), 'elenco ad albero'); await g.look(inPanel('.cfl'), 'conflitti'); } },
    { it: 'Conflitto di testo: l\'editor di merge si apre al centro. Sopra le due versioni, sotto il risultato. Scegli la tua riga e aggiungi la parte del ramo.', en: 'Text conflict: the merge editor opens in the middle. The two versions on top, the result below. Pick your line and add the part from the branch.',
      go: async g => {
        await g.click(inPanel('[data-cmd="conflictOp"][data-args*="edit"]'), 'editor di merge'); await g.look(() => $('.mrg-top'), 'due versioni'); await g.wait(3500);
        await g.click(() => $('#mrg .mine [data-mrg]'), 'la tua versione'); await g.look(() => $('#mrg .res'), 'risultato'); await g.wait(800);
        await g.type(() => $('#mrgText'), 'View("Cart", order', ' ?? new Order()');
      } },
    { it: 'Accetti il merge e segni il file come risolto.', en: 'You accept the merge and mark the file as resolved.',
      go: async g => { await g.click(() => $('#mrgOk'), 'accetta'); await g.click(inPanel('.cfl li:not(.cf-g) [data-cmd="conflictOp"][data-args*="resolved"]'), 'risolto'); await g.until(noConflicts('text'), 'conflitto di testo risolto'); } },
    { it: 'Conflitti ad albero: il ramo ha spostato due file che nel frattempo erano cambiati qui. Non c\'è testo da scegliere: controlli i file, poi li segni risolti insieme.', en: 'Tree conflicts: the branch moved two files that had meanwhile changed here. There is no text to choose: check the files, then mark them resolved together.',
      go: async g => { await g.look(inPanel('.cf-sub'), 'conflitti ad albero'); await g.wait(5000); await g.click(inPanel('[data-cmd="resolveTreeConflicts"]'), 'Segna tutti come risolti'); await g.wait(2000); await g.ok(); await g.until(noConflicts('all'), 'conflitti ad albero risolti'); } },
    { it: 'Tutto risolto: controlli e fai commit. Se cambi idea, Annulla merge riporta tutto com\'era prima.', en: 'All resolved: review and commit. If you change your mind, Undo merge puts everything back as it was.',
      go: async g => { g.view('doc'); await g.click(inMain('[data-cmd="mergeClose"]'), 'Chiudi merge'); g.view('dock'); await g.look(inPanel('#mrg .mb'), 'avviso del merge'); } },
  ] },
  { it: 'Azure DevOps', en: 'Azure DevOps', scenes: [
    { it: 'La tua squadra tiene attività e bug in Azure DevOps? Puoi collegarlo dal menu ⋯. È facoltativo e all\'inizio è spento.', en: 'Does your team keep tasks and bugs in Azure DevOps? You can connect it from the ⋯ menu. It is optional and off at first.',
      go: async g => { g.view('dock'); await g.more('Azure DevOps'); await g.look(inPanel('.az-wiz'), 'procedura'); } },
    { it: 'Scegli organizzazione, progetto e accesso. Verifica controlla che tutto funzioni, poi attivi l\'integrazione.', en: 'Choose organization, project and sign-in. Check makes sure everything works, then you turn the integration on.',
      go: async g => { await g.click(inPanel('[data-az-check]'), 'Verifica'); await g.until(() => S.az.wiz && S.az.wiz.canEnable, 'verifica'); await g.look(inPanel('.az-checks'), 'controlli'); await g.wait(1500); await g.click(inPanel('.wiz-f [data-cmd="azOption"]'), 'Attiva'); await g.click(inPanel('.wiz-f [data-cmd="azWizardClose"]'), 'Fatto'); } },
    { it: 'Ora sotto il messaggio cerchi l\'attività a cui stai lavorando: titolo e link entrano nel messaggio.', en: 'Now you search for the task you are working on below the message: its title and link go into the message.',
      go: async g => { await g.look(inPanel('#az-id'), 'casella'); await g.write(inPanel('#az-id'), 'coupon'); await g.click(inPanel('[data-az-pick="482"]'), 'work item'); await g.until(inPanel('.az-chip'), 'collegamento'); await g.look(inPanel('.commit'), 'messaggio'); } },
    { it: 'Scegli anche come deve diventare dopo il commit, per esempio Resolved. L\'AI può scrivere il resto del messaggio.', en: 'You also choose what it becomes after the commit, for example Resolved. AI can write the rest of the message.',
      go: async g => { await g.choose(inPanel('#az-state'), 'Resolved'); await g.click(inPanel('[data-cmd="genAi"]'), 'Genera con AI'); await g.until(() => S.vm.commitMsg.split('\n').length > 3 && !S.vm.aiBusy, 'messaggio'); await g.look(inPanel('.commit'), 'messaggio'); } },
    { it: 'Commit All prende tutte le modifiche. Se trova file nuovi, ti chiede se aggiungerli.', en: 'Commit All takes every change. If it finds new files, it asks whether to add them.',
      go: async g => { const r = S.headRev; await g.click(inPanel('[data-cmd="commit"]'), 'Commit All'); await g.wait(1500); await g.click(inPanel('[data-cmd="commitWarnNo"]'), 'solo i versionati'); await g.until(() => S.headRev > r && !S.vm.loading, 'commit'); } },
    { it: 'L\'attività ora è Resolved e ha il link al commit. La ritrovi anche nella storia.', en: 'The task is now Resolved and linked to the commit. You find it in the history too.',
      go: async g => { await g.click(inPanel('[data-cmd="showLog"]'), 'Show Log'); await g.look(inMain('.wi-b'), 'work item nel log'); } },
  ] },
  { it: 'Dentro il codice', en: 'In your code', scenes: [
    { it: 'Chi ha scritto questa riga? Tasto destro nel codice, "Who Changed This Line".', en: 'Who wrote this line? Right-click in the code, "Who Changed This Line".',
      go: async g => { S.ui.view = 'doc'; S.ui.seOpen = true; render(); await g.click(openOrder, 'file'); await g.until(() => $('#edtext'), 'editor'); const n = select('_inventory = inventory;'); await g.menu(() => g.rclick(() => $('#edtext'), 'riga', n), () => $('#ctxhost [data-act="edBlame"]'), 'Who Changed'); await g.look(() => $('#blame'), 'autore'); } },
    { it: 'Hai cambiato idea su poche righe? Selezionale: "Revert Selected Changes" riporta indietro solo quelle.', en: 'Changed your mind about a few lines? Select them: "Revert Selected Changes" takes back only those.',
      go: async g => { let n = 0; const pick = () => { n = select('public decimal CalculateTotal', '\n        }'); }; pick(); await g.wait(1200); await g.menu(() => { pick(); return g.rclick(() => $('#edtext'), 'righe', n); }, () => $('#ctxhost [data-act="edRevert"]'), 'Revert Selected'); await g.wait(1500); } },
    { it: 'Anche in Esplora soluzioni: tasto destro su un file, una cartella o un progetto, poi SVN.', en: 'In Solution Explorer too: right-click a file, a folder or a project, then SVN.',
      go: async g => { S.ui.view = 'doc'; S.ui.seOpen = true; render(); await g.menu(async () => { await g.rclick(openOrder, 'file'); await g.click(() => $('#ctxhost [data-act="seSub"]'), 'SVN'); }, () => $('#ctxhost [data-act="seOp"][data-arg="log"]'), 'Show Log'); S.ui.seOpen = false; render(); await g.until(inMain('.lr'), 'log'); await g.look(() => $('#docBody'), 'log'); } },
  ] },
  { it: 'Rami e altri strumenti', en: 'Branches and more', scenes: [
    { it: 'Devi interrompere un lavoro a metà? Shelve lo mette da parte e il progetto torna pulito.', en: 'Need to stop halfway through something? Shelve puts your work aside and the project is clean again.',
      go: async g => { g.view('dock'); await g.menu(() => g.rclick(inPanel('.tr[data-key="section:changes"]'), 'sezione'), menuItem('Shelve'), 'Shelve…'); await g.click(inPanel('[data-sh-ok]'), 'Shelve'); await g.until(() => (S.shelves || []).length && !S.vm.loading, 'shelve'); } },
    { it: 'Crei un ramo o un tag scrivendo solo il nome, e se vuoi ci passi subito.', en: 'Create a branch or a tag by typing just a name, and move to it right away if you like.',
      go: async g => { await g.more('SVN Branch/Tag'); await g.until(inPanel('#bt-name'), 'nome'); await g.write(inPanel('#bt-name'), 'feature-gift-card'); await g.click(inPanel('[data-bt-ok]'), 'Crea'); await g.until(() => S.vm.warn, 'avviso'); await g.look(inPanel('.wiz'), 'avviso'); await g.wait(2500); await g.click(inPanel('[data-cmd="switchWarnContinue"]'), 'Continua'); await g.prog(); } },
    { it: 'Per cambiare ramo premi il suo nome in alto. Con centinaia di rami, basta scrivere due lettere.', en: 'To change branch, press its name at the top. With hundreds of branches, just type a couple of letters.',
      go: async g => { await g.click(inPanel('button.branch'), 'nome del ramo'); await g.until(inPanel('.sw-row'), 'elenco dei rami'); await g.write(inPanel('#sw-q'), 'trunk'); await g.click(inPanel('.sw-row[data-sw="trunk"]'), 'trunk'); await g.click(inPanel('[data-sw-ok]'), 'Switch'); await g.click(inPanel('[data-cmd="switchWarnContinue"]'), 'Continua'); await g.prog(); } },
    { it: 'E il lavoro messo da parte? Lo riprendi con Unshelve, esattamente com\'era.', en: 'And the work you put aside? Unshelve brings it back exactly as it was.',
      go: async g => { await g.click(inPanel('[data-shl-toggle]'), 'Shelved'); await g.click(inPanel('.shl-r [data-cmd="unshelve"]'), 'Unshelve', inPanel('.shl-r')); await g.until(rowOf('changes', G_FILES.cart), 'modifiche riprese'); await g.look(inPanel('#list'), 'elenco'); } },
    { it: 'Se SVN resta bloccato, Cleanup rimette a posto la cartella. Le azioni che cancellano file sono separate e chiedono conferma.', en: 'If SVN gets stuck, Cleanup repairs the folder. The actions that delete files are kept apart and ask for confirmation.',
      go: async g => { await g.more('SVN Cleanup'); await g.look(inPanel('.wiz'), 'Cleanup'); await g.wait(4500); await g.click(inPanel('[data-ops-ok]'), 'Cleanup'); await g.prog(); } },
  ] },
];

function guideStop() {
  GUIDE.run++; GUIDE.on = false; GUIDE.paused = false; ringOf = null;
  ['#g-ring', '#g-cur', '#g-shield'].forEach(s => { const e = $(s); if (e) e.remove(); });
  const b = $('#guide'); b.hidden = true; b.innerHTML = '';
}
async function guideStart(from = 0) {
  guideStop(); const run = GUIDE.run; GUIDE.on = true;
  while (mstack.length) mstack[mstack.length - 1].close('chapter');
  document.body.insertAdjacentHTML('beforeend', '<div id="g-shield"></div><div id="g-ring" style="opacity:0"></div><div id="g-cur" aria-hidden="true"><svg viewBox="0 0 24 24" width="26" height="26"><path d="M3 2l7 19 2.6-7.4L20 11z" fill="#fff" stroke="#000" stroke-width="1.5" stroke-linejoin="round"/></svg></div>');
  $('#g-cur').style.transform = `translate(${innerWidth / 2}px,${innerHeight / 2}px)`;
  $('#g-shield').addEventListener('click', guidePause);
  const g = guideTools(run);
  try {
    for (let c = from; c < CHAPTERS.length; c++) {   // ogni capitolo riparte dallo stesso progetto
      const scenes = CHAPTERS[c].scenes; GUIDE.ch = c; ringOf = null;
      const mine = SW_ITEMS.findIndex(x => x[0] === 'branches/feature-gift-card'); if (mine >= 0) SW_ITEMS.splice(mine, 1);   // creato guardando l'ultimo capitolo
      startMode('guide'); openStatus();
      gBar(L(scenes[0].it, scenes[0].en), 0);
      await g.until(() => S.vm.files.length && !S.vm.loading && rowOf('changes', G_FILES.cart)(), 'elenco dei file');
      for (let i = 0; i < scenes.length; i++) {
        const text = L(scenes[i].it, scenes[i].en), t0 = Date.now();
        gBar(text, i / scenes.length); await scenes[i].go(g);
        await gWait(Math.max(1500, Math.max(3000, text.split(/\s+/).length * 290) - (Date.now() - t0)), run);
      }
    }
    guideStop(); GUIDE.on = true;
    gBar(L('Hai visto tutto, senza mai uscire da Visual Studio. Ora prova tu, partendo da qui, o rivedi un capitolo.', 'You have seen it all, without ever leaving Visual Studio. Now try it yourself from here, or replay a chapter.'), 1, true);
  } catch (e) {
    if (e === STOP) return;
    console.error(e); guideStop();   // mai bloccare il visitatore: si torna all'uso libero
  }
}
function guidePause() { if (!$('#g-shield')) return; GUIDE.paused = !GUIDE.paused; gPauseLabel(); }

const base0 = { reset: ACT.reset, lang: ACT.lang };
Object.assign(ACT, {
  guide: a => guideStart(+a || 0), guidePause, guideExit: () => guideStop(),
  reset: () => { guideStop(); base0.reset(); },
  lang: a => { const was = GUIDE.on, ended = was && !$('#g-shield'), hello = mstack.some(m => m.el.querySelector('.hello')); if (hello) mstack[mstack.length - 1].close('lang'); base0.lang(a); if (was && !ended) guideStart(GUIDE.ch); else if (ended) guideStop(); if (hello) welcome(); },
});
document.addEventListener('keydown', e => { if (e.key === 'Escape' && $('#g-shield')) { e.stopImmediatePropagation(); guideStop(); } }, true);

async function welcome() {
  const r = await modal({
    title: L('Benvenuto', 'Welcome'), cancel: 'free',
    body: `<div class="hello"><p>${L('<b>SVN</b> (Subversion) è il sistema con cui molte squadre conservano su un server tutte le versioni dei loro file. <b>SVNAssist</b> lo porta dentro Visual Studio: vedi cosa hai cambiato, lo consegni e ricevi il lavoro degli altri, senza cambiare programma.', '<b>SVN</b> (Subversion) is the system many teams use to keep every version of their files on a server. <b>SVNAssist</b> brings it into Visual Studio: you see what you changed, hand it in and get your colleagues\' work, without switching programs.')}</p><p>${L('La demo va avanti da sola. Guardala tutta o parti dal capitolo che ti interessa:', 'The demo plays by itself. Watch it all, or start from the chapter you care about:')}</p>${gChapters(-1)}</div>`,
    buttons: [{ label: L('▶ Guarda la demo', '▶ Watch the demo'), value: 'guide', primary: true }, { label: L('Provo da solo', 'I\'ll try it myself'), value: 'free' }],
  });
  if (r === 'guide') guideStart();
}
if (location.hash === '#free') $('#btnPanel').hidden = false;
else { startMode('guide'); openStatus(); welcome(); }
