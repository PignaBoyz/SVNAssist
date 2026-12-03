using SVNAssist.Models;

namespace SVNAssist.Services;

/// <summary>
/// <see cref="ISvnService"/> che ritrova <c>svn.exe</c> anche se viene installato dopo l'avvio.
/// </summary>
/// <remarks>
/// <see cref="SvnService"/> riceve il percorso di svn alla costruzione: se l'utente installa svn dalla
/// checklist dei prerequisiti mentre il pannello è aperto, senza questo wrapper servirebbe riavviare VS.
/// Finché svn non è stato trovato, ad ogni chiamata si ripete la ricerca (una scansione del PATH).
/// </remarks>
internal sealed class ReloadableSvnService : ISvnService
{
    private readonly Func<string?> _locate;
    private readonly Func<string, ISvnService> _create;
    private readonly object _gate = new();
    private ISvnService? _inner;
    private bool _located;

    public ReloadableSvnService(Func<string?>? locate = null, Func<string, ISvnService>? create = null, ISvnCredentialPrompt? credentials = null)
    {
        _locate = locate ?? SvnLocator.FindSvn;
        _create = create ?? (path => new SvnService(path, new ProcessRunner(), credentials: credentials));
    }

    private ISvnService Current
    {
        get
        {
            lock (_gate)
            {
                if (!_located && _locate() is { } path)
                {
                    _inner = _create(path);
                    _located = true;
                }

                // Senza svn: percorso segnaposto, le operazioni falliscono in modo gestito.
                return _inner ??= _create("svn.exe");
            }
        }
    }

    public Task<IReadOnlyList<SvnRemoteLock>> GetRemoteLocksAsync(string workingCopyPath, CancellationToken ct) => Current.GetRemoteLocksAsync(workingCopyPath, ct);
    public Task<IReadOnlyList<SvnRemoteLock>> GetRemoteLocksAsync(string workingCopyPath, IReadOnlyList<string> paths, CancellationToken ct) => Current.GetRemoteLocksAsync(workingCopyPath, paths, ct);
    public Task<IReadOnlyCollection<string>> GetIgnoredPathsAsync(string workingCopyPath, IReadOnlyList<string> paths, CancellationToken ct) => Current.GetIgnoredPathsAsync(workingCopyPath, paths, ct);
    public Task<IReadOnlyList<SvnFileStatus>> GetStatusAsync(string workingCopyPath, CancellationToken ct) => Current.GetStatusAsync(workingCopyPath, ct);
    public Task<long?> CommitAsync(IEnumerable<string> paths, string message, CancellationToken ct, IEnumerable<string>? includeAllUnder = null) => Current.CommitAsync(paths, message, ct, includeAllUnder);
    public Task<IReadOnlyList<SvnFileStatus>> GetLocalChangesAsync(string workingCopyPath, CancellationToken ct) => Current.GetLocalChangesAsync(workingCopyPath, ct);

