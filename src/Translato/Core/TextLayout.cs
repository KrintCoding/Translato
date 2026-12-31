using System.Text;
using System.Text.RegularExpressions;

namespace Translato.Core;

public enum TextAlign { Left, Center, Right }

public sealed class TextBlock
{
    public string Text = "";
    public double X0, Y0, X1, Y1;
    public double LineHeight;
    public int Lines = 1;

    public double FontHeight;
    public TextAlign Align = TextAlign.Left;
    public double RoomRight, RoomLeft, RoomDown;
    public IReadOnlyList<TextBlock> Untranslated = [];

    public System.Drawing.Color? SampledBack, SampledFore;

    public string Translation = "";
    public bool Failed;
    public string? Lang, Under;

    private string? _reading;
    public string Reading => _reading ??= Romaji.Of(Text, Lang);

    public string Source(OverlayStyle style)
    {
        if (Under != null) return Under;
        var reading = style.ShowRomaji ? Reading : "";
        if (!style.ShowOriginal) return reading;
        return reading.Length > 0 ? Text.Trim() + "\n" + reading : Text.Trim();
    }

    public double Width => X1 - X0;
    public double Height => Y1 - Y0;
    public double CenterX => (X0 + X1) / 2;
    public double CenterY => (Y0 + Y1) / 2;
}

public static partial class TextLayout
{
    private sealed class Line
    {
        public string Text = "";
        public double X0, Y0, X1, Y1;
        public bool Rtl;
        public double H => Y1 - Y0;
        public double W => X1 - X0;
        public double Est => EstimateFontHeight(Text, H);
    }

    private sealed class Group
    {
        public readonly List<string> Texts = [];
        public readonly List<double> Heights = [];
        public readonly List<double> Ests = [];
        public double X0, Y0, X1, Y1, H;
        public Line Last = null!;
    }

    public readonly record struct Word(string Text, double X0, double Y0, double X1, double Y1);

    public static bool Wide(char c) =>
        LanguageDetector.Of(c) is LanguageDetector.Script.Han or LanguageDetector.Script.Kana or LanguageDetector.Script.Thai ||
        c is >= '　' and <= '〿' || c is >= '＀' and <= '￯';

    private static string Gap(string before, string after, bool noSpaces, bool mixed) =>
        !mixed ? (noSpaces ? "" : " ")
        : before.Length > 0 && after.Length > 0 && (Wide(before[^1]) || Wide(after[0])) ? "" : " ";

    public static List<TextBlock> BuildBlocks(IEnumerable<List<Word>> ocrLines, bool noSpaces, bool mixed = false, bool rtl = false)
    {
        var lines = new List<Line>();
        var rows = ocrLines.ToList();
        bool rtlPage = rtl || RtlBalance(rows.SelectMany(r => r)) > 0;
        foreach (var words in rows)
        {
            if (words.Count == 0) continue;
            var sorted = words.OrderBy(w => w.X0).ToList();
            double lineH = sorted.Max(w => w.Y1 - w.Y0);
            if (sorted[0].Text is "O" or "Q" && sorted.Count is >= 2 and <= 4 && char.IsUpper(sorted[1].Text[0]) &&
                sorted[1].X0 - sorted[0].X1 is var space && space >= 0.5 * lineH && space <= 1.1 * lineH) sorted.RemoveAt(0);
            bool rtlLine = sorted.Any(w => HasRtl(w.Text)) && (rtlPage || RtlBalance(sorted) > 0);
            var part = new List<Word>();
            double right = 0;
            foreach (var w in sorted)
            {
                if (part.Count > 0 && w.X0 - right > 1.1 * lineH)
                {
                    lines.Add(JoinWords(part, rtlLine, noSpaces, mixed));
                    part = [];
                }
                right = part.Count == 0 ? w.X1 : Math.Max(right, w.X1);
                part.Add(w);
            }
            lines.Add(JoinWords(part, rtlLine, noSpaces, mixed));
        }
        return GroupLines(lines.Where(l => l.Text.Trim().Length > 0).ToList(), noSpaces, mixed);
    }

