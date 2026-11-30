using System.Diagnostics;
using System.Text.Json;
using SVNAssist.Services;
using SVNAssist.Stores;

namespace SVNAssist.Tests;

/// <summary>
/// Show Log veloce delle righe su un repository file:// vero: dalla revisione del blame giu' per i merge, a catena, fino a chi ha
/// scritto la riga. Catena: sub (ramo di feat) -> feat -> trunk, che e' la working copy interrogata.
/// </summary>
public class LineOriginRealTests : IDisposable
{
    private static readonly CancellationToken Ct = CancellationToken.None;
    private readonly string _root = Path.Combine(Path.GetTempPath(), "SVNAssist_Origin_" + Guid.NewGuid().ToString("N")[..8]);
    private readonly string _svn = SvnLocator.FindSvn() ?? throw new InvalidOperationException("svn.exe non trovato");
    private readonly string _url;
    private string _trunk = string.Empty;
    private string File_ => Path.Combine(_trunk, "src", "f.txt");

    private string Run(string args, string cwd, string? exe = null)
    {
        using var p = Process.Start(new ProcessStartInfo(exe ?? _svn, args)
        { WorkingDirectory = cwd, RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false, CreateNoWindow = true, Environment = { ["LC_ALL"] = "C" } })!;
        var o = p.StandardOutput.ReadToEnd();
        var e = p.StandardError.ReadToEnd();
        p.WaitForExit();
        Assert.True(p.ExitCode == 0, $"svn {args}: {e}");
        return o;
    }

    private static string Text(string two, string four, string six) => $"uno\n{two}\ntre\n{four}\ncinque\n{six}\nsette\n";

    private string Checkout(string branch)
    {
        var wc = Path.Combine(_root, branch.Replace('/', '_'));
        Run($"checkout \"{_url}/{branch}\" \"{wc}\"", _root);
        return wc;
    }

    private void Commit(string wc, string content, string user)
    {
        File.WriteAllText(Path.Combine(wc, "src", "f.txt"), content);
        Run($"commit -m \"modifica di {user}\" --username {user}", wc);
    }

    private void Merge(string wc, string source, string user)
    {
        Run("update", wc);
        Run($"merge \"{_url}/{source}\" .", wc);
        Run($"commit -m \"merge {source}\" --username {user}", wc);
        Run("update", wc);
    }

    public LineOriginRealTests()
    {
        Directory.CreateDirectory(_root);
        var admin = SvnLocator.FindSvnAdmin() ?? throw new InvalidOperationException("svnadmin.exe non trovato");
        var repo = Path.Combine(_root, "repo");
        _url = "file:///" + repo.Replace('\\', '/').TrimStart('/');
        Run($"create \"{repo}\"", _root, admin);
        Run($"mkdir -m init \"{_url}/trunk\" \"{_url}/branches\"", _root);                       // r1
        _trunk = Checkout("trunk");
        Directory.CreateDirectory(Path.Combine(_trunk, "src"));
        File.WriteAllText(File_, Text("due", "quattro", "sei"));
        Run("add src", _trunk);
        Run("commit -m \"crea f\" --username anna", _trunk);                                          // r2
        Run($"copy -m feat \"{_url}/trunk\" \"{_url}/branches/feat\"", _root);                      // r3
        Run($"copy -m sub \"{_url}/branches/feat\" \"{_url}/branches/sub\"", _root);                // r4
        var sub = Checkout("branches/sub");
        Commit(sub, Text("due", "scritta su sub", "sei"), "sara");                                      // r5
        var feat = Checkout("branches/feat");
        Commit(feat, Text("scritta su feat", "quattro", "sei"), "luca");                                // r6
        Merge(feat, "branches/sub", "paolo");                                                           // r7
        Merge(_trunk, "branches/feat", "marco");                                                        // r8
    }