    public Task AddAsync(IEnumerable<string> paths, CancellationToken ct, bool nonRecursive = false) => Current.AddAsync(paths, ct, nonRecursive);
    public Task DeleteAsync(IEnumerable<string> paths, CancellationToken ct, bool force = false) => Current.DeleteAsync(paths, ct, force);
    public Task<string> GetPatchAsync(string workingCopyPath, IEnumerable<string> paths, CancellationToken ct) => Current.GetPatchAsync(workingCopyPath, paths, ct);
    public Task<string> ApplyPatchAsync(string workingCopyPath, string patchFile, bool dryRun, CancellationToken ct) => Current.ApplyPatchAsync(workingCopyPath, patchFile, dryRun, ct);
    public Task MoveAsync(string source, string destination, CancellationToken ct) => Current.MoveAsync(source, destination, ct);
    public Task<string> GetNodeKindAsync(string path, CancellationToken ct) => Current.GetNodeKindAsync(path, ct);
    public Task RevertAsync(IEnumerable<string> paths, CancellationToken ct, bool recursive = true) => Current.RevertAsync(paths, ct, recursive);
    public Task ResolveAsync(string path, SvnConflictChoice accept, CancellationToken ct) => Current.ResolveAsync(path, accept, ct);
    public Task AddToIgnoreListAsync(string path, CancellationToken ct) => Current.AddToIgnoreListAsync(path, ct);
    public Task<UpdateResult> UpdateAsync(string workingCopyPath, CancellationToken ct) => Current.UpdateAsync(workingCopyPath, ct);
    public Task<UpdateResult> UpdateToRevisionAsync(string workingCopyPath, string revision, CancellationToken ct) => Current.UpdateToRevisionAsync(workingCopyPath, revision, ct);
    public Task<int?> CountChangesAsync(string path, string? targetUrl, string? revision, CancellationToken ct) => Current.CountChangesAsync(path, targetUrl, revision, ct);
    public Task CleanupAsync(string path, CancellationToken ct) => Current.CleanupAsync(path, ct);
    public Task<CleanupReport> CleanupAsync(string path, CleanupOptions options, CancellationToken ct) => Current.CleanupAsync(path, options, ct);
    public Task LockAsync(IEnumerable<string> paths, string? message, bool force, CancellationToken ct) => Current.LockAsync(paths, message, force, ct);
    public Task UnlockAsync(IEnumerable<string> paths, CancellationToken ct) => Current.UnlockAsync(paths, ct);
    public Task<IReadOnlyList<SvnLogEntry>> GetLogAsync(string targetPath, int maxEntries, CancellationToken ct) => Current.GetLogAsync(targetPath, maxEntries, ct);
    public Task<IReadOnlyList<SvnLogEntry>> GetLogAsync(string targetPath, int maxEntries, SvnLogFilter filter, CancellationToken ct) => Current.GetLogAsync(targetPath, maxEntries, filter, ct);
    public Task<string> GetLogWithDiffAsync(string filePath, CancellationToken ct) => Current.GetLogWithDiffAsync(filePath, ct);
    public Task<string> GetBlameXmlAsync(string filePath, CancellationToken ct) => Current.GetBlameXmlAsync(filePath, ct);
    public Task<string?> GetCopySourceAsync(string url, CancellationToken ct) => Current.GetCopySourceAsync(url, ct);
    public Task<string> CatAsync(string url, CancellationToken ct) => Current.CatAsync(url, ct);
    public Task<string> GetRepositoryRootAsync(string target, CancellationToken ct) => Current.GetRepositoryRootAsync(target, ct);
    public Task ExportRevisionAsync(string target, long revision, string destination, CancellationToken ct) => Current.ExportRevisionAsync(target, revision, destination, ct);
    public Task<IReadOnlyList<SvnChange>> GetChangedBetweenAsync(string target, long fromRevision, long toRevision, CancellationToken ct) => Current.GetChangedBetweenAsync(target, fromRevision, toRevision, ct);
    public Task<string> GetDiffAsync(string targetPath, long revision, CancellationToken ct) => Current.GetDiffAsync(targetPath, revision, ct);
    public Task<string> GetRevisionDiffForAiAsync(string url, long revision, CancellationToken ct) => Current.GetRevisionDiffForAiAsync(url, revision, ct);
    public Task<string> GetDiffForAiAsync(IReadOnlyList<string> paths, string? workingCopyPath, CancellationToken ct) => Current.GetDiffForAiAsync(paths, workingCopyPath, ct);
    public Task<string> GetFileDiffAsync(string filePath, CancellationToken ct) => Current.GetFileDiffAsync(filePath, ct);
    public Task ExportBaseAsync(string path, string destination, CancellationToken ct) => Current.ExportBaseAsync(path, destination, ct);
    public Task<bool> OpenNativeDiffAsync(string filePath, CancellationToken ct) => Current.OpenNativeDiffAsync(filePath, ct);
    public Task<string> GetBranchNameAsync(string workingCopyPath, CancellationToken ct) => Current.GetBranchNameAsync(workingCopyPath, ct);
    public Task<long> GetHeadRevisionAsync(string url, CancellationToken ct) => Current.GetHeadRevisionAsync(url, ct);
    public Task<SvnInfo> GetInfoAsync(string workingCopyPath, CancellationToken ct) => Current.GetInfoAsync(workingCopyPath, ct);
    public Task<IReadOnlyDictionary<string, long>> GetNodeRevisionsAsync(IReadOnlyList<string> paths, CancellationToken ct) => Current.GetNodeRevisionsAsync(paths, ct);
    public Task<Version?> GetSvnVersionAsync(CancellationToken ct) => Current.GetSvnVersionAsync(ct);
    public Task<IReadOnlyList<SvnListEntry>> ListEntriesAsync(string url, CancellationToken ct) => Current.ListEntriesAsync(url, ct);

    public Task<IReadOnlyDictionary<string, SvnConflictInfo>> GetConflictInfoAsync(IReadOnlyList<string> paths, CancellationToken ct) => Current.GetConflictInfoAsync(paths, ct);
    public Task<UpdateResult> SwitchAsync(string workingCopyPath, string url, CancellationToken ct, long? revision = null) => Current.SwitchAsync(workingCopyPath, url, ct, revision);
    public Task CopyAsync(string source, string destinationUrl, string message, long? revision, CancellationToken ct) => Current.CopyAsync(source, destinationUrl, message, revision, ct);
    public Task<IReadOnlyList<long>> GetEligibleRevisionsAsync(string workingCopyPath, string sourceUrl, CancellationToken ct) => Current.GetEligibleRevisionsAsync(workingCopyPath, sourceUrl, ct);
    public Task<IReadOnlyList<SvnLogEntry>> GetLogRangeAsync(string url, long min, long max, CancellationToken ct, bool withPaths = true) => Current.GetLogRangeAsync(url, min, max, ct, withPaths);
    public Task<MergeOutput> MergeAsync(string workingCopyPath, string sourceUrl, IReadOnlyList<long>? revisions, bool dryRun, CancellationToken ct) => Current.MergeAsync(workingCopyPath, sourceUrl, revisions, dryRun, ct);

    public Task<MergeOutput> MergeRangesAsync(string workingCopyPath, string sourceUrl, IReadOnlyList<(long First, long Last)> ranges, bool dryRun, CancellationToken ct) => Current.MergeRangesAsync(workingCopyPath, sourceUrl, ranges, dryRun, ct);
}