    private static Line JoinWords(List<Word> words, bool rtl, bool noSpaces, bool mixed)
    {
        var sb = new StringBuilder();
        foreach (var w in rtl ? RightToLeft(words) : words)
        {
            if (sb.Length > 0) sb.Append(Gap(sb.ToString(), w.Text, noSpaces, mixed));
            sb.Append(w.Text);
        }
        return new Line
        {
            Text = sb.ToString(), Rtl = rtl,
            X0 = words[0].X0, Y0 = words.Min(w => w.Y0), X1 = words.Max(w => w.X1), Y1 = words.Max(w => w.Y1),
        };
    }

    private static bool IsRtl(char c) => LanguageDetector.Of(c) is LanguageDetector.Script.Arabic or LanguageDetector.Script.Hebrew;

    public static bool IsRightToLeft(string text)
    {
        var letters = text.Where(char.IsLetter).ToList();
        return letters.Count > 0 && (IsRtl(letters[0]) || letters.Count(IsRtl) * 2 > letters.Count);
    }

    private static bool HasRtl(string text) => text.Any(IsRtl);

    private static int RtlBalance(IEnumerable<Word> words) =>
        words.SelectMany(w => w.Text).Where(char.IsLetter).Sum(c => IsRtl(c) ? 1 : -1);

    private static List<Word> RightToLeft(List<Word> words)
    {
        var result = new List<Word>();
        for (int i = words.Count - 1; i >= 0; i--)
        {
            int start = i;
            if (!HasRtl(words[i].Text) && words[i].Text.Any(char.IsLetterOrDigit))
                for (int k = i - 1; k >= 0 && !HasRtl(words[k].Text); k--)
                    if (words[k].Text.Any(char.IsLetterOrDigit)) start = k;
            var run = words.GetRange(start, i - start + 1);
            if (!run.Any(w => w.Text.Any(char.IsLetter))) run.Reverse();
            result.AddRange(run);
            i = start;
        }
        return result;
    }

    [GeneratedRegex(@"^\s*([•·●▪■◆►▶\-–—*]|\[|\+\d|\(?\d{1,3}[.)]\s|[A-Za-z][.)]\s)")]
    private static partial Regex ItemStart();

    [GeneratedRegex(@"[.!?…:;。！？]['""»”’)\]]*$")]
    private static partial Regex SentenceEnd();

    private static bool ContinuesParagraph(Group g, Line ln, bool noSpaces, List<Line> lines)
    {
        var last = g.Last;
        double gap = ln.Y0 - last.Y1;
        bool prose = !noSpaces && Words(last.Text) >= 4;
        double em = prose ? Math.Max(g.H, Math.Min(Median(g.Ests), 1.35 * g.H)) : g.H;
        if (ln.Y0 - last.Y0 < 0.5 * g.H || gap > 0.8 * em) return false;
        double ratio = ln.H / Math.Max(1.0, g.H), estRatio = ln.Est / Math.Max(1.0, Median(g.Ests));
        if (ratio is < 0.7 or > 1.4 && !(prose && estRatio <= 1.33 && estRatio >= (StartsLower(ln.Text) ? 0.6 : 0.75))) return false;
        bool rtl = ln.Rtl && last.Rtl;
        bool startAligned = Math.Abs(rtl ? ln.X1 - last.X1 : ln.X0 - last.X0) <= 1.5 * g.H;
        bool centered = Math.Abs((ln.X0 + ln.X1) / 2 - (last.X0 + last.X1) / 2) <= 1.5 * g.H;
        if (!startAligned && !centered) return false;

        if (ItemStart().IsMatch(ln.Text)) return false;

        bool longEnough = noSpaces ? last.Text.Length >= 8 : prose;
        if (!longEnough && !noSpaces && !(StartsLower(ln.Text) || BothCaps(last.Text, ln.Text) && !SentenceEnd().IsMatch(last.Text.TrimEnd()))) return false;
        if (!longEnough && noSpaces) return false;

        if (last.W < 0.6 * ln.W) return false;

        double width = Math.Max(g.X1 - g.X0, ln.W);
        var lastText = last.Text.TrimEnd();
        bool lastEndsSentence = SentenceEnd().IsMatch(lastText);
        if (lastEndsSentence && last.W < 0.8 * width) return false;

        if (!noSpaces)
        {
            var first = ln.Text.TrimStart();
            var firstWord = first.Split(' ', 2)[0];
            bool capital = first.Length > 0 && char.IsUpper(first[0]) && firstWord != "I" && !firstWord.StartsWith("I'") && !BothCaps(lastText, first);
            bool lastOpen = lastText.Length > 0 && (lastText[^1] is ',' or '-' or '–' or '—' or '(' || char.IsLower(lastText[^1]) && EndsWithJoiner(lastText));
            double charW = ln.W / Math.Max(1, ln.Text.Length);
            double firstWordW = firstWord.Length * charW;
            if (capital && !lastEndsSentence && !lastOpen)
            {
                bool running = last.Text.Contains(", ") || g.Texts.Count > 1 || last.Text.Length >= 45;
                double edge = lines.Where(o => Math.Abs(o.X0 - ln.X0) <= 1.5 * g.H && o.H / g.H is >= 0.7 and <= 1.4).Select(o => o.X1).Append(last.X1).Max();
                if (!prose || !running || last.X1 + charW + firstWordW < edge - charW) return false;
            }
            double free = rtl ? last.X0 - Math.Min(g.X0, ln.X0) : Math.Max(g.X1, ln.X1) - last.X1;
            if (free > 2 * charW + firstWordW) return false;
        }
        return true;
    }

