using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.VisualStudio;
using Microsoft.VisualStudio.PlatformUI;
using Microsoft.VisualStudio.Shell;
using Microsoft.VisualStudio.Shell.Interop;
using Newtonsoft.Json.Linq;
using SVNAssist.Rpc;

namespace SVNAssist.Host
{
    /// <summary>
    /// Implementa IHost (chiamato dal backend) e fa da relay JS &lt;-> backend. Non interpreta i payload UI:
    /// legge solo "type" per distinguere ready/cmd.
    /// </summary>
    internal sealed class HostService : IHost, IDisposable
    {
        private readonly SVNAssistPackage _pkg;
        private readonly BackendProcess _backend;
        private readonly object _gate = new object();
        private readonly Dictionary<string, WebViewHost> _views = new Dictionary<string, WebViewHost>();
        private readonly Dictionary<string, string> _lastReady = new Dictionary<string, string>();
        private readonly Dictionary<string, TaskCompletionSource<bool>> _readyTcs = new Dictionary<string, TaskCompletionSource<bool>>();
        private readonly HashSet<MergeFrameMonitor> _mergeMonitors = new HashSet<MergeFrameMonitor>();
        private string _solutionDir;
        private int _sccPending;
        private int _seq = 1_000_000; // id dei cmd generati dall'host (i comandi del menu), lontani da quelli della UI
        private JObject _lastKeyTest;

        public HostService(SVNAssistPackage pkg)
        {
            _pkg = pkg;
            _backend = new BackendProcess(this);
            _backend.Restarted += () => _ = OnRestartedAsync();
            _backend.Failed += msg => _ = BroadcastToastAsync(msg);
            SvnAssistOptions.Changed += OnOptionsChanged;
            VSColorTheme.ThemeChanged += OnVsThemeChanged;
        }

        // ---- registro delle viste ----

        public void Register(string view, WebViewHost host) { lock (_gate) _views[view] = host; }
        public void Unregister(string view, WebViewHost host)
        {
            lock (_gate)
            {
                if (_views.TryGetValue(view, out var h) && h == host) { _views.Remove(view); _lastReady.Remove(view); _readyTcs.Remove(view); }
            }
        }

        private WebViewHost Find(string view) { lock (_gate) return _views.TryGetValue(view, out var h) ? h : null; }

        // ---- JS -> host -> backend ----

        /// <summary>Messaggio ricevuto dalla pagina (gia' verificata l'origine). Inoltrato al backend com'e'.</summary>
        public async Task FromViewAsync(string view, string json)
        {
            string type = null; JToken id = null;
            try { var m = JObject.Parse(json); type = (string)m["type"]; id = m["id"]; }
            catch { return; }
            if (type != "ready" && type != "cmd") return;
            if (view == "settings") { await HandleSettingsAsync(type, json).ConfigureAwait(false); return; } // vista dentro Tools > Options: la gestisce l'host, senza backend

            if (type == "ready")
            {
                TaskCompletionSource<bool> tcs;
                lock (_gate) { _lastReady[view] = json; _readyTcs.TryGetValue(view, out tcs); }
                tcs?.TrySetResult(true);
            }

            try
            {
                var b = await _backend.GetAsync().ConfigureAwait(false);
                await b.DispatchAsync(view, json).ConfigureAwait(false);
                if (type == "ready") _ = SendSolutionAsync(b);
            }
            catch (Exception ex)
            {
                Log.Write("dispatch " + view + ": " + ex.Message);
                if (type == "cmd" && id != null)
                    await PushAsync(view, new JObject { ["v"] = 1, ["type"] = "reply", ["id"] = id, ["ok"] = false, ["error"] = Loc.T("Servizio SVNAssist non disponibile: {0}", ex.Message) }.ToString(Newtonsoft.Json.Formatting.None)).ConfigureAwait(false);
                else
                    await PushAsync(view, Event("toast", Loc.T("Servizio SVNAssist non disponibile: {0}", ex.Message))).ConfigureAwait(false);
            }
        }

