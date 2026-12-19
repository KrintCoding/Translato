using System.Text;
using System.Text.RegularExpressions;
using MeCab;

namespace Translato.Core;

public static class Romaji
{
    private static readonly Lazy<MeCabTagger?> Tagger = new(() =>
    {
        try
        {
            return MeCabTagger.Create(new MeCabParam { DicDir = Path.Combine(AppContext.BaseDirectory, "dic") });
        }
        catch (Exception e)
        {
            Log.Error("Словарь чтения японского", e);
            return null;
        }
    });

    private sealed class Word
    {
        public string Kana = "";
        public string Surface = "";
        public bool Name, Mark;
        public string? Suffix;
    }

    private sealed record Token(string Surface, string[] F)
    {
        public string Kind => At(0);
        public string Sub => At(1);
        public string Sub2 => At(2);
        public string Base => At(6);
        public string At(int i) => i < F.Length ? F[i] : "";
        public bool Number => Kind == "名詞" && Sub == "数" || Surface.All(c => char.IsAsciiDigit(Half(c)));
    }

    public static bool IsJapanese(string text, string? lang) =>
        text.Any(c => c is >= 'ぁ' and <= 'ゖ' or >= 'ァ' and <= 'ヺ' or >= '\uFF66' and <= '\uFF9F') || (lang != null && lang.StartsWith("ja", StringComparison.OrdinalIgnoreCase) && text.Any(IsKanji));

    public static string Of(string text, string? lang = null)
    {
        if (!IsJapanese(text, lang) || Tagger.Value is not { } tagger) return "";
        try
        {
            lock (tagger) return string.Join("\n", text.Split('\n').Select(line => Line(tagger, line.Trim()))).Trim();
        }
        catch (Exception e)
        {
            Log.Error("Чтение японского", e);
            return "";
        }
    }

    private static string Line(MeCabTagger tagger, string line)
    {
        line = Regex.Replace(line, "[\uFF66-\uFF9F]+", m => m.Value.Normalize(NormalizationForm.FormKC));
        line = Regex.Replace(line, "(?<=[0-9０-９])[,，](?=[0-9０-９]{3})", "");
        line = Regex.Replace(line, "(?<![ァ-ヺー])ー(?=[一-鿿つ])", "一");
        line = Regex.Replace(line, "(?<=[0-9０-９])分の(?![0-9０-９一二三四五六七八九十])", "分 の");
        var tokens = tagger.ParseToNodes(line).Where(n => n.CharType > 0 && !string.IsNullOrEmpty(n.Surface)).Select(n => new Token(n.Surface, (n.Feature ?? "").Split(','))).ToList();
        var words = new List<Word>();
        for (int i = 0; i < tokens.Count; i++)
        {
            var t = tokens[i];
            if (t.Number && i + 2 < tokens.Count && Regex.Match(string.Concat(tokens.Skip(i).TakeWhile(x => x.Number || x.Surface is "." or "．").Select(x => string.Concat(x.Surface.Select(Half)))), @"^\d+\.\d+$") is { Success: true } part)
            {
                words.Add(new Word { Surface = part.Value });
                while (i + 1 < tokens.Count && (tokens[i + 1].Number || tokens[i + 1].Surface is "." or "．")) i++;
                continue;
            }
            if (t.Number && Number(tokens, i, out int used) is { } number)
            {
                words.Add(number);
                i += used - 1;
                continue;
            }
            if (t.Surface.All(c => c == '々'))
            {
                if (words.Count > 0 && !words[^1].Mark) words.Add(new Word { Kana = words[^1].Kana, Surface = words[^1].Surface });
                continue;
            }
            if (Phrases.TryGetValue(t.Surface, out var phrase) || i + 1 < tokens.Count && Phrases.TryGetValue(t.Surface + tokens[i + 1].Surface, out phrase))
            {
                if (!Phrases.ContainsKey(t.Surface)) i++;
                words.AddRange(phrase.Split(' ').Select(k => new Word { Kana = k, Surface = t.Surface }));
                continue;
            }
            if (!t.Surface.Any(char.IsLetterOrDigit))
            {
                words.Add(new Word { Surface = t.Surface, Mark = true });
                continue;
            }
            var kana = Reading(t, i + 1 < tokens.Count ? tokens[i + 1] : null);
            if (t.Surface == "中" && i > 0 && tokens[i - 1].Surface is "今日" or "世界" or "日" or "年" or "国" or "家" or "町" or "街" or "体") kana = "ジュー";
            if (t.Base == "開く" && kana.StartsWith("ヒラ") && Regex.IsMatch(line, "(扉|ドア|門|窓|戸|箱)[がはも]")) kana = "ア" + kana[2..];
            if (t.Base == "降りる" && kana.StartsWith('オ') && line.IndexOfAny(['雨', '雪']) >= 0) kana = "フ" + kana[1..];
            if (t.Base == "空く" && kana.StartsWith('ア') && Regex.IsMatch(line, "腹|おなか|電車")) kana = "ス" + kana[1..];
            var last = words.Count > 0 && !words[^1].Mark ? words[^1] : null;
            bool prefixed = i > 0 && (tokens[i - 1].Kind == "接頭詞" || tokens[i - 1].Surface == "回" && t.Surface[0] == '復');
            if (last is { Kana.Length: > 0, Suffix: null } && kana.Length > 0 && (prefixed || Joins(t, tokens[i - 1])))
            {
                last.Kana += t.Surface == "う" && "オコソトノホモヨロゴゾドボポョォヲ".Contains(last.Kana[^1]) ? "ー" : kana;
                continue;
            }
            if (last is { Kana.Length: > 0 } && t.Kind == "名詞" && t.Sub == "接尾" && t.Sub2 == "人名")
            {
                last.Suffix += "-" + Latin(kana);
                continue;
            }
            words.Add(new Word { Kana = kana, Surface = t.Surface, Name = t.Sub == "固有名詞" });
        }
        return Write(words);
    }

