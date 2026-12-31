using System.Globalization;

namespace Translato.Core;

public static class LanguageDetector
{
    public enum Script { None, Latin, Cyrillic, Greek, Arabic, Hebrew, Devanagari, Thai, Hangul, Kana, Han }

    public static Script MainScript(string text)
    {
        var counts = Count(text);
        if (counts.Count == 0) return Script.None;
        if (counts.TryGetValue(Script.Kana, out var kana) && counts.TryGetValue(Script.Han, out var han) && kana * 5 >= han)
            return Script.Kana;
        return counts.MaxBy(p => p.Value).Key;
    }

    private static Dictionary<Script, int> Count(string text)
    {
        var counts = new Dictionary<Script, int>();
        foreach (var ch in text)
        {
            var s = Of(ch);
            if (s != Script.None) counts[s] = counts.GetValueOrDefault(s) + 1;
        }
        return counts;
    }

    public static Script Of(char c)
    {
        if (c < 'A') return Script.None;
        if (c is >= 'A' and <= 'Z' or >= 'a' and <= 'z' or >= 'À' and <= 'ɏ' or >= 'Ḁ' and <= 'ỿ')
            return c is '×' or '÷' ? Script.None : Script.Latin;
        if (c is >= 'Ѐ' and <= 'ӿ' or >= 'Ԁ' and <= 'ԯ') return Script.Cyrillic;
        if (c is >= 'Ͱ' and <= 'Ͽ') return Script.Greek;
        if (c is >= '؀' and <= 'ۿ' or >= 'ݐ' and <= 'ݿ') return Script.Arabic;
        if (c is >= '֐' and <= '׿') return Script.Hebrew;
        if (c is >= 'ऀ' and <= 'ॿ') return Script.Devanagari;
        if (c is >= '฀' and <= '๿') return Script.Thai;
        if (c is >= '가' and <= '힯' or >= 'ᄀ' and <= 'ᇿ' or >= '㄰' and <= '㆏') return Script.Hangul;
        if (c is >= '぀' and <= 'ヿ' or >= 'ㇰ' and <= 'ㇿ' or >= 'ｦ' and <= 'ﾟ') return Script.Kana;
        if (c is >= '一' and <= '鿿' or >= '㐀' and <= '䶿' or >= '豈' and <= '﫿') return Script.Han;
        return Script.None;
    }

    public static Script ScriptOf(string code) => Languages.Primary(code) switch
    {
        "ru" or "uk" or "be" or "bg" or "sr" or "kk" => Script.Cyrillic,
        "el" => Script.Greek,
        "ar" => Script.Arabic,
        "he" => Script.Hebrew,
        "hi" => Script.Devanagari,
        "th" => Script.Thai,
        "ko" => Script.Hangul,
        "ja" => Script.Kana,
        "zh" => Script.Han,
        _ => Script.Latin,
    };

    public static string? Detect(string text)
    {
        switch (MainScript(text))
        {
            case Script.None: return null;
            case Script.Kana: return "ja";
            case Script.Hangul: return "ko";
            case Script.Han: return IsTraditional(text) ? "zh-TW" : "zh-CN";
            case Script.Greek: return "el";
            case Script.Arabic: return "ar";
            case Script.Hebrew: return "he";
            case Script.Devanagari: return "hi";
            case Script.Thai: return "th";
            case Script.Cyrillic: return Cyrillic(text);
            default: return Latin(text);
        }
    }

    private static readonly Dictionary<string, string[]> CyrillicWords = new()
    {
        ["ru"] = ["и", "в", "не", "на", "что", "я", "с", "он", "как", "это", "по", "но", "из", "у", "за", "от", "то", "все", "так", "его", "для", "мы", "вы", "уже", "или", "нет", "был", "если", "только", "когда", "есть", "чтобы", "ещё", "еще", "очень"],
        ["uk"] = ["і", "в", "не", "на", "що", "я", "з", "він", "як", "це", "по", "але", "від", "та", "й", "для", "ми", "ви", "вже", "або", "ні", "був", "якщо", "тільки", "коли", "є", "щоб", "ще", "дуже"],
        ["be"] = ["і", "ў", "не", "на", "што", "я", "з", "ён", "як", "гэта", "па", "але", "ад", "ці", "для", "мы", "вы", "ужо", "калі", "толькі", "ёсць", "каб", "яшчэ"],
        ["bg"] = ["и", "в", "не", "на", "че", "аз", "с", "той", "как", "това", "по", "но", "от", "за", "да", "се", "е", "са", "ще", "или", "няма", "беше", "ако", "само", "когато", "има", "много"],
        ["sr"] = ["и", "у", "не", "на", "да", "је", "се", "са", "као", "то", "али", "од", "за", "ми", "ви", "већ", "или", "био", "ако", "само", "када", "има", "веома"],
        ["kk"] = ["және", "мен", "бұл", "бар", "жоқ", "үшін", "сен", "ол", "біз", "сіз", "да", "де", "ғана", "қалай", "емес", "болды", "кейін", "керек"],
    };

