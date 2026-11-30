using System.IO;
using SVNAssist.Hosting;
using SVNAssist.Models;
using SVNAssist.Services;

namespace SVNAssist.Stores;

/// <summary>
/// Rinomina o spostamento con la cronologia: il disco e' gia' cambiato (Visual Studio, Esplora file), svn vede un mancante (!)
/// e un non versionato (?). Si rimette il nome vecchio e si fa <c>svn move</c>. Se qualcosa va storto resta tutto come prima.
/// </summary>
internal sealed partial class ChangesStore
{
    // Le rinomine si accodano fra loro (Visual Studio ne manda piu' di una di seguito); con le altre operazioni non si aspetta.
    private readonly SemaphoreSlim _moveGate = new(1, 1);

    /// <summary>Comando "Ripara spostamento": le due righe selezionate, una mancante e una non versionata, con conferma.</summary>
    private async Task RepairMoveAsync(IReadOnlyList<string> keys, CancellationToken ct)
    {
        var rows = keys.Select(ResolveKey).Where(t => t.Entries.Count == 1).Select(t => t.Entries[0]).ToList();
        var missing = rows.FirstOrDefault(e => e.Status == SvnStatusKind.Missing);
        var loose = rows.FirstOrDefault(e => e.Status == SvnStatusKind.Unversioned);
        if (keys.Count != 2 || missing is null || loose is null)
        {
            SetStatus(Loc.T("Ripara spostamento: seleziona un elemento mancante (!) e uno non versionato (?)."));
            return;
        }

        if (!await _dialogs.ConfirmAsync(Loc.T("Registrare in SVN che \"{0}\" è diventato \"{1}\"?\n\nSVNAssist esegue svn move: Log e Blame restano. Il contenuto su disco non cambia; il commit va fatto con entrambi gli elementi.",
                missing.RelativePath, loose.RelativePath), ct))
            return;

        await MoveWithHistoryAsync([(missing.FullPath, loose.FullPath)], quiet: false, ct);
    }

    /// <summary>
    /// Registra con <c>svn move</c> rinomine gia' avvenute su disco (percorso vecchio, percorso nuovo).
    /// <paramref name="quiet"/> (notifica di Visual Studio): cio' che non e' una rinomina di elementi versionati si ignora in silenzio.
    /// </summary>
    internal async Task MoveWithHistoryAsync(IReadOnlyList<(string Old, string New)> moves, bool quiet, CancellationToken ct)
    {
        var list = new List<(string From, string To)>();
        // prima le cartelle esterne: i figli di una cartella gia' in elenco la seguono
        foreach (var m in moves.Select(x => (From: Normalize(x.Old), To: Normalize(x.New))).OrderBy(x => x.From.Length))
            if (!list.Any(p => IsUnder(m.From, p.From)))
                list.Add(m);

        await _moveGate.WaitAsync(ct);
        try
        {
            if (!list.Any(m => LooksRenamed(m.From, m.To)))
            {
                if (!quiet)
                    SetStatus(NotAMove());
                return;
            }

            var ran = false;
            // keepBackup: una rinomina di un file non versionato non deve far sparire "Ripristina modifiche"
            await RunExclusiveAsync(async () =>
            {
                ran = true;
                await MoveCoreAsync(list, quiet, ct);
            }, keepBackup: true);
            if (!ran)
                SetStatus(Loc.T("Spostamento non registrato in SVN (c'è un'altra operazione in corso): poi in Changes seleziona l'elemento mancante e quello nuovo e usa \"Ripara spostamento\"."));
        }
        finally
        {
            _moveGate.Release();
        }

        static string Normalize(string path) => Path.GetFullPath(path).TrimEnd('\\', '/');
    }

    private static string NotAMove() => Loc.T("Ripara spostamento non eseguito: servono un elemento versionato che manca su disco e uno nuovo non versionato, dello stesso tipo e della stessa working copy. Nulla è stato cambiato.");

    private static bool Exists(string path) => File.Exists(path) || Directory.Exists(path);

    private static bool IsCaseOnly(string from, string to)
        => string.Equals(from, to, StringComparison.OrdinalIgnoreCase) && !string.Equals(from, to, StringComparison.Ordinal);

    /// <summary>Controllo sul solo disco: il nuovo c'e', il vecchio no (o cambiano solo le maiuscole) e la sua cartella esiste.</summary>
    private static bool LooksRenamed(string from, string to)
        => Exists(to) && (IsCaseOnly(from, to) || !Exists(from)) && Directory.Exists(Path.GetDirectoryName(from));

    private static void RenameOnDisk(string source, string destination, bool directory)
    {
        // senza sovrascrittura: se la destinazione esiste (non per le sole maiuscole) Move fallisce
        if (directory)
            Directory.Move(source, destination);
        else
            File.Move(source, destination);
    }

