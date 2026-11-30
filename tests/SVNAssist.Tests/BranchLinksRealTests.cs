using System.Diagnostics;
using SVNAssist.Services;

namespace SVNAssist.Tests;

/// <summary>Collegamenti dei rami su un repository file:// vero (svn installato).</summary>
public class BranchLinksRealTests
{
    [Fact]
    public void DueRamiDallaStessaBase_RientranoEntrambiNelTrunk_SenzaConflitti()
    {
        var root = Path.Combine(Path.GetTempPath(), "SVNAssist_Links_" + Guid.NewGuid().ToString("N")[..8]);
        Directory.CreateDirectory(root);
        var svn = SvnLocator.FindSvn() ?? throw new InvalidOperationException("svn.exe non trovato");
        var admin = SvnLocator.FindSvnAdmin() ?? throw new InvalidOperationException("svnadmin.exe non trovato");

        string Run(string args, string cwd, string? exe = null)
        {
            using var p = Process.Start(new ProcessStartInfo(exe ?? svn, args)
            { WorkingDirectory = cwd, RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false, CreateNoWindow = true, Environment = { ["LC_ALL"] = "C" } })!;
            var o = p.StandardOutput.ReadToEnd();
            var e = p.StandardError.ReadToEnd();
            p.WaitForExit();
            Assert.True(p.ExitCode == 0, $"svn {args}: {e}");
            return o;
        }

        void Link(string wc, BranchLink link)
        {
            if (BranchLinks.Write(wc, link))
                Run($"add \"{BranchLinks.FileNameFor(link.Path)}\"", wc);
            Run("commit -m link", wc);
        }

        try
        {
            var repo = Path.Combine(root, "repo");
            var url = "file:///" + repo.Replace('\\', '/');
            Run($"create \"{repo}\"", root, admin);
            Run($"mkdir -m init \"{url}/trunk\" \"{url}/branches\"", root);
            var trunk = Path.Combine(root, "trunk");
            Run($"checkout \"{url}/trunk\" \"{trunk}\"", root);
            // base con il file unico della 0.8.0
            File.WriteAllText(Path.Combine(trunk, BranchLinks.LegacyFileName), "/branches/f2 = 5\r\n");
            Run($"add {BranchLinks.LegacyFileName}", trunk);
            Run("commit -m base", trunk);
            foreach (var name in new[] { "f1", "f2" })
            {
                Run($"copy \"{url}/trunk\" \"{url}/branches/{name}\" -m ramo", root);
                Run($"checkout \"{url}/branches/{name}\" \"{Path.Combine(root, name)}\"", root);
            }

            Link(Path.Combine(root, "f1"), new BranchLink("/branches/f1", BranchRole.WorkItem, 100));
            Link(Path.Combine(root, "f2"), new BranchLink("/branches/f2", BranchRole.None));

            foreach (var name in new[] { "f1", "f2" })
            {
                Run("update", trunk);
                Run($"merge --accept postpone \"{url}/branches/{name}\"", trunk);
                Assert.DoesNotContain(Run("status --xml", trunk), "conflicted");
                Run($"commit -m \"merge {name}\"", trunk);
            }

            Assert.Equal(100, BranchLinks.For(BranchLinks.Read(trunk, "/branches/f1"), "/branches/f1").WorkItem);
            Assert.Equal(BranchRole.None, BranchLinks.For(BranchLinks.Read(trunk, "/branches/f2"), "/branches/f2").Role); // vince sul vecchio file
        }
        finally
        {
            try
            {
                foreach (var file in Directory.EnumerateFiles(root, "*", SearchOption.AllDirectories))
                    File.SetAttributes(file, FileAttributes.Normal);
                Directory.Delete(root, true);
            }
            catch { /* .svn in sola lettura */ }
        }
    }
}
