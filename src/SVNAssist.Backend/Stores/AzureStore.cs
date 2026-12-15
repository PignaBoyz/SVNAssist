using SVNAssist.Services;

namespace SVNAssist.Stores;

/// <summary>Un controllo della procedura guidata: Ok null = da fare / in corso.</summary>
internal sealed record AzCheckDto(string Id, string Label, bool? Ok, string Detail, AzFixDto? Fix = null);

/// <summary>
/// Come sistemare un controllo fallito. Action: install | login (console), signin (accesso Windows), patpage (pagina dei token)
/// o vuoto se l'utente da solo non puo' (Text dice a chi chiedere cosa). Command: comando PowerShell da eseguire o copiare.
/// </summary>
internal sealed record AzFixDto(string Text, string Action, string Command);

/// <summary>Work item per la UI (chip nel commit, tendina, badge del Log).</summary>
internal sealed record AzItemDto(int Id, string Type, string Title, string State, string Url);

/// <summary>
/// Una voce di "Stato dopo il commit": <c>Via</c> = stati intermedi per rispettare le regole del processo; <c>Ok</c> = il primo
/// passaggio e' permesso (verificato con validateOnly); altrimenti <c>Note</c> dice perche' (es. campo obbligatorio).
/// </summary>
internal sealed record AzStateDto(string Name, IReadOnlyList<string> Via, bool Ok, string Note);

/// <summary>Procedura guidata "Collega Azure DevOps".</summary>
/// <param name="Auth">pat | cli | sso (vedi <see cref="AzureSettings"/>).</param>
internal sealed record AzWizardDto(string Org, string Project, bool HasPat, bool Busy, IReadOnlyList<AzCheckDto> Checks, bool CanEnable,
    bool Enabled, bool LinkOnCommit, bool Comment, string Auth, string ClientId, string Tenant, string Feedback,
    IReadOnlyList<string> Orgs, IReadOnlyList<string> Projects, string Who);

/// <summary>
/// Stato Azure nello snapshot di Changes: <c>Ready</c> = integrazione attiva e configurata (senza, la UI non mostra nulla di Azure
/// tranne la voce di menu per configurarla). <c>Linked</c> = work item del messaggio di commit; <c>Suggest</c> = tendina dopo #;
/// <c>States</c>/<c>TargetState</c> = "Stato dopo il commit" (vuoto = invariato).
/// </summary>
internal sealed record AzureDto(bool Ready, bool Busy, string Error, IReadOnlyList<AzItemDto> Linked,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] IReadOnlyList<AzItemDto>? Suggest,
    IReadOnlyList<AzStateDto> States, string TargetState,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] AzWizardDto? Wizard,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] AzBranchDto? Branch = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] AzPickDto? Pick = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] AzMergeCloseDto? MergeClose = null,
    bool LinkRev = false, bool Comment = false);

/// <summary>
/// Collegamento del ramo della working copy (vedi <see cref="BranchLinks"/>). Role: none | workitem | release.
/// Closed = il work item e' gia' consegnato o chiuso (categoria Resolved/Completed); Pending = il file e' cambiato e entra nel prossimo commit.
/// </summary>
internal sealed record AzBranchDto(string Path, string Role, AzItemDto? Item, bool Closed, bool Pending);

/// <summary>Dialogo "Collega il ramo": i miei work item aperti tra cui scegliere.</summary>
internal sealed record AzPickDto(bool Busy, IReadOnlyList<AzItemDto> Mine, string Error);

/// <summary>Rientro completo di un ramo collegato nel ramo da cui e' nato (o in un ramo di rilascio): proposta di chiusura.</summary>
internal sealed record AzMergeCloseDto(AzItemDto Item, string From, string Into);

/// <summary>
/// Integrazione facoltativa con Azure DevOps (protocollo: comandi <c>az*</c> di Changes; badge nel Log).
/// Spenta finche' l'utente non la configura con la procedura guidata: allora nessuna chiamata parte.
/// Il messaggio di commit resta testo leggibile ("Bug 81018 - titolo" + link, <see cref="WorkItemText"/>); dopo il commit
/// si cambia lo stato (se scelto), poi si scrivono link alla revisione e commento (spuntati da soli se il work item risulta consegnato o chiuso). I fallimenti verso Azure non bloccano mai il commit.
/// </summary>
internal sealed class AzureStore
{
    private readonly ISvnAssistSettings _settings;
    private readonly AzureDevOpsClient _client;
    private readonly IAzureTokens _tokens;
    private string _wizFeedback = string.Empty;
    private IReadOnlyList<string> _orgs = [], _projects = [];
    private string _who = string.Empty;
    private readonly Func<DateTime> _now;
    private readonly object _lock = new();
    private readonly Dictionary<int, (WorkItemInfo Item, DateTime At)> _cache = new();
    private static readonly TimeSpan CacheAge = TimeSpan.FromMinutes(3);
    private readonly Dictionary<int, DateTime> _notFound = new();   // id chiesti e non trovati: non si richiedono a ogni tasto
    private static readonly TimeSpan FailureAge = TimeSpan.FromSeconds(60);
    private (Task<IReadOnlyList<WorkItemInfo>> Task, DateTime At)? _mine;   // anche in corso o fallita: una richiesta sola
    private int _commits;                // commit fatti: una ricerca partita prima non tocca il messaggio nuovo

    private bool _busy;
    private string _error = string.Empty;
    private IReadOnlyList<AzItemDto>? _suggest;
    private int _suggestGen;
    private IReadOnlyList<AzStateDto> _states = [];
    private readonly Dictionary<string, IReadOnlyList<WorkItemState>> _typeStates = new(StringComparer.OrdinalIgnoreCase);
    private string _targetState = string.Empty;
    private int _statesId;               // il work item di _states e _targetState: lo stato scelto vale solo per lui
    private IReadOnlyList<int> _linkedIds = [];
    private bool _ready;

    private BranchLink? _branch;
    private bool _branchPending, _branchClosed;
    private bool _pickOpen, _pickBusy;
    private string _pickError = string.Empty;
    private (int Id, string From, string Into)? _mergeClose;

    private bool _wizOpen, _wizBusy, _autoWizard;
    private bool _userDisabled;          // l'utente ha spento l'integrazione nella procedura: la verifica non la riaccende
    private IReadOnlyList<AzCheckDto> _checks = [];
    private AzureSettings _wizSettings = AzureSettings.Off;
    private bool? _linkRev, _comment;    // scelta a mano per il prossimo commit (null = automatico: stato consegnato o chiuso)

