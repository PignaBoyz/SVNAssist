using System;
using System.ComponentModel.Composition;
using System.Linq;
using System.Text;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using Microsoft.VisualStudio.Editor;
using Microsoft.VisualStudio.Shell;
using Microsoft.VisualStudio.Shell.Interop;
using Microsoft.VisualStudio.Text;
using Microsoft.VisualStudio.Text.Differencing;
using Microsoft.VisualStudio.Text.Editor;
using Microsoft.VisualStudio.Text.Formatting;
using Microsoft.VisualStudio.Threading;
using Microsoft.VisualStudio.Utilities;
using SVNAssist.Navigation;
using Task = System.Threading.Tasks.Task;

namespace SVNAssist.Host
{
    /// <summary>
    /// Barre di modifica nell'editor come per Git: verde = righe aggiunte, blu = modificate, triangolo rosso = cancellate,
    /// rispetto alla BASE di SVN. La BASE si chiede al backend (svn export locale) solo quando cambia wc.db; il confronto
    /// e' in memoria, fuori dal thread UI, 400 ms dopo l'ultima modifica e solo per gli editor visibili. Un errore lascia
    /// il margine vuoto.
    /// shortcut: la modalita' leggera spenta vale per i file aperti dopo; ascoltare le opzioni se serve a caldo.
    /// </summary>
    [Export(typeof(IWpfTextViewMarginProvider))]
    [Name(ChangeMargin.MarginName)]
    [Order(After = PredefinedMarginNames.LeftSelection)]
    [MarginContainer(PredefinedMarginNames.Left)]
    [ContentType("text")]
    [TextViewRole(PredefinedTextViewRoles.PrimaryDocument)]
    internal sealed class ChangeMarginProvider : IWpfTextViewMarginProvider
    {
        [Import] internal ITextDocumentFactoryService Documents { get; set; }
        [Import] internal ITextDifferencingSelectorService Differencing { get; set; }
        [Import] internal IVsEditorAdaptersFactoryService Adapters { get; set; }

        public IWpfTextViewMargin CreateMargin(IWpfTextViewHost host, IWpfTextViewMargin parent)
        {
            try
            {
                var view = host.TextView;
                Log.Write("diag barre: richiesta margine, ruoli=" + string.Join(",", view.Roles));
                // nei diff (ruoli DIFF, LEFTDIFF, RIGHTDIFF...) ci sono gia' i colori del viewer e RevertMargin
                // confronto sui ruoli esatti: VS 2026 da' UBIDIFF e UBIRIGHTDIFF anche agli editor normali
                if (view.Roles.ContainsAny(new[] { DifferenceViewerRoles.DiffTextViewRole, DifferenceViewerRoles.LeftViewTextViewRole,
                    DifferenceViewerRoles.RightViewTextViewRole, "INLINEDIFF" })) { Log.Write("diag barre: saltato, vista diff"); return null; }
                if (!Documents.TryGetTextDocument(view.TextDataModel.DocumentBuffer, out var doc) || string.IsNullOrEmpty(doc.FilePath)) { Log.Write("diag barre: saltato, nessun documento o percorso"); return null; }
                var pkg = SVNAssistPackage.Instance; // null per i documenti ripristinati prima del caricamento del package
                if (pkg != null && pkg.Options.LightweightMode) { Log.Write("diag barre: saltato, modalita' leggera, " + doc.FilePath); return null; }
                if (!(pkg?.InWorkingCopy(doc.FilePath) ?? BlameMarginProvider.InWorkingCopy(doc.FilePath))) { Log.Write("diag barre: saltato, fuori da una working copy (package=" + (pkg != null) + "), " + doc.FilePath); return null; }
                Log.Write("diag barre: margine creato (package=" + (pkg != null) + "), " + doc.FilePath);
                return new ChangeMargin(view, doc, this);
            }
            catch (Exception ex) { Log.Write("barre di modifica: " + ex.Message); return null; }
        }
    }

