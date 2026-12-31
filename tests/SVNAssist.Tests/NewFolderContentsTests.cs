using System.Text.Json;
using SVNAssist.Models;
using SVNAssist.Services;
using SVNAssist.Stores;
using Xunit;

namespace SVNAssist.Tests;

public class NewFolderContentsTests
{
    [Fact]
    public async Task CartellaNuova_MostraIlContenuto_ELeAzioniRestanoSullaCartella()
    {
        var wc = Directory.CreateTempSubdirectory("newfolder-").FullName;
        try
        {
            Directory.CreateDirectory(Path.Combine(wc, "nuova", "sub"));
            File.WriteAllText(Path.Combine(wc, "nuova", "sub", "A.cs"), "x");
            var settings = new StubSettings();
            var svn = new FakeSvnService();
            svn.Statuses.Add(new SvnFileStatus(Path.Combine(wc, "nuova"), SvnStatusKind.Unversioned));
            using var store = new ChangesStore(settings, svn, new FakeAiFactory(), new NoopAiPrompt(), new FakeDialogs(), new FakeHost(),
                new PrereqStore(new PrerequisitesService(settings, new PrerequisiteProbes()))) { WorkingCopyPath = wc };
            await store.RefreshAsync(CancellationToken.None);

            var rows = ((ChangesState)store.GetSnapshot()).Sections.Single(s => s.Id == "unversioned").Rows;
            var content = Assert.Single(rows, r => r.Name == "sub/A.cs");
            Assert.False(content.Can.Stage || content.Can.Add || content.Can.DeleteFile);
            Assert.True(rows.Single(r => r.Key != content.Key).Can.Stage);
            var ex = await Assert.ThrowsAsync<ArgumentException>(() =>
                store.DispatchAsync("stage", JsonSerializer.SerializeToElement(new { key = content.Key }), CancellationToken.None));
            Assert.Contains("cartella", ex.Message);
        }
        finally { Directory.Delete(wc, true); }
    }
}
