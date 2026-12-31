using System.Drawing;
using System.Text;
using Translato.Core;
using Translato.Native;
using Translato.Ocr;
using Translato.Translation;

internal static class SelfTest
{
    private static int _failed;

    private static void Check(string name, bool ok, string detail = "")
    {
        Console.WriteLine($"{(ok ? "OK  " : "FAIL")} {name}{(ok || detail == "" ? "" : "  — " + detail)}");
        if (!ok) _failed++;
    }

    private static bool Throws(Action a)
    {
        try
        {
            a();
            return false;
        }
        catch
        {
            return true;
        }
    }

    public static int Run()
    {
        const string notes = @"### What's new
- **Bold** and `code` [link](https://x.y)
- Two

<details>
<summary>Русский</summary>

- Раз
- Два
- Три

</details>

### Download
- **Setup.exe**: installer";
        Check("Описание версии: русский", ReleaseNotes.For(notes, "ru").SequenceEqual(["Раз", "Два", "Три"]));
        Check("Описание версии: английский для остальных", ReleaseNotes.For(notes, "pt-BR").SequenceEqual(["Bold and code link", "Two"]));
        Check("Описание версии: нет украинского — английский", ReleaseNotes.For(notes, "uk").Count == 2);
        Check("Описание версии: пустое", ReleaseNotes.For(null, "ru").Count == 0 && ReleaseNotes.For("text", "en").Count == 0);
        var cjk = string.Concat(Enumerable.Repeat("这是一个很长的句子没有任何空格用来测试分段功能是否正常工作", 12));
        var jp = string.Concat(Enumerable.Repeat("これはテストです。", 40));
        var en = string.Join(" ", Enumerable.Repeat("This sentence is here to make the paragraph long enough.", 20));
        foreach (var (name, text) in new[] { ("CJK без знаков", cjk), ("японский с 。", jp), ("английский", en) })
        {
            var parts = TextLayout.SplitChunks(text);
            int max = parts.Max(p => Encoding.UTF8.GetByteCount(p));
            Check($"SplitChunks {name}: {parts.Count} кусков, макс. {max} байт", max <= 480 && parts.Count > 1);
            Check($"SplitChunks {name}: текст не потерян",
                string.Concat(parts).Replace(" ", "") == text.Replace(" ", ""));
        }

        var samples = new (string Text, string Lang)[]
        {
            ("Wait, did you just hear that noise? I think someone is following us.", "en"),
            ("Подожди, ты слышал этот шум? Кажется, за нами кто-то идёт.", "ru"),
            ("Зачекай, ти чув цей шум? Здається, за нами хтось іде.", "uk"),
            ("Сіз бұл дыбысты естідіңіз бе? Біз үшін бұл маңызды.", "kk"),
            ("Warte, hast du das Geräusch gehört? Ich glaube, jemand folgt uns.", "de"),
            ("Attends, tu as entendu ce bruit ? Je pense que quelqu’un nous suit.", "fr"),
            ("Espera, ¿oíste ese ruido? Creo que alguien nos está siguiendo.", "es"),
            ("Aspetta, hai sentito quel rumore? Penso che qualcuno ci stia seguendo.", "it"),
            ("Espere, você ouviu esse barulho? Acho que alguém está nos seguindo.", "pt"),
            ("Czekaj, słyszałeś ten hałas? Myślę, że ktoś nas śledzi.", "pl"),
            ("Bekle, o sesi duydun mu? Sanırım biri bizi takip ediyor.", "tr"),
            ("待って、今の音が聞こえた？誰かが私たちをつけているみたい。", "ja"),
            ("잠깐, 방금 그 소리 들었어? 누군가 우리를 따라오는 것 같아.", "ko"),
            ("等等，你听到那个声音了吗？我觉得有人在跟着我们。", "zh-CN"),
            ("等等，你聽到那個聲音了嗎？我覺得有人在跟著我們。", "zh-TW"),
        };
        foreach (var (text, lang) in samples)
        {
            var got = LanguageDetector.Detect(text);
            Check($"Язык {lang}", got == lang, $"определён как {got}");
        }
        Check("Русская надпись при переводе на русский не переводится",
            !TextLayout.WorthTranslating("Настройки звука и графики", Languages.AutoCode, "ru"));
        Check("Английская надпись при переводе на русский переводится",
            TextLayout.WorthTranslating("Sound and graphics settings", Languages.AutoCode, "ru"));
        Check("Украинский → русский: украинский текст переводится",
            TextLayout.WorthTranslating("Налаштування звуку", "uk", "ru"));
        Check("Английский → русский: русская надпись не переводится",
            !TextLayout.WorthTranslating("Настройки", "en", "ru"));

        foreach (var (name, menu, target) in new[]
                 {
                     ("немецкое меню → английский", "Neues Spiel|Spiel laden|Optionen|Beenden", "en"),
                     ("французское меню → английский", "Nouvelle partie|Charger|Sauvegarder|Quitter", "en"),
                     ("немецкий диалог → английский", "Warte, hast du das Geräusch gehört? Ich glaube, jemand folgt uns.|Was?|Los", "en"),
                     ("английское меню → немецкий", "New Game|Load|Settings|Quit", "de"),
                     ("английское меню → русский", "New Game|Inventory|Strength|Quit", "ru"),
                 })
        {
            var labels = menu.Split('|').Select(t => new TextBlock { Text = t }).ToList();
            var kept = TextLayout.ToTranslate(labels, Languages.AutoCode, target);
            Check($"Авто, {name}: все надписи переводятся", kept.Count == labels.Count, $"осталось {kept.Count} из {labels.Count}");
        }
        foreach (var (name, menu, target) in new[]
                 {
                     ("английское меню → английский", "New Game|Load|Settings|Quit", "en"),
                     ("английский экран → английский", "Wait, did you just hear that noise? I think we have to go.|Strength|Sound settings", "en"),
                     ("русское меню → русский", "Новая игра|Загрузить|Настройки|Выход", "ru"),
                 })
            Check($"Авто, {name}: не переводится",
                TextLayout.ToTranslate(menu.Split('|').Select(t => new TextBlock { Text = t }), Languages.AutoCode, target).Count == 0);
        foreach (var (name, texts, target, want) in new[]
                 {
                     ("русские надписи среди латиницы → русский", "Discord|Telegram Desktop|Настройки|Выход|Steam|Grimoire", "ru", "Discord|Telegram Desktop|Steam|Grimoire"),
                     ("английские надписи рядом с немецким текстом → немецкий",
                         "Graphics Settings|Character Creation|Achievements|Warte, hast du das Geräusch gehört? Ich glaube, jemand folgt uns.", "de",
                         "Graphics Settings|Character Creation|Achievements"),
                     ("меню настроек → английский", "Options|Credits|Achievements|Multiplayer", "en", ""),
                     ("меню экрана → английский", "Resolution|Fullscreen|Brightness", "en", ""),
                 })
        {
            var got = string.Join("|", TextLayout.ToTranslate(texts.Split('|').Select(t => new TextBlock { Text = t }), Languages.AutoCode, target).Select(b => b.Text));
            Check($"Авто, {name}", got == want, got);
        }
        var history = new LineHistory();
        history.ContextFor("Where are we going?", "en", "ru");
        history.Add("Where are we going?");
        history.ContextFor("Settings", Languages.AutoCode, "ru");
        Check("История реплик не теряется из-за надписи без языка", history.ContextFor("I think someone is here.", "en", "ru").Count == 1);
        Check("История реплик сбрасывается при смене языка", history.ContextFor("Ich glaube, jemand ist hier.", "de", "ru").Count == 0);
        Check("Мигающий курсор не меняет текст", TextLayout.Signature([new TextBlock { Text = "Your name: Alex|" }]) == TextLayout.Signature([new TextBlock { Text = "Your name: Alex" }]));
        Check("Короткая надпись без признаков: язык неизвестен", LanguageDetector.Detect("Neues Spiel\nBeenden") == null);

        foreach (var (culture, want) in new[]
                 {
                     ("es-ES", "es"), ("ru-RU", "ru"), ("en-US", "en"), ("pt-BR", "pt"), ("de-AT", "de"), ("zh-CN", "zh-CN"), ("zh-TW", "zh-TW"),
                     ("zh-Hant-HK", "zh-TW"), ("nb-NO", "nb"), ("nn-NO", "nb"), ("kk-KZ", "kk"), ("is-IS", "en"),
                 })
            Check($"Язык перевода для Windows {culture}", Languages.ForCulture(culture) == want, Languages.ForCulture(culture));

        FingerprintTest();
        LargeScreenTest();
        RetryTest();
        Check("SafeUri https с ключом", !Throws(() => Http.SafeUri("https://api.example.com", true)));
        Check("SafeUri http localhost с ключом", !Throws(() => Http.SafeUri("http://localhost:11434", true)));
        Check("SafeUri http в интернет без ключа запрещён", Throws(() => Http.SafeUri("http://example.com", false)));
        Check("SafeUri http в интернет с ключом запрещён", Throws(() => Http.SafeUri("http://example.com", true)));
        Check("SafeUri http 192.168.x без ключа", !Throws(() => Http.SafeUri("http://192.168.1.10:5000", false)));
        Check("SafeUri http 192.168.x с ключом запрещён", Throws(() => Http.SafeUri("http://192.168.1.10:5000", true)));
        Check("SafeUri ftp запрещён", Throws(() => Http.SafeUri("ftp://example.com", false)));

        var red = Secrets.Redact("Authorization: Bearer sk-abc/DEF+123=xyz and api_key=12345678");
        Check("Redact Bearer и api_key", !red.Contains("sk-abc") && !red.Contains("12345678"), red);

        using (var bmp = new Bitmap(400, 200))
        using (var g = Graphics.FromImage(bmp))
        {
            var block = new TextBlock
            {
                Text = "Hello", Translation = "Привет", X0 = 10, Y0 = 10, X1 = 120, Y1 = 40,
                LineHeight = 30, Lines = 1, RoomRight = 300, RoomLeft = 120, RoomDown = 100,
            };
            foreach (var radius in new[] { 0.0, 0.3, 40.0 })
            {
                var st = new OverlayStyle { CornerRadius = radius, Border = true, Outline = 2 };
                Check($"Отрисовка со скруглением {radius}",
                    !Throws(() => OverlayWindow.RenderLabels(g, [block], 0, 0, st)));
            }
        }

        foreach (var (text, want) in new[]
                 {
                     ("今日は天気がいいですね。", "Kyō wa tenki ga ii desu ne."), ("一人で大丈夫？", "Hitori de daijōbu?"), ("三日前から何も食べていない。", "Mikka mae kara nani mo tabete inai."),
                     ("もう食べちゃったよ。", "Mō tabechatta yo."), ("田中さんはどこにいますか？", "Tanaka-san wa doko ni imasu ka?"), ("敵は六本の剣を持つ！", "Teki wa roppon no ken o motsu!"),
                 })
            Check($"Ромадзи: {text}", Romaji.Of(text) == want, Romaji.Of(text));
        Check("Ромадзи только для японского", Romaji.Of("Hello world") == "" && Romaji.Of("装备详情", "zh") == "");

        RightToLeftTest();
        DisplaysTest();
        PartialBatchTest();
        AccessErrorTest();
        FallbackTest();
        RightToLeftDrawingTest();
        PlainTextTest();

        Console.WriteLine(_failed == 0 ? "Все проверки пройдены" : $"Не прошло: {_failed}");
        return _failed == 0 ? 0 : 1;
    }

    private static List<TextLayout.Word> Row(double y, double right, params string[] visualLeftToRight)
    {
        var words = new List<TextLayout.Word>();
        double x = right;
        foreach (var t in visualLeftToRight.Reverse())
        {
            double w = t.Length * 10;
            words.Add(new TextLayout.Word(t, x - w, y, x, y + 20));
            x -= w + 8;
        }
        return words;
    }

    private static void RightToLeftTest()
    {
        foreach (var (name, visual, want) in new[]
                 {
                     ("фраза", "كبير بيت هذا", "هذا بيت كبير"),
                     ("латиница внутри", "الآن Grand Theft Auto لعبة", "لعبة Grand Theft Auto الآن"),
                     ("числа внутри", "20 إلى 10 من", "من 10 إلى 20"),
                     ("тире у латиницы", "جديد - GTA 5 - لعبة", "لعبة - GTA 5 - جديد"),
                     ("иврит", "גדול בית זה", "זה בית גדול"),
                     ("английский не меняется", "This is a big house", "This is a big house"),
                     ("арабское слово в английской строке", "The word بيت means house", "The word بيت means house"),
                 })
        {
            var got = string.Join(" / ", TextLayout.BuildBlocks([Row(0, 900, visual.Split(' '))], false, rtl: name == "латиница внутри").Select(b => b.Text));
            Check($"Порядок слов справа налево: {name}", got == want, got);
        }
        var para = TextLayout.BuildBlocks([
            Row(0, 900, "الصغيرة القرية هذه في القديم البيت إلى الرجل ذهب".Split(' ')),
            Row(28, 900, "الباب عند طويلا وانتظر الماضي الأسبوع في".Split(' '))], false);
        Check("Арабский абзац из двух строк не разрывается", para.Count == 1 &&
            para[0].Text == "ذهب الرجل إلى البيت القديم في هذه القرية الصغيرة في الأسبوع الماضي وانتظر طويلا عند الباب", string.Join(" / ", para.Select(b => b.Text)));
    }

    private static void DisplaysTest()
    {
        static Display Screen(string id, int x, int y, int w, int h) => new(id, new RECT(x, y, x + w, y + h), 96);
        static string Show(RECT? r) => r is { } v ? $"{v.Left},{v.Top} {v.Width}×{v.Height}" : "ждёт монитор";
        var big = Screen("A", 0, 0, 3840, 2160);
        var small = Screen("A", 0, 0, 1920, 1080);
        var second = Screen("B", 3840, 0, 1920, 1080);
        var onBig = Displays.Describe(new RECT(400, 1600, 3400, 2000), big.Bounds, false, [big, second]);
        var onSecond = Displays.Describe(new RECT(3940, 800, 5540, 1000), second.Bounds, true, [big, second]);
        var legacy = new PinnedArea { X = 3940, Y = 800, Width = 1600, Height = 200 };
        foreach (var (name, area, screens, want) in new (string, PinnedArea, Display[], string)[]
                 {
                     ("ничего не изменилось", onBig, [big, second], "400,1600 3000×400"),
                     ("4K → 1080p", onBig, [small], "200,800 1500×200"),
                     ("возврат к 4K без сдвига", onBig, [big], "400,1600 3000×400"),
                     ("второй монитор отключён", onSecond, [big], "ждёт монитор"),
                     ("второй монитор сдвинулся", onSecond, [small, second with { Bounds = new RECT(1920, 0, 3840, 1080) }], "2020,800 1600×200"),
                     ("второй монитор подключён обратно", onSecond, [big, second], "3940,800 1600×200"),
                     ("другой монитор на том же месте", onSecond, [big, second with { Id = "C" }], "3940,800 1600×200"),
                     ("старые настройки, монитор есть", legacy, [big, second], "3940,800 1600×200"),
                     ("старые настройки, монитора нет", legacy, [big], "ждёт монитор"),
                 })
        {
            var got = Show(Displays.Place(area, screens));
            Check($"Область: {name}", got == want, got);
        }
        var tiny = Displays.Describe(new RECT(3800, 2140, 3840, 2160), big.Bounds, false, [big]);
        Check("Область у края остаётся на экране", Displays.Place(tiny, [Screen("A", 0, 0, 1280, 720)]) is { Right: <= 1280, Bottom: <= 720, Width: >= 20, Height: >= 10 });
        var json = System.Text.Json.JsonSerializer.Deserialize<PinnedArea>(System.Text.Json.JsonSerializer.Serialize(onSecond))!;
        Check("Область сохраняется вместе с монитором", Show(Displays.Place(json, [big, second])) == "3940,800 1600×200" && json.Screen == "B");
        var real = Displays.All();
        Check($"Мониторы этого компьютера определяются ({real.Count})", real.Count > 0 && real.All(d => d.Id.Length > 0 && d.Bounds.Width > 0) && real.Select(d => d.Id).Distinct().Count() == real.Count);
    }

    private static T WithServer<T>(Func<System.Net.HttpListenerRequest, (int Status, string Body)> reply, Func<string, T> use)
    {
        var listener = new System.Net.HttpListener();
        var url = $"http://localhost:{new Random().Next(43000, 48999)}";
        listener.Prefixes.Add(url + "/");
        listener.Start();
        var server = Task.Run(async () =>
        {
            while (listener.IsListening)
            {
                System.Net.HttpListenerContext ctx;
                try { ctx = await listener.GetContextAsync(); }
                catch { return; }
                var (status, body) = reply(ctx.Request);
                try
                {
                    ctx.Response.StatusCode = status;
                    ctx.Response.OutputStream.Write(Encoding.UTF8.GetBytes(body));
                    ctx.Response.Close();
                }
                catch { }
            }
        });
        try { return use(url); }
        finally { listener.Stop(); server.Wait(3000); }
    }

    private static string Quoted(string s) => System.Text.Json.JsonSerializer.Serialize(s);

    private static void PartialBatchTest()
    {
        foreach (var (name, status, body, texts, want) in new[]
                 {
                     ("одна строка с ошибкой сервиса", 200, "{\"responseStatus\":\"403\",\"responseDetails\":\"NO TRANSLATION\",\"responseData\":{\"translatedText\":\"\"}}", "a|bad|c|d", "+a||+c|+d"),
                     ("одна строка с HTTP 500", 500, "oops", "a|bad|c|d", "+a||+c|+d"),
                 })
        {
            var got = WithServer(
                r => r.QueryString["q"] == "bad" ? (status, body) : (200, $"{{\"responseStatus\":200,\"responseData\":{{\"translatedText\":{Quoted("+" + r.QueryString["q"])}}}}}"),
                url =>
                {
                    try { return string.Join("|", new MyMemoryTranslator("", url).TranslateAsync(texts.Split('|'), "en", "ru", CancellationToken.None).GetAwaiter().GetResult()); }
                    catch (PartialTranslationException e) { return string.Join("|", e.Texts); }
                    catch (Exception e) { return "весь пакет потерян: " + e.Message; }
                });
            Check($"MyMemory, {name}: остальные сохраняются", got == want, got);
        }
        int calls = 0;
        var quota = WithServer(
            r => Interlocked.Increment(ref calls) <= 5
                ? (200, $"{{\"responseStatus\":200,\"responseData\":{{\"translatedText\":{Quoted("+" + r.QueryString["q"])}}}}}")
                : (429, "{\"responseStatus\":\"429\",\"responseData\":{\"translatedText\":\"MYMEMORY WARNING: YOU USED ALL AVAILABLE FREE TRANSLATIONS FOR TODAY.\"}}"),
            url =>
            {
                try { new MyMemoryTranslator("", url).TranslateAsync(Enumerable.Range(0, 60).Select(i => $"line {i}").ToArray(), "en", "ru", CancellationToken.None).GetAwaiter().GetResult(); return (0, "без ошибки"); }
                catch (PartialTranslationException e) { return (e.Texts.Count(t => t != null), e.InnerException!.Message); }
                catch (Exception e) { return (0, e.Message); }
            });
        Check("MyMemory, лимит кончился посреди пакета: готовые строки сохраняются", quota.Item1 >= 4 && quota.Item2 == Loc.T("err.myMemoryQuota"), quota.ToString());
        Check("MyMemory, лимит кончился: остальные запросы не отправляются", calls <= 17, calls.ToString());
        var dead = WithServer(_ => (500, "oops"), url =>
        {
            try { new MyMemoryTranslator("", url).TranslateAsync(["a", "b"], "en", "ru", CancellationToken.None).GetAwaiter().GetResult(); return "без ошибки"; }
            catch (Exception e) { return e.GetType().Name; }
        });
        Check("MyMemory, не перевелось ничего: обычная ошибка", dead == nameof(TranslationException), dead);
    }

    private static void FallbackTest()
    {
        var before = SettingsStore.Current.Provider;
        SettingsStore.Current.Provider = "deepl";
        try
        {
            var asked = new System.Collections.Concurrent.ConcurrentQueue<string>();
            bool over = false;
            var log = WithServer(r =>
            {
                var q = r.QueryString["q"]!;
                asked.Enqueue(q);
                return over
                    ? (429, "{\"responseData\":{\"translatedText\":\"YOU USED ALL AVAILABLE FREE TRANSLATIONS FOR TODAY\"}}")
                    : (200, $"{{\"responseStatus\":200,\"responseData\":{{\"translatedText\":{Quoted("+" + q)}}}}}");
            }, url =>
            {
                var service = new TranslationService(url, (_, _) => throw new TranslationException("main service is down", quota: true));
                string Ask(params string[] texts)
                {
                    asked.Clear();
                    var o = service.TranslateAsync(texts, "en", "ru", CancellationToken.None).GetAwaiter().GetResult();
                    return string.Join("|", o.Texts.Select((t, i) => o.Failed[i] ? "!" : t)) + " / " + string.Join(",", asked.Order()) + " / " + o.Quota;
                }
                var result = new List<string> { Ask("one", "two"), Ask("one", "two"), Ask("one", "three") };
                over = true;
                result.Add(Ask("one", "four"));
                service.ClearCache();
                over = false;
                result.Add(Ask("one"));
                return result;
            });
            string[] want = ["+one|+two / one,two / False", "+one|+two /  / False", "+one|+three / three / False", "+one|! / four / True", "+one / one / False"];
            string[] names = ["первый раз спрашивает всё", "повтор берётся из памяти", "спрашивает только новое", "лимит кончился, готовое сохраняется", "после смены сервиса память очищена"];
            for (int i = 0; i < want.Length; i++) Check($"Запасной сервис: {names[i]}", log[i] == want[i], log[i]);
        }
        finally
        {
            SettingsStore.Current.Provider = before;
        }
        foreach (var (status, body, want) in new[]
                 {
                     (429, "{}", true), (456, "", true), (402, "{}", true), (403, "YOU USED ALL AVAILABLE FREE TRANSLATIONS", true), (500, "", false), (403, "{}", false),
                 })
        {
            var got = WithServer(_ => (status, body), url =>
            {
                try { Http.SendAsync(new HttpRequestMessage(HttpMethod.Get, url), CancellationToken.None).GetAwaiter().GetResult(); return false; }
                catch (TranslationException e) { return e.Quota; }
            });
            Check($"Ответ {status} {(want ? "считается" : "не считается")} исчерпанным лимитом", got == want);
        }
    }

    private static void PlainTextTest()
    {
        static TextBlock At(string text, string translation, double x, double y, int lines = 1) =>
            new() { Text = text, Translation = translation, X0 = x, X1 = x + 100, Y0 = y, Y1 = y + 30 * lines, LineHeight = 30, Lines = lines };
        var text = TextLayout.PlainText([At("Load", "Загрузить", 300, 98), At("Quit", "", 100, 200), At("New game", " Новая игра ", 100, 104), At("Title", "Заголовок\nигры", 100, 10, 2)]);
        Check("Копирование: сверху вниз и слева направо, непереведённое остаётся как есть", text == "Заголовок\r\nигры\r\nНовая игра\r\nЗагрузить\r\nQuit", text);
    }

    private static void RightToLeftDrawingTest()
    {
        static double Ink(string text, int lines, Func<int, bool> column)
        {
            using var bmp = new Bitmap(700, 200, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
            using (var g = Graphics.FromImage(bmp))
            {
                g.Clear(Color.Black);
                var b = new TextBlock { Text = "x", Translation = text, X0 = 50, X1 = 650, Y0 = 40, Y1 = 40 + 40 * lines, LineHeight = 30, FontHeight = 30, Lines = lines, RoomRight = 640, RoomLeft = 640, RoomDown = 150 };
                OverlayWindow.RenderLabels(g, [b], 0, 0, new OverlayStyle { BackOpacity = 0, Shadow = false, Outline = 0 });
            }
            int n = 0;
            for (int x = 0; x < bmp.Width; x++)
                if (column(x))
                    for (int y = 0; y < bmp.Height; y++)
                        if (bmp.GetPixel(x, y).G > 100) n++;
            return n;
        }
        static (int Left, int Right) Extent(string text, int lines)
        {
            var xs = Enumerable.Range(0, 700).Where(x => Ink(text, lines, c => c == x) > 0).ToList();
            return (xs[0], xs[^1]);
        }
        var word = Extent("مرحبا", 2);
        var latin = Extent("Hello", 2);
        Check("Арабский абзац начинается от правого края", word.Right > 600 && word.Left > 350, word.ToString());
        Check("Латинский абзац начинается от левого края", latin.Left < 100 && latin.Right < 350, latin.ToString());
        var single = Extent("مرحبا", 1);
        Check("Короткая арабская надпись остаётся на месте оригинала", single.Left < 100, single.ToString());
        foreach (var (text, rtl) in new[] { ("هل أنت هنا؟", true), ("لعبة Grand Theft Auto", true), ("GTA 5 لعبة رائعة جدا", true), ("שלום!", true), ("Hello!", false), ("Привет, 123", false), ("The word بيت means house", false), ("123", false) })
            Check($"Направление текста: {(rtl ? "справа налево" : "слева направо")}", TextLayout.IsRightToLeft(text) == rtl, text);
    }

    private static void AccessErrorTest()
    {
        foreach (var (name, status, body, want, not) in new[]
                 {
                     ("403 с причиной", 403, "{\"error\":{\"message\":\"Country, region, or territory not supported\"}}", "Country, region, or territory not supported", "{"),
                     ("401 со строкой в error", 401, "{\"error\":\"Account is suspended\"}", "Account is suspended", "{"),
                     ("401 про ключ", 401, "{\"error\":{\"message\":\"Incorrect API key provided: sk-pr***wxyz.\"}}", "Incorrect API key provided", "{"),
                     ("403 с веб-страницей", 403, "<html><body>Forbidden</body></html>", "403", "<"),
                     ("403 без тела", 403, "", "403", "{"),
                 })
        {
            var got = WithServer(_ => (status, body), url =>
            {
                try { Http.SendAsync(new HttpRequestMessage(HttpMethod.Get, url), CancellationToken.None).GetAwaiter().GetResult(); return "без ошибки"; }
                catch (Exception e) { return TranslationService.Describe(e); }
            });
            Check($"Ошибка доступа, {name}", got.Contains(want) && !got.Contains(not), got);
        }
        foreach (var secret in new[] { "Authorization: Bearer abcDEF1234567890", "api_key=abcdefghijklmnopqrstuvwxyz", "x-api-key: 12345678abcd" })
            Check($"Ключ скрыт в сообщении: {secret[..9]}", Secrets.Redact(secret).Contains("••••") && !Secrets.Redact(secret).Contains(secret[^8..]), Secrets.Redact(secret));
    }

    private static void FingerprintTest()
    {
        foreach (var (w, h) in new[] { (800, 400), (1920, 1080), (3840, 2160) })
        {
            int missed = 0;
            for (int i = 0; i < 12; i++)
            {
                long Print(string text)
                {
                    using var bmp = new Bitmap(w, h);
                    using var g = Graphics.FromImage(bmp);
                    using var font = new Font("Segoe UI", 16, FontStyle.Regular, GraphicsUnit.Pixel);
                    g.Clear(Color.Black);
                    g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
                    g.DrawString(text, font, Brushes.White, 100 + i * 7, 50 + i * 5);
                    return WindowsOcr.Fingerprint(bmp);
                }
                if (Print("Gold: 123") == Print("Gold: 128")) missed++;
                if (Print("Gold: 123") != Print("Gold: 123")) missed += 100;
            }
            Check($"Отпечаток {w}×{h}: замена одной цифры заметна", missed == 0, $"пропущено {missed} из 12");
        }
    }

    private static void LargeScreenTest()
    {
        if (!RapidEngine.IsInstalled) return;
        foreach (var (w, h, px) in new[] { (1920, 1080, 14), (2560, 1440, 18), (3840, 2160, 24) })
        {
            using var bmp = new Bitmap(w, h);
            int total = 0;
            using (var g = Graphics.FromImage(bmp))
            using (var font = new Font("Segoe UI", px, FontStyle.Regular, GraphicsUnit.Pixel))
            {
                g.Clear(Color.FromArgb(30, 32, 38));
                g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
                for (int y = 40; y < h - 60; y += px * 8)
                    for (int x = 40; x < w - px * 33; x += px * 33)
                        g.DrawString($"Item number {++total} restores health slowly", font, Brushes.White, x, y);
            }
            var (lines, _) = RapidEngine.Recognize(bmp, RapidEngine.Model.Multi);
            var text = string.Join("\n", lines.Select(l => string.Join(" ", l.Select(word => word.Text))));
            int found = Enumerable.Range(1, total).Count(n => text.Contains($"number {n} restores health slowly"));
            Check($"Весь экран {w}×{h}, шрифт {px} px: {found} из {total}", found >= 0.95 * total);
        }
    }

    private static void RetryTest()
    {
        var listener = new System.Net.HttpListener();
        int port = new Random().Next(42000, 42999);
        listener.Prefixes.Add($"http://localhost:{port}/");
        listener.Start();
        int calls = 0;
        var server = Task.Run(async () =>
        {
            while (calls < 3)
            {
                var ctx = await listener.GetContextAsync();
                calls++;
                var ok = calls == 3;
                ctx.Response.StatusCode = ok ? 200 : 429;
                var bytes = Encoding.UTF8.GetBytes(ok ? "{\"ok\":true}" : "{\"message\":\"Too many requests\"}");
                ctx.Response.OutputStream.Write(bytes);
                ctx.Response.Close();
            }
        });
        bool ok;
        try
        {
            var node = Http.SendAsync(Http.PostJson($"http://localhost:{port}/", new System.Text.Json.Nodes.JsonObject { ["q"] = "x" }), CancellationToken.None).GetAwaiter().GetResult();
            ok = node["ok"]?.GetValue<bool>() == true;
        }
        catch
        {
            ok = false;
        }
        server.Wait(5000);
        listener.Stop();
        Check($"HTTP 429: повтор запроса ({calls} попытки)", ok && calls == 3);
    }
}
