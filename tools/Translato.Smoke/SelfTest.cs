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

        Console.WriteLine(_failed == 0 ? "Все проверки пройдены" : $"Не прошло: {_failed}");
        return _failed == 0 ? 0 : 1;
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
