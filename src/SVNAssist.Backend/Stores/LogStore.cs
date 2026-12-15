using System.IO;
using System.Text.Json;
using System.Text.RegularExpressions;
using SVNAssist.Models;
using SVNAssist.Rpc;
using SVNAssist.Services;

namespace SVNAssist.Stores;

/// <summary>
/// Vista SVN Log: cronologia delle revisioni e diff della revisione selezionata.
/// </summary>
/// <remarks>
/// Si caricano <see cref="PageSize"/> revisioni alla volta: "Carica altre 50" rilegge il log con un limite piu' alto
/// (<c>svn log -v --xml -l N</c>). La working copy e' quella rilevata dalla solution (<see cref="ApplyAutoDetectedWorkingCopyAsync"/>)
/// o, se valorizzata, quella delle impostazioni; l'utente puo' anche digitarne una (<c>logLoad</c>).
/// </remarks>
internal sealed class LogStore : ViewStore
{
    /// <summary>Revisioni caricate per pagina.</summary>
    internal const int PageSize = 50;

    private static readonly Regex RepositoryUrl = new(@"^(https?|svn|svn\+ssh|file)://", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    private readonly ISvnService _svnService;
    private readonly Blame _blame;
    private readonly LineOrigin _origin;
    private readonly ISvnAssistSettings _settings;
    private readonly object _lock = new();
    private readonly SemaphoreSlim _loadGate = new(1, 1);

    private string _path = string.Empty;
    private string _msg = string.Empty;
    private bool _msgInitial = true; // il messaggio iniziale si compone al momento dello snapshot (segue la lingua corrente)
    private bool _err;
    private bool _loading;
    private int _limit;
    private bool _canMore;
    private long? _sel;
    private string _diff = string.Empty;
    private IReadOnlyList<LogEntryDto> _entries = [];
    private bool _initialized;
    private readonly object _lineLock = new();
    private CancellationTokenSource? _lineCts;
    private CancellationTokenSource? _loadCts; // caricamento in corso (e i suoi badge): sotto _lineLock
    private volatile bool _lineStarting;   // Show Log delle righe in corso: l'auto-rilevamento della working copy non deve sostituirlo col log intero
    private string? _solutionRoot;
    private LogFilterDto _filterText = new("", "", "", "", "");
    private SvnLogFilter _filter = new();
    // Opzioni di Show Log (come TortoiseSVN), valide per la sessione: stop su copy/rename acceso, revisioni di merge spento.
    private bool _stopOnCopy, _includeMerged;
    private string? _repoRoot;
    private string? _repoRootFor;
    // Elenco file (confronto tra revisioni o modifiche di una cartella): Kind "folder" | "compare".
    private string? _filesKind;
    private string _filesTitle = string.Empty;
    private string _filesBase = string.Empty;
    private long _cmpFrom, _cmpTo;
    private IReadOnlyList<SvnChange> _files = [];
    private readonly IHost? _host;
    private readonly ChangesStore? _changes;
    // Revisione dell'elenco in cui si trova la working copy (null = log di un URL o revisione non nota): evidenziata nel Log.
    private long? _current;
    // Tema della sola finestra Log (impostazione "logTheme" dell'host): same = come le altre finestre SVNAssist.
    private string _logTheme = "same";
    // UpdateScope del percorso caricato (calcolato al caricamento: lo snapshot non tocca il disco).
    private string? _updateScope;
    private static readonly string[] LogThemes = ["same", "light", "dark"];
    // Storia delle righe selezionate nell'editor (null = log normale): il Log mostra solo le revisioni che le hanno toccate.
    private LineScope? _line;

    /// <summary>
    /// "Show Log righe selezionate": <paramref name="File"/> = file aperto, <paramref name="Root"/> = radice della working copy
    /// (il <c>svn log -g</c> va chiesto li': sul singolo file svn non sempre espande i merge), <paramref name="RelPath"/> = file
    /// relativo alla radice con '/' (per tenere, dentro un merge, solo le revisioni che toccano quel file).
    /// <paramref name="Chain"/> (via veloce) = revisioni unite che hanno scritto le righe: sotto i merge resta solo la catena fino a loro.
    /// <paramref name="Note"/> = messaggio della via veloce (con <paramref name="Warn"/> origine non trovata); <paramref name="Select"/> = revisione da aprire.
    /// </summary>
    private sealed record LineScope(string File, string Root, string RelPath, int From, int To, IReadOnlyList<long> Revisions, int LocalOnly,
        IReadOnlyDictionary<long, IReadOnlyList<int>>? Lines = null, IReadOnlyList<string>? Texts = null,
        IReadOnlySet<long>? Chain = null, string? Note = null, bool Warn = false, long Select = 0);
    // Ultimo Show Log delle righe richiesto: resta anche se annullato o fallito, per "Mostra tutta la storia".
    private (string File, int From, int To, bool Fast)? _lineRequest;
    private CancellationTokenSource? _diffCts; // diff della selezione in corso: sotto _lineLock
    private readonly DiffOpener? _diffs;

    /// <param name="host">Serve ad aprire i diff nell'editor di VS; senza host (test) i comandi di diff falliscono con un messaggio.</param>
    /// <param name="changes">Serve alla modalita' merge (working copy, messaggio di commit, "Annulla merge"); senza, il Log non ha il merge.</param>
    /// <param name="blame">Con <paramref name="origin"/>: le istanze del margine dell'editor, per non rifare lo stesso blame.</param>
    public LogStore(ISvnService svnService, ISvnAssistSettings settings, IHost? host = null, string? tempRoot = null, ChangesStore? changes = null,
        Blame? blame = null, LineOrigin? origin = null)
    {
        _changes = changes;
        if (changes is not null)
        {
            Merge = new MergeStore(svnService, changes);
            Merge.Changed += NotifyChanged;
            changes.Progress.Changed += NotifyChanged; // la finestra di avanzamento del merge sta anche nel Log
        }

        _svnService = svnService;
        _blame = blame ?? new Blame(svnService);
        _origin = origin ?? new LineOrigin(svnService);
        _settings = settings;
        _host = host;
        if (host is not null)
            _diffs = new DiffOpener(svnService, host, tempRoot);
    }

    /// <summary>Modalita' merge del Log (revisioni da unire, anteprima, merge, cherry-pick).</summary>
    internal MergeStore? Merge { get; }

    /// <summary>Cancella i file temporanei dei diff aperti (chiusura del backend).</summary>
    internal void CleanTemp() => _diffs?.Dispose();

    /// <summary>Percorso della working copy (o URL del repository) interrogata.</summary>
    internal string CurrentPath
    {
        get { lock (_lock) return _path; }
    }

    /// <inheritdoc />
    internal override object GetSnapshot()
    {
        if (Merge?.GetSnapshot() is { } merge)
        {
            var (text, err) = Merge.Status;
            lock (_lock)
                return new LogState(_path, text, err, merge.Loading || merge.Busy, false, null, Merge.Entries, string.Empty, _filterText, null, merge, Progress: _changes?.Progress.GetSnapshot());
        }

        lock (_lock)
            return new LogState(_path, _msgInitial ? Loc.T("Inserisci il percorso della working copy e premi Carica log.") : _msg, _err, _loading, _canMore, _sel, _entries, _diff, _filterText, FilesDto(), null, _stopOnCopy, _includeMerged, _changes?.Progress.GetSnapshot(), _affectedBase, _current, _logTheme, _updateScope,
                _lineRequest is { } q && string.Equals(q.File, _path, StringComparison.OrdinalIgnoreCase) ? (q.Fast ? "quick" : "full") : null);
    }

    private LogFilesDto? FilesDto() => _filesKind is null
        ? null
        : new LogFilesDto(_filesKind, _filesTitle, _files.Select(f => new LogPathDto(f.Action, ShortPath(f.Path), "file")).ToList());

    private string ShortPath(string p)
    {
        if (_filesBase.Length > 0 && p.StartsWith(_filesBase, StringComparison.OrdinalIgnoreCase))
            return p[_filesBase.Length..].TrimStart('\\', '/');
        return p;
    }

    /// <summary>All'apertura della vista: se c'e' una working copy (solution o impostazioni) e non e' ancora stata caricata, parte da sola.</summary>
    internal override async Task OnReadyAsync(CancellationToken ct)
    {
        await ReadLogThemeAsync();
        if (!_initialized && Merge?.Active != true)
        {
            _initialized = true;
            string? root;
            lock (_lock)
                root = _solutionRoot;
            await ApplyAutoDetectedWorkingCopyAsync(root, ct);
        }
    }

    /// <summary>La solution di Visual Studio e' cambiata (<c>null</c> = nessuna): se la vista e' aperta carica il log della nuova working copy.</summary>
    internal async Task OnSolutionChangedAsync(string? solutionDir, CancellationToken ct)
    {
        string? root = null;
        if (!string.IsNullOrWhiteSpace(solutionDir))
        {
            try
            {
                root = SvnService.FindSvnRoot(solutionDir);
            }
            catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException)
            {
                root = null;
            }
        }

        lock (_lock)
            _solutionRoot = root;
        if (_changes?.SolutionReloading == true)
            return;   // switch con la solution chiusa apposta: la working copy resta quella
        if (_initialized)
            await ApplyAutoDetectedWorkingCopyAsync(root, ct);
    }