    internal sealed class ChangeMargin : Canvas, IWpfTextViewMargin
    {
        internal const string MarginName = "SVNAssist.ChangeMargin";
        private const double MarginWidth = 6;
        private static readonly SemaphoreSlim Gate = new SemaphoreSlim(1, 1); // un solo svn alla volta, anche con molti file aperti
        private static readonly Brush AddedBrush = Frozen(0x57, 0xA6, 0x4A);
        private static readonly Brush ModifiedBrush = Frozen(0x1E, 0x8A, 0xD6);
        private static readonly Brush DeletedBrush = Frozen(0xD8, 0x3B, 0x3B);

        /// <summary>BASE gia' letta; Text null = niente barre (non versionato, aggiunto, troppo grande).</summary>
        private sealed class BaseText
        {
            public string File;
            public long Stamp;
            public Encoding Encoding;
            public string Text;
        }

        private readonly IWpfTextView _view;
        private readonly ITextDocument _doc;
        private readonly ChangeMarginProvider _p;
        private readonly DispatcherTimer _timer;
        private CancellationTokenSource _cts;
        private SvnSccService _scc;
        private BaseText _base;
        private ChangeHunk[] _hunks = new ChangeHunk[0];
        private ITextSnapshot _diffed; // testo su cui sono calcolati _hunks
        private ToolTip _openTip;
        private int _waits = 150;      // attese del package (400 ms l'una) prima di arrendersi fino al prossimo evento
        private bool _disposed;

        public ChangeMargin(IWpfTextView view, ITextDocument doc, ChangeMarginProvider p)
        {
            _view = view; _doc = doc; _p = p;
            Width = MarginWidth; ClipToBounds = true; Background = Brushes.Transparent;
            _timer = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(400) };
            _timer.Tick += OnTick;
            _doc.TextBuffer.Changed += OnTextChanged;
            _doc.FileActionOccurred += OnFileAction;
            _view.LayoutChanged += OnLayout;
            _view.ZoomLevelChanged += OnZoom;
            _view.GotAggregateFocus += OnFocus;
            _view.VisualElement.IsVisibleChanged += OnVisible;
            Schedule();
        }

        private static Brush Frozen(byte r, byte g, byte b)
        {
            var brush = new SolidColorBrush(Color.FromRgb(r, g, b));
            brush.Freeze();
            return brush;
        }

        // diagnostica 0.9.1: una riga solo quando il messaggio cambia (Start e Draw girano spesso)
        private string _lastDiag, _lastDrawDiag;
        private void Diag(string msg) => DiagOnce(ref _lastDiag, msg);
        private void DrawDiag(string msg) => DiagOnce(ref _lastDrawDiag, msg);
        private void DiagOnce(ref string last, string msg)
        {
            if (msg == last) return;
            last = msg;
            Log.Write("diag barre [" + System.IO.Path.GetFileName(_doc.FilePath) + "]: " + msg);
        }

        private void Schedule()
        {
            if (_disposed) return;
            _timer.Stop();
            _timer.Start();
        }

        private void OnTextChanged(object sender, TextContentChangedEventArgs e) => Schedule();
        private void OnFileAction(object sender, TextDocumentFileActionEventArgs e) => Schedule(); // salvato, ricaricato (update, revert), rinominato
        private void OnFocus(object sender, EventArgs e) => Schedule();                            // commit fatto altrove
        private void OnVisible(object sender, DependencyPropertyChangedEventArgs e) { if ((bool)e.NewValue) Schedule(); }
        private void OnLayout(object sender, TextViewLayoutChangedEventArgs e) => Draw();
        private void OnZoom(object sender, ZoomLevelChangedEventArgs e) => Draw();

        /// <summary>Stato SVN riletto (thread di background): dopo un commit cambia solo wc.db.</summary>
        private void OnStatesUpdated()
        {
            var pkg = SVNAssistPackage.Instance;
            pkg?.JoinableTaskFactory.RunAsync(async () =>
            {
                await pkg.JoinableTaskFactory.SwitchToMainThreadAsync();
                Schedule();
            }).FileAndForget("SVNAssist/ChangeMargin/States");
        }

        private void OnTick(object sender, EventArgs e)
        {
            _timer.Stop();
            try { Start(); }
            catch (Exception ex) { Log.Write("barre di modifica: " + ex.Message); Clear(); }
        }

