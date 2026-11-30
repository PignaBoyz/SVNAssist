using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;

namespace SVNAssist.Services;

/// <summary>
/// Provider AI per endpoint compatibili con OpenAI Chat Completions
/// (GitHub Models, OpenAI, Azure OpenAI, Ollama, LM Studio...).
/// </summary>
/// <remarks>
/// Perché REST generico e non l'SDK OpenAI?
/// - Funziona con qualsiasi provider compatibile
/// - Nessuna dipendenza aggiuntiva da NuGet
///
/// <see cref="HttpClient"/> viene iniettato come singleton: non va creato per ogni
/// chiamata (rischio socket exhaustion). L'header <c>Authorization</c> è impostato
/// <b>per singola richiesta</b>, non sui <c>DefaultRequestHeaders</c> del client condiviso,
/// così più istanze non si sovrascrivono a vicenda.
/// </remarks>
public class AiService : AiServiceBase, IReportsModel
{
    private readonly HttpClient _httpClient;
    private readonly string _endpoint;
    private readonly string _model;

    /// <summary>Modello configurato (vuoto = il predefinito del provider, non noto): la UI lo scrive accanto al messaggio generato.</summary>
    public string? LastModelUsed => string.IsNullOrWhiteSpace(_model) ? null : _model;
    private readonly string _apiKey;

    /// <summary>Crea il provider OpenAI-compatibile.</summary>
    /// <param name="httpClient">Client HTTP singleton condiviso.</param>
    /// <param name="endpoint">URL completo dell'endpoint Chat Completions.</param>
    /// <param name="model">Nome del modello (es. <c>gpt-4o-mini</c>).</param>
    /// <param name="apiKey">
    /// Inviata come <c>Authorization: Bearer</c>. Se vuota, nessun header
    /// (utile per endpoint locali come Ollama).
    /// </param>
    public AiService(HttpClient httpClient, string endpoint, string model, string apiKey)
    {
        _httpClient = httpClient;
        _endpoint = endpoint;
        _model = model;
        _apiKey = apiKey;
    }

    /// <summary>Attesa iniettabile dai test per i retry 429.</summary>
    internal Func<TimeSpan, CancellationToken, Task> DelayAsync { get; set; } = Task.Delay;

    /// <summary>Endpoint di Gemini (stesso percorso OpenAI-compatibile): serve per nominare il provider e il consumo.</summary>
    internal bool IsGemini => AiServiceFactory.IsGeminiEndpoint(_endpoint);

    /// <inheritdoc />
    public override AiLimits Limits => IsGemini ? AiLimits.Gemini
        : AiServiceFactory.IsGitHubModelsEndpoint(_endpoint) ? AiLimits.GitHubModels
        : AiLimits.OpenAiCompatible;

    /// <inheritdoc />
    protected override Task<string> CompleteAsync(string systemPrompt, string userMessage, CancellationToken ct)
    {
        EnsureSafeEndpoint(_endpoint, _apiKey);
        return CallChatCompletionsAsync(systemPrompt, userMessage, ct, allowRetryOnLimit: true);
    }

    /// <summary>
    /// Una chiave inviata in chiaro (<c>http://</c>) a un host remoto sarebbe leggibile da chiunque sul percorso:
    /// si rifiuta, salvo endpoint locali (loopback, es. Ollama) dove non esce dalla macchina.
    /// </summary>
    /// <exception cref="InvalidOperationException">Chiave configurata con un endpoint http non loopback.</exception>
    internal static void EnsureSafeEndpoint(string endpoint, string apiKey)
    {
        if (string.IsNullOrWhiteSpace(apiKey))
            return;

        if (!Uri.TryCreate(endpoint, UriKind.Absolute, out var uri))
            throw new InvalidOperationException(Loc.T("L'endpoint AI \"{0}\" non è un URL valido.", endpoint));

        if (uri.Scheme == Uri.UriSchemeHttps)
            return;

        var isLoopback = uri.IsLoopback
                         || string.Equals(uri.Host, "localhost", StringComparison.OrdinalIgnoreCase)
                         || uri.Host.EndsWith(".localhost", StringComparison.OrdinalIgnoreCase);
        if (uri.Scheme != Uri.UriSchemeHttp || !isLoopback)
            throw new InvalidOperationException(
                Loc.T("Rifiuto di inviare la chiave API a {0} con una connessione non cifrata ({1}://). " +
                      "Usa un endpoint https:// (le sole eccezioni sono gli endpoint locali come http://localhost).", uri.Host, uri.Scheme));
    }