        private static readonly string[] SecretKeys = { "anthropicApiKey", "aiApiKey", "geminiApiKey", "azPat" };

        /// <summary>Stato della pagina Impostazioni: i valori (mai le API key, solo se sono impostate) e la lingua.</summary>
        public void PushSettingsState()
        {
            ThreadHelper.ThrowIfNotOnUIThread();
            var o = _pkg.Options;
            var d = o.ToDictionary();
            d["showSccGlyphs"] = o.ShowSccGlyphs ? "true" : "false";
            d["nextChangeShortcut"] = o.NextChangeShortcut ?? "";
            d["previousChangeShortcut"] = o.PreviousChangeShortcut ?? "";
            var values = new JObject();
            foreach (var kv in d) if (!SecretKeys.Contains(kv.Key, StringComparer.OrdinalIgnoreCase)) values[kv.Key] = kv.Value;
            var state = new JObject
            {
                ["values"] = values,
                ["hasAnthropicKey"] = !string.IsNullOrEmpty(o.AnthropicApiKey),
                ["hasAiKey"] = !string.IsNullOrEmpty(o.AiApiKey),
                ["hasGeminiKey"] = !string.IsNullOrEmpty(o.GeminiApiKey),
            };
            if (_lastKeyTest != null) state["testResult"] = _lastKeyTest.DeepClone();
            var msg = new JObject
            {
                ["v"] = 1, ["type"] = "state", ["view"] = "settings", ["lang"] = o.EffectiveLanguage,
                ["state"] = state,
            };
            Find("settings")?.Post(msg.ToString(Newtonsoft.Json.Formatting.None));
        }

        private async Task HandleSettingsAsync(string type, string json)
        {
            await ThreadHelper.JoinableTaskFactory.SwitchToMainThreadAsync();
            try
            {
                if (type == "cmd")
                {
                    var m = JObject.Parse(json);
                    var name = (string)m["name"]; var a = m["args"] as JObject;
                    if (name == "settingsWizard") { Find("settings")?.CloseParentDialog(); _ = SendCommandAsync("changes", "wizardOpen", null); return; } // il dialogo Options e' modale e coprirebbe la procedura: si chiude (le modifiche sono gia' salvate)
                    if (name == "settingsTestKey") { await TestApiKeyAsync((string)a?["provider"]).ConfigureAwait(false); return; }
                    var key = (string)a?["key"]; var value = (string)a?["value"] ?? "";
                    var secret = key != null && SecretKeys.Contains(key);
                    if (!((name == "settingsSet" && !secret) || (name == "settingsSecret" && secret)) || !_pkg.Options.TrySet(key, value)) { Log.Write("impostazione rifiutata: " + name + " " + key); return; }
                    if (secret || string.Equals(key, "aiProvider", StringComparison.OrdinalIgnoreCase)) _lastKeyTest = null;
                    _pkg.Options.SaveSettingsToStorage();
                    _pkg.Unified?.Write(key, value);
                    SvnAssistOptions.RaiseChanged(); // lingua, tema, scorciatoie, glifi e backend leggono i nuovi valori
                }
                PushSettingsState();
            }
            catch (Exception ex) { Log.Write("settings view: " + ex.Message); }
        }

        private async Task TestApiKeyAsync(string provider)
        {
            provider = (provider ?? "").Trim().ToLowerInvariant();
            if (provider != "claude" && provider != "gemini" && provider != "openai") return;
            _lastKeyTest = new JObject { ["provider"] = provider, ["busy"] = true, ["ok"] = false, ["msg"] = Loc.T("Verifica della chiave in corso…") };
            PushSettingsState();

            bool ok = false;
            string msg;
            try
            {
                var b = await _backend.GetAsync().ConfigureAwait(false);
                var raw = await b.ListAiModelsAsync(provider, forceRefresh: true).ConfigureAwait(false);
                var doc = JObject.Parse(raw);
                var err = (string)doc["error"];
                var source = (string)doc["source"];
                var count = (doc["models"] as JArray)?.Count ?? 0;
                if (!string.IsNullOrWhiteSpace(err))
                    msg = err;
                else if (source == "live" && count > 0)
                {
                    ok = true;
                    msg = Loc.T("Chiave valida ({0} modelli disponibili).", count);
                }
                else
                    msg = Loc.T("Nessuna chiave configurata o provider non raggiungibile.");
            }
            catch (Exception ex)
            {
                msg = ex.Message;
            }

            await ThreadHelper.JoinableTaskFactory.SwitchToMainThreadAsync();
            _lastKeyTest = new JObject { ["provider"] = provider, ["busy"] = false, ["ok"] = ok, ["msg"] = msg };
            PushSettingsState();
        }

