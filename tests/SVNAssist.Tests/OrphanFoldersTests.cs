using SVNAssist.Models;
using SVNAssist.Services;

namespace SVNAssist.Tests;

/// <summary>Cartelle rimaste sul disco dopo uno switch: ricerca, gerarchia mostrata, cancellazione protetta.</summary>
public class OrphanFoldersTests : IDisposable
{
    private readonly string _wc = Path.Combine(Path.GetTempPath(), "SVNAssist_Orph_" + Guid.NewGuid().ToString("N")[..8]);

    public OrphanFoldersTests() => Directory.CreateDirectory(_wc);

    public void Dispose()
    {
        try { Directory.Delete(_wc, true); } catch (IOException) { }
    }

    private string Make(string rel, params string[] files)
    {
        var dir = Path.Combine(_wc, rel);
        Directory.CreateDirectory(dir);
        foreach (var f in files)
        {
            var full = Path.Combine(dir, f);
            Directory.CreateDirectory(Path.GetDirectoryName(full)!);
            File.WriteAllText(full, "x");
        }

        return dir;
    }

    [Fact]
    public void Find_TieneSoloLeCartellePiuEsterneEsistenti()
    {
        Make("vecchio/modulo/bin", "a.dll");
        Make("altro", "b.txt");

        var found = OrphanFolders.Find(_wc, ["vecchio", "vecchio/modulo", "vecchio/modulo/bin", "altro", "sparita", "altro/b.txt"], []);

        Assert.Equal(["altro", Path.Combine("vecchio")], found.Select(o => o.Relative));
    }

    [Fact]
    public void Find_EscludeConflittiVersionateERadice()
    {
        Make("conflitto/sotto", "f.txt");
        Make("versionata/.svn");
        Make("ok", "f.txt");

        var found = OrphanFolders.Find(_wc, ["conflitto", "versionata", "ok", ".", "../fuori"], ["conflitto/sotto/f.txt"]);

        Assert.Equal(["ok"], found.Select(o => o.Relative));
    }

    [Fact]
    public void Render_MostraGerarchiaConAlberoELimitaLaProfondita()
    {
        Make("v", "a.txt", "bin/x.dll", "bin/deep/y.dll");
        var found = OrphanFolders.Find(_wc, ["v"], []);

        var tree = OrphanFolders.Render(found, maxDepth: 2);

        Assert.StartsWith("v" + Path.DirectorySeparatorChar, tree);
        Assert.Contains("├─ bin" + Path.DirectorySeparatorChar, tree);
        Assert.Contains("└─ a.txt", tree);
        Assert.Contains("deep" + Path.DirectorySeparatorChar + " (1 file)", tree);
    }

    [Fact]
    public void Render_ConTantiElementi_SiFermaECopreIlResto()
    {
        Make("v", Enumerable.Range(0, 100).Select(i => $"f{i:000}.txt").ToArray());

        var tree = OrphanFolders.Render(OrphanFolders.Find(_wc, ["v"], []), maxLines: 10);

        var lines = tree.Split('\n');
        Assert.Equal(11, lines.Length);
        Assert.Equal("…", lines[^1]);
    }

    [Fact]
    public void Delete_TogliCartelleAncheConFileDiSolaLettura_MaMaiFuoriDallaWc()
    {
        var dir = Make("v", "a.txt");
        File.SetAttributes(Path.Combine(dir, "a.txt"), FileAttributes.ReadOnly);
        var outside = Path.Combine(Path.GetTempPath(), "SVNAssist_Out_" + Guid.NewGuid().ToString("N")[..8]);
        Directory.CreateDirectory(outside);
        try
        {
            var (deleted, failed) = OrphanFolders.Delete(_wc, [new OrphanFolder(dir, "v"), new OrphanFolder(outside, "fuori"), new OrphanFolder(_wc, "radice")]);

            Assert.Equal(1, deleted);
            Assert.Equal(["fuori", "radice"], failed);
            Assert.False(Directory.Exists(dir));
            Assert.True(Directory.Exists(outside));
            Assert.True(Directory.Exists(_wc));
        }
        finally
        {
            Directory.Delete(outside, true);
        }
    }
}
