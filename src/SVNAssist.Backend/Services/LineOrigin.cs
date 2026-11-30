using System.Collections.Concurrent;
using System.IO;
using SVNAssist.Models;
using SVNAssist.Stores;

namespace SVNAssist.Services;

/// <summary>
/// Chi ha scritto davvero una riga arrivata per merge, senza <c>svn blame -g</c> (lento: percorre la storia di tutti i rami).
/// Il blame normale dice la revisione (il merge M); qui si chiede a svn solo M (<c>log -g -r M</c>) e si cerca, tra le revisioni unite
/// che toccano il file, quella il cui diff aggiunge il testo della riga (anche a piu' livelli di merge). Risultati in cache.
/// </summary>
internal sealed class LineOrigin
{
    /// <summary>Origine trovata: revisione, autore, data, prima riga del messaggio; <paramref name="ViaRev"/> = il merge con cui e' arrivata.</summary>
    internal sealed record Origin(long Rev, string Author, DateTimeOffset? Date, string Message, long ViaRev);

    private const int MaxRevisions = 80;
    private readonly ISvnService _svn;
    private readonly object _lock = new();
    private readonly Dictionary<(string File, long Rev, string Text), Origin?> _cache = new();

    public LineOrigin(ISvnService svn) => _svn = svn;

    /// <summary>null = non e' un merge (la revisione del blame e' gia' l'origine) o l'origine non si trova: si tiene la revisione del blame.</summary>
    public async Task<Origin?> ResolveAsync(string file, long mergeRev, string text, Action<int, int>? progress, CancellationToken ct)
    {
        var key = (file, mergeRev, text.TrimEnd());
        lock (_lock)
            if (_cache.TryGetValue(key, out var hit))
                return hit;
        Origin? result = null;
        try
        {
            var root = SvnService.FindSvnRoot(Path.GetDirectoryName(file)!);
            if (root is not null && text.Trim().Length > 2)
            {
                var rel = Path.GetRelativePath(root, file).Replace('\\', '/');
                result = await FindAsync(root, rel, mergeRev, text, progress, ct);
            }
        }
        catch (Exception ex) when (!ct.IsCancellationRequested)
        {
            BackendLog.Info("Origine riga r" + mergeRev + ": " + ex.Message.Split('\n')[0]);
            return null;   // non si mette in cache un errore
        }

        lock (_lock)
            _cache[key] = result;
        return result;
    }

    private async Task<Origin?> FindAsync(string root, string rel, long mergeRev, string text, Action<int, int>? progress, CancellationToken ct)
    {
        IReadOnlyList<SvnLogEntry> entries;
        try
        {
            entries = await _svn.GetLogAsync(root, 1, new SvnLogFilter(IncludeMerged: true, Revisions: [mergeRev]), ct);
        }
        catch (InvalidOperationException)
        {
            return null;   // il file arriva da un'altra cartella: la radice non ha la revisione, si resta sul merge
        }

        var top = entries.FirstOrDefault(e => e.Revision == mergeRev);
        var kids = LogStore.KeepTouching(top?.Children, rel);
        if (top is null || kids is not { Count: > 0 })
            return null;

        var revs = new HashSet<long>();
        void Collect(IReadOnlyList<SvnLogEntry>? k) { foreach (var c in k ?? []) { revs.Add(c.Revision); Collect(c.Children); } }
        Collect(kids);
        if (revs.Count > MaxRevisions)
            return null;

        var rootUrl = (await _svn.GetRepositoryRootAsync(root, ct)).TrimEnd('/');
        var texts = new[] { text };
        var touches = new ConcurrentDictionary<long, bool>();
        int done = 0;
        using var gate = new SemaphoreSlim(4);
        await Task.WhenAll(revs.Select(async r =>
        {
            await gate.WaitAsync(ct);
            try
            {
                var diff = await _svn.GetDiffAsync(rootUrl, r, ct);
                touches[r] = LineHistory.MatchAdded(LineHistory.OnlyFile(diff, rel), texts).Count > 0;
            }
            catch (Exception ex) when (!ct.IsCancellationRequested)
            {
                BackendLog.Info("Origine riga: diff r" + r + ": " + ex.Message.Split('\n')[0]);
                touches[r] = false;
            }
            finally
            {
                gate.Release();
                progress?.Invoke(Interlocked.Increment(ref done), revs.Count);
            }
        }));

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
        if (best is null)
            return null;
        var msg = (best.Message ?? string.Empty).Replace("\r", string.Empty).Split('\n').FirstOrDefault(l => l.Trim().Length > 0)?.Trim() ?? string.Empty;
        return new Origin(best.Revision, best.Author, best.Date, msg, mergeRev);
    }
}