        /// <summary>
        /// Comando generato dall'host (menu): apre la finestra, aspetta il "ready" della pagina e inoltra
        /// {v:1,id,type:"cmd",name,args} al backend come se l'avesse mandato la UI.
        /// </summary>
        public async Task SendCommandAsync(string view, string name, JObject args, string title = null)
        {
            await _pkg.ShowViewAsync(view, title).ConfigureAwait(false);
            TaskCompletionSource<bool> tcs;
            lock (_gate)
            {
                if (_lastReady.ContainsKey(view)) tcs = null;
                else if (!_readyTcs.TryGetValue(view, out tcs)) _readyTcs[view] = tcs = new TaskCompletionSource<bool>();
            }
            if (tcs != null && await Task.WhenAny(tcs.Task, Task.Delay(15000)).ConfigureAwait(false) != tcs.Task)
                Log.Write("timeout in attesa del ready di " + view);
            var msg = new JObject { ["v"] = 1, ["id"] = Interlocked.Increment(ref _seq), ["type"] = "cmd", ["name"] = name, ["args"] = args ?? new JObject() };
            await FromViewAsync(view, msg.ToString(Newtonsoft.Json.Formatting.None)).ConfigureAwait(false);
        }

        /// <summary>Come <see cref="SendCommandAsync"/> ma senza portare in primo piano la finestra (InfoBar sul documento aperto): i dialoghi sono quelli dell'host.</summary>
        public async Task SendQuietAsync(string view, string name, JObject args)
        {
            var msg = new JObject { ["v"] = 1, ["id"] = Interlocked.Increment(ref _seq), ["type"] = "cmd", ["name"] = name, ["args"] = args ?? new JObject() };
            await FromViewAsync(view, msg.ToString(Newtonsoft.Json.Formatting.None)).ConfigureAwait(false);
        }

        public async Task<string> GetBlameAsync(string file)
        {
            var b = await _backend.GetAsync().ConfigureAwait(false);
            return await b.GetBlameAsync(file).ConfigureAwait(false) ?? "{}";
        }

        public async Task<string> GetBlameOriginAsync(string file, int line, long revision)
        {
            var b = await _backend.GetAsync().ConfigureAwait(false);
            return await b.GetBlameOriginAsync(file, line, revision).ConfigureAwait(false) ?? string.Empty;
        }

        public async Task<string> GetBlameMessageAsync(string file, long revision)
        {
            var b = await _backend.GetAsync().ConfigureAwait(false);
            return await b.GetBlameMessageAsync(file, revision).ConfigureAwait(false) ?? string.Empty;
        }

        public async Task<int[]> GetChangedBlocksAsync(string file)
        {
            var b = await _backend.GetAsync().ConfigureAwait(false);
            return await b.GetChangedBlocksAsync(file).ConfigureAwait(false) ?? new int[0];
        }

        /// <summary>Provider SCC attivato: serve il backend anche se nessuna finestra e' aperta; poi si legge lo stato dei file.</summary>
        public async Task StartSccAsync()
        {
            await SendSolutionAsync(await _backend.GetAsync().ConfigureAwait(false)).ConfigureAwait(false);
            await SccStatusChangedAsync().ConfigureAwait(false);
        }

