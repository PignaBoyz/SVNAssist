using System;
using System.ComponentModel.Composition;
using System.Threading.Tasks;
using System.Windows;
using Task = System.Threading.Tasks.Task;
using System.Windows.Controls;
using System.Windows.Media;
using Microsoft.VisualStudio.Imaging;
using Microsoft.VisualStudio.Imaging.Interop;
using Microsoft.VisualStudio.Editor;
using Microsoft.VisualStudio.Shell;
using Microsoft.VisualStudio.Text.Formatting;
using Microsoft.VisualStudio.Text;
using Microsoft.VisualStudio.Text.Differencing;
using Microsoft.VisualStudio.Text.Editor;
using Microsoft.VisualStudio.Utilities;
using Microsoft.VisualStudio.Threading;

namespace SVNAssist.Host
{
    /// <summary>
    /// Margine sinistro del pannello destro (o della vista in linea) di un diff BASE ⇄ working copy: un pulsante con l'icona "annulla"
    /// (KnownMonikers.Undo) accanto a ogni blocco modificato, come Git. Clic = annulla il blocco, o le sole righe selezionate al suo interno.
    /// Non usa il glyph margin (non e' detto che il diff lo mostri): e' un margine nostro con un Canvas ricalcolato a ogni layout.
    /// Nell'editor normale le barre (con la stessa voce di annullamento) sono di <see cref="ChangeMargin"/>.
    /// </summary>
    [Export(typeof(IWpfTextViewMarginProvider))]
    [Name(RevertMargin.MarginName)]
    [Order(After = PredefinedMarginNames.Glyph)]
    [MarginContainer(PredefinedMarginNames.Left)]
    [ContentType("text")] // senza, MEF scarta l'export e il margine non viene mai creato
    // Solo viste diff: evita di istanziare il margine per ogni editor di codice aperto in VS.
    [TextViewRole(DifferenceViewerRoles.RightViewTextViewRole)]
    [TextViewRole(DifferenceViewerRoles.UbiquitousRightViewTextViewRole)]
    [TextViewRole(DifferenceViewerRoles.InlineViewTextViewRole)]
    [TextViewRole(DifferenceViewerRoles.UbiquitousInlineViewTextViewRole)]
    [TextViewRole(DifferenceViewerRoles.DiffTextViewRole)]
    [TextViewRole(DifferenceViewerRoles.UbiquitousDiffTextViewRole)]
    internal sealed class RevertMarginProvider : IWpfTextViewMarginProvider
    {
        [Import] internal IWpfDifferenceViewerFactoryService Viewers { get; set; }
        [Import] internal ITextDocumentFactoryService Documents { get; set; }
        [Import] internal IVsEditorAdaptersFactoryService Adapters { get; set; }

        public IWpfTextViewMargin CreateMargin(IWpfTextViewHost host, IWpfTextViewMargin parent) => new RevertMargin(host.TextView, this);
    }

    internal sealed class RevertMargin : Canvas, IWpfTextViewMargin
    {
        internal const string MarginName = "SVNAssist.RevertMargin";
        private const double Size = 18;
        private static readonly bool LogMargin = string.Equals(Environment.GetEnvironmentVariable("SVNASSIST_LOG_MARGIN"), "1", StringComparison.Ordinal);
        private readonly IWpfTextView _view;
        private readonly RevertMarginProvider _p;
        private readonly bool _inline;
        private IDifferenceViewer _viewer;
        private IDifferenceBuffer _buffer;
        private double _lastViewportTop = double.NaN;
        private double _lastViewportHeight = double.NaN;
        private int _lastSnapshotVer = -1;
        private ISnapshotDifference _lastDiff;
        private bool _disposed;

        public RevertMargin(IWpfTextView view, RevertMarginProvider p)
        {
            _view = view; _p = p;
            _inline = view.Roles.Contains(DifferenceViewerRoles.InlineViewTextViewRole) || view.Roles.Contains(DifferenceViewerRoles.UbiquitousInlineViewTextViewRole);
            Width = Size; ClipToBounds = true;
            Background = Brushes.Transparent;
            Visibility = Visibility.Collapsed; // visibile solo nel pannello destro o in linea di un diff BASE ⇄ working copy
            // il viewer si registra nel servizio DOPO la creazione delle viste: proviamo solo dopo Loaded/ApplicationIdle senza ascoltare LayoutChanged sui non-diff
            Loaded += (s, e) => TryBindAndRefresh();
            if (SVNAssistPackage.Instance is SVNAssistPackage pkg)
            {
                pkg.JoinableTaskFactory.RunAsync(async () =>
                {
                    await Task.Yield();
                    await pkg.JoinableTaskFactory.SwitchToMainThreadAsync();
                    TryBindAndRefresh();
                }).FileAndForget("SVNAssist/RevertMargin/Bind");
            }
        }

        private string _lastLog;
        private void LogOnce(string msg) { if (!LogMargin || msg == _lastLog) return; _lastLog = msg; Log.Write("RevertMargin: " + msg); } // solo con SVNASSIST_LOG_MARGIN=1

