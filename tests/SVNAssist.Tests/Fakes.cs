using SVNAssist.Models;
using SVNAssist.Rpc;
using SVNAssist.Services;

namespace SVNAssist.Tests;

/// <summary>Impostazioni finte con valori modificabili (condivise dai test degli store).</summary>
internal sealed class StubSettings : ISvnAssistSettings
{
    public string Provider { get; set; } = "auto";
    public string AnthropicKey { get; set; } = string.Empty;
    public string ApiKey { get; set; } = string.Empty;
    public string Endpoint { get; set; } = "https://models.github.ai/inference/chat/completions";
    public string Language { get; set; } = "auto";
    public string WorkingCopy { get; set; } = string.Empty;
    public string Theme { get; set; } = "auto";
    public string UiLanguage { get; set; } = "it";
    public bool ShowUsage { get; set; }
    public bool ExplainIncoming { get; set; }
    public Task<bool> GetAiExplainIncomingAsync(CancellationToken ct) => Task.FromResult(ExplainIncoming);
    public Task<bool> GetAiShowUsageAsync(CancellationToken ct) => Task.FromResult(ShowUsage);

    public Task<string> GetAiProviderAsync(CancellationToken ct) => Task.FromResult(Provider);
    public string ClaudeModelSaved { get; set; } = "claude";
    public Task<string> GetClaudeModelAsync(CancellationToken ct) => Task.FromResult(ClaudeModelSaved);
    public Task<string> GetAnthropicApiKeyAsync(CancellationToken ct) => Task.FromResult(AnthropicKey);
    public string CopilotModelSaved { get; set; } = string.Empty;
    public Task<string> GetCopilotModelAsync(CancellationToken ct) => Task.FromResult(CopilotModelSaved);
    public Task<string> GetAiEndpointAsync(CancellationToken ct) => Task.FromResult(Endpoint);
    public Task<string> GetAiApiKeyAsync(CancellationToken ct) => Task.FromResult(ApiKey);
    public Task<string> GetAiModelAsync(CancellationToken ct) => Task.FromResult("model");
    public string GeminiKey { get; set; } = string.Empty;
    public Task<string> GetGeminiApiKeyAsync(CancellationToken ct) => Task.FromResult(GeminiKey);
    public string GeminiModelSaved { get; set; } = SettingDefinitions.DefaultGeminiModel;
    public Task<string> GetGeminiModelAsync(CancellationToken ct) => Task.FromResult(GeminiModelSaved);
    public bool SwitchReopenSolutionSaved { get; set; }   // i test dello switch esistenti non vogliono la chiusura della solution: spento di default nel finto
    public Task<bool> GetSwitchReopenSolutionAsync(CancellationToken ct) => Task.FromResult(SwitchReopenSolutionSaved);
    public bool LightweightModeSaved { get; set; }
    public Task<bool> GetLightweightModeAsync(CancellationToken ct) => Task.FromResult(LightweightModeSaved);
    public Task<string> GetDefaultLanguageAsync(CancellationToken ct) => Task.FromResult(Language);
    public Task<string> GetWorkingCopyPathAsync(CancellationToken ct) => Task.FromResult(WorkingCopy);
    public Task<string> GetWindowThemeAsync(CancellationToken ct) => Task.FromResult(Theme);
    public Task<string> GetUiLanguageAsync(CancellationToken ct) => Task.FromResult(UiLanguage);
    public Task SetWindowThemeAsync(string mode, CancellationToken ct) { Theme = mode; return Task.CompletedTask; }

    /// <summary>Impostazioni salvate con SetSettingAsync (le chiavi AI aggiornano anche i valori letti).</summary>
    public Dictionary<string, string> Saved { get; } = new(StringComparer.OrdinalIgnoreCase);

    public Task<AzureSettings> GetAzureAsync(CancellationToken ct)
    {
        string V(string k, string d) => Saved.TryGetValue(k, out var v) ? v : d;
        bool B(string k, bool d) => Saved.TryGetValue(k, out var v) ? string.Equals(v, "true", StringComparison.OrdinalIgnoreCase) : d;
        return Task.FromResult(new AzureSettings(B(SettingDefinitions.AzEnabled, false), V(SettingDefinitions.AzOrg, ""), V(SettingDefinitions.AzProject, ""),
            V(SettingDefinitions.AzPat, ""), B(SettingDefinitions.AzLinkOnCommit, true), B(SettingDefinitions.AzComment, false),
            V(SettingDefinitions.AzAuth, "pat"), V(SettingDefinitions.AzClientId, ""), V(SettingDefinitions.AzTenant, "")));
    }

