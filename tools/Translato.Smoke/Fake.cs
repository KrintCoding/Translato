using System.Text;
using Translato.Core;

namespace Translato.Smoke;

public static class Fake
{
    private const string Hira = "あいうえおかきくけこさしすせそたちつてとなにぬねのはひふへほまみむめもやゆよらりるれろわをんがぎぐげござじずぜぞだでどばびぶべぼっゃゅょ";
    private const string Kanji = "日本人大中小出入上下山川水火木金土月年時間分前後東西南北道場所国語言葉今何行見来話思";
    private const string Hanzi = "的一是不了人我在有他这中大来上国个到说们为子和你地出道也时年得就那要下以生会自着去之过家学对可她里后小么心多天而能好都然没日于起还发成事只作当想看文无开手十用主行方又如前所本见经头面公同三已老从动两长";
    private const string Ru = "абвгдежзийклмнопрстуфхцчшщыэюя";
    private const string Uk = "абвгґдеєжзиіїйклмнопрстуфхцчшщьюя";
    private const string De = "abcdefghiklmnoprstuwzäöüß";
    private const string Fr = "abcdefghijlmnopqrstuvéèêàçù";
    private const string Es = "abcdefghijlmnopqrstuvyzáéíóñ";
    private const string En = "abcdefghiklmnoprstuwy";
    private const string Ar = "ابتثجحخدذرزسشصضطظعغفقكلمنهوي";

    private static double Factor(string tgt) => Languages.Primary(tgt) switch
    {
        "ru" or "uk" => 1.12,
        "de" => 1.3,
        "fr" or "es" => 1.2,
        "ar" => 0.95,
        "ko" => 0.42,
        "ja" => 0.42,
        "zh" => 0.3,
        _ => 1.0,
    };

    private static double Weight(char c) =>
        c >= 0xAC00 && c <= 0xD7AF ? 2.3
        : c > 0x2E80 ? 2.6
        : char.IsLetter(c) ? 1.0 : 0;

    private static ulong Hash(string s)
    {
        ulong h = 1469598103934665603;
        foreach (var ch in s)
        {
            h ^= ch;
            h *= 1099511628211;
        }
        return h;
    }

    private static List<string> Tokens(string text)
    {
        var res = new List<string>();
        foreach (var part in text.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            var sb = new StringBuilder();
            foreach (var ch in part)
            {
                bool cjk = ch > 0x2E80 && !(ch >= 0xAC00 && ch <= 0xD7AF);
                if (cjk && char.IsLetter(ch))
                {
                    sb.Append(ch);
                    if (sb.Length >= 2)
                    {
                        res.Add(sb.ToString());
                        sb.Clear();
                    }
                }
                else if (cjk)
                {
                    if (sb.Length > 0) res.Add(sb.ToString());
                    sb.Clear();
                    res.Add(ch.ToString());
                }
                else sb.Append(ch);
            }
            if (sb.Length > 0) res.Add(sb.ToString());
        }
        return res;
    }

    private static string MapPunct(string p, string tgt) => Languages.Primary(tgt) is "ja" or "zh"
        ? p.Replace(".", "。").Replace(",", "、").Replace("!", "！").Replace("?", "？").Replace(":", "：")
        : p.Replace("。", ".").Replace("、", ",").Replace("，", ",").Replace("！", "!").Replace("？", "?").Replace("：", ":").Replace("【", "[").Replace("】", "]");

    public static string Translate(string text, string src, string tgt)
    {
        var lang = Languages.Primary(tgt);
        bool cjkOut = lang is "ja" or "zh";
        var alphabet = lang switch { "ru" => Ru, "uk" => Uk, "de" => De, "fr" => Fr, "es" => Es, "ar" => Ar, _ => En };
        var outWords = new List<string>();
        bool allCaps = text.Any(char.IsLetter) && text.Where(char.IsLetter).All(c => !char.IsLower(c)) && text.Any(char.IsUpper);
        foreach (var tok in Tokens(text))
        {
            int a = 0, b = tok.Length;
            while (a < b && !char.IsLetterOrDigit(tok[a])) a++;
            while (b > a && !char.IsLetterOrDigit(tok[b - 1])) b--;
            var lead = MapPunct(tok[..a], tgt);
            var core = tok[a..b];
            var trail = MapPunct(tok[b..], tgt);
            if (core.Length == 0 || core.Any(char.IsDigit) || !core.Any(char.IsLetter))
            {
                outWords.Add(lead + core + trail);
                continue;
            }
            double weight = core.Sum(Weight);
            var rnd = new Random((int)(Hash(core + tgt) & 0x7FFFFFFF));
            var sb = new StringBuilder();
            if (cjkOut)
            {
                int n = Math.Max(1, (int)Math.Round(weight * Factor(tgt)));
                var set = lang == "ja" ? (rnd.Next(3) == 0 ? Kanji : Hira) : Hanzi;
                for (int i = 0; i < n; i++) sb.Append(set[rnd.Next(set.Length)]);
            }
            else if (lang == "ko")
            {
                int n = Math.Max(1, (int)Math.Round(weight * Factor(tgt)));
                for (int i = 0; i < n; i++) sb.Append((char)(0xAC00 + rnd.Next(0, 11172)));
            }
            else
            {
                int n = Math.Max(1, (int)Math.Round(weight * Factor(tgt)));
                for (int i = 0; i < n; i++) sb.Append(alphabet[rnd.Next(alphabet.Length)]);
                if (lang != "ar")
                {
                    if (allCaps) sb = new StringBuilder(sb.ToString().ToUpperInvariant());
                    else if (char.IsUpper(core[0])) sb[0] = char.ToUpperInvariant(sb[0]);
                }
            }
            outWords.Add(lead + sb + trail);
        }
        if (lang == "de")
        {
            var merged = new List<string>();
            for (int i = 0; i < outWords.Count; i++)
            {
                var w = outWords[i];
                if (i + 1 < outWords.Count && w.All(char.IsLetter) && outWords[i + 1].All(char.IsLetter) && Hash(w) % 3 == 0)
                {
                    merged.Add(w + outWords[i + 1].ToLowerInvariant());
                    i++;
                }
                else merged.Add(w);
            }
            outWords = merged;
        }
        return cjkOut ? string.Concat(outWords) : string.Join(" ", outWords);
    }
}
