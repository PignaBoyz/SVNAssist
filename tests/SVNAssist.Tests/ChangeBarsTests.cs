using System.Diagnostics;
using System.Text;
using SVNAssist.Navigation;
using SVNAssist.Services;

namespace SVNAssist.Tests;

/// <summary>Barre di modifica dell'editor: logica condivisa con l'host e RPC della BASE con svn vero.</summary>
public sealed class ChangeBarsTests
{
    [Theory]
    [InlineData("", "")]
    [InlineData("a", "a\n")]
    [InlineData("a\r\nb\r\n", "a\nb\n")]
    [InlineData("a\rb\u2028c\n", "a\nb\nc\n")]
    public void Normalize(string text, string expected) => Assert.Equal(expected, ChangeBars.Normalize(text));

    [Theory]
    [InlineData(1, 0, 1, 2, ChangeKind.Added, 1, 2, false)]
    [InlineData(1, 2, 1, 1, ChangeKind.Modified, 1, 1, false)]
    [InlineData(1, 2, 1, 0, ChangeKind.Deleted, 1, 0, false)]
    [InlineData(3, 1, 3, 0, ChangeKind.Deleted, 2, 0, true)] // cancellata la coda di un testo di 3 righe
    public void Classify(int os, int oc, int ns, int nc, ChangeKind kind, int start, int count, bool atEnd)
    {
        var h = ChangeBars.Classify(os, oc, ns, nc, 3);
        Assert.Equal((kind, start, count, atEnd), (h.Kind, h.Start, h.Count, h.AtEnd));
    }

    [Theory]
    [InlineData(0, 0, -1)]
    [InlineData(0, 2, 0)]
    [InlineData(3, 3, 0)]
    [InlineData(4, 6, -1)]
    [InlineData(7, 7, 1)]
    [InlineData(8, 20, -1)]
    public void Find(int first, int last, int expected)
    {
        ChangeHunk[] hunks = [ChangeBars.Classify(2, 0, 2, 2, 10), ChangeBars.Classify(5, 1, 7, 0, 10)];
        Assert.Equal(expected, ChangeBars.Find(hunks, first, last));
    }

    /// <summary>Un blocco delle barre riportato davvero alla BASE.</summary>
    [Theory]
    // BASE, lavoro, differenza per righe (vecchio inizio/conto, nuovo inizio/conto)
    [InlineData("a\nb\nc\n", "a\nX\nc\n", 1, 1, 1, 1)]
    [InlineData("a\nc\n", "a\nb\nc\n", 1, 0, 1, 1)]
    [InlineData("a\nb\nc\n", "a\nc\n", 1, 1, 1, 0)]
    [InlineData("a\nb\n", "b\n", 0, 1, 0, 0)]
    [InlineData("a\nb\n", "a\n", 1, 1, 1, 0)] // in fondo al file
    [InlineData("a\nb\n", "a", 1, 1, 1, 0)]   // in fondo, senza a capo finale
    public void RevertEdit_RiportaIlBloccoAllaBase(string baseText, string work, int os, int oc, int ns, int nc)
    {
        var lineCount = work.Split('\n').Length; // come ITextSnapshot: dopo l'ultimo a capo c'e' una riga vuota
        var h = ChangeBars.Classify(os, oc, ns, nc, lineCount);
        var (s, l, t) = ChangeBars.RevertEdit(work, baseText, h.OldStart, h.OldCount, h.AtEnd ? h.Start + 1 : h.Start, h.Count)!.Value;
        Assert.Equal(baseText, work.Remove(s, l).Insert(s, t));
    }

    /// <summary>Riportare a BASE tutti i blocchi (dall'ultimo al primo, come in una sola modifica) ridà il testo BASE, con qualunque fine file.</summary>
    [Fact]
    public void RevertEdit_BloccoIntero_RidaLaBase_AncheInFondoESenzaACapoFinale()
    {
        var rnd = new Random(7);
        string Text() => string.Concat(Enumerable.Range(0, rnd.Next(5)).Select(_ => "abc"[rnd.Next(3)] + "\r\n")) + (rnd.Next(2) == 0 ? "z" : "");
        for (var n = 0; n < 5000; n++)
        {
            string baseText = Text(), work = Text();
            var (b, w) = (baseText.Split("\r\n"), work.Split("\r\n")); // righe come nell'editor
            int pre = 0, suf = 0;
            while (pre < Math.Min(b.Length, w.Length) && b[pre] == w[pre]) pre++;
            while (suf < Math.Min(b.Length, w.Length) - pre && b[^(suf + 1)] == w[^(suf + 1)]) suf++;
            if (pre == b.Length && pre == w.Length) continue;
            var (s, l, t) = ChangeBars.RevertEdit(work, baseText, pre, b.Length - pre - suf, pre, w.Length - pre - suf)!.Value;
            Assert.Equal(baseText, work.Remove(s, l).Insert(s, t));
        }
    }

