'use strict';
/* Scorciatoie di modifica come in Windows nei campi di testo (input e textarea).
   Visual Studio puo' intercettare alcuni tasti prima della pagina: dopo il tasto (setTimeout 0) si guarda se il browser ha
   cambiato testo o selezione; se non e' successo nulla, lo fa la pagina. Dove il browser funziona, questo codice non cambia niente.
   Tasti: Home/Fine, Ctrl+Home/Fine (textarea), Ctrl+Sinistra/Destra (parola), Ctrl+Backspace/Canc (cancella parola), Ctrl+A,
   Ctrl+Z / Ctrl+Y / Ctrl+Maiusc+Z (annulla, ripeti), Ctrl+X/C/V e Ctrl+Ins / Maiusc+Ins / Maiusc+Canc (appunti).
   Con Maiusc la selezione si estende. Parola = come Windows: lettere/cifre/_ insieme, la punteggiatura a gruppi, poi gli spazi. */
(function (w) {
  const U = w.SVNUI = w.SVNUI || { views: {} };
  const cls = c => /\s/.test(c) ? 0 : /[\p{L}\p{N}_]/u.test(c) ? 1 : 2;   // 0 spazio, 1 parola, 2 punteggiatura
  const wordLeft = (v, p) => { while (p > 0 && cls(v[p - 1]) === 0) p--; if (p > 0) { const k = cls(v[p - 1]); while (p > 0 && cls(v[p - 1]) === k) p--; } return p; };
  const wordRight = (v, p) => { if (p < v.length) { const k = cls(v[p]); if (k) while (p < v.length && cls(v[p]) === k) p++; } while (p < v.length && cls(v[p]) === 0) p++; return p; };
  // Cosa fare per un tasto: {to} sposta il cursore (estremo mobile) | {del:[da,a]} cancella | {all:true} seleziona tutto | null
  U.editKey = (key, ctrl, v, start, end, fwd, multi) => {
    const pos = fwd ? end : start, collapsed = start === end;
    switch (key) {
      case 'Home': return { to: ctrl || !multi || !pos ? 0 : v.lastIndexOf('\n', pos - 1) + 1 };
      case 'End': return { to: ctrl || !multi ? v.length : (i => i < 0 ? v.length : i)(v.indexOf('\n', pos)) };
      case 'ArrowLeft': return ctrl ? { to: wordLeft(v, pos) } : null;
      case 'ArrowRight': return ctrl ? { to: wordRight(v, pos) } : null;
      case 'Backspace': return ctrl ? (collapsed ? { del: [wordLeft(v, pos), pos] } : { del: [start, end] }) : null;
      case 'Delete': return ctrl ? (collapsed ? { del: [pos, wordRight(v, pos)] } : { del: [start, end] }) : null;
      case 'a': case 'A': return ctrl ? { all: true } : null;
    }
    return null;
  };
  // Annulla/ripeti e appunti: 'undo' | 'redo' | 'copy' | 'cut' | 'paste' | null
  U.clipKey = (key, ctrl, shift) => {
    const k = key.length === 1 ? key.toLowerCase() : key;
    if (ctrl && !shift) return { c: 'copy', x: 'cut', v: 'paste', z: 'undo', y: 'redo', Insert: 'copy' }[k] || null;
    if (ctrl && shift) return k === 'z' ? 'redo' : null;
    if (shift) return k === 'Insert' ? 'paste' : k === 'Delete' ? 'cut' : null;
    return null;
  };
  // Sostituisce [a,b) con text passando dal comando del browser, cosi' resta nella cronologia di Ctrl+Z e il browser avvisa con "input";
  // se il comando non c'e' o non riesce, scrive il valore e manda "input" a mano.
  const replace = (el, a, b, text) => {
    el.setSelectionRange(a, b);
    let ok = false; try { ok = text ? document.execCommand('insertText', false, text) : document.execCommand('delete'); } catch (x) { /* ripiego sotto */ }
    if (!ok) { el.setRangeText(text, a, b, 'end'); el.dispatchEvent(new Event('input', { bubbles: true })); }
  };
  const seen = {};   // eventi del browser visti dopo l'ultimo tasto: se c'e' copy/cut/paste/input, il browser ha gia' fatto
  for (const n of ['copy', 'cut', 'paste', 'input']) document.addEventListener(n, () => { seen[n] = true; }, true);
  document.addEventListener('keydown', e => {
    const el = e.target, ctrl = e.ctrlKey; if (e.defaultPrevented || e.altKey || e.metaKey) return;
    if (!el || typeof el.selectionStart !== 'number' || el.disabled) return;   // non e' un campo di testo (o tipo senza selezione: number, email...)
    const clip = U.clipKey(e.key, ctrl, e.shiftKey);
    if ((clip === 'copy' || clip === 'cut') && el.type === 'password') return;   // il browser non copia le password (token, API key): nemmeno noi
    if (clip) { if (el.readOnly && clip !== 'copy') return; }
    else if (e.key === 'Backspace' || e.key === 'Delete') { if (!ctrl || el.readOnly) return; }
    else if (e.key === 'a' || e.key === 'A') { if (!ctrl || e.shiftKey) return; }
    else if (e.key === 'ArrowLeft' || e.key === 'ArrowRight') { if (!ctrl) return; }
    else if (e.key !== 'Home' && e.key !== 'End') return;
    let before; try { before = [el.selectionStart, el.selectionEnd, el.selectionDirection, el.value]; } catch (x) { return; }
    for (const k in seen) delete seen[k];
    setTimeout(() => {
      if (e.defaultPrevented || !el.isConnected || el.selectionStart !== before[0] || el.selectionEnd !== before[1] || el.value !== before[3]) return;   // l'ha gestito il browser o un elenco della pagina
      const [s, en, dir, v] = before, fwd = dir !== 'backward';
      if (clip) {
        if (clip === 'undo' || clip === 'redo') { if (!seen.input) try { document.execCommand(clip); } catch (x) { /* niente da fare */ } return; }
        if (seen[clip]) return;
        if (clip === 'paste') {
          if (navigator.clipboard && navigator.clipboard.readText) navigator.clipboard.readText().then(t => { if (t && el.isConnected && (document.activeElement || el) === el) { const one = el.tagName !== 'TEXTAREA'; replace(el, el.selectionStart, el.selectionEnd, one ? t.replace(/\s*[\r\n]+\s*/g, ' ') : t); } }).catch(() => { /* appunti non accessibili */ });
          return;
        }
        if (s === en) return;   // niente selezionato: niente da copiare o tagliare
        U.copyText(v.slice(s, en)); if (clip === 'cut') replace(el, s, en, '');
        return;
      }
      const r = U.editKey(e.key, ctrl, v, s, en, fwd, el.tagName === 'TEXTAREA'); if (!r) return;
      if (r.all) { if (s !== 0 || en !== v.length) el.setSelectionRange(0, v.length); return; }
      if (r.del) { const [a, b] = r.del; if (a !== b) replace(el, a, b, ''); return; }
      const pos = fwd ? en : s; if (r.to === pos && s === en) return;
      if (!e.shiftKey) el.setSelectionRange(r.to, r.to);
      else { const a = fwd ? s : en; el.setSelectionRange(Math.min(a, r.to), Math.max(a, r.to), r.to < a ? 'backward' : 'forward'); }
    }, 0);
  }, true);
})(typeof window !== 'undefined' ? window : globalThis);
