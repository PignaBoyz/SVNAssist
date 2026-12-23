using System.IO;
using SVNAssist.Rpc;

namespace SVNAssist.Services;

/// <summary>
/// Localizza gli eseguibili di Subversion (<c>svn.exe</c>, <c>svnadmin.exe</c>)
/// e del client nativo TortoiseSVN (<c>TortoiseProc.exe</c>).
/// </summary>
/// <remarks>
/// Logica di ricerca centralizzata in un unico punto (prima era duplicata tra
/// <see cref="SvnService"/> e i test). Cerca prima nel PATH di sistema, poi nelle
/// posizioni di installazione note dei principali client SVN per Windows.
///
/// È usata sia da <see cref="SvnService"/> per trovare l'eseguibile, sia dalla
/// verifica all'avvio dell'estensione che propone l'installazione di SVN se mancante.
/// </remarks>
public static class SvnLocator
{
    /// <summary>Restituisce il percorso di <c>svn.exe</c>, o <c>null</c> se non trovato.</summary>
    public static string? FindSvn() => FindExecutable("svn.exe");

    /// <summary>Restituisce il percorso di <c>svnadmin.exe</c>, o <c>null</c> se non trovato.</summary>
    public static string? FindSvnAdmin() => FindExecutable("svnadmin.exe");

    /// <summary>Restituisce il percorso di <c>TortoiseProc.exe</c>, o <c>null</c> se non trovato.</summary>
    public static string? FindTortoiseProc() => FindExecutable("TortoiseProc.exe");

    /// <summary><c>true</c> se <c>svn.exe</c> è disponibile sulla macchina.</summary>
    public static bool IsSvnAvailable => FindSvn() is not null;

    /// <summary>
    /// Cartelle del PATH da considerare: solo percorsi assoluti completi (non relativi, non con sola unità o sola radice). Una voce relativa (es. <c>.</c> o <c>bin</c>) si risolve
    /// rispetto alla cartella di lavoro corrente e permetterebbe a un repository ostile di far partire un suo svn.exe/gh.exe.
    /// </summary>
    public static IReadOnlyList<string> RootedPathDirectories(string? pathVariable = null) =>
        (pathVariable ?? Environment.GetEnvironmentVariable("PATH") ?? string.Empty)
            .Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries)
            .Select(d => d.Trim().Trim('"'))
            .Where(d => d.Length > 0 && Path.IsPathFullyQualified(d))
            .ToList();

    /// <summary>
    /// Cerca un eseguibile nel PATH di sistema e nelle posizioni di installazione note.
    /// </summary>
    /// <param name="exeName">Nome del file eseguibile (es. <c>svn.exe</c>).</param>
    /// <returns>Il percorso completo, oppure <c>null</c> se non trovato.</returns>
    public static string? FindExecutable(string exeName) =>
        FindExecutableOnce(exeName) ?? (PathRefresh.Refresh() ? FindExecutableOnce(exeName) : null) ?? Bundled(exeName);

    /// <summary>
    /// Copia di SlikSVN inclusa nel VSIX (<c>backend/svn</c>, la mette la CI): per chi non puo' installare nulla sul PC.
    /// Ultima scelta: un client installato dall'utente ha la precedenza (stesso formato della working copy degli altri strumenti).
    /// </summary>
    internal static string? Bundled(string exeName, string? baseDir = null)
        => Path.Combine(baseDir ?? AppContext.BaseDirectory, "svn", exeName) is var file && File.Exists(file) ? file : null;

    private static string? FindExecutableOnce(string exeName)
    {
        foreach (var dir in RootedPathDirectories())
        {
            var candidate = Path.Combine(dir, exeName);
            if (File.Exists(candidate))
                return candidate;
        }

        foreach (var dir in KnownBinDirectories())
        {
            var candidate = Path.Combine(dir, exeName);
            if (File.Exists(candidate))
                return candidate;
        }

        return null;
    }

    /// <summary>
    /// Cartelle <c>bin</c> note dei client SVN per Windows
    /// (TortoiseSVN, SlikSVN, CollabNet/Subversion).
    /// </summary>
    private static IEnumerable<string> KnownBinDirectories()
    {
        var programFiles = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
        var programFilesX86 = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86);

        yield return Path.Combine(programFiles, "TortoiseSVN", "bin");
        yield return Path.Combine(programFilesX86, "TortoiseSVN", "bin");
        yield return Path.Combine(programFiles, "SlikSvn", "bin");
        yield return Path.Combine(programFiles, "Subversion", "bin");
        yield return Path.Combine(programFiles, "CollabNet", "Subversion Client");
    }
}
