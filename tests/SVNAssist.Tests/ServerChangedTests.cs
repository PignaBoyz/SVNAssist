using System.Diagnostics;
using System.Text.Json;
using SVNAssist.Models;
using SVNAssist.Services;
using SVNAssist.Stores;

namespace SVNAssist.Tests;

/// <summary>
/// "Cambiato anche sul server": si legge dallo stesso <c>svn status -u</c> dei lock, senza comandi in piu'.
/// </summary>
public class ServerChangedTests
{
    private static readonly CancellationToken Ct = CancellationToken.None;

    private sealed class CountingRunner(IProcessRunner? inner = null) : IProcessRunner
    {
        public List<IReadOnlyList<string>> Calls { get; } = [];

        public Task<ProcessResult> RunAsync(string fileName, IReadOnlyList<string> arguments, string? workingDirectory,
            CancellationToken ct, string? standardInput = null, IReadOnlyDictionary<string, string>? environment = null)
        {
            lock (Calls)
                Calls.Add(arguments);
            if (inner is not null)
                return inner.RunAsync(fileName, arguments, workingDirectory, ct, standardInput, environment);
            // Finto: ogni percorso richiesto risulta cambiato sul server.
            var entries = string.Concat(arguments.Skip(6).Select(p =>
                $"<entry path=\"{p}\"><wc-status item=\"modified\" revision=\"2\" props=\"none\"/><repos-status item=\"modified\" props=\"none\"/></entry>"));
            return Task.FromResult(new ProcessResult(0, $"<status><target path=\".\">{entries}</target></status>", ""));
        }
    }

    [Fact]
    public async Task PiuFileDiUnaRigaDiComando_UnComandoPerBlocco_TuttiSegnalati()
    {
        var runner = new CountingRunner();
        var svn = new SvnService(@"C:\fake\svn.exe", runner);
        var paths = Enumerable.Range(0, 1000).Select(i => $@"C:\wc\una\cartella\dal\nome\abbastanza\lungo\file-{i:D4}.cs").ToList();

        var found = await svn.GetRemoteLocksAsync(@"C:\wc", paths, Ct);

        var chunks = SvnService.ChunkByCommandLine(["status", "-u", "--depth", "empty", "--xml"], paths).Count();
        Assert.True(chunks > 1);
        Assert.Equal(chunks, runner.Calls.Count);
        Assert.All(runner.Calls, c => Assert.Equal(["status", "--non-interactive", "-u", "--depth", "empty", "--xml"], c.Take(6)));
        Assert.Equal(paths, found.Where(f => f.Changed && f.Owner is null).Select(f => f.Path));
    }

    private static void Run(string exe, string args, string cwd)
    {
        using var p = Process.Start(new ProcessStartInfo(exe, args) { WorkingDirectory = cwd, RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false, CreateNoWindow = true })!;
        p.StandardOutput.ReadToEnd();
        var e = p.StandardError.ReadToEnd();
        p.WaitForExit();
        Assert.True(p.ExitCode == 0, $"{Path.GetFileName(exe)} {args}: {e}");
    }

    [Fact]
    public async Task SvnVero_DueWorkingCopy_SegnalaSoloICambiatiSulServer_DopoUpdateSparisce()
    {
        var svnExe = SvnLocator.FindSvn() ?? throw new InvalidOperationException("svn.exe non trovato");
        var admin = SvnLocator.FindSvnAdmin() ?? throw new InvalidOperationException("svnadmin.exe non trovato");
        var root = Path.Combine(Path.GetTempPath(), "SVNAssist_Srv_" + Guid.NewGuid().ToString("N")[..8]);
        Directory.CreateDirectory(root);
        try
        {
            var repo = Path.Combine(root, "repo");
            var url = "file:///" + repo.Replace('\\', '/');
            Run(admin, $"create \"{repo}\"", root);
            Run(svnExe, $"mkdir -m init \"{url}/trunk\"", root);
            var a = Path.Combine(root, "a");
            var b = Path.Combine(root, "b");
            Run(svnExe, $"checkout \"{url}/trunk\" \"{a}\"", root);
            string[] names = ["mod.txt", "same.txt", "miss.txt", "del.txt", "gone.txt", "prop.txt"];
            foreach (var n in names)
                File.WriteAllText(Path.Combine(a, n), "1\n2\n3\n4\n5\n");
            Run(svnExe, "add " + string.Join(' ', names), a);
            Run(svnExe, "commit -m base", a);
            Run(svnExe, "update", a);
            Run(svnExe, $"checkout \"{url}/trunk\" \"{b}\"", root);
            foreach (var n in new[] { "mod.txt", "miss.txt", "del.txt" })
                File.WriteAllText(Path.Combine(b, n), "SERVER\n2\n3\n4\n5\n");
            Run(svnExe, "delete gone.txt", b);
            Run(svnExe, "propset k v prop.txt", b);
            Run(svnExe, "commit -m server", b);
            foreach (var n in new[] { "mod.txt", "same.txt", "gone.txt", "prop.txt" })
                File.WriteAllText(Path.Combine(a, n), "1\n2\n3\n4\nLOCALE\n");
            File.Delete(Path.Combine(a, "miss.txt"));
            Run(svnExe, "delete del.txt", a);

            var runner = new CountingRunner(new ProcessRunner());
            var settings = new StubSettings();
            using var store = new ChangesStore(settings, new SvnService(svnExe, runner), new FakeAiFactory(), new NoopAiPrompt(), new FakeDialogs(), new FakeHost(),
                new PrereqStore(new PrerequisitesService(settings, new PrerequisiteProbes())), recentTargetsFile: Path.Combine(root, "recent.json"))
            { WorkingCopyPath = a, TempRoot = Path.Combine(root, "tmp") };
            IEnumerable<string> Flagged() => ((ChangesState)store.GetSnapshot()).Sections.SelectMany(s => s.Rows)
                .Where(r => r.ServerChanged is not null).Select(r => r.Name).Order();

            await store.RefreshAsync(Ct);
            Assert.Empty(Flagged());
            runner.Calls.Clear();
            await store.HeadCheck.CheckAsync(Ct);

            // HEAD del ramo e status -u sui file in elenco; in piu', essendo la radice indietro, si guarda cosa la working copy ha gia'.
            Assert.Equal(["info", "info", "log", "info", "status"], runner.Calls.Select(c => c[0]));
            var checkCalls = runner.Calls.Count;
            Assert.Equal(["del.txt", "gone.txt", "miss.txt", "mod.txt", "prop.txt"], Flagged());

            // Update fatto dal pannello: il segnale sparisce senza aspettare un altro controllo.
            await store.DispatchAsync("update", JsonSerializer.SerializeToElement(new { }), Ct);
            Assert.Empty(Flagged());
            Assert.Contains(((ChangesState)store.GetSnapshot()).Sections.SelectMany(s => s.Rows), r => r.Name == "mod.txt" && r.Status == "M");
            Assert.DoesNotContain(runner.Calls.Skip(checkCalls), c => c.Contains("-u") && c.Contains("empty"));
        }
        finally
        {
            try { Directory.Delete(root, recursive: true); }
            catch (IOException) { /* best effort */ }
            catch (UnauthorizedAccessException) { /* idem */ }
        }
    }
}