    private static int Words(string text) => text.Split(' ', StringSplitOptions.RemoveEmptyEntries).Length;

    private static bool StartsLower(string text)
    {
        var t = text.TrimStart();
        return t.Length > 0 && char.IsLower(t[0]);
    }

    private static bool BothCaps(string a, string b)
    {
        static bool Caps(string s) => s.Count(char.IsLetter) >= 2 && !s.Any(char.IsLower);
        return Caps(a) && Caps(b);
    }

    private static bool EndsWithJoiner(string text)
    {
        var lastWord = text.Split(' ', StringSplitOptions.RemoveEmptyEntries).LastOrDefault()?.ToLowerInvariant() ?? "";
        return lastWord is "the" or "a" or "an" or "and" or "or" or "of" or "to" or "in" or "on" or "with" or "for" or "by" or "at" or "from"
            or "и" or "в" or "на" or "с" or "к" or "по" or "о" or "а" or "но" or "или" or "для" or "из" or "от" or "что";
    }

    private static List<TextBlock> GroupLines(List<Line> lines, bool noSpaces, bool mixed)
    {
        lines.Sort((a, b) => a.Y0 != b.Y0 ? a.Y0.CompareTo(b.Y0) : a.X0.CompareTo(b.X0));
        var groups = new List<Group>();
        foreach (var ln in lines)
        {
            var g = groups.FirstOrDefault(g => ContinuesParagraph(g, ln, noSpaces, lines));
            if (g != null)
            {
                g.Texts.Add(ln.Text);
                g.X0 = Math.Min(g.X0, ln.X0);
                g.X1 = Math.Max(g.X1, ln.X1);
                g.Y1 = Math.Max(g.Y1, ln.Y1);
                g.Heights.Add(ln.H);
                g.Ests.Add(ln.Est);
                g.H = Median(g.Heights);
                g.Last = ln;
            }
            else
            {
                var ng = new Group { X0 = ln.X0, Y0 = ln.Y0, X1 = ln.X1, Y1 = ln.Y1, H = ln.H, Last = ln };
                ng.Texts.Add(ln.Text);
                ng.Heights.Add(ln.H);
                ng.Ests.Add(ln.Est);
                groups.Add(ng);
            }
        }
        return groups.Select(g => new TextBlock
        {
            Text = StripIcon(g.Texts.Skip(1).Aggregate(g.Texts[0], (acc, t) => acc + Gap(acc, t, noSpaces, mixed) + t)),
            X0 = g.X0, Y0 = g.Y0, X1 = g.X1, Y1 = g.Y1, LineHeight = g.H, Lines = g.Texts.Count, FontHeight = Median(g.Ests),
        }).ToList();
    }

    private static string StripIcon(string text)
    {
        var t = text.TrimStart();
        if (t.Length > 2 && char.IsWhiteSpace(t[1]) && t[0] is not ('©' or '®' or '™' or '+' or '-' or '−' or '±' or '=' or '<' or '>' or '~' or '|') &&
            char.GetUnicodeCategory(t[0]) is System.Globalization.UnicodeCategory.OtherSymbol or System.Globalization.UnicodeCategory.MathSymbol &&
            t.Skip(2).Any(char.IsLetter))
            return t[2..].TrimStart();
        return text;
    }