        /// <summary>Dal backend: lo stato dei file e' cambiato (coalescenza 500 ms), si rilegge la cache e si ridisegnano i glifi.</summary>
        public async Task SccStatusChangedAsync()
        {
            var scc = _pkg.Scc;
            if (scc == null || !scc.Active || Interlocked.Exchange(ref _sccPending, 1) == 1) return;
            await Task.Delay(500).ConfigureAwait(false);
            Interlocked.Exchange(ref _sccPending, 0);
            try { scc.SetStates(await (await _backend.GetAsync().ConfigureAwait(false)).GetSccStatesAsync().ConfigureAwait(false)); }
            catch (Exception ex) { Log.Write("scc stati: " + ex.Message); }
        }

        /// <summary>Metto in pausa o riprendo il watcher debounced nel backend (es. durante build/caricamento solution).</summary>
        public async Task SetAutoRefreshPausedAsync(bool paused)
        {
            if (!_backend.IsRunning) return;
            try { await (await _backend.GetAsync().ConfigureAwait(false)).SetAutoRefreshPausedAsync(paused).ConfigureAwait(false); }
            catch (Exception ex) { Log.Write("autopause: " + ex.Message); }
        }

        /// <summary>Salvataggio di un documento in VS: notifica il backend per refresh incrementale in modalita' leggera.</summary>
        public async Task OnDocumentSavedAsync(string filePath)
        {
            if (!_backend.IsRunning || string.IsNullOrEmpty(filePath)) return;
            try { await (await _backend.GetAsync().ConfigureAwait(false)).OnDocumentSavedAsync(filePath).ConfigureAwait(false); }
            catch (Exception ex) { Log.Write("docsaved: " + ex.Message); }
        }

        internal async Task OnMergeEditorClosedAsync(string filePath, int state)
        {
            try
            {
                // Attende brevemente affinche' VS completi l'eventuale flush del file su disco alla chiusura della finestra.
                await Task.Delay(150).ConfigureAwait(false);
                await (await _backend.GetAsync().ConfigureAwait(false)).OnMergeEditorClosedAsync(filePath, state).ConfigureAwait(false);
            }
            catch (Exception ex) { Log.Write("merge closed: " + ex.Message); }
        }

        public async Task RunPathCommandAsync(string command, string[] paths)
        {
            var b = await _backend.GetAsync().ConfigureAwait(false);
            await b.RunPathCommandAsync(command, paths).ConfigureAwait(false);
        }

        private async Task OnRestartedAsync()
        {
            // il backend nuovo non ha stato: ripresentiamo "ready" di ogni vista aperta e la solution.
            try
            {
                var b = await _backend.GetAsync().ConfigureAwait(false);
                await SendSolutionAsync(b).ConfigureAwait(false);
                KeyValuePair<string, string>[] ready;
                lock (_gate) ready = _lastReady.ToArray();
                foreach (var r in ready) await b.DispatchAsync(r.Key, r.Value).ConfigureAwait(false);
                foreach (var v in Views()) await PushAsync(v, Event("backendRestarted", null)).ConfigureAwait(false);
            }
            catch (Exception ex) { Log.Write("dopo restart: " + ex.Message); }
        }

        private string[] Views() { lock (_gate) return _views.Keys.ToArray(); }

        private static string Event(string name, string text)
        {
            var o = new JObject { ["v"] = 1, ["type"] = "event", ["name"] = name };
            if (text != null) o["text"] = text;
            return o.ToString(Newtonsoft.Json.Formatting.None);
        }

        private Task BroadcastToastAsync(string text) =>
            Task.WhenAll(Views().Select(v => PushAsync(v, Event("toast", text))));

        // ---- solution / impostazioni / tema ----

        public async Task OnSolutionChangedAsync(string dir)
        {
            _solutionDir = dir;
            // Il backend parte solo quando serve (prima vista o comando): se non gira non lo avvio per questo.
            if (!_backend.IsRunning) return;
            try { await SendSolutionAsync(await _backend.GetAsync().ConfigureAwait(false)).ConfigureAwait(false); }
            catch (Exception ex) { Log.Write("solution: " + ex.Message); }
        }

        private async Task SendSolutionAsync(IBackend b)
        {
            await b.SolutionChangedAsync(_solutionDir).ConfigureAwait(false);
            await SendThemeAsync(b).ConfigureAwait(false);
        }