    public Task SetSettingAsync(string key, string value, CancellationToken ct)
    {
        Saved[key] = value;
        switch (key)
        {
            case SettingDefinitions.AiProvider: Provider = value; break;
            case SettingDefinitions.AnthropicApiKey: AnthropicKey = value; break;
            case SettingDefinitions.AiApiKey: ApiKey = value; break;
            case SettingDefinitions.AiEndpoint: Endpoint = value; break;
            case SettingDefinitions.GeminiApiKey: GeminiKey = value; break;
            case SettingDefinitions.GeminiModel: GeminiModelSaved = value; break;
            case SettingDefinitions.SwitchReopenSolution: SwitchReopenSolutionSaved = !string.Equals(value, "false", StringComparison.OrdinalIgnoreCase); break;
            case SettingDefinitions.LightweightMode: LightweightModeSaved = string.Equals(value, "true", StringComparison.OrdinalIgnoreCase); break;
        }

        return Task.CompletedTask;
    }
}

/// <summary>Servizio SVN finto: restituisce stati preimpostati e registra le chiamate.</summary>
internal sealed class FakeSvnService : ISvnService
{
    public List<SvnFileStatus> Statuses { get; } = [];
    public List<IReadOnlyList<string>> Added { get; } = [];
    public List<IReadOnlyList<string>> Deleted { get; } = [];
    public List<IReadOnlyList<string>> Reverted { get; } = [];
    public List<(IReadOnlyList<string> Paths, string Message)> Commits { get; } = [];
    public List<(string Path, SvnConflictChoice Choice)> Resolved { get; } = [];
    public List<string> Ignored { get; } = [];
    public List<string> FileDiffs { get; } = [];
    /// <summary>Testo restituito da GetPatchAsync (vuoto = niente da salvare) e output di ApplyPatchAsync; registrano le chiamate.</summary>
    public string PatchText { get; set; } = "";
    public string PatchOutput { get; set; } = "";
    public List<IReadOnlyList<string>> PatchRequests { get; } = [];
    public List<(string File, bool DryRun)> PatchApplied { get; } = [];
    public Task<string> GetPatchAsync(string workingCopyPath, IEnumerable<string> paths, CancellationToken ct)
    {
        PatchRequests.Add(paths.ToList());
        return Task.FromResult(PatchText);
    }

    public Task<string> ApplyPatchAsync(string workingCopyPath, string patchFile, bool dryRun, CancellationToken ct)
    {
        PatchApplied.Add((patchFile, dryRun));
        return Task.FromResult(PatchOutput);
    }

    public List<IReadOnlyList<string>> AiDiffRequests { get; } = [];
    public int StatusCalls { get; private set; }
    public int BranchCalls { get; private set; }
    public int LogRequestedLimit { get; private set; }
    public int LogEntryCount { get; set; } = 500;

    /// <summary>Percorsi completi che il fake considera ignorati da svn (svn:ignore dell'utente).</summary>
    public HashSet<string> IgnoredPaths { get; } = new(StringComparer.OrdinalIgnoreCase);
    public List<IReadOnlyList<string>> IgnoredRequests { get; } = [];
    public bool IgnoredThrows { get; set; }
    public Task<IReadOnlyCollection<string>> GetIgnoredPathsAsync(string workingCopyPath, IReadOnlyList<string> paths, CancellationToken ct)
    {
        IgnoredRequests.Add(paths.ToList());
        if (IgnoredThrows)
            throw new InvalidOperationException("svn status --no-ignore fallito");
        return Task.FromResult<IReadOnlyCollection<string>>(paths.Where(IgnoredPaths.Contains).ToList());
    }

    public List<SvnRemoteLock> RemoteLocks { get; } = [];
    public List<IReadOnlyList<string>> RemoteLockRequests { get; } = [];
    public Task<IReadOnlyList<SvnRemoteLock>> GetRemoteLocksAsync(string workingCopyPath, CancellationToken ct) => Task.FromResult<IReadOnlyList<SvnRemoteLock>>(RemoteLocks.ToList());
    public Task<IReadOnlyList<SvnRemoteLock>> GetRemoteLocksAsync(string workingCopyPath, IReadOnlyList<string> paths, CancellationToken ct)
    {
        RemoteLockRequests.Add(paths.ToList());
        var set = paths.ToHashSet(StringComparer.OrdinalIgnoreCase);
        return Task.FromResult<IReadOnlyList<SvnRemoteLock>>(RemoteLocks.Where(l =>
        {
            var full = Path.IsPathRooted(l.Path) ? l.Path : Path.GetFullPath(Path.Combine(workingCopyPath, l.Path));
            return set.Contains(full) || set.Contains(l.Path);
        }).ToList());
    }
    public Task<IReadOnlyList<SvnFileStatus>> GetStatusAsync(string workingCopyPath, CancellationToken ct)
    {
        StatusCalls++;
        if (StatusError is not null)
            throw new InvalidOperationException(StatusError);
        return Task.FromResult<IReadOnlyList<SvnFileStatus>>(Statuses.ToList());
    }