    public AzureStore(ISvnAssistSettings settings, HttpClient http, IAzureTokens? tokens = null, Func<DateTime>? now = null)
    {
        _settings = settings;
        _tokens = tokens ?? new PatTokens();
        _client = new AzureDevOpsClient(http, _tokens);
        _now = now ?? (() => DateTime.UtcNow);
    }

    public event Action? Changed;

    private void Notify() => Changed?.Invoke();

    internal Task<AzureSettings> SettingsAsync(CancellationToken ct) => _settings.GetAzureAsync(ct);

    /// <summary>Rilegge le impostazioni (avvio, Opzioni cambiate): decide se la UI mostra Azure.</summary>
    internal async Task RefreshReadyAsync(CancellationToken ct)
    {
        var s = await SettingsAsync(ct);
        // "Integrazione attiva" spuntata in Tools > Options ma non ancora configurata: apre da sola la procedura guidata (una volta).
        bool openWizard;
        lock (_lock)
        {
            openWizard = s.Enabled && !s.Ready && !_wizOpen && !_autoWizard;
            if (openWizard) _autoWizard = true;
            if (!s.Enabled) _autoWizard = false;
        }

        if (openWizard)
            _ = Task.Run(() => OpenWizardAsync(CancellationToken.None), CancellationToken.None);

        lock (_lock)
        {
            if (_ready == s.Ready)
                return;
            _ready = s.Ready;
            if (!_ready) { _suggest = null; _states = []; _targetState = string.Empty; _error = string.Empty; }
        }

        Notify();
    }

    internal AzureDto GetSnapshot()
    {
        lock (_lock)
        {
            var linked = _linkedIds.Select(id => _cache.TryGetValue(id, out var c) ? Dto(c.Item) : new AzItemDto(id, string.Empty, string.Empty, string.Empty, string.Empty)).ToList();
            var wiz = _wizOpen
                ? new AzWizardDto(_wizSettings.Org, _wizSettings.Project, _wizSettings.Pat.Length > 0, _wizBusy, _checks,
                    _checks.Count > 0 && _checks.Where(c => c.Id != "write").All(c => c.Ok == true), _wizSettings.Enabled, _wizSettings.LinkOnCommit, _wizSettings.Comment,
                    _wizSettings.Auth, _wizSettings.ClientId, _wizSettings.Tenant, _wizFeedback,
                    _orgs, _projects, _who)
                : null;
            AzBranchDto? branch = null;
            if (_ready && _branch is { } b)
                branch = new AzBranchDto(b.Path, b.Role switch { BranchRole.WorkItem => "workitem", BranchRole.Release => "release", _ => "none" },
                    b.Role == BranchRole.WorkItem ? (_cache.TryGetValue(b.WorkItem, out var bc) ? Dto(bc.Item) : new AzItemDto(b.WorkItem, string.Empty, string.Empty, string.Empty, string.Empty)) : null,
                    _branchClosed, _branchPending);
            var pick = _ready && _pickOpen
                ? new AzPickDto(_pickBusy, (_mine is { Task.IsCompletedSuccessfully: true } m ? m.Task.Result : []).Select(Dto).ToList(), _pickError)
                : null;
            var close = _ready && _mergeClose is { } mc && _cache.TryGetValue(mc.Id, out var cc) ? new AzMergeCloseDto(Dto(cc.Item), mc.From, mc.Into) : null;
            var auto = AutoWrite();
            return new AzureDto(_ready, _busy, _error, linked, _suggest, _states, _targetState, wiz, branch, pick, close, _linkRev ?? auto, _comment ?? auto);
        }
    }

    /// <summary>
    /// Le caselle Link e Commento partono spuntate se almeno un work item del messaggio, dopo il commit, e' consegnato o chiuso
    /// (categoria Resolved o Completed, letta da Azure: nessun nome di stato scritto qui). Se non si sa, spente. Solo dentro <c>lock (_lock)</c>.
    /// </summary>
    private bool AutoWrite() => _linkedIds.Any(id =>
        _cache.TryGetValue(id, out var c) && _typeStates.TryGetValue(c.Item.Type, out var states)
        && IsDelivered(states, id == _statesId && _targetState.Length > 0 ? _targetState : c.Item.State));

    private static bool IsDelivered(IReadOnlyList<WorkItemState> states, string state)
        => states.FirstOrDefault(x => string.Equals(x.Name, state, StringComparison.OrdinalIgnoreCase))?.Category is "Resolved" or "Completed";

    private static AzItemDto Dto(WorkItemInfo w) => new(w.Id, w.Type, w.Title, w.State, w.Url);

    // ── Commit ──────────────────────────────────────────────────────

    /// <summary>Il messaggio di commit e' cambiato: aggiorna i work item collegati (dalle intestazioni in cima) e la tendina dopo #.</summary>
    internal async Task OnMessageChangedAsync(string message, CancellationToken ct)
    {
        var ids = WorkItemText.LinkedIds(message);
        bool changed;
        lock (_lock)
        {
            changed = !ids.SequenceEqual(_linkedIds);
            _linkedIds = ids;
            if (!ids.Contains(_statesId)) { _states = []; _targetState = string.Empty; }
        }

        if (changed)
            Notify();
        if (!_ready)
            return;
        if (WorkItemText.HashQuery(message) is { } q)
            await SuggestAsync(q.Query, ct);
        else
        {
            bool open;
            lock (_lock) { open = _suggest is not null; DropSuggest(); }
            if (open)
                Notify();
        }

        if (changed && ids.Count > 0)
            await EnsureCachedAsync(ids, ct);
    }

    private async Task EnsureCachedAsync(IReadOnlyList<int> ids, CancellationToken ct)
    {
        try
        {
            var items = await GetItemsAsync(ids, ct);
            bool need;
            lock (_lock) need = items.Count > 0 && !ids.Contains(_statesId);
            if (need)
                await LoadStatesAsync(items[0], ct); // messaggio con intestazione gia' dentro (Recent, messaggio conservato): niente Cerca, ma la tendina serve
            if (items.Count > 1)
            {
                var s = await SettingsAsync(ct);
                foreach (var type in items.Select(i => i.Type).Distinct())
                    await TypeStatesAsync(s, type, ct);   // servono per le caselle Link e Commento
            }
            Notify();
        }
        catch (AzureDevOpsException ex)
        {
            SetError(ex.Message);
        }
    }