    private static bool Joins(Token t, Token before)
    {
        bool verbal = before.Kind is "動詞" or "助動詞" or "形容詞" || before.Sub == "接続助詞";
        return t.Kind switch
        {
            "助動詞" => t.At(4) == "特殊・タ" && verbal || verbal && t.Base is not ("だ" or "です" or "らしい" or "じゃ" or "や") || before is { Kind: "助動詞", Base: "だ" or "です" },
            "助詞" => t.Sub == "接続助詞" && t.Surface is "て" or "で" or "ば" or "ちゃ" or "じゃ" && verbal && before.Kind != "助詞",
            "動詞" => t.Sub == "接尾" || t.Sub == "非自立" && t.Base is "てる" or "でる" or "ちゃう" or "じゃう" or "ちまう" or "じまう" or "とく" or "どく" or "てく" or "でく" or "とる" or "ちゃる" && verbal,
            "形容詞" => t.Sub == "接尾",
            "名詞" => t.Sub == "接尾" && t.Sub2 != "人名" || t.Sub == "非自立" && t.Surface == "さん",
            _ => false,
        };
    }

    private static string Reading(Token t, Token? next)
    {
        if (t.Surface == "何" && next != null && (next.Surface is "だ" or "です" or "で" or "の" or "でしょ" or "だっ" or "だろ" or "なら" or "なの" || next is { Kind: "名詞", Sub: "接尾" })) return "ナン";
        if (t.Surface == "日本") return "ニホン";
        if (t.Surface == "後" && t.At(8) == "ノチ") return "アト";
        var said = t.At(8);
        if (said.Length > 0 && said != "*" && said.All(c => IsKatakana(c) || c == 'ー')) return said;
        var kana = string.Concat(t.Surface.Select(Katakana));
        return kana.All(c => IsKatakana(c) || c == 'ー') ? Lengthen(kana) : "";
    }

    private static string Lengthen(string kana)
    {
        var b = new StringBuilder(kana);
        for (int i = 1; i < b.Length; i++)
            if (b[i] == 'ウ' && "オコソトノホモヨロゴゾドボポョクスツヌフムユルグズブプュ".Contains(b[i - 1])) b[i] = 'ー';
        return b.ToString();
    }

