using System.Text.Json;
using SVNAssist.Models;
using SVNAssist.Services;
using SVNAssist.Stores;

namespace SVNAssist.Tests;

/// <summary>"Chi ha toccato la riga": parsing di svn blame --xml, righe locali, JSON per l'host, cache per revisione del file.</summary>
public class BlameTests : IDisposable
{
    private const string Xml = """
        <?xml version="1.0" encoding="UTF-8"?>
        <blame><target path="f.txt">
        <entry line-number="1"><commit revision="2"><author>anna</author><date>2025-03-01T10:00:00.000000Z</date></commit></entry>
        <entry line-number="2"><commit revision="5"><author>luca</author><date>2026-11-23T11:45:00.000000Z</date></commit></entry>
        <entry line-number="3"><commit revision="2"><author>anna</author><date>2025-03-01T10:00:00.000000Z</date></commit></entry>
        </target></blame>
        """;

    private readonly string _dir = Path.Combine(Path.GetTempPath(), "SVNAssist_Blame_" + Guid.NewGuid().ToString("N")[..8]);

    public BlameTests() => Directory.CreateDirectory(_dir);

    [Fact]
    public void Parse_ConMerge_AttribuisceLaRigaAChiLHaScrittaDavvero()
    {
        const string merged = """
            <?xml version="1.0" encoding="UTF-8"?>
            <blame><target path="f.txt">
            <entry line-number="1"><commit revision="13084"><author>merger</author><date>2026-04-23T10:00:00.000000Z</date></commit><merged path="/branches/x/f.txt"><commit revision="13001"><author>autore</author><date>2026-04-01T09:00:00.000000Z</date></commit></merged></entry>
            </target></blame>
            """;
        var l = Blame.Parse(merged.Trim())[0];
        Assert.Equal(13001, l.Rev);
        Assert.Equal("autore", l.Author);
        Assert.Equal(13084, l.ViaRev);
    }

    public void Dispose()
    {
        try { Directory.Delete(_dir, recursive: true); } catch (IOException) { }
    }

    [Fact]
    public void Parse_UnaRigaPerEntry()
    {
        var lines = Blame.Parse(Xml.Trim());

        Assert.Equal([2L, 5L, 2L], lines.Select(l => l.Rev));
        Assert.Equal("luca", lines[1].Author);
        Assert.Equal(2026, lines[1].Date!.Value.Year);
    }

    [Fact]
    public void Map_RigheAggiunteInLocale_SenzaAutore_ELeAltreSpostate()
    {
        var baseLines = Blame.Parse(Xml.Trim());
        var local = "Index: f.txt\n===\n--- f.txt\t(revision 5)\n+++ f.txt\t(working copy)\n@@ -1,3 +1,4 @@\n a\n+nuova\n b\n c\n";

        var mapped = Blame.Map(baseLines, local, 4);

        Assert.Equal(2L, mapped[0]!.Value.Rev);
        Assert.Null(mapped[1]);
        Assert.Equal(5L, mapped[2]!.Value.Rev);
        Assert.Equal(2L, mapped[3]!.Value.Rev);
    }

    [Fact]
    public void ToJson_RevisioniUnicheEIndici()
    {
        var baseLines = Blame.Parse(Xml.Trim());
        using var doc = JsonDocument.Parse(Blame.ToJson([baseLines[0], null, baseLines[1], baseLines[2]]));

        Assert.Equal(2, doc.RootElement.GetProperty("revs").GetArrayLength());
        Assert.Equal([0, -1, 1, 0], doc.RootElement.GetProperty("lines").EnumerateArray().Select(e => e.GetInt32()));
        Assert.Equal("luca", doc.RootElement.GetProperty("revs")[1].GetProperty("a").GetString());
    }