    private static readonly char[] RussianOnly = ['ы', 'э', 'ё'];

    public static bool HasMarkersOf(string text, string code)
    {
        var lower = text.ToLowerInvariant();
        return Languages.Primary(code) switch
        {
            "ru" => lower.IndexOfAny(RussianOnly) >= 0,
            "uk" => lower.IndexOfAny(['і', 'ї', 'є', 'ґ']) >= 0,
            "be" => lower.Contains('ў'),
            _ => false,
        };
    }

    private static string Cyrillic(string text)
    {
        var lower = text.ToLowerInvariant();
        if (lower.IndexOfAny(['ә', 'ғ', 'қ', 'ң', 'ө', 'ұ', 'ү', 'һ']) >= 0) return "kk";
        if (lower.IndexOfAny(['ђ', 'ћ', 'џ', 'љ', 'њ', 'ј']) >= 0) return "sr";
        if (lower.Contains('ў')) return "be";
        if (lower.IndexOfAny(['ї', 'є', 'ґ']) >= 0) return "uk";
        bool ruMarks = lower.IndexOfAny(RussianOnly) >= 0;
        if (lower.Contains('і')) return ruMarks ? "be" : "uk";
        if (ruMarks) return "ru";
        var best = BestByWords(lower, CyrillicWords);
        if (best != null) return best;
        if (lower.Contains('і')) return "uk";
        return "ru";
    }

