using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace SVNAssist.Stores;

/// <summary>Una riga di notifica di svn: <c>K</c> = U/A/D/G/R (azione), C (conflitto), i (informazione, non si conta).</summary>
internal sealed record ProgressLineDto(string K, string T);

/// <summary>Avanzamento per revisione di un merge: <c>Label</c> ("r14041" o "r14041-r14060"), <c>First</c>/<c>Last</c> = posizioni (1-based) nell'intero merge, <c>Done</c> = revisioni gia' applicate, <c>Total</c> = revisioni del merge.</summary>
internal sealed record MergeStepDto(string Label, int First, int Last, int Done, int Total);

/// <summary>Pulsante d'azione della finestra di avanzamento dopo un annullamento: <c>Cmd</c> e' un comando UI (es. <c>switchResume</c>).</summary>
internal sealed record ProgressActionDto(string Label, string Cmd);

/// <summary>
/// Finestra di avanzamento modale (Switch, Merge, Update, Cleanup, Commit, Branch/Tag, controlli prima di un merge). <c>Total</c> manca: svn non lo dice, la UI mostra una barra
/// indeterminata e il contatore <c>Processed</c>. Resta aperta a fine operazione (<c>Running</c> falso) con il riepilogo.
/// </summary>
/// <param name="Origin">Vista che ha avviato l'operazione (<c>changes</c> | <c>log</c>): solo li' la finestra completa (barra, righe, Annulla); nell'altra una striscia non bloccante.</param>
/// <param name="Op"><c>switch</c> | <c>merge</c> | <c>update</c> | <c>cleanup</c> | <c>commit</c> | <c>copy</c> | <c>check</c> (anteprima, preparazione merge, controllo cartella).</param>
/// <param name="Cancellable">Mostra "Annulla": tutte tranne il cleanup, e solo mentre svn gira (il cleanup interrotto peggiora la working copy).</param>
/// <param name="Cancelling">Annullamento richiesto, svn in chiusura: il pulsante si disabilita.</param>
/// <param name="Cancelled">Fine per annullamento dell'utente (<c>Ok</c> falso); <c>Actions</c> sono i passi proposti.</param>
/// <param name="Omitted">Righe piu' vecchie non piu' in <c>Lines</c> (si tengono le ultime <see cref="OperationProgress.MaxLines"/>).</param>
internal sealed record ProgressDto(
    string Op, string Title, string Phase, bool Running, bool Ok, int Processed, int Conflicts, int Omitted,
    IReadOnlyList<ProgressLineDto> Lines, string Summary,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] IReadOnlyList<string>? ConflictPaths = null,
    bool Cancellable = false, bool Cancelling = false, bool Cancelled = false,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] IReadOnlyList<ProgressActionDto>? Actions = null, bool Warnings = false,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] int? Total = null,
    string Origin = "changes",
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] MergeStepDto? Step = null);

/// <summary>Stato condiviso della finestra di avanzamento: lo scrive l'operazione (anche da thread di svn), lo legge lo snapshot di Changes e di Log.</summary>
internal sealed partial class OperationProgress
{
    internal const int MaxLines = 300;
    private const int MaxConflictPaths = 50;

    private readonly object _lock = new();
    private readonly List<ProgressLineDto> _lines = [];
    private readonly List<string> _conflicts = [];
    private string _op = string.Empty, _title = string.Empty, _phase = string.Empty, _summary = string.Empty;
    private bool _open, _running, _ok, _cancelling, _cancelled, _warnings;
    private IReadOnlyList<ProgressActionDto>? _actions;
    private CancellationTokenSource? _cts;
    private int _processed, _conflictCount, _omitted;
    private int? _total;
    private string _origin = "changes";
    private MergeStepDto? _step;
    private bool _soft, _sealed;

    public event Action? Changed;

    internal bool IsOpen { get { lock (_lock) return _open; } }

