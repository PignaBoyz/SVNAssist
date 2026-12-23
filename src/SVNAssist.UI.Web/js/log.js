'use strict';
/* Vista "Log / History". state: {path, msg, err, loading, canMore, sel, entries:[{rev,author,date,msg,paths:[{a,p,k?}]}], diff,
   filter:{author,text,path,from,to}, files:{kind:'folder'|'compare',title,items:[{a,p}]}|null} */
(function (w) {
  const U = w.SVNUI, esc = U.esc, t = U.t;
  let st = null;
  // Selezione "ottimistica": la riga scelta si evidenzia subito, senza aspettare il backend (svn diff puo' metterci un attimo,
  // e intanto uno snapshot con la selezione vecchia riportava il focus indietro). Con le frecce la richiesta parte dopo una breve pausa,
  // cosi' scorrendo non si lancia un svn diff per ogni riga attraversata.
  let pend = null, pendAt = 0, selTimer = 0, shownSel = null;
  U.logView = (s, p) => (p != null && !s.merge && s.sel !== p ? Object.assign({}, s, { sel: p }) : s);
  // Clic su una revisione: Ctrl/Maiusc+clic su un'altra revisione la confronta con quella selezionata.
  U.logClick = (sel, rev, multi) => multi && sel != null && sel !== rev ? { cmd: 'logCompare', args: { a: sel, b: rev } } : { cmd: 'logSelect', args: { rev } };
  // Tastiera sulla tabella: revisione da selezionare (null = tasto ignorato). Frecce/Home/End spostano, Invio/Spazio confermano la corrente.
  U.logKey = (key, revs, cur) => {
    const i = revs.indexOf(cur); if (i < 0) return null;
    const to = { ArrowDown: i + 1, ArrowUp: i - 1, Home: 0, End: revs.length - 1, Enter: i, ' ': i }[key];
    return to == null ? null : revs[Math.max(0, Math.min(revs.length - 1, to))];
  };
  const fld =(name, label, val, ph, type) => `<label for="lf-${name}">${label}</label><input id="lf-${name}" name="${name}" type="${type || 'text'}" value="${esc(val)}"${ph ? ` placeholder="${esc(ph)}"` : ''} spellcheck="false">`;
  // finche' il merge non e' committato o annullato non e' "0 da unire": le revisioni da unire sono gia' ricalcolate
  const mgState = m => m.interrupted ? t('Merge interrotto: applicate {0} di {1}', m.interrupted.applied, m.interrupted.total) : m.pending ? t('Merge eseguito, da committare') : t('{0} revisioni da unire', m.eligible);
  let onlyAffected = false;   // "Solo percorsi interessati" (come TortoiseSVN): nasconde i percorsi della revisione fuori dalla cartella/file di cui si legge il log
  const inBase = (p, b) => !b || b === '/' || p === b || p.startsWith(b + '/');
  const copyText = txt => {
    const fb = () => { const a = document.createElement('textarea'); a.value = txt; a.style.position = 'fixed'; a.style.opacity = '0'; document.body.appendChild(a); a.select(); try { document.execCommand('copy'); } catch (e) { /* niente appunti */ } a.remove(); };
    try { if (navigator.clipboard && navigator.clipboard.writeText) { navigator.clipboard.writeText(txt).catch(fb); return; } } catch (e) { /* ripiega su execCommand */ }
    fb();
  };
  // menu contestuale di una riga (tasto destro, tasto Menu, Maiusc+F10): azioni sulla revisione; in modalita' merge anche scelta, anteprima e merge di quella revisione
  // Azure DevOps attivo: badge "Bug 81018 · Active" (stato attuale) sulle revisioni che citano work item; clic = apre il work item
  U.wiBadges = list => (list || []).map(w => `<button type="button" class="wi-b" ${U.cmd('azOpen', { id: w.id })} title="${esc(t('Apre il work item in Azure DevOps: {0}', w.title))}">${esc((w.type || '#') + ' ' + w.id)}${w.state ? ` <span class="wi-st">· ${esc(w.state)}</span>` : ''}</button>`).join('');
  U.logRowMenu = (s, rev) => {
    const e = s.entries.find(x => x.rev === rev); if (!e) return [];
    const copy = (txt, what) => () => { copyText(txt); if (U.toast) U.toast(t('Copiato: {0}', what)); };
    const tail = [{ label: t('Copia numero revisione'), run: copy('r' + rev, 'r' + rev) }, { label: t('Copia messaggio'), run: copy(e.msg || '', t('messaggio')), disabled: !e.msg }];
    if (s.merge) {
      const m = s.merge, off = m.busy || m.loading;
      return [{ label: m.selected.includes(rev) ? t('Deseleziona') : t('Seleziona'), cmd: 'mergeToggle', args: { rev }, disabled: off },
        { label: t('Mostra file modificati'), cmd: 'mergeFocus', args: { rev }, hint: t('Elenca i file toccati da questa revisione, senza cambiare la scelta') }, { sep: true },
        { label: t('Anteprima di questa revisione'), cmd: 'mergePreviewRev', args: { rev }, disabled: off, hint: t('Scegli solo questa revisione e simula il merge (svn merge --dry-run)') },
        { label: t('Merge di questa revisione'), cmd: 'mergeRev', args: { rev }, disabled: off || !!m.blocked, hint: t('Scegli solo questa revisione e uniscila (cherry-pick)') }, { sep: true }, ...tail];
    }
    const files = (e.paths || []).filter(p => p.k !== 'dir');
    const items = [{ label: t('Mostra file modificati'), cmd: 'logSelect', args: { rev }, hint: t('Elenco dei file della revisione (svn log -v) e diff') },
      files.length === 1 ? { label: t('Diff con la precedente'), cmd: 'logOpenFile', args: { rev, i: e.paths.indexOf(files[0]) }, hint: t('Apre il diff di r{0} contro la precedente in Visual Studio', rev) }
        : { label: t('Diff con la precedente'), cmd: 'logSelect', args: { rev }, hint: t('Mostra il diff della revisione sotto la tabella') }];
    if (files.length === 1) items.push(U.logFileOpenItem(rev, e.paths.indexOf(files[0])));
    if (s.sel != null && s.sel !== rev) items.push({ label: t('Confronta con r{0}', s.sel), cmd: 'logCompare', args: { a: s.sel, b: rev }, hint: t('Elenca i file cambiati tra le due revisioni') });
    // l'URL del repository non e' noto alla UI (ne' dove si veda nel browser): si copia percorso@revisione, usabile in svn e nel Repository browser
    const repoPaths = files.map(f => f.p + '@' + rev).join('\n');
    if (s.updateScope && !e.depth) {   // revisioni del ramo (non quelle entrate per merge)
      items.push({ sep: true }, { label: t('Update della working copy a r{0}', rev), cmd: 'logUpdateTo', args: { rev, scope: 'wc' }, hint: t('svn update -r: porta tutta la working copy a questa revisione') });
      if (s.updateScope !== 'wc') items.push({ label: s.updateScope === 'file' ? t('Update solo di questo file a r{0}', rev) : t('Update solo di questa cartella a r{0}', rev), cmd: 'logUpdateTo', args: { rev, scope: 'item' }, hint: t('svn update -r solo sull\'elemento di questo log, come in TortoiseSVN') });
    }
    return [...items, { sep: true }, { label: t('Copia percorso nel repository'), run: copy(repoPaths, t('percorso')), disabled: !files.length, hint: t('Copia percorso@revisione dei file della revisione (uno per riga)') }, ...tail];
  };
  U.logFileOpenItem = (rev, i) => ({ label: t('Apri file di questa revisione nell\'editor'), cmd: 'logOpenRevFile', args: { rev, i }, hint: t('Esporta il file com\'era alla revisione r{0} e lo apre in sola lettura in Visual Studio', rev) });
  // menu della riga file (dettaglio della revisione): diff e apertura del file alla revisione
  U.logPathMenu = (rev, i) => [{ label: t('Diff con la precedente'), cmd: 'logOpenFile', args: { rev, i }, hint: t('Apre il diff di r{0} contro la precedente in Visual Studio', rev) }, U.logFileOpenItem(rev, i)];
  // Merge interrotto nel Log: lo stesso blocco di Changes (una volta sola: l'errore non si ripete) + le revisioni gia' applicate "in questo merge"
  const O_pending = (p, m) => U.ops.pendingMergeHTML(p, { extra: U.btn('btn sm', t('Vai a Changes'), 'diff', 'mergeResolve', null, t('Apre Changes, sezione Conflitti, con le azioni per ogni file')) }) +
    `<details class="mapp" open><summary>${esc(t('Applicate in questo merge ({0})', p.applied))}</summary><ul class="mapl">` +
    (m.appliedInfo || p.appliedRevs.map(r => ({ rev: r, author: '', msg: '' }))).map(a => `<li><span class="mtag">${U.icon('check')}${esc(t('applicata in questo merge'))}</span> <b>r${a.rev}</b> <span class="muted">${esc(a.author || '')}</span> ${esc(a.msg || '')}</li>`).join('') +
    (p.applied > (m.appliedInfo || []).length && m.appliedInfo ? `<li class="muted">${esc(t('… e altre {0} revisioni.', p.applied - m.appliedInfo.length))}</li>` : '') + `</ul></details>`;
  let mcur = null;   // revisione col focus nella tabella del merge (roving tabindex): sopravvive ai ridisegni
  let fltOpen = false;   // filtri del Log: chiusi finche' non servono
  U.logHTML = {
    top(s) {
      if (s.merge) return `<div class="mh"><b>${esc(s.merge.title)}</b><span class="muted">· ${mgState(s.merge)}</span><span class="fill"></span>` +
        U.btn('btn sm', t('Chiudi merge'), 'x', 'mergeClose', null, t('Torna al log della working copy')) + `</div>`;
      return `<form class="wc" id="logform"><label for="logp">Working copy</label><input id="logp" type="text" value="${esc(s.path)}" placeholder="${esc(t('C:\\percorso\\della\\working copy'))}" spellcheck="false">` +
        `<button class="btn" type="submit" title="${esc(t('Carica le ultime revisioni (svn log)'))}">${U.icon('refresh')}<span>${t('Carica log')}</span></button>` +
        `</form>` + (s.lineLog ? U.logHTML.line(s) : '') + U.logHTML.opts(s, fltOpen) + (s.lineLog ? '' : U.logHTML.filter(s, fltOpen));   // nella storia delle righe il filtro non vale
    },
    line(s) {
      if (s.lineLog !== 'quick' || s.loading) return '';
      const hint = t('Legge tutta la storia del file: sui file grandi può richiedere minuti (si può annullare).');
      return `<div class="lo">${U.btn('btn sm', t('Mostra tutta la storia'), null, 'logLineFull', null, hint)}<span class="muted small">${esc(hint)}</span></div>`;
    },
    filter(s, open) {
      const f = s.filter || {}, on = !!(f.author || f.text || f.path || f.from || f.to);
      if (!open && !on) return '';
      return `<form class="lf${on ? ' on' : ''}" id="logfilter" role="search" aria-label="${esc(t('Filtra il log'))}">` +
        fld('author', t('Autore'), f.author, 'mrossi') + fld('text', t('Messaggio'), f.text, t('testo nel messaggio')) + fld('path', t('Percorso'), f.path, 'src/Core') +
        fld('from', t('Dal'), f.from, '', 'date') + fld('to', t('al'), f.to, '', 'date') +
        `<button class="btn sm" type="submit" title="${esc(t('Applica i filtri (svn log --search)'))}">${U.icon('check')}<span>${t('Filtra')}</span></button>` +
        (on ? U.btn('btn sm', t('Azzera'), null, 'logFilter', {}, t('Mostra di nuovo tutte le revisioni')) : '') + `</form>`;
    },
    // opzioni di Show Log (come TortoiseSVN): lo stato e' nel backend, il clic invia entrambe le opzioni
    opts(s, open) {
      const f = s.filter || {}, shown = !!(open || f.author || f.text || f.path || f.from || f.to);   // con un filtro attivo il modulo e' in vista
      const o = (n, on, label, tip) => `<label class="lo-c" title="${esc(tip)}"><input type="checkbox" name="${n}"${on ? ' checked' : ''}${s.loading ? ' disabled' : ''}><span>${label}</span></label>`;
      return `<div class="lo" id="logopts" role="group" aria-label="${esc(t('Opzioni del log'))}">` +
        (s.lineLog ? '' : `<button type="button" class="btn sm ghost" data-flt-toggle aria-expanded="${shown}" title="${esc(t('Mostra o nasconde i filtri del log'))}">${U.icon(shown ? 'chev-d' : 'chev-r')}<span>${t('Filtri')}</span></button>`) +
        (s.loading ? `<span class="lo-w" role="status"><span class="spin"></span>${esc(t('Carico…'))}</span>` : '') +
        o('stopOnCopy', !!s.stopOnCopy, t('Ferma alla copia/rinomina'), t('Mostra la storia solo fino alla creazione del ramo (svn log --stop-on-copy); spento segue la storia oltre copie e rinomine')) +
        o('merged', !!s.includeMerged, t('Includi revisioni unite'), t('Mostra sotto ogni merge le revisioni che ha portato (svn log -g)')) +
        `<label class="lo-c lo-t" title="${esc(t('Tema solo di questa finestra (anche in Strumenti > Opzioni > SVNAssist)'))}"><span>${t('Tema')}</span><select id="logtheme">` +
        [['same', t('Come le altre finestre SVNAssist')], ['light', t('Chiaro')], ['dark', t('Scuro')]]
          .map(([v, l]) => `<option value="${v}"${(s.logTheme || 'same') === v ? ' selected' : ''}>${esc(l)}</option>`).join('') + `</select></label></div>`;
    },
    files(s) {
      const f = s.files;
      return `<div class="ld-h"><b>${esc(f.title)}</b> <span class="muted">· ${t('{0} file', f.items.length)}</span> ` +
        (f.kind === 'folder' ? U.btn('btn sm', t('Apri come patch'), null, 'logFilesPatch', null, t('Apre un unico file .diff con tutte le modifiche')) : '') +
        U.btn('btn sm', t('Chiudi'), null, 'logFilesClose', null, t('Torna al dettaglio della revisione')) +
        (f.items.length ? `<ul class="paths">${f.items.map((p, i) => U.logHTML.pathRow(p, 'logFileOpen', { i })).join('')}</ul>` : `<p class="muted">${t('Nessun file da mostrare.')}</p>`) + `</div>`;
    },
    // riga di un file: clic = diff a due pannelli nell'editor di Visual Studio (le cartelle non si aprono)
    pathRow(p, cmd, args) {
      const st = `<span class="st ${U.stClass(p.a)}" title="${esc(U.statusName(p.a))}">${esc(p.a)}</span><span class="sn">${esc(U.statusName(p.a))}</span>`;
      return p.k === 'dir' ? `<li>${st}<span class="muted pt" title="${esc(t('Cartella'))}">${esc(p.p)}</span></li>`
        : `<li>${st}<button type="button" class="pl pt" ${U.cmd(cmd, args)} title="${esc(t('Apri il diff in Visual Studio'))}">${esc(p.p)}</button></li>`;
    },
    // tabella (ARIA grid): intestazioni fisse e ridimensionabili, una riga per revisione, "Carica altre" in fondo
    list(s) {
      if (s.merge && !s.entries.length) return s.merge.pending ? `<div class="empty-state"><b>${t('Merge eseguito, da committare')}</b><span class="muted">${t('Le modifiche sono nella working copy: committale o annulla il merge in Changes.')}</span></div>`
        : `<div class="empty-state"><b>${s.merge.loading ? t('Lettura delle revisioni da unire…') : t('Nessuna revisione da unire')}</b><span class="muted">${s.merge.loading ? '' : t('Il ramo scelto non ha modifiche che la working copy non abbia già.')}</span></div>`;
      if (!s.entries.length && s.loading) return `<div class="empty-state ld-wait" aria-busy="true"><span class="spin big"></span><b>${esc(s.msg || t('Caricamento…'))}</b><span class="muted">${t('Tempo trascorso')}: <span id="lel">0 s</span> · ${t('su file con molta storia può richiedere qualche minuto')}</span><div class="ld-bar" aria-hidden="true"></div>${U.btn('btn', t('Annulla ricerca'), null, 'logCancelLine', null, t('Interrompe la ricerca in corso'))}</div>`;
      if (!s.entries.length) return `<div class="empty-state"><b>${t('Nessuna revisione caricata')}</b><span class="muted">${t('Inserisci il percorso e premi Carica log.')}</span></div>`;
      const h = (c, label) => `<span role="columnheader">${label}<i class="rz" data-c="${c}" aria-hidden="true"></i></span>`;
      const remain = new Set(s.merge && s.merge.interrupted ? s.merge.interrupted.remainingRevs : []);
      const picked = s.merge ? new Set(s.merge.selected) : null, cur = s.merge ? (s.entries.some(e => e.rev === mcur) ? mcur : s.entries[0].rev) : (s.sel == null ? s.entries[0].rev : s.sel);
      return `<div class="lh" role="row">${h(1, t('Rev.'))}${h(2, t('Autore'))}${h(3, t('Data'))}<span role="columnheader">${t('Messaggio')}</span></div>` +
        s.entries.map(e => { const on = picked ? picked.has(e.rev) : s.sel === e.rev; const d = e.depth ? Math.min(e.depth, 3) : 0; const here = !d && s.current === e.rev; return `<div class="lr${on ? ' sel' : ''}${here ? ' cur' : ''}${d ? ' mg d' + d : ''}${e.reverse ? ' rvm' : ''}${remain.has(e.rev) ? ' mrem' : ''}" role="row" aria-selected="${on}"${d ? ` aria-level="${d + 1}"` : ''} tabindex="${cur === e.rev ? 0 : -1}" data-rev="${e.rev}">` +
          `<b class="rv" role="gridcell">${picked ? `<span class="ck${on ? ' on' : ''}" aria-hidden="true">${on ? U.icon('check') : ''}</span>` : ''}${d ? `<i class="mgi" title="${esc(t('Entrata per merge'))}" aria-hidden="true">↳</i>` : ''}r${e.rev}</b><span class="au" role="gridcell" title="${esc(e.author)}">${esc(e.author)}</span><span class="dtm muted" role="gridcell">${U.fmtDate(e.date)}</span><span class="m" role="gridcell" title="${esc(e.msg)}">${U.wiBadges(e.wi)}${e.reverse ? `<em class="rvt">${esc(t('merge inverso'))}</em> ` : ''}${esc((e.msg || '').split('\n')[0])}</span></div>`; }).join('') +
        (s.canMore ? `<div class="lmore">${U.btn('btn', t('Carica altre 50'), null, 'logMore', null, t('Carica altre 50 revisioni più vecchie'))}</div>` : '');
    },
    // riga di un file dell'anteprima/merge (azione + percorso, senza diff: il merge non e' ancora committato)
    mergeRow(p) { return `<li><span class="st ${U.stClass(p.a)}" title="${esc(U.statusName(p.a))}">${esc(p.a)}</span><span class="sn">${esc(U.statusName(p.a))}</span><span class="pt">${esc(p.p)}</span></li>`; },
    mergeResult(r) {
      const c = r.counts;
      return `<div class="mres"><b>${r.mode === 'preview' ? t('Anteprima del merge di {0}', r.revs) : t('Merge di {0} eseguito', r.revs)}</b> ` +
        `<span class="muted">· ${t('{0} aggiornati · {1} aggiunti · {2} eliminati · {3} uniti · {4} in conflitto', c.updated, c.added, c.deleted, c.merged, c.conflicted)}</span>` +
        `<p class="muted">${r.mode === 'preview' ? t("L'anteprima non prevede sempre i conflitti ad albero e di proprietà: possono comparire solo con il merge vero.") : t('Le modifiche sono nella working copy, non ancora committate: rivedile in Changes (i conflitti compaiono lì).')}</p>` +
        (r.skipped ? `<p class="muted">${t('{0} percorsi saltati da svn.', r.skipped)}</p>` : '') +
        (r.mode === 'merge' && r.counts.conflicted ? `<div class="mb warn" role="alert">${U.icon('warn')}<span>${t('{0} in conflitto: vanno risolti prima di committare.', r.counts.conflicted)}</span><span class="fill"></span>${U.btn('btn sm primary', t('Risolvi i conflitti'), 'diff', 'mergeResolve', null, t('Apre Changes, sezione Conflitti, con le azioni per ogni file'))}</div>` : '') +
        (r.byRev ? U.logHTML.mergeByRev(r) + `<details class="mdr"><summary>${t('Esito complessivo del dry-run ({0} file)', r.items.length)}</summary><ul class="paths">${r.items.map(U.logHTML.mergeRow).join('')}</ul></details>`
          : r.items.length ? `<div class="pth">${t('Azione')} / ${t('Percorso')} · ${t('{0} file', r.items.length)}</div><ul class="paths">${r.items.map(U.logHTML.mergeRow).join('')}</ul>` : `<p class="muted">${t('Nessun file da mostrare.')}</p>`) + `</div>`;
    },
    // riga di un file del merge: azione, percorso (clic = diff in Visual Studio), in quante delle revisioni scelte compare, conflitto previsto
    mergeFileRow(p, rev) {
      const st = `<span class="st ${U.stClass(p.a)}" title="${esc(U.statusName(p.a))}">${esc(p.a)}</span><span class="sn">${esc(U.statusName(p.a))}</span>`;
      const cf = p.c ? `<span class="st st-C" title="${esc(t('Il dry-run prevede un conflitto su questo file'))}">C</span>` : '';
      const n = p.n > 1 ? `<span class="muted fcnt" title="${esc(t('Toccato da {0} revisioni scelte', p.n))}">×${p.n}</span>` : '';
      if (p.k === 'dir') return `<li>${st}<span class="muted pt" title="${esc(t('Cartella'))}">${esc(p.p)}</span>${n}</li>`;
      return `<li>${st}<button type="button" class="pl pt" ${U.cmd('mergeFileOpen', rev ? { p: p.p, rev } : { p: p.p })} title="${esc(rev || !(p.n > 1) ? t('Apri il diff in Visual Studio') : t('Apri il diff: prima della prima revisione scelta che lo tocca e dopo l\'ultima'))}">${esc(p.p)}</button>${cf}${n}</li>`;
    },
    // file coinvolti dalla scelta (unione, effetto netto) o da una revisione del menu contestuale; lettura asincrona
    mergeFiles(f) {
      if (!f) return '';
      const head = `<div class="pth">${f.focus ? t('File della revisione {0}', f.subject) : t('File coinvolti da {0}', f.subject)}${f.loading ? '' : ' · ' + t('{0} file', f.files)} ` +
        (f.focus ? U.btn('btn sm', t('Torna alla scelta'), null, 'mergeFocus', { rev: 0 }, t('Mostra i file di tutte le revisioni scelte')) : '') + `</div>`;
      if (f.loading) return `<div class="mf" aria-busy="true">${head}<p class="muted">${t('Lettura dei file delle revisioni…')}</p></div>`;
      return `<div class="mf">${head}${f.error ? `<div class="rp-err" role="alert">${U.icon('x')}<span>${esc(f.error)}</span></div>` : ''}` +
        (f.items.length ? `<ul class="paths">${f.items.map(p => U.logHTML.mergeFileRow(p, null)).join('')}</ul>` + (f.more ? `<p class="muted">${t('… e altre {0} voci non elencate.', f.more)}</p>` : '')
          : `<p class="muted">${t('Nessun file da mostrare.')}</p>`) + `</div>`;
    },
    // anteprima raggruppata per revisione (file di ogni revisione da svn log -v; i conflitti dal dry-run complessivo)
    mergeByRev(r) {
      return r.byRev.map(g => `<div class="mrv"><div class="pth"><b>r${g.rev}</b> <span class="muted">${esc(g.author)} · ${esc(g.msg)}</span>${g.conflicts ? ` <span class="warn-t">${t('{0} possibili conflitti', g.conflicts)}</span>` : ''}</div>` +
        (g.files.length ? `<ul class="paths">${g.files.map(p => U.logHTML.mergeFileRow(p, g.rev)).join('')}</ul>` : `<p class="muted">${t('Nessun file da mostrare.')}</p>`) +
        (g.more ? `<p class="muted">${t('… e altre {0} voci non elencate.', g.more)}</p>` : '') + `</div>`).join('') +
        (r.byRevMore ? `<p class="muted">${t('… e altre {0} revisioni non elencate.', r.byRevMore)}</p>` : '');
    },
    mergePanel(s) {
      const m = s.merge, n = m.selected.length, intr = m.interrupted, off = m.busy || m.loading || !m.eligible || intr ? 'disabled' : '';
      return `<div class="ld-h mp"><div class="mp-top"><div class="mp-info"><b>${esc(m.title)}</b> <span class="muted">· ${mgState(m)}${n && !m.pending ? ' · ' + t('{0} scelte', n) : ''}</span>` +
        `<p class="muted small">${t('Clic su una revisione per sceglierla (cherry-pick). Senza scelta, Anteprima e Merge tutto valgono per tutte le revisioni da unire.')}</p></div>` +
        `<div class="mact">` +
        `<label class="lo-c lo-t" title="${esc(t('Fermati al primo: ti fermi sulla revisione in conflitto, risolvi e premi Continua merge. Applica tutto: unisce tutte le revisioni e i conflitti restano da risolvere alla fine.'))}"><span>${t('Conflitti')}</span><select id="mgconf" ${m.busy || intr ? 'disabled' : ''}>` +
        [['stop', t('Fermati al primo')], ['all', t('Applica tutto, risolvi alla fine')]].map(([v, l]) => `<option value="${v}"${(m.keepGoing ? 'all' : 'stop') === v ? ' selected' : ''}>${l}</option>`).join('') + `</select></label>` +
        U.btn('btn', t('Anteprima'), 'refresh', 'mergePreview', null, n ? t('Simula il merge delle {0} revisioni scelte (svn merge --dry-run)', n) : t('Simula il merge di tutte le revisioni da unire (svn merge --dry-run)'), off) +
        U.btn('btn primary', t('Merge tutto'), 'branch', 'mergeAll', null, t('Unisce tutte le revisioni da unire nella working copy (svn merge); non committa'), off) +
        U.btn('btn', t('Merge selezionate ({0})', n), 'branch', 'mergeSelected', null, t('Cherry-pick: unisce solo le revisioni scelte (svn merge -c)'), n ? off : 'disabled') +
        (n ? U.btn('btn ghost', t('Deseleziona'), null, 'mergeClear', null, t('Toglie la scelta a tutte le revisioni'), m.busy ? 'disabled' : '') : '') + `</div></div>` +
        (intr ? O_pending(intr, m) : '') +
        (m.blocked && !intr ? `<div class="mb warn" role="alert">${U.icon('warn')}<span>${esc(m.blocked)}</span><span class="fill"></span>` +
          U.btn('btn sm primary', t('SVN Revert di tutto…'), 'undo', 'mergeRevertAll', null, t('Annulla tutte le modifiche locali (conferma con l’elenco dei file; i non versionati non si toccano), poi il merge si può rifare'), m.busy ? 'disabled' : '') +
          U.btn('btn sm', t('Vai a Changes'), 'diff', 'mergeResolve', null, t('Apre Changes per committare o rivedere le modifiche locali')) + `</div>` : '') +
        (m.dirty && !m.blocked && !m.pending && !intr ? `<div class="mb info" role="note">${U.icon('warn')}<span>${t('Hai {0} elementi con modifiche non committate: puoi unire lo stesso. Prima del merge ti chiedo conferma (con i file in comune, a rischio di conflitto) e salvo una copia di sicurezza; "Annulla merge" le ripristina.', m.dirty)}</span></div>` : '') +
        (m.error ? `<div class="rp-err" role="alert">${U.icon('x')}<span>${esc(m.error)}</span>${m.needsUpdate ? '<span class="fill"></span>' + U.btn('btn sm primary', t('SVN Update ora'), 'refresh', 'mergeUpdate', null, t('Aggiorna la working copy (svn update) e ricalcola le revisioni da unire'), m.busy ? 'disabled' : '') : ''}</div>` : '') + `</div>` +
        U.logHTML.mergeFiles(m.files) + (m.result ? U.logHTML.mergeResult(m.result) : '');
    },
    detail(s) {
      if (s.merge) return U.logHTML.mergePanel(s);
      if (s.files) return U.logHTML.files(s);
      const e = s.entries.find(x => x.rev === s.sel);
      if (!e) return `<div class="empty-state"><span class="muted">${t("Seleziona una revisione per vederne le modifiche. Ctrl+clic su un'altra revisione per confrontarle.")}</span></div>`;
      const all = e.paths.map((p, i) => ({ p, i })), rows = onlyAffected ? all.filter(x => inBase(x.p.p, s.base)) : all;
      const cnt = ['A', 'M', 'D', 'R'].map(a => [a, rows.filter(x => x.p.a === a && x.p.k !== 'dir').length]).filter(x => x[1]).map(([a, n]) => `${n} ${esc(U.statusName(a))}`).join(' · ');
      const opt = s.base && s.base !== '/' ? `<label class="lo-c" title="${esc(t('Nasconde i percorsi della revisione fuori da {0} (come TortoiseSVN: Only affected paths)', s.base))}"><input type="checkbox" id="lonly"${onlyAffected ? ' checked' : ''}><span>${t('Solo percorsi interessati')}</span></label>` : '';
      return `<div class="ld-h"><b>r${e.rev}</b> · ${esc(e.author)} · <span class="muted">${U.fmtDate(e.date)}</span>${e.wi && e.wi.length ? `<div class="wi-d">${e.wi.map(w => `${U.wiBadges([w])}<span>${esc(w.title)}</span>`).join('<br>')}</div>` : ''}<p class="lmsg">${esc(e.msg)}</p>` +
        `<div class="ld-ph"><button type="button" class="btn sm ldet-btn" data-ldet-max title="${esc(t('Apre il diff a tutto schermo; Esc o di nuovo il pulsante per chiudere'))}">${U.icon('diff')}<span class="ldm-o">${t('Diff a tutto schermo')}</span><span class="ldm-c">${t('Chiudi diff')}</span></button><div class="pth">${t('Percorsi modificati')} · ${t('{0} file', rows.length)}${cnt ? ' · ' + cnt : ''}${onlyAffected && rows.length < all.length ? ' · ' + t('{0} nascosti', all.length - rows.length) : ''}</div>${opt}</div>` +
        `<ul class="paths">${rows.map(x => U.logHTML.pathRow(x.p, 'logOpenFile', { rev: e.rev, i: x.i })).join('')}</ul></div>` + `<div class="ld-d">${U.diffHTML(s.diff)}</div>`;
    },
  };
  let loadStart = 0, loadTimer = 0;
  function tickLoad(root) {   // secondi trascorsi mentre carica: si capisce che sta lavorando e da quanto
    if (st.loading) {
      if (!loadStart) loadStart = Date.now();
      if (!loadTimer) loadTimer = setInterval(() => { const e = root.querySelector('#lel'); if (e) { const n = Math.floor((Date.now() - loadStart) / 1000); e.textContent = n >= 60 ? Math.floor(n / 60) + ' min ' + (n % 60) + ' s' : n + ' s'; } }, 1000);
    } else { loadStart = 0; if (loadTimer) { clearInterval(loadTimer); loadTimer = 0; } }
  }
  function render(root) {
    tickLoad(root);
    root.classList.toggle('loading', !!st.loading);
    root.querySelector('#llist').classList.toggle('mrg', !!st.merge);
    root.querySelector('#llist').setAttribute('aria-multiselectable', !!st.merge);
    U.setHTML(root.querySelector('#ltop'), U.logHTML.top(st));
    if (pend != null && (st.sel === pend || Date.now() - pendAt > 8000)) pend = null;
    const list = root.querySelector('#llist'), had = list.contains(document.activeElement), top = list.scrollTop;
    if (U.setHTML(list, U.logHTML.list(U.logView(st, pend)))) { list.scrollTop = top; if (had) { const f = list.querySelector('[tabindex="0"]'); if (f) f.focus(); } }
    const det = root.querySelector('#ldet');
    U.setHTML(det, U.logHTML.detail(st));
    if (st.sel !== shownSel) { shownSel = st.sel; det.scrollTop = 0; }   // revisione nuova: il dettaglio riparte dall'alto, non a meta' del diff precedente
    root.querySelector('.app').inert = U.ops.render(root.querySelector('#ops'), st, 'log');
    const m = root.querySelector('#lmsg'); m.textContent = st.msg || ''; m.className = 'foot msg' + (st.err ? ' err' : '');
  }
  U.views.log = {
    mount(root) {
      root.innerHTML = `<div class="app log"><div class="prog" aria-hidden="true"></div><div id="ltop"></div><div class="lbody"><div class="llist" id="llist" role="grid" aria-label="${esc(t('Revisioni'))}"></div><div class="ldet" id="ldet"></div></div><footer class="foot" id="lmsg" role="status"></footer></div><div id="ops"></div>`;
      root.addEventListener('submit', e => {
        if (e.target.id === 'logform') { e.preventDefault(); U.bridge.send('logLoad', { path: e.target.querySelector('input').value }); }
        else if (e.target.id === 'logfilter') { e.preventDefault(); const a = {}; for (const i of e.target.querySelectorAll('input')) a[i.name] = i.value; U.bridge.send('logFilter', a); }
      });
      root.addEventListener('change', e => {
        if (e.target.id === 'lonly') { onlyAffected = e.target.checked; if (st) render(root); return; }
        if (e.target.id === 'mgconf') { U.bridge.send('mergeOnConflict', { mode: e.target.value }); return; }
        if (e.target.id === 'logtheme') { U.bridge.send('setLogTheme', { mode: e.target.value }); return; }
        if (!e.target.closest('#logopts')) return;
        const v = n => e.target.closest('#logopts').querySelector(`[name=${n}]`).checked;
        U.bridge.send('logOptions', { stopOnCopy: v('stopOnCopy'), merged: v('merged') });
      });
      root.addEventListener('click', e => { if (!e.target.closest('[data-flt-toggle]')) return; fltOpen = !fltOpen; if (st) render(root); const f = root.querySelector(fltOpen ? '#lf-author' : '[data-flt-toggle]'); if (f) f.focus(); });
      U.ops.wire(root.querySelector('#ops'), () => st);
      root.querySelector('#ldet').addEventListener('contextmenu', e => {
        const b = e.target.closest('.pl[data-cmd="logOpenFile"]'); if (!b) return;
        const a = JSON.parse(b.dataset.args); e.preventDefault(); U.menu.open(e.clientX, e.clientY, U.logPathMenu(a.rev, a.i), b);
      });
      root.addEventListener('click', e => { if (e.target.closest('[data-ldet-max]')) root.querySelector('.app').classList.toggle('ldet-max'); });
      root.addEventListener('keydown', e => { const a = root.querySelector('.app'); if (e.key === 'Escape' && a && a.classList.contains('ldet-max')) { e.preventDefault(); a.classList.remove('ldet-max'); } });
      const list = root.querySelector('#llist');
      const pick = (rev, delay) => {   // evidenzia subito la riga, poi chiede il diff (subito o dopo una pausa)
        pend = rev; pendAt = Date.now(); clearTimeout(selTimer);
        for (const r of list.querySelectorAll('.lr')) { const on = +r.dataset.rev === rev; r.classList.toggle('sel', on); r.setAttribute('aria-selected', on); r.tabIndex = on ? 0 : -1; }
        if (delay) selTimer = setTimeout(() => U.bridge.send('logSelect', { rev }), delay); else U.bridge.send('logSelect', { rev });
      };
      list.addEventListener('click', e => { if (e.target.closest('.wi-b')) return; const r = e.target.closest('.lr'); if (r && st && st.merge) { mcur = +r.dataset.rev; U.bridge.send('mergeToggle', { rev: mcur }); } else if (r) { const c = U.logClick(st && st.sel, +r.dataset.rev, e.ctrlKey || e.shiftKey || e.metaKey); if (c.cmd === 'logSelect') pick(c.args.rev, 0); else U.bridge.send(c.cmd, c.args); } });
      list.addEventListener('contextmenu', e => { const r = e.target.closest('.lr'); if (!r || !st) return; e.preventDefault(); U.menu.open(e.clientX, e.clientY, U.logRowMenu(st, +r.dataset.rev), r); });
      list.addEventListener('pointerdown', e => {   // trascina il bordo dell'intestazione per cambiare la larghezza della colonna
        const g = e.target.closest('.rz'); if (!g) return; e.preventDefault(); e.stopPropagation();
        const cell = g.parentElement, x0 = e.clientX, w0 = cell.getBoundingClientRect().width;
        const mv = ev => list.style.setProperty('--c' + g.dataset.c, Math.max(40, Math.round(w0 + ev.clientX - x0)) + 'px');
        const up = () => { document.removeEventListener('pointermove', mv); document.removeEventListener('pointerup', up); };
        document.addEventListener('pointermove', mv); document.addEventListener('pointerup', up);
      });
      list.addEventListener('keydown', e => {
        const rs = [...list.querySelectorAll('.lr')], i = rs.indexOf(document.activeElement); if (i < 0) return;
        if (e.key === 'ContextMenu' || (e.key === 'F10' && e.shiftKey)) { e.preventDefault(); const b = rs[i].getBoundingClientRect(); U.menu.open(b.left + 24, b.bottom, U.logRowMenu(st, +rs[i].dataset.rev), rs[i]); return; }
        const rev = U.logKey(e.key, rs.map(r => +r.dataset.rev), +rs[i].dataset.rev); if (rev == null) return;
        e.preventDefault();
        if (st && st.merge) {   // nel merge le frecce spostano il focus, Spazio/Invio scelgono o tolgono la revisione
          mcur = rev; if (e.key === 'Enter' || e.key === ' ') U.bridge.send('mergeToggle', { rev }); else { rs.forEach(r => r.tabIndex = +r.dataset.rev === rev ? 0 : -1); }
          rs.find(r => +r.dataset.rev === rev).focus(); return;
        }
        pick(rev, e.key === 'Enter' || e.key === ' ' ? 0 : 150); rs.find(r => +r.dataset.rev === rev).focus();
      });
    },
    update(root, state) { st = state; render(root); },
    relang(root) { const l = root.querySelector('#llist'); if (l) l.setAttribute('aria-label', t('Revisioni')); },
  };
})(window);