    public int LocalChangesCalls { get; private set; }
    public Task<IReadOnlyList<SvnFileStatus>> GetLocalChangesAsync(string workingCopyPath, CancellationToken ct)
    {
        LocalChangesCalls++;
        if (StatusError is not null)
            throw new InvalidOperationException(StatusError);
        return Task.FromResult<IReadOnlyList<SvnFileStatus>>(Statuses.Where(s => s.Status != SvnStatusKind.Unversioned).ToList());
    }

    public string AiDiff { get; set; } = "@@ diff @@";
    public List<string> CommitWholeFolders { get; } = [];
    public List<bool> DeleteForced { get; } = [];
    public string? CommitError { get; set; }
    public string? StatusError { get; set; }
    /// <summary>Se impostato, il commit resta in attesa finché non lo si completa (per provare doppio click e refresh in corso).</summary>
    public TaskCompletionSource? CommitGate { get; set; }

    public async Task<long?> CommitAsync(
        IEnumerable<string> paths, string message, CancellationToken ct, IEnumerable<string>? includeAllUnder = null)
    {
        if (CommitGate is not null)
#pragma warning disable VSTHRD003 // il gate è di proprietà del test
            await CommitGate.Task.WaitAsync(ct);
#pragma warning restore VSTHRD003

        if (CommitError is not null)
            throw new InvalidOperationException(CommitError);
        CommitWholeFolders.AddRange(includeAllUnder ?? []);
        Commits.Add((paths.ToList(), message));
        return 42;
    }

    public Task AddAsync(IEnumerable<string> paths, CancellationToken ct, bool nonRecursive = false) { Added.Add(paths.ToList()); return Task.CompletedTask; }
    public Task DeleteAsync(IEnumerable<string> paths, CancellationToken ct, bool force = false) { Deleted.Add(paths.ToList()); DeleteForced.Add(force); return Task.CompletedTask; }
    public List<bool> RevertRecursive { get; } = [];
    public Exception? RevertError { get; set; }
    public Task RevertAsync(IEnumerable<string> paths, CancellationToken ct, bool recursive = true)
    {
        if (RevertError is not null) throw RevertError;
        Reverted.Add(paths.ToList());
        RevertRecursive.Add(recursive);
        // Il revert vero fa sparire dallo stato le modifiche dei percorsi indicati (i non versionati restano).
        Statuses.RemoveAll(s => s.Status != SvnStatusKind.Unversioned && Reverted[^1].Contains(s.Path, StringComparer.OrdinalIgnoreCase));
        return Task.CompletedTask;
    }
    /// <summary>Percorsi per cui <see cref="ResolveAsync"/> fallisce (prova della risoluzione di gruppo con un errore in mezzo).</summary>
    public HashSet<string> ResolveFailPaths { get; } = [];
    public Task ResolveAsync(string path, SvnConflictChoice accept, CancellationToken ct)
    {
        if (ResolveFailPaths.Contains(path))
            throw new InvalidOperationException("svn: E155010: boom " + Path.GetFileName(path));
        Resolved.Add((path, accept));
        return Task.CompletedTask;
    }
    public Task AddToIgnoreListAsync(string path, CancellationToken ct) { Ignored.Add(path); return Task.CompletedTask; }
    public int Updates { get; private set; }

    /// <summary>Update e switch non finiscono finche' il token non viene annullato (svn lungo; poi lanciano come il runner reale).</summary>
    public bool Hang { get; set; }

    private static async Task<UpdateResult> HangAsync(CancellationToken ct)
    {
        await Task.Delay(Timeout.Infinite, ct);
        return new UpdateResult(0, []);
    }

    public Task<UpdateResult> UpdateAsync(string workingCopyPath, CancellationToken ct)
    {
        Updates++;
        if (Hang)
            return HangAsync(ct);
        return UpdateError is not null ? throw new InvalidOperationException(UpdateError) : Task.FromResult(new UpdateResult(7, UpdateConflicts));
    }

