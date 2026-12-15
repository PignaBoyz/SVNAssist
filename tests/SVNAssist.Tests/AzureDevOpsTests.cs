using System.Net;
using System.Text;
using System.Text.Json.Nodes;
using SVNAssist.Services;
using SVNAssist.Stores;

namespace SVNAssist.Tests;

/// <summary>Risponde alle chiamate HTTP con risposte preparate (prima regola il cui pezzo di URL e metodo corrispondono) e le registra.</summary>
internal sealed class FakeAzureHandler : HttpMessageHandler
{
    internal readonly List<(HttpMethod Method, string Url, string Body)> Calls = [];
    private readonly List<(HttpMethod Method, string UrlPart, Func<HttpResponseMessage> Reply)> _rules = [];

    internal FakeAzureHandler On(HttpMethod method, string urlPart, string json, HttpStatusCode status = HttpStatusCode.OK)
    {
        _rules.Add((method, urlPart, () => new HttpResponseMessage(status) { Content = new StringContent(json, Encoding.UTF8, "application/json") }));
        return this;
    }

    internal FakeAzureHandler OnDynamic(HttpMethod method, string urlPart, Func<string> json)
    {
        _rules.Add((method, urlPart, () => new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(json(), Encoding.UTF8, "application/json") }));
        return this;
    }

    internal FakeAzureHandler OnHtml(HttpMethod method, string urlPart)
    {
        _rules.Add((method, urlPart, () => new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("<html>login</html>", Encoding.UTF8, "text/html") }));
        return this;
    }

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
    {
        var url = request.RequestUri!.ToString();
        Calls.Add((request.Method, url, request.Content is null ? string.Empty : await request.Content.ReadAsStringAsync(ct)));
        foreach (var r in _rules)
            if (r.Method == request.Method && url.Contains(r.UrlPart, StringComparison.Ordinal))
                return r.Reply();
        return new HttpResponseMessage(HttpStatusCode.NotFound) { Content = new StringContent("{\"message\":\"nessuna regola\"}") };
    }
}

[Collection("Loc")]
public class AzureDevOpsTests
{
    private static readonly CancellationToken Ct = CancellationToken.None;
    private static readonly AzureSettings S = new(true, "https://dev.azure.com/azienda", "IDC", "pat");
    private static readonly WorkItemInfo Bug = new(81018, "Bug", "Parametri AI non caricati", "Active", WorkItemText.Url("https://dev.azure.com/azienda", "IDC", 81018));

    // ── Formato del messaggio ────────────────────────────────────────

    [Fact]
    public void WithHeader_InCimaAlMessaggio_LeggibileSenzaEstensione()
    {
        var m = WorkItemText.WithHeader("Mostra il tasto\nseconda riga", Bug);

        Assert.Equal("Bug 81018 - Parametri AI non caricati\nhttps://dev.azure.com/azienda/IDC/_workitems/edit/81018\n\nMostra il tasto\nseconda riga", m);
        Assert.Equal([81018], WorkItemText.IdsIn(m));
        Assert.Equal(m, WorkItemText.WithHeader(m, Bug)); // gia' presente: invariato
    }

    [Fact]
    public void WithHeader_SecondoWorkItem_DopoIlPrimo_EWithoutHeaderLoToglie()
    {
        var task = Bug with { Id = 81020, Type = "Task", Title = "Pagina di attesa", Url = WorkItemText.Url("azienda", "IDC", 81020) };
        var m = WorkItemText.WithHeader(WorkItemText.WithHeader("corpo", Bug), task);

        Assert.Equal([81018, 81020], WorkItemText.IdsIn(m));
        Assert.EndsWith("\n\ncorpo", m);
        var only = WorkItemText.WithoutHeader(m, 81018);
        Assert.Equal([81020], WorkItemText.IdsIn(only));
        Assert.StartsWith("Task 81020 - Pagina di attesa", only);
    }

    [Fact]
    public void WithHeader_MessaggioVuoto()
        => Assert.Equal(WorkItemText.Header(Bug) + "\n", WorkItemText.WithHeader("", Bug));

    [Theory]
    [InlineData("fix #810", "810")]
    [InlineData("#81018", "81018")]
    [InlineData("fix#810", null)]
    [InlineData("fix #810 altro", null)]
    public void HashQuery_SoloInFondoDopoUnoSpazio(string text, string? query)
        => Assert.Equal(query, WorkItemText.HashQuery(text)?.Query);

    [Fact]
    public void Summary_SaltaLeIntestazioni()
        => Assert.Equal("Mostra il tasto", WorkItemText.Summary(WorkItemText.WithHeader("\nMostra il tasto\naltro", Bug)));

    [Theory]
    [InlineData("azienda", "https://dev.azure.com/azienda")]
    [InlineData("https://dev.azure.com/azienda/", "https://dev.azure.com/azienda")]
    [InlineData("azienda.visualstudio.com", "https://azienda.visualstudio.com")]
    public void NormalizeOrg(string input, string expected) => Assert.Equal(expected, AzureSettings.NormalizeOrg(input));

    // ── Strada degli stati ───────────────────────────────────────────

