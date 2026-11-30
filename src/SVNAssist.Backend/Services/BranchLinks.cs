using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace SVNAssist.Services;

/// <summary>Ruolo di un ramo: collegato a un work item, ramo di rilascio (principale) o nessuno.</summary>
internal enum BranchRole
{
    None,
    WorkItem,
    Release,
}

/// <param name="Path">Percorso del ramo nel repository (<c>/branches/core19_x</c>, <c>/trunk</c>).</param>
internal sealed record BranchLink(string Path, BranchRole Role, int WorkItem = 0);

/// <summary>
/// Un file nascosto e versionato per ramo nella radice del ramo (<see cref="FileNameFor"/>), con la riga <c>percorso = valore</c>
/// (<c>81018</c> = work item, <c>rilascio</c> = ramo di rilascio, <c>nessuno</c>).
/// Un file per ramo perche' i file viaggiano con copie e merge: due rami non toccano mai lo stesso file (niente conflitti) e ogni ramo
/// legge solo la riga del proprio percorso. Il file unico <c>.svnassist</c> della 0.8.0 si legge ancora come ripiego, non si scrive piu'.
/// Non serve un commit apposta: il file cambiato entra nel primo commit dell'utente.
/// </summary>
internal static class BranchLinks
{
    /// <summary>File unico della 0.8.0: solo in lettura.</summary>
    internal const string LegacyFileName = ".svnassist";

    private const string Header = "# SVNAssist: ramo -> work item di Azure DevOps (numero), \"rilascio\" = ramo principale, \"nessuno\". Un file per ramo.";

    /// <summary>
    /// Nome del file del ramo: percorso leggibile (ripulito e accorciato) piu' un'impronta del percorso esatto, cosi' percorsi diversi
    /// (anche solo per maiuscole o caratteri ripuliti) non finiscono sullo stesso file.
    /// </summary>
    internal static string FileNameFor(string branchPath)
    {
        var p = Norm(branchPath);
        var slug = Regex.Replace(p.Trim('/'), "[^A-Za-z0-9._-]+", "_");
        var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(p)))[..12].ToLowerInvariant();
        return $"{LegacyFileName}-{slug[..Math.Min(slug.Length, 60)]}-{hash}";
    }

    /// <summary>Percorso del ramo nel repository da URL del ramo e radice del repository (decodificato, con <c>/</c> iniziale, senza <c>/</c> finale).</summary>
    internal static string PathOf(string branchUrl, string repoRoot)
    {
        var url = (branchUrl ?? string.Empty).TrimEnd('/');
        var root = (repoRoot ?? string.Empty).TrimEnd('/');
        if (root.Length == 0 || !url.StartsWith(root, StringComparison.OrdinalIgnoreCase))
            return string.Empty;
        var rel = Uri.UnescapeDataString(url[root.Length..]);
        return rel.Length == 0 ? "/" : "/" + rel.TrimStart('/');
    }

    /// <summary>Tutte le righe valide del file (le altre, commenti compresi, si ignorano).</summary>
    internal static IReadOnlyList<BranchLink> Parse(string? text)
    {
        var list = new List<BranchLink>();
        foreach (var raw in (text ?? string.Empty).Split('\n'))
        {
            var line = raw.Trim();
            if (line.Length == 0 || line.StartsWith('#'))
                continue;
            var eq = line.LastIndexOf('=');
            if (eq <= 0)
                continue;
            var path = Norm(line[..eq]);
            var value = line[(eq + 1)..].Trim().ToLowerInvariant();
            if (path.Length == 0)
                continue;
            if (int.TryParse(value.TrimStart('#'), NumberStyles.None, CultureInfo.InvariantCulture, out var id) && id > 0)
                list.Add(new BranchLink(path, BranchRole.WorkItem, id));
            else if (value is "rilascio" or "release")
                list.Add(new BranchLink(path, BranchRole.Release));
            else if (value is "nessuno" or "none")
                list.Add(new BranchLink(path, BranchRole.None));
        }

        return list;
    }

    /// <summary>Il collegamento del ramo <paramref name="branchPath"/>: l'ultima riga con quel percorso; nessuno se manca.</summary>
    internal static BranchLink For(string? text, string branchPath)
    {
        var p = Norm(branchPath);
        return Parse(text).LastOrDefault(l => string.Equals(l.Path, p, StringComparison.Ordinal)) ?? new BranchLink(p, BranchRole.None);
    }

    /// <summary>Contenuto del file di un ramo.</summary>
    internal static string Text(BranchLink link)
    {
        var value = link.Role switch
        {
            BranchRole.WorkItem => link.WorkItem.ToString(CultureInfo.InvariantCulture),
            BranchRole.Release => "rilascio",
            _ => "nessuno",
        };
        return $"{Header}\r\n{Norm(link.Path)} = {value}\r\n";
    }

    private static string Norm(string path)
    {
        var p = path.Trim().Replace('\\', '/').TrimEnd('/');
        return p.Length == 0 ? string.Empty : p.StartsWith('/') ? p : "/" + p;
    }

    /// <summary>Testo per <see cref="For"/>: prima il vecchio file, poi quello del ramo (l'ultima riga vince, anche "nessuno").</summary>
    internal static string Read(string workingCopyRoot, string branchPath)
        => ReadFile(System.IO.Path.Combine(workingCopyRoot, LegacyFileName)) + "\n" + ReadFile(System.IO.Path.Combine(workingCopyRoot, FileNameFor(branchPath)));

    private static string ReadFile(string f)
    {
        try { return File.Exists(f) ? File.ReadAllText(f) : string.Empty; }
        catch (IOException) { return string.Empty; }
        catch (UnauthorizedAccessException) { return string.Empty; }
    }

    /// <summary>Scrive il file del ramo nella working copy e lo nasconde (Windows). true se il file e' nuovo (va aggiunto a svn).</summary>
    internal static bool Write(string workingCopyRoot, BranchLink link)
    {
        var f = System.IO.Path.Combine(workingCopyRoot, FileNameFor(link.Path));
        var isNew = !File.Exists(f);
        if (!isNew)
            File.SetAttributes(f, File.GetAttributes(f) & ~FileAttributes.Hidden & ~FileAttributes.ReadOnly);
        File.WriteAllText(f, Text(link), new UTF8Encoding(false));
        if (OperatingSystem.IsWindows())
            File.SetAttributes(f, File.GetAttributes(f) | FileAttributes.Hidden);
        return isNew;
    }
}