    /// <summary>Work item con cache di qualche minuto: una chiamata per tutti quelli che mancano.</summary>
    internal async Task<IReadOnlyList<WorkItemInfo>> GetItemsAsync(IReadOnlyCollection<int> ids, CancellationToken ct)
    {
        var now = _now();
        List<int> missing;
        lock (_lock)
            missing = ids.Where(i => (!_cache.TryGetValue(i, out var c) || now - c.At > CacheAge)
                && !(_notFound.TryGetValue(i, out var at) && now - at <= CacheAge)).Distinct().ToList();
        if (missing.Count > 0)
        {
            var s = await SettingsAsync(ct);
            if (!s.Ready)
                return [];
            var fetched = await _client.GetAsync(s, missing, ct);
            lock (_lock)
            {
                foreach (var i in missing) { _cache.Remove(i); _notFound[i] = now; }
                foreach (var w in fetched) { _cache[w.Id] = (w, now); _notFound.Remove(w.Id); }
            }
        }

        lock (_lock)
            return ids.Where(_cache.ContainsKey).Select(i => _cache[i].Item).ToList();
    }

    /// <summary>
    /// Tendina dopo #: i miei work item aperti che iniziano con le cifre scritte (o le contengono nel titolo), piu' il numero esatto
    /// se e' lungo almeno 4 cifre e non e' tra i miei.
    /// </summary>
    internal async Task SuggestAsync(string query, CancellationToken ct)
    {
        int gen;
        lock (_lock) gen = ++_suggestGen;
        try
        {
            var s = await SettingsAsync(ct);
            if (!s.Ready) return;
            var mine = await MineCachedAsync(ct);

            // l'inizio del numero oppure le parole scritte nel titolo (cosi' si trova il work item anche senza ricordare il numero)
            var words = query.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            var list = mine.Where(w => query.Length == 0
                || w.Id.ToString(System.Globalization.CultureInfo.InvariantCulture).StartsWith(query, StringComparison.Ordinal)
                || words.All(x => w.Title.Contains(x, StringComparison.OrdinalIgnoreCase))).Take(8).ToList();
            if (query.Length >= 4 && int.TryParse(query, out var exact) && list.All(w => w.Id != exact))
                list.InsertRange(0, await GetItemsAsync([exact], ct));
            lock (_lock)
            {
                if (gen != _suggestGen) return; // nel frattempo l'utente ha scritto altro
                _suggest = list.Select(Dto).ToList();
                _error = string.Empty;
            }
        }
        catch (AzureDevOpsException ex)
        {
            SetError(ex.Message);
            return;
        }

        Notify();
    }

    /// <summary>
    /// Casella "Work item" (Cerca) o scelta nella tendina: legge il work item e restituisce il messaggio con la sua intestazione
    /// (togliendo l'eventuale "#cifre" in fondo); null se non trovato (errore nello stato) o se intanto c'e' stato un commit.
    /// </summary>
    /// <param name="current">Il messaggio com'e' a ricerca finita (si e' potuto scrivere intanto); senza, vale <paramref name="message"/>.</param>
    internal async Task<string?> LinkAsync(int id, string message, CancellationToken ct, Func<string>? current = null)
    {
        int commits;
        lock (_lock) { commits = _commits; _busy = true; _error = string.Empty; _notFound.Remove(id); }
        Notify();
        try
        {
            var item = (await GetItemsAsync([id], ct)).FirstOrDefault();
            if (item is null)
            {
                SetError(Loc.T("Work item {0} non trovato nel progetto.", id));
                return null;
            }

            await LoadStatesAsync(item, ct);
            lock (_lock)
            {
                if (commits != _commits) { _states = []; _targetState = string.Empty; return null; }
                DropSuggest();
            }

            return WithItem(current?.Invoke() ?? message, item);
        }
        catch (AzureDevOpsException ex)
        {
            SetError(ex.Message);
            return null;
        }
        finally
        {
            lock (_lock) _busy = false;
            Notify();
        }
    }

    private static string WithItem(string message, WorkItemInfo item)
        => WorkItemText.WithHeader(WorkItemText.HashQuery(message) is { } q ? message[..q.Start].TrimEnd() : message, item);

    /// <summary>Chiude la tendina; le ricerche ancora in corso non la riaprono. Solo dentro <c>lock (_lock)</c>.</summary>
    private void DropSuggest()
    {
        _suggest = null;
        _suggestGen++;
    }

    /// <summary>La prossima lettura del work item torna al server (stato fresco), tenendo intanto il dato per la UI.</summary>
    private void Expire(int id)
    {
        lock (_lock)
        {
            _notFound.Remove(id);
            if (_cache.TryGetValue(id, out var c))
                _cache[id] = (c.Item, DateTime.MinValue);
        }
    }

    /// <summary>Azione esplicita sull'accesso (procedura guidata, az login): token ed errori ricordati non valgono piu'.</summary>
    private void ForgetAccess()
    {
        _tokens.Invalidate();
        lock (_lock) { _notFound.Clear(); _mine = null; }
    }

    private async Task<IReadOnlyList<WorkItemState>> TypeStatesAsync(AzureSettings s, string type, CancellationToken ct)
    {
        lock (_lock)
            if (_typeStates.TryGetValue(type, out var cached))
                return cached;
        var states = await _client.StatesAsync(s, type, ct);
        lock (_lock)
            _typeStates[type] = states;
        return states;
    }

    /// <summary>
    /// Stati proposti per il work item appena collegato: per ognuno la strada (stati intermedi) e se il primo passaggio e' permesso,
    /// provato "a vuoto" con validateOnly. Cosi' una regola del processo si vede prima del commit, non dopo.
    /// </summary>
    private async Task LoadStatesAsync(WorkItemInfo item, CancellationToken ct)
    {
        var s = await SettingsAsync(ct);
        var states = await TypeStatesAsync(s, item.Type, ct);
        BackendLog.Info($"Azure: work item {item.Id} tipo '{item.Type}' stato '{item.State}': {states.Count} stati del tipo ({string.Join(", ", states.Select(x => x.Name))})");
        var options = new List<AzStateDto>();
        foreach (var st in states.Where(x => !string.Equals(x.Name, item.State, StringComparison.OrdinalIgnoreCase)))
        {
            var steps = StatePath.Steps(states, item.State, st.Name);
            var why = await _client.ValidateStateAsync(s, item.Id, steps[0], ct);
            options.Add(new AzStateDto(st.Name, steps.Take(steps.Count - 1).ToList(), why is null, why is null ? string.Empty : Loc.T("{0} non permesso adesso: {1}", steps[0], why)));
        }

        lock (_lock)
        {
            if (_statesId != item.Id || !options.Any(o => o.Name == _targetState && o.Ok))
                _targetState = string.Empty;
            _statesId = item.Id;
            _states = options;
        }

        BackendLog.Info($"Azure: work item {item.Id}: {options.Count} stati proposti, {options.Count(o => o.Ok)} permessi");
    }

    /// <summary>Casella "Link" per il prossimo commit.</summary>
    internal void SetLinkRev(bool on)
    {
        lock (_lock) _linkRev = on;
        Notify();
    }