        private void Start()
        {
            if (_disposed || !_view.VisualElement.IsVisible) { Diag("attesa: editor non visibile o chiuso"); return; } // schede nascoste: si calcola quando tornano visibili
            var pkg = SVNAssistPackage.Instance;
            if (pkg?.Host == null) { Diag("attesa: package=" + (pkg != null) + ", host non pronto"); if (_waits-- > 0) _timer.Start(); return; }
            if (pkg.IsSolutionLoading) { Diag("attesa: solution in caricamento"); _timer.Start(); return; }
            var snapshot = _doc.TextBuffer.CurrentSnapshot;
            if (pkg.Options.LightweightMode || snapshot.LineCount > ChangeBars.MaxLines || snapshot.Length > ChangeBars.MaxChars)
            {
                Diag("saltato: leggera=" + pkg.Options.LightweightMode + ", righe=" + snapshot.LineCount + ", caratteri=" + snapshot.Length);
                _cts?.Cancel(); _cts = null;
                Clear();
                return;
            }
            if (_scc == null && pkg.Scc != null) { _scc = pkg.Scc; _scc.StatesUpdated += OnStatesUpdated; }

            _cts?.Cancel();
            var cts = _cts = new CancellationTokenSource();
            var token = cts.Token;
            var file = _doc.FilePath;
            var encoding = _doc.Encoding;
            var known = _base;
            var done = _diffed;
            pkg.JoinableTaskFactory.RunAsync(async () =>
            {
                long stamp = 0;
                try
                {
                    await System.Threading.Tasks.TaskScheduler.Default;
                    stamp = ChangeBars.Stamp(file);
                    var b = known;
                    if (b == null || b.File != file || b.Stamp != stamp || !b.Encoding.Equals(encoding))
                    {
                        string raw;
                        await Gate.WaitAsync(token);
                        try { raw = await pkg.Host.GetBaseContentAsync(file, token); }
                        finally { Gate.Release(); }
                        Log.Write("diag barre [" + System.IO.Path.GetFileName(file) + "]: BASE ricevuta, caratteri base64=" + raw.Length + ", stamp=" + stamp);
                        b = new BaseText { File = file, Stamp = stamp, Encoding = encoding, Text = raw.Length == 0 ? null : ChangeBars.Normalize(ChangeBars.Decode(Convert.FromBase64String(raw), encoding)) };
                    }
                    else if (done == snapshot) return; // stessa BASE, stesso testo: niente da rifare

                    var hunks = b.Text == null ? new ChangeHunk[0] : Diff(b.Text, snapshot, token);
                    await pkg.JoinableTaskFactory.SwitchToMainThreadAsync(token);
                    if (_disposed || cts != _cts) return;
                    _base = b; _hunks = hunks; _diffed = snapshot;
                    Log.Write("diag barre [" + System.IO.Path.GetFileName(file) + "]: confronto finito, BASE presente=" + (b.Text != null) + ", blocchi=" + hunks.Length
                        + string.Concat(hunks.Take(5).Select(h => " [" + h.Kind + " riga " + (h.Start + 1) + " x" + h.Count + "]")));
                    Draw();
                }
                catch (OperationCanceledException) { Log.Write("diag barre [" + System.IO.Path.GetFileName(file) + "]: calcolo annullato, richiesto da noi=" + token.IsCancellationRequested + " (se False: backend non avviato)"); }
                catch (Exception ex)
                {
                    Log.Write("barre di modifica: " + ex.Message);
                    await pkg.JoinableTaskFactory.SwitchToMainThreadAsync();
                    if (_disposed || cts != _cts) return;
                    // un solo tentativo per file finche' wc.db non cambia: un backend che non parte non si rilancia a ogni tasto
                    _base = new BaseText { File = file, Stamp = stamp, Encoding = encoding };
                    _hunks = new ChangeHunk[0]; _diffed = snapshot;
                    Draw();
                }
            }).FileAndForget("SVNAssist/ChangeMargin/Diff");
        }