        private async Task SendThemeAsync(IBackend b)
        {
            string kind = null;
            await ThreadHelper.JoinableTaskFactory.SwitchToMainThreadAsync();
            kind = ThemeBridge.KindFor(_pkg.Options.WindowTheme);
            await b.ThemeChangedAsync(kind).ConfigureAwait(false);
        }

        private void NotifyBackendTheme()
        {
            if (!_backend.IsRunning) return;
            _ = Task.Run(async () => { try { await SendThemeAsync(await _backend.GetAsync().ConfigureAwait(false)).ConfigureAwait(false); } catch (Exception ex) { Log.Write("theme: " + ex.Message); } });
        }

        /// <summary>Lingua dell'interfaccia cambiata (menu Lingua o Tools > Options): aggiorna l'host e fa rileggere il backend (finestre incluse).</summary>
        public void OnLanguageChanged()
        {
            Loc.Lang = _pkg.Options.EffectiveLanguage;
            OnOptionsChanged();
        }

        private void OnOptionsChanged()
        {
            Loc.Lang = _pkg.Options.EffectiveLanguage;
            _ = Task.Run(async () =>
            {
                try
                {
                    foreach (var v in Views()) Find(v)?.RefreshTheme();
                    NotifyBackendTheme();
                    if (_backend.IsRunning) await (await _backend.GetAsync().ConfigureAwait(false)).SettingsChangedAsync().ConfigureAwait(false);
                }
                catch (Exception ex) { Log.Write("settings changed: " + ex.Message); }
            });
        }

        private void OnVsThemeChanged(ThemeChangedEventArgs e) { foreach (var v in Views()) Find(v)?.RefreshTheme(); NotifyBackendTheme(); }

        // ---- IHost (chiamato dal backend, su thread di background) ----

        public async Task PushAsync(string view, string messageJson)
        {
            if (SelfTest.Enabled) SelfTest.OnPush(this, view, messageJson);
            var h = Find(view);
            if (h == null) return; // finestra non aperta: al prossimo "ready" il backend rimanda lo stato
            await ThreadHelper.JoinableTaskFactory.SwitchToMainThreadAsync();
            h.Post(messageJson);
        }

        public async Task<int> PromptAsync(string message, string[] buttons)
        {
            await ThreadHelper.JoinableTaskFactory.SwitchToMainThreadAsync();
            return PromptDialog.Show(message, buttons ?? new[] { "OK" });
        }

        public async Task<string> PromptTextAsync(string message, string label, string defaultValue)
        {
            await ThreadHelper.JoinableTaskFactory.SwitchToMainThreadAsync();
            return PromptDialog.ShowText(message ?? "", label ?? "", defaultValue ?? "");
        }

        // Le credenziali non si loggano mai (nemmeno la lunghezza).
        public async Task<string> PickFileAsync(bool save, string title, string defaultName, string filter)
        {
            await ThreadHelper.JoinableTaskFactory.SwitchToMainThreadAsync();
            using (var d = save ? (System.Windows.Forms.FileDialog)new System.Windows.Forms.SaveFileDialog { OverwritePrompt = true } : new System.Windows.Forms.OpenFileDialog { CheckFileExists = true })
            {
                d.Title = title ?? ""; d.FileName = defaultName ?? ""; d.Filter = filter ?? "";
                return d.ShowDialog() == System.Windows.Forms.DialogResult.OK ? d.FileName : null;
            }
        }

        public async Task<string> PickFolderAsync(string title, string startDir)
        {
            await ThreadHelper.JoinableTaskFactory.SwitchToMainThreadAsync();
            using (var d = new System.Windows.Forms.FolderBrowserDialog { Description = title ?? "", ShowNewFolderButton = false })
            {
                if (!string.IsNullOrEmpty(startDir) && System.IO.Directory.Exists(startDir)) d.SelectedPath = startDir;
                return d.ShowDialog() == System.Windows.Forms.DialogResult.OK ? d.SelectedPath : null;
            }
        }