    /// <summary>Casella "Commento" per il prossimo commit.</summary>
    internal void SetComment(bool on)
    {
        lock (_lock) _comment = on;
        Notify();
    }

    /// <summary>Le scelte a mano per il commit appena fatto (null = automatico); si azzerano.</summary>
    internal (bool? Link, bool? Comment) TakeWriteChoices()
    {
        lock (_lock)
        {
            var v = (_linkRev, _comment);
            _linkRev = _comment = null;
            return v;
        }
    }

    internal void SetTargetState(string state)
    {
        lock (_lock)
            _targetState = state.Length == 0 || _states.Any(x => x.Name == state && x.Ok) ? state : _targetState;
        Notify();
    }

    /// <summary>Porta il work item allo stato passando per gli intermedi; si ferma al primo passaggio rifiutato. null = fatto, altrimenti il motivo.</summary>
    private async Task<string?> MoveToStateAsync(AzureSettings s, int id, string target, CancellationToken ct)
    {
        var item = (await _client.GetAsync(s, [id], ct)).FirstOrDefault();
        if (item is null)
            return Loc.T("work item non trovato");
        var states = await TypeStatesAsync(s, item.Type, ct);
        var at = item.State;
        foreach (var step in StatePath.Steps(states, item.State, target))
        {
            try
            {
                await _client.SetStateAsync(s, id, step, ct);
                at = step;
            }
            catch (AzureDevOpsException ex)
            {
                return Loc.T("fermo su {0}, passaggio a {1} rifiutato: {2}", at, step, ex.Message);
            }
        }

        lock (_lock) _cache.Remove(id); // lo stato e' cambiato: il prossimo badge lo rilegge
        return null;
    }

    /// <summary>"Applica ora": porta il work item scelto allo stato scelto senza commit (working copy pulita). null = niente da fare, altrimenti l'esito.</summary>
    internal async Task<string?> ApplyStateNowAsync(CancellationToken ct)
    {
        int id;
        string target;
        lock (_lock) { id = _statesId; target = _targetState; }
        if (id == 0 || target.Length == 0)
            return null;
        var s = await SettingsAsync(ct);
        if (!s.Ready)
            return null;
        string? stuck;
        try { stuck = await MoveToStateAsync(s, id, target, ct); }
        catch (AzureDevOpsException ex) { stuck = ex.Message; }
        lock (_lock) { _targetState = string.Empty; _states = []; _statesId = 0; }
        Expire(id);
        _ = EnsureCachedAsync([id], ct);
        Notify();
        return stuck is null ? Loc.T("Azure DevOps aggiornato: #{0} è ora {1}.", id, target) : Loc.T("Problemi con Azure DevOps: {0}", $"#{id}: {stuck}");
    }

    internal void CloseSuggest()
    {
        lock (_lock) DropSuggest();
        Notify();
    }

    private void SetError(string message)
    {
        lock (_lock) { _error = message; _busy = false; }
        Notify();
    }

    /// <summary>
    /// Dopo un commit riuscito, per ogni work item delle intestazioni (un merge non tocca quelli citati nei messaggi che porta):
    /// prima lo stato scelto (solo al work item per cui e' stato scelto); se riesce, link alla revisione e commento. Senza una scelta a mano
    /// si scrivono solo se il work item risulta consegnato o chiuso. Entrambi sostituiscono quelli precedenti.
    /// Restituisce un riepilogo (null se non c'era nulla da fare); gli errori finiscono nel riepilogo, il commit resta valido.
    /// </summary>
    internal async Task<string?> AfterCommitAsync(CommitInfo c, CancellationToken ct)
    {
        var s = await SettingsAsync(ct);
        if (!s.Ready)
            return null;
        var ids = WorkItemText.LinkedIds(c.Message);
        var done = new List<string>();
        var errors = new List<string>();
        var summary = WorkItemText.Summary(c.Message);
        var where = c.Origin.Length > 0 ? Loc.T("su {0} (da {1})", c.Branch, c.Origin) : Loc.T("su {0}", c.Branch);
        foreach (var id in ids)
        {
            var target = id == c.TargetId ? c.TargetState : string.Empty;
            if (target.Length == 0 && c.LinkRev == false && c.Comment == false)
                continue; // niente da fare su questo work item: non si dice "aggiornato"
            try
            {
                if (target.Length > 0 && await MoveToStateAsync(s, id, target, ct) is { } stuck)
                {
                    errors.Add($"#{id}: {stuck}");
                    continue; // lo stato non e' cambiato: niente link ne' commento
                }

                var item = c.LinkRev == false && c.Comment == false ? null : (await _client.GetAsync(s, [id], ct)).FirstOrDefault();
                var auto = item is not null && (c.LinkRev is null || c.Comment is null)
                    && IsDelivered(await TypeStatesAsync(s, item.Type, ct), target.Length > 0 ? target : item.State);
                var link = c.LinkRev ?? auto;
                var comment = (c.Comment ?? auto) && item is not null;
                if (!link && !comment && target.Length == 0)
                    continue;
                if (link)
                    await _client.AddLinkAsync(s, id, c.RevisionUrl, $"SVN r{c.Revision} {where} · {c.Author}" + (summary.Length > 0 ? " · " + summary : ""), ct, c.RepositoryRoot);
                if (comment)
                {
                    // Prima il nuovo, poi via i vecchi: se qualcosa fallisce ne resta almeno uno.
                    var old = await _client.OurCommentsAsync(s, id, ct);
                    await _client.AddCommentAsync(s, id, ResolutionComment(item!.Type, c.Revision, c.Branch), ct);
                    foreach (var commentId in old)
                        await _client.DeleteCommentAsync(s, id, commentId, ct);
                }

                done.Add("#" + id);
            }
            catch (AzureDevOpsException ex)
            {
                errors.Add($"#{id}: {ex.Message}");
            }
        }

        if (done.Count == 0 && errors.Count == 0)
            return null;
        var text = done.Count > 0 ? Loc.T("Azure DevOps aggiornato: {0}.", string.Join(", ", done)) : string.Empty;
        if (errors.Count > 0)
            text = (text + " " + Loc.T("Problemi con Azure DevOps: {0}", string.Join("; ", errors))).Trim();
        return text;
    }

    /// <summary>Il commento nella Discussion: sempre in italiano (lo legge il team), senza link ne' messaggio di commit.</summary>
    internal static string ResolutionComment(string type, long revision, string branch)
    {
        var feminine = type.EndsWith('a') || type is "Feature" or "User Story";
        var name = branch.TrimEnd('/').Split('/').Last();
        return $"{type} {(feminine ? "risolta" : "risolto")} dalla revisione r{revision} del ramo {name}.";
    }