    /// <summary>Apre la finestra. Restituisce il token da passare a svn: si annulla con <see cref="Cancel"/> oltre che con <paramref name="ct"/>.</summary>
    /// <param name="softCancel">"Annulla" non termina svn: chiede di fermarsi al termine del passaggio in corso (<see cref="SoftCancelRequested"/>); se il passaggio non finisce entro <see cref="SoftCancelGrace"/> si termina a forza.</param>
    internal CancellationToken Begin(string op, string title, string phase, CancellationToken ct = default, string origin = "changes", bool softCancel = false)
    {
        CancellationToken token;
        lock (_lock)
        {
            _origin = origin;
            (_step, _soft, _softRequested, _sealed) = (null, softCancel, false, false);
            (_open, _running, _ok, _op, _title, _phase, _summary) = (true, true, false, op, title, phase, string.Empty);
            (_processed, _conflictCount, _omitted, _total) = (0, 0, 0, null);
            (_cancelling, _cancelled, _actions, _warnings) = (false, false, null, false);
            _lines.Clear();
            _conflicts.Clear();
            _cts?.Dispose();
            _cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            token = _cts.Token;
        }

        Changed?.Invoke();
        return token;
    }

    private static bool IsCancellableOp(string op) => op is "switch" or "merge" or "update" or "commit" or "copy" or "check";

    /// <summary>svn ha finito e resta solo la rilettura dello stato: non c'e' piu' nulla da annullare (un "Annulla" arrivato tardi si ignora).</summary>
    internal void DisableCancel()
    {
        lock (_lock)
            (_sealed, _cancelling, _softRequested) = (true, false, false);
        Changed?.Invoke();
    }

    /// <summary>"Annulla": ferma svn (il runner termina il processo con l'albero). Ignorato se non cancellabile o gia' richiesto.</summary>
    internal bool Cancel()
    {
        CancellationTokenSource? hardLater = null;
        lock (_lock)
        {
            if (!_running || _sealed || _cancelling || !IsCancellableOp(_op) || _cts is null)
                return false;
            _cancelling = true;
            if (_soft)
            {
                _softRequested = true;
                hardLater = _cts;
            }
            else
                _cts.Cancel();
        }

        Changed?.Invoke();
        if (hardLater is not null)
        {
            // Il passaggio in corso di solito finisce in pochi secondi; se si pianta (rete) si termina a forza.
            var begin = _cts;
            _ = Task.Delay(SoftCancelGrace).ContinueWith(_ =>
            {
                lock (_lock)
                {
                    if (!_running || !ReferenceEquals(_cts, begin))
                        return;
                }

                try { begin?.Cancel(); }
                catch (ObjectDisposedException) { /* l'operazione e' finita */ }
            }, TaskScheduler.Default);
        }

        return true;
    }

    private bool _softRequested;

    /// <summary>Attesa massima del passaggio in corso dopo "Annulla" di un merge, poi svn viene terminato a forza.</summary>
    internal static TimeSpan SoftCancelGrace { get; set; } = TimeSpan.FromSeconds(30);

    /// <summary>"Annulla" premuto su un'operazione che si ferma da sola al termine del passaggio.</summary>
    internal bool SoftCancelRequested { get { lock (_lock) return _softRequested; } }

    /// <summary>Passaggio del merge in corso (per "Applico r14041 (3 di 7)" e la barra a revisioni).</summary>
    internal void SetStep(MergeStepDto? step)
    {
        lock (_lock)
            _step = step;
        NotifyLine(); // coalescente: con file:// i passaggi sono molti al secondo
    }

    /// <summary>Totale stimato degli elementi (<c>svn diff --summarize</c>): la barra diventa determinata. <c>null</c>/0 = resta indeterminata.</summary>
    internal void SetTotal(int? total)
    {
        lock (_lock)
            _total = total is > 0 ? total : null;
        Changed?.Invoke();
    }

    internal void SetPhase(string phase)
    {
        lock (_lock)
            _phase = phase;
        Changed?.Invoke();
    }

    /// <summary>Riga di stdout di svn (da qualunque thread).</summary>
    internal void Line(string raw)
    {
        var (kind, path) = Classify(raw);
        if (raw.Trim().Length == 0)
            return;
        lock (_lock)
        {
            if (!_open)
                return;
            if (kind != "i")
                _processed++;
            if (kind == "C")
            {
                _conflictCount++;
                if (_conflicts.Count < MaxConflictPaths)
                    _conflicts.Add(path);
            }

            _lines.Add(new ProgressLineDto(kind, raw.TrimEnd()));
            if (_lines.Count > MaxLines)
            {
                _lines.RemoveRange(0, _lines.Count - MaxLines);
                _omitted++;
            }
        }

        NotifyLine();
    }

