namespace SVNAssist.Stores;

/// <summary>
/// Contenuto di una cartella non versionata: <c>svn status</c> riporta solo la cartella, quindi si legge il disco.
/// shortcut: le regole di ignore di svn non sono applicate all'anteprima; il commit le applica con <c>svn add</c>.
/// </summary>
internal static class NewFolderContents
{
    internal const int MaxItems = 200;

    internal sealed record Item(string RelativePath, bool IsDirectory);

    /// <summary>File (e cartelle vuote) sotto <paramref name="folder"/>, con percorso relativo e <c>/</c>.</summary>
    internal static IReadOnlyList<Item> List(string folder)
    {
        var options = new EnumerationOptions
        {
            RecurseSubdirectories = true,
            IgnoreInaccessible = true,
            AttributesToSkip = FileAttributes.ReparsePoint,
        };
        try
        {
            return new DirectoryInfo(folder).EnumerateFileSystemInfos("*", options)
                .Where(i => i is FileInfo || (i is DirectoryInfo d && !d.EnumerateFileSystemInfos().Any()))
                .Select(i => new Item(Path.GetRelativePath(folder, i.FullName).Replace('\\', '/'), i is DirectoryInfo))
                .Where(i => !i.RelativePath.Split('/').Contains(".svn"))
                .Take(MaxItems)
                .OrderBy(i => i.RelativePath, StringComparer.OrdinalIgnoreCase)
                .ToList();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return [];
        }
    }
}