    /// <summary>Dati del commit per i link in Azure.</summary>
    /// <param name="RevisionUrl">URL https del ramo alla revisione (<c>...?p=N</c>): nel browser mostra la cartella com'era.</param>
    /// <param name="TargetState">"Stato dopo il commit" scelto (vuoto = invariato), preso con <see cref="TakeTargetState"/> prima di svuotare il messaggio.</param>
    /// <param name="TargetId">Il work item a cui va <paramref name="TargetState"/>.</param>
    internal sealed record CommitInfo(long Revision, string Message, string Author, string Branch, string Origin, string RevisionUrl, string TargetState = "", bool? LinkRev = null, int TargetId = 0,
        bool? Comment = null, string RepositoryRoot = "");

    /// <summary>Lo stato scelto per il commit appena fatto; la scelta si azzera (vale per un commit).</summary>
    internal (int Id, string State) TakeTargetState()
    {
        lock (_lock)
        {
            var t = (_statesId, _targetState);
            _targetState = string.Empty;
            _commits++;
            return t;
        }
    }

    /// <summary>URL della pagina del work item, costruito dalle impostazioni (mai preso dalla UI). null se l'integrazione non e' configurata.</summary>
    internal async Task<string?> WorkItemUrlAsync(long id, CancellationToken ct)
    {
        var s = await SettingsAsync(ct);
        return s.Org.Length > 0 && s.Project.Length > 0 && id is > 0 and <= int.MaxValue ? WorkItemText.Url(s.Org, s.Project, (int)id) : null;
    }

    /// <summary>Pagina di Azure DevOps dove si crea il token PAT (per la procedura guidata).</summary>
    internal static string PatPageUrl(string org) => AzureSettings.NormalizeOrg(org) is { Length: > 0 } o ? o + "/_usersSettings/tokens" : "https://dev.azure.com";

    // ── Ramo collegato (.svnassist-*) ─────────────────────────────────

    /// <summary>Collegamento del ramo corrente (dopo ogni refresh): legge titolo e stato del work item e se e' gia' chiuso.</summary>
    internal async Task SetBranchAsync(BranchLink link, bool pending, CancellationToken ct)
    {
        lock (_lock) { _branch = link; _branchPending = pending; }
        var closed = false;
        if (_ready && link.Role == BranchRole.WorkItem)
        {
            try
            {
                if ((await GetItemsAsync([link.WorkItem], ct)).FirstOrDefault() is { } item)
                    closed = await IsDeliveredAsync(item, ct);
            }
            catch (AzureDevOpsException ex) { BackendLog.Info("Azure: work item del ramo non letto: " + ex.Message); }
        }

        lock (_lock) _branchClosed = closed;
        Notify();
    }

    /// <summary>Lo stato del work item e' "consegnato" o chiuso (categoria Resolved o Completed, letta da Azure).</summary>
    private async Task<bool> IsDeliveredAsync(WorkItemInfo item, CancellationToken ct)
        => await CategoryAsync(item, ct) is "Resolved" or "Completed";

    private async Task<string?> CategoryAsync(WorkItemInfo item, CancellationToken ct)
    {
        var s = await SettingsAsync(ct);
        return (await TypeStatesAsync(s, item.Type, ct)).FirstOrDefault(x => string.Equals(x.Name, item.State, StringComparison.OrdinalIgnoreCase))?.Category;
    }

    /// <summary>Prima di un commit sul ramo: se la sua feature e' chiusa, il testo dell'avviso (null = niente da dire).</summary>
    internal string? ClosedBranchWarning(string message)
    {
        lock (_lock)
        {
            if (!_ready || !_branchClosed || _branch is not { Role: BranchRole.WorkItem } b || WorkItemText.LinkedIds(message).Contains(b.WorkItem))
                return null;
            var item = _cache.TryGetValue(b.WorkItem, out var c) ? c.Item : null;
            var name = item is null ? "#" + b.WorkItem : $"{item.Type} {item.Id} - {item.Title}";
            return Loc.T("Il ramo è collegato a {0}, che è già {1}.\n\nSe ci stai ancora lavorando: collega il work item nel messaggio e scegli lo stato per riaprirlo, oppure cambia il collegamento del ramo (pulsante accanto al nome del ramo).", name, item?.State ?? "?");
        }
    }

    /// <summary>Apre il dialogo "Collega il ramo" e carica i miei work item aperti.</summary>
    internal async Task OpenPickAsync(CancellationToken ct)
    {
        lock (_lock)
        {
            _pickOpen = true; _pickBusy = true; _pickError = string.Empty;
            if (_mine is { Task.IsFaulted: true }) _mine = null; // riaperto apposta: si riprova subito
        }
        Notify();
        try { await MineCachedAsync(ct); }
        catch (AzureDevOpsException ex) { lock (_lock) _pickError = ex.Message; }
        finally
        {
            lock (_lock) _pickBusy = false;
            Notify();
        }
    }

    internal void ClosePick()
    {
        lock (_lock) { _pickOpen = false; _pickError = string.Empty; }
        Notify();
    }

    /// <summary>Verifica che il work item esista prima di collegarci il ramo; null se no (errore nel dialogo).</summary>
    internal async Task<WorkItemInfo?> CheckPickAsync(int id, CancellationToken ct)
    {
        lock (_lock) _notFound.Remove(id);
        try
        {
            if ((await GetItemsAsync([id], ct)).FirstOrDefault() is { } item)
                return item;
            lock (_lock) _pickError = Loc.T("Work item {0} non trovato nel progetto.", id);
        }
        catch (AzureDevOpsException ex) { lock (_lock) _pickError = ex.Message; }
        Notify();
        return null;
    }

    /// <summary>I miei work item aperti: una richiesta sola anche con piu' attese; risultato (pure vuoto) o errore restano per un po'.</summary>
    private async Task<IReadOnlyList<WorkItemInfo>> MineCachedAsync(CancellationToken ct)
    {
        var s = await SettingsAsync(ct);
        if (!s.Ready)
            return [];
        Task<IReadOnlyList<WorkItemInfo>> task;
        var now = _now();
        lock (_lock)
        {
            if (_mine is not { } m || m.Task.IsCanceled || (m.Task.IsCompleted && now - m.At >= (m.Task.IsFaulted ? FailureAge : CacheAge)))
                _mine = (Task.Run(() => FetchMineAsync(s, now, ct), ct), now);
            task = _mine.Value.Task;
        }

        return await task.WaitAsync(ct);
    }