    internal override async Task<object?> DispatchAsync(string name, JsonElement args, CancellationToken ct)
    {
        switch (name)
        {
            case "mergeToggle":
                Merge?.Toggle(Args.Long(args, "rev"));
                break;
            case "mergeClear":
                Merge?.ClearSelection();
                break;
            case "mergePreview":
                if (Merge is not null)
                    await Merge.PreviewAsync(ct);
                break;
            case "mergeFocus":
                Merge?.Focus(Args.Long(args, "rev"));
                break;
            case "mergePreviewRev":
                if (Merge is not null)
                    await Merge.PreviewRevisionAsync(Args.Long(args, "rev"), ct);
                break;
            case "mergeRev":
                if (Merge is not null)
                    await Merge.MergeRevisionAsync(Args.Long(args, "rev"), ct);
                break;
            case "mergeFileOpen":
                if (Merge is not null)
                    await GuardMergeAsync(() => OpenMergeFileAsync(args, ct));
                break;
            case "mergeOnConflict":
                Merge?.SetKeepGoing(Args.OneOf(args, "mode", "stop", "all") == "all");
                break;
            case "mergeAll":
                if (Merge is not null)
                    await Merge.RunAsync(all: true, ct);
                break;
            case "mergeSelected":
                if (Merge is not null)
                    await Merge.RunAsync(all: false, ct);
                break;
            case "progressClose":
                if (_changes is not null)
                    await _changes.CloseProgressAsync(Args.Bool(args, "conflicts"));
                break;
            case "logCancelLine":
                lock (_lineLock)
                {
                    _lineCts?.Cancel();
                    CancelLoad();
                    _diffCts?.Cancel();
                }

                Set(Loc.T("Ricerca annullata."), err: false);
                break;
            case "logLineFull":
                {
                    (string File, int From, int To, bool Fast) q;
                    lock (_lock)
                        q = _lineRequest ?? throw new ArgumentException(Loc.T("Intervallo di righe non valido."));
                    await StartLineHistoryAsync(q.File, q.From, q.To, ct, fast: false);
                    break;
                }
            case "opCancel":
                _changes?.Progress.Cancel();
                break;
            case "progressRevertMerge":
                if (_changes is not null)
                    await _changes.RevertCancelledMergeAsync(ct);
                break;
            case "mergeResolve":
                if (Merge is not null)
                    await Merge.ShowConflictsAsync();
                break;
            case "mergeRevertAll":
                if (Merge is not null)
                    await Merge.RevertAllAsync(ct);
                break;
            case "mergeContinue":
                if (Merge is not null)
                    await Merge.ResumeAsync("log", ct);
                break;
            case "mergeUndo":
                if (_changes is not null)
                    await _changes.UndoMergeAsync(ct);
                break;
            case "mergeDiscard":
                if (_changes is not null)
                    await _changes.DiscardPendingMergeAsync(ct);
                break;
            case "mergeUpdate":
                if (Merge is not null)
                    await Merge.UpdateAsync(ct);
                break;
            case "mergeClose":
                await CloseMergeAsync(ct);
                break;
            case "setLogTheme":
                {
                    var mode = Args.OneOf(args, "mode", LogThemes);
                    if (_host is not null)
                        await _host.SetSettingAsync("logTheme", mode); // l'host ridisegna la finestra Log con il tema scelto
                    lock (_lock)
                        _logTheme = mode;
                    NotifyChanged();
                    break;
                }
            case "logLoad":
                await LoadFromUserPathAsync(Args.Str(args, "path"), ct);
                break;
            case "logMore":
                await LoadAsync(Math.Max(_limit, PageSize) + PageSize, ct);
                break;
            case "logSelect":
                CloseFiles();
                await SelectAsync(Args.Long(args, "rev"), ct);
                break;
            case "logOptions":
                lock (_lock)
                {
                    _stopOnCopy = Args.Bool(args, "stopOnCopy");
                    _includeMerged = Args.Bool(args, "merged");
                }

                await LoadAsync(PageSize, ct);
                break;
            case "logFilter":
                SetFilter(args);
                await LoadAsync(PageSize, ct);
                break;
            case "logOpenFile":
                await GuardAsync(() => OpenRevisionFileAsync(Args.Long(args, "rev"), (int)Args.Long(args, "i"), ct));
                break;
            case "logOpenRevFile":
                await GuardAsync(() => OpenRevisionInEditorAsync(Args.Long(args, "rev"), (int)Args.Long(args, "i"), ct));
                break;
            case "azOpen":
                if (_changes?.Azure is { } az && _host is not null && await az.WorkItemUrlAsync(Args.Long(args, "id"), ct) is { } wiUrl)
                    await _host.OpenUrlAsync(wiUrl);
                break;
            case "logUpdateTo":
                await UpdateToAsync(Args.Long(args, "rev"), Args.OneOf(args, "scope", "wc", "item"), ct);
                break;
            case "logCompare":
                await GuardAsync(() => CompareAsync(Args.Long(args, "a"), Args.Long(args, "b"), ct));
                break;
            case "logFolder":
                await GuardAsync(() => ShowFolderAsync(Args.Str(args, "path"), ct));
                break;
            case "logFileOpen":
                await GuardAsync(() => OpenListedFileAsync((int)Args.Long(args, "i"), ct));
                break;
            case "logFilesPatch":
                await GuardAsync(() => OpenPatchAsync(ct));
                break;
            case "logFilesClose":
                CloseFiles();
                NotifyChanged();
                break;
            default:
                throw new ArgumentException(Loc.T("Comando sconosciuto: {0}", name));
        }

        return null;
    }

    /// <summary>
    /// Imposta la working copy rilevata dalla solution e carica il log se e' cambiata
    /// (non azzera un percorso scritto a mano quando la solution non e' SVN).
    /// </summary>
    internal async Task ApplyAutoDetectedWorkingCopyAsync(string? svnRoot, CancellationToken ct)
    {
        // Il setting "workingCopyPath", se valorizzato, vince sull'auto-detect (come nella vista Changes).
        var configured = (await _settings.GetWorkingCopyPathAsync(ct)).Trim();
        if (configured.Length > 0)
            svnRoot = configured;

        if (string.IsNullOrWhiteSpace(svnRoot) || string.Equals(CurrentPath, svnRoot, StringComparison.OrdinalIgnoreCase))
            return;
        if (_lineStarting || _line is not null)
            return;   // il Log mostra la storia di righe: non lo si sostituisce col log della working copy

        Merge?.Close(); // il merge riguardava un'altra working copy
        lock (_lock)
        {
            _path = svnRoot;
            _line = null;
        }
        await LoadAsync(PageSize, ct);
    }