    private static readonly WorkItemState[] Agile =
    [
        new("New", "Proposed"), new("Active", "InProgress"), new("Resolved", "Resolved"), new("Closed", "Completed"), new("Removed", "Removed"),
    ];

    [Theory]
    [InlineData("New", "Closed", "Active,Resolved,Closed")]
    [InlineData("New", "Resolved", "Active,Resolved")]
    [InlineData("Active", "Resolved", "Resolved")]
    [InlineData("Closed", "Active", "Active")]      // indietro: diretto
    [InlineData("Active", "Removed", "Removed")]
    [InlineData("Active", "Active", "")]
    public void StatePath_PassaPerLeCategorieIntermedie(string from, string to, string steps)
        => Assert.Equal(steps, string.Join(",", StatePath.Steps(Agile, from, to)));

    // ── Client ───────────────────────────────────────────────────────

    [Fact]
    public async Task Get_LeggeTipoTitoloStato()
    {
        var h = new FakeAzureHandler().On(HttpMethod.Post, "workitemsbatch",
            """{"value":[{"id":81018,"fields":{"System.Id":81018,"System.WorkItemType":"Bug","System.Title":"Parametri AI","System.State":"Active"}}]}""");

        var items = await new AzureDevOpsClient(new HttpClient(h)).GetAsync(S, [81018], Ct);

        Assert.Equal(("Bug", "Parametri AI", "Active"), (items[0].Type, items[0].Title, items[0].State));
        Assert.Contains("/IDC/_workitems/edit/81018", items[0].Url);
    }

    [Fact]
    public async Task TokenNonValido_PaginaHtml_ErroreComprensibile()
    {
        var h = new FakeAzureHandler().OnHtml(HttpMethod.Post, "workitemsbatch");

        var ex = await Assert.ThrowsAsync<AzureDevOpsException>(() => new AzureDevOpsClient(new HttpClient(h)).GetAsync(S, [1], Ct));

        Assert.Equal(HttpStatusCode.Unauthorized, ex.Status);
    }

    [Fact]
    public async Task AddLink_SostituisceSoloIlinkDiSvnAssist()
    {
        var h = new FakeAzureHandler()
            .On(HttpMethod.Get, "workitems/81018?$expand=relations", """
                {"id":81018,"rev":7,"relations":[
                  {"rel":"Hyperlink","url":"https://x/a","attributes":{"comment":"SVN r100 su core19 · andrea"}},
                  {"rel":"Hyperlink","url":"https://wiki","attributes":{"comment":"documentazione"}},
                  {"rel":"Hyperlink","url":"https://x/b","attributes":{"comment":"SVN r120 su core19 · andrea"}}]}
                """)
            .On(HttpMethod.Patch, "workitems/81018", "{}");

        await new AzureDevOpsClient(new HttpClient(h)).AddLinkAsync(S, 81018, "https://svn/x?p=14121", "SVN r14121 su feature", Ct);

        var ops = JsonNode.Parse(h.Calls.Last().Body)!.AsArray();
        Assert.Equal(["test:/rev", "remove:/relations/2", "remove:/relations/0", "add:/relations/-"], ops.Select(o => o!["op"] + ":" + o["path"]));
        Assert.Equal(7, ops[0]!["value"]!.GetValue<int>());
        Assert.Equal("SVN r14121 su feature", ops[3]!["value"]!["attributes"]!["comment"]!.GetValue<string>());
    }

    [Fact]
    public void RevisionLinks_AncheQuelliAManoDelRepository_NonGliAltri()
    {
        var item = JsonNode.Parse("""
            {"relations":[
              {"rel":"Hyperlink","url":"https://svn/repo/branches/a?p=10"},
              {"rel":"Hyperlink","url":"https://svn/repo/docs/guida.pdf"},
              {"rel":"Hyperlink","url":"https://altrove/x?p=3"},
              {"rel":"Hyperlink","url":"https://svn/repo/trunk?r=7","attributes":{"comment":"a mano"}}]}
            """);

        Assert.Equal([0, 3], AzureDevOpsClient.RevisionLinks(item, "https://svn/repo"));
    }

    [Theory]
    [InlineData("Specifica", "Specifica risolta dalla revisione r14178 del ramo feature_81018.")]
    [InlineData("Bug", "Bug risolto dalla revisione r14178 del ramo feature_81018.")]
    public void ResolutionComment_FraseFissa_ERiconoscibile(string type, string expected)
    {
        var text = AzureStore.ResolutionComment(type, 14178, "branches/feature_81018");

        Assert.Equal(expected, text);
        Assert.True(AzureDevOpsClient.IsResolutionComment($"<div>{text}</div>"));
        Assert.False(AzureDevOpsClient.IsResolutionComment("secondo me non è risolto"));
    }