    private async Task<IReadOnlyList<WorkItemInfo>> FetchMineAsync(AzureSettings s, DateTime now, CancellationToken ct)
    {
        var mine = await _client.MineAsync(s, ct);
        lock (_lock)
            foreach (var w in mine) _cache[w.Id] = (w, now);
        return mine;
    }

    /// <summary>Rientro completo di un ramo collegato: propone la chiusura (banner sopra il messaggio), se c'e' ancora da chiudere.</summary>
    internal async Task ProposeMergeCloseAsync(int id, string from, string into, CancellationToken ct)
    {
        try
        {
            Expire(id);
            if ((await GetItemsAsync([id], ct)).FirstOrDefault() is not { } item || await CategoryAsync(item, ct) is "Completed" or "Removed")
                return;
        }
        catch (AzureDevOpsException ex)
        {
            BackendLog.Info("Azure: work item del ramo rientrato non letto: " + ex.Message);
            return;
        }

        lock (_lock) _mergeClose = (id, from, into);
        Notify();
    }

    internal void ClearMergeClose()
    {
        lock (_lock)
        {
            if (_mergeClose is null) return;
            _mergeClose = null;
        }

        Notify();
    }

    /// <summary>
    /// "Prepara la chiusura": intestazione e link del work item nel messaggio e, come stato dopo il commit, il primo stato di consegna
    /// permesso (categoria Resolved, altrimenti Completed), solo in avanti: un work item gia' chiuso non si riapre.
    /// Restituisce il messaggio nuovo, null se non riuscito.
    /// </summary>
    internal async Task<string?> PrepareMergeCloseAsync(string message, CancellationToken ct, Func<string>? current = null)
    {
        int id, commits;
        lock (_lock)
        {
            if (_mergeClose is not { } mc) return null;
            id = mc.Id;
            commits = _commits;
        }

        Expire(id);
        var text = await LinkAsync(id, message, ct);
        if (text is null)
            return null;
        WorkItemInfo? item = null;
        try
        {
            item = (await GetItemsAsync([id], ct)).First();
            var s = await SettingsAsync(ct);
            var all = await TypeStatesAsync(s, item.Type, ct);
            string[] ahead = await CategoryAsync(item, ct) switch
            {
                "Completed" or "Removed" => [],
                "Resolved" => ["Completed"],
                _ => ["Resolved", "Completed"],
            };
            List<AzStateDto> options;
            lock (_lock) options = _states.ToList();
            var pick = ahead
                .Select(cat => options.FirstOrDefault(o => o.Ok && all.Any(a => a.Name == o.Name && a.Category == cat)))
                .FirstOrDefault(o => o is not null);
            lock (_lock)
            {
                if (commits != _commits) return null;
                if (pick is not null && _statesId == id) _targetState = pick.Name;
                _linkRev = true;   // la chiusura porta anche il link alla revisione del merge (si puo' togliere con la casella)
                _mergeClose = null;
            }
        }
        catch (AzureDevOpsException ex) { BackendLog.Info("Azure: stato di consegna non scelto: " + ex.Message); }

        Notify();
        // il messaggio si prende adesso: si e' potuto scrivere mentre si aspettava
        return current is null || item is null ? text : WithItem(current(), item);
    }

    // ── Procedura guidata ───────────────────────────────────────────

    internal async Task OpenWizardAsync(CancellationToken ct)
    {
        ForgetAccess();
        var loading = Loc.T("Leggo organizzazioni e progetti dal tuo account Azure DevOps…");
        var s = await SettingsAsync(ct);
        lock (_lock) { _wizOpen = true; _wizSettings = s; _checks = []; _wizBusy = true; _wizFeedback = loading; _orgs = []; _projects = []; _who = string.Empty; _userDisabled = false; }
        Notify();
        try
        {
            // Prima configurazione: se Azure CLI ha gia' fatto l'accesso lo uso senza chiedere nulla.
            if (s.Org.Length == 0 && s.Pat.Length == 0 && s.Auth == "pat" && await DiscoverAsync(s with { Auth = "cli" }, quiet: true, ct, probe: true))
                await _settings.SetSettingAsync(SettingDefinitions.AzAuth, "cli", ct);
            else
                await DiscoverAsync(s, quiet: true, ct);
            // Gia' tutto compilato (riapertura, accesso fatto, un solo progetto): i controlli partono da soli.
            if ((await SettingsAsync(ct)).Configured)
                await RunChecksAsync(ct);
        }
        finally
        {
            var now = await SettingsAsync(ct);
            lock (_lock) { _wizSettings = now; _wizBusy = false; if (_wizFeedback == loading) _wizFeedback = string.Empty; }
            Notify();
        }
    }

    /// <summary>"azDiscover": salva modo di accesso e organizzazione scritti, poi ricarica le tendine.</summary>
    internal async Task DiscoverFromUiAsync(string org, string auth, string clientId, string tenant, CancellationToken ct)
    {
        ForgetAccess();
        await _settings.SetSettingAsync(SettingDefinitions.AzAuth, AzureSettings.AuthModes.Contains(auth) ? auth : "pat", ct);
        await _settings.SetSettingAsync(SettingDefinitions.AzOrg, AzureSettings.NormalizeOrg(org), ct);
        await _settings.SetSettingAsync(SettingDefinitions.AzClientId, (clientId ?? string.Empty).Trim(), ct);
        await _settings.SetSettingAsync(SettingDefinitions.AzTenant, (tenant ?? string.Empty).Trim(), ct);
        var s = await SettingsAsync(ct);
        lock (_lock) { _wizSettings = s; _wizBusy = true; }
        Notify();
        try
        {
            await DiscoverAsync(s, quiet: false, ct);
            if ((await SettingsAsync(ct)).Configured)
                await RunChecksAsync(ct);
        }
        finally
        {
            var now = await SettingsAsync(ct);
            lock (_lock) { _wizSettings = now; _wizBusy = false; }
            Notify();
        }
    }