    /// <summary>
    /// "SVN Merge...": il Log (documento nell'area editor, titolo "Merge da branches/x") mostra le revisioni di <paramref name="source"/> ancora da unire.
    /// Lo stato passa subito in modalita' merge, cosi' il <c>ready</c> di una finestra appena aperta non carica il log normale.
    /// </summary>
    internal async Task StartMergeAsync(string workingCopy, SwitchPickerStore.Target source, CancellationToken ct)
    {
        if (Merge is null)
            return;
        lock (_lock)
        {
            _path = workingCopy;
            _line = null;
            _lineRequest = null;
        }
        Merge.Begin(workingCopy, source);
        if (_host is not null)
            await _host.ShowLogWindowAsync(Merge.Title(source));
        await Merge.LoadAsync(ct);
    }

    /// <summary>Chiude il merge e torna al log normale della working copy.</summary>
    private async Task CloseMergeAsync(CancellationToken ct)
    {
        Merge?.Close();
        var path = CurrentPath;
        if (_host is not null && path.Length > 0)
        {
            var leaf = System.IO.Path.GetFileName(path.TrimEnd('\\', '/'));
            await _host.ShowLogWindowAsync(Loc.T("Log: {0}", leaf.Length > 0 ? leaf : path));
        }

        await LoadAsync(PageSize, ct);
    }

    /// <summary>
    /// Il percorso digitato dall'utente e' l'unico percorso che arriva dalla UI: deve essere un URL di repository
    /// oppure una cartella esistente dentro una working copy SVN.
    /// </summary>
    private async Task LoadFromUserPathAsync(string typed, CancellationToken ct)
    {
        var path = typed.Trim();
        if (path.Length == 0)
        {
            Set(Loc.T("Inserisci il percorso della working copy."), err: false);
            return;
        }

        if (!RepositoryUrl.IsMatch(path))
        {
            string full;
            try
            {
                full = System.IO.Path.GetFullPath(path);
            }
            catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException)
            {
                Set(Loc.T("Errore: percorso non valido."), err: true);
                return;
            }

            if (!(Directory.Exists(full) || File.Exists(full)) || SvnService.FindSvnRoot(full) is null)
            {
                Set(Loc.T("Errore: non è una working copy SVN."), err: true);
                return;
            }

            path = full;
        }

