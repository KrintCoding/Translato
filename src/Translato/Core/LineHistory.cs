namespace Translato.Core;

public sealed class LineHistory(int maxLines = 3, int maxChars = 600)
{
    private readonly List<string> _lines = [];
    private string _source = Languages.AutoCode, _target = "";

    public IReadOnlyList<string> Lines => _lines;

    public void Clear() => _lines.Clear();

    public List<string> ContextFor(string text, string src, string tgt)
    {
        bool known = !Languages.IsAuto(src);
        if (tgt != _target || (known && !Languages.IsAuto(_source) && src != _source)) _lines.Clear();
        _target = tgt;
        if (known) _source = src;
        var current = Flatten(text);
        return _lines.Where(h => !current.StartsWith(h, StringComparison.Ordinal) && !TextLayout.Similar(current, h)).ToList();
    }

    public void Add(string text)
    {
        var line = Flatten(text);
        if (line.Length == 0) return;
        if (line.Length > maxChars) line = line[^maxChars..];
        if (_lines.Count > 0 && (line.StartsWith(_lines[^1], StringComparison.Ordinal) || TextLayout.Similar(line, _lines[^1])))
            _lines.RemoveAt(_lines.Count - 1);
        _lines.Remove(line);
        _lines.Add(line);
        while (_lines.Count > maxLines || (_lines.Count > 1 && _lines.Sum(h => h.Length) > maxChars))
            _lines.RemoveAt(0);
    }

    private static string Flatten(string text) =>
        string.Join(" ", text.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));
}