    /// <summary>
    /// Riempie le tendine: organizzazioni dell'account e progetti dell'organizzazione scelta. Se ce n'e' una sola la sceglie da solo.
    /// true se l'accesso funziona. Con quiet gli errori non si mostrano (tentativo automatico).
    /// </summary>
    private async Task<bool> DiscoverAsync(AzureSettings s, bool quiet, CancellationToken ct, bool probe = false)
    {
        if (s.Auth == "pat" && s.Pat.Length == 0 || s.Auth == "sso" && s.ClientId.Length == 0)
        {
            // Subito alla prima apertura: niente accesso possibile finche' manca il client id / il token, e lo si dice con il rimedio.
            if (!probe && s.Auth == "sso" && s.ClientId.Length == 0)
                ShowAccessCheck(s, FixFor("org", "sso-clientid", s.Auth), Loc.T("Manca il client id dell'app Entra ID."));
            return false;
        }
        try
        {
            var (who, orgs) = await _client.OrganizationsAsync(s, ct);
            lock (_lock)
            {
                _who = who; _orgs = orgs;
                _wizFeedback = who.Length == 0 ? _wizFeedback
                    : orgs.Count == 0 && s.Org.Length == 0 ? Loc.T("Accesso come {0}. L'elenco delle organizzazioni non è disponibile: scrivi l'indirizzo come lo vedi nel browser (es. https://dev.azure.com/nome), i progetti compariranno in tendina.", who)
                    : Loc.T("Accesso come {0}", who);
            }
            if (s.Org.Length == 0 && orgs.Count == 1)
            {
                await _settings.SetSettingAsync(SettingDefinitions.AzOrg, orgs[0], ct);
                s = s with { Org = orgs[0] };
            }
        }
        catch (AzureDevOpsException ex)
        {
            BackendLog.Info("Azure: organizzazioni non lette: " + ex.Message);
            // PAT limitato a una organizzazione: niente elenco, ma l'organizzazione scritta puo' funzionare lo stesso.
            if (s.Org.Length == 0 || ex.Code is "cli-missing" or "cli-login" or "sso-login" or "sso-clientid")
            {
                if (!quiet) lock (_lock) _wizFeedback = ex.Message;
                // Anche all'apertura (tentativo automatico): se l'accesso scelto non va, il controllo rosso con "Come sistemare" c'e' subito.
                if (!probe && ex.Code is "cli-missing" or "cli-login" or "sso-login" or "sso-clientid")
                    ShowAccessCheck(s, FixFor("org", ex.Code, s.Auth), ex.Message);
                return false;
            }
        }

        if (s.Org.Length == 0)
            return true;
        try
        {
            var projects = await _client.ProjectsAsync(s, ct);
            lock (_lock) _projects = projects;
            if ((s.Project.Length == 0 || !projects.Contains(s.Project, StringComparer.OrdinalIgnoreCase)) && projects.Count == 1)
                await _settings.SetSettingAsync(SettingDefinitions.AzProject, projects[0], ct);
            return true;
        }
        catch (AzureDevOpsException ex)
        {
            lock (_lock) { _projects = []; if (!quiet) _wizFeedback = ex.Message; }
            return false;
        }
    }

    private void ShowAccessCheck(AzureSettings s, AzFixDto? fix, string detail)
    {
        var label = s.Auth switch { "cli" => Loc.T("Organizzazione e accesso (Azure CLI)"), "sso" => Loc.T("Organizzazione e accesso (Windows)"), _ => Loc.T("Organizzazione e token PAT") };
        lock (_lock) _checks = [new AzCheckDto("org", label, false, detail, fix)];
        Notify();
    }

    /// <summary>Aiuto per un controllo fallito: cosa fare da qui (pulsante/comando) o a chi chiedere.</summary>
    internal static AzFixDto? FixFor(string check, string code, string auth)
    {
        const string install = "winget install --id Microsoft.AzureCLI -e", login = "az login --allow-no-subscriptions";
        switch (code)
        {
            case "cli-missing": return new(Loc.T("Installa Azure CLI (una volta sola), poi fai l'accesso."), "install", install);
            case "cli-login": return new(Loc.T("Accedi con l'account aziendale nel browser, poi premi Verifica."), "login", login);
            case "sso-login": return new(Loc.T("Premi Accedi e completa la finestra di Windows con l'account aziendale."), "signin", string.Empty);
            case "sso-clientid":
                return new(Loc.T("Serve una registrazione app in Entra ID: chiedi all'IT il client id (app pubblica, permesso delegato Azure DevOps user_impersonation, redirect del broker di Windows). Intanto puoi usare Azure CLI."), string.Empty, string.Empty);
        }

        if (check == "org")
            return code == "auth"
                ? auth switch
                {
                    "cli" => new(Loc.T("Rifai l'accesso con l'account che usi in Azure DevOps."), "login", login),
                    "sso" => new(Loc.T("Rifai l'accesso con l'account che usi in Azure DevOps."), "signin", string.Empty),
                    _ => new(Loc.T("Crea un nuovo token (Work Items: Read & write) e incollalo qui."), "patpage", string.Empty),
                }
                : new(Loc.T("Controlla l'indirizzo (https://dev.azure.com/nome) o scegli l'organizzazione dalla tendina."), string.Empty, string.Empty);
        if (check == "project")
            return new(Loc.T("Scegli il progetto dalla tendina: sono quelli che vedi con il tuo account."), string.Empty, string.Empty);
        if (check is "read" or "write" && auth == "pat" && code is "forbidden" or "auth")
            return new(Loc.T("Ricrea il token con il permesso Work Items: Read & write."), "patpage", string.Empty);
        if (check == "read")
            return new(Loc.T("Il tuo utente non vede i work item del progetto: chiedi all'amministratore del progetto di aggiungerti al team (livello di accesso Basic o Stakeholder)."), string.Empty, string.Empty);
        if (check == "write")
            return new(Loc.T("Puoi leggere ma non modificare: chiedi all'amministratore del progetto il permesso \"Edit work items in this node\" sull'Area Path dei tuoi work item. Intanto i pulsanti restano disattivati."), string.Empty, string.Empty);
        return null;
    }

    internal void CloseWizard()
    {
        lock (_lock) { _wizOpen = false; _checks = []; }
        Notify();
    }

    /// <summary>
    /// "Verifica": salva organizzazione, progetto e (se scritto) il token, poi controlla in ordine: organizzazione e token,
    /// progetto, lettura dei work item, scrittura (validateOnly su un mio work item: Azure non salva nulla).
    /// </summary>
    internal async Task CheckAsync(string org, string project, string? pat, string auth, string clientId, string tenant, CancellationToken ct)
    {
        ForgetAccess(); // "Verifica" dopo az login: il token vecchio o l'errore ricordato non contano
        org = AzureSettings.NormalizeOrg(org);
        project = (project ?? string.Empty).Trim();
        auth = AzureSettings.AuthModes.Contains(auth) ? auth : "pat";
        await _settings.SetSettingAsync(SettingDefinitions.AzOrg, org, ct);
        await _settings.SetSettingAsync(SettingDefinitions.AzProject, project, ct);
        await _settings.SetSettingAsync(SettingDefinitions.AzAuth, auth, ct);
        await _settings.SetSettingAsync(SettingDefinitions.AzClientId, (clientId ?? string.Empty).Trim(), ct);
        await _settings.SetSettingAsync(SettingDefinitions.AzTenant, (tenant ?? string.Empty).Trim(), ct);
        if (!string.IsNullOrWhiteSpace(pat)) // vuoto = tieni quello salvato; ClearKey = cancellalo
            await _settings.SetSettingAsync(SettingDefinitions.AzPat, pat == WizardStore.ClearKey ? string.Empty : pat.Trim(), ct);
        await RunChecksAsync(ct);
    }

