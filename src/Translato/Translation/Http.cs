using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json.Nodes;
using Translato.Core;

namespace Translato.Translation;

public sealed class TranslationException(string message) : Exception(message);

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

    public static async Task<JsonNode> SendAsync(HttpRequestMessage req, CancellationToken ct)
    {
        using (req)
        using (var resp = await Client.SendAsync(req, ct))
        {
            if ((int)resp.StatusCode is >= 300 and < 400)
                throw new TranslationException(Loc.F("err.redirect", (int)resp.StatusCode));
            var body = await resp.Content.ReadAsStringAsync(ct);
            if (!resp.IsSuccessStatusCode) throw new TranslationException(Describe(resp.StatusCode, body));
            try
            {
                return JsonNode.Parse(body) ?? throw new TranslationException(Loc.T("err.emptyResponse"));
            }
            catch (System.Text.Json.JsonException)
            {
                throw new TranslationException(Loc.F("err.notJson", Short(body)));
            }
        }
    }

    private static string Describe(HttpStatusCode code, string body)
    {
        if (body.Contains("YOU USED ALL AVAILABLE FREE TRANSLATIONS", StringComparison.OrdinalIgnoreCase))
            return Loc.T("err.myMemoryQuota");
        var detail = Short(ExtractMessage(body));
        return (int)code switch
        {
            401 or 403 => Loc.F("err.http401", (int)code, "").TrimEnd(),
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
            return n?["error"]?["message"]?.GetValue<string>()
                ?? n?["message"]?.GetValue<string>()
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