    private async Task MoveCoreAsync(List<(string From, string To)> moves, bool quiet, CancellationToken ct)
    {
        var statuses = new Dictionary<string, List<(string Path, SvnStatusKind Status)>>(StringComparer.OrdinalIgnoreCase);
        var added = new HashSet<string>(StringComparer.OrdinalIgnoreCase); // cartelle di destinazione aggiunte in questo giro
        var done = new List<string>();
        var problems = new List<string>();
        foreach (var (from, to) in moves)
        {
            ct.ThrowIfCancellationRequested();
            try
            {
                if (await FindMoveAsync(from, to, statuses, ct) is not { } found)
                {
                    if (!quiet)
                        problems.Add(NotAMove());
                    else
                        BackendLog.Info($"Rinomina non registrata (non e' un elemento versionato spostato): {from} -> {to}");
                    continue;
                }

                DiscardBackup();
                await ApplyMoveAsync(found.From, to, found.Loose, added);
                lock (_stateLock)
                {
                    // "Staged" su uno solo dei due: svn rifiuta il commit di mezzo spostamento, quindi entrambi
                    var staged = Wc.Staged;
                    if (staged.Contains(found.From) || staged.Contains(to))
                    {
                        staged.Add(found.From);
                        staged.Add(to);
                    }
                }

                done.Add($"{Path.GetFileName(found.From)} → {Path.GetRelativePath(found.Root, to)}");
            }
            catch (Exception ex) when (!ct.IsCancellationRequested)
            {
                BackendLog.Warn($"svn move {from} -> {to}: {ex.Message}");
                problems.Add(Loc.T("Errore spostamento ({0} → {1}): {2}", Path.GetFileName(from), Path.GetFileName(to), ex.Message));
            }
        }

        if (done.Count == 0 && problems.Count == 0)
            return;

        var lines = problems.Distinct().ToList(); // gli errori per primi: lo stato che inizia con "Errore" e' mostrato in rosso
        if (done.Count > 0)
            lines.Add(Loc.T("Spostamento completato con la cronologia: {0}", string.Join(", ", done)));
        var message = string.Join("\n", lines);
        if (string.IsNullOrWhiteSpace(WorkingCopyPath))
            SetStatus(message);
        else
            await RefreshAsync(ct, reloadBranch: false, message);
    }

    /// <summary>
    /// Precondizione secondo svn: stessa working copy, vecchio "mancante", nuovo non versionato (o dentro una cartella che lo e'), stesso tipo.
    /// Ritorna il percorso vecchio scritto come lo conosce svn e la cartella non versionata piu' esterna che contiene il nuovo.
    /// </summary>
    private async Task<(string Root, string From, string Loose)?> FindMoveAsync(string from, string to,
        Dictionary<string, List<(string Path, SvnStatusKind Status)>> cache, CancellationToken ct)
    {
        if (!LooksRenamed(from, to))
            return null;
        var root = SvnService.FindSvnRoot(Path.GetDirectoryName(from)!);
        if (root is null || !string.Equals(root, SvnService.FindSvnRoot(Path.GetDirectoryName(to)!), StringComparison.OrdinalIgnoreCase)
            || Directory.Exists(Path.Combine(to, ".svn"))) // un'altra working copy (anche un external) non si sposta
            return null;

        if (!cache.TryGetValue(root, out var status))
            cache[root] = status = (await _svnService.GetStatusAsync(root, ct))
                .Select(s => (Path.GetFullPath(Path.Combine(root, s.Path)), s.Status)).ToList();

        var missing = status.Where(s => s.Status == SvnStatusKind.Missing && string.Equals(s.Path, from, StringComparison.OrdinalIgnoreCase))
            .Select(s => s.Path).FirstOrDefault();
        var loose = status.Where(s => s.Status == SvnStatusKind.Unversioned
                && (string.Equals(s.Path, to, StringComparison.OrdinalIgnoreCase) || IsUnder(to, s.Path)))
            .Select(s => s.Path).FirstOrDefault();
        if (missing is null || loose is null
            || (await _svnService.GetNodeKindAsync(missing, ct) == "dir") != Directory.Exists(to))
            return null;
        return (root, missing, loose);
    }

    private async Task ApplyMoveAsync(string from, string to, string loose, HashSet<string> added)
    {
        var directory = Directory.Exists(to);
        var parent = Path.GetDirectoryName(to)!;
        // cartelle di destinazione non ancora versionate, da quella che conterra' l'elemento fino alla piu' esterna
        var newFolders = new List<string>();
        for (var d = parent; d is not null && (string.Equals(d, loose, StringComparison.OrdinalIgnoreCase) || IsUnder(d, loose)) && !added.Contains(d); d = Path.GetDirectoryName(d))
            newFolders.Add(d);

        var restored = true;
        try
        {
            // da qui niente annullamento: fermare svn a meta' e' peggio che aspettarlo
            if (newFolders.Count > 0)
                await _svnService.AddAsync([parent], CancellationToken.None, nonRecursive: true);
            RenameOnDisk(to, from, directory);
            try
            {
                await _svnService.MoveAsync(from, to, CancellationToken.None);
            }
            catch (Exception ex)
            {
                try
                {
                    RenameOnDisk(from, to, directory);
                }
                catch (Exception undo)
                {
                    restored = false;
                    BackendLog.Error("Ripristino del nome dopo svn move fallito", undo);
                    throw new InvalidOperationException(Loc.T("{0}\nNon è stato possibile rimettere il nome nuovo: controlla \"{1}\" e \"{2}\" (nulla è stato sovrascritto o cancellato).", ex.Message, from, to));
                }

                throw;
            }
        }
        catch when (restored && newFolders.Count > 0)
        {
            // le cartelle appena aggiunte tornano non versionate (il revert di un'aggiunta lascia i file su disco)
            try { await _svnService.RevertAsync([newFolders[^1]], CancellationToken.None, recursive: true); }
            catch (Exception ex) { BackendLog.Warn("Revert delle cartelle aggiunte per lo spostamento: " + ex.Message); }
            throw;
        }

        added.UnionWith(newFolders);
    }
}
