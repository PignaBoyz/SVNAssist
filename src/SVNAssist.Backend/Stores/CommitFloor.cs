using System.Text.Json;
using SVNAssist.Services;

namespace SVNAssist.Stores;

/// <summary>
/// Revisione dell'ultimo nostro commit "allineato", per working copy (file JSON, sopravvive al riavvio di VS).
/// svn commit non porta la radice della working copy alla nuova revisione: senza questo minimo l'indicatore
/// torna arancio alla riapertura. Vale finche' ramo e revisione della radice sono quelli di allora.
/// </summary>
internal sealed class CommitFloor
{
    internal sealed record Entry(string Url, long Rev, long RootRev);

    private readonly string _file;
    private readonly object _lock = new();

    /// <param name="file">Default <c>%LOCALAPPDATA%\SVNAssist\commit-floor.json</c>.</param>
    public CommitFloor(string? file = null)
        => _file = file ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "SVNAssist", "commit-floor.json");

    internal long? Get(string workingCopy, string? url, long? rootRev)
    {
        lock (_lock)
            return Read().GetValueOrDefault(Key(workingCopy)) is { } e && e.Url == url && e.RootRev == rootRev ? e.Rev : null;
    }

    internal void Set(string workingCopy, string url, long rev, long rootRev)
        => Change(all => all[Key(workingCopy)] = new Entry(url, rev, rootRev));

    internal void Clear(string workingCopy) => Change(all => all.Remove(Key(workingCopy)));

    private static string Key(string workingCopy) => Path.GetFullPath(workingCopy).TrimEnd('\\', '/').ToUpperInvariant();

    private void Change(Action<Dictionary<string, Entry>> edit)
    {
        lock (_lock)
        {
            try
            {
                AtomicJsonFile.WithFileLock(_file, () =>
                {
                    var all = Read();
                    edit(all);
                    AtomicJsonFile.WriteAllTextAtomic(_file, JsonSerializer.Serialize(all));
                });
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                BackendLog.Warn("Revisione dell'ultimo commit non salvata: " + ex.Message);
            }
        }
    }

    private Dictionary<string, Entry> Read()
    {
        try
        {
            return File.Exists(_file) ? JsonSerializer.Deserialize<Dictionary<string, Entry>>(File.ReadAllText(_file)) ?? [] : [];
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            return [];
        }
    }
}