    private const string Ascenders = "bdfhiklt0123456789ÀÁÂÃÄÅÈÉÊËÌÍÎÏÒÓÔÕÖÙÚÛÜбйё!?%&#@";
    private const string Descenders = "gjpqyçдруфцщ,;()[]{}|/";

    public static double EstimateFontHeight(string text, double boxHeight)
    {
        bool asc = text.Any(c => char.IsUpper(c) || Ascenders.Contains(c));
        bool desc = text.Any(c => Descenders.Contains(c));
        if (text.Any(c => c > 0x2E80)) return boxHeight;
        double h = boxHeight;
        if (!desc) h *= 1.3;
        if (!asc) h *= 1.55;
        return h;
    }

    private static double Median(List<double> v)
    {
        var s = v.OrderBy(x => x).ToList();
        int n = s.Count;
        return n % 2 == 1 ? s[n / 2] : (s[n / 2 - 1] + s[n / 2]) / 2;
    }

    public static bool EndsSentence(string text) => SentenceEnd().IsMatch(text.TrimEnd());

    public static bool Similar(string a, string? b, double threshold = 0.85)
    {
        if (b == null) return false;
        static string Norm(string s) => new(s.Where(char.IsLetterOrDigit).Select(char.ToLowerInvariant).ToArray());
        var x = Norm(a);
        var y = Norm(b);
        if (x.Length == 0 || y.Length == 0) return x.Length == y.Length;
        int longer = Math.Max(x.Length, y.Length);
        if (Math.Abs(x.Length - y.Length) > longer * (1 - threshold)) return false;
        var prev = new int[y.Length + 1];
        var cur = new int[y.Length + 1];
        for (int j = 0; j <= y.Length; j++) prev[j] = j;
        for (int i = 1; i <= x.Length; i++)
        {
            cur[0] = i;
            for (int j = 1; j <= y.Length; j++)
                cur[j] = Math.Min(Math.Min(prev[j] + 1, cur[j - 1] + 1), prev[j - 1] + (x[i - 1] == y[j - 1] ? 0 : 1));
            (prev, cur) = (cur, prev);
        }
        return 1.0 - (double)prev[y.Length] / longer >= threshold;
    }

    public static List<TextBlock> ToTranslate(IEnumerable<TextBlock> blocks, string sourceLang, string targetLang)
    {
        var list = blocks.ToList();
        string? page = Languages.IsAuto(sourceLang) ? PageLanguage(list) : null;
        return list.Where(b => WorthTranslating(b.Text, sourceLang, targetLang, page)).ToList();
    }

    public static string PlainText(IEnumerable<TextBlock> blocks)
    {
        var rows = new List<List<TextBlock>>();
        foreach (var b in blocks.OrderBy(b => b.Y0))
        {
            if (rows.Count > 0 && b.Y0 - rows[^1][0].Y0 < 0.5 * Math.Min(b.LineHeight, rows[^1][0].LineHeight)) rows[^1].Add(b);
            else rows.Add([b]);
        }
        return string.Join("\r\n", rows.SelectMany(r => r.OrderBy(b => b.X0))
            .Select(b => (string.IsNullOrWhiteSpace(b.Translation) ? b.Text : b.Translation).Trim().ReplaceLineEndings("\r\n")));
    }

    public static string Signature(IEnumerable<TextBlock> blocks) =>
        string.Join("\n", blocks.Select(b => b.Text.TrimEnd(' ', '|', '_', '▌', '▏', '█')));

    public static bool IsUnchanged(IReadOnlyCollection<TextBlock> blocks) => blocks.Count > 0 && blocks.All(b =>
        !b.Failed && string.Equals(b.Text.Trim(), b.Translation?.Trim(), StringComparison.OrdinalIgnoreCase));

    private static string? PageLanguage(List<TextBlock> list)
    {
        var votes = list.Where(b => b.Text.Count(char.IsLetter) >= 12)
            .Select(b => (Lang: LanguageDetector.Detect(b.Text), Weight: b.Text.Count(char.IsLetter)))
            .Where(v => v.Lang != null)
            .GroupBy(v => Languages.Primary(v.Lang!))
            .Select(g => (g.First().Lang, Weight: g.Sum(v => v.Weight)))
            .OrderByDescending(v => v.Weight)
            .ToList();
        if (votes.Count > 0) return votes[0].Lang;
        var all = string.Join(' ', list.Select(b => b.Text));
        return LanguageDetector.Detect(all) ?? (LanguageDetector.LooksEnglish(all) ? "en" : null);
    }