    public IReadOnlyList<string> UpdateConflicts { get; set; } = [];

    public List<(string Path, string Revision)> UpdatedToRevision { get; } = [];
    public List<string> CleanedUp { get; } = [];
    public List<(IReadOnlyList<string> Paths, string? Message, bool Force)> Locked { get; } = [];
    public List<IReadOnlyList<string>> Unlocked { get; } = [];
    /// <summary>Se impostato, <see cref="LockAsync"/> fallisce con questo messaggio finché la chiamata non è con force.</summary>
    public string? LockErrorUnlessForced { get; set; }
    public string? UpdateError { get; set; }

    public Task<UpdateResult> UpdateToRevisionAsync(string workingCopyPath, string revision, CancellationToken ct)
    {
        UpdatedToRevision.Add((workingCopyPath, revision));
        return Task.FromResult(new UpdateResult(long.TryParse(revision, out var n) ? n : 9, []));
    }

    public Task CleanupAsync(string path, CancellationToken ct) { CleanedUp.Add(path); SwitchLog.Add("cleanup"); return Task.CompletedTask; }
    public List<CleanupOptions> CleanupOptionsUsed { get; } = [];
    public Task<SVNAssist.Services.CleanupReport> CleanupAsync(string path, CleanupOptions options, CancellationToken ct) { CleanupOptionsUsed.Add(options); CleanupAsync(path, ct); return Task.FromResult(CleanupReportToReturn); }
    public SVNAssist.Services.CleanupReport CleanupReportToReturn { get; set; } = new(0, 0);

    public Task LockAsync(IEnumerable<string> paths, string? message, bool force, CancellationToken ct)
    {
        if (LockErrorUnlessForced is not null && !force)
            throw new InvalidOperationException(LockErrorUnlessForced);
        Locked.Add((paths.ToList(), message, force));
        return Task.CompletedTask;
    }

    public Task UnlockAsync(IEnumerable<string> paths, CancellationToken ct) { Unlocked.Add(paths.ToList()); return Task.CompletedTask; }

    public Task<IReadOnlyList<SvnLogEntry>> GetLogAsync(string targetPath, int maxEntries, CancellationToken ct)
        => GetLogAsync(targetPath, maxEntries, new SvnLogFilter(), ct);

    public SvnLogFilter? LastLogFilter { get; private set; }
    public List<SvnLogPath> LogPaths { get; } = [];

    public int LogCalls { get; private set; }
    /// <summary>Se impostato, il log restituisce queste voci (con eventuali revisioni unite).</summary>
    public IReadOnlyList<SvnLogEntry>? LogResult { get; set; }
    /// <summary>Se impostato, il log resta in attesa di questo task (ignora l'annullamento, come uno svn che risponde in ritardo).</summary>
    public Task? LogGate { get; set; }

    public Task<IReadOnlyList<SvnLogEntry>> GetLogAsync(string targetPath, int maxEntries, SvnLogFilter filter, CancellationToken ct)
    {
        LogCalls++;
        LogRequestedLimit = maxEntries;
        LastLogFilter = filter;
        IReadOnlyList<SvnLogEntry> list = Enumerable.Range(1, Math.Min(maxEntries, LogEntryCount))
            .Select(i => new SvnLogEntry(i, "u", DateTimeOffset.UnixEpoch, $"m{i}", LogPaths.ToList())).ToList();
        list = LogResult ?? list;
        return LogGate is { } gate ? gate.ContinueWith(_ => list, TaskScheduler.Default) : Task.FromResult(list);
    }

    /// <summary>Testo restituito da <see cref="GetLogWithDiffAsync"/> (output di svn log --diff).</summary>
    public string LogWithDiff { get; set; } = string.Empty;

    public int LogWithDiffCalls { get; private set; }

    public Task<string> GetLogWithDiffAsync(string filePath, CancellationToken ct)
    {
        LogWithDiffCalls++;
        return Task.FromResult(LogWithDiff);
    }

    public string? CopySource { get; set; }

    public Task<string?> GetCopySourceAsync(string url, CancellationToken ct) => Task.FromResult(CopySource);
    public Dictionary<string, string> Files { get; } = new(StringComparer.OrdinalIgnoreCase);
    public Task<string> CatAsync(string url, CancellationToken ct) => Task.FromResult(Files.GetValueOrDefault(url) ?? string.Empty);

    public string BlameXml { get; set; } = "<blame><target/></blame>";
    public int BlameCalls { get; private set; }

    /// <summary>Se impostato, risponde al posto di <see cref="BlameXml"/> (errori, attese annullabili).</summary>
    public Func<CancellationToken, Task<string>>? BlameHandler { get; set; }