    /// <remarks>
    /// Formato OpenAI: <c>{ model, max_tokens, messages: [system, user] }</c>.
    /// <c>max_tokens: 500</c>: abbastanza per titolo e corpo, senza lasciar divagare il modello.
    /// </remarks>
    private async Task<string> CallChatCompletionsAsync(
        string systemPrompt,
        string userMessage,
        CancellationToken ct,
        bool allowRetryOnLimit,
        int rateLimitRetriesLeft = 2)
    {
        var requestBody = new
        {
            model = _model,
            max_tokens = Limits.MaxResponseTokens,
            messages = new[]
            {
                new { role = "system", content = systemPrompt },
                new { role = "user", content = userMessage },
            },
        };

        using var request = new HttpRequestMessage(HttpMethod.Post, _endpoint)
        {
            Content = new StringContent(JsonSerializer.Serialize(requestBody), Encoding.UTF8, "application/json"),
        };

        if (!string.IsNullOrWhiteSpace(_apiKey))
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _apiKey);

        using var response = await _httpClient.SendAsync(request, ct);
        var responseJson = await response.Content.ReadAsStringAsync(ct);

        if (!response.IsSuccessStatusCode)
        {
            if (rateLimitRetriesLeft > 0 && response.StatusCode == HttpStatusCode.TooManyRequests)
            {
                var wait = RetryAfterDelay(response.Headers.RetryAfter, attempt: 3 - rateLimitRetriesLeft);
                await DelayAsync(wait, ct);
                return await CallChatCompletionsAsync(systemPrompt, userMessage, ct, allowRetryOnLimit, rateLimitRetriesLeft - 1);
            }

            if (allowRetryOnLimit && IsTokenLimitError(response.StatusCode, responseJson))
            {
                var reducedMessage = TrimToMaxChars(userMessage, Math.Min(MaxUserMessageChars / 2, Math.Max(2000, userMessage.Length / 2)));
                return await CallChatCompletionsAsync(systemPrompt, reducedMessage, ct, allowRetryOnLimit: false, rateLimitRetriesLeft);
            }

            // Il corpo d'errore del server può citare la chiave (es. "invalid key: sk-..."): la si oscura.
            var hint = response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden && AiServiceFactory.IsGitHubModelsEndpoint(_endpoint)
                ? Loc.T(" Il token GitHub (anche quello di gh) potrebbe non avere il permesso per GitHub Models: crea un token con permesso models:read e incollalo nella procedura guidata (Extensions > SVNAssist > Change AI Provider).")
                : string.Empty;
            throw new HttpRequestException(
                $"AI API error {(int)response.StatusCode} {response.StatusCode}: {RedactSecret(responseJson)}{hint}");
        }

        var contentType = response.Content.Headers.ContentType?.MediaType;
        var notJson = contentType is not null && !contentType.Contains("json", StringComparison.OrdinalIgnoreCase);
        if (!notJson)
        {
            try
            {
                var text = ParseCompletionResponse(responseJson);
                AddUsage(ReadUsage(responseJson));
                return text;
            }
            catch (Exception ex) when (ex is JsonException or KeyNotFoundException)
            {
                notJson = true; // risposta vuota/troncata ("0", testo, HTML): spesso richiesta troppo grande
            }
        }

        // Prima causa probabile: contesto/dimensione della richiesta. Un solo nuovo tentativo con il messaggio dimezzato.
        if (allowRetryOnLimit)
            return await CallChatCompletionsAsync(systemPrompt, TrimToMaxChars(userMessage, Math.Max(2000, userMessage.Length / 2)), ct, allowRetryOnLimit: false, rateLimitRetriesLeft);