    private static readonly Dictionary<string, string> Phrases = new() { ["本当に"] = "ホントー ニ", ["夢みたい"] = "ユメ ミタイ", ["もう一度"] = "モー イチド", ["何でも"] = "ナンデモ", ["誰か"] = "ダレカ", ["初めまして"] = "ハジメマシテ", ["これから"] = "コレ カラ" };

    private static readonly Dictionary<string, string> Fixed = new()
    {
        ["一人"] = "ヒトリ", ["二人"] = "フタリ", ["四人"] = "ヨニン",
        ["二日"] = "フツカ", ["三日"] = "ミッカ", ["四日"] = "ヨッカ", ["五日"] = "イツカ", ["六日"] = "ムイカ", ["七日"] = "ナノカ", ["八日"] = "ヨーカ", ["九日"] = "ココノカ",
        ["十日"] = "トーカ", ["十四日"] = "ジューヨッカ", ["二十日"] = "ハツカ", ["二十四日"] = "ニジューヨッカ", ["二十歳"] = "ハタチ",
        ["四月"] = "シガツ", ["七月"] = "シチガツ", ["九月"] = "クガツ", ["四時"] = "ヨジ", ["七時"] = "シチジ", ["九時"] = "クジ", ["四年"] = "ヨネン",
        ["一晩"] = "ヒトバン", ["二晩"] = "フタバン", ["一言"] = "ヒトコト", ["一息"] = "ヒトイキ", ["一目"] = "ヒトメ", ["一月"] = "イチガツ",
    };

    private static readonly Dictionary<string, (string Plain, string Hard, string Voiced)> Counters = new()
    {
        ["本"] = ("ホン", "ッポン", "ボン"), ["匹"] = ("ヒキ", "ッピキ", "ビキ"), ["杯"] = ("ハイ", "ッパイ", "バイ"), ["分"] = ("フン", "ップン", "プン"), ["百"] = ("ヒャク", "ッピャク", "ビャク"),
        ["回"] = ("カイ", "ッカイ", "カイ"), ["個"] = ("コ", "ッコ", "コ"), ["階"] = ("カイ", "ッカイ", "ガイ"),
        ["歳"] = ("サイ", "ッサイ", "サイ"), ["才"] = ("サイ", "ッサイ", "サイ"), ["冊"] = ("サツ", "ッサツ", "サツ"), ["週"] = ("シュー", "ッシュー", "シュー"), ["週間"] = ("シューカン", "ッシューカン", "シューカン"),
        ["ヶ月"] = ("カゲツ", "ッカゲツ", "カゲツ"), ["か月"] = ("カゲツ", "ッカゲツ", "カゲツ"), ["カ月"] = ("カゲツ", "ッカゲツ", "カゲツ"), ["年"] = ("ネン", "", "ネン"), ["人"] = ("ニン", "", "ニン"), ["日"] = ("ニチ", "", "ニチ"),
        ["月"] = ("ガツ", "", "ガツ"), ["時"] = ("ジ", "", "ジ"), ["つ"] = ("ツ", "", "ツ"),
    };

    private static readonly string[] Things = ["", "ヒトツ", "フタツ", "ミッツ", "ヨッツ", "イツツ", "ムッツ", "ナナツ", "ヤッツ", "ココノツ"];