    public Task<string> GetBlameXmlAsync(string filePath, CancellationToken ct)
    {
        BlameCalls++;
        return BlameHandler?.Invoke(ct) ?? Task.FromResult(BlameXml);
    }

    public Task<string> GetRepositoryRootAsync(string target, CancellationToken ct) => Task.FromResult("file:///repo");

    public List<(string Target, long Rev, string Destination)> ExportedRevisions { get; } = [];

    public string? ExportContent { get; set; }

    public Task ExportRevisionAsync(string target, long revision, string destination, CancellationToken ct)
    {
        ExportedRevisions.Add((target, revision, destination));
        File.WriteAllText(destination, ExportContent ?? $"{target}@{revision}");
        return Task.CompletedTask;
    }

    public List<SvnChange> Changed { get; } = [];

    public Task<IReadOnlyList<SvnChange>> GetChangedBetweenAsync(string target, long fromRevision, long toRevision, CancellationToken ct)
        => Task.FromResult<IReadOnlyList<SvnChange>>(Changed.ToList());

    public List<long> DiffRevisions { get; } = [];

    /// <summary>Se impostato, risponde al posto di "diff" (attese annullabili).</summary>
    public Func<long, CancellationToken, Task<string>>? DiffHandler { get; set; }

    public Task<string> GetDiffAsync(string targetPath, long revision, CancellationToken ct)
    {
        lock (DiffRevisions)
            DiffRevisions.Add(revision);
        return DiffHandler?.Invoke(revision, ct) ?? Task.FromResult("diff");
    }

    public Task<string> GetDiffForAiAsync(IReadOnlyList<string> paths, string? workingCopyPath, CancellationToken ct)
    {
        AiDiffRequests.Add(paths);
        return Task.FromResult(AiDiff);
    }

    public Task<string> GetFileDiffAsync(string filePath, CancellationToken ct)
    {
        FileDiffs.Add(filePath);
        return Task.FromResult($"diff of {Path.GetFileName(filePath)}");
    }

    public List<(string Path, string Destination)> Exported { get; } = [];

    public Task ExportBaseAsync(string path, string destination, CancellationToken ct)
    {
        Exported.Add((path, destination));
        File.WriteAllText(destination, "BASE di " + Path.GetFileName(path));
        return Task.CompletedTask;
    }

    public Task<bool> OpenNativeDiffAsync(string filePath, CancellationToken ct) => Task.FromResult(false);

    public Task<string> GetBranchNameAsync(string workingCopyPath, CancellationToken ct)
    {
        BranchCalls++;
        return Task.FromResult("trunk");
    }

    public string InfoRelativeUrl { get; set; } = "^/trunk";
    public string RepoRoot { get; set; } = "file:///repo";
    public Version? SvnVersion { get; set; } = new(1, 14, 2);
    public long InfoRevision { get; set; } = 7;
    public long InfoLastChangedRev { get; set; } = 7;
    /// <summary>Ultima revisione del ramo sul server per <see cref="GetHeadRevisionAsync"/>; <see cref="HeadError"/> la fa fallire.</summary>
    public long HeadRevision { get; set; } = 7;
    public string? HeadError { get; set; }
    public List<string> HeadUrls { get; } = [];

    public Task<long> GetHeadRevisionAsync(string url, CancellationToken ct)
    {
        HeadUrls.Add(url);
        return HeadError is not null ? throw new InvalidOperationException(HeadError) : Task.FromResult(HeadRevision);
    }

    public Task<SvnInfo> GetInfoAsync(string workingCopyPath, CancellationToken ct)
    {
        BranchCalls++;
        return Task.FromResult(new SvnInfo(RepoRoot + InfoRelativeUrl[1..], InfoRelativeUrl, RepoRoot, InfoRevision, InfoLastChangedRev, "u", null));
    }

    public Task<Version?> GetSvnVersionAsync(CancellationToken ct) => Task.FromResult(SvnVersion);

    /// <summary>Revisioni degli elementi che la working copy ha (percorso dal repository), per <see cref="GetNodeRevisionsAsync"/>.</summary>
    public Dictionary<string, long> NodeRevisions { get; } = [];

    public Task<IReadOnlyDictionary<string, long>> GetNodeRevisionsAsync(IReadOnlyList<string> paths, CancellationToken ct)
        => Task.FromResult<IReadOnlyDictionary<string, long>>(NodeRevisions);