    [Fact]
    public async Task GetJson_BlameInCacheFinoAlCambioDiRevisioneDelFile()
    {
        var file = Path.Combine(_dir, "f.txt");
        File.WriteAllText(file, "a\nb\nc\n");
        var svn = new FakeSvnService { BlameXml = Xml.Trim() };
        var blame = new Blame(svn);

        var first = await blame.GetJsonAsync(file, CancellationToken.None);
        await blame.GetJsonAsync(file, CancellationToken.None);
        Assert.Equal(1, svn.BlameCalls);
        Assert.Contains("\"lines\":[0,1,0]", first);

        svn.InfoRevision++;   // update che non tocca il file: la cache resta
        await blame.GetJsonAsync(file, CancellationToken.None);
        Assert.Equal(1, svn.BlameCalls);

        svn.InfoLastChangedRev++;
        await blame.GetJsonAsync(file, CancellationToken.None);
        Assert.Equal(2, svn.BlameCalls);

        svn.InfoRelativeUrl = "^/branches/x";   // switch alla stessa revisione: e' un altro file
        await blame.GetJsonAsync(file, CancellationToken.None);
        Assert.Equal(3, svn.BlameCalls);
    }

    private string WorkingFile(string content)
    {
        Directory.CreateDirectory(Path.Combine(_dir, ".svn"));
        var file = Path.Combine(_dir, Guid.NewGuid().ToString("N")[..8] + ".txt");
        File.WriteAllText(file, content);
        return file;
    }

    [Fact]
    public async Task MargineEPoiShowLog_UnSoloBlame()
    {
        var file = WorkingFile("a\nb\nc\n");
        var svn = new FakeSvnService { BlameXml = Xml.Trim() };
        var blame = new Blame(svn);
        var log = new LogStore(svn, new StubSettings(), blame: blame);

        await blame.GetJsonAsync(file, CancellationToken.None);
        await log.StartLineHistoryAsync(file, 2, 2, CancellationToken.None);

        Assert.Equal(1, svn.BlameCalls);
    }

    [Fact]
    public async Task ShowLog_SoloRigheNonCommittate_RispondeSubitoSenzaScaricareLaStoria()
    {
        var file = WorkingFile("a\nnuova\n");
        // blame di una sola riga di BASE: la riga 2 non ha corrispondente, quindi e' locale
        var svn = new FakeSvnService { BlameXml = "<blame><target><entry line-number=\"1\"><commit revision=\"2\"><author>a</author></commit></entry></target></blame>" };
        var log = new LogStore(svn, new StubSettings());

        await log.StartLineHistoryAsync(file, 2, 2, CancellationToken.None);

        var s = (LogState)log.GetSnapshot();
        Assert.Equal(0, svn.LogWithDiffCalls);
        Assert.Equal(0, svn.LogCalls);
        Assert.False(s.Loading);
        Assert.Empty(s.Entries);
        Assert.Contains("non sono ancora committate", s.Msg);
    }

    [Fact]
    public async Task Origine_RigheDiverseDelloStessoMerge_UnSoloLogEUnDiffPerRevisione()
    {
        var file = WorkingFile("prima riga\nseconda riga\n");
        var rel = "/trunk/" + Path.GetFileName(file);
        SvnLogEntry E(long r, params SvnLogEntry[] children) => new(r, "u", DateTimeOffset.UnixEpoch, "m", [new SvnLogPath("M", rel)], children);
        var svn = new FakeSvnService { LogResult = [E(10, E(8), E(9))] };
        var origin = new LineOrigin(svn);

        Assert.NotNull(await origin.ResolveAsync(file, 10, "prima riga", null, CancellationToken.None));
        Assert.NotNull(await origin.ResolveAsync(file, 10, "seconda riga", null, CancellationToken.None));

        Assert.Equal(1, svn.LogCalls);
        Assert.Equal([8L, 9L, 10L], svn.DiffRevisions.Order());   // 10: nessuna unita ha il testo, si controlla il merge stesso
    }