        public async Task<string[]> PromptCredentialsAsync(string detail, string defaultUser)
        {
            await ThreadHelper.JoinableTaskFactory.SwitchToMainThreadAsync();
            return PromptDialog.ShowCredentials(detail ?? "", defaultUser ?? "");
        }

        public async Task<Dictionary<string, string>> GetSettingsAsync()
        {
            await ThreadHelper.JoinableTaskFactory.SwitchToMainThreadAsync();
            return _pkg.Options.ToDictionary();
        }

        public async Task SetSettingAsync(string key, string value)
        {
            await ThreadHelper.JoinableTaskFactory.SwitchToMainThreadAsync();
            var o = _pkg.Options;
            if (!o.TrySet(key, value ?? "")) { Log.Write("setting sconosciuto: " + key); return; }
            o.SaveSettingsToStorage();
            _pkg.Unified?.Write(key, value ?? "");
            if (key == "windowTheme" || key == "logTheme") { foreach (var v in Views()) Find(v)?.RefreshTheme(); NotifyBackendTheme(); }
        }

        public async Task<long> GetMainWindowHandleAsync()
        {
            await ThreadHelper.JoinableTaskFactory.SwitchToMainThreadAsync();
            return System.Diagnostics.Process.GetCurrentProcess().MainWindowHandle.ToInt64();
        }

        public async Task OpenSettingsAsync()
        {
            await ThreadHelper.JoinableTaskFactory.SwitchToMainThreadAsync();
            // Tools > Options (pagina moderna di VS 2026: le opzioni di SVNAssist sono sotto "SVNAssist").
            if (await _pkg.GetServiceAsync(typeof(Microsoft.VisualStudio.Shell.Interop.SVsUIShell)) is Microsoft.VisualStudio.Shell.Interop.IVsUIShell shell)
            {
                var cmd = Microsoft.VisualStudio.VSConstants.GUID_VSStandardCommandSet97;
                object arg = null;
                shell.PostExecCommand(ref cmd, (uint)Microsoft.VisualStudio.VSConstants.VSStd97CmdID.ToolsOptions, 0, ref arg);
            }
        }

        public Task OpenUrlAsync(string url)
        {
            if (!Uri.TryCreate(url, UriKind.Absolute, out var u) || u.Scheme != Uri.UriSchemeHttps)
                throw new ArgumentException(Loc.T("Solo URL https."));
            Process.Start(new ProcessStartInfo(u.AbsoluteUri) { UseShellExecute = true });
            return Task.CompletedTask;
        }

        public async Task OpenDiffAsync(string leftPath, string rightPath, string leftLabel, string rightLabel, string caption)
        {
            await ThreadHelper.JoinableTaskFactory.SwitchToMainThreadAsync();
            var svc = await _pkg.GetServiceAsync(typeof(SVsDifferenceService)) as IVsDifferenceService;
            if (svc == null) throw new InvalidOperationException(Loc.T("IVsDifferenceService non disponibile."));
            uint flags = (uint)__VSDIFFSERVICEOPTIONS.VSDIFFOPT_DetectBinaryFiles;
            if (IsUnderTemp(leftPath)) flags |= (uint)__VSDIFFSERVICEOPTIONS.VSDIFFOPT_LeftFileIsTemporary;
            if (IsUnderTemp(rightPath)) flags |= (uint)__VSDIFFSERVICEOPTIONS.VSDIFFOPT_RightFileIsTemporary;
            svc.OpenComparisonWindow2(leftPath, rightPath, caption, caption, leftLabel, rightLabel, caption, null, flags);
        }

        private static bool IsUnderTemp(string path)
        {
            if (string.IsNullOrEmpty(path)) return false;
            try
            {
                var tmp = Path.GetFullPath(Path.GetTempPath()).TrimEnd('\\', '/') + Path.DirectorySeparatorChar;
                return Path.GetFullPath(path).StartsWith(tmp, StringComparison.OrdinalIgnoreCase);
            }
            catch { return false; }
        }