    /// <summary>Cartelle per URL (come le restituirebbe svn list); un URL assente = elenco vuoto. <see cref="Entries"/> ha la precedenza (con revisione, autore, data).</summary>
    public Dictionary<string, string[]> Folders { get; } = [];
    public Dictionary<string, SvnListEntry[]> Entries { get; } = [];
    public List<string> Listed { get; } = [];

    public Task<IReadOnlyList<SvnListEntry>> ListEntriesAsync(string url, CancellationToken ct)
    {
        Listed.Add(url);
        if (Entries.TryGetValue(url, out var rich))
            return Task.FromResult<IReadOnlyList<SvnListEntry>>(rich);
        return Task.FromResult<IReadOnlyList<SvnListEntry>>((Folders.GetValueOrDefault(url) ?? []).Select(n => new SvnListEntry(n, 0, string.Empty, null)).ToList());
    }

    /// <summary>Dati dei conflitti per percorso completo (come svn info --xml); un percorso assente = nessun dato.</summary>
    public Dictionary<string, SvnConflictInfo> ConflictInfos { get; } = new(StringComparer.OrdinalIgnoreCase);

    public Task<IReadOnlyDictionary<string, SvnConflictInfo>> GetConflictInfoAsync(IReadOnlyList<string> paths, CancellationToken ct)
        => Task.FromResult<IReadOnlyDictionary<string, SvnConflictInfo>>(paths.Where(ConflictInfos.ContainsKey).ToDictionary(p => p, p => ConflictInfos[p], StringComparer.OrdinalIgnoreCase));

    public List<(string Path, string Url)> Switched { get; } = [];
    public string? SwitchError { get; set; }
    /// <summary>Quante volte lo switch fallisce con <see cref="SwitchError"/> prima di riuscire (<c>null</c> = sempre).</summary>
    public int? SwitchFailTimes { get; set; }
    /// <summary>URL relativo che <c>svn info</c> mostra dopo uno switch fallito (la radice gia' spostata: switch a meta').</summary>
    public string? InfoAfterFailedSwitch { get; set; }
    /// <summary>Ordine delle chiamate cleanup/switch (per verificare "cleanup prima di riprovare").</summary>
    public List<string> SwitchLog { get; } = [];

    public Task<UpdateResult> SwitchAsync(string workingCopyPath, string url, CancellationToken ct, long? revision = null)
    {
        SwitchLog.Add("switch " + url + (revision is { } rv ? "@" + rv : ""));
        if (Hang)
            return HangAsync(ct);
        if (SwitchError is not null && (SwitchFailTimes is null || SwitchFailTimes-- > 0))
        {
            if (InfoAfterFailedSwitch is not null)
            {
                InfoRelativeUrl = InfoAfterFailedSwitch;
                Statuses.Add(new SvnFileStatus(workingCopyPath + @"\managed", SvnStatusKind.Incomplete));   // a meta': cartelle "!" lasciate da svn
            }
            throw new InvalidOperationException(SwitchError);
        }
        Switched.Add((workingCopyPath, url));
        return Task.FromResult(new UpdateResult(9, [], SwitchDeleted));
    }

    /// <summary>Percorsi "D" che lo switch finto riporta (cartelle tolte dal nuovo ramo).</summary>
    public List<string> SwitchDeleted { get; } = [];

    public List<(string Source, string Dest, string Message, long? Rev)> Copies { get; } = [];
    public string? CopyError { get; set; }

    /// <summary>svn copy fermo finche' il test non annulla.</summary>
    public bool HangCopy { get; set; }

    /// <summary>Calcolo del totale fermo finche' il test non annulla.</summary>
    public bool HangCount { get; set; }
    public int Counts { get; private set; }

    public async Task<int?> CountChangesAsync(string path, string? targetUrl, string? revision, CancellationToken ct)
    {
        Counts++;
        if (HangCount)
            await Task.Delay(Timeout.Infinite, ct);
        return null;
    }

    public Task CopyAsync(string source, string destinationUrl, string message, long? revision, CancellationToken ct)
    {
        if (HangCopy)
        {
            Copies.Add((source, destinationUrl, message, revision));
            return Task.Delay(Timeout.Infinite, ct);
        }

        if (CopyError is not null)
            throw new InvalidOperationException(CopyError);
        Copies.Add((source, destinationUrl, message, revision));
        return Task.CompletedTask;
    }

