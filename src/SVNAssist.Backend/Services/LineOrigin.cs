using System.Collections.Concurrent;
using System.IO;
using SVNAssist.Models;
using SVNAssist.Stores;

namespace SVNAssist.Services;

/// <summary>
/// Chi ha scritto davvero una riga arrivata per merge, senza <c>svn blame -g</c> (lento: percorre la storia di tutti i rami).
/// Il blame normale dice la revisione (il merge M); qui si chiede a svn solo M (<c>log -g -r M</c>) e si cerca, tra le revisioni unite
/// che toccano il file, quella il cui diff aggiunge il testo della riga (a catena, per tutti i livelli di merge). Risultati in cache.
/// </summary>
internal sealed class LineOrigin
{
    /// <summary>
    /// Origine trovata: revisione, autore, data, prima riga del messaggio; <paramref name="ViaRev"/> = il merge con cui e' arrivata.
    /// <paramref name="Merge"/> = la revisione e' un merge: con <paramref name="Problem"/> vuoto la riga e' stata scritta in quel merge
    /// (es. conflitto risolto a mano). <paramref name="Problem"/> valorizzato = non si e' arrivati a chi l'ha scritta (non va in cache).
    /// </summary>
    internal sealed record Origin(long Rev, string Author, DateTimeOffset? Date, string Message, long ViaRev, string FullMessage = "", string Branch = "",
        bool Merge = false, string Problem = "");

    private const int MaxRevisions = 80, BudgetSeconds = 25;
    private readonly ISvnService _svn;
    private readonly object _lock = new();
    private readonly Dictionary<(string File, long Rev, string Text), Origin> _cache = new();
    // Un solo limite per tutte le ricerche in corso: al massimo 8 diff alla volta, non 8 per riga.
    private readonly SemaphoreSlim _gate = new(8);
    // Cio' che dipende solo dalla revisione serve a tutte le righe di quel merge: una sola richiesta (gli errori non si tengono).
    private readonly Dictionary<(string Root, long Rev), SvnLogEntry?> _logs = new();
    private readonly Dictionary<(string Url, long Rev), string> _diffs = new();
    private int _diffChars;
    private const int MaxLogs = 64, MaxDiffs = 256, MaxDiffChars = 20_000_000; // oltre, si svuota

    public LineOrigin(ISvnService svn) => _svn = svn;

    private async Task<SvnLogEntry?> MergeLogAsync(string root, long rev, CancellationToken ct)
    {
        lock (_lock)
            if (_logs.TryGetValue((root, rev), out var hit))
                return hit;
        var entries = await _svn.GetLogAsync(root, 1, new SvnLogFilter(IncludeMerged: true, Revisions: [rev]), ct);
        var top = entries.FirstOrDefault(e => e.Revision == rev);
        if (top is null)
            return null;
        lock (_lock)
        {
            if (_logs.Count >= MaxLogs)
                _logs.Clear();
            _logs[(root, rev)] = top;
        }

        return top;
    }

    private async Task<string> RevisionDiffAsync(string url, long rev, CancellationToken ct)
    {
        lock (_lock)
            if (_diffs.TryGetValue((url, rev), out var hit))
                return hit;
        var diff = await _svn.GetDiffAsync(url, rev, ct);
        lock (_lock)
        {
            if (_diffs.Count >= MaxDiffs || _diffChars + diff.Length > MaxDiffChars)
            {
                _diffs.Clear();
                _diffChars = 0;
            }

            if (_diffs.TryAdd((url, rev), diff))
                _diffChars += diff.Length;
        }

        return diff;
    }

    /// <summary>
    /// Dati della revisione che ha scritto la riga: se non e' un merge la revisione del blame stessa, altrimenti si scende nei merge
    /// fino alla revisione che l'ha scritta (con <c>ViaRev</c> = il merge). Se non ci si arriva lo dice <c>Problem</c>; errori e tempo
    /// scaduto non restano in cache.
    /// </summary>
    public async Task<Origin> ResolveAsync(string file, long mergeRev, string text, Action<int, int>? progress, CancellationToken ct)
    {
        var key = (file, mergeRev, text.TrimEnd());
        lock (_lock)
            if (_cache.TryGetValue(key, out var hit))
                return hit;
        Origin result;
        try
        {
            var root = SvnService.FindSvnRoot(Path.GetDirectoryName(file)!);
            result = root is null
                ? Unknown(mergeRev, SvnTarget.NotWorkingCopyMessage)
                : await FindAsync(root, Path.GetRelativePath(root, file).Replace('\\', '/'), mergeRev, text, progress, ct);
        }
        catch (Exception ex) when (!ct.IsCancellationRequested)
        {
            BackendLog.Info("Origine riga r" + mergeRev + ": " + ex.Message.Split('\n')[0]);
            return Unknown(mergeRev, ex.Message.Split('\n')[0].Trim());
        }

        if (result.Problem.Length == 0)
            lock (_lock)
                _cache[key] = result;
        return result;
    }