    [Theory]
    [InlineData("", false)]          // New: niente di spuntato
    [InlineData("Closed", true)]     // si chiude con il commit: spuntati
    public async Task Caselle_SpuntateSoloSeIlWorkItemRisultaConsegnatoOChiuso(string target, bool on)
    {
        var h = new FakeAzureHandler()
            .On(HttpMethod.Post, "workitemsbatch", """{"value":[{"id":81018,"fields":{"System.WorkItemType":"Bug","System.Title":"Uno","System.State":"New"}}]}""")
            .On(HttpMethod.Get, "/states", States)
            .On(HttpMethod.Patch, "workitems/", "{}");
        var store = new AzureStore(Ready(), new HttpClient(h));
        await store.RefreshReadyAsync(Ct);
        var msg = (await store.LinkAsync(81018, "x", Ct))!;
        await store.OnMessageChangedAsync(msg, Ct);
        store.SetTargetState(target);

        Assert.Equal((on, on), (store.GetSnapshot().LinkRev, store.GetSnapshot().Comment));
        store.SetComment(!on);   // la scelta a mano vince
        Assert.Equal((on, !on), (store.GetSnapshot().LinkRev, store.GetSnapshot().Comment));
    }

    [Fact]
    public async Task AddLink_WorkItemCambiatoNelFrattempo_RileggeERiprovaUnaVolta()
    {
        var h = new FakeAzureHandler()
            .On(HttpMethod.Get, "$expand=relations", """{"id":81018,"rev":7,"relations":[]}""")
            .On(HttpMethod.Patch, "workitems/81018", """{"message":"rev"}""", HttpStatusCode.PreconditionFailed);

        await Assert.ThrowsAsync<AzureDevOpsException>(() => new AzureDevOpsClient(new HttpClient(h)).AddLinkAsync(S, 81018, "u", "c", Ct));

        Assert.Equal([HttpMethod.Get, HttpMethod.Patch, HttpMethod.Get, HttpMethod.Patch], h.Calls.Select(c => c.Method));
    }

    // ── Store ────────────────────────────────────────────────────────

    private static StubSettings Ready()
    {
        var s = new StubSettings();
        foreach (var (k, v) in new[] { (SettingDefinitions.AzEnabled, "true"), (SettingDefinitions.AzOrg, "https://dev.azure.com/azienda"), (SettingDefinitions.AzProject, "IDC"), (SettingDefinitions.AzPat, "pat") })
            s.Saved[k] = v;
        return s;
    }

    private const string Batch = """{"value":[{"id":81018,"fields":{"System.WorkItemType":"Bug","System.Title":"Parametri AI","System.State":"New"}}]}""";
    private const string States = """{"value":[{"name":"New","category":"Proposed"},{"name":"Active","category":"InProgress"},{"name":"Resolved","category":"Resolved"},{"name":"Closed","category":"Completed"}]}""";

    [Fact]
    public async Task Verifica_ConTokenVuotoLoTiene_ConCancellaLoToglie()
    {
        var s = Ready();
        var store = new AzureStore(s, new HttpClient(new FakeAzureHandler()));

        await store.CheckAsync("https://dev.azure.com/azienda", "IDC", "", "pat", "", "", Ct);
        Assert.Equal("pat", s.Saved[SettingDefinitions.AzPat]);
        await store.CheckAsync("https://dev.azure.com/azienda", "IDC", WizardStore.ClearKey, "pat", "", "", Ct);
        Assert.Equal(string.Empty, s.Saved[SettingDefinitions.AzPat]);
    }

    private static FakeAzureHandler HealthyAccount() => new FakeAzureHandler()
        .On(HttpMethod.Get, "connectionData", """{"authenticatedUser":{"providerDisplayName":"Mario","descriptor":"aad.x"}}""")
        .On(HttpMethod.Get, "profile/profiles/me", """{"id":"1","displayName":"Mario"}""")
        .On(HttpMethod.Get, "/accounts?", """{"value":[{"accountName":"azienda"}]}""")
        .On(HttpMethod.Get, "_apis/projects?", """{"value":[{"name":"IDC"}]}""")
        .On(HttpMethod.Get, "_apis/projects/IDC", "{}")
        .On(HttpMethod.Post, "wiql", """{"workItems":[]}""")
        .On(HttpMethod.Post, "workitemsbatch", """{"value":[]}""");

    private static StubSettings Configured()
    {
        var s = new StubSettings();
        foreach (var (k, v) in new[] { (SettingDefinitions.AzEnabled, "false"), (SettingDefinitions.AzOrg, "https://dev.azure.com/azienda"), (SettingDefinitions.AzProject, "IDC"), (SettingDefinitions.AzPat, "pat") })
            s.Saved[k] = v;
        return s;
    }

    [Fact]
    public async Task Procedura_ConAccessoOrganizzazioneProgettoELetturaAPosto_AccendeDaSola()
    {
        var s = Configured();
        var store = new AzureStore(s, new HttpClient(HealthyAccount()));

        await store.OpenWizardAsync(Ct);   // tutto gia' compilato: i controlli partono da soli, senza Verifica

        Assert.Equal("true", s.Saved[SettingDefinitions.AzEnabled]);
        var snap = store.GetSnapshot();
        Assert.True(snap.Ready);
        Assert.All(snap.Wizard!.Checks.Where(c => c.Id != "write"), c => Assert.True(c.Ok));
        Assert.DoesNotContain(snap.Wizard.Checks, c => c.Ok is null);   // nessun controllo resta "in corso" per sempre
    }