    public void Dispose()
    {
        try
        {
            foreach (var f in Directory.EnumerateFiles(_root, "*", SearchOption.AllDirectories))
                File.SetAttributes(f, FileAttributes.Normal);
            Directory.Delete(_root, recursive: true);
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }

    private async Task<(LogState State, LogStore Log)> LineLogAsync(int from, int to)
    {
        var log = new LogStore(new SvnService(_svn), new StubSettings(), new FakeHost());
        await log.StartLineHistoryAsync(File_, from, to, Ct);
        return ((LogState)log.GetSnapshot(), log);
    }

    private static void AssertLog(LogState s, long[] revs, int[] depths, long selected)
    {
        Assert.False(s.Err, s.Msg);
        Assert.False(s.Loading);
        Assert.Equal("quick", s.LineLog);
        Assert.Equal(revs, s.Entries.Select(e => e.Rev));
        Assert.Equal(depths, s.Entries.Select(e => e.Depth));
        Assert.Equal(selected, s.Sel);
    }

    [Fact]
    public async Task MergeSemplice_MostraIlMergeELaRevisioneVeraSelezionata()
    {
        var (s, _) = await LineLogAsync(2, 2);

        AssertLog(s, [8, 6], [0, 1], 6);
        Assert.Contains("+scritta su feat", s.Diff);
        Assert.Contains("r6", s.Msg);
        Assert.Contains("r8", s.Msg);
    }

    [Fact]
    public async Task CatenaATreLivelli_RamoDiRamo()
    {
        var (s, _) = await LineLogAsync(4, 4);

        AssertLog(s, [8, 7, 5], [0, 1, 2], 5);
        Assert.Equal("sara", s.Entries.Single(e => e.Rev == 5).Author);
        Assert.Contains("+scritta su sub", s.Diff);
    }

    [Fact]
    public async Task RigaSenzaMerge_SoloQuellaRevisione()
    {
        var (s, _) = await LineLogAsync(1, 1);

        AssertLog(s, [2], [0], 2);
        Assert.Contains("non \u00e8 un merge", s.Msg);
    }

    [Fact]
    public async Task ScrittaDirettamenteDopoIMerge_SenzaCatena()
    {
        Commit(_trunk, File.ReadAllText(File_).Replace("sei", "scritta diretta"), "ugo");                 // r9
        Run("update", _trunk);

        var (s, _) = await LineLogAsync(6, 6);

        AssertLog(s, [9], [0], 9);
        Assert.Contains("+scritta diretta", s.Diff);
    }

    [Fact]
    public async Task ConflittoRisoltoAMano_LaRevisioneVeraEIlMerge_ELoDice()
    {
        var feat = Path.Combine(_root, "branches_feat");
        Run("update", feat);
        Commit(feat, File.ReadAllText(Path.Combine(feat, "src", "f.txt")).Replace("sei", "sei di feat"), "luca");   // r9
        Commit(_trunk, File.ReadAllText(File_).Replace("sei", "sei di trunk"), "ugo");                             // r10
        Run("update", _trunk);
        Run($"merge --non-interactive --accept postpone \"{_url}/branches/feat\" .", _trunk);
        File.WriteAllText(File_, Text("scritta su feat", "scritta su sub", "risolta a mano"));
        Run($"resolve --accept working \"{File_}\"", _trunk);
        Run("commit -m \"merge con conflitto\" --username marco", _trunk);                                          // r11
        Run("update", _trunk);

        var (s, _) = await LineLogAsync(6, 6);

        AssertLog(s, [11], [0], 11);
        Assert.Contains("r11 stesso", s.Msg);
        Assert.Contains("+risolta a mano", s.Diff);
    }

    [Fact]
    public async Task PiuRighe_SoloLUltimaModifica_ELoDice()
    {
        var (s, _) = await LineLogAsync(1, 4);   // righe 1 e 3 di r2, righe 2 e 4 arrivate con r8

        // le due righe di r8 hanno origini diverse: due catene, selezionata la piu' recente (r6)
        Assert.False(s.Err, s.Msg);
        Assert.Equal([5L, 6L, 7L, 8L], s.Entries.Select(e => e.Rev).Order());   // fuori r2 (righe 1 e 3, piu' vecchie)
        Assert.Equal(6L, s.Sel);
        Assert.Contains("vecchie", s.Msg);
        Assert.Contains("r5", s.Msg);
        Assert.Contains("r6", s.Msg);
    }

    [Fact]
    public async Task RigheNonCommittate_NessunaRevisione()
    {
        File.AppendAllText(File_, "nuova\n");

        var (s, _) = await LineLogAsync(8, 8);

        Assert.Empty(s.Entries);
        Assert.False(s.Err);
        Assert.Contains("committ", s.Msg);
    }

    [Fact]
    public async Task MostraTuttaLaStoria_PassaAllaRicercaCompleta()
    {
        var (_, log) = await LineLogAsync(4, 4);

        await log.DispatchAsync("logLineFull", JsonSerializer.SerializeToElement(new { }), Ct);

        var s = (LogState)log.GetSnapshot();
        Assert.False(s.Err, s.Msg);
        Assert.Equal("full", s.LineLog);
        Assert.Contains(2L, s.Entries.Select(e => e.Rev));   // la creazione della riga, che la via veloce non mostra
        Assert.Contains(5L, s.Entries.Select(e => e.Rev));
    }
}