    private static readonly Dictionary<string, string[]> LatinWords = new()
    {
        ["en"] = ["the", "and", "of", "to", "you", "is", "in", "it", "that", "for", "with", "on", "are", "this", "be", "your", "have", "not", "was", "can", "will", "what", "all", "my", "we", "do", "at", "from", "or", "if"],
        ["de"] = ["der", "die", "und", "das", "ist", "nicht", "ich", "du", "sie", "es", "ein", "eine", "zu", "mit", "den", "auf", "für", "von", "dem", "sich", "auch", "wir", "ihr", "noch", "wie", "aber", "oder", "wenn", "kann", "hier"],
        ["fr"] = ["le", "la", "les", "et", "de", "des", "un", "une", "est", "pas", "je", "vous", "il", "que", "qui", "dans", "pour", "sur", "avec", "ce", "ne", "nous", "mais", "ou", "du", "au", "plus", "tu", "son", "être"],
        ["es"] = ["el", "la", "los", "las", "y", "de", "que", "en", "un", "una", "es", "no", "por", "con", "para", "se", "su", "lo", "al", "del", "como", "más", "pero", "yo", "tu", "está", "muy", "hay", "este", "esta"],
        ["it"] = ["il", "la", "le", "e", "di", "che", "un", "una", "è", "non", "per", "con", "sono", "del", "della", "gli", "lo", "si", "ma", "come", "anche", "io", "tu", "questo", "questa", "più", "ho", "hai", "nel", "alla"],
        ["pt"] = ["o", "a", "os", "as", "e", "de", "que", "em", "um", "uma", "é", "não", "por", "com", "para", "se", "do", "da", "dos", "das", "no", "na", "mais", "mas", "eu", "você", "isso", "este", "esta", "muito", "está", "ele", "ela", "também", "agora", "ainda", "onde", "acho", "tem", "foi", "seu", "sua", "nós", "aqui"],
        ["pl"] = ["i", "w", "nie", "na", "się", "to", "jest", "że", "z", "do", "co", "jak", "ale", "o", "tak", "od", "po", "za", "czy", "już", "tylko", "jestem", "może", "dla", "tego", "ten", "bardzo", "są", "być", "mnie"],
        ["cs"] = ["a", "v", "se", "na", "je", "že", "to", "s", "z", "do", "jak", "ale", "o", "tak", "od", "po", "za", "jsem", "jsou", "být", "pro", "už", "jen", "může", "tento", "velmi", "není", "byl", "které", "když"],
        ["nl"] = ["de", "het", "een", "en", "van", "is", "in", "niet", "ik", "je", "dat", "die", "op", "te", "met", "voor", "zijn", "er", "maar", "om", "ook", "als", "aan", "wat", "bij", "nog", "naar", "kan", "wij", "jij"],
        ["sv"] = ["och", "att", "det", "som", "en", "är", "på", "för", "med", "inte", "jag", "du", "har", "den", "av", "till", "om", "ett", "vi", "men", "kan", "var", "så", "från", "eller", "här", "nu", "mycket", "också", "ska"],
        ["da"] = ["og", "at", "det", "som", "en", "er", "på", "for", "med", "ikke", "jeg", "du", "har", "den", "af", "til", "om", "et", "vi", "men", "kan", "var", "så", "fra", "eller", "her", "nu", "meget", "også", "skal"],
        ["nb"] = ["og", "at", "det", "som", "en", "er", "på", "for", "med", "ikke", "jeg", "du", "har", "den", "av", "til", "om", "et", "vi", "men", "kan", "var", "så", "fra", "eller", "her", "nå", "mye", "også", "skal"],
        ["fi"] = ["ja", "on", "ei", "se", "että", "hän", "oli", "ole", "mutta", "kun", "niin", "kuin", "minä", "sinä", "me", "te", "tämä", "joka", "jos", "vain", "nyt", "myös", "olen", "olet", "ovat", "voi", "sen", "mitä", "kanssa", "tai"],
        ["tr"] = ["ve", "bir", "bu", "da", "de", "için", "ile", "ne", "çok", "ben", "sen", "o", "biz", "siz", "değil", "var", "yok", "gibi", "daha", "ama", "mi", "mı", "şey", "olarak", "kadar", "her", "sonra", "en", "nasıl", "şimdi"],
        ["hu"] = ["a", "az", "és", "hogy", "nem", "is", "egy", "van", "meg", "de", "ez", "csak", "már", "még", "volt", "mint", "vagy", "én", "te", "mi", "ti", "ki", "mit", "itt", "ott", "nagyon", "lesz", "kell", "minden", "aki"],
        ["ro"] = ["și", "în", "de", "la", "cu", "pe", "nu", "un", "o", "este", "că", "să", "se", "din", "pentru", "mai", "ce", "sunt", "dar", "sau", "eu", "tu", "noi", "voi", "acest", "această", "foarte", "fost", "când", "aici"],
        ["id"] = ["dan", "yang", "di", "ini", "itu", "dengan", "untuk", "tidak", "dari", "ke", "akan", "ada", "saya", "kamu", "kami", "mereka", "juga", "sudah", "bisa", "atau", "pada", "dalam", "apa", "sangat", "harus", "lagi", "belum", "karena", "jika", "oleh"],
        ["vi"] = ["và", "của", "là", "có", "không", "được", "cho", "này", "với", "các", "những", "một", "trong", "người", "tôi", "bạn", "đã", "sẽ", "để", "khi", "thì", "đó", "rất", "cũng", "như", "nhưng", "hay", "từ", "ra", "vào"],
    };

    private static readonly HashSet<string> EnglishLabels =
    [
        "new", "game", "load", "loading", "save", "saved", "settings", "quit", "exit", "back", "play", "resume", "wait", "press", "key", "button",
        "health", "strength", "damage", "weapon", "weapons", "armor", "shield", "sword", "items", "inventory", "map", "quests", "skills", "sound",
        "graphics", "volume", "language", "yes", "close", "open", "next", "previous", "help", "search", "file", "edit", "view", "tools", "window",
        "delete", "remove", "add", "buy", "sell", "shop", "rewards", "enemy", "enemies", "attack", "speed", "power", "create", "choose", "select",
        "change", "apply", "controls", "brightness", "low", "high", "off", "out", "now", "here", "how", "why", "who", "when", "where", "they",
        "she", "his", "just", "get", "know", "think", "look", "see", "need", "want", "take", "give", "good", "bad", "right", "left", "up", "down",
        "first", "more", "less", "than", "then", "options", "credits", "achievements", "multiplayer", "singleplayer", "resolution", "fullscreen",
        "campaign", "continue", "character", "abilities", "spells", "difficulty", "easy", "hard", "upgrade", "equip", "cancel", "accept", "decline",
        "retry", "restart", "friends", "chapter", "score", "leaderboard", "account", "login", "logout", "password", "download", "upload", "install",
    ];