    private static Origin Unknown(long rev, string problem) => new(rev, string.Empty, null, string.Empty, 0, Problem: problem);

    private async Task<Origin> FindAsync(string root, string rel, long mergeRev, string text, Action<int, int>? progress, CancellationToken ct)
    {
        var top = await MergeLogAsync(root, mergeRev, ct);
        if (top is null)
            return Unknown(mergeRev, Loc.T("la revisione non risulta nel log della working copy"));
        var self = Make(top, 0, rel);
        if (top.Children is not { Count: > 0 })
            return self;   // non e' un merge: l'ha scritta lei
        self = self with { Merge = true };
        var kids = LogStore.KeepTouching(top.Children, rel)!;
        if (kids.Count == 0)
            return self with { Problem = Loc.T("nessuna delle revisioni unite risulta toccare questo file") };
        if (text.Trim().Length <= 2)
            return self with { Problem = Loc.T("riga troppo breve per riconoscerla") };

        var revs = new HashSet<long>();
        void Collect(IReadOnlyList<SvnLogEntry>? k) { foreach (var c in k ?? []) { revs.Add(c.Revision); Collect(c.Children); } }
        Collect(kids);
        if (revs.Count > MaxRevisions)
            return self with { Problem = Loc.T("{0} revisioni unite da controllare, il limite è {1}", revs.Count, MaxRevisions) };

        var rootUrl = (await _svn.GetRepositoryRootAsync(root, ct)).TrimEnd('/');
        var texts = new[] { text };
        var touches = new ConcurrentDictionary<long, bool>();
        var errors = new ConcurrentQueue<string>();
        int done = 0;
        // Budget di tempo: oltre si dichiara che l'origine non e' stata trovata, senza far aspettare minuti.
        using var budget = CancellationTokenSource.CreateLinkedTokenSource(ct);
        budget.CancelAfter(TimeSpan.FromSeconds(BudgetSeconds));
        var bt = budget.Token;
        async Task<bool> AddsTextAsync(long r)
            => LineHistory.MatchAdded(LineHistory.OnlyFile(await RevisionDiffAsync(rootUrl, r, bt), rel), texts).Count > 0;
        try
        {
            await Task.WhenAll(revs.Select(async r =>
            {
                await _gate.WaitAsync(bt);
                try
                {
                    touches[r] = await AddsTextAsync(r);
                }
                catch (Exception ex) when (!bt.IsCancellationRequested)
                {
                    BackendLog.Info("Origine riga: diff r" + r + ": " + ex.Message.Split('\n')[0]);
                    errors.Enqueue(ex.Message.Split('\n')[0].Trim());
                }
                finally
                {
                    _gate.Release();
                    progress?.Invoke(Interlocked.Increment(ref done), revs.Count);
                }
            }));
            if (errors.TryPeek(out var error))
                return self with { Problem = error };   // con un diff mancante la revisione trovata potrebbe non essere quella vera

            // I piu' profondi che hanno scritto il testo; tra questi il piu' vecchio (la riga e' nata li').
            SvnLogEntry? best = null;
            bool Walk(IReadOnlyList<SvnLogEntry>? k)
            {
                bool any = false;
                foreach (var c in k ?? [])
                {
                    var below = Walk(c.Children);
                    if (!below && touches.GetValueOrDefault(c.Revision) && (best is null || c.Revision < best.Revision))
                        best = c;
                    any |= below || touches.GetValueOrDefault(c.Revision);
                }

                return any;
            }

            Walk(kids);
            if (best is null)   // nessuna revisione unita aggiunge il testo: lo ha scritto il merge, se il suo diff lo contiene davvero
                return await AddsTextAsync(mergeRev) ? self : self with { Problem = Loc.T("testo della riga non riconosciuto nei diff") };
            var found = Make(best, mergeRev, rel);
            if (best.Children is null)
                return found;
            // il piu' profondo e' a sua volta un merge
            return best.Children.Count > 0
                ? found with { Merge = true }
                : found with { Merge = true, Problem = Loc.T("nessuna delle revisioni unite risulta toccare questo file") };
        }
        catch (OperationCanceledException) when (bt.IsCancellationRequested && !ct.IsCancellationRequested)
        {
            return self with { Problem = Loc.T("tempo scaduto ({0} s)", BudgetSeconds) };
        }
    }

    private static Origin Make(SvnLogEntry e, long via, string rel)
    {
        var full = (e.Message ?? string.Empty).Replace("\r", string.Empty).Trim();
        var first = full.Split('\n').FirstOrDefault(l => l.Trim().Length > 0)?.Trim() ?? string.Empty;
        var suffix = "/" + rel.TrimStart('/');
        var path = (e.Paths ?? []).Select(p => p.Path).FirstOrDefault(p => p.EndsWith(suffix, StringComparison.OrdinalIgnoreCase));
        var branch = path is null ? string.Empty : path[..^suffix.Length];
        return new Origin(e.Revision, e.Author, e.Date, first, via, full, branch);
    }
}
