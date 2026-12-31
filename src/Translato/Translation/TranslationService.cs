using Translato.Core;

namespace Translato.Translation;

public sealed class TranslationOutcome
{
    public required string[] Texts { get; init; }
    public required bool[] Failed { get; init; }
    public string? Error { get; init; }
    public bool Quota { get; init; }
    public string ProviderName { get; init; } = "";
}

public sealed class TranslationService(string freeServer = MyMemoryTranslator.DefaultServer, Func<string, AppSettings, ITranslator>? create = null)
{
    private readonly TranslationCache _cache = new(3000);
    private readonly TranslationCache _contextCache = new(1000);
    private readonly object _gate = new();

    public static string ModelFor(AppSettings s, ProviderInfo p) =>
        s.Models.TryGetValue(p.Id, out var m) && !string.IsNullOrWhiteSpace(m) ? m : p.DefaultModel ?? "";

    public static string UrlFor(AppSettings s, ProviderInfo p) => p.Id switch
    {
        "libre" => string.IsNullOrWhiteSpace(s.LibreUrl) ? p.DefaultUrl! : s.LibreUrl,
        "ollama" => string.IsNullOrWhiteSpace(s.OllamaUrl) ? p.DefaultUrl! : s.OllamaUrl,
        "custom" => string.IsNullOrWhiteSpace(s.CustomUrl) ? p.DefaultUrl! : s.CustomUrl,
        _ => p.DefaultUrl ?? "",
    };

    public static ITranslator Create(string providerId, AppSettings s)
    {
        var p = ProviderCatalog.Get(providerId);
        var key = p.Has(ProviderFields.Key) ? Secrets.Load(p.Id) : null;
        if (p.NeedsKey && string.IsNullOrWhiteSpace(key))
            throw new TranslationException(Loc.F("err.noKey", p.Name));
        var model = ModelFor(s, p);
        return p.Id switch
        {
            "deepl" => new DeepLTranslator(key!),
            "azure" => new AzureTranslator(key!, s.AzureRegion),
            "google" => new GoogleCloudTranslator(key!),
            "libre" => new LibreTranslator(UrlFor(s, p), key),
            "openai" => new OpenAiCompatibleTranslator("https://api.openai.com/v1", key, model),
            "openrouter" => new OpenAiCompatibleTranslator("https://openrouter.ai/api/v1", key, model, openRouter: true),
            "ollama" => new OpenAiCompatibleTranslator(UrlFor(s, p).TrimEnd('/') + "/v1", null, model),
            "custom" => new OpenAiCompatibleTranslator(UrlFor(s, p), key, model),
            "anthropic" => new AnthropicTranslator(key!, model),
            "gemini" => new GeminiTranslator(key!, model),
            _ => new MyMemoryTranslator(s.MyMemoryEmail),
        };
    }

    private DateTime _warmedAt;