        public async Task<bool> OpenMergeAsync(string leftPath, string rightPath, string basePath, string resultPath, string leftLabel, string rightLabel, string baseLabel, string resultLabel)
        {
            await ThreadHelper.JoinableTaskFactory.SwitchToMainThreadAsync();
            try
            {
                var svc = await _pkg.GetServiceAsync(typeof(SVsFileMergeService)) as IVsFileMergeService;
                if (svc == null) return false;
                var frame = svc.OpenAndRegisterMergeWindow(
                    leftPath, rightPath, basePath, resultPath,
                    leftLabel, rightLabel, baseLabel, resultLabel,
                    leftLabel, rightLabel, baseLabel, resultLabel,
                    Ids.PackageGuid, leftPath, rightPath, out int cookie);
                if (frame == null) return false;

                if (frame is IVsWindowFrame2 f2)
                {
                    var monitor = new MergeFrameMonitor(this, svc, f2, cookie, resultPath);
                    lock (_gate) _mergeMonitors.Add(monitor);
                    if (f2.Advise(monitor, out var notifyCookie) == VSConstants.S_OK)
                        monitor.NotifyCookie = notifyCookie;
                }
                frame.Show();
                return true;
            }
            catch (Exception ex)
            {
                Log.Write("OpenMergeAsync fallback: " + ex.Message);
                return false;
            }
        }

        private sealed class MergeFrameMonitor : IVsWindowFrameNotify, IVsWindowFrameNotify3
        {
            private readonly HostService _host;
            private readonly IVsFileMergeService _svc;
            private readonly IVsWindowFrame2 _frame;
            private readonly int _cookie;
            private readonly string _resultPath;
            private int _closed;
            public uint NotifyCookie;

            public MergeFrameMonitor(HostService host, IVsFileMergeService svc, IVsWindowFrame2 frame, int cookie, string resultPath)
            {
                _host = host; _svc = svc; _frame = frame; _cookie = cookie; _resultPath = resultPath;
            }

            public void Detach()
            {
                if (Interlocked.Exchange(ref _closed, 1) != 0) return;
                try { if (NotifyCookie != 0) _frame.Unadvise(NotifyCookie); } catch { }
                try { _svc.UnregisterMergeWindow(_cookie); } catch { }
            }

            public int OnShow(int fShow) => VSConstants.S_OK;
            public int OnMove() => VSConstants.S_OK;
            public int OnSize() => VSConstants.S_OK;
            public int OnDockableChange(int fDockable) => VSConstants.S_OK;
            public int OnMove(int x, int y, int w, int h) => VSConstants.S_OK;
            public int OnSize(int x, int y, int w, int h) => VSConstants.S_OK;
            public int OnDockableChange(int fDockable, int x, int y, int w, int h) => VSConstants.S_OK;

            public int OnClose(ref uint pgrfSaveOptions)
            {
                if (Interlocked.Exchange(ref _closed, 1) != 0) return VSConstants.S_OK;
                int state = 0;
                try { _svc.QueryMergeWindowState(_cookie, out state, out _); } catch (Exception ex) { Log.Write("QueryMergeWindowState: " + ex.Message); }
                try { if (NotifyCookie != 0) _frame.Unadvise(NotifyCookie); } catch { }
                try { _svc.UnregisterMergeWindow(_cookie); } catch { }
                lock (_host._gate) _host._mergeMonitors.Remove(this);
                _ = _host.OnMergeEditorClosedAsync(_resultPath, state);
                return VSConstants.S_OK;
            }
        }

        public async Task OpenFileAsync(string path)
        {
            await ThreadHelper.JoinableTaskFactory.SwitchToMainThreadAsync();
            if (!File.Exists(path)) throw new FileNotFoundException(path);
            VsShellUtilities.OpenDocument(_pkg, path);
        }

        private static string LogTitle(string path)
        {
            var leaf = string.IsNullOrEmpty(path) ? null : Path.GetFileName(path.TrimEnd('\\', '/'));
            return Loc.T("Log: {0}", string.IsNullOrEmpty(leaf) ? path : leaf);
        }

