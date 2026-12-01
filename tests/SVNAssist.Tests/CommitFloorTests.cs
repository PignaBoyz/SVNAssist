using SVNAssist.Stores;
using Xunit;

namespace SVNAssist.Tests;

public sealed class CommitFloorTests
{
    [Fact]
    public void SopravviveAlRiavvio_E_ScadeSeCambianoRamoORadice()
    {
        var file = Path.Combine(Path.GetTempPath(), "floor-" + Guid.NewGuid().ToString("N") + ".json");
        try
        {
            new CommitFloor(file).Set(@"C:\wc", "u", 14170, 14159);

            var dopoRiavvio = new CommitFloor(file);
            Assert.Equal(14170, dopoRiavvio.Get(@"C:\wc\", "u", 14159));
            Assert.Null(dopoRiavvio.Get(@"C:\wc", "altro", 14159));
            Assert.Null(dopoRiavvio.Get(@"C:\wc", "u", 14000));
            dopoRiavvio.Clear(@"C:\wc");
            Assert.Null(new CommitFloor(file).Get(@"C:\wc", "u", 14159));
        }
        finally { File.Delete(file); }
    }

    [Fact]
    public void CartellaNuova_ElencaIFileAnnidati()
    {
        var dir = Directory.CreateTempSubdirectory("newfolder-").FullName;
        try
        {
            Directory.CreateDirectory(Path.Combine(dir, "sub"));
            File.WriteAllText(Path.Combine(dir, "sub", "A.cs"), "x");

            Assert.Equal("sub/A.cs", Assert.Single(NewFolderContents.List(dir)).RelativePath);
        }
        finally { Directory.Delete(dir, true); }
    }
}