        private ChangeHunk[] Diff(string baseText, ITextSnapshot snapshot, CancellationToken token)
        {
            var options = new StringDifferenceOptions
            {
                DifferenceType = StringDifferenceTypes.Line,
                ContinueProcessingPredicate = (index, sequence, longest) => !token.IsCancellationRequested,
            };
            var result = _p.Differencing.DefaultTextDifferencingService.DiffStrings(baseText, ChangeBars.Normalize(snapshot.GetText()), options);
            token.ThrowIfCancellationRequested();
            return result.Differences.Select(d => ChangeBars.Classify(d.Left.Start, d.Left.Length, d.Right.Start, d.Right.Length, snapshot.LineCount)).ToArray();
        }

        private void Clear()
        {
            _base = null; _diffed = null; _hunks = new ChangeHunk[0];
            Draw();
        }

        /// <summary>Solo le righe visibili, dai blocchi gia' calcolati.</summary>
        private void Draw()
        {
            try
            {
                if (_openTip != null) { _openTip.IsOpen = false; _openTip = null; }
                Children.Clear();
                if (_disposed || _hunks.Length == 0 || _diffed == null || _view.IsClosed || _view.InLayout || _view.TextViewLines == null)
                {
                    DrawDiag("niente disegno: blocchi=" + _hunks.Length + ", confrontato=" + (_diffed != null) + ", chiuso=" + _view.IsClosed
                        + (_view.IsClosed ? "" : ", inLayout=" + _view.InLayout));
                    return;
                }
                var zoom = _view.ZoomLevel / 100.0;
                Rectangle last_ = null; // righe consecutive dello stesso blocco: un solo rettangolo
                var lastHunk = -1;
                foreach (var line in _view.TextViewLines)
                {
                    if (line.VisibilityState == VisibilityState.Hidden || line.VisibilityState == VisibilityState.Unattached) continue;
                    int first = DiffedLine(line.Start), last = DiffedLine(line.End);
                    if (first < 0 || last < 0) continue;
                    var i = ChangeBars.Find(_hunks, first, last);
                    if (i < 0) continue;
                    var h = _hunks[i];
                    var top = (line.Top - _view.ViewportTop) * zoom;
                    if (h.Kind != ChangeKind.Deleted)
                    {
                        if (i == lastHunk && last_ != null) { last_.Height = top + line.Height * zoom - GetTop(last_); continue; }
                        last_ = new Rectangle { Width = 4, Height = line.Height * zoom, Fill = h.Kind == ChangeKind.Added ? AddedBrush : ModifiedBrush };
                        lastHunk = i;
                        Add(last_, 1, top, h);
                    }
                    else if (line.IsFirstTextViewLineForSnapshotLine)
                    {
                        var points = new PointCollection { new Point(0, 0), new Point(MarginWidth, 4), new Point(0, 8) };
                        Add(new Polygon { Points = points, Fill = DeletedBrush }, 0, Math.Max(0, (h.AtEnd ? (line.Bottom - _view.ViewportTop) * zoom : top) - 4), h);
                    }
                }
                DrawDiag("disegnate forme=" + Children.Count + ", blocchi=" + _hunks.Length + ", margine visibile=" + IsVisible
                    + ", dimensioni=" + (int)ActualWidth + "x" + (int)ActualHeight + ", sinistra=" + LeftInView());
            }
            catch (Exception ex) { Children.Clear(); Log.Write("barre di modifica: " + ex.Message); }
        }

        /// <summary>Diagnostica: distanza orizzontale del margine dall'area di testo (negativa = a sinistra).</summary>
        private string LeftInView()
        {
            try { return ((int)TranslatePoint(new Point(0, 0), _view.VisualElement).X).ToString(); }
            catch (Exception) { return "?"; }
        }

        /// <summary>Riga (nel testo confrontato) di un punto della vista; -1 se il punto non e' del documento (proiezioni).</summary>
        private int DiffedLine(SnapshotPoint viewPoint)
        {
            var p = _view.BufferGraph.MapDownToSnapshot(viewPoint, PointTrackingMode.Negative, _doc.TextBuffer.CurrentSnapshot, PositionAffinity.Successor);
            return p.HasValue ? p.Value.TranslateTo(_diffed, PointTrackingMode.Negative).GetContainingLine().LineNumber : -1;
        }