    /// <summary>Intervallo minimo tra due notifiche per riga: ogni notifica fa rileggere e serializzare lo stato completo delle viste (Log con centinaia di revisioni compreso).</summary>
    internal static readonly TimeSpan LineNotifyInterval = TimeSpan.FromMilliseconds(150);

    private long _lastNotifyTicks;
    private int _trailingScheduled;

    /// <summary>
    /// Una riga per ogni file toccato (anche migliaia) non deve produrre migliaia di snapshot: si notifica al massimo ogni
    /// <see cref="LineNotifyInterval"/>, con una notifica in coda che garantisce l'ultimo stato (le righe sono comunque tutte in <c>_lines</c>).
    /// </summary>
    private void NotifyLine()
    {
        var now = Environment.TickCount64;
        var last = Interlocked.Read(ref _lastNotifyTicks);
        if (now - last >= LineNotifyInterval.TotalMilliseconds && Interlocked.CompareExchange(ref _lastNotifyTicks, now, last) == last)
        {
            Changed?.Invoke();
            return;
        }

        if (Interlocked.Exchange(ref _trailingScheduled, 1) == 0)
        {
            _ = Task.Delay(LineNotifyInterval).ContinueWith(_ =>
            {
                Interlocked.Exchange(ref _trailingScheduled, 0);
                Interlocked.Exchange(ref _lastNotifyTicks, Environment.TickCount64);
                Changed?.Invoke();
            }, TaskScheduler.Default);
        }
    }

    internal void Done(bool ok, string summary, int? conflicts = null, bool cancelled = false, IReadOnlyList<ProgressActionDto>? actions = null, bool warnings = false)
    {
        lock (_lock)
        {
            (_running, _ok, _summary, _phase, _conflictCount) = (false, ok, summary, string.Empty, conflicts ?? _conflictCount);
            (_cancelling, _cancelled, _actions, _warnings) = (false, cancelled, actions, warnings);
            (_step, _softRequested) = (null, false);
        }

        Changed?.Invoke();
    }

    internal void Close()
    {
        lock (_lock)
            (_open, _running, _cancelling) = (false, false, false);
        Changed?.Invoke();
    }

    internal int ConflictCount { get { lock (_lock) return _conflictCount; } }

    internal bool IsCancelling { get { lock (_lock) return _cancelling; } }

    internal int Processed { get { lock (_lock) return _processed; } }

    internal ProgressDto? GetSnapshot()
    {
        lock (_lock)
            return !_open ? null
                : new ProgressDto(_op, _title, _phase, _running, _ok, _processed, _conflictCount, _omitted, _lines.ToList(), _summary, _conflicts.Count > 0 ? _conflicts.ToList() : null,
                    _running && !_sealed && IsCancellableOp(_op), _cancelling, _cancelled, _actions, _warnings, _total, _origin, _step);
    }

    /// <summary>
    /// Classifica una riga: <c>U    path</c> (4 colonne di stato + percorso, anche <c>D         path</c> del cleanup), <c>Reverted 'path'</c>,
    /// <c>Restored 'path'</c>; <c>C</c> in una colonna = conflitto. Tutto il resto (<c>Updating '.':</c>, <c>--- Merging ...</c>, riepiloghi) e' informazione.
    /// </summary>
    internal static (string Kind, string Path) Classify(string raw)
    {
        var m = ActionLine().Match(raw);
        if (m.Success && m.Groups["cols"].Value.Trim().Length > 0)
        {
            var c = m.Groups["cols"].Value;
            return (c.Contains('C') ? "C" : c[0] is 'A' or 'D' or 'G' or 'R' ? c[0].ToString() : "U", m.Groups["path"].Value);
        }

        var r = Reverted().Match(raw);
        return r.Success ? ("R", r.Groups["path"].Value) : ("i", string.Empty);
    }

    [GeneratedRegex(@"^(?<cols>[ ADUCGER][ UCGM][ B][ C])\s+(?<path>\S.*?)\s*$")]
    private static partial Regex ActionLine();

    [GeneratedRegex(@"^(?:Reverted|Restored) '(?<path>.*)'\s*$")]
    private static partial Regex Reverted();
}