    public IReadOnlyList<long> Eligible { get; set; } = [];
    public IReadOnlyList<SvnLogEntry> RangeLog { get; set; } = [];
    public string? MergeError { get; set; }
    /// <summary>Errore solo per il dry-run (es. E155015: simula una revisione alla volta senza vedere le precedenti) o solo per il merge vero.</summary>
    public string? DryRunError { get; set; }
    public string? RealMergeError { get; set; }
    public MergeOutput MergeResult { get; set; } = new([], 0, 0);
    public List<(string Path, string Url, long[]? Revs, bool DryRun)> Merges { get; } = [];
    /// <summary>Stati che un merge vero lascia nella working copy.</summary>
    public List<SvnFileStatus> OnMerge { get; } = [];
    /// <summary>Revisioni ancora da unire dopo un merge vero (null = invariate).</summary>
    public IReadOnlyList<long>? EligibleAfterMerge { get; set; }

    public Task<IReadOnlyList<long>> GetEligibleRevisionsAsync(string workingCopyPath, string sourceUrl, CancellationToken ct) => Task.FromResult(Eligible);

    /// <summary>Chiamate a GetLogRangeAsync: (min, max, withPaths).</summary>
    public List<(long Min, long Max, bool WithPaths)> RangeCalls { get; } = [];

    public Task<IReadOnlyList<SvnLogEntry>> GetLogRangeAsync(string url, long min, long max, CancellationToken ct, bool withPaths = true)
    {
        lock (RangeCalls)
            RangeCalls.Add((min, max, withPaths));
        return Task.FromResult<IReadOnlyList<SvnLogEntry>>(RangeLog.Where(e => e.Revision >= min && e.Revision <= max).OrderByDescending(e => e.Revision)
            .Select(e => withPaths ? e : e with { Paths = [] }).ToList());
    }

    /// <summary>Dry-run fermo finche' il test non annulla.</summary>
    public bool HangDryRun { get; set; }

    public Task<MergeOutput> MergeAsync(string workingCopyPath, string sourceUrl, IReadOnlyList<long>? revisions, bool dryRun, CancellationToken ct)
    {
        if (dryRun && HangDryRun)
        {
            Merges.Add((workingCopyPath, sourceUrl, revisions?.ToArray(), dryRun));
            return Task.Delay(Timeout.Infinite, ct).ContinueWith(_ => new MergeOutput([], 0, 0), ct, TaskContinuationOptions.OnlyOnRanToCompletion, TaskScheduler.Default);
        }

        if (MergeError is not null)
            throw new InvalidOperationException(MergeError);
        if (dryRun && DryRunError is not null)
            throw new InvalidOperationException(DryRunError);
        if (!dryRun && RealMergeError is not null)
            throw new InvalidOperationException(RealMergeError);
        Merges.Add((workingCopyPath, sourceUrl, revisions?.ToArray(), dryRun));
        if (!dryRun)
        {
            Statuses.AddRange(OnMerge);
            Eligible = EligibleAfterMerge ?? Eligible;
        }

        return Task.FromResult(MergeResult);
    }

    private IReadOnlyList<long>? _eligibleSnap;

    /// <summary>Intervalli passati a MergeRangesAsync (uno per chiamata, con il flag dry-run).</summary>
    public List<(IReadOnlyList<(long First, long Last)> Ranges, bool DryRun)> RangeMerges { get; } = [];

    /// <summary>Se impostato, il merge vero di un intervallo che contiene questa revisione fallisce con questo errore (dopo aver registrato la chiamata).</summary>
    public (long Rev, string Error)? FailOnRev { get; set; }

    /// <summary>Esito del dry-run di un intervallo (null = <see cref="MergeResult"/>).</summary>
    public Func<(long First, long Last), MergeOutput>? DryRunResult { get; set; }

    public Task<MergeOutput> MergeRangesAsync(string workingCopyPath, string sourceUrl, IReadOnlyList<(long First, long Last)> ranges, bool dryRun, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        RangeMerges.Add((ranges.ToList(), dryRun));
        // Le revisioni dell'intervallo: quelle da unire (all'inizio del primo merge) comprese tra gli estremi (altrimenti tutti i numeri).
        var snap = _eligibleSnap ??= Eligible;
        var revs = ranges.SelectMany(r => snap.Count > 0 ? snap.Where(e => e >= r.First && e <= r.Last) : Enumerable.Range((int)r.First, (int)(r.Last - r.First + 1)).Select(x => (long)x)).ToArray();
        if (MergeError is not null)
            throw new InvalidOperationException(MergeError);
        if (dryRun && DryRunError is not null)
            throw new InvalidOperationException(DryRunError);
        if (!dryRun && RealMergeError is not null)
            throw new InvalidOperationException(RealMergeError);
        Merges.Add((workingCopyPath, sourceUrl, revs, dryRun));
        if (!dryRun)
        {
            if (FailOnRev is { } f && ranges.Any(r => f.Rev >= r.First && f.Rev <= r.Last))
                throw new InvalidOperationException(f.Error);
            Statuses.AddRange(OnMerge);
            Eligible = EligibleAfterMerge ?? Eligible;
        }

        return Task.FromResult(dryRun && DryRunResult is not null ? DryRunResult(ranges[0]) : MergeResult);
    }
}

