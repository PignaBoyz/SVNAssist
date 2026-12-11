'use strict';
/* Utilita' condivise. Nessuna dipendenza esterna, nessun eval, nessun inline script (CSP stretta). */
(function (w) {
  const U = w.SVNUI = w.SVNUI || { views: {} };
  U.esc = s => String(s == null ? '' : s).replace(/[&<>"']/g, c => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;' }[c]));
  // icona dallo sprite SVG in index.html
  U.icon = (name, cls) => `<svg class="ic${cls ? ' ' + cls : ''}" aria-hidden="true" focusable="false"><use href="#i-${name}"/></svg>`;
  // attributi per un elemento che invia un comando: data-cmd + data-args (JSON)
  U.cmd = (name, args) => `data-cmd="${name}"${args ? ` data-args="${U.esc(JSON.stringify(args))}"` : ''}`;
  U.btn = (cls, label, icon, cmd, args, tip, extra) =>
    `<button type="button" class="${cls}" ${cmd ? U.cmd(cmd, args) : ''} title="${U.esc(tip || label)}" ${icon && !label ? `aria-label="${U.esc(tip)}"` : ''} ${extra || ''}>${icon ? U.icon(icon) : ''}${label ? `<span>${U.esc(label)}</span>` : ''}</button>`;
  // aggiorna innerHTML solo se cambia (evita di perdere focus/selezione)
  U.setHTML = (el, html) => { if (el && el.__h !== html) { el.__h = html; el.innerHTML = html; return true; } return false; };
  U.fmtDate = iso => { const d = new Date(iso); if (isNaN(d)) return String(iso || ''); const p = n => String(n).padStart(2, '0'); return `${d.getFullYear()}-${p(d.getMonth() + 1)}-${p(d.getDate())} ${p(d.getHours())}:${p(d.getMinutes())}`; };
  const SN = { M: 'Modificato', A: 'Aggiunto', D: 'Eliminato', C: 'Conflitto', '?': 'Non versionato', '!': 'Mancante', R: 'Sostituito', K: 'Bloccato (lock)' };
  U.statusName = c => (SN[c] ? U.t(SN[c]) : c);
  // Copia negli appunti (API del browser, ripiego execCommand); con `what` mostra il toast "Copiato: ..."
  U.copyText = (text, what) => {
    const fb = () => { const a = document.createElement('textarea'); a.value = text; a.setAttribute('readonly', ''); a.style.cssText = 'position:fixed;opacity:0;left:-1000px'; document.body.appendChild(a); a.select(); try { document.execCommand('copy'); } catch (e) { /* niente appunti */ } a.remove(); };
    try { if (navigator.clipboard && navigator.clipboard.writeText) navigator.clipboard.writeText(text).catch(fb); else fb(); } catch (e) { fb(); }
    if (what && U.toast) U.toast(U.t('Copiato: {0}', what));
  };
  U.stClass = s => 'st-' + (s === '?' ? 'U' : s === '!' ? 'X' : s);
})(typeof window !== 'undefined' ? window : globalThis);