    [Fact]
    public async Task Procedura_SpentaApposta_LaVerificaNonLaRiaccende()
    {
        var s = Configured();
        var store = new AzureStore(s, new HttpClient(HealthyAccount()));
        await store.OpenWizardAsync(Ct);
        Assert.Equal("true", s.Saved[SettingDefinitions.AzEnabled]);

        await store.SetOptionAsync(SettingDefinitions.AzEnabled, false, Ct);
        await store.CheckAsync("https://dev.azure.com/azienda", "IDC", "", "pat", "", "", Ct);

        Assert.Equal("false", s.Saved[SettingDefinitions.AzEnabled]);
    }

    [Fact]
    public async Task Procedura_ControlloNonRaggiunto_DiceCheCosaFare()
    {
        var s = Configured();
        var h = new FakeAzureHandler().On(HttpMethod.Get, "connectionData", "{}", HttpStatusCode.Unauthorized);
        var store = new AzureStore(s, new HttpClient(h));

        await store.OpenWizardAsync(Ct);

        var checks = store.GetSnapshot().Wizard!.Checks;
        Assert.False(checks.Single(c => c.Id == "org").Ok);
        Assert.All(checks.Where(c => c.Id != "org"), c => { Assert.False(c.Ok); Assert.Contains("prima", c.Detail); });
        Assert.Equal("false", s.Saved[SettingDefinitions.AzEnabled]);
    }

    [Fact]
    public async Task Link_MetteLIntestazione_EPreparaGliStatiConLaStrada()
    {
        var h = new FakeAzureHandler().On(HttpMethod.Post, "workitemsbatch", Batch).On(HttpMethod.Get, "/states", States)
            .On(HttpMethod.Patch, "validateOnly=true", "{}");
        var store = new AzureStore(Ready(), new HttpClient(h));
        await store.RefreshReadyAsync(Ct);

        var msg = await store.LinkAsync(81018, "fix #810", Ct);

        Assert.StartsWith("Bug 81018 - Parametri AI\n", msg);
        Assert.EndsWith("\n\nfix", msg);
        var closed = store.GetSnapshot().States.Single(x => x.Name == "Closed");
        Assert.Equal(["Active", "Resolved"], closed.Via);
        Assert.True(closed.Ok);
    }

    [Fact]
    public async Task Link_PassaggioRifiutato_StatoNonSceglibileConIlMotivo()
    {
        var h = new FakeAzureHandler().On(HttpMethod.Post, "workitemsbatch", Batch).On(HttpMethod.Get, "/states", States)
            .On(HttpMethod.Patch, "validateOnly=true", """{"message":"TF401320: serve il campo Resolved Reason"}""", HttpStatusCode.BadRequest);
        var store = new AzureStore(Ready(), new HttpClient(h));
        await store.RefreshReadyAsync(Ct);
        await store.LinkAsync(81018, "x", Ct);

        var resolved = store.GetSnapshot().States.Single(x => x.Name == "Resolved");
        Assert.False(resolved.Ok);
        Assert.Contains("Resolved Reason", resolved.Note);
        store.SetTargetState("Resolved");
        Assert.Equal(string.Empty, store.GetSnapshot().TargetState);
    }

    [Fact]
    public async Task DopoIlCommit_LinkEStatoPassoPasso_SiFermaAlPrimoRifiuto()
    {
        var h = new FakeAzureHandler()
            .On(HttpMethod.Post, "workitemsbatch", Batch)
            .On(HttpMethod.Get, "/states", States)
            .On(HttpMethod.Get, "$expand=relations", """{"id":81018,"relations":[]}""")
            .On(HttpMethod.Get, "/comments", """{"comments":[{"id":5,"text":"<div>Bug risolto dalla revisione r14000 del ramo core19_feature.</div>"},{"id":6,"text":"nota di un collega"}]}""")
            .On(HttpMethod.Delete, "/comments/5", "")
            .On(HttpMethod.Patch, "workitems/81018?api-version", "{}");
        var store = new AzureStore(Ready(), new HttpClient(h));

        var msg = WorkItemText.WithHeader("fix timeout", Bug);
        var summary = await store.AfterCommitAsync(new AzureStore.CommitInfo(14121, msg, "andrea", "core19_feature", "core19", "https://svn/b?p=14121", "Resolved", TargetId: 81018), Ct);

        var patches = h.Calls.Where(c => c.Method == HttpMethod.Patch).Select(c => JsonNode.Parse(c.Body)!.AsArray()).ToList();
        Assert.Equal(4, patches.Count); // Active, Resolved, link, commento: prima lo stato
        Assert.Equal(["Active", "Resolved"], patches.Take(2).Select(p => p[0]!["value"]!.GetValue<string>()));
        Assert.Equal("SVN r14121 su core19_feature (da core19) · andrea · fix timeout", patches[2].Last()!["value"]!["attributes"]!["comment"]!.GetValue<string>());
        Assert.Equal("Bug risolto dalla revisione r14121 del ramo core19_feature.", patches[3][0]!["value"]!.GetValue<string>());
        Assert.Contains("/comments/5?", Assert.Single(h.Calls, c => c.Method == HttpMethod.Delete).Url);   // solo il nostro commento vecchio
        Assert.Contains("#81018", summary);
    }