    /// <summary>
    /// Accesso Windows (SSO): apre la finestra di accesso di Windows per l'account aziendale (una volta; poi e' silenzioso),
    /// quindi rifa' i controlli.
    /// </summary>
    internal async Task SignInAsync(CancellationToken ct)
    {
        var s = await SettingsAsync(ct);
        lock (_lock) { _wizBusy = true; _wizFeedback = Loc.T("Accesso in corso: completa la finestra di Windows..."); }
        Notify();
        try
        {
            var who = await _tokens.SignInAsync(s, ct);
            lock (_lock) _wizFeedback = who.Length > 0 ? Loc.T("Accesso fatto: {0}", who) : string.Empty;
        }
        catch (AzureDevOpsException ex)
        {
            lock (_lock) { _wizFeedback = ex.Message; _wizBusy = false; }
            Notify();
            return;
        }

        await RunChecksAsync(ct);
    }

    /// <summary>Installa Azure CLI o fa "az login" in una console visibile (l'utente completa li', poi preme Verifica).</summary>
    internal void RunCli(string what)
    {
        ForgetAccess();
        var ok = ConsoleLauncher.Launch(what == "install" ? ConsoleCommand.InstallAzureCli : ConsoleCommand.AzureLogin);
        lock (_lock)
            _wizFeedback = !ok ? Loc.T("Non riesco ad aprire la console.")
                : what == "install" ? Loc.T("Installazione di Azure CLI avviata nella console: al termine premi Accedi (az login).")
                : Loc.T("Completa l'accesso nel browser aperto da az login, poi premi Verifica.");
        Notify();
    }

    private async Task RunChecksAsync(CancellationToken ct)
    {
        var s = await SettingsAsync(ct);
        var org = AzureSettings.NormalizeOrg(s.Org);
        var project = s.Project;
        var checks = new List<AzCheckDto>
        {
            new("org", s.Auth switch { "cli" => Loc.T("Organizzazione e accesso (Azure CLI)"), "sso" => Loc.T("Organizzazione e accesso (Windows)"), _ => Loc.T("Organizzazione e token PAT") }, null, org),
            new("project", Loc.T("Progetto"), null, project),
            new("read", Loc.T("Lettura work item"), null, Loc.T("badge, ricerca, titoli")),
            new("write", Loc.T("Scrittura work item"), null, Loc.T("link alle revisioni e cambio stato")),
        };
        lock (_lock) { _wizSettings = s; _checks = checks.ToList(); _wizBusy = true; }
        Notify();

        void Set(string id, bool ok, string detail, AzFixDto? fix = null)
        {
            lock (_lock)
                _checks = _checks.Select(c => c.Id == id ? c with { Ok = ok, Detail = detail, Fix = fix } : c).ToList();
            Notify();
        }

        void Fail(string id, AzureDevOpsException ex) => Set(id, false, ex.Message, FixFor(id, ex.Code, s.Auth));

        try
        {
            if (!s.Configured)
            {
                Set("org", false, s.Auth == "sso" ? Loc.T("Compila organizzazione, progetto e client id dell'app Entra ID.") : s.Auth == "cli" ? Loc.T("Compila organizzazione e progetto.") : Loc.T("Compila organizzazione, progetto e token PAT."),
                    s.Auth == "sso" && s.ClientId.Length == 0 ? FixFor("org", "sso-clientid", s.Auth) : s.Auth == "pat" && s.Pat.Length == 0 ? FixFor("org", "auth", s.Auth) : null);
                return;
            }

            try { Set("org", true, Loc.T("{0} · utente {1}", org, await _client.CheckUserAsync(s, ct))); }
            catch (AzureDevOpsException ex) { Fail("org", ex); return; }

            await DiscoverAsync(s, quiet: true, ct);
            try { await _client.CheckProjectAsync(s, ct); Set("project", true, project); }
            catch (AzureDevOpsException ex) { Fail("project", ex); return; }

            IReadOnlyList<WorkItemInfo> mine;
            try
            {
                mine = await _client.MineAsync(s, ct);
                Set("read", true, Loc.T("{0} work item aperti assegnati a te", mine.Count));
            }
            catch (AzureDevOpsException ex) { Fail("read", ex); return; }

            await AutoEnableAsync(s, ct);   // accesso, organizzazione, progetto e lettura a posto: l'integrazione si accende da sola

            if (mine.Count == 0)
            {
                Set("write", false, Loc.T("Non verificabile ora: nessun work item assegnato a te. Si vedrà al primo commit collegato."));
                return;
            }

            try { await _client.CheckWriteAsync(s, mine[0].Id, ct); Set("write", true, Loc.T("verificata su #{0}, senza modificarlo", mine[0].Id)); }
            catch (AzureDevOpsException ex) { Fail("write", ex); }
        }
        finally
        {
            lock (_lock)
            {
                // Un controllo non raggiunto (uno prima e' fallito) non resta "in corso": si dice perche'.
                _checks = _checks.Select(c => c.Ok is null ? c with { Ok = false, Detail = Loc.T("Non ancora verificabile: sistema prima il punto sopra.") } : c).ToList();
                _wizBusy = false;
            }
            Notify();
        }
    }

    /// <summary>Con la procedura aperta e la lettura dei work item riuscita accende l'integrazione (se l'utente non l'ha spenta apposta).</summary>
    private async Task AutoEnableAsync(AzureSettings s, CancellationToken ct)
    {
        bool go;
        lock (_lock) go = _wizOpen && !s.Enabled && !_userDisabled;
        if (!go)
            return;
        await _settings.SetSettingAsync(SettingDefinitions.AzEnabled, "true", ct);
        var now = await SettingsAsync(ct);
        lock (_lock) { _wizSettings = now; _wizFeedback = Loc.T("Integrazione Azure DevOps attivata."); }
        await RefreshReadyAsync(ct);
    }

    /// <summary>Attiva/disattiva l'integrazione o una sua opzione (chiavi <see cref="SettingDefinitions"/>.Az*).</summary>
    internal async Task SetOptionAsync(string key, bool on, CancellationToken ct)
    {
        if (key == SettingDefinitions.AzEnabled)
            lock (_lock) _userDisabled = !on;
        await _settings.SetSettingAsync(key, on ? "true" : "false", ct);
        var s = await SettingsAsync(ct);
        lock (_lock) _wizSettings = s;
        await RefreshReadyAsync(ct);
        Notify();
    }
}
