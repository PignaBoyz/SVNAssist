using System;
using System.Collections.Generic;
using Microsoft.VisualStudio;
using Microsoft.VisualStudio.Shell;
using Microsoft.VisualStudio.Shell.Interop;
using Microsoft.VisualStudio.Threading;

namespace SVNAssist.Host
{
    /// <summary>
    /// Rinomine e spostamenti fatti in Visual Studio: i percorsi dentro una working copy SVN vanno al backend, che li registra
    /// con svn move (la cronologia resta). Qui, sul thread UI, solo il filtro in cache: niente svn e niente attese.
    /// </summary>
    internal sealed class RenameTracker : IVsTrackProjectDocumentsEvents2, IDisposable
    {
        private readonly SVNAssistPackage _pkg;
        private readonly IVsTrackProjectDocuments2 _documents;
        private uint _cookie;

        public RenameTracker(SVNAssistPackage pkg, IVsTrackProjectDocuments2 documents)
        {
            ThreadHelper.ThrowIfNotOnUIThread();
            _pkg = pkg;
            _documents = documents;
            ErrorHandler.ThrowOnFailure(documents.AdviseTrackProjectDocumentsEvents(this, out _cookie));
        }

        public void Dispose()
        {
            try { if (_cookie != 0 && ThreadHelper.CheckAccess()) _documents.UnadviseTrackProjectDocumentsEvents(_cookie); } catch { }
            _cookie = 0;
        }

        private void Renamed(string[] oldNames, string[] newNames)
        {
            try
            {
                var olds = new List<string>();
                var news = new List<string>();
                for (int i = 0; oldNames != null && newNames != null && i < Math.Min(oldNames.Length, newNames.Length); i++)
                {
                    string from = oldNames[i]?.TrimEnd('\\', '/'), to = newNames[i]?.TrimEnd('\\', '/');
                    if (string.IsNullOrEmpty(from) || string.IsNullOrEmpty(to) || !_pkg.InWorkingCopy(from) || !_pkg.InWorkingCopy(to)) continue;
                    olds.Add(from);
                    news.Add(to);
                }
                if (olds.Count > 0)
                    _pkg.JoinableTaskFactory.RunAsync(async () =>
                    {
                        await System.Threading.Tasks.TaskScheduler.Default;
                        await _pkg.Host.OnRenamedAsync(olds.ToArray(), news.ToArray());
                    }).FileAndForget("SVNAssist/rename");
            }
            catch (Exception ex) { Log.Write("rinomina: " + ex.Message); }
        }

        public int OnAfterRenameFiles(int cProjects, int cFiles, IVsProject[] rgpProjects, int[] rgFirstIndices, string[] rgszMkOldNames, string[] rgszMkNewNames, VSRENAMEFILEFLAGS[] rgFlags)
        {
            Renamed(rgszMkOldNames, rgszMkNewNames);
            return VSConstants.S_OK;
        }

        public int OnAfterRenameDirectories(int cProjects, int cDirs, IVsProject[] rgpProjects, int[] rgFirstIndices, string[] rgszMkOldNames, string[] rgszMkNewNames, VSRENAMEDIRECTORYFLAGS[] rgFlags)
        {
            Renamed(rgszMkOldNames, rgszMkNewNames);
            return VSConstants.S_OK;
        }

        // ---- eventi che non interessano ----

        public int OnQueryAddFiles(IVsProject pProject, int cFiles, string[] rgpszMkDocuments, VSQUERYADDFILEFLAGS[] rgFlags, VSQUERYADDFILERESULTS[] pSummaryResult, VSQUERYADDFILERESULTS[] rgResults) => VSConstants.S_OK;
        public int OnAfterAddFilesEx(int cProjects, int cFiles, IVsProject[] rgpProjects, int[] rgFirstIndices, string[] rgpszMkDocuments, VSADDFILEFLAGS[] rgFlags) => VSConstants.S_OK;
        public int OnAfterAddDirectoriesEx(int cProjects, int cDirectories, IVsProject[] rgpProjects, int[] rgFirstIndices, string[] rgpszMkDocuments, VSADDDIRECTORYFLAGS[] rgFlags) => VSConstants.S_OK;
        public int OnAfterRemoveFiles(int cProjects, int cFiles, IVsProject[] rgpProjects, int[] rgFirstIndices, string[] rgpszMkDocuments, VSREMOVEFILEFLAGS[] rgFlags) => VSConstants.S_OK;
        public int OnAfterRemoveDirectories(int cProjects, int cDirectories, IVsProject[] rgpProjects, int[] rgFirstIndices, string[] rgpszMkDocuments, VSREMOVEDIRECTORYFLAGS[] rgFlags) => VSConstants.S_OK;
        public int OnQueryRenameFiles(IVsProject pProject, int cFiles, string[] rgszMkOldNames, string[] rgszMkNewNames, VSQUERYRENAMEFILEFLAGS[] rgFlags, VSQUERYRENAMEFILERESULTS[] pSummaryResult, VSQUERYRENAMEFILERESULTS[] rgResults) => VSConstants.S_OK;
        public int OnQueryRenameDirectories(IVsProject pProject, int cDirs, string[] rgszMkOldNames, string[] rgszMkNewNames, VSQUERYRENAMEDIRECTORYFLAGS[] rgFlags, VSQUERYRENAMEDIRECTORYRESULTS[] pSummaryResult, VSQUERYRENAMEDIRECTORYRESULTS[] rgResults) => VSConstants.S_OK;
        public int OnQueryAddDirectories(IVsProject pProject, int cDirectories, string[] rgpszMkDocuments, VSQUERYADDDIRECTORYFLAGS[] rgFlags, VSQUERYADDDIRECTORYRESULTS[] pSummaryResult, VSQUERYADDDIRECTORYRESULTS[] rgResults) => VSConstants.S_OK;
        public int OnQueryRemoveFiles(IVsProject pProject, int cFiles, string[] rgpszMkDocuments, VSQUERYREMOVEFILEFLAGS[] rgFlags, VSQUERYREMOVEFILERESULTS[] pSummaryResult, VSQUERYREMOVEFILERESULTS[] rgResults) => VSConstants.S_OK;
        public int OnQueryRemoveDirectories(IVsProject pProject, int cDirectories, string[] rgpszMkDocuments, VSQUERYREMOVEDIRECTORYFLAGS[] rgFlags, VSQUERYREMOVEDIRECTORYRESULTS[] pSummaryResult, VSQUERYREMOVEDIRECTORYRESULTS[] rgResults) => VSConstants.S_OK;
        public int OnAfterSccStatusChanged(int cProjects, int cFiles, IVsProject[] rgpProjects, int[] rgFirstIndices, string[] rgpszMkDocuments, uint[] rgdwSccStatus) => VSConstants.S_OK;
    }
}