    [Fact]
    public async Task SenzaCollegaLaRevisione_NessunaModificaAiCollegamenti()
    {
        var h = new FakeAzureHandler();
        var store = new AzureStore(Ready(), new HttpClient(h));

        var summary = await store.AfterCommitAsync(new AzureStore.CommitInfo(1, WorkItemText.WithHeader("x", Bug), "a", "b", "", "u", LinkRev: false, Comment: false), Ct);

        Assert.Null(summary);
        Assert.Empty(h.Calls);
    }

    [Fact]
    public async Task MessaggioDiMerge_ILinkNelCorpoNonToccanoNessunWorkItem()
    {
        var task = Bug with { Id = 81020, Type = "Task", Url = WorkItemText.Url("azienda", "IDC", 81020) };
        var msg = SVNAssist.Stores.MergeStore.MergeCommitMessage([5, 6],
        [
            new(5, "andrea", string.Empty, WorkItemText.WithHeader("a", Bug), []),
            new(6, "andrea", string.Empty, WorkItemText.WithHeader("b", task), []),
        ], "branches/x");
        var h = new FakeAzureHandler();
        var store = new AzureStore(Ready(), new HttpClient(h));

        Assert.Equal(2, WorkItemText.IdsIn(msg).Count);
        Assert.Empty(WorkItemText.LinkedIds(msg));
        Assert.Empty(WorkItemText.LinkedIds("intro\n\n" + Bug.Url));
        Assert.DoesNotContain(task.Id, WorkItemText.LinkedIds(WorkItemText.Header(Bug) + "\n\n" + task.Url));
        Assert.Null(await store.AfterCommitAsync(new AzureStore.CommitInfo(7, msg, "a", "b", "", "u", "Closed", TargetId: 81018), Ct));
        Assert.Empty(h.Calls);
        // collegato a mano un work item gia' citato nel corpo: l'intestazione si aggiunge e vale solo quello
        Assert.Equal([81018], WorkItemText.LinkedIds(WorkItemText.WithHeader(msg, Bug)));
    }

    [Fact]
    public async Task StatoDopoIlCommit_SoloAlWorkItemPerCuiEScelto()
    {
        const string two = """
            {"value":[{"id":81018,"fields":{"System.WorkItemType":"Bug","System.Title":"Uno","System.State":"New"}},
                      {"id":81020,"fields":{"System.WorkItemType":"Task","System.Title":"Due","System.State":"New"}}]}
            """;
        var h = new FakeAzureHandler().On(HttpMethod.Post, "workitemsbatch", two).On(HttpMethod.Get, "/states", States)
            .On(HttpMethod.Patch, "workitems/", "{}");
        var store = new AzureStore(Ready(), new HttpClient(h));
        await store.RefreshReadyAsync(Ct);
        var msg = (await store.LinkAsync(81018, "x", Ct))!;
        await store.OnMessageChangedAsync(msg, Ct);
        store.SetTargetState("Closed");
        msg = (await store.LinkAsync(81020, msg, Ct))!;
        await store.OnMessageChangedAsync(msg, Ct);

        Assert.Equal([81018, 81020], WorkItemText.LinkedIds(msg));
        Assert.Equal(string.Empty, store.GetSnapshot().TargetState); // la tendina ora e' del secondo: la scelta del primo si azzera
        store.SetTargetState("Closed");
        var target = store.TakeTargetState();
        h.Calls.Clear();
        await store.AfterCommitAsync(new AzureStore.CommitInfo(1, msg, "a", "b", "", "u", target.State, LinkRev: false, target.Id, Comment: false), Ct);

        var patched = h.Calls.Where(c => c.Method == HttpMethod.Patch).ToList();
        Assert.NotEmpty(patched);
        Assert.All(patched, c => Assert.Contains("workitems/81020?", c.Url));

        // tolto dal messaggio il work item della scelta, la scelta sparisce
        store.SetTargetState("Closed");
        await store.OnMessageChangedAsync(WorkItemText.WithoutHeader(msg, 81020), Ct);
        Assert.Equal(string.Empty, store.GetSnapshot().TargetState);
        Assert.NotEmpty(store.GetSnapshot().States); // la tendina passa al work item rimasto nel messaggio (81018)
    }

    [Fact]
    public async Task StatiDelTipo_ElencoVuoto_SiLeggonoDallaSchedaDelTipo()
    {
        var h = new FakeAzureHandler().On(HttpMethod.Get, "/states", """{"value":[]}""")
            .On(HttpMethod.Get, "workitemtypes/Specifica?", """{"states":[{"name":"Proposed","category":"Proposed"},{"name":"Active","category":"InProgress"},{"name":"Closed","category":"Completed"}]}""");
        var client = new AzureDevOpsClient(new HttpClient(h));
        var states = await client.StatesAsync(S, "Specifica", Ct);
        Assert.Equal(["Proposed", "Active", "Closed"], states.Select(x => x.Name).ToArray());
    }