    public static bool WorthTranslating(string text, string sourceLang, string targetLang, string? pageLang = null)
    {
        int letters = text.Count(char.IsLetter);
        if (letters < 2) return false;
        if (Languages.IsAuto(sourceLang))
        {
            var target = Languages.Primary(targetLang);
            if (LanguageDetector.MainScript(text) != LanguageDetector.ScriptOf(targetLang)) return true;
            if (letters >= 12)
            {
                if (LanguageDetector.Detect(text) is { } own) return Languages.Primary(own) != target;
                if (target != "en") return true;
            }
            if (pageLang == null)
                return LanguageDetector.ScriptOf(targetLang) == LanguageDetector.Script.Latin && (target != "en" || !LanguageDetector.LooksEnglish(text));
            return Languages.Primary(pageLang) != target &&
                   LanguageDetector.ScriptOf(pageLang) == LanguageDetector.ScriptOf(targetLang) &&
                   !LanguageDetector.HasMarkersOf(text, targetLang);
        }
        var targetScript = LanguageDetector.ScriptOf(targetLang);
        return LanguageDetector.ScriptOf(sourceLang) == targetScript || LanguageDetector.MainScript(text) != targetScript;
    }

    public static void Arrange(List<TextBlock> blocks, IReadOnlyList<TextBlock> obstacles, double areaW, double areaH,
        System.Drawing.RectangleF? around = null)
    {
        var bounds = around ?? new System.Drawing.RectangleF(0, 0, (float)areaW, (float)areaH);
        double minX = Math.Max(bounds.Left, -0.3 * areaW), maxX = Math.Min(bounds.Right, 1.3 * areaW), maxY = bounds.Bottom;
        static bool SameRow(TextBlock a, TextBlock b) =>
            Math.Min(a.Y1, b.Y1) - Math.Max(a.Y0, b.Y0) > 0.4 * Math.Min(a.LineHeight, b.LineHeight);

        static bool Near(TextBlock o, TextBlock b) =>
            SameRow(o, b) || (o.Y1 > b.Y0 - 1.2 * b.LineHeight && o.Y0 < b.Y1 + 1.2 * b.LineHeight);

        static bool SimilarSize(TextBlock a, TextBlock b)
        {
            double r = a.FontHeight / Math.Max(1, b.FontHeight);
            return r is >= 0.8 and <= 1.25;
        }

        foreach (var b in blocks)
        {
            double tol = Math.Max(4, 0.6 * b.LineHeight);
            var column = obstacles.Where(o => !ReferenceEquals(o, b) && !SameRow(o, b) && SimilarSize(o, b)).ToList();
            var peers = b.Lines > 1 ? column.Where(o => o.Lines > 1).ToList() : column;
            bool left = column.Any(o => Math.Abs(o.X0 - b.X0) <= tol);
            bool right = peers.Any(o => Math.Abs(o.X1 - b.X1) <= tol);
            bool center = peers.Any(o => Math.Abs(o.CenterX - b.CenterX) <= tol);
            bool centeredInArea = Math.Abs(b.CenterX - areaW / 2) < areaW * 0.06 && b.X0 > areaW * 0.08 && areaW - b.X1 > areaW * 0.08;
            b.Align = left ? TextAlign.Left
                : right ? TextAlign.Right
                : center ? TextAlign.Center
                : b.Lines > 1 && !centeredInArea ? TextAlign.Left
                : TextAlign.Center;
        }

        static double Grow(TextBlock o) => Math.Max(3, o.LineHeight * 0.22);
        static bool GrowsLeft(TextBlock o) => o.Align != TextAlign.Left;
        static bool GrowsRight(TextBlock o) => o.Align != TextAlign.Right;

        var untranslated = obstacles.Except(blocks).ToList();
        foreach (var b in blocks)
        {
            b.Untranslated = untranslated;
            var others = obstacles.Where(o => !ReferenceEquals(o, b)).ToList();

            b.RoomRight = others.Where(o => o.X0 >= b.X1 - 2 && Near(o, b))
                .Select(o => !SameRow(o, b) ? o.X0
                    : GrowsRight(b) && blocks.Contains(o) && GrowsLeft(o) ? Math.Max(b.X1 + 8, (b.X1 + o.X0) / 2 + 6 - Grow(b)) : o.X0)
                .DefaultIfEmpty(maxX).Min() - b.X0 - 8;
            b.RoomLeft = b.X1 - others.Where(o => o.X1 <= b.X0 + 2 && Near(o, b))
                .Select(o => !SameRow(o, b) ? o.X1
                    : GrowsLeft(b) && blocks.Contains(o) && GrowsRight(o) ? Math.Min(b.X0 - 8, (o.X1 + b.X0) / 2 - 6 + Grow(b)) : o.X1)
                .DefaultIfEmpty(minX).Max() - 8;
            double spanX0 = b.X1 - b.RoomLeft, spanX1 = b.X0 + b.RoomRight;
            b.RoomDown = others.Where(o => o.Y0 >= b.Y1 - 2 && Math.Min(o.X1, spanX1) - Math.Max(o.X0, spanX0) > 0)
                .Select(o => o.Y0).DefaultIfEmpty(maxY).Min() - b.Y0 - 4;
        }

        var sizes = blocks.Select(b => b.FontHeight > 0 ? b.FontHeight : b.LineHeight).ToArray();
        var parent = Enumerable.Range(0, blocks.Count).ToArray();
        int Root(int i) => parent[i] == i ? i : parent[i] = Root(parent[i]);
        for (int i = 0; i < blocks.Count; i++)
            for (int j = i + 1; j < blocks.Count; j++)
            {
                var a = blocks[i];
                var o = blocks[j];
                double tol = Math.Max(4, 0.6 * Math.Min(a.LineHeight, o.LineHeight));
                double r = sizes[j] / Math.Max(1, sizes[i]);
                bool aligned = Math.Abs(o.X0 - a.X0) <= tol || Math.Abs(o.X1 - a.X1) <= tol || Math.Abs(o.CenterX - a.CenterX) <= tol;
                if ((r is >= 0.8 and <= 1.25 && aligned) || (r is >= 0.7 and <= 1.43 && SameRow(o, a)))
                    parent[Root(i)] = Root(j);
            }
        var groups = Enumerable.Range(0, blocks.Count).GroupBy(Root);
        foreach (var grp in groups)
        {
            var members = grp.ToList();
            double median = Median(members.Select(i => sizes[i]).ToList());
            foreach (var i in members)
                blocks[i].FontHeight = sizes[i] / median is >= 0.7 and <= 1.43 ? median : sizes[i];
        }
    }

