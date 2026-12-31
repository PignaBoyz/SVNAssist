'use strict';
/* Azure DevOps (facoltativo): riga "Work item" sotto il messaggio di commit, tendina dopo #, procedura guidata "Collega Azure DevOps".
   state.azure (solo se l'integrazione e' attiva o la procedura e' aperta): {ready, busy, error, linked[], suggest[]?, states[], targetState, wizard?}.
   Funzioni pure (HTML) + wire(): lo stato vero sta nel backend (AzureStore). docs/ui-protocol.md, comandi az*. */
(function (w) {
  const U = w.SVNUI, esc = U.esc, t = U.t;
  const A = U.azure = { sel: 0 };

  const label = wi => (wi.type ? wi.type + ' ' : '#') + wi.id;

  /** Caselle "Link" e "Commento" accanto a Commit All, sempre in vista quando c'e' un work item nel messaggio. */
  A.linkRevHTML = az => {
    if (!az || !az.ready || !(az.linked || []).length) return '';
    const box = (id, on, text, tip) => `<label class="az-lr" title="${esc(tip)}"><input type="checkbox" id="${id}"${on ? ' checked' : ''}><span>${esc(text)}</span></label>`;
    return box('az-linkrev', az.linkRev, t('Link'), t('Mette sul work item il link a questa revisione (sostituisce il precedente)')) +
      box('az-comment', az.comment, t('Commento'), t('Scrive nella Discussion che il work item è risolto da questa revisione'));
  };

  /** Riga sotto il messaggio: casella numero + Cerca, work item collegati (chip), stato dopo il commit, errore. */
  A.commitHTML = az => {
    if (!az || !az.ready) return '';
    const mc = A.mergeCloseHTML(az);
    const chips = (az.linked || []).map(wi => `<span class="az-chip"><button type="button" class="az-wi" ${U.cmd('azOpen', { id: wi.id })} title="${esc(t('Apre il work item in Azure DevOps: {0}', wi.title || ''))}">${esc(label(wi))}${wi.state ? ` <span class="muted">· ${esc(wi.state)}</span>` : ''}</button><button type="button" class="ib" data-az-unlink="${wi.id}" title="${esc(t('Toglie il work item dal messaggio'))}" aria-label="${esc(t('Scollega {0}', label(wi)))}">${U.icon('x')}</button></span>`).join('');
    const states = az.states || [];
    const sel = states.length ? `<label class="az-st"><span>${t('Stato dopo il commit')}</span><select id="az-state">` +
      `<option value="">${esc(t('Invariato'))}</option>` +
      states.map(s => `<option value="${esc(s.name)}"${s.ok || !s.note ? '' : ' title="' + esc(s.note) + '"'}${s.ok ? '' : ' disabled'}${az.targetState === s.name ? ' selected' : ''}>${esc(s.name)}${s.via.length ? ' ' + esc(t('(passa per {0})', s.via.join(' → '))) : ''}${s.ok ? '' : ' ' + esc(t('— non permesso'))}</option>`).join('') +
      `</select>${az.targetState ? `<button type="button" class="btn sm" data-az-apply title="${esc(t('Cambia lo stato adesso, senza fare un commit'))}">${t('Applica ora')}</button>` : ''}</label>` : '';
    return mc + `<div class="az-row"><input id="az-id" type="text" inputmode="numeric" autocomplete="off" spellcheck="false" placeholder="${esc(t('Numero o parole del titolo'))}" aria-label="${esc(t('Numero del work item'))}">` +
      `<button type="button" class="btn sm" data-az-find ${az.busy ? 'disabled' : ''} title="${esc(t('Cerca il work item in Azure DevOps e mette tipo, numero, titolo e link in cima al messaggio'))}">${az.busy ? '<span class="spin"></span>' : ''}<span>${t('Cerca')}</span></button>` +
      chips + sel + `</div>` +
      (az.error ? `<div class="az-err" role="alert">${U.icon('warn')}<span>${esc(az.error)}</span></div>` : '');
  };

  /** Accanto al nome del ramo: a cosa e' collegato il ramo (clic = cambia). Solo con l'integrazione attiva. */
  A.branchChipHTML = az => {
    const b = az && az.ready && az.branch;
    if (!b) return '';
    const it = b.item, pend = b.pending ? ' · ' + t('da committare') : '';
    const text = b.role === 'workitem' ? (it && it.type ? `${it.type} ${it.id}` : '#' + (it ? it.id : '')) + (it && it.state ? ' · ' + it.state : '') + pend
      : b.role === 'release' ? t('ramo di rilascio') + pend : t('Collega work item');
    const tip = b.role === 'workitem' ? t('Ramo collegato a {0}{1}. Clic per cambiare.', it ? `${it.type} ${it.id} - ${it.title}` : '', b.closed ? ' ' + t('(già consegnato o chiuso)') : '')
      : b.role === 'release' ? t('Ramo di rilascio: i rami che ci rientrano propongono di chiudere il loro work item. Clic per cambiare.')
      : t('Collega il ramo a un work item (feature) o segnalo come ramo di rilascio.');
    return `<button type="button" class="az-brl${b.role === 'none' ? ' ghost' : ''}${b.closed ? ' closed' : ''}" ${U.cmd('azBranchOpen')} title="${esc(tip)}" aria-label="${esc(tip)}">${b.closed ? U.icon('warn') : ''}<span>${esc(text)}</span></button>`;
  };

  /** Dialogo "Collega il ramo": numero, i miei work item, ramo di rilascio, nessun collegamento. */
  A.pickHTML = az => {
    const p = az && az.ready && az.pick, b = az && az.branch;
    if (!p) return '';
    const cur = b ? b.role : 'none', curId = b && b.item ? b.item.id : 0;
    const mine = (p.mine || []).map(wi => `<button type="button" class="az-opt${cur === 'workitem' && curId === wi.id ? ' sel' : ''}" data-az-bset="${wi.id}"><b>#${wi.id}</b><span class="muted">${esc(wi.type)} · ${esc(wi.state)}</span><span class="az-tt">${esc(wi.title)}</span></button>`).join('');
    return `<div class="wiz-scrim"><div class="wiz" role="dialog" aria-modal="true" aria-labelledby="azp-t"><div class="wiz-h"><h3 id="azp-t" tabindex="-1">${t('Collega il ramo')}</h3><span class="fill"></span>${U.btn('ib', '', 'x', 'azBranchClose', null, t('Chiudi (Esc)'))}</div><div class="wiz-b">` +
      `<p class="muted">${esc(t('Ramo {0}. Il collegamento si salva in un file nascosto del ramo (.svnassist-…) ed entra nel tuo prossimo commit (nessun commit apposta).', b ? b.path : ''))}</p>` +
      `<label for="azp-id">${t('Work item (feature o bug)')}</label><div class="az-row"><input id="azp-id" type="text" inputmode="numeric" autocomplete="off" spellcheck="false" placeholder="${esc(t('Numero'))}"><button type="button" class="btn sm primary" data-az-bnum ${p.busy ? 'disabled' : ''}>${t('Collega')}</button></div>` +
      (p.error ? `<div class="az-err" role="alert">${U.icon('warn')}<span>${esc(p.error)}</span></div>` : '') +
      `<label>${t('I tuoi work item aperti')}</label><div class="az-pick">${p.busy ? '<span class="spin"></span>' : mine || `<span class="muted small">${t('Nessuno assegnato a te.')}</span>`}</div>` +
      `<div class="pb">${U.btn('btn sm' + (cur === 'release' ? ' primary' : ''), t('Ramo di rilascio'), null, 'azBranchSet', { role: 'release', id: 0 }, t('Ramo principale (trunk, core19…): nessun work item; chi ci rientra completo propone di chiudere il suo'))}` +
      `${U.btn('btn sm ghost', t('Nessun collegamento'), null, 'azBranchSet', { role: 'none', id: 0 }, t('Il ramo non è collegato a nulla'))}</div>` +
      `</div></div></div>`;
  };

  /** Tab "Azure": stato dell'integrazione, collegamento del ramo corrente (work item / ramo di rilascio / nessuno). */
  A.tabHTML = (az, branchName) => {
    if (!(az && az.ready)) return '';
    const conn = `<div class="az-card"><div class="az-ch"><span class="chip ok">${t('Attiva')}</span><b>${t('Azure DevOps')}</b><span class="fill"></span>${U.btn('btn sm', t('Configura…'), null, 'azWizardOpen', null, t('Organizzazione, progetto, accesso'))}</div></div>`;
    const b = az.branch, it = b && b.item;
    const cur = !b ? '' : b.role === 'workitem' ? `${it ? esc((it.type ? it.type + ' ' : '#') + it.id + (it.title ? ' - ' + it.title : '')) : ''}${it && it.state ? ` <span class="muted">· ${esc(it.state)}</span>` : ''}` : b.role === 'release' ? esc(t('Ramo di rilascio')) : `<span class="muted">${esc(t('Non collegato'))}</span>`;
    const br = `<div class="az-card"><div class="az-ch"><b>${t('Ramo corrente')}</b></div><div class="small">${U.icon('branch')} <b>${esc(branchName || '—')}</b></div>` +
      `<div class="az-cur">${cur || `<span class="muted">${esc(t('Non collegato'))}</span>`}${b && b.pending ? ` <span class="muted">· ${esc(t('da committare'))}</span>` : ''}${b && b.closed ? ` <span class="az-warn">${U.icon('warn')} ${esc(t('(già consegnato o chiuso)'))}</span>` : ''}</div>` +
      `<div class="pb">${U.btn('btn primary', t('Collega a un work item…'), null, 'azBranchOpen', null, t('Scegli tra i tuoi work item o scrivi il numero'))}` +
      `${U.btn('btn' + (b && b.role === 'release' ? ' primary' : ''), t('Ramo di rilascio'), null, 'azBranchSet', { role: 'release', id: 0 }, t('Ramo principale (trunk, core19…): nessun work item; chi ci rientra completo propone di chiudere il suo'))}` +
      `${U.btn('btn ghost', t('Nessun collegamento'), null, 'azBranchSet', { role: 'none', id: 0 }, t('Il ramo non è collegato a nulla'))}</div>` +
      `<p class="muted small">${t('Il collegamento è scritto in un file nascosto del ramo (.svnassist-…) e parte con il tuo prossimo commit.')}</p></div>`;
    return A.mergeCloseHTML(az) + br + conn;
  };

  /** Rientro completo di un ramo collegato: proposta di chiudere il work item. */
  A.mergeCloseHTML = az => {
    const m = az && az.ready && az.mergeClose;
    if (!m) return '';
    return `<div class="az-mc" role="status">${U.icon('branch')}<span>${esc(t('Rientro completo di {0} in {1}: chiudere {2}?', m.from, m.into, `${m.item.type} ${m.item.id} - ${m.item.title}`))} <span class="muted">(${esc(m.item.state)})</span></span><span class="fill"></span>` +
      `<button type="button" class="btn sm primary" data-az-mc title="${esc(t('Mette intestazione e link nel messaggio, sceglie lo stato di consegna e collega la revisione del merge: al commit il work item viene aggiornato'))}">${t('Prepara la chiusura')}</button>${U.btn('btn sm ghost', t('No'), null, 'azMergeCloseNo', null, t('Committa il merge senza toccare il work item'))}</div>`;
  };

  /** Tendina dopo #: i miei work item aperti che iniziano con le cifre scritte. */
  A.suggestHTML = az => {
    const list = az && az.ready && az.suggest;
    if (!list || !list.length) return '';
    const i = Math.min(A.sel, list.length - 1);
    return `<div class="az-sug" role="listbox" aria-label="${esc(t('Work item'))}">` + list.map((wi, n) =>
      `<div class="az-opt${n === i ? ' sel' : ''}" role="option" aria-selected="${n === i}" data-az-pick="${wi.id}"><b>#${wi.id}</b><span class="muted">${esc(wi.type)} · ${esc(wi.state)}</span><span class="az-tt">${esc(wi.title)}</span></div>`).join('') +
      `<div class="muted small az-hint">${esc(t('Invio sceglie, Esc chiude'))}</div></div>`;
  };

  // modo di accesso scelto nella procedura (resta alla UI finche' non si preme Verifica)
  A.authPick = null;
  A.auth = z => A.authPick || (z && z.auth) || 'pat';
  /** Aiuto sotto un controllo fallito: cosa fare (pulsante, comando PowerShell da eseguire o copiare) o a chi chiedere. */
  A.fixHTML = f => {
    if (!f) return '';
    const act = f.action === 'install' || f.action === 'login' ? U.btn('btn sm', t('Esegui'), null, 'azRun', { what: f.action }, t('Apre una console ed esegue il comando'))
      : f.action === 'signin' ? `<button type="button" class="btn sm" data-az-signin>${t('Accedi')}</button>`
      : f.action === 'patpage' ? `<button type="button" class="btn sm" data-az-patpage>${t('Crea un token in Azure DevOps')}</button>` : '';
    const cmd = f.command ? `<div class="az-cmd"><code>PS&gt; ${esc(f.command)}</code><button type="button" class="ib" data-az-copy="${esc(f.command)}" title="${esc(t('Copia il comando'))}" aria-label="${esc(t('Copia il comando'))}">${U.icon('copy')}</button></div>` : '';
    return `<div class="az-fix"><div class="small"><b>${t('Come sistemare')}:</b> ${esc(f.text)}</div>${cmd}${act ? `<div class="pb">${act}</div>` : ''}${!f.action ? `<div class="muted small">${t('Non si sistema da qui: serve qualcuno con i permessi.')}</div>` : ''}</div>`;
  };
  /** Un controllo: in corso (rotella, solo mentre la procedura lavora), da fare (puntino neutro: non ancora verificato), a posto, da sistemare. */
  const checkRow = (c, busy) => {
    const st = c.ok === true ? 'ok' : c.ok === false ? 'ko' : busy ? 'run' : 'todo';
    const txt = { ok: t('A posto'), ko: t('Da sistemare'), run: t('In corso'), todo: t('Da fare') }[st];
    const mark = st === 'run' ? '<span class="spin"></span>' : st === 'todo' ? '<span class="az-dot"></span>' : U.icon(st === 'ok' ? 'check' : 'x');
    return `<div class="pi ${st}"><span class="pm">${mark}<span class="sr">${txt}</span></span><div class="pt"><b>${esc(c.label)}</b><div class="muted small">${esc(c.detail || '')}</div>${c.ok === false ? A.fixHTML(c.fix) : ''}</div></div>`;
  };
  const dl = (id, list) => list && list.length ? `<datalist id="${id}">${list.map(v => `<option value="${esc(v)}">`).join('')}</datalist>` : '';

  /** Azure CLI: dice a che punto si e' (non installato / installato ma senza accesso) e mostra solo il pulsante che serve. */
  A.cliHTML = z => {
    const oc = (z.checks || []).find(c => c.id === 'org'), act = oc && oc.ok === false && oc.fix ? oc.fix.action : '';
    const st = act === 'install' ? t('Azure CLI non è installato.') : act === 'login' ? t('Azure CLI è installato: manca l\'accesso.') : '';
    return `<div class="pb">${st ? `<span class="small"><b>${esc(st)}</b></span>` : ''}` +
      (act === 'login' ? '' : U.btn('btn sm', t('Installa Azure CLI'), null, 'azRun', { what: 'install' }, t('Scarica il pacchetto ZIP ufficiale di Microsoft nella tua cartella utente: non serve essere amministratore'))) +
      (act === 'install' ? '' : U.btn('btn sm', t('Accedi (az login)'), null, 'azRun', { what: 'login' }, t('Apre il browser per l\'accesso con l\'account aziendale'))) +
      U.btn('btn sm ghost', t('Ho fatto, ricarica'), 'refresh', 'azDiscover', { org: z.org, auth: 'cli', clientId: z.clientId, tenant: z.tenant }, t('Rilegge accesso, organizzazioni e progetti')) + `</div>`;
  };

  /** Procedura guidata: organizzazione, progetto, token; "Verifica" fa i controlli; poi si attiva. */
  A.wizardHTML = az => {
    const z = az && az.wizard;
    if (!z) return '';
    return `<div class="wiz-scrim"><div class="wiz az-wiz" role="dialog" aria-modal="true" aria-labelledby="az-t"><div class="wiz-h"><h3 id="az-t" tabindex="-1">${t('Collega Azure DevOps')}</h3><span class="fill"></span>${U.btn('ib', '', 'x', 'azWizardClose', null, t('Chiudi (Esc)'))}</div>` +
      `<div class="wiz-b"><p class="muted">${t('Facoltativo: collega i commit ai work item. Il messaggio resta leggibile anche senza estensione. Si salva e si verifica da solo: appena organizzazione, progetto e accesso sono a posto l\'integrazione si attiva.')}</p>` +
      (z.who ? `<div class="small"><span class="chip ok">${U.icon('check')} ${esc(t('Accesso come {0}', z.who))}</span></div>` : '') +
      `<label for="az-org">${t('Organizzazione')}</label><input id="az-org" type="text" list="az-orgs" spellcheck="false" autocomplete="off" placeholder="${esc((z.orgs || []).length ? t('Scegli dalla tendina') : 'https://dev.azure.com/azienda')}" value="${esc(z.org)}">${dl('az-orgs', z.orgs)}` +
      `<label for="az-proj">${t('Progetto')}</label><input id="az-proj" type="text" list="az-projs" spellcheck="false" autocomplete="off" placeholder="${esc((z.projects || []).length ? t('Scegli dalla tendina') : '')}" value="${esc(z.project)}">${dl('az-projs', z.projects)}` +
      `<label>${t('Accesso')}</label><div class="az-auth" role="radiogroup">` +
      [['cli', t('Account aziendale con Azure CLI'), t('az login una volta, niente token. Serve Azure CLI (si installa da qui, anche senza amministratore).')],
       ['sso', t('Account Windows (accesso automatico)'), t('Accesso di Windows con l\'account aziendale. Serve il client id di un\'app Entra ID dal vostro IT.')],
       ['pat', t('Token PAT personale'), t('Token creato a mano in Azure DevOps, con scadenza.')]]
        .map(([v, l, d]) => `<label class="az-o"><input type="radio" name="az-auth" value="${v}"${A.auth(z) === v ? ' checked' : ''}> <span><b>${esc(l)}</b><br><span class="muted small">${esc(d)}</span></span></label>`).join('') + `</div>` +
      (A.auth(z) === 'cli' && !z.who ? A.cliHTML(z) : '') +
      (A.auth(z) === 'sso' ? `<label for="az-cid">${t('Client id app Entra ID')}</label><input id="az-cid" type="text" spellcheck="false" autocomplete="off" value="${esc(z.clientId)}">` +
        `<label for="az-ten">${t('Tenant (facoltativo)')}</label><input id="az-ten" type="text" spellcheck="false" autocomplete="off" placeholder="organizations" value="${esc(z.tenant)}">` +
        `<div class="pb"><button type="button" class="btn sm" data-az-signin ${z.busy ? 'disabled' : ''}>${t('Accedi')}</button></div>` : '') +
      (A.auth(z) === 'pat' ? `<label for="az-pat">${t('Token PAT personale')}</label><input id="az-pat" type="password" autocomplete="off" placeholder="${esc(z.hasPat ? t('Salvato (lascia vuoto per tenerlo)') : t('Incolla il token'))}">` +
        `<div class="muted small">${t('Permesso: Work Items (Read & write). Salvato cifrato in Windows, mai in chiaro.')} <button type="button" class="lnk" data-az-patpage>${t('Crea un token in Azure DevOps')}</button>${z.hasPat ? ` <button type="button" class="lnk" data-az-clearpat>${t('Cancella token')}</button>` : ''}</div>` : '') +
      (z.feedback ? `<div class="small fb" role="status">${esc(z.feedback)}</div>` : '') +
      (z.checks.length ? `<div class="az-checks">${z.checks.map(c => checkRow(c, z.busy)).join('')}</div>` : '') +
      `</div>` +
      `<div class="wiz-f"><button type="button" class="btn" data-az-check ${z.busy ? 'disabled' : ''}>${z.busy ? '<span class="spin"></span>' : U.icon('refresh')}<span>${t('Verifica')}</span></button><span class="fill"></span>` +
      (z.enabled
        ? `<span class="chip ok">${t('Attiva')}</span>${U.btn('btn ghost', t('Disattiva'), null, 'azOption', { key: 'azEnabled', on: false }, t('Spegne l\'integrazione: nessuna chiamata ad Azure'))}`
        : U.btn('btn primary', t('Attiva integrazione'), 'check', 'azOption', { key: 'azEnabled', on: true }, z.canEnable ? t('Organizzazione, token, progetto e lettura verificati') : t('Prima premi Verifica: servono organizzazione, token, progetto e lettura a posto'), z.canEnable && !z.busy ? '' : 'disabled')) +
      U.btn(z.enabled ? 'btn primary' : 'btn', t('Fatto'), 'check', 'azWizardClose', null, t('Chiude la procedura: le impostazioni sono già salvate')) +
      `</div>${z.busy && !A.quiet ? A.blockHTML(z) : ''}</div></div>`;
  };

  /** Messaggio al centro che blocca l'uso mentre si leggono accesso, organizzazioni e progetti (progress indeterminata).
      Non nel ricontrollo automatico (A.quiet): ogni 6 secondi coprirebbe i pulsanti Installa e Accedi. */
  A.blockHTML = z => `<div class="az-block" role="alertdialog" aria-modal="true" aria-busy="true" aria-labelledby="az-bt"><div class="az-bbox"><b id="az-bt">${t('Un momento…')}</b><div class="az-prog" role="progressbar" aria-label="${esc(t('Operazione in corso'))}"></div><div class="muted small" aria-live="polite">${esc(z.feedback || t('Leggo organizzazioni e progetti dal tuo account Azure DevOps…'))}</div></div></div>`;

  /** Invio nella casella o nel messaggio: l'id da collegare (0 = niente). Con un numero scritto l'elenco puo' essere ancora quello
      di prima: la voce evidenziata vale solo se concorda col numero (da 4 cifre in su: uguale, o scelta con le frecce). */
  A.enterId = (list, sel, typed) => {
    const wi = list && list.length ? list[Math.min(sel, list.length - 1)] : null;
    if (!/^\d{1,9}$/.test(typed)) return wi ? wi.id : 0;
    const id = wi ? String(wi.id) : '';
    return id.startsWith(typed) && (typed.length < 4 || sel > 0 || id === typed) ? wi.id : +typed;
  };

  /** Eventi della vista Changes. getState() = snapshot corrente; msg() = textarea del messaggio; flush() = manda subito il testo in attesa. */
  A.wire = (root, getState, msg, flush) => {
    const send = U.bridge.send;
    A.autoRecheck(root, getState);
    let boxTimer = 0;
    const link = id => { clearTimeout(boxTimer); flush(); A.sel = 0; send('azLink', { id: +id, text: msg().value }); };
    const find = () => { const i = root.querySelector('#az-id'); const v = i ? i.value.trim().replace(/^#/, '') : ''; if (/^\d{1,9}$/.test(v)) { i.value = ''; link(v); } };
    root.addEventListener('click', e => {
      if (e.target.closest('[data-az-find]')) { find(); return; }
      if (e.target.closest('[data-az-apply]')) { send('azApplyState'); return; }
      const u = e.target.closest('[data-az-unlink]'); if (u) { flush(); send('azUnlink', { id: +u.dataset.azUnlink, text: msg().value }); return; }
      const p = e.target.closest('[data-az-pick]'); if (p) { link(p.dataset.azPick); msg().focus(); return; }
      const clear = !!e.target.closest('[data-az-clearpat]');
      if (clear || e.target.closest('[data-az-check]')) { A.check(root, getState, clear); return; }
      if (e.target.closest('[data-az-mc]')) { flush(); send('azMergeClose', { text: msg().value }); return; }
      const bs = e.target.closest('[data-az-bset]'); if (bs) { send('azBranchSet', { role: 'workitem', id: +bs.dataset.azBset }); return; }
      if (e.target.closest('[data-az-bnum]')) { A.bnum(); return; }
      if (e.target.closest('[data-az-signin]')) {
        const v = id => (root.querySelector(id) || { value: '' }).value;
        send('azCheck', { org: v('#az-org'), project: v('#az-proj'), pat: '', auth: 'sso', clientId: v('#az-cid'), tenant: v('#az-ten') });
        send('azSignIn');
        return;
      }
      const cp = e.target.closest('[data-az-copy]'); if (cp) { A.copy(cp.dataset.azCopy); U.toast && U.toast(t('Comando copiato')); return; }
      if (e.target.closest('[data-az-patpage]')) send('azOpenPatPage', { org: (root.querySelector('#az-org') || { value: '' }).value });
    });
    const boxSuggest = () => { clearTimeout(boxTimer); boxTimer = setTimeout(() => { const i = root.querySelector('#az-id'); if (i) { A.sel = 0; send('azBoxSuggest', { query: i.value }); } }, 150); };
    root.addEventListener('input', e => {
      if (e.target.closest && e.target.closest('#azw') && e.target.matches('input[type=text],input[type=password]')) e.target.dataset.dirty = '1';
      if (e.target.id === 'az-id') { A.sel = 0; boxSuggest(); }
      // mentre si cerca il work item il testo parte subito: il backend mette l'intestazione sul testo di adesso
      else if (e.target === msg() && ((getState() || {}).azure || {}).busy) { flush(); send('setCommitText', { text: e.target.value }); }
    });
    root.addEventListener('focusin', e => { if (e.target.id === 'az-id' && !A.refocus) boxSuggest(); });
    root.addEventListener('change', e => {
      if (e.target.dataset && e.target.closest && e.target.closest('#azw')) e.target.dataset.dirty = '';   // inviato al backend: da ora vale il suo valore
      if (e.target.id === 'az-state') send('azState', { state: e.target.value });
      else if (e.target.id === 'az-linkrev') send('azLinkRev', { on: e.target.checked });
      else if (e.target.id === 'az-comment') send('azComment', { on: e.target.checked });
      else if (e.target.name === 'az-auth') { A.authPick = e.target.value; A.render(root, getState().azure); A.discover(root, getState); }
      else if (e.target.id === 'az-org') A.discover(root, getState);
      else if (['az-proj', 'az-pat', 'az-cid', 'az-ten'].includes(e.target.id)) A.check(root, getState);   // salva e verifica da solo: niente pulsante da ricordare
      else if (e.target.dataset && e.target.dataset.azOpt) send('azOption', { key: e.target.dataset.azOpt, on: e.target.checked });
    });
    root.addEventListener('keydown', e => {
      const sg0 = getState() && getState().azure, inBox = e.target.id === 'az-id';
      if (inBox && e.key === 'Enter') { e.preventDefault(); const id = A.enterId(sg0 && sg0.suggest, A.sel, e.target.value.trim().replace(/^#/, '')); if (id) { e.target.value = ''; link(id); } return; }
      if (e.key === 'Escape') clearTimeout(boxTimer);   // la ricerca in attesa non riapre la tendina
      if (e.target.id === 'azp-id' && e.key === 'Enter') { e.preventDefault(); A.bnum(); return; }
      const az = getState() && getState().azure;
      if (az && az.pick && e.key === 'Escape') { e.preventDefault(); send('azBranchClose'); return; }
      if (az && az.wizard && e.key === 'Escape') { e.preventDefault(); send('azWizardClose'); return; }
      if ((e.target !== msg() && !inBox) || !az || !az.suggest || !az.suggest.length) return;
      const n = az.suggest.length;
      if (e.key === 'ArrowDown' || e.key === 'ArrowUp') { e.preventDefault(); A.sel = (Math.min(A.sel, n - 1) + (e.key === 'ArrowDown' ? 1 : n - 1)) % n; A.render(root, az); }
      else if (e.key === 'Enter' && !inBox && !e.ctrlKey && !e.metaKey) { const m = /(?:^|\s)#(\d{1,9})$/.exec(msg().value); if (m) { e.preventDefault(); link(A.enterId(az.suggest, A.sel, m[1])); } }
      else if (e.key === 'Escape') { e.preventDefault(); A.sel = 0; send('azSuggestClose'); }
    }, true);
  };

  /** Salva i campi della procedura e rifa' i controlli (pulsante Verifica, campo cambiato, ritorno nella finestra). */
  A.check = (root, getState, clearPat) => {
    A.quiet = false;
    const v = id => (root.querySelector(id) || { value: '' }).value, z = (getState().azure || {}).wizard;
    if (!z) return;
    U.bridge.send('azCheck', { org: v('#az-org'), project: v('#az-proj'), pat: clearPat ? '__clear__' : v('#az-pat'), auth: A.auth(z), clientId: A.auth(z) === 'sso' ? v('#az-cid') : z.clientId, tenant: A.auth(z) === 'sso' ? v('#az-ten') : z.tenant });
    const pat = root.querySelector('#az-pat'); if (pat) pat.value = '';
  };

  /** Si sta aspettando qualcosa di esterno alla finestra (installazione di Azure CLI, az login nel browser, finestra di Windows). */
  A.waiting = z => !!z && ((A.auth(z) === 'cli' && !z.who) || (z.checks || []).some(c => c.ok === false && c.fix && ['install', 'login', 'signin'].includes(c.fix.action)));

  /** Dopo aver installato Azure CLI o fatto az login basta tornare qui: rilegge l'account da solo, senza riavvii e senza Verifica.
      Solo finche' si aspetta (poi si ferma), mai mentre si scrive in un campo, e senza salvare di nuovo i campi: solo la lettura dell'account. */
  A.autoRecheck = (root, getState) => {
    let last = 0;
    const idle = () => {
      const z = (getState().azure || {}).wizard;
      if (!z || z.busy || !A.waiting(z) || (typeof document !== 'undefined' && document.hidden) || Date.now() - last < 4000) return;
      const typing = root.querySelector('#azw [data-dirty="1"]') || (typeof document !== 'undefined' && document.activeElement && document.activeElement.closest && document.activeElement.closest('#azw') && /^(INPUT|TEXTAREA)$/.test(document.activeElement.tagName));
      if (typing) return;
      last = Date.now(); A.discover(root, getState); A.quiet = true;
    };
    if (w.addEventListener) w.addEventListener('focus', idle);
    if (typeof w.setInterval === 'function') w.setInterval(idle, 6000);
  };

  A.bnum = () => { const i = document.getElementById('azp-id'), v = i ? i.value.trim().replace(/^#/, '') : ''; if (/^\d{1,9}$/.test(v)) U.bridge.send('azBranchSet', { role: 'workitem', id: +v }); };

  /** Rilegge organizzazioni e progetti con il modo di accesso e l'organizzazione scritti (tendine). */
  A.discover = (root, getState) => {
    const v = id => (root.querySelector(id) || { value: '' }).value, z = (getState().azure || {}).wizard || {}, a = A.auth(z);
    A.quiet = false;
    U.bridge.send('azDiscover', { org: v('#az-org'), auth: a, clientId: a === 'sso' ? v('#az-cid') : (z.clientId || ''), tenant: a === 'sso' ? v('#az-ten') : (z.tenant || '') });
  };
  A.copy = text => {
    const fb = () => { const a = document.createElement('textarea'); a.value = text; a.style.cssText = 'position:fixed;opacity:0;left:-1000px'; document.body.appendChild(a); a.select(); try { document.execCommand('copy'); } catch (e) { /* niente */ } a.remove(); };
    try { if (navigator.clipboard && navigator.clipboard.writeText) { navigator.clipboard.writeText(text).catch(fb); return; } } catch (e) { /* ripiego */ }
    fb();
  };

  /** Ridisegna riga, tendina e procedura (chiamata dal render di Changes). */
  A.render = (root, az) => {
    const row = root.querySelector('#azr'), sug = root.querySelector('#azs'), wiz = document.getElementById('azw'), pk = document.getElementById('azp');
    if (pk) {
      const was = !!pk.__open, open = !!(az && az.ready && az.pick), keep = pk.querySelector('#azp-id'), v = keep ? keep.value : '';
      U.setHTML(pk, A.pickHTML(az));
      const n = pk.querySelector('#azp-id'); if (n) { n.value = v; if (open && !was) n.focus(); }
      pk.__open = open;
    }
    if (row) {
      const nLinked = az && az.linked ? az.linked.length : 0, cleared = A.hadLinked > 0 && nLinked === 0;   // messaggio svuotato (commit fatto): la casella riparte vuota
      A.hadLinked = nLinked;
      const keep = row.querySelector('#az-id'), v = cleared ? '' : keep ? keep.value : '', had = keep && document.activeElement === keep;
      if (U.setHTML(row, A.commitHTML(az))) { const n = row.querySelector('#az-id'); if (n) { n.value = v; if (had) { A.refocus = true; n.focus(); A.refocus = false; } } }
    }
    if (sug) { if (!(az && az.suggest && az.suggest.length)) A.sel = 0; U.setHTML(sug, A.suggestHTML(az)); }
    if (wiz) {
      const typed = 'input[type=text],input[type=password]';   // anche il token incollato sopravvive al ridisegno
      // Si tiene solo cio' che l'utente sta scrivendo (campo modificato e non ancora inviato, o col cursore dentro):
      // gli altri campi seguono il backend, che puo' aver scelto da solo organizzazione e progetto.
      const keep = {}; wiz.querySelectorAll(typed).forEach(i => { if (i.dataset.dirty === '1' || i === document.activeElement) keep[i.id] = i.value; });
      const was = !!wiz.__open, open = !!(az && az.wizard);
      if (U.setHTML(wiz, A.wizardHTML(az)) && was) wiz.querySelectorAll(typed).forEach(i => { if (keep[i.id] != null) { i.value = keep[i.id]; i.dataset.dirty = '1'; } });
      if (open && !was) { A.authPick = null; U.setHTML(wiz, A.wizardHTML(az)); const h = wiz.querySelector('#az-org'); if (h) h.focus(); }
      wiz.__open = open;
    }
  };
})(window);