        private void TryBindAndRefresh()
        {
            if (_disposed) return;
            if (_viewer == null)
            {
                IDifferenceViewer viewer;
                try { viewer = _p.Viewers.TryGetViewerForTextView(_view); } catch (Exception ex) { LogOnce("TryGetViewerForTextView: " + ex.Message); return; }
                // InlineView crea la vista se non esiste: la si chiede solo da una vista in linea
                if (viewer == null || (_inline ? viewer.InlineView : viewer.RightView) != _view || DiffRevert.WorkingFile(viewer.DifferenceBuffer, _p.Documents) == null)
                {
                    LogOnce("nessun pulsante: viewer " + (viewer == null ? "non trovato" : "di un'altra vista o non BASE ⇄ working copy") + "; ruoli: " + string.Join(",", _view.Roles));
                    Visibility = Visibility.Collapsed;
                    return;
                }
                _viewer = viewer;
                _view.LayoutChanged += OnLayout;
                _buffer = viewer.DifferenceBuffer;
                _buffer.SnapshotDifferenceChanged += OnDiffChanged;
            }
            Refresh();
        }

        private void OnLayout(object sender, TextViewLayoutChangedEventArgs e) => Refresh();

        private void OnDiffChanged(object sender, SnapshotDifferenceChangeEventArgs e)
        {
            _lastDiff = null;
            if (SVNAssistPackage.Instance is SVNAssistPackage pkg)
            {
                pkg.JoinableTaskFactory.RunAsync(async () =>
                {
                    await Task.Yield();
                    await pkg.JoinableTaskFactory.SwitchToMainThreadAsync();
                    TryBindAndRefresh();
                }).FileAndForget("SVNAssist/RevertMargin/DiffChanged");
            }
        }

        private void Refresh()
        {
            if (_disposed || _viewer == null || _buffer == null) return;
            Visibility = Visibility.Visible;
            var diff = _buffer.CurrentSnapshotDifference;
            if (diff == null) { Children.Clear(); LogOnce("viewer trovato, ma CurrentSnapshotDifference nullo"); return; }

            var ver = _view.TextSnapshot.Version.VersionNumber;
            if (ReferenceEquals(diff, _lastDiff)
                && ver == _lastSnapshotVer
                && Math.Abs(_view.ViewportTop - _lastViewportTop) < 0.01
                && Math.Abs(_view.ViewportHeight - _lastViewportHeight) < 0.01)
                return;

            _lastDiff = diff;
            _lastSnapshotVer = ver;
            _lastViewportTop = _view.ViewportTop;
            _lastViewportHeight = _view.ViewportHeight;

            Children.Clear();
            var zoom = _view.ZoomLevel / 100.0;
            int nDiffs = 0;
            if (LogMargin) { try { nDiffs = System.Linq.Enumerable.Count(diff.LineDifferences); } catch { } }

            foreach (var d in diff.LineDifferences)
            {
                // in linea le righe tolte si vedono e stanno sopra; a destra una cancellazione pura va sulla riga che segue il punto
                var (side, at) = _inline && d.Left.Length > 0 ? (diff.LeftBufferSnapshot, d.Left.Start) : (diff.RightBufferSnapshot, d.Right.Start);
                var pt = side.GetLineFromLineNumber(Math.Min(at, side.LineCount - 1)).Start;
                var mapped = _view.BufferGraph.MapUpToSnapshot(pt, PointTrackingMode.Positive, PositionAffinity.Successor, _view.TextSnapshot);
                if (mapped == null) continue;
                var line = _view.TextViewLines?.GetTextViewLineContainingBufferPosition(mapped.Value);
                if (line == null || line.VisibilityState == VisibilityState.Hidden || line.VisibilityState == VisibilityState.Unattached) continue;

                var icon = new CrispImage { Moniker = KnownMonikers.Undo, Width = 16, Height = 16 };
                var btn = new Button
                {
                    Content = icon, Width = Size, Height = Math.Min(Size, Math.Max(line.Height, 16)), Padding = new Thickness(0),
                    BorderThickness = new Thickness(0), Background = Brushes.Transparent, Cursor = System.Windows.Input.Cursors.Hand,
                    ToolTip = Loc.T("Annulla questa modifica (riporta a BASE), o solo le righe selezionate. Ctrl+Z la ripristina."), Focusable = false,
                };
                btn.Click += (s, e) => Revert(d);
                SetTop(btn, (line.Top - _view.ViewportTop) * zoom);
                Children.Add(btn);
            }
            if (LogMargin)
                LogOnce("viewer trovato, differenze " + nDiffs + ", pulsanti creati " + Children.Count + "; ruoli: " + string.Join(",", _view.Roles));
        }

        private void Revert(Difference d)
        {
            try
            {
                if (_view.Selection.IsEmpty || !DiffRevert.RevertSelection(_viewer, _view, _p.Adapters, only: d)) DiffRevert.RevertBlock(_viewer, d, _p.Adapters);
            }
            catch (Exception ex)
            {
                Log.Write("annulla blocco: " + ex);
                PromptDialog.Show(Loc.T("Errore: {0}", ex.Message), new[] { "OK" });
            }
        }

        // ---- IWpfTextViewMargin ----
        public FrameworkElement VisualElement => this;
        public double MarginSize => Size;
        public bool Enabled => true;
        public ITextViewMargin GetTextViewMargin(string marginName) => marginName == MarginName ? this : null;

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            _view.LayoutChanged -= OnLayout;
            if (_buffer != null) _buffer.SnapshotDifferenceChanged -= OnDiffChanged;
        }
    }
}