        throw NotJson(response.StatusCode, responseJson);
    }

    private static TimeSpan RetryAfterDelay(RetryConditionHeaderValue? retryAfter, int attempt)
    {
        if (retryAfter?.Delta is { } delta && delta > TimeSpan.Zero)
            return delta > TimeSpan.FromSeconds(10) ? TimeSpan.FromSeconds(10) : delta;
        if (retryAfter?.Date is { } date)
        {
            var d = date - DateTimeOffset.UtcNow;
            if (d > TimeSpan.Zero)
                return d > TimeSpan.FromSeconds(10) ? TimeSpan.FromSeconds(10) : d;
        }

        return TimeSpan.FromSeconds(attempt <= 1 ? 2 : 4);
    }

    private HttpRequestException NotJson(HttpStatusCode status, string body)
    {
        var clean = RedactSecret(body).Replace('\n', ' ').Replace('\r', ' ').Trim();
        var snippet = clean.Length > 200 ? clean[..200] + "..." : clean;
        return new HttpRequestException(Loc.T("L'endpoint AI ha risposto (HTTP {0}) con una risposta vuota o troncata (di solito richiesta troppo grande per il modello): riprova o scegli un modello con più contesto. Inizio della risposta: \"{1}\"", (int)status, snippet));
    }

    private string RedactSecret(string text)
        => string.IsNullOrWhiteSpace(_apiKey) ? text : text.Replace(_apiKey, "***", StringComparison.Ordinal);

    /// <summary>Estrae <c>choices[0].message.content</c> dalla risposta JSON.</summary>
    private static string ParseCompletionResponse(string responseJson)
    {
        using var doc = JsonDocument.Parse(responseJson);
        if (doc.RootElement.ValueKind != JsonValueKind.Object || !doc.RootElement.TryGetProperty("choices", out var choices) || choices.ValueKind != JsonValueKind.Array)
            throw new JsonException("not a chat completion");
        if (choices.GetArrayLength() == 0)
            throw new InvalidOperationException(Loc.T("La risposta AI non contiene alcun messaggio."));

        var messageContent = choices[0].GetProperty("message").GetProperty("content").GetString();

        return messageContent?.Trim()
            ?? throw new InvalidOperationException(Loc.T("Il contenuto del messaggio AI è null."));
    }

    /// <summary>Campo <c>usage</c> (prompt_tokens/completion_tokens) e <c>model</c> della risposta; solo token, nessun prezzo. Null se assenti.</summary>
    internal static AiUsage? ReadUsage(string responseJson)
    {
        try
        {
            using var doc = JsonDocument.Parse(responseJson);
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object || !root.TryGetProperty("usage", out var u) || u.ValueKind != JsonValueKind.Object)
                return null;
            long Num(string n) => u.TryGetProperty(n, out var v) && v.ValueKind == JsonValueKind.Number && v.TryGetInt64(out var l) ? l : 0;
            var model = root.TryGetProperty("model", out var m) && m.ValueKind == JsonValueKind.String ? AiModelIds.StripModelsPrefix(m.GetString()) : null;
            return new AiUsage(string.IsNullOrWhiteSpace(model) ? null : model, Num("prompt_tokens"), Num("completion_tokens"));
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static bool IsTokenLimitError(HttpStatusCode statusCode, string responseJson)
    {
        if (statusCode == HttpStatusCode.RequestEntityTooLarge)
            return true;

        return responseJson.Contains("tokens_limit_reached", StringComparison.OrdinalIgnoreCase)
               || responseJson.Contains("Request body too large", StringComparison.OrdinalIgnoreCase)
               || responseJson.Contains("exceeds the maximum number of tokens", StringComparison.OrdinalIgnoreCase)
               || responseJson.Contains("token count exceeds", StringComparison.OrdinalIgnoreCase)
               || responseJson.Contains("maximum context length", StringComparison.OrdinalIgnoreCase);
    }
}
