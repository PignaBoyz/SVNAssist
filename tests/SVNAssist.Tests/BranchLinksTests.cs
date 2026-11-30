using SVNAssist.Services;

namespace SVNAssist.Tests;

public class BranchLinksTests
{
    [Fact]
    public void PathOf_DaUrlERadice()
    {
        Assert.Equal("/branches/core19_faquesto", BranchLinks.PathOf("https://svn.x/repo/branches/core19_faquesto/", "https://svn.x/repo"));
        Assert.Equal("/branches/con spazio", BranchLinks.PathOf("https://svn.x/repo/branches/con%20spazio", "https://svn.x/repo/"));
        Assert.Equal(string.Empty, BranchLinks.PathOf("https://altro/repo/trunk", "https://svn.x/repo"));
    }

    [Fact]
    public void For_LeggeSoloLaRigaDelRamo()
    {
        const string text = "# commento\n/branches/core19 = rilascio\n/branches/core19_faquesto = 81018\n";

        Assert.Equal(new BranchLink("/branches/core19_faquesto", BranchRole.WorkItem, 81018), BranchLinks.For(text, "/branches/core19_faquesto"));
        Assert.Equal(BranchRole.Release, BranchLinks.For(text, "/branches/core19").Role);
        // Il file copiato in un altro ramo (core20 da core19) non collega il ramo nuovo.
        Assert.Equal(BranchRole.None, BranchLinks.For(text, "/branches/core20").Role);
    }

    [Fact]
    public void FileNameFor_UnFilePerRamo_SenzaCollisioni()
    {
        string[] paths = ["/branches/f1", "/branches/F1", "/branches_f1", "/branches/a b", "/branches/a_b", "/branches/" + new string('x', 300) + "1", "/branches/" + new string('x', 300) + "2"];
        var names = paths.Select(BranchLinks.FileNameFor).ToList();

        Assert.Equal(names.Count, names.Distinct(StringComparer.OrdinalIgnoreCase).Count()); // Windows non distingue le maiuscole
        Assert.All(names, n => Assert.Matches("^[.]svnassist-[A-Za-z0-9._-]{1,80}$", n));
        Assert.Equal(names[0], BranchLinks.FileNameFor("branches/f1/"));
    }

    [Fact]
    public void Text_SiRilegge_EDopoIlVecchioFileVinceAncheSeNessuno()
    {
        const string legacy = "/branches/f1 = 81018\r\n";

        Assert.Equal(81018, BranchLinks.For(legacy + "\n", "/branches/f1").WorkItem);
        var own = BranchLinks.Text(new BranchLink("/branches/f1", BranchRole.None));
        Assert.StartsWith("#", own);
        Assert.Equal(BranchRole.None, BranchLinks.For(legacy + "\n" + own, "/branches/f1").Role);
        Assert.Equal(200, BranchLinks.For(legacy + "\n" + BranchLinks.Text(new BranchLink("/branches/f1", BranchRole.WorkItem, 200)), "/branches/f1").WorkItem);
    }
}