    [Fact]
    public async Task AzureLentoORispostaNonValida_ErroreDiAzure_AnnulloDellUtenteResta()
    {
        var slow = new AzureDevOpsClient(new HttpClient(new HangingHandler()), timeout: TimeSpan.FromMilliseconds(50));
        await Assert.ThrowsAsync<AzureDevOpsException>(() => slow.GetAsync(S, [1], Ct));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => slow.GetAsync(S, [1], new CancellationToken(true)));

        var bad = new FakeAzureHandler().On(HttpMethod.Post, "workitemsbatch", "{non json");
        await Assert.ThrowsAsync<AzureDevOpsException>(() => new AzureDevOpsClient(new HttpClient(bad)).GetAsync(S, [1], Ct));
    }

    private sealed class HangingHandler : HttpMessageHandler
    {
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            await Task.Delay(Timeout.Infinite, ct);
            throw new InvalidOperationException();
        }
    }

    [Fact]
    public async Task Tendina_ElencoVuotoENumeroInesistente_NonSiRichiedonoAOgniTasto()
    {
        var h = new FakeAzureHandler().On(HttpMethod.Post, "wiql", """{"workItems":[]}""").On(HttpMethod.Post, "workitemsbatch", """{"value":[]}""");
        var store = new AzureStore(Ready(), new HttpClient(h));

        await store.SuggestAsync("9999", Ct);
        await store.SuggestAsync("9999", Ct);

        Assert.Equal(2, h.Calls.Count); // una wiql e una lettura del 9999
    }

    [Fact]
    public async Task Link_TestoScrittoIntanto_Resta_DopoUnCommitSiScarta()
    {
        var h = new FakeAzureHandler().On(HttpMethod.Post, "workitemsbatch", Batch).On(HttpMethod.Get, "/states", States)
            .On(HttpMethod.Patch, "validateOnly=true", "{}");
        var store = new AzureStore(Ready(), new HttpClient(h));
        await store.RefreshReadyAsync(Ct);

        Assert.EndsWith("\n\nfix e altro", await store.LinkAsync(81018, "fix", Ct, () => "fix e altro"));

        var during = new AzureStore(Ready(), new HttpClient(h));
        await during.RefreshReadyAsync(Ct);
        during.Changed += () => { if (during.GetSnapshot().Busy) during.TakeTargetState(); }; // commit mentre si cerca
        Assert.Null(await during.LinkAsync(81018, "x", Ct));
        Assert.Empty(during.GetSnapshot().States);
    }

    [Theory]
    [InlineData("Closed", false)]
    [InlineData("Active", true)]
    public async Task RientroDelRamo_NienteChiusuraPerUnWorkItemGiaChiuso(string state, bool proposed)
    {
        var h = new FakeAzureHandler().On(HttpMethod.Post, "workitemsbatch", Batch.Replace("\"New\"", $"\"{state}\"")).On(HttpMethod.Get, "/states", States);
        var store = new AzureStore(Ready(), new HttpClient(h));
        await store.RefreshReadyAsync(Ct);

        await store.ProposeMergeCloseAsync(81018, "f", "trunk", Ct);

        Assert.Equal(proposed, store.GetSnapshot().MergeClose is not null);
    }

    [Fact]
    public async Task PreparaLaChiusura_ChiusoDopoLaProposta_NonSiRiapre()
    {
        var state = "Active";
        var h = new FakeAzureHandler().OnDynamic(HttpMethod.Post, "workitemsbatch", () => Batch.Replace("\"New\"", $"\"{state}\""))
            .On(HttpMethod.Get, "/states", States).On(HttpMethod.Patch, "validateOnly=true", "{}");
        var store = new AzureStore(Ready(), new HttpClient(h));
        await store.RefreshReadyAsync(Ct);
        await store.ProposeMergeCloseAsync(81018, "f", "trunk", Ct);
        state = "Closed";

        Assert.NotNull(await store.PrepareMergeCloseAsync("merge", Ct));

        Assert.Equal(string.Empty, store.GetSnapshot().TargetState);
    }

    [Fact]
    public async Task Risposta401_InvalidaIlToken()
    {
        var tokens = new CountingTokens();
        var h = new FakeAzureHandler().On(HttpMethod.Post, "workitemsbatch", "{}", HttpStatusCode.Unauthorized);

        await Assert.ThrowsAsync<AzureDevOpsException>(() => new AzureDevOpsClient(new HttpClient(h), tokens).GetAsync(S, [1], Ct));

        Assert.Equal(1, tokens.Invalidated);
    }

    private sealed class CountingTokens : IAzureTokens
    {
        internal int Invalidated;
        public Task<System.Net.Http.Headers.AuthenticationHeaderValue> HeaderAsync(AzureSettings s, CancellationToken ct) => new PatTokens().HeaderAsync(s, ct);
        public Task<string> SignInAsync(AzureSettings s, CancellationToken ct) => Task.FromResult(string.Empty);
        public void Invalidate() => Invalidated++;
    }

    [Fact]
    public async Task Spenta_NessunaChiamata()
    {
        var h = new FakeAzureHandler();
        var store = new AzureStore(new StubSettings(), new HttpClient(h));

        Assert.Null(await store.AfterCommitAsync(new AzureStore.CommitInfo(1, WorkItemText.WithHeader("x", Bug), "a", "b", "", "u"), Ct));
        await store.OnMessageChangedAsync("fix #810", Ct);
        Assert.Empty(h.Calls);
        Assert.False(store.GetSnapshot().Ready);
    }

    [Fact]
    public void ParseCopySource_LaCartellaDelRamo()
    {
        const string xml = """
            <log><logentry revision="14000"><paths>
            <path action="A" kind="dir" copyfrom-path="/branches/core19" copyfrom-rev="13990">/branches/core19_feature_81018</path>
            <path action="M" kind="file">/branches/core19_feature_81018/x.txt</path>
            </paths></logentry></log>
            """;

        Assert.Equal("/branches/core19", SvnService.ParseCopySource(xml));
        Assert.Null(SvnService.ParseCopySource("<log/>"));
    }
}

