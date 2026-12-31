using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using Microsoft.VisualStudio;
using Microsoft.VisualStudio.Shell;
using Microsoft.VisualStudio.Shell.Interop;
using SVNAssist.Scc;

namespace SVNAssist.Host
{
    /// <summary>
    /// SVNAssist come provider di source control di VS, solo per i glifi di stato in Solution Explorer (niente comandi).
    /// Si attiva se la solution e' dentro una working copy SVN e l'opzione e' accesa. Lo stato arriva dal backend
    /// (stessa cache della finestra Changes): GetSccGlyph legge solo la cache in memoria, mai svn sul thread UI.
    /// </summary>
    [Guid(Ids.SccServiceGuid), ComVisible(true)]
    public sealed class SvnSccService : IVsSccProvider, IVsSccManager2
    {
        private readonly SVNAssistPackage _pkg;
        private volatile Dictionary<string, string> _states = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        private string _dir, _root, _paintedRoot;
        private bool _active;
        private int _glyphGen;

        internal SvnSccService(SVNAssistPackage pkg) { _pkg = pkg; }

        /// <summary>Radice della working copy associata alla solution corrente (puo' essere null).</summary>
        internal string Root => _root;

        /// <summary>Lo stato SCC in cache e' stato aggiornato dal backend.</summary>
        internal event Action StatesUpdated;

        private static bool IsUnderPath(string root, string path)
        {
            if (string.IsNullOrEmpty(root) || string.IsNullOrEmpty(path)) return false;
            var r = root.TrimEnd('\\', '/');
            var p = path.TrimEnd('\\', '/');
            if (!p.StartsWith(r, StringComparison.OrdinalIgnoreCase)) return false;
            return p.Length == r.Length || p[r.Length] == '\\' || p[r.Length] == '/';
        }

        internal bool IsUnderWorkingCopyRoot(string path) => IsUnderPath(_root, path);

        // ---- attivazione (thread UI) ----

        /// <summary>Radice della working copy (cartella con .svn) che contiene dir, null se non c'e'.</summary>
        internal static string FindWorkingCopyRoot(string dir)
        {
            try { for (var d = dir; !string.IsNullOrEmpty(d); d = Path.GetDirectoryName(d)) if (Directory.Exists(Path.Combine(d, ".svn"))) return d; }
            catch (Exception ex) { Log.Write("scc root: " + ex.Message); }
            return null;
        }

        /// <summary>Solution aperta/chiusa o opzione cambiata: attiva o disattiva il provider.</summary>
        internal void Reevaluate(string solutionDir)
        {
            ThreadHelper.ThrowIfNotOnUIThread();
            if (solutionDir != null) _dir = solutionDir;
            var newRoot = _pkg.Options.ShowSccGlyphs ? FindWorkingCopyRoot(_dir) : null;
            if (!string.Equals(_root, newRoot, StringComparison.OrdinalIgnoreCase))
                _paintedRoot = null;
            _root = newRoot;
            try
            {
                var reg = ((IServiceProvider)_pkg).GetService(typeof(IVsRegisterScciProvider)) as IVsRegisterScciProvider;
                if (reg == null) return;
                if (_root != null && !_active) reg.RegisterSourceControlProvider(new Guid(Ids.SccProviderGuid));
                else if (_root == null && _active) reg.RegisterSourceControlProvider(Guid.Empty); // GUID nullo = nessun provider
            }
            catch (Exception ex) { Log.Write("scc register: " + ex.Message); }
        }

        public int SetActive()
        {
            _active = true;
            _paintedRoot = null;
            Log.Write("scc: provider attivo, radice " + _root);
            if (!_pkg.IsSolutionLoading)
                _pkg.Host.StartSccAsync().FileAndForget("SVNAssist/scc");
            return VSConstants.S_OK;
        }

        public int SetInactive() { _active = false; _paintedRoot = null; Log.Write("scc: provider disattivato"); return VSConstants.S_OK; }

        public int AnyItemsUnderSourceControl(out int pfResult) { pfResult = _active && _root != null ? 1 : 0; return VSConstants.S_OK; }

        // ---- stato (cache) ----

        /// <summary>Nuovo stato dal backend (qualsiasi thread): aggiorna la cache differenziale e ridisegna i glifi a batch.</summary>
        internal void SetStates(Dictionary<string, string> states)
        {
            var next = new Dictionary<string, string>(states, StringComparer.OrdinalIgnoreCase);
            var prev = _states;
            var root = _root;
            bool same = string.Equals(_paintedRoot, root, StringComparison.OrdinalIgnoreCase)
                && prev.Count == next.Count
                && prev.All(kv => next.TryGetValue(kv.Key, out var v) && string.Equals(v, kv.Value, StringComparison.Ordinal));

            _states = next;
            try { StatesUpdated?.Invoke(); } catch (Exception ex) { Log.Write("scc updated event: " + ex.Message); }
            if (same) return;

            var gen = System.Threading.Interlocked.Increment(ref _glyphGen);
            _paintedRoot = root;
            _pkg.JoinableTaskFactory.RunAsync(async () =>
            {
                await _pkg.JoinableTaskFactory.SwitchToMainThreadAsync();
                if (gen != System.Threading.Volatile.Read(ref _glyphGen)) return;
                // I progetti SDK-style non si registrano da soli dopo l'attivazione: si scorrono quelli caricati.
                var sol = ((IServiceProvider)_pkg).GetService(typeof(SVsSolution)) as IVsSolution;
                var none = Guid.Empty;
                if (sol == null || sol.GetProjectEnum((uint)__VSENUMPROJFLAGS.EPF_LOADEDINSOLUTION, ref none, out var en) != VSConstants.S_OK) return;
                var projects = new List<IVsSccProject2>();
                var h = new IVsHierarchy[1];
                while (en.Next(1, h, out var n) == VSConstants.S_OK && n == 1)
                {
                    if (!(h[0] is IVsSccProject2 sccProj)) continue;
                    if (!string.IsNullOrEmpty(root) && h[0] is IVsProject p && p.GetMkDocument(VSConstants.VSITEMID_ROOT, out var doc) == VSConstants.S_OK
                        && !string.IsNullOrEmpty(doc) && Path.IsPathRooted(doc) && !IsUnderPath(root, doc))
                        continue;
                    projects.Add(sccProj);
                }

                const int BatchSize = 8;
                for (int i = 0; i < projects.Count; i++)
                {
                    if (gen != System.Threading.Volatile.Read(ref _glyphGen)) return;
                    try { projects[i].SccGlyphChanged(0, null, null, null); } catch (Exception ex) { Log.Write("scc glyph: " + ex.Message); }
                    if ((i + 1) % BatchSize == 0)
                        await System.Threading.Tasks.Task.Yield();
                }
            }).FileAndForget("SVNAssist/sccglyphs");
        }