    private static Word? Number(List<Token> tokens, int start, out int used)
    {
        int end = start;
        while (end < tokens.Count && tokens[end].Number) end++;
        used = end - start;
        var digits = string.Concat(tokens.Skip(start).Take(used).Select(t => t.Surface));
        var arabic = string.Concat(digits.Select(Half));
        bool plain = arabic.All(char.IsAsciiDigit);
        var kanji = !plain ? digits : long.TryParse(arabic, out var value) && value is > 0 and < 100 ? Kanji((int)value) : "";
        var counter = end < tokens.Count ? tokens[end].Surface : "";

        if (kanji.Length > 0 && Fixed.TryGetValue(kanji + counter, out var special))
        {
            used++;
            return new Word { Kana = special, Surface = digits + counter };
        }
        if (counter == "つ" && kanji.Length == 1 && "一二三四五六七八九".IndexOf(kanji[0]) is var at and >= 0)
        {
            used++;
            return new Word { Kana = Things[at + 1], Surface = digits + counter };
        }
        if (kanji.Length == 0) return new Word { Surface = arabic };
        if (kanji.Any(c => !"〇一二三四五六七八九十百千万億".Contains(c))) return null;

        var kana = Spell(kanji);
        if (counter == "回" && end + 1 < tokens.Count && tokens[end + 1].Surface[0] == '復') counter = "";
        if (!Counters.TryGetValue(counter, out var c)) return plain ? new Word { Surface = arabic } : new Word { Kana = kana, Surface = digits };
        used++;
        char unit = kanji[^1];
        string tail = c.Plain;
        if (c.Hard.Length > 0 && (unit is '一' or '八' or '十' or '百' || unit == '六' && "カコハヒフホ".Contains(c.Plain[0])))
        {
            kana = kana[..^(unit == '十' ? 2 : 1)] + (unit == '十' ? "ュ" : "");
            tail = c.Hard;
        }
        else if (unit == '三' || unit == '四' && counter == "分") tail = c.Voiced;
        return new Word { Kana = kana + tail, Surface = digits + counter };
    }

    private static string Kanji(int n)
    {
        const string digits = "〇一二三四五六七八九";
        if (n < 10) return digits[n].ToString();
        return (n / 10 > 1 ? digits[n / 10].ToString() : "") + "十" + (n % 10 > 0 ? digits[n % 10].ToString() : "");
    }

    private static string Spell(string kanji)
    {
        var kana = string.Concat(kanji.Select(c => c switch
        {
            '〇' => "ゼロ", '一' => "イチ", '二' => "ニ", '三' => "サン", '四' => "ヨン", '五' => "ゴ", '六' => "ロク", '七' => "ナナ", '八' => "ハチ", '九' => "キュー",
            '十' => "ジュー", '百' => "ヒャク", '千' => "セン", '万' => "マン", _ => "オク",
        }));
        return kana.Replace("サンヒャク", "サンビャク").Replace("ロクヒャク", "ロッピャク").Replace("ハチヒャク", "ハッピャク").Replace("サンセン", "サンゼン").Replace("ハチセン", "ハッセン");
    }

    private static string Write(List<Word> words)
    {
        var b = new StringBuilder();
        bool capital = true, glue = true;
        for (int k = 0; k < words.Count; k++)
        {
            var w = words[k];
            if (k > 0 && words[k - 1] is { Mark: true, Surface: [.., '」' or '』'] } && w.Kana is "ト" or "ッテ") capital = false;
            if (w.Mark)
            {
                foreach (char c in w.Surface)
                {
                    char m = c switch { '、' or '，' => ',', '。' or '．' => '.', '「' or '『' or '」' or '』' => '"', '・' => ' ', '〜' or '～' => '~', '　' => ' ', _ => Half(c) };
                    bool opening = c is '「' or '『' or '（' or '(' or '【' or '［' or '[' or '“';
                    if (opening && b.Length > 0 && b[^1] != ' ' && !glue) b.Append(' ');
                    b.Append(m);
                    glue = opening || m is ' ' or '-' or '/';
                    if (m is '.' or '!' or '?' || opening) capital = true;
                }
                continue;
            }
            var text = w.Kana.Length > 0 ? Latin(w.Kana) + w.Suffix : string.Concat(w.Surface.Select(Half));
            if (text.Length == 0) continue;
            if (!glue && b.Length > 0) b.Append(' ');
            if (w.Kana.Length > 0 && (capital || w.Name)) text = char.ToUpperInvariant(text[0]) + text[1..];
            b.Append(text);
            capital = glue = false;
        }
        return b.ToString().Trim();
    }