        public async Task ShowLogAsync(string path)
        {
            // Apre il documento Log e fa caricare il percorso (logLoad) come se l'avesse chiesto la UI.
            await SendCommandAsync("log", "logLoad", new JObject { ["path"] = path }, LogTitle(path)).ConfigureAwait(false);
        }

        public Task ShowLogWindowAsync(string title) => _pkg.ShowViewAsync("log", title);

        public Task ShowChangesWindowAsync() => _pkg.ShowViewAsync("changes");

        public async Task OnIdeActiveAsync(bool active)
        {
            if (!_backend.IsRunning) return;
            try { await (await _backend.GetAsync().ConfigureAwait(false)).IdeActiveChangedAsync(active).ConfigureAwait(false); }
            catch (Exception ex) { Log.Write("ide attivo: " + ex.Message); }
        }

        public async Task<bool> ApplyDocumentTextAsync(string path, string text)
        {
            await ThreadHelper.JoinableTaskFactory.SwitchToMainThreadAsync();
            try
            {
                if (!VsShellUtilities.IsDocumentOpen(_pkg, path, Guid.Empty, out _, out _, out var frame)) return false;
                var tv = VsShellUtilities.GetTextView(frame);
                if (tv == null || tv.GetBuffer(out var vsBuf) != VSConstants.S_OK || vsBuf == null) return false;
                if (!(await _pkg.GetServiceAsync(typeof(Microsoft.VisualStudio.ComponentModelHost.SComponentModel)) is Microsoft.VisualStudio.ComponentModelHost.IComponentModel cm)) return false;
                var buf = cm.GetService<Microsoft.VisualStudio.Editor.IVsEditorAdaptersFactoryService>()?.GetDocumentBuffer(vsBuf);
                if (buf == null) return false;
                var old = buf.CurrentSnapshot.GetText();
                if (old != text)
                {
                    // un'unica Replace sul tratto che cambia (prefisso e suffisso comuni restano): una sola voce di undo, cursore e scorrimento al loro posto
                    int pre = 0, max = Math.Min(old.Length, text.Length);
                    while (pre < max && old[pre] == text[pre]) pre++;
                    int suf = 0;
                    while (suf < max - pre && old[old.Length - 1 - suf] == text[text.Length - 1 - suf]) suf++;
                    using (var edit = buf.CreateEdit())
                    {
                        edit.Replace(pre, old.Length - pre - suf, text.Substring(pre, text.Length - pre - suf));
                        edit.Apply();
                    }
                }
                if (vsBuf is IVsPersistDocData pd)
                    pd.SaveDocData(VSSAVEFLAGS.VSSAVE_SilentSave, out _, out _);
                return true;
            }
            catch (Exception ex) { Log.Write("ApplyDocumentText: " + ex.Message); return false; }
        }

        public async Task ShowFolderDiffAsync(string path)
        {
            await SendCommandAsync("log", "logFolder", new JObject { ["path"] = path }, LogTitle(path)).ConfigureAwait(false);
        }

        public Task RunInTerminalAsync(string command, string workingDir)
        {
            // La riga e' in sintassi PowerShell (ConsoleLauncher.ShellCommand: `& "percorso"`, `irm ... | iex`): in cmd /k un "&" iniziale e' un errore e la finestra si chiude.
            var psi = new ProcessStartInfo("powershell.exe", "-NoExit -Command \"" + command.Replace("\"", "\\\"") + "\"") { UseShellExecute = true };
            if (!string.IsNullOrEmpty(workingDir) && Directory.Exists(workingDir)) psi.WorkingDirectory = workingDir;
            Process.Start(psi);
            return Task.CompletedTask;
        }

        public void Dispose()
        {
            SvnAssistOptions.Changed -= OnOptionsChanged;
            VSColorTheme.ThemeChanged -= OnVsThemeChanged;
            MergeFrameMonitor[] monitors;
            lock (_gate) { monitors = _mergeMonitors.ToArray(); _mergeMonitors.Clear(); }
            foreach (var m in monitors) m.Detach();
            _backend.Dispose();
        }
    }
}