    [Theory]
    [InlineData("a\nb\nc\nd\n", "a\nX\nY\nd\n", 1, 2, 1, 2, 1, 1, "a\nb\nY\nd\n")]        // solo la prima riga del blocco
    [InlineData("a\nb\nc\nd\n", "a\nX\nY\nd\n", 1, 2, 1, 2, 2, 9, "a\nX\nc\nd\n")]        // solo la seconda, selezione oltre il blocco
    [InlineData("a\nd\n", "a\nX\nY\nd\n", 1, 0, 1, 2, 2, 2, "a\nX\nd\n")]                // riga aggiunta
    [InlineData("a\nb\nc\nd\n", "a\nX\nd\n", 1, 2, 1, 1, 1, 1, "a\nb\nc\nd\n")]           // vecchie in piu': con l'ultima
    [InlineData("a\nb\nc\n", "a\r\nX\r\nc\r\n", 1, 1, 1, 1, 1, 1, "a\r\nb\r\nc\r\n")]    // tiene gli a capo del file di lavoro
    [InlineData("a\nb\n", "a\nX\n", 1, 1, 1, 1, 0, 0, null)]                                // fuori dal blocco
    [InlineData("a\nb\nc\n", "a\nc\n", 1, 1, 1, 0, 0, 0, "a\nb\nc\n")]                      // cancellazione sfiorata
    public void RevertEdit_SoloLeRigheScelte(string baseText, string work, int os, int oc, int ns, int nc, int from, int to, string? expected)
    {
        var edit = ChangeBars.RevertEdit(work, baseText, os, oc, ns, nc, from, to);
        Assert.Equal(expected, edit is var (s, l, t) ? work.Remove(s, l).Insert(s, t) : null);
    }

    [Fact]
    public void Preview_TroncaRigheEColonne()
    {
        Assert.Equal("b\nc", ChangeBars.Preview("a\nb\nc\nd\n", 1, 2));
        Assert.Equal("12…\nb\n…", ChangeBars.Preview("1234\nb\nc\n", 0, 3, maxLines: 2, maxColumns: 2));
    }

    [Fact]
    public async Task BaseContent_SvnVero_FileInvariatiSenzaDifferenze_AggiuntiENonVersionatiVuoti()
    {
        var root = Path.Combine(Path.GetTempPath(), "SVNAssist_Bars_" + Guid.NewGuid().ToString("N")[..8]);
        var svn = SvnLocator.FindSvn() ?? throw new InvalidOperationException("svn.exe non trovato");
        var wc = Path.Combine(root, "wc");
        Directory.CreateDirectory(root);
        try
        {
            var repo = Path.Combine(root, "repo");
            Run(SvnLocator.FindSvnAdmin() ?? throw new InvalidOperationException("svnadmin.exe non trovato"), root, $"create \"{repo}\"");
            Run(svn, root, $"checkout \"file:///{repo.Replace('\\', '/')}\" \"{wc}\"");

            var files = new (string Name, byte[] Data, Encoding Enc)[]
            {
                ("latin.txt", Encoding.Latin1.GetBytes("perché\r\ncosì\r\n"), Encoding.Latin1),
                ("bom.txt", [.. Encoding.UTF8.GetPreamble(), .. Encoding.UTF8.GetBytes("città\n")], Encoding.UTF8),
                ("key.txt", Encoding.UTF8.GetBytes("$Id$\nuno\n"), Encoding.UTF8),
            };
            foreach (var f in files)
                File.WriteAllBytes(Path.Combine(wc, f.Name), f.Data);
            Run(svn, wc, "add latin.txt bom.txt key.txt");
            Run(svn, wc, "propset svn:keywords Id key.txt");
            Run(svn, wc, "propset svn:eol-style native key.txt");
            Run(svn, wc, "commit -m base");

            var host = new FakeHost();
            using var server = new BackendServer(host, new BackendServices
            {
                Settings = new HostSettings(host),
                Svn = new SvnService(svn),
                Ai = new FakeAiFactory(),
                AiSetupPrompt = new NoopAiPrompt(),
                Dialogs = new Hosting.HostDialogs(host),
                Probes = new PrerequisiteProbes { FindSvn = () => svn },
                PrerequisiteActions = new Stores.PrerequisiteActions(),
                EnableWatcher = false,
            });

            string Normalized(byte[] data, Encoding enc) => ChangeBars.Normalize(ChangeBars.Decode(data, enc));
            async Task<byte[]> BaseOf(string name) => Convert.FromBase64String(await server.GetBaseContentAsync(Path.Combine(wc, name), default));

            var stamp = ChangeBars.Stamp(Path.Combine(wc, "latin.txt"));
            Assert.NotEqual(0, stamp);
            foreach (var f in files)
                Assert.Equal(Normalized(File.ReadAllBytes(Path.Combine(wc, f.Name)), f.Enc), Normalized(await BaseOf(f.Name), f.Enc));
            Assert.Equal(stamp, ChangeBars.Stamp(Path.Combine(wc, "latin.txt"))); // export non tocca wc.db

            File.WriteAllText(Path.Combine(wc, "latin.txt"), "altro");
            Assert.Equal(files[0].Data, await BaseOf("latin.txt"));

            File.WriteAllText(Path.Combine(wc, "new.txt"), "x");
            Assert.Empty(await BaseOf("new.txt"));
            Run(svn, wc, "add new.txt");
            Assert.Empty(await BaseOf("new.txt"));
        }
        finally
        {
            try
            {
                foreach (var file in Directory.EnumerateFiles(root, "*", SearchOption.AllDirectories))
                    File.SetAttributes(file, FileAttributes.Normal);
                Directory.Delete(root, recursive: true);
            }
            catch { /* best effort */ }
        }
    }

    private static void Run(string exe, string cwd, string args)
    {
        using var p = Process.Start(new ProcessStartInfo(exe, args)
        {
            WorkingDirectory = cwd, RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false, CreateNoWindow = true,
        })!;
        p.StandardOutput.ReadToEnd();
        var error = p.StandardError.ReadToEnd();
        p.WaitForExit();
        Assert.True(p.ExitCode == 0, $"{Path.GetFileName(exe)} {args}: {error}");
    }
}