    public static string Latin(string kana)
    {
        var b = new StringBuilder();
        for (int i = 0; i < kana.Length; i++)
        {
            char c = kana[i];
            if (c == 'ー')
            {
                if (b.Length > 0 && "aiueo".IndexOf(b[^1]) is var v and >= 0) b[^1] = "āīūēō"[v];
                continue;
            }
            if (c == 'ッ')
            {
                if (i + 1 >= kana.Length) continue;
                var next = Syllable(kana, i + 1).Text;
                if (next.Length > 0 && !"aiueon".Contains(next[0])) b.Append(next.StartsWith("ch") ? 't' : next[0]);
                continue;
            }
            if (c == 'ン')
            {
                b.Append('n');
                if (i + 1 < kana.Length && Syllable(kana, i + 1).Text is { Length: > 0 } after && "aiueoy".Contains(after[0])) b.Append('\'');
                continue;
            }
            var (text, length) = Syllable(kana, i);
            b.Append(text);
            i += length - 1;
        }
        return b.ToString();
    }

    private static (string Text, int Length) Syllable(string kana, int i)
    {
        if (i + 1 < kana.Length && Pairs.TryGetValue(kana.Substring(i, 2), out var pair)) return (pair, 2);
        return (Singles.GetValueOrDefault(kana[i], ""), 1);
    }

    private static readonly Dictionary<char, string> Singles = Table(
        "ア a イ i ウ u エ e オ o カ ka キ ki ク ku ケ ke コ ko サ sa シ shi ス su セ se ソ so タ ta チ chi ツ tsu テ te ト to ナ na ニ ni ヌ nu ネ ne ノ no " +
        "ハ ha ヒ hi フ fu ヘ he ホ ho マ ma ミ mi ム mu メ me モ mo ヤ ya ユ yu ヨ yo ラ ra リ ri ル ru レ re ロ ro ワ wa ヲ o ヰ i ヱ e " +
        "ガ ga ギ gi グ gu ゲ ge ゴ go ザ za ジ ji ズ zu ゼ ze ゾ zo ダ da ヂ ji ヅ zu デ de ド do バ ba ビ bi ブ bu ベ be ボ bo パ pa ピ pi プ pu ペ pe ポ po ヴ vu " +
        "ァ a ィ i ゥ u ェ e ォ o ャ ya ュ yu ョ yo ヮ wa ヵ ka ヶ ka").ToDictionary(p => p.Key[0], p => p.Value);

    private static readonly Dictionary<string, string> Pairs = Table(
        "キャ kya キュ kyu キョ kyo シャ sha シュ shu ショ sho シェ she チャ cha チュ chu チョ cho チェ che ニャ nya ニュ nyu ニョ nyo ヒャ hya ヒュ hyu ヒョ hyo " +
        "ミャ mya ミュ myu ミョ myo リャ rya リュ ryu リョ ryo ギャ gya ギュ gyu ギョ gyo ジャ ja ジュ ju ジョ jo ジェ je ビャ bya ビュ byu ビョ byo ピャ pya ピュ pyu ピョ pyo " +
        "ファ fa フィ fi フェ fe フォ fo フュ fyu ティ ti ディ di トゥ tu ドゥ du テュ tyu デュ dyu ウィ wi ウェ we ウォ wo ヴァ va ヴィ vi ヴェ ve ヴォ vo ツァ tsa ツィ tsi ツェ tse ツォ tso イェ ye");

    private static Dictionary<string, string> Table(string text) =>
        text.Split(' ', StringSplitOptions.RemoveEmptyEntries).Chunk(2).ToDictionary(p => p[0], p => p[1]);

    private static bool IsKanji(char c) => c is >= '一' and <= '鿿' or '々';

    private static bool IsKatakana(char c) => c is >= 'ァ' and <= 'ヺ';

    private static char Katakana(char c) => c is >= 'ぁ' and <= 'ゖ' ? (char)(c + 0x60) : c;

    private static char Half(char c) => c is >= '！' and <= '～' ? (char)(c - 0xFEE0) : c;
}