    public static List<string> SplitChunks(string text, int limit = 480)
    {
        static int Size(string s) => Encoding.UTF8.GetByteCount(s);
        var pieces = new List<string>();
        foreach (var sent in SentenceSplit().Split(text).Where(s => s.Length > 0))
        {
            if (Size(sent) <= limit)
            {
                pieces.Add(sent);
                continue;
            }
            var cur = "";
            foreach (var word in sent.Split(' ', StringSplitOptions.RemoveEmptyEntries))
            {
                if (Size(word) > limit)
                {
                    if (cur.Length > 0) pieces.Add(cur);
                    cur = "";
                    var e = System.Globalization.StringInfo.GetTextElementEnumerator(word);
                    var part = new StringBuilder();
                    while (e.MoveNext())
                    {
                        var ch = e.GetTextElement();
                        if (Size(part.ToString()) + Size(ch) > limit)
                        {
                            pieces.Add(part.ToString());
                            part.Clear();
                        }
                        part.Append(ch);
                    }
                    cur = part.ToString();
                    continue;
                }
                var cand = (cur + " " + word).Trim();
                if (Size(cand) > limit && cur.Length > 0)
                {
                    pieces.Add(cur);
                    cur = word;
                }
                else cur = cand;
            }
            if (cur.Length > 0) pieces.Add(cur);
        }
        var chunks = new List<string>();
        var acc = "";
        foreach (var p in pieces)
        {
            var sep = acc.Length > 0 && "。！？".Contains(acc[^1]) ? "" : " ";
            var cand = (acc + sep + p).Trim();
            if (Size(cand) > limit && acc.Length > 0)
            {
                chunks.Add(acc);
                acc = p;
            }
            else acc = cand;
        }
        if (acc.Length > 0) chunks.Add(acc);
        return chunks;
    }

    [GeneratedRegex(@"(?<=[.!?…])\s+|(?<=[。！？])\s*")]
    private static partial Regex SentenceSplit();
}