/// <summary>Dialoghi finti: risposta preimpostata e registro dei messaggi mostrati.</summary>
internal sealed class FakeDialogs : IDialogService
{
    public bool ConfirmResult { get; set; } = true;
    public SvnConflictChoice? ConflictResult { get; set; } = SvnConflictChoice.TheirsFull;
    public List<string> Messages { get; } = [];

    public Task<bool> ConfirmAsync(string message, CancellationToken ct)
    {
        Messages.Add(message);
        return Task.FromResult(ConfirmResult);
    }

    public Task<SvnConflictChoice?> ChooseConflictResolutionAsync(string fileName, CancellationToken ct)
        => Task.FromResult(ConflictResult);

    /// <summary>Testo restituito da <see cref="AskTextAsync"/> (null = annullato).</summary>
    public string? TextResult { get; set; } = "";
    public List<string> TextPrompts { get; } = [];

    /// <summary>Risposta di <see cref="AskAsync"/> e domande ricevute (Changes non fa piu' domande sui conflitti: i test verificano che resti vuoto).</summary>
    public bool AskResult { get; set; }
    public List<string> Asked { get; } = [];

    public Task<bool> AskAsync(string message, string yes, string no, CancellationToken ct)
    {
        Asked.Add(message);
        return Task.FromResult(AskResult);
    }

    public Task<string?> AskTextAsync(string message, string label, string defaultValue, CancellationToken ct)
    {
        TextPrompts.Add(message);
        return Task.FromResult(TextResult);
    }
}

/// <summary>Factory AI finta che restituisce un servizio che registra le lingue ricevute.</summary>
internal sealed class FakeAiFactory : IAiServiceFactory
{
    public RecordingAi Service { get; } = new();
    public bool Available { get; set; } = true;
    public IAiService? Custom { get; set; }

    public Task<IAiService?> CreateAsync(CancellationToken ct)
        => Task.FromResult<IAiService?>(Available ? (Custom ?? Service) : null);
}

internal sealed class RecordingAi : IAiService
{
    public List<string> Languages { get; } = [];
    public List<string> Diffs { get; } = [];
    public List<string?> Instructions { get; } = [];
    public List<string?> Styles { get; } = [];

    public Task<string> GenerateCommitMessageAsync(string diff, string language, CancellationToken ct, string? projectInstructions = null)
    {
        Diffs.Add(diff);
        Instructions.Add(projectInstructions);
        Languages.Add(language);
        return Task.FromResult("messaggio generato");
    }

    public Task<string> ImproveCommitMessageAsync(string draft, string diff, string language, CancellationToken ct, string? projectInstructions = null, string? style = null)
    {
        Languages.Add(language);
        Styles.Add(style);
        return Task.FromResult("migliorato: " + draft);
    }

    /// <summary>Testi inviati da SVN Update (solo log e nomi file) ed errore da simulare.</summary>
    public List<string> IncomingPrompts { get; } = [];
    public List<string> IncomingLanguages { get; } = [];
    public string? IncomingError { get; set; }
    /// <summary>Se vero, il riassunto resta in attesa finche' non viene annullato (lo si vede in <see cref="IncomingCancelled"/>).</summary>
    public bool IncomingHangs { get; set; }
    public bool IncomingCancelled { get; private set; }

    public async Task<string> SummarizeIncomingAsync(string logText, string language, CancellationToken ct)
    {
        IncomingPrompts.Add(logText);
        IncomingLanguages.Add(language);
        if (IncomingHangs)
        {
            try { await Task.Delay(Timeout.Infinite, ct); }
            catch (OperationCanceledException) { IncomingCancelled = true; throw; }
        }

        return IncomingError is not null ? throw new InvalidOperationException(IncomingError) : "Cambi nel modulo Core, rischio basso.";
    }
}

internal sealed class NoopAiPrompt : IAiSetupPrompt
{
    public int Calls { get; private set; }

    public Task<bool> ShowMissingTokenHelpAsync(CancellationToken ct)
    {
        Calls++;
        return Task.FromResult(true);
    }
}