public class AzureKeepHeadersTests
{
    private static readonly WorkItemInfo Bug = new(81018, "Bug", "Parametri AI", "Active", WorkItemText.Url("azienda", "IDC", 81018));

    [Fact]
    public void AiRiscriveIlMessaggio_LIntestazioneRestaInCima()
    {
        var before = WorkItemText.WithHeader("bozza", Bug);

        Assert.Equal(WorkItemText.Header(Bug) + "\n\nfix: timeout connessione", WorkItemText.KeepHeaders(before, "fix: timeout connessione"));
        // l'AI ha copiato o spostato l'intestazione: una sola, in cima
        Assert.Equal(WorkItemText.Header(Bug) + "\n\nfix: x", WorkItemText.KeepHeaders(before, "fix: x\n" + WorkItemText.Header(Bug)));
        Assert.Equal("solo ai", WorkItemText.KeepHeaders("bozza senza work item", "solo ai"));
    }
}

[Collection("Loc")]
public class AzureAuthTests
{
    [Fact]
    public void ParseCliToken_ScadenzaDaExpiresOn()
    {
        var (token, expires) = AzureTokens.ParseCliToken("""{"accessToken":"eyJ","expiresOn":"2026-11-26 22:10:00.000000","expires_on":1795727400,"tokenType":"Bearer"}""");

        Assert.Equal("eyJ", token);
        Assert.Equal(DateTimeOffset.FromUnixTimeSeconds(1795727400), expires);
        Assert.Throws<AzureDevOpsException>(() => AzureTokens.ParseCliToken("{}"));
    }

    [Fact]
    public void CliError_MessaggiComprensibili()
    {
        Assert.Contains("Installa Azure CLI", AzureTokens.CliError("'az' is not recognized as an internal or external command"));
        Assert.Contains("az login", AzureTokens.CliError("ERROR: Please run 'az login' to setup account."));
    }

    private static readonly AzureSettings Cli = new(true, "https://dev.azure.com/a", "P", "", Auth: "cli");

    [Fact]
    public async Task CliToken_UnaSolaRichiesta_ErroreRicordatoUnMinuto_InvalidateLoDimentica()
    {
        var calls = 0;
        var now = DateTimeOffset.UtcNow;
        var reply = new TaskCompletionSource<(string, DateTimeOffset)>();
        var tokens = new AzureTokens(cliToken: _ => { Interlocked.Increment(ref calls); return reply.Task; }, clock: () => now);

        var a = tokens.HeaderAsync(Cli, CancellationToken.None);
        var b = tokens.HeaderAsync(Cli, CancellationToken.None);
        reply.SetException(new AzureDevOpsException(null, "no", "cli-login"));
        await Assert.ThrowsAsync<AzureDevOpsException>(() => a);
        await Assert.ThrowsAsync<AzureDevOpsException>(() => b);
        await Assert.ThrowsAsync<AzureDevOpsException>(() => tokens.HeaderAsync(Cli, CancellationToken.None));
        Assert.Equal(1, calls);

        reply = new TaskCompletionSource<(string, DateTimeOffset)>();
        reply.SetResult(("t", now.AddHours(1)));
        now = now.AddSeconds(61);
        Assert.Equal("t", (await tokens.HeaderAsync(Cli, CancellationToken.None)).Parameter);
        await tokens.HeaderAsync(Cli, CancellationToken.None);
        Assert.Equal(2, calls);
        tokens.Invalidate();
        await tokens.HeaderAsync(Cli, CancellationToken.None);
        Assert.Equal(3, calls);
    }