        lock (_lineLock)
            _lineCts?.Cancel(); // un percorso scritto a mano sostituisce anche la ricerca delle righe in corso
        Merge?.Close();
        lock (_lock)
        {
            _path = path;
            _line = null;
            _lineRequest = null;
        }
        await LoadAsync(PageSize, ct);
    }

    /// <summary>
    /// Tasto destro nell'editor > "SVN: Show Log righe selezionate": apre il Log sul file con le sole revisioni che hanno
    /// toccato le righe <paramref name="from"/>..<paramref name="to"/> (1-based, del file di lavoro), merge compresi
    /// (<c>-g</c>: sotto il merge le revisioni originali e il ramo da cui arrivano). Nessuna finestra nuova: e' il Log di sempre.
    /// </summary>
    internal Task StartLineHistoryAsync(string file, int from, int to, CancellationToken ct) => StartLineHistoryAsync(file, from, to, ct, fast: true);

    /// <param name="fast">true = via veloce (blame: la revisione che ha scritto le righe e, se e' un merge, la catena fino a quella vera); false = tutta la storia delle righe, merge compresi.</param>
    internal async Task StartLineHistoryAsync(string file, int from, int to, CancellationToken ct, bool fast)
    {
        // un nuovo Show Log annulla quello ancora in corso (altro file o altra riga): niente ricerche vecchie che macinano
        CancellationTokenSource mine;
        lock (_lineLock)
        {
            _lineCts?.Cancel();
            CancelLoad();
            _diffCts?.Cancel();
            mine = _lineCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        }

        _lineStarting = true;
        try { await StartLineHistoryCoreAsync(file, from, to, mine.Token, fast); }
        catch (OperationCanceledException) when (mine.IsCancellationRequested && !ct.IsCancellationRequested) { /* annullato dall'utente o sostituito da un Show Log piu' recente */ }
        finally
        {
            _lineStarting = false;
            lock (_lineLock)
                if (ReferenceEquals(_lineCts, mine)) _lineCts = null;
            mine.Dispose();
        }
    }

    private async Task StartLineHistoryCoreAsync(string file, int from, int to, CancellationToken ct, bool fast)
    {
        var root = SvnService.FindSvnRoot(System.IO.Path.GetDirectoryName(file)!) ?? throw new ArgumentException(SvnTarget.NotWorkingCopyMessage);
        var rel = System.IO.Path.GetRelativePath(root, file).Replace('\\', '/');
        Merge?.Close();
        _initialized = true; // il "ready" della finestra appena aperta non deve caricare il log della working copy al posto di questo
        lock (_lock)
        {
            _path = file;
            _line = null;
            _lineRequest = (file, from, to, fast);
            _current = null;
            _entries = [];
            _sel = null;
            _diff = string.Empty;
            _includeMerged = true;   // si parte mostrando da dove la riga e' arrivata; la casella lo toglie
        }

        CloseFiles();
        if (_host is not null)
            await _host.ShowLogWindowAsync(LineTitle(file, from, to));
        Set(Loc.T("Ricerca delle revisioni che hanno toccato le righe {0}...", LineRange(from, to)), err: false, loading: true, ct);
        try
        {
            if (fast)
            {
                // Via veloce: il blame dice quale revisione ha scritto le righe; si segue solo quella (non tutta la storia).
                Set(Loc.T("Passo 1 di 2: chi ha scritto queste righe (blame)…"), err: false, loading: true, ct);
                var quick = await FastLineAsync(file, root, rel, from, to, ct);
                lock (_lock)
                {
                    if (!string.Equals(_path, file, StringComparison.OrdinalIgnoreCase))
                        return;
                    _line = quick;
                }
            }
            else
            {
                Set(Loc.T("Passo 1 di 3: leggo le modifiche locali del file…"), err: false, loading: true, ct);
                var localDiff = await _svnService.GetFileDiffAsync(file, ct);
                Set(Loc.T("Passo 2 di 3: leggo la storia del file con i diff (è il passo lungo)…"), err: false, loading: true, ct);
                var history = LineHistory.ParseLogDiff(await _svnService.GetLogWithDiffAsync(file, ct));
                Set(Loc.T("Passo 3 di 3: cerco le revisioni che hanno toccato le righe {0}…", LineRange(from, to)), err: false, loading: true, ct);
                var result = LineHistory.Trace(localDiff, history, from, to);
                lock (_lock)
                {
                    if (!string.Equals(_path, file, StringComparison.OrdinalIgnoreCase))
                        return; // nel frattempo l'utente ha caricato un altro log
                    _line = new LineScope(file, root, rel, from, to, result.Revisions, result.LocalOnly, result.Lines, LineTexts(file, from, to));
                }
            }
        }
        catch (Exception ex) when (!ct.IsCancellationRequested)
        {
            Set(Loc.T("Errore: {0}", ex.Message), err: true);   // niente ripiego sulla ricerca completa: la lancia l'utente
            return;
        }

        if (!await LoadAsync(PageSize, ct))
            return;

        // Si apre sulla revisione che ha scritto le righe (via veloce) o sulla modifica piu' recente, col diff ridotto a quei blocchi.
        long? first = null;
        LineScope? shown;
        lock (_lock)
        {
            shown = _line;
            if (shown is not null)
                first = _entries.Any(e => e.Rev == shown.Select) ? shown.Select : _entries.FirstOrDefault(e => e.Depth == 0)?.Rev;
        }

        if (first is not { } rev)
            return;
        await SelectAsync(rev, ct);
        // il messaggio sulla catena dei merge resta visibile dopo "diff caricato"
        bool current;
        lock (_lock)
            current = ReferenceEquals(_line, shown) && _sel == rev && !_err;
        if (current && shown!.Note is { } note)
            Set(note, err: shown.Warn, guard: ct);
    }

    /// <summary>
    /// Via veloce dello Show Log delle righe: <c>svn blame</c> (un solo giro) trova la revisione piu' recente che ha scritto le righe;
    /// se e' un merge <see cref="LineOrigin"/> scende a catena fino a chi le ha scritte. Gli errori di svn arrivano al chiamante.
    /// </summary>
    private async Task<LineScope> FastLineAsync(string file, string root, string rel, int from, int to, CancellationToken ct)
    {
        var working = await System.IO.File.ReadAllLinesAsync(file, ct);
        var baseLines = await _blame.BaseLinesAsync(file, ct);
        var mapped = Blame.Map(baseLines, await _svnService.GetFileDiffAsync(file, ct), working.Length);
        var range = Enumerable.Range(from, Math.Max(0, to - from + 1)).Where(l => l >= 1 && l <= mapped.Length).ToList();
        var committed = range.Where(l => mapped[l - 1] is { Rev: > 0 }).ToList();
        var local = range.Count - committed.Count;
        if (committed.Count == 0)   // solo righe non committate: non hanno storia, inutile scaricare quella del file
            return new LineScope(file, root, rel, from, to, [], local);

        var last = committed.Max(l => mapped[l - 1]!.Value.Rev);
        var pickedLines = committed.Where(l => mapped[l - 1]!.Value.Rev == last).ToList();
        var picked = pickedLines.Select(l => working[l - 1]).ToList();
        // le righe troppo corte ("}") non si riconoscono nei diff: si usano solo se non c'e' altro
        var search = picked.Where(t => t.Trim().Length > 2).Distinct().ToList();
        if (search.Count == 0)
            search.Add(picked[0]);

        Set(Loc.T("Cerco chi ha scritto davvero la riga…"), err: false, loading: true, ct);
        var origins = new List<LineOrigin.Origin>();
        var originOf = new Dictionary<string, long>(StringComparer.Ordinal);
        foreach (var text in search)
        {
            var o = await _origin.ResolveAsync(file, last, text,
                (d, n) => Set(Loc.T("Cerco chi ha scritto davvero la riga: {0} di {1}…", d, n), err: false, loading: true, ct), ct);
            origins.Add(o);
            originOf[text] = o.Rev;
            if (o.Problem.Length > 0)
                break;   // non si ripete l'attesa riga per riga
        }

        var problem = origins.FirstOrDefault(o => o.Problem.Length > 0);
        // il messaggio nomina solo le righe di cui si parla, non tutta la selezione
        static string Named(List<int> n) => n[^1] - n[0] == n.Count - 1 ? LineRange(n[0], n[^1]) : string.Join(", ", n.Take(10)) + (n.Count > 10 ? "…" : "");
        var notes = new List<string>();
        if (problem is not null)
            notes.Add(problem.Merge
                ? Loc.T("ATTENZIONE: r{0} è un merge e non sono risalito a chi ha scritto le righe {1} ({2}): il merge mostrato non è l'origine.", problem.Rev, Named(pickedLines), problem.Problem)
                : Loc.T("ATTENZIONE: non so se r{0} è un merge o chi ha scritto le righe {1} ({2}).", problem.Rev, Named(pickedLines), problem.Problem));
        else
            foreach (var o in origins.DistinctBy(x => x.Rev))
            {
                var lines = Named(!o.Merge && o.ViaRev == 0 ? pickedLines : pickedLines.Where(l => originOf.GetValueOrDefault(working[l - 1]) == o.Rev).ToList());
                notes.Add(o.Merge
                    ? Loc.T("Righe {0}: scritte nel merge r{1} stesso (per esempio risolvendo un conflitto), non in una revisione unita.", lines, o.Rev)
                    : o.ViaRev > 0
                        ? Loc.T("Righe {0}: scritte in r{1}, arrivate qui con il merge r{2}.", lines, o.Rev, last)
                        : Loc.T("Righe {0}: scritte in r{1} (non è un merge).", lines, o.Rev));
            }
        if (committed.Any(l => mapped[l - 1]!.Value.Rev != last))
            notes.Add(Loc.T("Le altre righe selezionate sono di revisioni più vecchie, non mostrate."));
        if (local > 0)
            notes.Add(Loc.T(" ({0} righe non ancora committate)", local).Trim());
        notes.Add(Loc.T("Non è tutta la storia."));

        var found = problem is null ? origins : [];
        return new LineScope(file, root, rel, from, to, [last], local,
            Texts: picked.Where(t => t.Trim().Length > 2).ToList(),
            Chain: found.Where(o => o.ViaRev > 0).Select(o => o.Rev).ToHashSet(),
            Note: string.Join(" ", notes), Warn: problem is not null,
            Select: found.Count > 0 ? found.Max(o => o.Rev) : last);
    }

    /// <summary>Sotto i merge solo la catena che porta alle revisioni di <paramref name="chain"/>.</summary>
    private static List<SvnLogEntry> OnlyChain(IReadOnlyList<SvnLogEntry>? kids, IReadOnlySet<long> chain)
    {
        var kept = new List<SvnLogEntry>();
        foreach (var k in kids ?? [])
        {
            var sub = OnlyChain(k.Children, chain);
            if (sub.Count > 0 || chain.Contains(k.Revision))
                kept.Add(k with { Children = sub });
        }

        return kept;
    }

    /// <summary>Testo delle righe seguite (file di lavoro): serve a ritrovare il punto nel diff delle revisioni portate dai merge.</summary>
    private static IReadOnlyList<string>? LineTexts(string file, int from, int to)
    {
        try
        {
            var all = System.IO.File.ReadAllLines(file);
            return Enumerable.Range(from, Math.Max(0, to - from + 1)).Where(l => l >= 1 && l <= all.Length).Select(l => all[l - 1]).Where(x => x.Trim().Length > 2).ToList();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    /// <summary>Impostazioni cambiate nell'host: rilegge il tema della finestra Log (la tendina del Log resta allineata a Opzioni).</summary>
    internal async Task OnSettingsChangedAsync()
    {
        var before = _logTheme;
        await ReadLogThemeAsync();
        if (_logTheme != before)
            NotifyChanged();
    }

    private async Task ReadLogThemeAsync()
    {
        if (_host is null)
            return;
        try
        {
            var s = await _host.GetSettingsAsync();
            if (s.TryGetValue("logTheme", out var v) && LogThemes.Contains(v))
                lock (_lock)
                    _logTheme = v;
        }
        catch (Exception ex)
        {
            BackendLog.Info("Log: tema non letto: " + ex.Message);
        }
    }

    internal static string LineRange(int from, int to) => from == to ? from.ToString(System.Globalization.CultureInfo.InvariantCulture) : $"{from}-{to}";

    internal static string LineTitle(string file, int from, int to)
        => Loc.T("Log: {0} (righe {1})", System.IO.Path.GetFileName(file), LineRange(from, to));

    /// <summary>
    /// Dentro un merge (<c>-g</c> sulla radice) restano le revisioni che toccano il file (stesso percorso relativo, su qualunque ramo)
    /// o che ne contengono una: la copia che ha creato un branch o le modifiche ad altri file non c'entrano con queste righe.
    /// </summary>
    /// <summary>
    /// Sotto i merge restano le revisioni che hanno davvero scritto le righe (il loro diff aggiunge quel testo) e i merge intermedi
    /// che le portano; le altre revisioni che toccano solo altre parti del file si nascondono. Oltre 80 revisioni da controllare non si
    /// pota (troppo lento): si mostra tutto. Errori su una revisione: si tiene.
    /// </summary>
    private async Task<IReadOnlyList<SvnLogEntry>> PruneByLineAsync(IReadOnlyList<SvnLogEntry> top, LineScope line, string path, CancellationToken ct)
    {
        var revs = new HashSet<long>();
        void Collect(IReadOnlyList<SvnLogEntry>? kids) { foreach (var k in kids ?? []) { revs.Add(k.Revision); Collect(k.Children); } }
        foreach (var e in top) Collect(e.Children);
        if (revs.Count == 0 || revs.Count > 80)
            return top;
        try
        {
            var rootUrl = await RepoRootAsync(path, ct);
            var touches = new System.Collections.Concurrent.ConcurrentDictionary<long, bool>();
            int done = 0;
            using var gate = new SemaphoreSlim(4);
            await Task.WhenAll(revs.Select(async r =>
            {
                await gate.WaitAsync(ct);
                try
                {
                    var diff = await _svnService.GetDiffAsync(rootUrl, r, ct);
                    touches[r] = LineHistory.MatchAdded(LineHistory.OnlyFile(diff, line.RelPath), line.Texts!).Count > 0;
                }
                catch (Exception ex) when (!ct.IsCancellationRequested)
                {
                    BackendLog.Info("Log righe: controllo r" + r + ": " + ex.Message.Split('\n')[0]);
                    touches[r] = true;
                }
                finally
                {
                    gate.Release();
                    Set(Loc.T("Controllo le revisioni unite: {0} di {1}…", Interlocked.Increment(ref done), revs.Count), err: false, loading: true, ct);
                }
            }));
            IReadOnlyList<SvnLogEntry> Prune(IReadOnlyList<SvnLogEntry>? kids)
            {
                var kept = new List<SvnLogEntry>();
                foreach (var k in kids ?? [])
                {
                    var sub = Prune(k.Children);
                    if (sub.Count > 0 || touches.GetValueOrDefault(k.Revision, true))
                        kept.Add(k with { Children = sub });
                }

                return kept;
            }

            return top.Select(e => e with { Children = Prune(e.Children) }).ToList();
        }
        catch (Exception ex) when (!ct.IsCancellationRequested)
        {
            BackendLog.Info("Log righe: potatura non riuscita, si mostra tutto: " + ex.Message.Split('\n')[0]);
            return top;
        }
    }

    internal static IReadOnlyList<SvnLogEntry>? KeepTouching(IReadOnlyList<SvnLogEntry>? children, string relPath)
    {
        if (children is null)
            return null;
        var suffix = "/" + relPath.TrimStart('/');
        var kept = new List<SvnLogEntry>();
        foreach (var c in children)
        {
            var sub = KeepTouching(c.Children, relPath);
            var touches = (c.Paths ?? []).Any(p => p.Path.EndsWith(suffix, StringComparison.OrdinalIgnoreCase));
            if (touches || sub is { Count: > 0 })
                kept.Add(c with { Children = sub });
        }

        return kept;
    }

    /// <param name="guard">Se annullato il messaggio si scarta: un avanzamento in ritardo non riaccende "in caricamento".</param>
    private void Set(string msg, bool err, bool loading = false, CancellationToken guard = default)
    {
        lock (_lock)
        {
            if (guard.IsCancellationRequested)
                return;
            _msg = msg;
            _msgInitial = false;
            _err = err;
            _loading = loading;
        }

        NotifyChanged();
    }

    /// <summary>Annulla il caricamento in corso (si chiama tenendo <c>_lineLock</c>).</summary>
    private void CancelLoad()
    {
        var old = _loadCts;
        _loadCts = null;
        old?.Cancel();
        old?.Dispose();
    }

    /// <summary>Carica le prime <paramref name="limit"/> revisioni (<c>svn log --xml -v -l</c>); un nuovo caricamento annulla il precedente.</summary>
    /// <returns>false = annullato dall'utente o superato da un caricamento piu' recente.</returns>
    private async Task<bool> LoadAsync(int limit, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested(); // una ricerca gia' annullata non deve annullare il caricamento che l'ha sostituita
        CancellationToken token;
        lock (_lineLock)
        {
            CancelLoad();
            _loadCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            token = _loadCts.Token;
        }

        string path;
        LineScope? line;
        lock (_lock)
        {
            path = _path;
            line = _line;
        }

        if (string.IsNullOrWhiteSpace(path))
        {
            Set(Loc.T("Inserisci il percorso della working copy."), err: false, guard: token);
            return true;
        }

        if (line is { Revisions.Count: 0 })
        {
            // Mai un log senza -r: caricherebbe tutta la storia invece di nessuna revisione.
            lock (_lock)
            {
                _entries = [];
                _canMore = false;
                _current = null;
            }

            Set(line.LocalOnly > 0 ? Loc.T("Le righe selezionate non sono ancora committate: non hanno storia.") : Loc.T("Nessuna revisione trovata."), err: false, guard: token);
            return true;
        }

        var held = false;
        try
        {
            await _loadGate.WaitAsync(token);
            held = true;
            Set(Loc.T("Caricamento log..."), err: false, loading: true, token);
            IReadOnlyList<SvnLogEntry> entries;
            if (line is not null)
            {
                limit = Math.Max(limit, line.Revisions.Count);
                // il filtro scelto per il log normale non vale qui: nasconderebbe le revisioni delle righe
                var lineFilter = new SvnLogFilter(IncludeMerged: true, Revisions: line.Revisions);
                try
                {
                    var withKids = _includeMerged;   // "Includi revisioni unite": spento = solo le revisioni del ramo, senza quelle portate dai merge
                    entries = (await _svnService.GetLogAsync(line.Root, limit, lineFilter, token))
                        .Select(e => e with { Children = withKids ? KeepTouching(e.Children, line.RelPath) : [] }).ToList();
                }
                catch (InvalidOperationException ex)
                {
                    // Il file e' arrivato da un'altra cartella (spostamento): la radice non ha quelle revisioni, si chiede il log al file.
                    BackendLog.Info("Log righe: -g sulla radice non riuscito, log del solo file: " + ex.Message);
                    entries = await _svnService.GetLogAsync(line.File, limit, lineFilter with { IncludeMerged = false }, token);
                }
            }
            else
                entries = await _svnService.GetLogAsync(path, limit, _filter with { StopOnCopy = _stopOnCopy, IncludeMerged = _includeMerged }, token);

            if (line is { Chain: { } chain })
                entries = entries.Select(e => e with { Children = OnlyChain(e.Children, chain) }).ToList();   // catena gia' trovata: nessun altro diff
            else if (line is { Texts.Count: > 0 } && _includeMerged)
                entries = await PruneByLineAsync(entries, line, path, token);

            var dtos = entries.SelectMany(e => Flatten(e, 0)).ToList();
            await EnsureAffectedBaseAsync(path, token);
            var current = CurrentRevision(entries, await WorkingRevisionAsync(path, token));
            var updateScope = UpdateScope(path);

            lock (_lock)
            {
                token.ThrowIfCancellationRequested();
                _limit = limit;
                _entries = dtos;
                _current = current;
                _updateScope = updateScope;
                // Se svn ha restituito tutte quelle richieste, ce ne possono essere altre (non nella storia delle righe: l'elenco e' completo).
                _canMore = line is null && entries.Count >= limit;
                // La selezione sopravvive solo se la revisione e' ancora in elenco.
                if (_sel is { } sel && !dtos.Any(d => d.Rev == sel))
                {
                    _sel = null;
                    _diff = string.Empty;
                }
            }

            if (line is { Note: { } note } && dtos.Count > 0)
                Set(note, err: line.Warn, guard: token);
            else if (line is not null)
                Set(dtos.Count == 0 ? Loc.T("Nessuna revisione trovata.")
                    : Loc.T("{0} revisioni hanno toccato le righe {1}{2}.", entries.Count, LineRange(line.From, line.To),
                        line.LocalOnly > 0 ? Loc.T(" ({0} righe non ancora committate)", line.LocalOnly) : ""), err: false, guard: token);
            else
                Set(dtos.Count == 0 ? Loc.T("Nessuna revisione trovata.") : Loc.T("{0} revisioni caricate{1}.", dtos.Count, _filter.IsEmpty ? "" : Loc.T(" (filtro attivo)")), err: false, guard: token);

            _ = AddWorkItemsAsync(token); // in secondo piano: il Log si vede subito, i badge Azure arrivano dopo
            return true;
        }
        catch (Exception) when (token.IsCancellationRequested && !ct.IsCancellationRequested)
        {
            return false;
        }
        catch (Exception ex) when (!token.IsCancellationRequested)
        {
            Set(Loc.T("Errore: {0}", ex.Message), err: true, guard: token);
            return true;
        }
        finally
        {
            if (held)
                _loadGate.Release();
        }
    }

    // Percorso del repository della cartella o del file di cui si legge il log (/trunk/src): serve all'opzione "solo percorsi interessati" (come TortoiseSVN).
    private string? _affectedBase;
    private string? _affectedBaseFor;

    private async Task EnsureAffectedBaseAsync(string path, CancellationToken ct)
    {
        if (_affectedBaseFor == path)
            return;
        string? result = null;
        try
        {
            if (RepositoryUrl.IsMatch(path))
                result = Uri.UnescapeDataString(path.TrimEnd('/')[(await RepoRootAsync(path, ct)).Length..]);
            else
            {
                var isFile = File.Exists(path);
                var info = await _svnService.GetInfoAsync(isFile ? System.IO.Path.GetDirectoryName(path)! : path, ct);
                var rel = Uri.UnescapeDataString(info.RelativeUrl).TrimStart('^').TrimEnd('/');
                result = isFile ? rel + "/" + System.IO.Path.GetFileName(path) : rel;
            }
        }
        catch (Exception ex) when (!ct.IsCancellationRequested)
        {
            BackendLog.Info("Log: percorso nel repository non disponibile: " + ex.Message);
        }

        lock (_lock)
        {
            _affectedBase = string.IsNullOrEmpty(result) ? "/" : (result.StartsWith('/') ? result : "/" + result);
            _affectedBaseFor = path;
        }
    }

    /// <summary>
    /// Cosa si puo' aggiornare dal Log (tasto destro > Update a questa revisione): null per un URL o senza working copy,
    /// "wc" se il log e' della radice della working copy, "file"/"dir" se e' di un elemento dentro (si offre anche "solo questo").
    /// </summary>
    internal static string? UpdateScope(string? path)
    {
        if (string.IsNullOrWhiteSpace(path) || RepositoryUrl.IsMatch(path))
            return null;
        var isFile = File.Exists(path);
        var root = SvnService.FindSvnRoot(isFile ? System.IO.Path.GetDirectoryName(path)! : path);
        if (root is null)
            return null;
        if (string.Equals(System.IO.Path.GetFullPath(root).TrimEnd('\\', '/'), System.IO.Path.GetFullPath(path).TrimEnd('\\', '/'), StringComparison.OrdinalIgnoreCase))
            return "wc";
        return isFile ? "file" : "dir";
    }

    /// <summary>
    /// Update della working copy (<paramref name="scope"/> "wc") o del solo elemento del log ("item") alla revisione <paramref name="rev"/>.
    /// Con modifiche locali chiede conferma (svn le unisce alla revisione, possono nascere conflitti). Poi ricarica il log: "sei qui" si sposta.
    /// </summary>
    private async Task UpdateToAsync(long rev, string scope, CancellationToken ct)
    {
        string path;
        lock (_lock)
            path = _path;
        var kind = UpdateScope(path);
        if (kind is null || _changes is null || _host is null)
        {
            Set(Loc.T("Update non disponibile: il log non è di una working copy."), err: true);
            return;
        }

        var isFile = File.Exists(path);
        var root = SvnService.FindSvnRoot(isFile ? System.IO.Path.GetDirectoryName(path)! : path)!;
        var target = scope == "item" ? path : root;
        var revision = rev.ToString(System.Globalization.CultureInfo.InvariantCulture);

        IReadOnlyList<SvnFileStatus> status;
        try
        {
            status = await _svnService.GetStatusAsync(target, ct);
        }
        catch (Exception ex) when (!ct.IsCancellationRequested)
        {
            Set(Loc.T("Errore: {0}", ex.Message), err: true);
            return;
        }

        var dirty = status.Count(s => s.Status is SvnStatusKind.Modified or SvnStatusKind.Added or SvnStatusKind.Deleted or SvnStatusKind.Replaced or SvnStatusKind.Conflicted);
        var what = scope == "item" ? System.IO.Path.GetFileName(target.TrimEnd('\\', '/')) : Loc.T("la working copy");
        var question = dirty > 0
            ? Loc.T("Update di {0} alla revisione r{1}.\n\nCi sono modifiche locali in {2} file: svn le unisce alla revisione e possono nascere conflitti. Continuare?", what, revision, dirty)
            : Loc.T("Update di {0} alla revisione r{1}?", what, revision);
        if (await _host.PromptAsync(question, [Loc.T("Update"), Loc.T("Annulla")]) != 0)
            return;

        await _changes.UpdateToRevisionFromLogAsync([target], revision, ct);
        lock (_lock)
        {
            if (!string.Equals(_path, path, StringComparison.OrdinalIgnoreCase))
                return; // nel frattempo l'utente ha aperto un altro log
        }

        await LoadAsync(_limit, ct);
    }

    /// <summary>
    /// Azure DevOps attivo: badge (numero, tipo, stato attuale) sulle revisioni che citano work item nel formato dell'estensione.
    /// Una sola richiesta per tutti gli id della pagina (con cache); le revisioni senza link non costano nulla. Un errore non tocca il log.
    /// </summary>
    private async Task AddWorkItemsAsync(CancellationToken ct)
    {
        if (_changes?.Azure is not { } az)
            return;
        List<LogEntryDto> entries;
        lock (_lock)
            entries = _entries.ToList();
        var ids = entries.SelectMany(e => WorkItemText.IdsIn(e.Msg)).Distinct().ToList();
        if (ids.Count == 0)
            return;
        try
        {
            if (!(await az.SettingsAsync(ct)).Ready)
                return;
            var items = (await az.GetItemsAsync(ids, ct)).ToDictionary(w => w.Id);
            var decorated = entries.Select(e =>
            {
                var wi = WorkItemText.IdsIn(e.Msg).Where(items.ContainsKey).Select(i => items[i]).Select(w => new AzItemDto(w.Id, w.Type, w.Title, w.State, w.Url)).ToList();
                return wi.Count > 0 ? e with { Wi = wi } : e;
            }).ToList();
            lock (_lock)
            {
                // un caricamento piu' recente ha annullato questo token: i badge vecchi si scartano
                if (ct.IsCancellationRequested || !_entries.Select(e => e.Rev).SequenceEqual(entries.Select(e => e.Rev)))
                    return;
                _entries = decorated;
            }

            NotifyChanged();
        }
        catch (Exception ex)
        {
            BackendLog.Info("Log: work item Azure non letti: " + ex.Message);
        }
    }

    /// <summary>
    /// Revisione della working copy (cartella: contando anche quello che ha gia', es. i propri commit; file: la sua);
    /// null per un URL o se non si legge.
    /// </summary>
    private async Task<long?> WorkingRevisionAsync(string path, CancellationToken ct)
    {
        if (RepositoryUrl.IsMatch(path))
            return null;
        SvnInfo info;
        try
        {
            info = await _svnService.GetInfoAsync(path, ct);
        }
        catch (Exception ex) when (!ct.IsCancellationRequested)
        {
            BackendLog.Info("Log: revisione della working copy non disponibile: " + ex.Message);
            return null;
        }

        if (File.Exists(path))
            return info.Revision;
        try
        {
            var head = await _svnService.GetHeadRevisionAsync(info.Url, ct);
            return (await WorkingRevision.ResolveAsync(_svnService, path, info, head, ct)).Effective;
        }
        catch (Exception ex) when (!ct.IsCancellationRequested)
        {
            BackendLog.Info("Log: revisioni gia' presenti non controllate: " + ex.Message);
            return info.Revision;
        }
    }

    /// <summary>
    /// La riga "sei qui": la working copy aggiornata a r<paramref name="wcRevision"/> contiene la revisione piu' recente dell'elenco
    /// non successiva a quella (il log elenca solo le revisioni che hanno toccato il percorso, quindi r<paramref name="wcRevision"/> spesso
    /// non c'e'). Solo revisioni del ramo (non quelle entrate per merge). Null se sono tutte piu' recenti della working copy.
    /// </summary>
    internal static long? CurrentRevision(IReadOnlyList<SvnLogEntry> entries, long? wcRevision)
        => wcRevision is { } wc && entries.Where(e => e.Revision <= wc).Select(e => (long?)e.Revision).Max() is { } r ? r : null;

    private void SetFilter(JsonElement args)
    {
        string Get(string n) => args.ValueKind == JsonValueKind.Object && args.TryGetProperty(n, out var v) && v.ValueKind == JsonValueKind.String ? (v.GetString() ?? "").Trim() : "";
        static DateOnly? Day(string s) => DateOnly.TryParseExact(s, "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out var d) ? d : null;
        var f = new LogFilterDto(Get("author"), Get("text"), Get("path"), Get("from"), Get("to"));
        var from = Day(f.From);
        var to = Day(f.To);
        if (from > to)
        {
            (from, to) = (to, from);
            f = f with { From = f.To, To = f.From };
        }

        lock (_lock)
        {
            _filterText = f;
            _filter = new SvnLogFilter(f.Author, f.Text, f.Path, from, to);
        }
    }

    private void CloseFiles()
    {
        lock (_lock)
        {
            _filesKind = null;
            _files = [];
        }
    }

    /// <summary>Esegue un comando di diff: gli errori diventano il messaggio della vista (mai eccezioni verso l'host).</summary>
    private async Task GuardAsync(Func<Task> action)
    {
        try
        {
            if (_diffs is null || _host is null)
                throw new InvalidOperationException(Loc.T("diff non disponibile"));
            await action();
        }
        catch (ArgumentException ex)
        {
            Set(Loc.T("Errore: {0}", ex.Message), err: true);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            Set(Loc.T("Errore diff: {0}", ex.Message), err: true);
        }
    }

    private async Task<string> RepoRootAsync(string path, CancellationToken ct)
    {
        if (_repoRootFor != path || _repoRoot is null)
        {
            _repoRoot = (await _svnService.GetRepositoryRootAsync(path, ct)).TrimEnd('/');
            _repoRootFor = path;
        }

        return _repoRoot;
    }

    /// <summary>Clic su un file dell'elenco del merge: diff nativo (una revisione: <c>r-1 ↔ r</c>; piu' revisioni: prima della prima e dopo l'ultima che lo tocca).</summary>
    private async Task OpenMergeFileAsync(JsonElement args, CancellationToken ct)
    {
        long? rev = args.TryGetProperty("rev", out _) ? Args.Long(args, "rev") : null;
        var (url, name, left, right) = await Merge!.ResolveFileAsync(rev, Args.Str(args, "p"), ct);
        await _diffs!.OpenRevisionsAsync(url, name, left, right, ct);
        Merge.Report(Loc.T("Diff aperto: {0}", DiffOpener.Title(name, left, right)), err: false);
    }

    /// <summary>Come <see cref="GuardAsync"/>, ma in modalita' merge lo stato del Log e' quello del merge: l'esito va li'.</summary>
    private async Task GuardMergeAsync(Func<Task> action)
    {
        try
        {
            if (_diffs is null || _host is null)
                throw new InvalidOperationException(Loc.T("diff non disponibile"));
            await action();
        }
        catch (ArgumentException ex)
        {
            Merge!.Report(Loc.T("Errore: {0}", ex.Message), err: true);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            Merge!.Report(Loc.T("Errore diff: {0}", ex.Message), err: true);
        }
    }

    /// <summary>Menu "Apri file di questa revisione nell'editor": esporta il file alla revisione e lo apre in sola lettura.</summary>
    private async Task OpenRevisionInEditorAsync(long rev, int index, CancellationToken ct)
    {
        string path;
        LogPathDto file;
        lock (_lock)
        {
            path = _path;
            var entry = _entries.FirstOrDefault(e => e.Rev == rev) ?? throw new ArgumentException(Loc.T("Revisione {0} non presente nell'elenco.", rev));
            if (index < 0 || index >= entry.Paths.Count)
                throw new ArgumentException(Loc.T("File non presente nella revisione."));
            file = entry.Paths[index];
        }

        if (file.K == "dir")
            throw new ArgumentException(Loc.T("è una cartella: scegli un file."));
        var name = System.IO.Path.GetFileName(file.P);
        Set(Loc.T("Esporto {0} alla revisione r{1}...", name, rev), err: false, loading: true);
        var (exported, note) = await _diffs!.ExportForEditorAsync(await RepoRootAsync(path, ct) + file.P, name, file.A, rev, ct);
        if (exported is null)
        {
            Set(note!, err: true);
            return;
        }

        await _host!.OpenFileAsync(exported);
        Set(note ?? Loc.T("{0} aperto alla revisione r{1} (sola lettura).", name, rev), err: false);
    }

    /// <summary>Clic su un file di una revisione: diff nativo <c>r-1 ↔ r</c> (per i file aggiunti/eliminati un lato e' vuoto).</summary>
    private async Task OpenRevisionFileAsync(long rev, int index, CancellationToken ct)
    {
        string path;
        LogPathDto file;
        lock (_lock)
        {
            path = _path;
            var entry = _entries.FirstOrDefault(e => e.Rev == rev) ?? throw new ArgumentException(Loc.T("Revisione {0} non presente nell'elenco.", rev));
            if (index < 0 || index >= entry.Paths.Count)
                throw new ArgumentException(Loc.T("File non presente nella revisione."));
            file = entry.Paths[index];
        }

        if (file.K == "dir")
            throw new ArgumentException(Loc.T("è una cartella: scegli un file."));
        var url = await RepoRootAsync(path, ct) + file.P;
        var (l, r) = DiffOpener.ForRevision(file.A, rev);
        var name = System.IO.Path.GetFileName(file.P);
        await _diffs!.OpenRevisionsAsync(url, name, l, r, ct);
        Set(Loc.T("Diff aperto: {0}", DiffOpener.Title(name, l, r)), err: false);
    }

    /// <summary>Ctrl+clic su un'altra revisione: elenca i file cambiati tra le due (<c>svn diff --summarize</c>).</summary>
    private async Task CompareAsync(long a, long b, CancellationToken ct)
    {
        string path;
        lock (_lock)
        {
            if (!_entries.Any(e => e.Rev == a) || !_entries.Any(e => e.Rev == b))
                throw new ArgumentException(Loc.T("revisione non presente nell'elenco."));
            path = _path;
        }

        if (a > b)
            (a, b) = (b, a);
        Set(Loc.T("Confronto r{0} ↔ r{1}...", a, b), err: false, loading: true);
        var changes = await _svnService.GetChangedBetweenAsync(path, a, b, ct);
        lock (_lock)
        {
            _filesKind = "compare";
            _filesTitle = Loc.T("File cambiati tra r{0} e r{1}", a, b);
            _filesBase = path;
            _files = changes;
            _cmpFrom = a;
            _cmpTo = b;
        }

        Set(changes.Count == 0 ? Loc.T("Nessun file cambiato tra r{0} e r{1}.", a, b) : Loc.T("{0} file cambiati tra r{1} e r{2}.", changes.Count, a, b), err: false);
    }

    /// <summary>Diff di cartella: elenco dei file modificati (<c>svn status</c>); ogni clic apre il diff nativo BASE ↔ working copy.</summary>
    private async Task ShowFolderAsync(string typed, CancellationToken ct)
    {
        string folder;
        try
        {
            folder = System.IO.Path.GetFullPath(typed.Trim());
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException)
        {
            throw new ArgumentException(Loc.T("percorso non valido."));
        }

        if (!Directory.Exists(folder) || SvnService.FindSvnRoot(folder) is not { } root)
            throw new ArgumentException(Loc.T("non è una working copy SVN."));

        Merge?.Close();
        if (CurrentPath.Length == 0)
        {
            lock (_lock)
                _path = root;
            await LoadAsync(PageSize, ct);
        }

        Set(Loc.T("Lettura delle modifiche..."), err: false, loading: true);
        var changes = new List<SvnChange>();
        foreach (var s in await _svnService.GetStatusAsync(folder, ct))
        {
            var action = s.Status switch
            {
                SvnStatusKind.Added => "A",
                SvnStatusKind.Deleted or SvnStatusKind.Missing => "D",
                SvnStatusKind.Replaced => "R",
                SvnStatusKind.Modified or SvnStatusKind.Conflicted => "M",
                _ => null,
            };
            var full = System.IO.Path.GetFullPath(System.IO.Path.Combine(folder, s.Path));
            if (action is not null && !Directory.Exists(full))
                changes.Add(new SvnChange(action, full));
        }

        lock (_lock)
        {
            _filesKind = "folder";
            _filesTitle = Loc.T("Modifiche in {0}", folder);
            _filesBase = folder;
            _files = changes;
        }

        Set(changes.Count == 0 ? Loc.T("Nessuna modifica nella cartella.") : Loc.T("{0} file modificati.", changes.Count), err: false);
    }

    private async Task OpenListedFileAsync(int index, CancellationToken ct)
    {
        string kind;
        SvnChange file;
        long from, to;
        lock (_lock)
        {
            if (_filesKind is null || index < 0 || index >= _files.Count)
                throw new ArgumentException(Loc.T("file non presente nell'elenco."));
            kind = _filesKind;
            file = _files[index];
            (from, to) = (_cmpFrom, _cmpTo);
        }

        if (kind == "folder")
        {
            await _diffs!.OpenWorkingAsync(file.Path, ct);
            return;
        }

        var (l, r) = DiffOpener.ForRange(file.Action, from, to);
        await _diffs!.OpenRevisionsAsync(file.Path, System.IO.Path.GetFileName(file.Path), l, r, ct);
    }

    /// <summary>"Apri come patch": il vecchio .diff unico della cartella, aperto come documento.</summary>
    private async Task OpenPatchAsync(CancellationToken ct)
    {
        string folder;
        lock (_lock)
        {
            if (_filesKind != "folder")
                throw new ArgumentException(Loc.T("nessuna cartella selezionata."));
            folder = _filesBase;
        }

        var text = await _svnService.GetFileDiffAsync(folder, ct);
        if (string.IsNullOrWhiteSpace(text))
        {
            Set(Loc.T("Nessuna modifica."), err: false);
            return;
        }

        var file = await _diffs!.WriteTempAsync($"Diff {System.IO.Path.GetFileName(folder.TrimEnd('\\', '/'))}.diff", text, ct);
        await _host!.OpenFileAsync(file);
    }

    internal static LogEntryDto ToDto(SvnLogEntry e, int depth = 0) => new(
        e.Revision, e.Author, e.Date.ToString("o"), e.Message,
        (e.Paths ?? []).Select(p => new LogPathDto(NormalizeAction(p.Action), p.Path, p.Kind == "dir" ? "dir" : null)).ToList(),
        depth, e.ReverseMerge);

    /// <summary>Elenco piatto in ordine di visita: la revisione, poi quelle entrate per merge (<c>Depth</c> &gt; 0).</summary>
    internal static IEnumerable<LogEntryDto> Flatten(SvnLogEntry e, int depth)
        => new[] { ToDto(e, depth) }.Concat((e.Children ?? []).SelectMany(c => Flatten(c, depth + 1)));

    private static string NormalizeAction(string action) => action is "A" or "M" or "D" or "R" ? action : "M";

    /// <summary>Carica il diff della revisione scelta (deve essere una di quelle caricate).</summary>
    private async Task SelectAsync(long revision, CancellationToken ct)
    {
        // scegliere un'altra revisione annulla il diff precedente: niente messaggi o "caricamento" in ritardo
        CancellationTokenSource mine;
        lock (_lineLock)
        {
            _diffCts?.Cancel();
            mine = _diffCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        }

        try { await SelectCoreAsync(revision, mine.Token); }
        catch (OperationCanceledException) when (mine.IsCancellationRequested && !ct.IsCancellationRequested) { /* superato */ }
        finally
        {
            lock (_lineLock)
                if (ReferenceEquals(_diffCts, mine)) _diffCts = null;
            mine.Dispose();
        }
    }

    private async Task SelectCoreAsync(long revision, CancellationToken ct)
    {
        string path;
        bool merged;
        lock (_lock)
        {
            if (!_entries.Any(e => e.Rev == revision))
                throw new ArgumentException(Loc.T("Revisione {0} non presente nell'elenco.", revision));

            path = _path;
            merged = _entries.First(e => e.Rev == revision).Depth > 0;
            _sel = revision;
            _diff = Loc.T("Caricamento diff...");
        }

        Set(Loc.T("Caricamento diff per revisione {0}...", revision), err: false, loading: true, ct);
        try
        {
            // una revisione entrata per merge sta su un altro ramo: il diff -c si chiede alla radice del repository
            var diff = await _svnService.GetDiffAsync(merged ? await RepoRootAsync(path, ct) : path, revision, ct);
            LineScope? line;
            lock (_lock)
                line = _line;
            if (line is not null)
            {
                // Storia delle righe: solo il file e, per le revisioni del ramo, solo i blocchi che toccano le righe seguite.
                if (merged)
                    diff = LineHistory.OnlyFile(diff, line.RelPath);
                if (line.Lines?.TryGetValue(revision, out var touched) == true)
                    diff = LineHistory.FocusDiff(diff, touched);
                else if (line.Texts is { Count: > 0 } texts && LineHistory.MatchAdded(diff, texts) is { Count: > 0 } hit)
                    diff = LineHistory.FocusDiff(diff, hit);   // senza numeri di riga (via veloce, merge): si cerca nel diff il punto delle righe
            }

            ct.ThrowIfCancellationRequested();
            lock (_lock)
            {
                if (_sel == revision)
                    _diff = string.IsNullOrWhiteSpace(diff) ? Loc.T("(nessuna differenza testuale per questa revisione)") : diff;
            }

            Set(Loc.T("Diff revisione {0} caricato.", revision), err: false, guard: ct);
        }
        catch (Exception ex) when (!ct.IsCancellationRequested)
        {
            lock (_lock)
                _diff = Loc.T("Errore nel caricamento del diff: {0}", ex.Message);
            Set(Loc.T("Errore diff: {0}", ex.Message), err: true);
        }
    }
}
