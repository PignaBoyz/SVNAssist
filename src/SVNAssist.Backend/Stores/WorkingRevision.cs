using System.Runtime.CompilerServices;
using SVNAssist.Models;
using SVNAssist.Services;

namespace SVNAssist.Stores;

/// <summary>Revisione "vera" della working copy e revisioni del ramo che mancano davvero.</summary>
internal sealed record WorkingState(long Effective, IReadOnlyList<SvnLogEntry> Missing);

/// <summary>
/// Dopo un commit la radice della working copy resta alla revisione di prima (revisioni miste): la sola <c>svn info</c> della radice
/// farebbe sembrare mancante il proprio commit. Qui si guarda la working copy: una revisione e' gia' presente se tutti i percorsi che tocca
/// sono gia' a quella revisione. Nessun ricordo in memoria: vale dopo il riavvio di VS e per i commit fatti con altri strumenti.
/// </summary>
internal static class WorkingRevision
{
    /// <summary>Oltre questo numero di percorsi la working copy e' molto indietro: non si controlla, conta la radice.</summary>
    private const int MaxPaths = 1000;

    /// <summary>Ultimo log letto per ogni servizio svn: le revisioni non cambiano, quindi lo stesso intervallo non si richiede al server a ogni refresh.</summary>
    private static readonly ConditionalWeakTable<ISvnService, StrongBox<CachedLog?>> Logs = new();

    private sealed record CachedLog(string Url, long From, long To, IReadOnlyList<SvnLogEntry> Entries);

    private static async Task<IReadOnlyList<SvnLogEntry>> LogAsync(ISvnService svn, string url, long from, long to, CancellationToken ct)
    {
        var box = Logs.GetValue(svn, _ => new StrongBox<CachedLog?>());
        if (box.Value is { } c && c.Url == url && c.From == from && c.To == to)
            return c.Entries;
        var entries = (await svn.GetLogRangeAsync(url, from, to, ct)).OrderBy(e => e.Revision).ToList();
        if (entries.Count > 0)
            box.Value = new CachedLog(url, from, to, entries);
        return entries;
    }

    /// <param name="folder">Cartella della working copy descritta da <paramref name="info"/>.</param>
    /// <param name="head">Ultima revisione del ramo sul server.</param>
    internal static async Task<WorkingState> ResolveAsync(ISvnService svn, string folder, SvnInfo info, long head, CancellationToken ct)
    {
        if (info.Revision <= 0 || head <= info.Revision)
            return new WorkingState(info.Revision, []);
        var log = await LogAsync(svn, info.Url, info.Revision + 1, head, ct);
        if (log.Count == 0)
            return new WorkingState(info.Revision, []);

        var prefix = Uri.UnescapeDataString(info.RelativeUrl).TrimStart('^').TrimEnd('/');
        bool Inside(string p) => p == prefix || p.StartsWith(prefix + "/", StringComparison.Ordinal);
        var wanted = log.SelectMany(e => e.Paths ?? []).Select(p => p.Path).Where(Inside).Distinct(StringComparer.Ordinal).ToList();
        if (wanted.Count > MaxPaths)
            return new WorkingState(info.Revision, log);

        var local = wanted.Select(p => p.Length == prefix.Length ? folder : Path.Combine(folder, p[(prefix.Length + 1)..].Replace('/', Path.DirectorySeparatorChar))).ToList();
        var nodes = local.Count == 0 ? new Dictionary<string, long>() : await svn.GetNodeRevisionsAsync(local, ct);

        bool DeletedLater(string path, long revision) => log.Any(l => l.Revision > revision
            && (l.Paths ?? []).Any(x => x.Action == "D" && (x.Path == path || path.StartsWith(x.Path + "/", StringComparison.Ordinal))));

        bool Present(SvnLogEntry e)
        {
            var paths = (e.Paths ?? []).Where(p => Inside(p.Path)).ToList();
            return paths.Count > 0 && paths.All(p => p.Action == "D"
                ? !nodes.ContainsKey(p.Path)
                : nodes.TryGetValue(p.Path, out var r) ? r >= e.Revision : DeletedLater(p.Path, e.Revision));
        }

        var missing = log.Where(e => !Present(e)).ToList();
        var effective = missing.Count == 0
            ? Math.Max(head, log[^1].Revision)
            : log.Where(e => e.Revision < missing[0].Revision).Select(e => e.Revision).DefaultIfEmpty(info.Revision).Max();
        return new WorkingState(effective, missing);
    }
}