    [Fact]
    public async Task Origine_ErroreDiSvn_LoDiceENonRestaInCache()
    {
        var file = WorkingFile("una riga\n");
        var rel = "/trunk/" + Path.GetFileName(file);
        // come il parser vero: senza revisioni unite Children e' null
        SvnLogEntry E(long r, params SvnLogEntry[] children) => new(r, "u", DateTimeOffset.UnixEpoch, "m", [new SvnLogPath("M", rel)], children.Length > 0 ? children : null);
        var down = true;
        var svn = new FakeSvnService
        {
            LogResult = [E(10, E(8))],
            DiffHandler = (_, _) => down ? Task.FromException<string>(new InvalidOperationException("rete caduta"))
                : Task.FromResult($"Index: {Path.GetFileName(file)}\n@@ -0,0 +1 @@\n+una riga\n"),
        };
        var origin = new LineOrigin(svn);

        var first = await origin.ResolveAsync(file, 10, "una riga", null, CancellationToken.None);
        down = false;
        var second = await origin.ResolveAsync(file, 10, "una riga", null, CancellationToken.None);

        Assert.Equal("rete caduta", first.Problem);
        Assert.True(first.Merge);
        Assert.Equal("", second.Problem);
        Assert.Equal(8, second.Rev);
        Assert.Equal(10, second.ViaRev);
    }

    [Fact]
    public async Task ShowLog_ErroreDelBlame_SiVede_SenzaRipiegareSullaStoriaCompleta()
    {
        var file = WorkingFile("a\n");
        var svn = new FakeSvnService { BlameHandler = _ => Task.FromException<string>(new InvalidOperationException("rete caduta")) };
        var log = new LogStore(svn, new StubSettings());

        await log.StartLineHistoryAsync(file, 1, 1, CancellationToken.None);

        var s = (LogState)log.GetSnapshot();
        Assert.True(s.Err);
        Assert.False(s.Loading);
        Assert.Contains("rete caduta", s.Msg);
        Assert.Equal("quick", s.LineLog);   // resta il pulsante "Mostra tutta la storia"
        Assert.Equal(0, svn.LogWithDiffCalls);
    }

    [Fact]
    public async Task ShowLog_IgnoraIlFiltroDelLog()
    {
        var file = WorkingFile("a\n");
        var svn = new FakeSvnService { BlameXml = Xml.Trim() };
        var log = new LogStore(svn, new StubSettings());
        await log.DispatchAsync("logFilter", JsonSerializer.SerializeToElement(new { author = "nessuno" }), CancellationToken.None);

        await log.StartLineHistoryAsync(file, 1, 1, CancellationToken.None);

        Assert.Equal([2L], svn.LastLogFilter!.Revisions!);
        Assert.True(string.IsNullOrEmpty(svn.LastLogFilter.Author));
    }

    [Fact]
    public async Task ShowLog_Annullato_DuranteIlBlame_NonCompareNulla()
    {
        var file = WorkingFile("a\n");
        CancellationToken seen = default;
        var svn = new FakeSvnService
        {
            BlameHandler = async ct => { seen = ct; await Task.Delay(Timeout.Infinite, ct); return ""; },
        };
        var log = new LogStore(svn, new StubSettings());

        var run = log.StartLineHistoryAsync(file, 1, 1, CancellationToken.None);
        for (var i = 0; i < 500 && !seen.CanBeCanceled; i++) await Task.Delay(10);
        await log.DispatchAsync("logCancelLine", JsonSerializer.SerializeToElement(new { }), CancellationToken.None);
        await run.WaitAsync(TimeSpan.FromSeconds(5));

        var s = (LogState)log.GetSnapshot();
        Assert.True(seen.IsCancellationRequested);
        Assert.False(s.Loading);
        Assert.Empty(s.Entries);
        Assert.Equal("Ricerca annullata.", s.Msg);
    }

    [Fact]
    public async Task GetJson_ErroreDiSvn_RestituisceError()
    {
        var svn = new FakeSvnService { BlameXml = "non xml" };
        var file = Path.Combine(_dir, "g.txt");
        File.WriteAllText(file, "x\n");

        using var doc = JsonDocument.Parse(await new Blame(svn).GetJsonAsync(file, CancellationToken.None));

        Assert.True(doc.RootElement.TryGetProperty("error", out _));
    }
}
