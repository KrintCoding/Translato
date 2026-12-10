using System.Text.RegularExpressions;

namespace Translato.Core;

public static partial class ReleaseNotes
{
    [GeneratedRegex(@"<details[^>]*>\s*<summary>(?<name>.*?)</summary>(?<text>.*?)</details>", RegexOptions.Singleline | RegexOptions.IgnoreCase)]
    private static partial Regex Localized();

    [GeneratedRegex(@"!?\[([^\]]*)\]\([^)]*\)")]
    private static partial Regex Link();

    [GeneratedRegex(@"<[a-zA-Z/!][^>]*>|\*\*|__|`")]
    private static partial Regex Markup();

    public static IReadOnlyList<string> For(string? body, string uiLang)
    {
        if (string.IsNullOrWhiteSpace(body)) return [];
        body = body.Replace("\r\n", "\n");
        var name = uiLang switch { "ru" => "Русский", "uk" => "Українська", _ => null };
        if (name != null)
        {
            var match = Localized().Matches(body).FirstOrDefault(m => m.Groups["name"].Value.Trim().Equals(name, StringComparison.OrdinalIgnoreCase));
            if (match != null && Items(match.Groups["text"].Value) is { Count: > 0 } items) return items;
        }
        return Items(Localized().Replace(body, "\n"));
    }

    private static List<string> Items(string text)
    {
        var items = new List<string>();
        foreach (var raw in text.Split('\n'))
        {
            var line = raw.Trim();
            if (line.StartsWith('#'))
            {
                if (items.Count > 0) break;
                continue;
            }
            if (line.Length < 3 || line[0] is not ('-' or '*' or '+') || line[1] != ' ') continue;
            var clean = Markup().Replace(Link().Replace(line[2..], "$1"), "").Trim();
            if (clean.Length > 0) items.Add(clean);
        }
        return items;
    }
}