    [Fact]
    public async Task CliToken_SiAnnullaSoloQuandoNessunoAspettaPiu()
    {
        var shared = CancellationToken.None;
        var started = new TaskCompletionSource();
        var tokens = new AzureTokens(cliToken: async ct => { shared = ct; started.SetResult(); await Task.Delay(Timeout.Infinite, ct); return default; });
        using var first = new CancellationTokenSource();
        using var second = new CancellationTokenSource();
        var a = tokens.HeaderAsync(Cli, first.Token);
        var b = tokens.HeaderAsync(Cli, second.Token);
        await started.Task;

        first.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => a);
        Assert.False(shared.IsCancellationRequested);
        second.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => b);
        Assert.True(shared.IsCancellationRequested);
    }

    [Fact]
    public async Task RunCli_TempoScaduto_ChiudeAncheIProcessiFigli()
    {
        var marker = "az-" + Guid.NewGuid().ToString("N");
        // un cmd dentro un cmd, come az.cmd: se resta vivo scrive il file
        var psi = new System.Diagnostics.ProcessStartInfo("cmd.exe", $"/d /c cmd /d /c \"ping -n 4 127.0.0.1 >nul & echo x>{marker}\"")
        { WorkingDirectory = Path.GetTempPath() };

        var ex = await Assert.ThrowsAsync<AzureDevOpsException>(() => AzureTokens.RunCliAsync(psi, TimeSpan.FromMilliseconds(500), CancellationToken.None));
        await Task.Delay(TimeSpan.FromSeconds(5));

        Assert.NotEqual("cli-missing", ex.Code);
        Assert.False(File.Exists(Path.Combine(Path.GetTempPath(), marker)));
    }

    [Theory]
    [InlineData("pat", "", "", false)]
    [InlineData("pat", "x", "", true)]
    [InlineData("cli", "", "", true)]
    [InlineData("sso", "", "", false)]
    [InlineData("sso", "", "client-id", true)]
    public void Configured_SecondoIlModoDiAccesso(string auth, string pat, string clientId, bool configured)
        => Assert.Equal(configured, new AzureSettings(true, "https://dev.azure.com/a", "P", pat, Auth: auth, ClientId: clientId).Configured);

    [Fact]
    public void Console_AzureCli()
    {
        Assert.Equal(("cmd.exe", "/k az login --allow-no-subscriptions"), ConsoleLauncher.Build(ConsoleCommand.AzureLogin));
        Assert.Contains("installazurecliwindowszipx64", ConsoleLauncher.Build(ConsoleCommand.InstallAzureCli).Arguments);
        Assert.DoesNotContain("\"", ConsoleLauncher.InstallAzureScript); // sta dentro -Command "..."
    }

    /// <summary>Scarica davvero lo ZIP (~100 MB): solo dove SVNASSIST_TEST_AZ=1 (passo dedicato della CI).</summary>
    [Fact]
    public async Task InstallAzureScript_Vero_ScaricaEParte()
    {
        if (!OperatingSystem.IsWindows() || Environment.GetEnvironmentVariable("SVNASSIST_TEST_AZ") != "1")
            return;
        var local = Directory.CreateTempSubdirectory("SVNAssist az ").FullName;
        var result = await new ProcessRunner().RunAsync("powershell.exe", ["-NoProfile", "-Command", ConsoleLauncher.InstallAzureScript], null, CancellationToken.None,
            environment: new Dictionary<string, string> { ["LOCALAPPDATA"] = local });
        Assert.True(result.ExitCode == 0, result.StandardError);
        Assert.Contains("azure-cli", result.StandardOutput);
        Assert.True(File.Exists(Path.Combine(local, "SVNAssist", "az", "bin", "az.cmd")));
    }

    [Fact]
    public void AzureCli_SenzaInstallazione_UsaQuellaDellaCartellaUtente()
    {
        if (SvnLocator.FindExecutable("az.cmd") is not null)
            return; // PC (o CI) con Azure CLI installata: ha la precedenza
        var dir = Directory.CreateTempSubdirectory("SVNAssist az ").FullName;
        try
        {
            Assert.Equal("az version", AzureCli.Command("version", dir));
            Directory.CreateDirectory(Path.Combine(dir, "bin"));
            var az = Path.Combine(dir, "bin", "az.cmd");
            File.WriteAllText(az, "");
            Assert.Equal($"\"\"{az}\" version\"", AzureCli.Command("version", dir));
        }
        finally { Directory.Delete(dir, true); }
    }
}

[Collection("Loc")]
public class AzureFixTests
{
    [Theory]
    [InlineData("org", "cli-missing", "cli", "install")]
    [InlineData("org", "cli-login", "cli", "login")]
    [InlineData("org", "auth", "cli", "login")]
    [InlineData("org", "auth", "sso", "signin")]
    [InlineData("org", "auth", "pat", "patpage")]
    [InlineData("org", "sso-clientid", "sso", "")]
    [InlineData("write", "forbidden", "pat", "patpage")]
    [InlineData("write", "forbidden", "cli", "")]
    [InlineData("read", "forbidden", "sso", "")]
    public void FixFor_DaQuiOAChiChiedere(string check, string code, string auth, string action)
    {
        var fix = AzureStore.FixFor(check, code, auth);

        Assert.NotNull(fix);
        Assert.Equal(action, fix!.Action);
        Assert.NotEmpty(fix.Text);
        if (action is "install" or "login")
            Assert.StartsWith(action == "install" ? string.Empty : "az login", fix.Command); // install: solo il pulsante, niente comando da copiare
    }

    [Fact]
    public void CliCode_DaStderr()
    {
        Assert.Equal("cli-missing", AzureTokens.CliCode("'az' is not recognized as an internal or external command"));
        Assert.Equal("cli-login", AzureTokens.CliCode("ERROR: Please run 'az login' to setup account."));
        Assert.Equal("auth", AzureTokens.CliCode("ERROR: something else"));
    }
}