        private void Add(Shape shape, double left, double top, ChangeHunk h)
        {
            var diffed = _diffed;
            var baseText = _base?.Text ?? string.Empty;
            var tip = new ToolTip();
            void Fill() => tip.Content = new TextBlock
            {
                FontFamily = new FontFamily("Consolas"),
                Text = h.Kind == ChangeKind.Added ? Loc.T("Righe aggiunte rispetto a BASE") : Loc.T("Prima (BASE):") + "\n" + ChangeBars.Preview(baseText, h.OldStart, h.OldCount),
            };
            shape.ToolTip = tip;
            shape.Cursor = Cursors.Hand;
            shape.ToolTipOpening += (s, e) => Safe(Fill);
            shape.MouseLeftButtonDown += (s, e) => e.Handled = true;
            shape.MouseLeftButtonUp += (s, e) => { e.Handled = true; Safe(() => { Fill(); tip.PlacementTarget = shape; tip.IsOpen = true; _openTip = tip; }); };
            shape.MouseLeave += (s, e) => tip.IsOpen = false;
            shape.MouseRightButtonDown += (s, e) => e.Handled = true;
            shape.MouseRightButtonUp += (s, e) =>
            {
                e.Handled = true;
                Safe(() =>
                {
                    tip.IsOpen = false;
                    var revert = new MenuItem { Header = Loc.T("Annulla questa modifica (riporta a BASE)"), IsEnabled = diffed == _doc.TextBuffer.CurrentSnapshot };
                    revert.Click += (s2, e2) => Safe(() => Revert(h, diffed));
                    var menu = new ContextMenu { PlacementTarget = shape };
                    menu.Items.Add(revert);
                    menu.IsOpen = true;
                });
            };
            SetLeft(shape, left);
            SetTop(shape, top);
            Children.Add(shape);
        }

        /// <summary>Gestori di mouse e menu: un'eccezione non deve arrivare a Visual Studio.</summary>
        private static void Safe(Action action)
        {
            try { action(); }
            catch (Exception ex) { Log.Write("barre di modifica: " + ex.Message); }
        }

        /// <summary>Stesso percorso di "SVN: Revert Selected Changes" sulle righe del blocco, con la conferma di RevertMargin.</summary>
        private void Revert(ChangeHunk h, ITextSnapshot diffed)
        {
            var pkg = SVNAssistPackage.Instance;
            if (pkg == null) return;
            var (from, to) = ChangeBars.RevertRange(h);
            if (PromptDialog.Show(Loc.T("Annullare questa modifica (righe {0}-{1})? Il blocco torna alla versione BASE.", from, to), new[] { Loc.T("Annulla modifica"), Loc.T("Annulla") }) != 0) return;
            if (diffed != _doc.TextBuffer.CurrentSnapshot) return; // testo cambiato sotto il dialogo: le righe non sono piu' quelle
            var file = _doc.FilePath;
            var adapter = _p.Adapters.GetBufferAdapter(_doc.TextBuffer) as IVsPersistDocData;
            pkg.JoinableTaskFactory.RunAsync(() => pkg.RevertRangeAsync(file, from, to, adapter)).FileAndForget("SVNAssist/ChangeMargin/Revert");
        }

        // ---- IWpfTextViewMargin ----
        public FrameworkElement VisualElement => this;
        public double MarginSize => MarginWidth;
        public bool Enabled => true;
        public ITextViewMargin GetTextViewMargin(string marginName) => marginName == MarginName ? this : null;

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            _timer.Stop();
            _timer.Tick -= OnTick;
            _cts?.Cancel();
            _doc.TextBuffer.Changed -= OnTextChanged;
            _doc.FileActionOccurred -= OnFileAction;
            _view.LayoutChanged -= OnLayout;
            _view.ZoomLevelChanged -= OnZoom;
            _view.GotAggregateFocus -= OnFocus;
            _view.VisualElement.IsVisibleChanged -= OnVisible;
            if (_scc != null) _scc.StatesUpdated -= OnStatesUpdated;
            if (_openTip != null) _openTip.IsOpen = false;
            _base = null; _diffed = null;
        }
    }
}