    public static bool LooksEnglish(string text)
    {
        var words = Words(text.ToLowerInvariant()).Where(w => w.Count(char.IsLetter) >= 2).ToList();
        int hits = words.Count(w => EnglishLabels.Contains(w) || LatinWords["en"].Contains(w));
        return hits > 0 && hits * 2 >= words.Count;
    }

    private static string? Latin(string text)
    {
        var lower = text.ToLowerInvariant();
        if (lower.IndexOfAny(['ơ', 'ư', 'đ', 'ạ', 'ả', 'ấ', 'ầ', 'ẩ', 'ẫ', 'ậ', 'ắ', 'ằ', 'ặ', 'ẹ', 'ẻ', 'ẽ', 'ế', 'ề', 'ể', 'ễ', 'ệ', 'ỉ', 'ị', 'ọ', 'ỏ', 'ố', 'ồ', 'ổ', 'ỗ', 'ộ', 'ớ', 'ờ', 'ở', 'ỡ', 'ợ', 'ụ', 'ủ', 'ứ', 'ừ', 'ử', 'ữ', 'ự', 'ỳ', 'ỵ', 'ỷ', 'ỹ']) >= 0) return "vi";
        if (lower.IndexOfAny(['ł', 'ą', 'ę', 'ś', 'ź', 'ż', 'ń']) >= 0) return "pl";
        if (lower.IndexOfAny(['ř', 'ů', 'ě']) >= 0) return "cs";
        if (lower.IndexOfAny(['ğ', 'ş', 'ı']) >= 0) return "tr";
        if (lower.IndexOfAny(['ő', 'ű']) >= 0) return "hu";
        if (lower.IndexOfAny(['ș', 'ț', 'ă']) >= 0) return "ro";
        if (lower.Contains('ß')) return "de";
        if (lower.IndexOfAny(['ñ', '¿', '¡']) >= 0) return "es";
        if (lower.IndexOfAny(['ã', 'õ']) >= 0) return "pt";
        var best = BestByWords(lower, LatinWords);
        if (best != null) return best;
        if (lower.IndexOfAny(['ä', 'ö', 'ü']) >= 0) return "de";
        if (lower.IndexOfAny(['å', 'æ', 'ø']) >= 0) return "sv";
        if (lower.IndexOfAny(['ç', 'œ', 'ê', 'è', 'à', 'ù', 'î', 'ô', 'û', 'ë', 'ï']) >= 0) return "fr";
        return null;
    }

    public static int CommonWordHits(string text)
    {
        var words = Words(text.ToLowerInvariant());
        int best = 0;
        foreach (var list in LatinWords.Values.Concat(CyrillicWords.Values))
            best = Math.Max(best, words.Count(w => w.Length >= 2 && list.Contains(w)));
        return best;
    }

    private static string[] Words(string lower) =>
        lower.Split((char[])[' ', '\n', '\r', '\t', ',', '.', '!', '?', ';', ':', '"', '«', '»', '(', ')', '[', ']', '—', '-', '…', '“', '”', '„', '\'', '/'],
            StringSplitOptions.RemoveEmptyEntries);

    private static string? BestByWords(string lower, Dictionary<string, string[]> lists)
    {
        var words = Words(lower);
        if (words.Length == 0) return null;
        string? best = null;
        double bestScore = 0;
        foreach (var (lang, list) in lists)
        {
            double score = words.Where(w => list.Contains(w)).Sum(w => w.Length >= 3 ? 2.0 : 1.0);
            if (score > bestScore)
            {
                bestScore = score;
                best = lang;
            }
        }
        return bestScore >= 1.5 ? best : null;
    }

    private const string TraditionalOnly = "們這個來說時會為學國對後點開關見長門問題經過樣東車發還與動應認愛聽話讀寫買賣錢體氣電機頭實現從離";
    private const string SimplifiedOnly = "们这个来说时会为学国对后点开关见长门问题经过样东车发还与动应认爱听话读写买卖钱体气电机头实现从离";

    private static bool IsTraditional(string text)
    {
        int t = 0, s = 0;
        var e = StringInfo.GetTextElementEnumerator(text);
        while (e.MoveNext())
        {
            var ch = e.GetTextElement();
            if (ch.Length != 1) continue;
            if (TraditionalOnly.Contains(ch[0]) && !SimplifiedOnly.Contains(ch[0])) t++;
            else if (SimplifiedOnly.Contains(ch[0]) && !TraditionalOnly.Contains(ch[0])) s++;
        }
        return t > s;
    }
}
