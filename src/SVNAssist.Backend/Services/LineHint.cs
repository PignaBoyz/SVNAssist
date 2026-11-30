namespace SVNAssist.Services;

/// <summary>Origine di una riga gia' nota (dal blame del margine): lo Show Log la usa e salta la ricerca.</summary>
internal sealed record LineHint(string File, int Line, long OrigRev, long ViaRev)
{
    /// <summary>Un solo uso: lo legge e lo azzera la via veloce del Log righe.</summary>
    internal static volatile LineHint? Current;

    internal static LineHint? Take(string file, int line)
    {
        var h = Current;
        Current = null;
        return h is not null && h.Line == line && string.Equals(h.File, file, System.StringComparison.OrdinalIgnoreCase) ? h : null;
    }
}
