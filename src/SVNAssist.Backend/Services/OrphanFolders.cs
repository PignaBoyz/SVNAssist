using System.Text;

namespace SVNAssist.Services;

/// <summary>Una cartella che il nuovo ramo non ha piu' ma che e' rimasta sul disco (svn non l'ha tolta perche' contiene file non versionati o ignorati).</summary>
internal sealed record OrphanFolder(string FullPath, string Relative);

/// <summary>
/// Dopo uno switch: cartelle che svn ha segnato come cancellate (righe "D" dell'output) ma che esistono ancora sul disco.
/// Sono rimaste perche' dentro c'e' qualcosa che svn non gestisce (bin, obj, file locali). Si mostrano ad albero e si cancellano
/// solo con il consenso dell'utente. Logica senza stato: testabile su una cartella temporanea.
/// </summary>
internal static class OrphanFolders
{
    private static readonly char[] Seps = ['\\', '/'];

    internal static bool IsInside(string parent, string child)
        => child.StartsWith(parent.TrimEnd(Seps) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Cartelle piu' esterne tra quelle cancellate dallo switch e ancora presenti. Escluse: quelle fuori dalla working copy,
    /// quelle ancora versionate (hanno un .svn) e quelle che contengono un conflitto (non sono avanzi: c'e' da decidere).
    /// </summary>
    internal static IReadOnlyList<OrphanFolder> Find(string workingCopy, IEnumerable<string> deleted, IEnumerable<string> conflicts)
    {
        var root = Path.GetFullPath(workingCopy).TrimEnd(Seps);
        string? Resolve(string raw)
        {
            try { return Path.GetFullPath(Path.Combine(root, raw.Trim().Replace('/', Path.DirectorySeparatorChar))).TrimEnd(Seps); }
            catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException) { return null; }
        }

        var dirs = deleted.Select(Resolve).OfType<string>()
            .Where(d => IsInside(root, d) && Directory.Exists(d))
            .Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        var conflicted = conflicts.Select(Resolve).OfType<string>().ToList();
        return dirs
            .Where(d => !dirs.Any(o => !string.Equals(o, d, StringComparison.OrdinalIgnoreCase) && IsInside(o, d)))   // solo le piu' esterne
            .Where(d => !Directory.Exists(Path.Combine(d, ".svn")))
            .Where(d => !conflicted.Any(c => string.Equals(c, d, StringComparison.OrdinalIgnoreCase) || IsInside(d, c)))
            .OrderBy(d => d, StringComparer.OrdinalIgnoreCase)
            .Select(d => new OrphanFolder(d, d[(root.Length + 1)..]))
            .ToList();
    }

    /// <summary>Gerarchia di cosa c'e' dentro, come testo (profondita' e righe limitate: il resto e' riassunto con i conteggi).</summary>
    internal static string Render(IEnumerable<OrphanFolder> folders, int maxLines = 40, int maxDepth = 3)
    {
        var lines = new List<string>();
        var truncated = false;
        foreach (var f in folders)
        {
            if (lines.Count >= maxLines) { truncated = true; break; }
            lines.Add(f.Relative + Path.DirectorySeparatorChar);
            Walk(f.FullPath, "", 1);
        }

        if (truncated || lines.Count > maxLines)
            lines = lines.Take(maxLines).Append("…").ToList();
        return string.Join("\n", lines);

        void Walk(string dir, string prefix, int depth)
        {
            List<string> entries;
            try
            {
                entries = Directory.EnumerateFileSystemEntries(dir)
                    .OrderBy(e => !Directory.Exists(e)).ThenBy(e => Path.GetFileName(e), StringComparer.OrdinalIgnoreCase).ToList();
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return; }

            for (var i = 0; i < entries.Count; i++)
            {
                if (lines.Count >= maxLines) { truncated = true; return; }
                var last = i == entries.Count - 1;
                var isDir = Directory.Exists(entries[i]);
                var name = Path.GetFileName(entries[i]) + (isDir ? Path.DirectorySeparatorChar.ToString() : string.Empty);
                if (isDir && depth >= maxDepth)
                {
                    lines.Add(prefix + (last ? "└─ " : "├─ ") + name + " (" + CountFiles(entries[i]) + " file)");
                    continue;
                }

                lines.Add(prefix + (last ? "└─ " : "├─ ") + name);
                if (isDir)
                    Walk(entries[i], prefix + (last ? "   " : "│  "), depth + 1);
            }
        }
    }

    private static int CountFiles(string dir)
    {
        try { return Directory.EnumerateFiles(dir, "*", SearchOption.AllDirectories).Take(100000).Count(); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return 0; }
    }

    /// <summary>Cancella le cartelle (anche con file di sola lettura). Mai fuori dalla working copy ne' la working copy stessa. Ritorna quante e quali no.</summary>
    internal static (int Deleted, IReadOnlyList<string> Failed) Delete(string workingCopy, IEnumerable<OrphanFolder> folders)
    {
        var root = Path.GetFullPath(workingCopy).TrimEnd(Seps);
        var deleted = 0;
        var failed = new List<string>();
        foreach (var f in folders)
        {
            var full = Path.GetFullPath(f.FullPath).TrimEnd(Seps);
            if (!IsInside(root, full) || Directory.Exists(Path.Combine(full, ".svn"))) { failed.Add(f.Relative); continue; }
            try
            {
                ClearReadOnly(full);
                Directory.Delete(full, recursive: true);
                deleted++;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                BackendLog.Warn("Cartella rimasta non cancellata: " + full + ": " + ex.Message);
                failed.Add(f.Relative);
            }
        }

        return (deleted, failed);
    }

    private static void ClearReadOnly(string dir)
    {
        foreach (var e in Directory.EnumerateFileSystemEntries(dir, "*", SearchOption.AllDirectories))
        {
            var attrs = File.GetAttributes(e);
            if ((attrs & FileAttributes.ReadOnly) != 0 && (attrs & FileAttributes.ReparsePoint) == 0)
                File.SetAttributes(e, attrs & ~FileAttributes.ReadOnly);
        }
    }
}