        internal bool Active => _active;

        /// <summary>True se il provider e' attivo e la cache dice che il percorso e' non versionato ('?'); cache vuota = false (voce nascosta).</summary>
        internal bool IsUnversioned(string path) =>
            _active && !string.IsNullOrEmpty(path) && _states.TryGetValue(path.TrimEnd('\\', '/'), out var s) && s == "Unversioned";

        /// <summary>True se il provider e' attivo e la cache dice che il percorso e' modificato, sostituito o in conflitto (diff BASE ⇄ working copy).</summary>
        internal bool IsModified(string path) =>
            _active && !string.IsNullOrEmpty(path) && _states.TryGetValue(path.TrimEnd('\\', '/'), out var s)
            && (s == "Modified" || s == "Replaced" || s == "Conflicted");

        /// <summary>True se il provider e' attivo e la cache dice che il file e' in conflitto (InfoBar sul documento aperto).</summary>
        internal bool IsConflicted(string path) =>
            _active && !string.IsNullOrEmpty(path) && _states.TryGetValue(path.TrimEnd('\\', '/'), out var s) && s == "Conflicted";

        private SccGlyph GlyphOf(string path)
        {
            var r = _root;
            if (r == null || string.IsNullOrEmpty(path)) return SccGlyph.None;
            path = path.TrimEnd('\\', '/');
            if (!IsUnderPath(r, path)) return SccGlyph.None;
            if (_states.TryGetValue(path, out var s)) return SccGlyphMap.For(s);
            // svn status riporta solo la cartella non versionata, non il contenuto: lo stato si eredita
            for (var d = System.IO.Path.GetDirectoryName(path); d != null && IsUnderPath(r, d); d = System.IO.Path.GetDirectoryName(d))
            {
                if (_states.TryGetValue(d, out var parent) && parent == "Unversioned") return SccGlyph.Unversioned;
                if (d.Length <= r.TrimEnd('\\', '/').Length) break;
            }
            return SccGlyph.Normal; // assente = nessuna modifica
        }

        // ---- IVsSccManager2 ----

        public int RegisterSccProject(IVsSccProject2 pscp2Project, string pszSccProjectName, string pszSccAuxPath, string pszSccLocalPath, string pszProvider)
        {
            return VSConstants.S_OK;
        }

        public int UnregisterSccProject(IVsSccProject2 pscp2Project) => VSConstants.S_OK;

        public int IsInstalled(out int pbInstalled) { pbInstalled = 1; return VSConstants.S_OK; }

        public int GetSccGlyph(int cFiles, string[] rgpszFullPaths, VsStateIcon[] rgsiGlyphs, uint[] rgdwSccStatus)
        {
            for (int i = 0; i < cFiles; i++)
            {
                var g = GlyphOf(rgpszFullPaths[i]);
                rgsiGlyphs[i] = Icon(g);
                if (rgdwSccStatus != null) rgdwSccStatus[i] = g == SccGlyph.None ? 0u : 1u; // SCC_STATUS_CONTROLLED
            }
            return VSConstants.S_OK;
        }

        // Icone standard di VS: IVsSccGlyphs (icone custom come "?" di Git) non e' stato richiesto dalla shell in prova, vedi docs/host.md.
        private static VsStateIcon Icon(SccGlyph g)
        {
            switch (g)
            {
                case SccGlyph.Normal: return VsStateIcon.STATEICON_CHECKEDIN;
                case SccGlyph.Modified: return VsStateIcon.STATEICON_CHECKEDOUT;
                case SccGlyph.Added: return VsStateIcon.STATEICON_EDITABLE;
                case SccGlyph.Unversioned: return VsStateIcon.STATEICON_ORPHANED;
                case SccGlyph.Conflict: return VsStateIcon.STATEICON_DISABLED;
                case SccGlyph.Deleted: return VsStateIcon.STATEICON_READONLY;
                default: return VsStateIcon.STATEICON_NOSTATEICON;
            }
        }

        public int GetSccGlyphFromStatus(uint dwSccStatus, VsStateIcon[] psiGlyph)
        {
            psiGlyph[0] = VsStateIcon.STATEICON_NOSTATEICON;
            return VSConstants.S_OK;
        }

        public int BrowseForProject(out string pbstrDirectory, out int pfOK) { pbstrDirectory = null; pfOK = 0; return VSConstants.E_NOTIMPL; }

        public int CancelAfterBrowseForProject() => VSConstants.E_NOTIMPL;
    }
}
