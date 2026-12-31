using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json.Nodes;
using Translato.Core;

namespace Translato.Translation;

public sealed class TranslationException(string message, bool quota = false) : Exception(message)
{
    public bool Quota => quota;
}

internal static class Http
{
    public static readonly HttpClient Client = CreateClient();

    private static HttpClient CreateClient()
    {
        var c = new HttpClient(new SocketsHttpHandler
        {
            PooledConnectionLifetime = TimeSpan.FromMinutes(5),
            PooledConnectionIdleTimeout = TimeSpan.FromMinutes(4),
            MaxConnectionsPerServer = 12,
            AutomaticDecompression = DecompressionMethods.All,
            AllowAutoRedirect = false,
            SslOptions = new System.Net.Security.SslClientAuthenticationOptions
            {
                RemoteCertificateValidationCallback = RootCertificates.Validate,
            },
        })
        {
            Timeout = TimeSpan.FromSeconds(45),
            MaxResponseContentBufferSize = 8 * 1024 * 1024,
        };
        var asm = System.Reflection.Assembly.GetEntryAssembly() ?? typeof(Http).Assembly;
        var version = asm.GetName().Version?.ToString(3) ?? "1.0";
        c.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue("Translato", version));
        var repo = System.Reflection.CustomAttributeExtensions.GetCustomAttributes<System.Reflection.AssemblyMetadataAttribute>(asm)
            .FirstOrDefault(a => a.Key == "RepositoryUrl")?.Value;
        if (!string.IsNullOrWhiteSpace(repo)) c.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue($"(+{repo})"));
        return c;
    }

    public static Uri SafeUri(string url, bool carriesKey)
    {
        if (!Uri.TryCreate(url.Trim(), UriKind.Absolute, out var uri) || (uri.Scheme != "https" && uri.Scheme != "http"))
            throw new TranslationException(Loc.F("err.badUrl", url));
        if (uri.Scheme == "http" && !uri.IsLoopback && (carriesKey || !IsLocalNetwork(uri)))
            throw new TranslationException(Loc.T("err.httpsOnly"));
        return uri;
    }

    private static bool IsLocalNetwork(Uri uri)
    {
        if (IPAddress.TryParse(uri.Host.Trim('[', ']'), out var ip))
        {
            if (ip.IsIPv6LinkLocal || ip.IsIPv6UniqueLocal) return true;
            var b = ip.MapToIPv4().GetAddressBytes();
            return ip.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork &&
                   (b[0] == 10 || (b[0] == 172 && b[1] is >= 16 and <= 31) || (b[0] == 192 && b[1] == 168) || (b[0] == 169 && b[1] == 254));
        }
        var host = uri.Host.ToLowerInvariant();
        return !host.Contains('.') || host.EndsWith(".local") || host.EndsWith(".lan") || host.EndsWith(".home.arpa");
    }

    public static HttpRequestMessage PostJson(string url, JsonNode payload) => new(HttpMethod.Post, url)
    {
        Content = new StringContent(payload.ToJsonString(), Encoding.UTF8, "application/json"),
    };

    private const int MaxRetries = 3;

    public static async Task<JsonNode> SendAsync(HttpRequestMessage req, CancellationToken ct)
    {
        byte[]? content = req.Content != null ? await req.Content.ReadAsByteArrayAsync(ct) : null;
        var contentHeaders = req.Content?.Headers.ToList();
        for (int attempt = 0; ; attempt++)
        {
            using var message = attempt == 0 ? req : Clone(req, content, contentHeaders);
            HttpResponseMessage sent;
            try
            {
                sent = await Client.SendAsync(message, ct);
            }
            catch (HttpRequestException e) when (attempt == 0 && IsHandshakeDrop(e))
            {
                await Task.Delay(400, ct);
                continue;
            }
            using var resp = sent;
            if ((int)resp.StatusCode is >= 300 and < 400)
                throw new TranslationException(Loc.F("err.redirect", (int)resp.StatusCode));
            var body = await resp.Content.ReadAsStringAsync(ct);
            if (attempt < MaxRetries && IsTransient(resp.StatusCode, body))
            {
                await Task.Delay(RetryDelay(resp, attempt), ct);
                continue;
            }
            if (!resp.IsSuccessStatusCode) throw new TranslationException(Describe(resp.StatusCode, body), (int)resp.StatusCode is 402 or 429 or 456 || IsFreeQuota(body));
            return Parse(body);
        }
    }

    private static bool IsHandshakeDrop(HttpRequestException e) =>
        e.HttpRequestError == HttpRequestError.SecureConnectionError &&
        e.InnerException is IOException or System.Net.Sockets.SocketException;

    private static bool IsTransient(HttpStatusCode code, string body) =>
        code is HttpStatusCode.TooManyRequests or HttpStatusCode.ServiceUnavailable && !IsFreeQuota(body);

    private static bool IsFreeQuota(string body) => body.Contains("YOU USED ALL AVAILABLE FREE TRANSLATIONS", StringComparison.OrdinalIgnoreCase);

    private static TimeSpan RetryDelay(HttpResponseMessage resp, int attempt)
    {
        var fallback = TimeSpan.FromMilliseconds(700 * (1 << attempt));
        var server = resp.Headers.RetryAfter?.Delta;
        if (server is { } d && d > TimeSpan.Zero) return d < TimeSpan.FromSeconds(5) ? d : TimeSpan.FromSeconds(5);
        return fallback;
    }

    private static HttpRequestMessage Clone(HttpRequestMessage source, byte[]? content, List<KeyValuePair<string, IEnumerable<string>>>? contentHeaders)
    {
        var copy = new HttpRequestMessage(source.Method, source.RequestUri) { Version = source.Version };
        foreach (var h in source.Headers) copy.Headers.TryAddWithoutValidation(h.Key, h.Value);
        if (content != null)
        {
            copy.Content = new ByteArrayContent(content);
            foreach (var h in contentHeaders!) copy.Content.Headers.TryAddWithoutValidation(h.Key, h.Value);
        }
        return copy;
    }

    private static JsonNode Parse(string body)
    {
        try
        {
            return JsonNode.Parse(body) ?? throw new TranslationException(Loc.T("err.emptyResponse"));
        }
        catch (System.Text.Json.JsonException)
        {
            throw new TranslationException(Loc.F("err.notJson", Short(body)));
        }
    }

    private static string Describe(HttpStatusCode code, string body)
    {
        if (IsFreeQuota(body))
            return Loc.T("err.myMemoryQuota");
        var detail = Short(ExtractMessage(body));
        return (int)code switch
        {
            401 or 403 => Loc.F("err.http401", (int)code, body.TrimStart().StartsWith('<') ? "" : detail).TrimEnd(),
            400 when body.Contains("API_KEY_INVALID", StringComparison.Ordinal) || body.Contains("API key not valid", StringComparison.OrdinalIgnoreCase)
                => Loc.F("err.http401", (int)code, "").TrimEnd(),
            404 => Loc.F("err.http404", detail),
            429 => Loc.F("err.http429", detail),
            456 => Loc.T("err.http456"),
            >= 500 => Loc.F("err.http5xx", (int)code),
            _ => Loc.F("err.http", (int)code, detail),
        };
    }

    private static string ExtractMessage(string body)
    {
        try
        {
            var n = JsonNode.Parse(body);
            return (n?["error"] as JsonObject)?["message"]?.ToString()
                ?? n?["message"]?.ToString()
                ?? n?["error"]?.ToString()
                ?? body;
        }
        catch
        {
            return body;
        }
    }

    private static string Short(string s)
    {
        s = Secrets.Redact(s.Replace('\n', ' ').Trim());
        return s.Length > 200 ? s[..200] + "…" : s;
    }

    public static IEnumerable<List<T>> Chunk<T>(IReadOnlyList<T> items, int maxCount, Func<T, int>? weight = null, int maxWeight = int.MaxValue)
    {
        var cur = new List<T>();
        int w = 0;
        foreach (var it in items)
        {
            int iw = weight?.Invoke(it) ?? 0;
            if (cur.Count > 0 && (cur.Count >= maxCount || w + iw > maxWeight))
            {
                yield return cur;
                cur = [];
                w = 0;
            }
            cur.Add(it);
            w += iw;
        }
        if (cur.Count > 0) yield return cur;
    }
}