    public void Warmup()
    {
        if (FakeDelay != null || DateTime.UtcNow - _warmedAt < TimeSpan.FromSeconds(45)) return;
        _warmedAt = DateTime.UtcNow;
        string? host;
        try
        {
            host = HostFor(SettingsStore.Current.Provider);
        }
        catch
        {
            return;
        }
        if (host == null) return;
        _ = Task.Run(async () =>
        {
            try
            {
                using var req = new HttpRequestMessage(HttpMethod.Head, host);
                using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(5));
                using var resp = await Http.Client.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, cts.Token);
            }
            catch
            {
            }
        });
    }

    private static string? HostFor(string providerId) => providerId switch
    {
        "deepl" => (Secrets.Load("deepl") ?? "").TrimEnd().EndsWith(":fx", StringComparison.Ordinal) ? "https://api-free.deepl.com/" : "https://api.deepl.com/",
        "azure" => "https://api.cognitive.microsofttranslator.com/",
        "google" => "https://translation.googleapis.com/",
        "openai" => "https://api.openai.com/",
        "openrouter" => "https://openrouter.ai/",
        "anthropic" => "https://api.anthropic.com/",
        "gemini" => "https://generativelanguage.googleapis.com/",
        "mymemory" => "https://api.mymemory.translated.net/",
        _ => null,
    };

    public static bool HasFallback(string providerId) => providerId is not ("mymemory" or "ollama" or "custom" or "libre");

    public void ClearCache()
    {
        lock (_gate)
        {
            _cache.Clear();
            _contextCache.Clear();
        }
    }

    private static readonly int? FakeDelay =
        int.TryParse(Environment.GetEnvironmentVariable("TRANSLATO_FAKE_TRANSLATE"), out var ms) ? Math.Max(0, ms) : null;

    public static bool SupportsContext(string providerId) => providerId is "deepl" or "openai" or "openrouter" or "ollama" or "custom" or "anthropic" or "gemini";

    public async Task<TranslationOutcome> TranslateAsync(IReadOnlyList<string> texts, string src, string tgt, CancellationToken ct,
        IReadOnlyList<string>? context = null)
    {
        if (FakeDelay is { } delay)
        {
            await Task.Delay(delay, ct);
            return new TranslationOutcome
            {
                Texts = texts.Select(t => $"[{tgt}] {t}").ToArray(), Failed = new bool[texts.Count], ProviderName = "fake",
            };
        }
        var s = SettingsStore.Current;
        var provider = ProviderCatalog.Get(s.Provider);
        var result = new string[texts.Count];
        var failed = new bool[texts.Count];
        string? error = null;
        bool quota = false;
        bool useContext = context is { Count: > 0 } && SupportsContext(provider.Id);
        var cache = useContext ? _contextCache : _cache;
        var model = ModelFor(s, provider);
        var keys = texts.Select(t => (provider.Id, model, src, tgt, TranslationCache.Normalize(t))).ToArray();

        var todo = new List<string>();
        lock (_gate)
        {
            for (int i = 0; i < texts.Count; i++)
            {
                if (cache.TryGet(keys[i], out var hit)) result[i] = hit;
                else if (!todo.Contains(texts[i])) todo.Add(texts[i]);
            }
        }

        if (todo.Count > 0)
        {
            string?[]? done = null;
            string usedProvider = provider.Id;
            try
            {
                var translator = (create ?? Create)(provider.Id, s);
                done = useContext && translator is IContextTranslator withContext
                    ? await withContext.TranslateAsync(todo, src, tgt, context!, ct)
                    : await translator.TranslateAsync(todo, src, tgt, ct);
            }
            catch (Exception e) when (e is not OperationCanceledException || !ct.IsCancellationRequested)
            {
                error = $"{provider.Name}: {Describe(e)}";
                quota = IsQuota(e);
                Log.Write(error);
                done = (e as PartialTranslationException)?.Texts;
                if (done == null && s.FallbackToFree && HasFallback(provider.Id))
                {
                    usedProvider = "mymemory";
                    (done, var failure) = await FallbackAsync(todo, src, tgt, s.MyMemoryEmail, ct);
                    error += failure == null ? Loc.T("err.usedFallback") : $"; MyMemory: {Describe(failure)}";
                    quota = quota && failure != null && IsQuota(failure);
                }
            }

            var map = new Dictionary<string, string>();
            if (done != null && done.Length != todo.Count)
            {
                error = $"{provider.Name}: {Loc.T("err.countMismatch")}";
                Log.Write($"{error} ({done.Length} / {todo.Count})");
            }
            else if (done != null)
            {
                for (int k = 0; k < todo.Count; k++)
                    if (done[k] is { } text) map[todo[k]] = text;
                if (usedProvider == provider.Id)
                    lock (_gate)
                    {
                        for (int i = 0; i < texts.Count; i++)
                            if (map.TryGetValue(texts[i], out var tr)) cache.Set(keys[i], tr);
                    }
            }
            for (int i = 0; i < texts.Count; i++)
            {
                if (result[i] != null) continue;
                if (map.TryGetValue(texts[i], out var tr)) result[i] = tr;
                else
                {
                    result[i] = texts[i];
                    failed[i] = true;
                }
            }
        }

        return new TranslationOutcome { Texts = result, Failed = failed, Error = error, Quota = quota, ProviderName = provider.Name };
    }

    private static bool IsQuota(Exception e) => (e is PartialTranslationException p ? p.InnerException : e) is TranslationException { Quota: true };

    private async Task<(string?[] Texts, Exception? Error)> FallbackAsync(List<string> texts, string src, string tgt, string email, CancellationToken ct)
    {
        var keys = texts.Select(t => ("mymemory", "", src, tgt, TranslationCache.Normalize(t))).ToArray();
        var result = new string?[texts.Count];
        lock (_gate)
        {
            for (int i = 0; i < texts.Count; i++)
                if (_cache.TryGet(keys[i], out var hit)) result[i] = hit;
        }
        var missing = Enumerable.Range(0, texts.Count).Where(i => result[i] == null).ToList();
        if (missing.Count == 0) return (result, null);

        string?[]? fresh = null;
        Exception? error = null;
        try
        {
            fresh = await new MyMemoryTranslator(email, freeServer).TranslateAsync(missing.Select(i => texts[i]).ToList(), src, tgt, ct);
        }
        catch (Exception e) when (e is not OperationCanceledException || !ct.IsCancellationRequested)
        {
            error = e;
            fresh = (e as PartialTranslationException)?.Texts;
        }
        if (fresh != null)
            lock (_gate)
            {
                for (int k = 0; k < missing.Count; k++)
                {
                    if (fresh[k] is not { } text) continue;
                    result[missing[k]] = text;
                    _cache.Set(keys[missing[k]], text);
                }
            }
        return (result, error);
    }

    public static async Task<string> TestAsync(string providerId, CancellationToken ct)
    {
        var s = SettingsStore.Current;
        var tgt = s.TargetLang == "en" ? "ru" : s.TargetLang;
        var res = await Create(providerId, s).TranslateAsync(["Hello! The game has been saved."], "en", tgt, ct);
        return res[0];
    }

    public static string Describe(Exception e) => Secrets.Redact(e switch
    {
        TranslationException t => t.Message,
        PartialTranslationException p => Describe(p.InnerException!),
        TaskCanceledException => Loc.T("err.timeout"),
        HttpRequestException { InnerException: System.Net.Sockets.SocketException
        {
            SocketErrorCode: System.Net.Sockets.SocketError.ConnectionRefused or System.Net.Sockets.SocketError.HostNotFound
                or System.Net.Sockets.SocketError.NoData
        } } => Loc.T("err.refused"),
        HttpRequestException { HttpRequestError: HttpRequestError.SecureConnectionError } h => Loc.F("err.network", SecureConnection(h)),
        HttpRequestException h => Loc.F("err.network", h.Message),
        _ => e.Message,
    });

    private static string SecureConnection(HttpRequestException e)
    {
        var chain = new List<Exception>();
        for (Exception? x = e; x != null; x = x.InnerException) chain.Add(x);
        var all = string.Join(" ", chain.Select(x => x.Message));
        var hint = all.Contains("NotTimeValid", StringComparison.Ordinal) ? Loc.T("err.ssl.time")
            : chain.Any(x => x is System.Security.Authentication.AuthenticationException) && all.Contains("certificate", StringComparison.OrdinalIgnoreCase) ? Loc.T("err.ssl.cert")
            : chain.Any(x => x is IOException or System.Net.Sockets.SocketException) ? Loc.T("err.ssl.reset")
            : Loc.T("err.ssl.other");
        var detail = chain.Count > 1 ? chain[^1].Message.Trim() : e.Message.Trim();
        return $"{hint} ({detail})";
    }
}

public sealed class TranslationCache(int capacity)
{
    private readonly Dictionary<(string Provider, string Model, string Src, string Tgt, string Text), (string Value, long Used)> _items = new();
    private long _clock;

    public int Count => _items.Count;

    public static string Normalize(string text) =>
        string.Join(" ", text.Normalize(System.Text.NormalizationForm.FormC).Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

    public bool TryGet((string, string, string, string, string) key, out string value)
    {
        if (_items.TryGetValue(key, out var item))
        {
            _items[key] = (item.Value, ++_clock);
            value = item.Value;
            return true;
        }
        value = "";
        return false;
    }

    public void Set((string, string, string, string, string) key, string value)
    {
        _items[key] = (value, ++_clock);
        if (_items.Count <= capacity) return;
        foreach (var old in _items.OrderBy(e => e.Value.Used).Take(_items.Count - capacity * 3 / 4).Select(e => e.Key).ToList())
            _items.Remove(old);
    }

    public void Clear() => _items.Clear();
}
