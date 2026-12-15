using System.Diagnostics;
using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json.Nodes;
using Microsoft.Identity.Client;
using Microsoft.Identity.Client.Broker;

namespace SVNAssist.Services;

/// <summary>Come ci si autentica ad Azure DevOps: token PAT, account aziendale via Azure CLI o accesso Windows (SSO, Entra ID).</summary>
internal interface IAzureTokens
{
    /// <summary>Intestazione Authorization per le chiamate REST. Eccezione <see cref="AzureDevOpsException"/> se serve un accesso.</summary>
    Task<AuthenticationHeaderValue> HeaderAsync(AzureSettings s, CancellationToken ct);

    /// <summary>Accesso interattivo (solo SSO: finestra di Windows per l'account aziendale). Restituisce l'account.</summary>
    Task<string> SignInAsync(AzureSettings s, CancellationToken ct);

    /// <summary>Dimentica il token e l'ultimo errore (401, nuovo accesso): la prossima chiamata li richiede.</summary>
    void Invalidate() { }
}

/// <summary>
/// Token per Azure DevOps (risorsa <see cref="Resource"/>):
/// <list type="bullet">
/// <item><c>pat</c>: Basic con il token personale.</item>
/// <item><c>cli</c>: <c>az account get-access-token</c> con l'account con cui l'utente ha fatto <c>az login</c>; nessuna registrazione app.</item>
/// <item><c>sso</c>: MSAL con il broker di Windows (WAM): account Windows aziendale, in silenzio; serve il client id di un'app Entra ID (dall'IT).</item>
/// </list>
/// I token Entra durano circa un'ora: in cache fino a 5 minuti prima della scadenza.
/// Azure CLI: una sola richiesta alla volta, condivisa da chi aspetta; un errore si ricorda per un minuto.
/// </summary>
internal sealed class AzureTokens(Func<Task<long>>? windowHandle = null,
    Func<CancellationToken, Task<(string Token, DateTimeOffset Expires)>>? cliToken = null, Func<DateTimeOffset>? clock = null) : IAzureTokens
{
    internal const string Resource = "499b84ac-1321-427f-aa17-267ca6975798";
    private static readonly string[] Scopes = [Resource + "/.default"];
    private readonly object _lock = new();
    private static readonly TimeSpan FailureAge = TimeSpan.FromSeconds(60);
    private (string Token, DateTimeOffset Expires)? _cli;
    private (AzureDevOpsException Error, DateTimeOffset Until)? _cliFailed;
    private CliRequest? _cliPending;
    private readonly Func<CancellationToken, Task<(string Token, DateTimeOffset Expires)>> _fetchCli = cliToken ?? FetchCliTokenAsync;
    private readonly Func<DateTimeOffset> _now = clock ?? (() => DateTimeOffset.UtcNow);
    private IPublicClientApplication? _pca;
    private string _pcaKey = string.Empty;
    private long _hwnd; // finestra di Visual Studio, padre della finestra di accesso di Windows

    public async Task<AuthenticationHeaderValue> HeaderAsync(AzureSettings s, CancellationToken ct) => s.Auth switch
    {
        "cli" => new AuthenticationHeaderValue("Bearer", await CliTokenAsync(ct)),
        "sso" => new AuthenticationHeaderValue("Bearer", await SsoTokenAsync(s, interactive: false, ct)),
        _ => new AuthenticationHeaderValue("Basic", Convert.ToBase64String(Encoding.ASCII.GetBytes(":" + s.Pat))),
    };

    public async Task<string> SignInAsync(AzureSettings s, CancellationToken ct)
    {
        if (s.Auth != "sso")
            return string.Empty;
        await SsoTokenAsync(s, interactive: true, ct);
        var app = Pca(s);
        return (await app.GetAccountsAsync()).FirstOrDefault()?.Username ?? string.Empty;
    }

    // ── Azure CLI ───────────────────────────────────────────────────

    private sealed class CliRequest
    {
        public readonly CancellationTokenSource Cancel = new();
        public Task<(string Token, DateTimeOffset Expires)> Task = null!;
        public int Waiters;
    }

    public void Invalidate()
    {
        lock (_lock) { _cli = null; _cliFailed = null; _cliPending = null; }
    }

    private async Task<string> CliTokenAsync(CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        CliRequest r;
        lock (_lock)
        {
            if (_cli is { } c && c.Expires > _now().AddMinutes(5))
                return c.Token;
            if (_cliFailed is { } f && f.Until > _now())
                throw new AzureDevOpsException(f.Error.Status, f.Error.Message, f.Error.Code);
            if (_cliPending is null || _cliPending.Task.IsCompleted || _cliPending.Cancel.IsCancellationRequested)
            {
                var fresh = new CliRequest();
                _cliPending = fresh;
                fresh.Task = Task.Run(() => SharedCliAsync(fresh), CancellationToken.None);
            }

            r = _cliPending;
            r.Waiters++;
        }

        try { return (await r.Task.WaitAsync(ct)).Token; }
        finally
        {
            // se nessuno aspetta piu', la richiesta si annulla (e il processo di az si chiude)
            lock (_lock)
                if (--r.Waiters == 0 && !r.Task.IsCompleted)
                    r.Cancel.Cancel();
        }
    }

    private async Task<(string Token, DateTimeOffset Expires)> SharedCliAsync(CliRequest r)
    {
        try
        {
            var token = await _fetchCli(r.Cancel.Token);
            lock (_lock)
                if (_cliPending == r)
                    _cli = token;
            return token;
        }
        catch (AzureDevOpsException ex)
        {
            lock (_lock)
                if (_cliPending == r)
                    _cliFailed = (ex, _now() + FailureAge);
            throw;
        }
    }

    private static async Task<(string Token, DateTimeOffset Expires)> FetchCliTokenAsync(CancellationToken ct)
    {
        SVNAssist.Rpc.PathRefresh.Refresh();   // az installato dopo l'avvio di VS: il suo percorso e' nel registro, non nel PATH di questo processo
        var psi = new ProcessStartInfo("cmd.exe", "/d /c " + AzureCli.Command($"account get-access-token --resource {Resource} -o json"));
        var (exit, output, error) = await RunCliAsync(psi, TimeSpan.FromSeconds(60), ct);
        if (exit != 0)
            throw new AzureDevOpsException(HttpStatusCode.Unauthorized, CliError(error), CliCode(error));
        return ParseCliToken(output);
    }

    /// <summary>Esegue il comando leggendone l'output; a tempo scaduto o annullo chiude tutto l'albero (cmd, az.cmd, python).</summary>
    internal static async Task<(int Exit, string Output, string Error)> RunCliAsync(ProcessStartInfo psi, TimeSpan timeout, CancellationToken ct)
    {
        psi.RedirectStandardOutput = psi.RedirectStandardError = true;
        psi.UseShellExecute = false;
        psi.CreateNoWindow = true;
        psi.StandardOutputEncoding = psi.StandardErrorEncoding = Encoding.UTF8;
        Process p;
        try { p = Process.Start(psi) ?? throw new InvalidOperationException(psi.FileName); }
        catch (Exception ex) { throw new AzureDevOpsException(null, Loc.T("Azure CLI non avviabile: {0}", ex.Message), "cli-missing"); }

        using (p)
        {
            using var limit = CancellationTokenSource.CreateLinkedTokenSource(ct);
            limit.CancelAfter(timeout);
            try
            {
                var o = p.StandardOutput.ReadToEndAsync(limit.Token);
                var e = p.StandardError.ReadToEndAsync(limit.Token);
                await p.WaitForExitAsync(limit.Token);
                return (p.ExitCode, await o, await e);
            }
            catch (OperationCanceledException)
            {
                try { p.Kill(entireProcessTree: true); }
                catch (Exception ex) { BackendLog.Info("Azure CLI non chiuso: " + ex.Message); }
                ct.ThrowIfCancellationRequested();
                throw new AzureDevOpsException(null, Loc.T("Azure CLI non risponde: tempo di attesa scaduto."));
            }
        }
    }

    /// <summary>Messaggio comprensibile da stderr di <c>az</c>: non installato, accesso da fare, altro.</summary>
    internal static string CliError(string stderr)
    {
        if (stderr.Contains("is not recognized", StringComparison.OrdinalIgnoreCase) || stderr.Contains("non è riconosciuto", StringComparison.OrdinalIgnoreCase))
            return Loc.T("Azure CLI non installato: usa \"Installa Azure CLI\" nella procedura guidata.");
        if (stderr.Contains("az login", StringComparison.OrdinalIgnoreCase))
            return Loc.T("Accesso Azure CLI da fare o scaduto: usa \"Accedi (az login)\" nella procedura guidata.");
        var line = stderr.Split('\n').Select(l => l.Trim()).FirstOrDefault(l => l.Length > 0) ?? string.Empty;
        return Loc.T("Azure CLI: {0}", line);
    }

    /// <summary>Codice per l'aiuto: cli-missing (non installato), cli-login (accesso da fare) o auth.</summary>
    internal static string CliCode(string stderr)
        => stderr.Contains("is not recognized", StringComparison.OrdinalIgnoreCase) || stderr.Contains("non è riconosciuto", StringComparison.OrdinalIgnoreCase) ? "cli-missing"
            : stderr.Contains("az login", StringComparison.OrdinalIgnoreCase) ? "cli-login" : "auth";

    /// <summary>Token e scadenza dall'output JSON di <c>az account get-access-token</c> (<c>expires_on</c> in secondi, o <c>expiresOn</c> ora locale).</summary>
    internal static (string Token, DateTimeOffset Expires) ParseCliToken(string json)
    {
        var node = JsonNode.Parse(json) ?? throw new AzureDevOpsException(null, Loc.T("Azure CLI: risposta non valida."));
        var token = node["accessToken"]?.GetValue<string>();
        if (string.IsNullOrEmpty(token))
            throw new AzureDevOpsException(null, Loc.T("Azure CLI: risposta non valida."));
        DateTimeOffset expires = DateTimeOffset.UtcNow.AddMinutes(30);
        if (node["expires_on"] is { } e && long.TryParse(e.ToString(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var unix))
            expires = DateTimeOffset.FromUnixTimeSeconds(unix);
        else if (node["expiresOn"]?.GetValue<string>() is { } local && DateTime.TryParse(local, CultureInfo.InvariantCulture, DateTimeStyles.AssumeLocal, out var d))
            expires = new DateTimeOffset(d);
        return (token, expires);
    }

    // ── Accesso Windows (MSAL + WAM) ───────────────────────────────

    private IPublicClientApplication Pca(AzureSettings s)
    {
        var tenant = string.IsNullOrWhiteSpace(s.Tenant) ? "organizations" : s.Tenant.Trim();
        var key = s.ClientId + "|" + tenant;
        lock (_lock)
        {
            if (_pca is not null && _pcaKey == key)
                return _pca;
            _pca = PublicClientApplicationBuilder.Create(s.ClientId.Trim())
                .WithAuthority("https://login.microsoftonline.com/" + tenant)
                .WithBroker(new BrokerOptions(BrokerOptions.OperatingSystems.Windows) { Title = "SVNAssist" })
                .WithParentActivityOrWindow(() => new IntPtr(Interlocked.Read(ref _hwnd)))
                .Build();
            _pcaKey = key;
            return _pca;
        }
    }

    private async Task<string> SsoTokenAsync(AzureSettings s, bool interactive, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(s.ClientId))
            throw new AzureDevOpsException(HttpStatusCode.Unauthorized, Loc.T("Accesso Windows: manca il client id dell'app Entra ID (te lo da' l'IT)."), "sso-clientid");
        if (windowHandle is not null)
        {
            try { Interlocked.Exchange(ref _hwnd, await windowHandle()); }
            catch (Exception ex) when (!ct.IsCancellationRequested) { BackendLog.Info("Azure SSO: finestra di VS non nota: " + ex.Message); }
        }

        var app = Pca(s);
        var account = (await app.GetAccountsAsync()).FirstOrDefault() ?? PublicClientApplication.OperatingSystemAccount;
        try
        {
            return (await app.AcquireTokenSilent(Scopes, account).ExecuteAsync(ct)).AccessToken;
        }
        catch (MsalUiRequiredException) when (interactive)
        {
            try { return (await app.AcquireTokenInteractive(Scopes).ExecuteAsync(ct)).AccessToken; }
            catch (MsalException ex) { throw new AzureDevOpsException(HttpStatusCode.Unauthorized, Loc.T("Accesso Windows non riuscito: {0}", ex.Message), "sso-login"); }
        }
        catch (MsalUiRequiredException)
        {
            throw new AzureDevOpsException(HttpStatusCode.Unauthorized, Loc.T("Accesso aziendale richiesto: apri Collega Azure DevOps e premi Accedi."), "sso-login");
        }
        catch (MsalException ex)
        {
            throw new AzureDevOpsException(HttpStatusCode.Unauthorized, Loc.T("Accesso Windows non riuscito: {0}", ex.Message), "sso-login");
        }
    }
}

/// <summary>Solo PAT (test e default): Basic con il token personale.</summary>
internal sealed class PatTokens : IAzureTokens
{
    public Task<AuthenticationHeaderValue> HeaderAsync(AzureSettings s, CancellationToken ct)
        => Task.FromResult(new AuthenticationHeaderValue("Basic", Convert.ToBase64String(Encoding.ASCII.GetBytes(":" + s.Pat))));

    public Task<string> SignInAsync(AzureSettings s, CancellationToken ct) => Task.FromResult(string.Empty);
}
