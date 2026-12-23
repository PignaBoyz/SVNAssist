using System;
using System.Collections.Generic;
using System.IO;
using Microsoft.VisualStudio;
using Microsoft.VisualStudio.Editor;
using Microsoft.VisualStudio.Shell;
using Microsoft.VisualStudio.Shell.Interop;
using Microsoft.VisualStudio.Text;
using Microsoft.VisualStudio.Text.Differencing;
using Microsoft.VisualStudio.Text.Editor;
using SVNAssist.Navigation;

namespace SVNAssist.Host
{
    /// <summary>
    /// Annulla blocchi o righe scrivendo nel buffer dell'editor (una sola voce di Ctrl+Z) e poi salva, come Git in VS.
    /// Usa le differenze gia' mostrate: rifarle con svn diff darebbe blocchi diversi da quelli che l'utente vede.
    /// </summary>
    internal static class DiffRevert
    {
        /// <summary>File di lavoro se il viewer e' un nostro "BASE ⇄ working copy" (sinistra in ...\SVNAssist\diff\..\BASE), altrimenti null: tra due revisioni o in un diff di Git non c'e' nulla da annullare.</summary>
        internal static string WorkingFile(IDifferenceBuffer buffer, ITextDocumentFactoryService documents)
        {
            if (buffer?.BaseLeftBuffer == null || buffer.BaseRightBuffer == null) return null;
            if (!documents.TryGetTextDocument(buffer.BaseLeftBuffer, out var left) || !documents.TryGetTextDocument(buffer.BaseRightBuffer, out var right)) return null;
            return IsDiffTemp(left.FilePath) && string.Equals(Path.GetFileName(Path.GetDirectoryName(left.FilePath)), "BASE", StringComparison.OrdinalIgnoreCase) && !IsDiffTemp(right.FilePath)
                ? right.FilePath : null;
        }

        private static bool IsDiffTemp(string path) => path != null && path.IndexOf(@"\SVNAssist\diff\", StringComparison.OrdinalIgnoreCase) >= 0;

        /// <summary>
        /// Annulla le differenze toccate dalla selezione (o dal cursore) di una vista del diff: sinistra, destra o in linea.
        /// Con <paramref name="only"/> si guarda solo quel blocco. False = niente di selezionato.
        /// </summary>
        internal static bool RevertSelection(IDifferenceViewer viewer, ITextView view, IVsEditorAdaptersFactoryService adapters, Difference only = null)
        {
            var diff = viewer.DifferenceBuffer.CurrentSnapshotDifference;
            if (diff == null) return false;
            var isRight = view == viewer.RightView;
            var (left, right) = (Lines(view, diff.LeftBufferSnapshot), Lines(view, diff.RightBufferSnapshot));
            var edits = new List<(int, int, string)>();
            string work = diff.RightBufferSnapshot.GetText(), baseText = diff.LeftBufferSnapshot.GetText();
            foreach (var d in diff.LineDifferences)
            {
                if (only != null && !ReferenceEquals(only, d)) continue;
                int from = int.MaxValue, to = -1;
                if (d.Right.Length == 0 && isRight && right is var (r0, r1) && r0 <= d.Right.Start && r1 >= d.Right.Start - 1) (from, to) = (0, int.MaxValue); // cancellazione: basta sfiorarla
                if (d.Right.Length > 0 && right is var (a, z) && a < d.Right.End && z >= d.Right.Start) (from, to) = (a, z);
                if (left is var (la, lz) && la < d.Left.End && lz >= d.Left.Start)
                {
                    // riga vecchia → riga nuova nella stessa posizione del blocco
                    int Map(int l) => d.Right.Start + Math.Min(Math.Max(l - d.Left.Start, 0), Math.Max(d.Right.Length - 1, 0));
                    (from, to) = (Math.Min(from, Map(la)), Math.Max(to, Map(lz)));
                }
                if (to < 0) continue;
                if (ChangeBars.RevertEdit(work, baseText, d.Left.Start, d.Left.Length, d.Right.Start, d.Right.Length, from, to) is var (start, length, text)) edits.Add((start, length, text));
            }
            return edits.Count > 0 && Apply(diff.RightBufferSnapshot, viewer.DifferenceBuffer.BaseRightBuffer, edits, adapters);
        }

        internal static bool RevertBlock(IDifferenceViewer viewer, Difference d, IVsEditorAdaptersFactoryService adapters)
        {
            var diff = viewer.DifferenceBuffer.CurrentSnapshotDifference;
            var edit = ChangeBars.RevertEdit(diff.RightBufferSnapshot.GetText(), diff.LeftBufferSnapshot.GetText(), d.Left.Start, d.Left.Length, d.Right.Start, d.Right.Length);
            return edit is var (start, length, text) && Apply(diff.RightBufferSnapshot, viewer.DifferenceBuffer.BaseRightBuffer, new[] { (start, length, text) }, adapters);
        }

        /// <summary>Righe selezionate della vista (senza selezione quella del cursore) che appartengono a <paramref name="side"/>, 0-based; null se nessuna.</summary>
        private static (int First, int Last)? Lines(ITextView view, ITextSnapshot side)
        {
            var span = view.Selection.StreamSelectionSpan.SnapshotSpan;
            int first = span.Start.GetContainingLine().LineNumber, last = span.End.GetContainingLine().LineNumber;
            if (last > first && span.End == span.End.GetContainingLine().Start) last--; // selezione che finisce a inizio riga: quella riga non e' inclusa
            int from = int.MaxValue, to = -1;
            for (var i = first; i <= last; i++)
            {
                var start = span.Snapshot.GetLineFromLineNumber(i).Start;
                if (!(view.BufferGraph.MapDownToSnapshot(start, PointTrackingMode.Positive, side, PositionAffinity.Successor) is SnapshotPoint p)) continue;
                var line = p.GetContainingLine().LineNumber;
                from = Math.Min(from, line);
                to = Math.Max(to, line);
            }
            return to < 0 ? ((int, int)?)null : (from, to);
        }

        /// <summary>Applica le sostituzioni in una sola modifica e salva il documento. Eccezione (mostrata all'utente) se non si puo' scrivere.</summary>
        internal static bool Apply(ITextSnapshot work, ITextBuffer document, IEnumerable<(int Start, int Length, string Text)> edits, IVsEditorAdaptersFactoryService adapters)
        {
            ThreadHelper.ThrowIfNotOnUIThread();
            if (work != work.TextBuffer.CurrentSnapshot) throw new InvalidOperationException(Loc.T("Il testo è appena cambiato: riprova."));
            using (var edit = work.TextBuffer.CreateEdit())
            {
                foreach (var (start, length, text) in edits)
                    if (!edit.Replace(start, length, text)) throw new InvalidOperationException(Loc.T("Il file è in sola lettura: la modifica non è stata annullata."));
                edit.Apply();
                if (edit.Canceled) throw new InvalidOperationException(Loc.T("Il file è in sola lettura: la modifica non è stata annullata."));
            }
            if (adapters.GetBufferAdapter(document) is IVsPersistDocData doc && doc.SaveDocData(VSSAVEFLAGS.VSSAVE_SilentSave, out _, out var canceled) is var hr && (hr != VSConstants.S_OK || canceled != 0))
                throw new InvalidOperationException(Loc.T("Righe annullate nell'editor, ma il file non è stato salvato."));
            return true;
        }
    }
}
