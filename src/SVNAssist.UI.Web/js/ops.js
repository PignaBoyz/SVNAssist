'use strict';
/* Finestre modali delle operazioni lunghe, condivise da Changes e Log: avanzamento (switch, merge, update, cleanup) con le righe
   di notifica di svn in streaming, avviso di switch su working copy sporca, opzioni del Cleanup (come TortoiseSVN).
   state.progress / state.switchWarn / state.cleanup: docs/ui-protocol.md. Le opzioni spuntate restano nella UI fino a "cleanupOk". */
(function (w) {
  const U = w.SVNUI, esc = U.esc, t = U.t;
  const O = U.ops = {};
  const DEF = { status: true, vacuum: false, externals: false, unversioned: false, ignored: false, revert: false, confirmed: false };
  let opt = { ...DEF };
  const DANGER = ['unversioned', 'ignored', 'revert'];
  const destructive = () => DANGER.some(k => opt[k]);
  const runsCleanup = () => opt.status || opt.vacuum || opt.externals || opt.unversioned || opt.ignored;
  O.cleanupValid = () => (runsCleanup() || opt.revert) && (!destructive() || opt.confirmed);
  O.cleanupOpts = () => ({ ...opt, confirmed: destructive() && opt.confirmed });
  O.resetCleanup = () => { opt = { ...DEF }; };
  O.toggle = k => { if (k in opt) { opt[k] = !opt[k]; if (!destructive()) opt.confirmed = false; } };

  const kcls = k => 'st-' + (k === 'G' || k === 'U' ? 'M' : k);
  O.lineHTML = l => `<li class="ol ${l.k === 'C' ? 'c' : l.k === 'i' ? 'i' : ''}"><span class="st ${l.k === 'i' ? '' : kcls(l.k)}">${l.k === 'i' ? '' : esc(l.k)}</span><span class="pt">${esc(l.t)}</span></li>`;

  // Merge a passaggi: "Applico r14041 (3 di 7)" oppure, per un gruppo applicato in un colpo, "Applico r14041-r14060 (3-22 di 420)"
  O.stepText = s => s.first === s.last ? t('Applico {0} ({1} di {2})', s.label, s.first, s.total) : t('Applico {0} ({1}-{2} di {3})', s.label, s.first, s.last, s.total);
  const cancelHint = op => op === 'merge' ? t('Si ferma al termine del passaggio in corso: le revisioni già applicate restano e il merge si può continuare')
    : op === 'commit' ? t('Ferma svn: il commit potrebbe essere già arrivato sul server')
    : op === 'copy' ? t('Ferma svn: la copia potrebbe essere già sul server')
    : op === 'check' ? t('Ferma svn: la working copy non viene modificata') : t('Ferma svn: la working copy può restare a metà');
  const parts = p => {
    const step = p.running && p.step ? p.step : null;
    const done = !p.running, det = !done && (step ? step.total > 0 : p.total > 0); // totale stimato da svn diff --summarize: barra vera (<progress>, niente style inline per la CSP)
    const idle = !done && !det && !p.processed;   // svn non ha ancora scritto nulla (legge la storia dal server): niente "0 elementi", testo onesto
    const counts = idle ? '' : `<span class="muted">${step ? t('{0} di {1} revisioni applicate', step.done, step.total) : det ? t('{0} di circa {1} elementi', p.processed, p.total) : t('{0} elementi elaborati', p.processed)}</span>` + (p.conflicts ? ` <span class="chip fail">${U.icon('warn')}${t('{0} in conflitto', p.conflicts)}</span>` : '');
    const items = p.lines.length ? `${p.omitted ? `<li class="ol i"><span class="st"></span><span class="pt muted">${esc(t('… altre righe precedenti non mostrate'))}</span></li>` : ''}${p.lines.map(O.lineHTML).join('')}` : '';
    const lines = items ? `<ul class="olines" id="ops-lines" tabindex="0" aria-label="${esc(t('Righe di notifica di svn'))}">${items}</ul>`
      : `<div class="olines empty muted">${esc(done ? t('Nessun output da svn') : ['commit', 'copy', 'check'].includes(p.op) ? t('svn è al lavoro e non ha ancora scritto nulla. La barra in movimento indica che l\'operazione è in corso.') : t('svn sta preparando l\'operazione (legge la storia dal server) e non ha ancora scritto nulla: le righe compaiono man mano. La barra in movimento indica che è al lavoro.'))}</div>`;
    const phase = esc(done ? (p.cancelled ? t('Operazione annullata') : p.ok ? t('Completato') : t('Operazione non riuscita')) : step ? O.stepText(step) : p.phase);
    const value = step ? Math.min(step.done, step.total) : Math.min(p.processed, p.total);
    return { step, done, det, phase, counts, items, lines, value };
  };
  // shell = solo l'ossatura (senza fase, contatori, righe e valore): finche' non cambia, O.render aggiorna solo quelle parti.
  O.progressHTML = (p, shell) => {
    const x = parts(p), { step, done, det } = x;
    const v = k => shell ? '' : x[k];
    const bar = det ? (step ? `<progress class="obar det" max="${step.total}" value="${v('value')}" aria-label="${esc(p.title)}"></progress>`
      : `<progress class="obar det" max="${p.total}" value="${v('value')}" aria-label="${esc(p.title)}"></progress>`)
      : `<div class="obar${done ? (p.ok ? ' ok' : ' err') : ''}" role="progressbar" aria-label="${esc(p.title)}"${done ? ' aria-valuenow="100" aria-valuemin="0" aria-valuemax="100"' : ''}><i></i></div>`;
    const summary = done ? `<div class="${p.cancelled ? 'rp-err warnb' : p.ok ? (p.conflicts || p.warnings ? 'rp-err warnb' : 'osum ok') : 'rp-err'}" role="alert">${U.icon(p.ok && !p.conflicts && !p.warnings ? 'check' : p.ok || p.cancelled ? 'warn' : 'x')}<span>${esc(p.summary)}</span></div>` : '';
    return `<div class="wiz-scrim"><div class="wiz ops" role="dialog" aria-modal="true" aria-labelledby="ops-t"><div class="wiz-h"><h3 id="ops-t" tabindex="-1">${esc(p.title)}</h3></div>` +
      `<div class="wiz-b"><div class="ophase">${done ? '' : '<span class="spin" aria-hidden="true"></span>'}<b id="ops-phase">${v('phase')}</b><span class="fill"></span><span id="ops-count">${v('counts')}</span></div>${bar}<div id="ops-out">${v('lines')}</div>${summary}</div>` +
      `<div class="wiz-f"><span class="muted">${done ? '' : esc(t('Operazione in corso: la finestra si sblocca da sola al termine.'))}</span><span class="fill"></span>` +
      (p.cancellable ? U.btn('btn', p.cancelling ? t('Annullamento…') : t('Annulla'), 'x', 'opCancel', null, cancelHint(p.op), p.cancelling ? 'disabled' : '') : '') +
      (done ? (p.actions || []).map(a => U.btn('btn', a.label, null, a.cmd, a.cmd === 'progressClose' ? { conflicts: false } : null)).join('') : '') +
      (done && p.conflicts ? U.btn('btn', t('Apri i conflitti'), 'diff', 'progressClose', { conflicts: true }, t('Chiude e porta in primo piano Changes, sezione Conflitti')) : '') +
      (done && !(p.actions || []).some(a => a.cmd === 'progressClose') ? U.btn('btn primary', t('Chiudi'), null, 'progressClose', { conflicts: false }, t('Chiude la finestra')) : '') + `</div></div></div>`;
  };

  // Merge interrotto (conflitto, "Annulla", errore, VS chiuso): cosa e' applicato, cosa manca, passi numerati e pulsanti. Condiviso da banner (Changes) e pannello (Log).
  // p = state.merge.pending / state.merge.interrupted (PendingMergeDto); opts.extra = pulsanti in piu'.
  O.pendingMergeHTML = (p, opts) => {
    opts = opts || {};
    const off = p.busy ? 'disabled' : '';
    const cont = U.btn('btn sm primary', t('Continua merge'), 'branch', 'mergeContinue', null, p.canContinue ? t('Applica solo le {0} revisioni rimaste', p.remaining) : (p.whyNot || t('Non disponibile')), p.canContinue ? off : 'disabled');
    return `<div class="mb warn mb-pend" role="status" data-pending-merge>${U.icon('warn')}<div class="mb-body"><b>${esc(t('Merge interrotto'))}</b> <span class="muted">· ${esc(p.source)}</span>` +
      `<p class="mb-l">${esc(p.appliedText)}</p><p class="mb-l">${esc(p.remainingText)}</p>` +
      (p.warning ? `<p class="mb-l mb-warn">${esc(p.warning)}</p>` : '') +
      (p.incompatible ? '' : `<ol class="mb-steps">${p.steps.map(x => `<li>${esc(x)}</li>`).join('')}</ol>`) +
      (!p.canContinue && p.whyNot ? `<p class="mb-l mb-why" role="note">${esc(p.whyNot)}</p>` : '') +
      `<p class="mb-l muted">${esc(p.alternative)}</p></div><div class="mb-act">${p.incompatible ? '' : cont}` +
      U.btn('btn sm', t('Annulla merge'), 'undo', 'mergeUndo', null, t("Annulla il merge: ripristina la working copy com'era (svn revert)"), off) +
      (p.incompatible ? U.btn('btn sm', t('Scarta stato'), 'x', 'mergeDiscard', null, t('Toglie lo stato del merge interrotto: le modifiche applicate restano nella working copy, "Continua merge" non è più disponibile'), off) : '') +
      (opts.extra || '') + `</div></div>`;
  };

  // Operazione avviata dall'altra vista: solo una striscia sottile non bloccante col rimando (la finestra completa sta dove e' partita).
  O.stripHTML = (p, view) => {
    const where = view === 'log' ? t('Changes') : t('Log'), done = !p.running;
    const txt = done ? p.summary || t('Completato') : t('{0}: in corso nella scheda {1}…', p.title, where);
    return `<div class="ops-strip${done && !p.ok ? ' err' : ''}" role="status">${done ? U.icon(p.ok ? 'check' : 'warn') : '<span class="spin" aria-hidden="true"></span>'}<span class="ops-strip-t" title="${esc(txt)}">${esc(txt)}</span>` +
      U.btn('btn sm', t('Vai alla scheda {0}', where), null, view === 'log' ? 'mergeResolve' : 'progressGoto', null, t('Porta in primo piano la scheda dove si vede l\'avanzamento completo')) + `</div>`;
  };

  O.warnHTML = s => {
    const c = s.counts, chip = (n, label, cls) => n ? `<span class="chip ${cls || ''}"><b>${n}</b> ${esc(label)}</span>` : '';
    const clean = !s.total;
    return `<div class="wiz-scrim"><div class="wiz" role="dialog" aria-modal="true" aria-labelledby="ops-t"><div class="wiz-h"><h3 id="ops-t" tabindex="-1">${esc(t('Switch a {0}', s.target))}</h3></div><div class="wiz-b">` +
      (clean ? `<p>${esc(t('La working copy ora è pulita: puoi fare lo switch.'))}</p>`
        : `<p>${U.icon('warn')} ${esc(t('La working copy ha modifiche locali.'))}</p><div class="ochips">` +
          chip(c.modified, t('modificati')) + chip(c.added, t('aggiunti')) + chip(c.deleted, t('eliminati')) + chip(c.conflicted, t('in conflitto'), 'fail') + chip(c.unversioned, t('non versionati'), 'skip') + `</div>` +
          `<p class="muted">${esc(t('Lo switch porta le modifiche locali sul nuovo ramo e può generare conflitti. I file non versionati non vengono toccati. Puoi fare prima un Cleanup (anche con opzioni) oppure continuare comunque.'))}</p>`) +
      `</div><div class="wiz-f">${U.btn('btn ghost', t('Annulla'), null, 'switchWarnCancel', null, t('Non cambia ramo'))}<span class="fill"></span>` +
      (clean ? '' : U.btn('btn', t('Apri Cleanup…'), 'refresh', 'switchWarnCleanup', null, t('Apre le opzioni del Cleanup; poi torna questo avviso'))) +
      U.btn('btn primary', clean ? t('Esegui lo switch') : t('Continua comunque'), 'branch', 'switchWarnContinue', null, t('Esegue svn switch')) + `</div></div></div>`;
  };

  O.commitWarnHTML = s => `<div class="wiz-scrim"><div class="wiz" role="dialog" aria-modal="true" aria-labelledby="ops-t"><div class="wiz-h"><h3 id="ops-t" tabindex="-1">Commit All</h3></div><div class="wiz-b">` +
    `<p>${U.icon('warn')} ${esc(t('Ci sono {0} file non versionati. Aggiungerli al commit?', s.count))}</p><ul class="olines">${s.items.map(p => `<li class="ol"><span class="st st-?">?</span><span class="pt">${esc(p)}</span></li>`).join('')}${s.more ? `<li class="ol i"><span class="st"></span><span class="pt muted">${esc(t('… e altri {0}', s.more))}</span></li>` : ''}</ul>` +
    `</div><div class="wiz-f">${U.btn('btn ghost', t('Annulla'), null, 'commitWarnCancel', null, t('Non committa nulla'))}<span class="fill"></span>` +
    U.btn('btn', t('No, solo i versionati'), null, 'commitWarnNo', null, t('Committa solo le modifiche dei file versionati; i non versionati restano fuori')) +
    U.btn('btn primary', t('Sì, aggiungi e committa'), 'check', 'commitWarnAdd', null, t('Esegue svn add sui file non versionati e li committa insieme al resto')) + `</div></div></div>`;

  // Anteprima di SVN Update: revisioni in arrivo + riassunto AI (facoltativo). Update / Annulla sempre disponibili.
  O.incomingHTML = s => {
    const ai = s.ai || {}, n = s.count;
    const aiBox = ai.state === 'idle' ? `<div class="inc-ai muted">${esc(t('Il riassunto AI non parte da solo, per risparmiare token: chiedilo quando ti serve.'))} ${U.btn('btn sm', t('Genera riassunto AI'), 'spark', 'incomingSummarize', null, t('Chiede all\'AI di spiegare cosa è entrato (messaggi di log e modifiche)'))}</div>`
      : ai.state === 'loading' ? `<div class="inc-ai muted"><span class="spin"></span> ${esc(t('Riassunto AI in preparazione…'))}</div>`
      : ai.state === 'done' ? `<div class="inc-ai"><b>${U.icon('spark')} ${esc(t('Riassunto AI'))}</b><div class="inc-sum">${esc(ai.text)}</div>${ai.usage ? `<small class="muted">${esc(ai.usage)}</small>` : ''}<small class="muted">${esc(t('All\'AI sono stati inviati messaggi di log e modifiche (diff) delle revisioni; dei file sensibili solo il nome.'))}</small> ${U.btn('btn sm', t('Rigenera'), 'refresh', 'incomingSummarize', null, t('Rifà il riassunto (utile se hai cambiato lingua o provider)'))}</div>`
      : ai.state === 'error' ? `<div class="inc-ai wiz-note err" role="alert">${U.icon('warn')} <span class="inc-sum">${esc(ai.text)}</span>${ai.action ? ' ' + U.btn('btn sm', ai.action.label, null, ai.action.cmd, null, '') : ''}</div>`
      : `<div class="inc-ai muted">${esc(t('L\'AI non è collegata: il riassunto non c\'è, ma l\'elenco qui sotto è completo.'))}</div>`;
    const rev = r => `<li class="inc-r"><div class="inc-h"><b class="rv">r${r.rev}</b><span class="au">${esc(r.author)}</span><span class="dtm muted">${U.fmtDate(r.date)}</span></div>` +
      `<div class="inc-m">${esc(r.message)}</div><ul class="inc-f">${r.files.map(f => `<li class="ol"><span class="st st-${esc(f.action)}">${esc(f.action)}</span><span class="pt" title="${esc(f.path)}">${esc(f.path)}</span></li>`).join('')}` +
      `${r.moreFiles ? `<li class="ol i"><span class="st"></span><span class="pt muted">${esc(t('… e altri {0} file', r.moreFiles))}</span></li>` : ''}</ul></li>`;
    return `<div class="wiz-scrim"><div class="wiz rp inc" role="dialog" aria-modal="true" aria-labelledby="ops-t"><div class="wiz-h"><h3 id="ops-t" tabindex="-1">SVN Update</h3><span class="fill"></span>${U.btn('ib', '', 'x', 'incomingCancel', null, t('Annulla (Esc)'))}</div><div class="wiz-b">` +
      `<p>${esc(n === 1 ? t('Sul server c\'è 1 revisione nuova per {0}.', s.branch || 'questo ramo') : t('Sul server ci sono {0} revisioni nuove per {1}.', n, s.branch || 'questo ramo'))}</p>${aiBox}` +
      `<ul class="inc-list">${s.items.map(rev).join('')}${s.more ? `<li class="inc-more muted">${esc(t('… e altre {0} revisioni più vecchie', s.more))}</li>` : ''}</ul>` +
      `</div><div class="wiz-f">${U.btn('btn ghost', t('Annulla'), null, 'incomingCancel', null, t('Chiude senza aggiornare'))}<span class="fill"></span>` +
      U.btn('btn primary', t('Aggiorna ora'), 'down', 'incomingUpdate', null, t('Esegue svn update')) + `</div></div></div>`;
  };

  O.cleanupHTML = c => {
    const ck = (k, label, hint, o = {}) => {
      const on = o.mirror != null ? o.mirror : opt[k], off = o.mirror != null || (o.extra && !c.extras);
      return `<label class="ock${o.danger ? ' danger' : ''}${off ? ' off' : ''}"><input type="checkbox" data-ock="${k}" ${on ? 'checked' : ''} ${off ? 'disabled' : ''}><span><b>${esc(label)}</b><small class="muted">${esc(hint)}</small></span></label>`;
    };
    const runs = runsCleanup(), bad = destructive();
    return `<div class="wiz-scrim"><div class="wiz" role="dialog" aria-modal="true" aria-labelledby="ops-t"><div class="wiz-h"><h3 id="ops-t" tabindex="-1">SVN Cleanup</h3><span class="fill"></span>${U.btn('ib', '', 'x', 'cleanupCancel', null, t('Annulla (Esc)'))}</div><div class="wiz-b">` +
      `<p class="muted">${esc(t('Scegli cosa fare sulla working copy.'))}${c.from ? ' ' + esc(t('Dopo tornerai all\'avviso dello switch a {0}.', c.from)) : ''}</p>` +
      ck('status', t('Clean up working copy status'), t('Riprende le operazioni interrotte e ripara lo stato (svn cleanup)')) +
      ck('', t('Break write locks'), t('Sblocca i lock di scrittura: svn cleanup lo fa sempre insieme al ripristino dello stato'), { mirror: runs }) +
      ck('', t('Fix time stamps'), t('Ripara i time stamp registrati: anche questo è incluso in svn cleanup'), { mirror: runs }) +
      ck('vacuum', t('Vacuum pristine copies'), t('Elimina le copie originali non più usate (--vacuum-pristines)'), { extra: true }) +
      ck('externals', t('Include externals'), t('Applica il cleanup anche agli external (--include-externals)'), { extra: true }) +
      `<div class="osep ${bad ? 'on' : ''}">${U.icon('warn')} ${esc(t('Azioni distruttive: non recuperabili'))}</div>` +
      ck('unversioned', t('Delete unversioned files and folders'), t('Cancella dal disco tutto ciò che SVN non conosce (salta .vs e i file in uso)'), { danger: true, extra: true }) +
      ck('ignored', t('Delete ignored files and folders'), t('Cancella dal disco i file ignorati, ad es. bin e obj (salta .vs e i file in uso)'), { danger: true, extra: true }) +
      ck('revert', t('Revert all changes recursively'), t('Annulla tutte le modifiche locali di tutta la working copy (svn revert -R)'), { danger: true }) +
      (c.extras ? '' : `<div class="rp-err" role="note">${U.icon('warn')}<span>${esc(t('Con svn {0} le opzioni oltre il cleanup semplice, e l\'eliminazione dei non versionati/ignorati, non sono disponibili: servono svn 1.9 o successivo.', c.svnVersion || '?'))}</span></div>`) +
      (bad ? `<label class="ock danger confirm"><input type="checkbox" data-ock="confirmed" ${opt.confirmed ? 'checked' : ''}><span><b>${esc(t('Confermo: file eliminati e modifiche annullate non si recuperano.'))}</b></span></label>` : '') +
      `</div><div class="wiz-f">${U.btn('btn ghost', t('Annulla'), null, 'cleanupCancel', null, t('Chiude senza fare nulla'))}<span class="fill"></span>` +
      `<button type="button" class="btn ${bad ? 'danger' : 'primary'}" data-ops-ok ${O.cleanupValid() ? '' : 'disabled'} title="${esc(t('Esegue il Cleanup con le opzioni scelte'))}">${U.icon('refresh')}<span>${bad ? esc(t('Conferma ed esegui')) : 'Cleanup'}</span></button></div></div></div>`;
  };

  // SVN Branch/Tag: i campi stanno nella UI (sopravvivono ai ridisegni) e vanno al backend solo con "branchTagOk".
  const bt = { kind: 'branch', name: '', msg: '', touched: false, src: 'head', rev: '', sw: true, wi: '' };
  O.btReset = b => Object.assign(bt, { kind: b.kind, name: '', msg: '', touched: false, src: 'head', rev: '', sw: true, wi: '' });
  O.btMsg = b => bt.touched ? bt.msg : bt.kind === 'tag' ? t('Crea tag {0} da {1}', bt.name.trim() || '…', b.from) : t('Crea branch {0} da {1}', bt.name.trim() || '…', b.from);
  O.btValid = b => !!bt.name.trim() && !b.busy && (bt.src !== 'rev' || !!bt.rev.trim()) && (!bt.wi.trim() || /^#?\d{1,9}$/.test(bt.wi.trim()));
  O.btArgs = b => ({ kind: bt.kind, name: bt.name, message: O.btMsg(b), source: bt.src === 'wc' && !b.dirty ? 'head' : bt.src, rev: bt.rev, switch: bt.sw, ...(bt.kind === 'branch' && U.azReady && bt.wi.trim() ? { workItem: bt.wi.trim() } : {}) });
  O.branchTagHTML = b => {
    const tag = bt.kind === 'tag', dest = '^/' + (tag ? b.tags : b.branches) + '/' + (bt.name.trim() || '…'), off = b.busy ? 'disabled' : '';
    const rd = (grp, v, cur, label, hint) => `<label class="ock"><input type="radio" id="bt-${grp}-${v}" name="bt-${grp}" data-bt="${grp}" value="${v}" ${cur === v ? 'checked' : ''} ${off}><span><b>${esc(label)}</b>${hint ? `<small class="muted">${esc(hint)}</small>` : ''}</span></label>`;
    return `<div class="wiz-scrim"><div class="wiz" role="dialog" aria-modal="true" aria-labelledby="ops-t"><div class="wiz-h"><h3 id="ops-t" tabindex="-1">SVN Branch/Tag</h3><span class="fill"></span>${U.btn('ib', '', 'x', 'branchTagCancel', null, t('Annulla (Esc)'), off)}</div><div class="wiz-b">` +
      `<p class="muted">${esc(t('Crea sul server una copia di {0} (r{1}).', b.from, b.rev))}</p>` +
      `<div class="bt-row">${rd('kind', 'branch', bt.kind, t('Branch'))}${rd('kind', 'tag', bt.kind, t('Tag'))}</div>` +
      `<label for="bt-name">${esc(t('Nome'))}</label><input id="bt-name" type="text" autocomplete="off" spellcheck="false" placeholder="${esc(t('es. feature-x'))}" value="${esc(bt.name)}" ${off}>` +
      `<p class="muted">${esc(t('Destinazione'))}: <code>${esc(dest)}</code></p>` +
      `<label>${esc(t('Copia da'))}</label>` + rd('src', 'head', bt.src, t('Ultima revisione (HEAD) di {0}', b.from), t('Il server non include le modifiche locali')) +
      `<div class="bt-row">${rd('src', 'rev', bt.src, t('Revisione'))}<input id="bt-rev" type="text" inputmode="numeric" autocomplete="off" placeholder="${esc(t('es. 1234'))}" value="${esc(bt.rev)}" ${bt.src === 'rev' && !b.busy ? '' : 'disabled'}></div>` +
      (b.dirty ? rd('src', 'wc', bt.src, t('Working copy'), t('Include le modifiche locali non committate')) : '') +
      `<label for="bt-msg">${esc(t('Messaggio di log'))}</label><textarea id="bt-msg" rows="3" ${off}>${esc(O.btMsg(b))}</textarea>` +
      (!tag && U.azReady ? `<label for="bt-wi">${esc(t('Work item del ramo (facoltativo)'))}</label><input id="bt-wi" type="text" inputmode="numeric" autocomplete="off" spellcheck="false" placeholder="${esc(t('es. 81018'))}" value="${esc(bt.wi)}" ${off}>` +
        `<p class="muted small">${esc(t('Collega il ramo alla feature: il collegamento entra nel tuo primo commit sul ramo, e al rientro completo ti proporrà di chiuderla.'))}</p>` : '') +
      `<label class="ock"><input id="bt-sw" type="checkbox" data-bt="sw" ${bt.sw ? 'checked' : ''} ${off}><span><b>${esc(tag ? t('Passa subito al nuovo tag') : t('Passa subito al nuovo branch'))}</b></span></label>` +
      (b.error ? `<div class="rp-err" role="alert">${U.icon('warn')}<span>${esc(b.error)}</span></div>` : '') +
      `</div><div class="wiz-f">${U.btn('btn ghost', t('Annulla'), null, 'branchTagCancel', null, t('Chiude senza creare nulla'), off)}<span class="fill"></span>` +
      `<button type="button" class="btn primary" data-bt-ok ${O.btValid(b) ? '' : 'disabled'} title="${esc(t('Crea la copia sul server (svn copy)'))}">${U.icon('branch')}<span>${b.busy ? esc(t('Creazione…')) : esc(t('Crea'))}</span></button></div></div></div>`;
  };

  // Shelve: il dialogo e' solo della UI (nome e spunta) e va al backend con "shelve". L'HTML non dipende da quanto si digita: i ridisegni non rubano il focus.
  let sh = null;
  O.hasShelve = () => !!sh;
  O.shelveHTML = () => `<div class="wiz-scrim"><div class="wiz" role="dialog" aria-modal="true" aria-labelledby="ops-t"><div class="wiz-h"><h3 id="ops-t" tabindex="-1">Shelve</h3><span class="fill"></span><button type="button" class="ib" data-sh-cancel title="${esc(t('Annulla (Esc)'))}" aria-label="${esc(t('Annulla (Esc)'))}">${U.icon('x')}</button></div><div class="wiz-b">` +
    `<p class="muted">${esc(t('Mette da parte le modifiche in un file .patch dentro la working copy e le toglie da qui: le riprendi con Unshelve.'))}</p>` +
    `<label for="sh-name">${esc(t('Nome'))}</label><input id="sh-name" type="text" autocomplete="off" spellcheck="false" value="${esc(sh.name0)}">` +
    `<label class="ock"><input id="sh-keep" type="checkbox"><span><b>${esc(t('Tieni le modifiche nella working copy'))}</b><small class="muted">${esc(t('Salva solo la patch, senza annullare nulla'))}</small></span></label>` +
    `</div><div class="wiz-f"><button type="button" class="btn ghost" data-sh-cancel title="${esc(t('Chiude senza mettere da parte nulla'))}"><span>${esc(t('Annulla'))}</span></button><span class="fill"></span>` +
    `<button type="button" class="btn primary" data-sh-ok title="${esc(t('Salva la patch nello shelve'))}">${U.icon('check')}<span>Shelve</span></button></div></div></div>`;

  // Nuove righe di svn: si toccano solo righe, contatori, fase e valore, cosi' l'animazione non riparte e il focus resta dov'e'.
  function patch(box, p) {
    const x = parts(p), q = s => box.querySelector(s), old = q('#ops-lines'), bar = q('progress.obar');
    U.setHTML(q('#ops-phase'), x.phase); U.setHTML(q('#ops-count'), x.counts);
    if (bar) bar.value = x.value;
    if (!!old !== !!x.items) q('#ops-out').innerHTML = x.lines;   // prima riga: il segnaposto diventa l'elenco
    else if (old) {
      const top = old.scrollTop, stick = top + old.clientHeight >= old.scrollHeight - 8;
      if (U.setHTML(old, x.items)) old.scrollTop = stick ? old.scrollHeight : top;
      return;
    }
    const l = q('#ops-lines'); if (l) l.scrollTop = l.scrollHeight;
  }

  // Un solo contenitore (#ops) per vista; inert/modal-open sull'app li imposta la vista.
  O.render = (box, st, view = 'changes') => {
    if (st.progress && st.progress.origin && st.progress.origin !== view && !sh) {   // avviata dall'altra vista: striscia, niente blocco
      const was0 = !!box.__open; U.setHTML(box, O.stripHTML(st.progress, view)); box.__open = false; box.__kind = 'strip'; box.__st = st;
      if (was0 && box.__prev && box.__prev.isConnected) box.__prev.focus();
      return false;
    }
    const open = !!(st.progress || st.switchWarn || st.cleanup || st.commitWarn || st.incoming || st.branchTag || sh), was = !!box.__open, a = document.activeElement;
    const kind = st.progress ? 'p' : st.switchWarn ? 'w' : st.cleanup ? 'c' : st.commitWarn ? 'k' : st.incoming ? 'i' : st.branchTag ? 'b' : sh ? 's' : '';
    if (open && (!was || box.__kind !== kind)) { if (kind === 'c') O.resetCleanup(); if (kind === 'b' && !(box.__st && box.__st.branchTag)) O.btReset(st.branchTag); /* di ritorno dall'avanzamento (errore di svn copy) i campi restano */ if (!was) box.__prev = a; }
    const shell = st.progress ? O.progressHTML(st.progress, true) : '';
    if (kind === 'p' && was && box.__kind === 'p' && box.__shell === shell) { patch(box, st.progress); box.__st = st; return true; }
    box.__shell = shell;
    const btId = kind === 'b' && was && box.contains(a) ? a.id : '', btCaret = btId && 'selectionStart' in a ? a.selectionStart : 0;
    const lines = box.querySelector('#ops-lines'), stick = !lines || lines.scrollTop + lines.clientHeight >= lines.scrollHeight - 8, top = lines ? lines.scrollTop : 0;
    const focusKey = box.contains(a) ? (a.dataset && (a.dataset.ock || ('opsOk' in a.dataset ? 'ok' : ''))) : '';
    const changed = U.setHTML(box, st.progress ? O.progressHTML(st.progress) : st.switchWarn ? O.warnHTML(st.switchWarn) : st.cleanup ? O.cleanupHTML(st.cleanup) : st.commitWarn ? O.commitWarnHTML(st.commitWarn) : st.incoming ? O.incomingHTML(st.incoming) : st.branchTag ? O.branchTagHTML(st.branchTag) : sh ? O.shelveHTML() : '');
    const l2 = box.querySelector('#ops-lines'); if (l2) l2.scrollTop = stick ? l2.scrollHeight : top;
    if (open && changed && kind === 'b') {
      const f = box.querySelector(btId ? '#' + btId : '#bt-name');   // primo giro: il campo nome; poi il campo in cui si stava scrivendo
      if (f) { f.focus(); if (btId && 'setSelectionRange' in f && btCaret != null && f.type !== 'checkbox' && f.type !== 'radio') f.setSelectionRange(btCaret, btCaret); }
    } else if (open && changed && kind === 's') {
      if (!was || box.__kind !== kind) box.querySelector('#sh-name').select();
    } else if (open && changed) {
      const f = (!was || box.__kind !== kind) ? box.querySelector('#ops-t') : focusKey === 'ok' ? box.querySelector('[data-ops-ok]') : focusKey ? box.querySelector(`[data-ock="${focusKey}"]`) : box.querySelector('.wiz-f .btn.primary,.wiz-f .btn.danger');
      if (f && !(was && box.contains(a) && !focusKey && a.matches('button'))) f.focus();
    }
    if (!open && was && box.__prev && box.__prev.isConnected) box.__prev.focus();
    box.__open = open; box.__kind = kind; box.__st = st;
    return open;
  };
  // Eventi (una volta per vista): spunte, OK del Cleanup, Esc, Tab dentro il modale.
  O.wire = (box, getState) => {
    const shClose = () => { sh = null; O.render(box, getState()); };
    const shOk = () => { const n = box.querySelector('#sh-name'), k = box.querySelector('#sh-keep'); U.bridge.send('shelve', { ...(sh.keys.length ? { keys: sh.keys } : {}), name: n.value, keep: k.checked }); shClose(); };
    // keys vuote = tutte le modifiche; il nome proposto e' "Modifiche del <data ora>"
    O.shelveShow = keys => { sh = { keys, name0: t('Modifiche del {0}', U.fmtDate(new Date().toISOString())) }; O.render(box, getState()); };
    box.addEventListener('click', e => { if (!sh) return; if (e.target.closest('[data-sh-ok]')) shOk(); else if (e.target.closest('[data-sh-cancel]')) shClose(); });
    box.addEventListener('keydown', e => { if (sh && e.key === 'Enter' && e.target.id === 'sh-name') { e.preventDefault(); shOk(); } });
    box.addEventListener('change', e => { const k = e.target.dataset && e.target.dataset.ock; if (k) { O.toggle(k); O.render(box, getState()); } });
    box.addEventListener('click', e => { if (e.target.closest('[data-ops-ok]') && O.cleanupValid()) U.bridge.send('cleanupOk', O.cleanupOpts()); });
    const btOk = () => { const b = getState().branchTag; if (b && O.btValid(b)) U.bridge.send('branchTagOk', O.btArgs(b)); };
    box.addEventListener('click', e => { if (e.target.closest('[data-bt-ok]')) btOk(); });
    box.addEventListener('change', e => {
      const g = e.target.dataset && e.target.dataset.bt; if (!g) return;
      if (g === 'sw') bt.sw = e.target.checked; else if (g === 'kind') bt.kind = e.target.value; else bt.src = e.target.value;
      O.render(box, getState());
    });
    box.addEventListener('input', e => {
      if (!getState().branchTag) return;
      const id = e.target.id;
      if (id === 'bt-name') bt.name = e.target.value; else if (id === 'bt-rev') bt.rev = e.target.value; else if (id === 'bt-wi') bt.wi = e.target.value; else if (id === 'bt-msg') { bt.msg = e.target.value; bt.touched = true; } else return;
      O.render(box, getState());
    });
    box.addEventListener('keydown', e => { if (e.key === 'Enter' && (e.target.id === 'bt-name' || e.target.id === 'bt-rev')) { e.preventDefault(); btOk(); } });
    // Annulla alla pressione: un ridisegno della finestra tra mousedown e mouseup farebbe perdere il click (il backend annulla una volta sola).
    box.addEventListener('pointerdown', e => { const b = e.target.closest('[data-cmd="opCancel"]'); if (b && !b.disabled && e.button === 0) U.bridge.send('opCancel'); });
    document.addEventListener('keydown', e => {
      if (!box.__open) return; const st = getState();
      if (e.key === 'Escape') { if (sh) { e.preventDefault(); shClose(); } else if (st.cleanup && !st.progress) { e.preventDefault(); U.bridge.send('cleanupCancel'); } else if (st.switchWarn && !st.progress) { e.preventDefault(); U.bridge.send('switchWarnCancel'); } else if (st.commitWarn && !st.progress) { e.preventDefault(); U.bridge.send('commitWarnCancel'); } else if (st.incoming && !st.progress) { e.preventDefault(); U.bridge.send('incomingCancel'); } else if (st.branchTag && !st.progress) { e.preventDefault(); if (!st.branchTag.busy) U.bridge.send('branchTagCancel'); } else if (st.progress && !st.progress.running) { e.preventDefault(); U.bridge.send('progressClose', { conflicts: false }); } return; }
      if (e.key !== 'Tab') return;
      const f = [...box.querySelectorAll('button:not(:disabled),input:not(:disabled),textarea:not(:disabled),[tabindex="0"]')]; if (!f.length) return;
      const a = document.activeElement, first = f[0], last = f[f.length - 1];
      if (e.shiftKey && (a === first || !box.contains(a))) { e.preventDefault(); last.focus(); } else if (!e.shiftKey && (a === last || !box.contains(a))) { e.preventDefault(); first.focus(); }
    });
  };
})(window);
