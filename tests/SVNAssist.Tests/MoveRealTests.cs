using System.Diagnostics;
using System.Text.Json;
using SVNAssist.Services;
using SVNAssist.Stores;

namespace SVNAssist.Tests;

/// <summary>Rinomina/spostamento con la cronologia ("Ripara spostamento" e notifica di Visual Studio) su un repository file:// vero.</summary>
public sealed class MoveRealTests : IDisposable
{
    private static readonly CancellationToken Ct = CancellationToken.None;
    private readonly string _root = Path.Combine(Path.GetTempPath(), "SVNAssist_Move_" + Guid.NewGuid().ToString("N")[..8]);
    private readonly string _svn = SvnLocator.FindSvn() ?? throw new InvalidOperationException("svn.exe non trovato");
    private readonly string _wc;
    private readonly FakeDialogs _dialogs = new();
    private readonly ChangesStore _store;

    public MoveRealTests()
    {
        var admin = SvnLocator.FindSvnAdmin() ?? throw new InvalidOperationException("svnadmin.exe non trovato");
        Directory.CreateDirectory(_root);
        var repo = Path.Combine(_root, "repo");
        _wc = Path.Combine(_root, "wc");
        Run($"create \"{repo}\"", _root, admin);
        Run($"checkout \"file:///{repo.Replace('\\', '/')}\" \"{_wc}\"", _root);
        Directory.CreateDirectory(P("Dir"));
        File.WriteAllText(P("a.txt"), "prima\n");
        File.WriteAllText(P("Dir", "b.txt"), "b\n");
        Run("add a.txt Dir", _wc);
        Run("commit -m base", _wc);
        File.AppendAllText(P("Dir", "b.txt"), "b2\n");
        Run("commit -m seconda", _wc); // Dir resta a revisioni miste

        var settings = new StubSettings();
        _store = new ChangesStore(settings, new SvnService(_svn), new FakeAiFactory(), new NoopAiPrompt(), _dialogs, new FakeHost(),
            new PrereqStore(new PrerequisitesService(settings, new PrerequisiteProbes())),
            recentTargetsFile: Path.Combine(_root, "recent.json"))
        { WorkingCopyPath = _wc, TempRoot = Path.Combine(_root, "tmp") };
    }

    private string P(params string[] parts) => Path.Combine(parts.Prepend(_wc).ToArray());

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

    private Task Moved(params (string, string)[] moves) => _store.MoveWithHistoryAsync(moves, quiet: true, Ct);

    private string Status => ((ChangesState)_store.GetSnapshot()).Status.Msg;

    [Fact]
    public async Task RiparaSpostamento_LogEBlameRestano()
    {
        File.Move(P("a.txt"), P("nuovo.txt"));
        File.AppendAllText(P("nuovo.txt"), "locale\n");
        await _store.RefreshAsync(Ct);

        await _store.DispatchAsync("repairMove", JsonSerializer.SerializeToElement(new { keys = new[] { "changes:a.txt", "unversioned:nuovo.txt" } }), Ct);

        Assert.Single(_dialogs.Messages); // la conferma
        Assert.False(File.Exists(P("a.txt")));
        Assert.Equal("prima\nlocale\n", File.ReadAllText(P("nuovo.txt")));
        Run("commit -m spostato", _wc);
        Run("update", _wc);
        var log = Run("log -q nuovo.txt", _wc);
        Assert.Contains("r1 ", log);
        Assert.Contains("r3 ", log);
        Assert.Matches(@"^\s*1\s", Run("blame nuovo.txt", _wc));
    }

    [Fact]
    public async Task CartellaARevisioniMiste_InUnaCartellaNuova_ConIFigliNellaStessaNotifica()
    {
        File.WriteAllText(P("Dir", "mio.tmp"), "non versionato");
        Directory.CreateDirectory(P("x", "y"));
        Directory.Move(P("Dir"), P("x", "y", "Dir2"));

        await Moved((P("Dir", "b.txt"), P("x", "y", "Dir2", "b.txt")), (P("Dir"), P("x", "y", "Dir2")));

        Assert.False(Directory.Exists(P("Dir")));
        Assert.Equal("non versionato", File.ReadAllText(P("x", "y", "Dir2", "mio.tmp")));
        Run("update", _wc); // come per ogni svn: una cartella spostata a revisioni miste si committa dopo un update
        Run("commit -m cartella", _wc);
        Run("update", _wc);
        Assert.Contains("r2 ", Run("log -q x/y/Dir2/b.txt", _wc));
    }

    [Fact]
    public async Task SvnFallisce_TornaIlNomeNuovo()
    {
        Directory.CreateDirectory(P("via"));
        Run("add via", _wc);
        Run("commit -m cartella-via", _wc);
        Run("delete --keep-local via", _wc); // destinazione in una cartella in cancellazione: svn move rifiuta
        File.Move(P("a.txt"), P("via", "a.txt"));

        await Moved((P("a.txt"), P("via", "a.txt")));

        Assert.False(File.Exists(P("a.txt")));
        Assert.Equal("prima\n", File.ReadAllText(P("via", "a.txt")));
        Assert.StartsWith("Error", Status);
    }

    [Theory]
    [InlineData("a.txt", "A.txt")]
    [InlineData("Dir", "dir")]
    public async Task SoloMaiuscole(string vecchio, string nuovo)
    {
        if (Directory.Exists(P(vecchio)))
            Directory.Move(P(vecchio), P(nuovo));
        else
            File.Move(P(vecchio), P(nuovo));

        await Moved((P(vecchio), P(nuovo)));

        var names = Directory.EnumerateFileSystemEntries(_wc).Select(p => Path.GetFileName(p)).ToList();
        Assert.Contains(nuovo, names);
        Assert.DoesNotContain(vecchio, names);
        Run("update", _wc);
        Run("commit -m maiuscole", _wc);
        Assert.Equal(string.Empty, Run("status", _wc).Trim());
    }

    [Fact]
    public async Task PrecondizioneNonSoddisfatta_NonFaNulla()
    {
        // il vecchio c'e' ancora (copia)
        File.Copy(P("a.txt"), P("copia.txt"));
        // rinomina di un file mai versionato
        File.WriteAllText(P("n2.txt"), "n");
        var before = Run("status", _wc);

        await Moved((P("a.txt"), P("copia.txt")), (P("n1.txt"), P("n2.txt")));

        Assert.Equal(before, Run("status", _wc));
        Assert.True(File.Exists(P("a.txt")) && File.Exists(P("copia.txt")) && File.Exists(P("n2.txt")));
        Assert.False(File.Exists(P("n1.txt")));
    }

    public void Dispose()
    {
        _store.Dispose();
        try
        {
            foreach (var file in Directory.EnumerateFiles(_root, "*", SearchOption.AllDirectories))
                File.SetAttributes(file, FileAttributes.Normal);
            Directory.Delete(_root, true);
        }
        catch { /* .svn in sola lettura */ }
    }
}
