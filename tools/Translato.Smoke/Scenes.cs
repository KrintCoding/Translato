using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;

namespace Translato.Smoke;

public sealed record Scene(string Name, string Source, Func<Bitmap> Draw);

public sealed record TruthText(string Text, float Px, RectangleF Rect);

public static class Scenes
{
    public static readonly List<TruthText> Truth = [];

    private static Func<Bitmap> T(Func<Bitmap> draw) => () =>
    {
        Truth.Clear();
        return draw();
    };

    public static readonly Scene[] All =
    [
        new("01-dialog", "en", T(Dialog)),
        new("02-stats-table", "en", T(StatsTable)),
        new("03-two-columns", "en", T(TwoColumns)),
        new("04-quest-log", "en", T(QuestLog)),
        new("05-settings-menu", "en", T(SettingsMenu)),
        new("06-mixed-sizes", "en", T(MixedSizes)),
        new("07-light-page", "en", T(LightPage)),
        new("08-stylized", "en", T(Stylized)),
        new("09-chat", "en", T(Chat)),
        new("10-github-list", "en", T(GithubList)),
        new("11-article", "en", T(Article)),
        new("12-item-card", "en", T(ItemCard)),
        new("13-tiny-ui", "en", T(TinyUi)),
        new("14-tiny-tooltip", "en", T(TinyTooltip)),
        new("15-title-screen", "en", T(TitleScreen)),
        new("16-huge-banner", "en", T(HugeBanner)),
        new("17-dense-paragraph", "en", T(DenseParagraph)),
        new("18-dense-light", "en", T(DenseLight)),
        new("19-crammed-hud", "en", T(CrammedHud)),
        new("20-table-cells", "en", T(TableCells)),
        new("21-inventory-grid", "en", T(InventoryGrid)),
        new("22-narrow-column", "en", T(NarrowColumn)),
        new("23-single-words", "en", T(SingleWords)),
        new("24-long-subtitle", "en", T(LongSubtitle)),
        new("25-subtitle-outline-busy", "en", T(SubtitleOutlineBusy)),
        new("26-subtitle-shadow", "en", T(SubtitleShadow)),
        new("27-speaker-line", "en", T(SpeakerLine)),
        new("28-chat-dense", "en", T(ChatDense)),
        new("29-tooltip", "en", T(Tooltip)),
        new("30-mixed-panel", "en", T(MixedPanel)),
        new("31-light-form", "en", T(LightForm)),
        new("32-italic-script", "en", T(ItalicScript)),
        new("33-all-caps", "en", T(AllCaps)),
        new("34-stat-lines", "en", T(StatLines)),
        new("35-button-row", "en", T(ButtonRow)),
        new("36-vertical-list", "en", T(VerticalList)),
        new("37-rotated-skewed", "en", T(RotatedSkewed)),
        new("38-edge-text", "en", T(EdgeText)),
        new("39-speech-bubbles", "en", T(SpeechBubbles)),
        new("40-ja-dialog", "ja", T(JaDialog)),
        new("41-ja-menu", "ja", T(JaMenu)),
        new("42-ja-furigana", "ja", T(JaFurigana)),
        new("43-ja-vertical", "ja", T(JaVertical)),
        new("44-zh-ui", "zh-CN", T(ZhUi)),
        new("45-ko-chat", "ko", T(KoChat)),
        new("46-ru-dialog", "ru", T(RuDialog)),
        new("47-de-settings", "de", T(DeSettings)),
        new("48-fr-article", "fr", T(FrArticle)),
        new("49-web-table", "en", T(WebTable)),
        new("50-names-prose", "en", T(NamesProse)),
        new("51-headlines", "en", T(Headlines)),
    ];

    private static float Wrapped(Graphics g, string text, Font f, Color c, float x, float y, float width, float pitch)
    {
        var line = "";
        void Flush()
        {
            Text(g, line, f, c, x, y);
            y += pitch;
        }
        foreach (var word in text.Split(' '))
        {
            var next = (line + " " + word).Trim();
            if (line.Length > 0 && g.MeasureString(next, f).Width > width)
            {
                Flush();
                line = word;
            }
            else line = next;
        }
        Flush();
        return y;
    }

    private static Bitmap WebTable()
    {
        var (bmp, g) = Canvas(1000, 520, Color.FromArgb(33, 38, 45), Color.FromArgb(33, 38, 45));
        using (g)
        {
            using var font = F(16);
            using var pen = new Pen(Color.FromArgb(70, 78, 88));
            var ink = Color.FromArgb(209, 215, 224);
            string[][] rows =
            [
                ["Plan", "Who it is for", "Support"],
                ["Starter", "One person who wants to try the service", "Community forum"],
                ["Studio, Agency, School, Museum, Library", "Small teams that share projects. Up to ten people.", "Email on working days"],
                ["Business", "Optional", "Phone and email, answer within one working day"],
                ["Custom", "Not limited", "Depends on the contract"],
            ];
            float[] xs = [40, 320, 640, 930];
            float y = 30;
            foreach (var row in rows)
            {
                float end = y;
                for (int c = 0; c < 3; c++) end = Math.Max(end, Wrapped(g, row[c], font, ink, xs[c] + 10, y + 7, xs[c + 1] - xs[c] - 30, 24));
                for (int c = 0; c < 3; c++) g.DrawRectangle(pen, xs[c], y, xs[c + 1] - xs[c], end + 9 - y);
                y = end + 9;
            }
        }
        return bmp;
    }

    private static Bitmap NamesProse()
    {
        var (bmp, g) = Canvas(900, 560, Color.FromArgb(24, 26, 30), Color.FromArgb(24, 26, 30));
        using (g)
        {
            using var font = F(17);
            var ink = Color.FromArgb(220, 224, 230);
            float y = Wrapped(g, "The expedition left Bristol in March and reached Lisbon three weeks later, where Captain Edward Hale met Maria Santos " +
                "and the crew of the Morning Star. From there they sailed to Madeira, Tenerife and Cape Verde, then across the Atlantic to " +
                "Recife. Doctor Hale kept a diary in English and Portuguese, and most of what we know about the voyage comes from it.", font, ink, 40, 30, 640, 27);
            y = Wrapped(g, "Nobody expected the winter to be so long. Snow covered the harbour, our men were weak, and even the Royal Society in " +
                "London stopped sending letters.", font, ink, 40, y + 22, 640, 27);
            Wrapped(g, "In May the ships returned. Edward Hale sold the Morning Star, moved to Bath and never went to sea again, although " +
                "Maria Santos asked him to join her twice.", font, ink, 40, y + 22, 420, 27);
        }
        return bmp;
    }

    private static Bitmap Headlines()
    {
        var (bmp, g) = Canvas(800, 420, Color.FromArgb(250, 250, 250), Color.FromArgb(250, 250, 250));
        using (g)
        {
            using var font = F(17);
            string[] items =
            [
                "New bridge opens after four years of work", "City council votes on the school budget", "Local team wins the final in extra time",
                "Why the old market is closing this winter", "Five quiet places to read in the centre", "Museum shows maps from the last century",
                "Trains will run every ten minutes from May",
            ];
            float y = 30;
            foreach (var item in items)
            {
                Text(g, item, font, Color.FromArgb(20, 60, 140), 40, y);
                y += 34;
            }
        }
        return bmp;
    }

    private static (Bitmap, Graphics) Canvas(int w, int h, Color top, Color bottom)
    {
        var bmp = new Bitmap(w, h);
        var g = Graphics.FromImage(bmp);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
        using var bg = new LinearGradientBrush(new Rectangle(0, 0, w, h), top, bottom, 90);
        g.FillRectangle(bg, 0, 0, w, h);
        return (bmp, g);
    }

    private static Font F(float px, FontStyle style = FontStyle.Regular, string family = "Segoe UI") =>
        new(family, px, style, GraphicsUnit.Pixel);

    private static void Record(Graphics g, string s, float px, RectangleF r)
    {
        var pts = new[] { new PointF(r.Left, r.Top), new PointF(r.Right, r.Top), new PointF(r.Right, r.Bottom), new PointF(r.Left, r.Bottom) };
        using (var m = g.Transform) m.TransformPoints(pts);
        float x0 = pts.Min(p => p.X), y0 = pts.Min(p => p.Y), x1 = pts.Max(p => p.X), y1 = pts.Max(p => p.Y);
        Truth.Add(new TruthText(s, px, new RectangleF(x0, y0, x1 - x0, y1 - y0)));
    }

    private static float Text(Graphics g, string s, Font f, Color c, float x, float y)
    {
        using var b = new SolidBrush(c);
        g.DrawString(s, f, b, x, y);
        var size = g.MeasureString(s, f);
        Record(g, s, f.Size, new RectangleF(x, y, size.Width, size.Height));
        return size.Width;
    }

    private static void TextRight(Graphics g, string s, Font f, Color c, float right, float y)
    {
        var size = g.MeasureString(s, f);
        Text(g, s, f, c, right - size.Width, y);
    }

    private static void Centered(Graphics g, string s, Font f, Color c, RectangleF r)
    {
        using var b = new SolidBrush(c);
        using var fmt = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
        g.DrawString(s, f, b, r, fmt);
        var size = g.MeasureString(s, f, new SizeF(r.Width, r.Height), fmt);
        Record(g, s, f.Size, new RectangleF(r.X + (r.Width - size.Width) / 2, r.Y + (r.Height - size.Height) / 2, size.Width, size.Height));
    }

    private static void Outlined(Graphics g, string s, string family, FontStyle style, float px, RectangleF r, Color fill, Color edge, float width, bool shadow = false)
    {
        using var ff = new FontFamily(family);
        using var fmt = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
        using var path = new GraphicsPath();
        path.AddString(s, ff, (int)style, px, r, fmt);
        if (shadow)
        {
            using var sh = (GraphicsPath)path.Clone();
            using var mm = new Matrix();
            mm.Translate(px * 0.08f, px * 0.08f);
            sh.Transform(mm);
            using var sb = new SolidBrush(Color.FromArgb(200, 0, 0, 0));
            g.FillPath(sb, sh);
        }
        if (width > 0)
        {
            using var pen = new Pen(edge, width) { LineJoin = LineJoin.Round };
            g.DrawPath(pen, path);
        }
        using (var fb = new SolidBrush(fill)) g.FillPath(fb, path);
        var bounds = path.GetBounds();
        Record(g, s, px, bounds);
    }

    private static void Busy(Graphics g, int w, int h, int seed, int alpha = 255)
    {
        var rnd = new Random(seed);
        for (int i = 0; i < 260; i++)
        {
            var c = Color.FromArgb(alpha, rnd.Next(256), rnd.Next(256), rnd.Next(256));
            using var b = new SolidBrush(c);
            int x = rnd.Next(-40, w), y = rnd.Next(-40, h), s = rnd.Next(10, 120);
            if (i % 3 == 0) g.FillEllipse(b, x, y, s, s * 0.7f);
            else g.FillRectangle(b, x, y, s, rnd.Next(4, 60));
        }
    }

    private static Bitmap Dialog()
    {
        var (bmp, g) = Canvas(1280, 640, Color.FromArgb(32, 58, 92), Color.FromArgb(14, 22, 34));
        using (g)
        {
            using (var hill = new SolidBrush(Color.FromArgb(22, 44, 38))) g.FillEllipse(hill, -200, 330, 1700, 600);
            using var menu = F(22, FontStyle.Bold);
            string[] items = ["Inventory", "Skills", "Map", "Settings"];
            for (int i = 0; i < items.Length; i++) Text(g, items[i], menu, Color.White, 60 + i * 190, 40);
            using (var box = new SolidBrush(Color.FromArgb(225, 10, 12, 20))) g.FillRectangle(box, 60, 400, 1160, 200);
            using var name = F(26, FontStyle.Bold);
            using var line = F(26);
            Text(g, "Elena", name, Color.FromArgb(255, 214, 120), 90, 420);
            Text(g, "Wait... did you just hear that noise? I think someone has been", line, Color.White, 90, 468);
            Text(g, "following us through the forest. We should get back to the", line, Color.White, 90, 506);
            Text(g, "village before it gets dark.", line, Color.White, 90, 544);
        }
        return bmp;
    }

    private static Bitmap StatsTable()
    {
        var (bmp, g) = Canvas(1100, 520, Color.FromArgb(40, 30, 24), Color.FromArgb(20, 14, 10));
        using (g)
        {
            using var head = F(22, FontStyle.Bold);
            using var cell = F(20);
            var gold = Color.FromArgb(230, 200, 140);
            Text(g, "Attribute", head, gold, 60, 40);
            Text(g, "Value", head, gold, 330, 40);
            Text(g, "Effect", head, gold, 500, 40);
            (string, string, string)[] rows =
            [
                ("Strength", "14", "Increases melee damage"),
                ("Agility", "11", "Improves dodge chance"),
                ("Intelligence", "8", "Boosts spell power"),
                ("Charisma", "16", "Lowers prices at merchants"),
                ("Endurance", "12", "Raises maximum health"),
            ];
            for (int i = 0; i < rows.Length; i++)
            {
                float y = 100 + i * 70;
                using (var pen = new Pen(Color.FromArgb(70, 230, 200, 140))) g.DrawLine(pen, 50, y - 14, 1050, y - 14);
                Text(g, rows[i].Item1, cell, Color.White, 60, y);
                Text(g, rows[i].Item2, cell, Color.White, 340, y);
                Text(g, rows[i].Item3, cell, Color.FromArgb(210, 210, 210), 500, y);
            }
        }
        return bmp;
    }

    private static Bitmap TwoColumns()
    {
        var (bmp, g) = Canvas(1200, 560, Color.FromArgb(28, 28, 34), Color.FromArgb(18, 18, 22));
        using (g)
        {
            using var title = F(30, FontStyle.Bold);
            using var body = F(19);
            Text(g, "The Lost Kingdom", title, Color.White, 60, 30);
            string[] left =
            [
                "Long ago, the northern valleys were",
                "ruled by a council of seven mages.",
                "Their towers watched over the roads",
                "and kept the merchants safe from",
                "bandits and wild beasts.",
            ];
            string[] right =
            [
                "When the last mage disappeared, the",
                "towers fell silent. Travelers now",
                "speak of strange lights above the",
                "ruins and of voices that call out",
                "names in the middle of the night.",
            ];
            for (int i = 0; i < left.Length; i++)
            {
                Text(g, left[i], body, Color.FromArgb(225, 225, 225), 60, 110 + i * 28);
                Text(g, right[i], body, Color.FromArgb(225, 225, 225), 640, 110 + i * 28);
            }
        }
        return bmp;
    }

    private static Bitmap QuestLog()
    {
        var (bmp, g) = Canvas(1000, 600, Color.FromArgb(36, 44, 30), Color.FromArgb(18, 22, 14));
        using (g)
        {
            using var title = F(30, FontStyle.Bold);
            using var item = F(21);
            using var sub = F(18, FontStyle.Italic);
            Centered(g, "Quest Journal", title, Color.FromArgb(240, 220, 160), new RectangleF(0, 20, 1000, 50));
            Text(g, "Main quests", F(22, FontStyle.Bold), Color.White, 60, 100);
            Text(g, "•  Find the old lighthouse keeper", item, Color.White, 80, 150);
            Text(g, "He was last seen near the harbor at sunset.", sub, Color.FromArgb(180, 190, 170), 110, 182);
            Text(g, "•  Bring the map back to the captain", item, Color.White, 80, 230);
            Text(g, "Side quests", F(22, FontStyle.Bold), Color.White, 60, 310);
            Text(g, "•  Collect five healing herbs", item, Color.White, 80, 360);
            Text(g, "•  Help the blacksmith repair his forge", item, Color.White, 80, 405);
            Text(g, "•  Win the archery contest", item, Color.White, 80, 450);
        }
        return bmp;
    }

    private static Bitmap SettingsMenu()
    {
        var (bmp, g) = Canvas(1000, 520, Color.FromArgb(20, 24, 36), Color.FromArgb(10, 12, 20));
        using (g)
        {
            using var head = F(28, FontStyle.Bold);
            using var label = F(21);
            Text(g, "Audio and Display", head, Color.White, 60, 30);
            (string, string)[] rows =
            [
                ("Master volume", "80%"),
                ("Music volume", "65%"),
                ("Subtitles", "On"),
                ("Language", "English"),
                ("Display mode", "Fullscreen"),
                ("Vertical sync", "Off"),
            ];
            for (int i = 0; i < rows.Length; i++)
            {
                float y = 100 + i * 62;
                using (var row = new SolidBrush(Color.FromArgb(i % 2 == 0 ? 40 : 20, 255, 255, 255))) g.FillRectangle(row, 50, y - 10, 900, 50);
                Text(g, rows[i].Item1, label, Color.FromArgb(220, 220, 230), 70, y);
                using var f = F(21, FontStyle.Bold);
                TextRight(g, rows[i].Item2, f, Color.FromArgb(120, 190, 255), 930, y);
            }
        }
        return bmp;
    }

    private static Bitmap MixedSizes()
    {
        var (bmp, g) = Canvas(1200, 600, Color.FromArgb(50, 20, 30), Color.FromArgb(20, 8, 12));
        using (g)
        {
            Centered(g, "CHAPTER THREE", F(46, FontStyle.Bold), Color.White, new RectangleF(0, 40, 1200, 70));
            Centered(g, "The Storm Before Dawn", F(28, FontStyle.Italic), Color.FromArgb(230, 190, 200), new RectangleF(0, 115, 1200, 44));
            Centered(g, "Your choices in the previous chapter will shape what happens next.", F(17), Color.FromArgb(200, 200, 200), new RectangleF(0, 175, 1200, 30));
            string[] buttons = ["Continue", "Load game", "Options", "Quit"];
            for (int i = 0; i < buttons.Length; i++)
            {
                var r = new RectangleF(150 + i * 240, 420, 200, 56);
                using (var b = new SolidBrush(Color.FromArgb(70, 255, 255, 255))) g.FillRectangle(b, r);
                Centered(g, buttons[i], F(22, FontStyle.Bold), Color.White, r);
            }
            Text(g, "Press any key to skip", F(14), Color.FromArgb(160, 160, 160), 1000, 560);
        }
        return bmp;
    }

    private static Bitmap LightPage()
    {
        var (bmp, g) = Canvas(1100, 520, Color.FromArgb(250, 250, 248), Color.FromArgb(240, 240, 236));
        using (g)
        {
            var ink = Color.FromArgb(30, 30, 30);
            Text(g, "Frequently asked questions", F(30, FontStyle.Bold), ink, 60, 30);
            Text(g, "How do I reset my password?", F(21, FontStyle.Bold), ink, 60, 110);
            Text(g, "Open the account page, choose Security and follow the instructions", F(18), Color.FromArgb(70, 70, 70), 60, 145);
            Text(g, "sent to your email address. The link is valid for 24 hours.", F(18), Color.FromArgb(70, 70, 70), 60, 172);
            Text(g, "Can I play offline?", F(21, FontStyle.Bold), ink, 60, 240);
            Text(g, "Yes. Single-player campaigns work without an internet connection", F(18), Color.FromArgb(70, 70, 70), 60, 275);
            Text(g, "after the first launch.", F(18), Color.FromArgb(70, 70, 70), 60, 302);
        }
        return bmp;
    }

    private static Bitmap Stylized()
    {
        var (bmp, g) = Canvas(1200, 560, Color.FromArgb(255, 170, 60), Color.FromArgb(220, 60, 90));
        using (g)
        {
            using var path = new GraphicsPath();
            path.AddString("VICTORY!", new FontFamily("Impact"), 0, 96, new PointF(330, 40), StringFormat.GenericDefault);
            var p1 = path.GetBounds();
            Record(g, "VICTORY!", 96, p1);
            using var path2 = new GraphicsPath();
            path2.AddString("You defeated the dragon", new FontFamily("Segoe UI"), (int)FontStyle.Bold, 40, new PointF(300, 180), StringFormat.GenericDefault);
            Record(g, "You defeated the dragon", 40, path2.GetBounds());
            path.AddPath(path2, false);
            using (var pen = new Pen(Color.Black, 8) { LineJoin = LineJoin.Round }) g.DrawPath(pen, path);
            g.FillPath(Brushes.White, path);
            Text(g, "Reward: 250 gold, Dragon Scale Armor, 1200 experience points", F(13), Color.FromArgb(40, 20, 10), 60, 470);
            Text(g, "Tip: rest at a campfire to restore your health and mana.", F(12, FontStyle.Italic), Color.FromArgb(40, 20, 10), 60, 500);
        }
        return bmp;
    }

    private static Bitmap Chat()
    {
        var (bmp, g) = Canvas(900, 480, Color.FromArgb(14, 16, 22), Color.FromArgb(10, 11, 15));
        using (g)
        {
            (string, string, Color)[] lines =
            [
                ("[Guild] Mira:", "anyone up for the raid tonight?", Color.FromArgb(120, 220, 120)),
                ("[Guild] Tom:", "sure, need ten minutes", Color.FromArgb(120, 220, 120)),
                ("[Trade] Ovid:", "selling iron ore, cheap", Color.FromArgb(240, 180, 90)),
                ("[System]", "Your inventory is almost full.", Color.FromArgb(255, 110, 110)),
                ("[Party] Leo:", "wait for me at the bridge", Color.FromArgb(120, 170, 255)),
            ];
            using var f = F(18);
            for (int i = 0; i < lines.Length; i++)
            {
                float y = 40 + i * 34;
                Text(g, lines[i].Item1, f, lines[i].Item3, 30, y);
                var w = g.MeasureString(lines[i].Item1 + " ", f).Width;
                Text(g, lines[i].Item2, f, Color.FromArgb(230, 230, 230), 30 + w, y);
            }
        }
        return bmp;
    }

    private static Bitmap GithubList()
    {
        var (bmp, g) = Canvas(780, 270, Color.FromArgb(13, 17, 23), Color.FromArgb(13, 17, 23));
        using (g)
        {
            var ink = Color.FromArgb(230, 237, 243);
            Text(g, "Features:", F(17, FontStyle.Bold), ink, 22, 14);
            string[] items =
            [
                "Complete blocking of equipping and flying with elytra",
                "Auto-removal when entering restricted worlds",
                "Advanced anti-bypass protection with tick-by-tick monitoring",
                "Smart cooldown-based notifications to prevent spam",
                "Multi-language support (English, Turkish, Russian, Ukrainian)",
                "Configurable sound effects for blocked actions",
                "Protection against dispenser armor equip exploits",
                "Optimized performance with efficient cooldown management",
            ];
            using var dot = new SolidBrush(ink);
            for (int i = 0; i < items.Length; i++)
            {
                float y = 52 + i * 26;
                g.FillEllipse(dot, 48, y + 8, 5, 5);
                Text(g, items[i], F(16), ink, 64, y);
            }
        }
        return bmp;
    }

    private static Bitmap Article()
    {
        var (bmp, g) = Canvas(1280, 760, Color.FromArgb(252, 251, 248), Color.FromArgb(244, 242, 238));
        using (g)
        {
            var ink = Color.FromArgb(25, 25, 25);
            var grey = Color.FromArgb(90, 90, 90);
            Text(g, "Why the northern towns were abandoned", F(34, FontStyle.Bold), ink, 60, 30);
            Text(g, "By Maria Lind  ·  12 min read", F(15), grey, 60, 82);
            string[] para1 =
            [
                "For almost two centuries the northern towns were the busiest trading posts on the",
                "coast. Merchants arrived every spring with salt, cloth and iron, and left in autumn",
                "with furs and dried fish. Then, within a single generation, almost everyone was gone.",
            ];
            for (int i = 0; i < para1.Length; i++) Text(g, para1[i], F(19), ink, 60, 125 + i * 27);
            Text(g, "A changing climate", F(24, FontStyle.Bold), ink, 60, 225);
            string[] para2 =
            [
                "Records kept by the local church show that winters became noticeably longer after",
                "1640. Harbours stayed frozen until June, and ships could no longer make two trips",
                "a year. Prices rose, and many families moved south to find work.",
            ];
            for (int i = 0; i < para2.Length; i++) Text(g, para2[i], F(19), ink, 60, 263 + i * 27);
            using (var pic = new SolidBrush(Color.FromArgb(200, 210, 220))) g.FillRectangle(pic, 60, 370, 520, 250);
            Text(g, "Fig. 2. The old harbour in winter, painted by an unknown artist around 1660.", F(13, FontStyle.Italic), grey, 60, 626);
            Text(g, "Related", F(20, FontStyle.Bold), ink, 900, 225);
            string[] related = ["Salt roads of the north", "Life in a fishing village", "The great frost of 1641"];
            for (int i = 0; i < related.Length; i++) Text(g, related[i], F(16), Color.FromArgb(30, 90, 180), 900, 262 + i * 30);
            Text(g, "Share  ·  Save  ·  Report", F(14), grey, 620, 700);
        }
        return bmp;
    }

    private static Bitmap ItemCard()
    {
        var (bmp, g) = Canvas(900, 600, Color.FromArgb(30, 34, 40), Color.FromArgb(18, 20, 24));
        using (g)
        {
            using (var card = new SolidBrush(Color.FromArgb(240, 12, 14, 18))) g.FillRectangle(card, 250, 60, 400, 470);
            Text(g, "Ancient Sword", F(24, FontStyle.Bold), Color.FromArgb(255, 170, 60), 270, 75);
            Text(g, "Legendary one-handed weapon", F(14), Color.FromArgb(170, 170, 170), 270, 108);
            Text(g, "Damage: 42-58", F(16), Color.White, 270, 145);
            Text(g, "Attack speed: 1.2", F(16), Color.White, 270, 169);
            Text(g, "Durability: 120 / 120", F(16), Color.White, 270, 193);
            Text(g, "+15% critical strike chance", F(15), Color.FromArgb(120, 200, 255), 270, 232);
            Text(g, "+8 strength", F(15), Color.FromArgb(120, 200, 255), 270, 254);
            Text(g, "Heals you for 3% of damage dealt", F(15), Color.FromArgb(120, 200, 255), 270, 276);
            Text(g, "Forged in the fires of the old kingdom,", F(14, FontStyle.Italic), Color.FromArgb(200, 180, 140), 270, 320);
            Text(g, "this blade has never lost a battle.", F(14, FontStyle.Italic), Color.FromArgb(200, 180, 140), 270, 340);
            Text(g, "Requires level 35", F(14), Color.FromArgb(255, 110, 110), 270, 385);
            Text(g, "Sell price: 2,450 gold", F(14), Color.FromArgb(220, 200, 120), 270, 407);
            Text(g, "Right-click to equip", F(13), Color.FromArgb(140, 140, 140), 270, 490);
        }
        return bmp;
    }

    private static Bitmap TinyUi()
    {
        var (bmp, g) = Canvas(760, 300, Color.FromArgb(32, 33, 36), Color.FromArgb(28, 29, 32));
        using (g)
        {
            var ink = Color.FromArgb(220, 220, 220);
            var dim = Color.FromArgb(150, 150, 150);
            string[] menu = ["File", "Edit", "View", "Project", "Build", "Debug", "Window", "Help"];
            float x = 8;
            using var mf = F(11);
            foreach (var m in menu) x += Text(g, m, mf, ink, x, 4) + 6;
            using (var bar = new SolidBrush(Color.FromArgb(45, 46, 50))) g.FillRectangle(bar, 0, 24, 760, 20);
            Text(g, "Search settings", F(10), dim, 10, 28);
            Text(g, "Show line numbers", F(11), ink, 30, 60);
            Text(g, "Highlight current line", F(11), ink, 30, 78);
            Text(g, "Wrap long lines automatically", F(11), ink, 30, 96);
            Text(g, "Trim trailing whitespace on save", F(11), ink, 30, 114);
            Text(g, "Restart required", F(9), Color.FromArgb(255, 160, 80), 210, 115);
            Text(g, "Font size", F(10), dim, 400, 60);
            Text(g, "Tab width", F(10), dim, 400, 78);
            Text(g, "Line height", F(10), dim, 400, 96);
            Text(g, "14 px", F(10), ink, 480, 60);
            Text(g, "4 spaces", F(10), ink, 480, 78);
            Text(g, "1.4", F(10), ink, 480, 96);
            using (var status = new SolidBrush(Color.FromArgb(0, 122, 204))) g.FillRectangle(status, 0, 280, 760, 20);
            Text(g, "Ready", F(10), Color.White, 8, 283);
            Text(g, "Ln 42, Col 17", F(10), Color.White, 520, 283);
            Text(g, "Spaces: 4", F(10), Color.White, 600, 283);
            Text(g, "UTF-8", F(10), Color.White, 668, 283);
            Text(g, "No problems detected in the current workspace", F(9), dim, 30, 160);
            Text(g, "Last synced 3 minutes ago", F(9), dim, 30, 174);
        }
        return bmp;
    }

    private static Bitmap TinyTooltip()
    {
        var (bmp, g) = Canvas(520, 260, Color.FromArgb(60, 70, 60), Color.FromArgb(40, 46, 40));
        using (g)
        {
            using (var tip = new SolidBrush(Color.FromArgb(245, 20, 20, 24))) g.FillRectangle(tip, 20, 20, 300, 170);
            using (var pen = new Pen(Color.FromArgb(160, 140, 100))) g.DrawRectangle(pen, 20, 20, 300, 170);
            Text(g, "Frost Arrow", F(13, FontStyle.Bold), Color.FromArgb(140, 200, 255), 28, 26);
            Text(g, "Rank 3 / 5", F(10), Color.FromArgb(170, 170, 170), 250, 28);
            string[] lines =
            [
                "Fires an arrow that deals 145% weapon damage",
                "as cold damage and slows the target by 30%",
                "for 4 seconds. Slowed enemies take 10% more",
                "damage from all sources while the effect lasts.",
                "Cooldown: 8 sec    Cost: 25 focus",
            ];
            for (int i = 0; i < lines.Length; i++) Text(g, lines[i], F(10), Color.FromArgb(225, 225, 225), 28, 48 + i * 13);
            Text(g, "Next rank: +15% damage", F(10), Color.FromArgb(120, 230, 120), 28, 120);
            Text(g, "Requires Hunter level 18", F(10), Color.FromArgb(255, 110, 110), 28, 134);
            Text(g, "Shift-click to link in chat", F(9, FontStyle.Italic), Color.FromArgb(140, 140, 140), 28, 168);
        }
        return bmp;
    }

    private static Bitmap TitleScreen()
    {
        var (bmp, g) = Canvas(1280, 720, Color.FromArgb(10, 14, 30), Color.FromArgb(60, 20, 50));
        using (g)
        {
            Outlined(g, "SHADOWS OF THE NORTH", "Georgia", FontStyle.Bold, 84, new RectangleF(0, 110, 1280, 130), Color.FromArgb(240, 220, 170), Color.Black, 4);
            Outlined(g, "A tale of ice and iron", "Georgia", FontStyle.Italic, 36, new RectangleF(0, 240, 1280, 60), Color.FromArgb(200, 200, 230), Color.Black, 0);
            string[] menu = ["New Game", "Continue", "Settings", "Credits", "Exit"];
            for (int i = 0; i < menu.Length; i++) Centered(g, menu[i], F(30), Color.White, new RectangleF(0, 380 + i * 52, 1280, 46));
            Text(g, "v1.0.3", F(14), Color.FromArgb(140, 140, 160), 1200, 690);
            Text(g, "Press Enter to start", F(18), Color.FromArgb(180, 180, 200), 20, 680);
        }
        return bmp;
    }

    private static Bitmap HugeBanner()
    {
        var (bmp, g) = Canvas(1280, 600, Color.FromArgb(70, 0, 0), Color.FromArgb(10, 0, 0));
        using (g)
        {
            Outlined(g, "YOU DIED", "Impact", FontStyle.Regular, 150, new RectangleF(0, 140, 1280, 200), Color.FromArgb(200, 20, 20), Color.Black, 6);
            Centered(g, "Your soul returns to the last bonfire", F(28), Color.FromArgb(220, 200, 200), new RectangleF(0, 360, 1280, 50));
            Centered(g, "Retry", F(64, FontStyle.Bold), Color.White, new RectangleF(240, 440, 360, 100));
            Centered(g, "Give up", F(64, FontStyle.Bold), Color.White, new RectangleF(680, 440, 360, 100));
        }
        return bmp;
    }

    private static Bitmap DenseParagraph()
    {
        var (bmp, g) = Canvas(900, 330, Color.FromArgb(24, 24, 28), Color.FromArgb(24, 24, 28));
        using (g)
        {
            string[] lines =
            [
                "The caravan reached the outer wall just as the bells began to ring. Guards in grey",
                "cloaks checked every wagon, opened every barrel and asked the same questions again",
                "and again: where had they come from, who had they met on the road, and had anyone",
                "fallen ill during the journey. Ten days earlier a merchant from the eastern hills had",
                "arrived with a fever, and within a week half of the lower district had closed its",
                "doors. Nobody wanted that to happen twice, so the council ordered that every new",
                "arrival must wait three nights outside the gates before being allowed to enter.",
                "Some travelers grumbled, some paid bribes, and a few simply turned back for home.",
            ];
            for (int i = 0; i < lines.Length; i++) Text(g, lines[i], F(16), Color.FromArgb(220, 220, 220), 20, 20 + i * 18);
            Text(g, "Chapter 4 continues on the next page.", F(16, FontStyle.Italic), Color.FromArgb(170, 170, 170), 20, 180);
            string[] second =
            [
                "Inside, the streets were quiet. Shops stayed open but nobody lingered, and the",
                "market square, usually full of shouting and music, felt like a church at night.",
            ];
            for (int i = 0; i < second.Length; i++) Text(g, second[i], F(16), Color.FromArgb(220, 220, 220), 20, 220 + i * 17);
        }
        return bmp;
    }

    private static Bitmap DenseLight()
    {
        var (bmp, g) = Canvas(820, 300, Color.White, Color.White);
        using (g)
        {
            var ink = Color.FromArgb(20, 20, 20);
            Text(g, "Terms of Service", F(18, FontStyle.Bold), ink, 16, 10);
            string[] lines =
            [
                "1. By creating an account you agree that your saves, screenshots and replays may be stored on our servers.",
                "2. We may suspend accounts that use cheats, exploits or third-party tools that modify the game client.",
                "3. Purchases of virtual currency are final and cannot be refunded except where required by local law.",
                "4. You must not share your password with anyone, including people who claim to work for the studio.",
                "5. We may update these terms at any time. Continued use of the service means you accept the changes.",
                "6. Players under the age of 13 need permission from a parent or guardian before creating an account.",
            ];
            for (int i = 0; i < lines.Length; i++) Text(g, lines[i], F(12), ink, 16, 40 + i * 14);
            Text(g, "I have read and accept the terms", F(13), ink, 40, 140);
            Text(g, "Send me news and special offers", F(13), ink, 40, 160);
            Text(g, "Decline", F(13), ink, 600, 250);
            Text(g, "Accept", F(13, FontStyle.Bold), ink, 680, 250);
        }
        return bmp;
    }

    private static Bitmap CrammedHud()
    {
        var (bmp, g) = Canvas(900, 160, Color.FromArgb(10, 10, 10), Color.FromArgb(25, 25, 25));
        using (g)
        {
            (string, Color)[] row =
            [
                ("HP", Color.FromArgb(255, 90, 90)), ("120/120", Color.White), ("MP", Color.FromArgb(90, 150, 255)), ("45/60", Color.White),
                ("Stamina", Color.FromArgb(120, 230, 120)), ("80", Color.White), ("Gold", Color.FromArgb(255, 210, 80)), ("1,204", Color.White),
                ("Level", Color.FromArgb(200, 200, 200)), ("27", Color.White), ("Hunger", Color.FromArgb(230, 160, 90)), ("Thirst", Color.FromArgb(90, 200, 230)),
            ];
            float x = 6;
            using var f = F(15, FontStyle.Bold);
            foreach (var (s, c) in row) x += Text(g, s, f, c, x, 10) - 1;
            string[] tabs = ["Quests", "Map", "Journal", "Crafting", "Skills", "Friends", "Guild", "Mail"];
            x = 6;
            using var tf = F(14);
            foreach (var s in tabs)
            {
                var w = Text(g, s, tf, Color.FromArgb(230, 230, 230), x, 50);
                x += w + 2;
            }
            string[] words = ["Strength", "Dexterity", "Wisdom", "Charisma", "Luck", "Endurance", "Perception"];
            x = 6;
            using var sf = F(12);
            foreach (var s in words)
            {
                var w = Text(g, s, sf, Color.FromArgb(200, 220, 255), x, 90);
                x += w + 4;
            }
            x = 6;
            for (int i = 0; i < words.Length; i++)
            {
                var w = Text(g, words[(i + 3) % words.Length], sf, Color.FromArgb(255, 220, 200), x, 104);
                x += w + 3;
            }
        }
        return bmp;
    }

    private static Bitmap TableCells()
    {
        var (bmp, g) = Canvas(900, 330, Color.White, Color.White);
        using (g)
        {
            string[] head = ["Name", "Type", "Damage", "Range", "Weight", "Notes"];
            float[] xs = [10, 160, 270, 360, 440, 520, 890];
            string[][] rows =
            [
                ["Short sword", "Melee", "12", "Close", "2.0", "Fast attacks"],
                ["Long bow", "Ranged", "18", "Far", "1.5", "Needs arrows"],
                ["War hammer", "Melee", "26", "Close", "6.0", "Breaks shields"],
                ["Crossbow", "Ranged", "22", "Medium", "4.5", "Slow reload"],
                ["Fire staff", "Magic", "30", "Medium", "3.0", "Burns enemies"],
                ["Throwing knife", "Thrown", "8", "Medium", "0.5", "Can be recovered"],
                ["Halberd", "Melee", "24", "Reach", "7.0", "Hits two targets"],
                ["Ice wand", "Magic", "15", "Far", "1.0", "Slows on hit"],
            ];
            using var hb = new SolidBrush(Color.FromArgb(230, 234, 240));
            g.FillRectangle(hb, xs[0], 10, xs[^1] - xs[0], 24);
            using var pen = new Pen(Color.FromArgb(190, 195, 205));
            for (int r = 0; r <= rows.Length + 1; r++) g.DrawLine(pen, xs[0], 10 + r * 24, xs[^1], 10 + r * 24);
            foreach (var x in xs) g.DrawLine(pen, x, 10, x, 10 + (rows.Length + 1) * 24);
            for (int c = 0; c < head.Length; c++) Text(g, head[c], F(13, FontStyle.Bold), Color.FromArgb(30, 30, 30), xs[c] + 4, 14);
            for (int r = 0; r < rows.Length; r++)
                for (int c = 0; c < head.Length; c++)
                    Text(g, rows[r][c], F(13), Color.FromArgb(40, 40, 40), xs[c] + 4, 38 + r * 24);
        }
        return bmp;
    }

    private static Bitmap InventoryGrid()
    {
        var (bmp, g) = Canvas(560, 360, Color.FromArgb(40, 32, 26), Color.FromArgb(28, 22, 18));
        using (g)
        {
            string[] names =
            [
                "Iron Ore", "Copper", "Health Potion", "Mana Potion", "Rope", "Torch", "Bread",
                "Apple", "Arrows", "Bandage", "Old Key", "Map", "Lockpick", "Gem",
                "Silk", "Leather", "Feather", "Bone", "Herbs", "Coal", "Salt",
            ];
            var rnd = new Random(7);
            for (int i = 0; i < names.Length; i++)
            {
                int col = i % 7, row = i / 7;
                float x = 10 + col * 78, y = 10 + row * 112;
                using (var slot = new SolidBrush(Color.FromArgb(70, 60, 50))) g.FillRectangle(slot, x, y, 74, 108);
                using (var icon = new SolidBrush(Color.FromArgb(rnd.Next(80, 255), rnd.Next(80, 255), rnd.Next(80, 255)))) g.FillEllipse(icon, x + 17, y + 8, 40, 40);
                Text(g, "x" + rnd.Next(1, 99), F(11, FontStyle.Bold), Color.White, x + 46, y + 40);
                Centered(g, names[i], F(11), Color.FromArgb(235, 225, 200), new RectangleF(x, y + 58, 74, 40));
            }
        }
        return bmp;
    }

    private static Bitmap NarrowColumn()
    {
        var (bmp, g) = Canvas(700, 460, Color.FromArgb(240, 236, 228), Color.FromArgb(230, 226, 218));
        using (g)
        {
            var ink = Color.FromArgb(30, 30, 30);
            using (var side = new SolidBrush(Color.FromArgb(50, 60, 80))) g.FillRectangle(side, 0, 0, 150, 460);
            string[] nav = ["Home", "News", "Patch notes", "Forums", "Support", "Account"];
            for (int i = 0; i < nav.Length; i++) Text(g, nav[i], F(15), Color.White, 14, 20 + i * 30);
            string[] col =
            [
                "The new update",
                "brings three new",
                "dungeons, a",
                "reworked crafting",
                "system and more",
                "than two hundred",
                "bug fixes.",
            ];
            for (int i = 0; i < col.Length; i++) Text(g, col[i], F(16), ink, 170, 20 + i * 21);
            string[] col2 =
            [
                "Servers will be",
                "offline for about",
                "two hours while",
                "we install it.",
            ];
            for (int i = 0; i < col2.Length; i++) Text(g, col2[i], F(16), ink, 330, 20 + i * 21);
            string[] col3 =
            [
                "Thank you for",
                "your patience",
                "and see you",
                "in game!",
            ];
            for (int i = 0; i < col3.Length; i++) Text(g, col3[i], F(16), ink, 490, 20 + i * 21);
            Text(g, "Posted by Community Team", F(12, FontStyle.Italic), Color.FromArgb(110, 110, 110), 170, 200);
        }
        return bmp;
    }

    private static Bitmap SingleWords()
    {
        var (bmp, g) = Canvas(900, 400, Color.FromArgb(30, 40, 60), Color.FromArgb(20, 26, 40));
        using (g)
        {
            Text(g, "Yes", F(24, FontStyle.Bold), Color.White, 60, 40);
            Text(g, "No", F(24, FontStyle.Bold), Color.White, 160, 40);
            Text(g, "Back", F(18), Color.White, 60, 120);
            Text(g, "Next", F(18), Color.White, 780, 120);
            Text(g, "Open", F(14), Color.White, 400, 200);
            Text(g, "Close", F(14), Color.White, 460, 200);
            Text(g, "Loading", F(40), Color.FromArgb(200, 200, 255), 330, 280);
            Text(g, "Save", F(12), Color.White, 820, 370);
            Text(g, "Paused", F(30, FontStyle.Italic), Color.FromArgb(255, 220, 120), 680, 30);
            Text(g, "Online", F(11), Color.FromArgb(120, 230, 120), 20, 375);
        }
        return bmp;
    }

    private static Bitmap LongSubtitle()
    {
        var (bmp, g) = Canvas(1280, 300, Color.FromArgb(60, 80, 70), Color.FromArgb(20, 30, 25));
        using (g)
        {
            Busy(g, 1280, 300, 3, 90);
            Outlined(g, "I told you a hundred times that the bridge would not hold, but nobody ever listens to me in this village!", "Segoe UI", FontStyle.Regular, 26, new RectangleF(10, 220, 1260, 40), Color.White, Color.Black, 3);
        }
        return bmp;
    }

    private static Bitmap SubtitleOutlineBusy()
    {
        var (bmp, g) = Canvas(1280, 400, Color.FromArgb(120, 150, 180), Color.FromArgb(60, 50, 40));
        using (g)
        {
            Busy(g, 1280, 400, 11);
            Outlined(g, "We can't stay here any longer.", "Arial", FontStyle.Bold, 34, new RectangleF(0, 280, 1280, 44), Color.White, Color.Black, 5);
            Outlined(g, "The storm will reach the coast before midnight.", "Arial", FontStyle.Bold, 34, new RectangleF(0, 322, 1280, 44), Color.White, Color.Black, 5);
            Outlined(g, "MARCUS", "Arial", FontStyle.Bold, 20, new RectangleF(0, 250, 1280, 30), Color.FromArgb(255, 230, 0), Color.Black, 3);
        }
        return bmp;
    }

    private static Bitmap SubtitleShadow()
    {
        var (bmp, g) = Canvas(1280, 360, Color.FromArgb(250, 240, 200), Color.FromArgb(200, 220, 255));
        using (g)
        {
            Busy(g, 1280, 360, 21, 160);
            Outlined(g, "Did you really think I would let you leave", "Segoe UI", FontStyle.Bold, 30, new RectangleF(0, 250, 1280, 40), Color.FromArgb(255, 255, 230), Color.Black, 0, shadow: true);
            Outlined(g, "without saying goodbye?", "Segoe UI", FontStyle.Bold, 30, new RectangleF(0, 288, 1280, 40), Color.FromArgb(255, 255, 230), Color.Black, 0, shadow: true);
        }
        return bmp;
    }

    private static Bitmap SpeakerLine()
    {
        var (bmp, g) = Canvas(1200, 520, Color.FromArgb(20, 30, 50), Color.FromArgb(10, 14, 24));
        using (g)
        {
            using var f = F(20);
            using var nf = F(20, FontStyle.Bold);
            float w = Text(g, "Captain Reyes:", nf, Color.FromArgb(255, 200, 90), 40, 40);
            Text(g, "Hold the line until the reinforcements arrive.", f, Color.White, 46 + w, 40);
            w = Text(g, "Ivo:", nf, Color.FromArgb(120, 220, 255), 40, 72);
            Text(g, "We won't last another hour, sir.", f, Color.White, 46 + w, 72);
            w = Text(g, "Captain Reyes:", nf, Color.FromArgb(255, 200, 90), 40, 104);
            Text(g, "Then make every minute count.", f, Color.White, 46 + w, 104);
            using (var nb = new SolidBrush(Color.FromArgb(230, 60, 40, 90))) g.FillRectangle(nb, 80, 290, 180, 36);
            Centered(g, "Old Sage", F(20, FontStyle.Bold), Color.White, new RectangleF(80, 290, 180, 36));
            using (var box = new SolidBrush(Color.FromArgb(230, 15, 15, 30))) g.FillRectangle(box, 60, 330, 1080, 150);
            Text(g, "The path ahead splits in three. Only one of them leads to the temple,", F(24), Color.White, 90, 350);
            Text(g, "and the other two were built to trap fools like the ones before you.", F(24), Color.White, 90, 386);
            Text(g, "▼", F(16), Color.White, 1110, 450);
        }
        return bmp;
    }

    private static Bitmap ChatDense()
    {
        var (bmp, g) = Canvas(620, 260, Color.FromArgb(0, 0, 0), Color.FromArgb(0, 0, 0));
        using (g)
        {
            (string, string, Color)[] lines =
            [
                ("[12:01] Kaze:", "lf healer for dungeon", Color.FromArgb(120, 220, 120)),
                ("[12:01] Brann:", "inv me", Color.FromArgb(120, 220, 120)),
                ("[12:02] Kaze:", "need one more dps", Color.FromArgb(120, 220, 120)),
                ("[12:02] Server:", "Maintenance begins in 15 minutes.", Color.FromArgb(255, 200, 0)),
                ("[12:03] Lune:", "anyone selling dragon scales?", Color.FromArgb(240, 160, 255)),
                ("[12:03] Brann:", "how much do you pay", Color.FromArgb(120, 220, 120)),
                ("[12:04] Lune:", "300 each, need ten", Color.FromArgb(240, 160, 255)),
                ("[12:04] Tobi:", "omg the boss just one-shot me", Color.FromArgb(150, 200, 255)),
                ("[12:05] Kaze:", "ok we go, meet at the portal", Color.FromArgb(120, 220, 120)),
                ("[12:05] Server:", "Double experience weekend starts Friday!", Color.FromArgb(255, 200, 0)),
                ("[12:06] Mira:", "gg everyone", Color.FromArgb(255, 140, 120)),
                ("[12:06] Tobi:", "brb dinner", Color.FromArgb(150, 200, 255)),
            ];
            using var f = F(14);
            for (int i = 0; i < lines.Length; i++)
            {
                float y = 6 + i * 17;
                float w = Text(g, lines[i].Item1, f, lines[i].Item3, 6, y);
                Text(g, lines[i].Item2, f, Color.FromArgb(235, 235, 235), 8 + w, y);
            }
            using (var input = new SolidBrush(Color.FromArgb(40, 40, 40))) g.FillRectangle(input, 0, 232, 620, 28);
            Text(g, "Press Enter to chat", F(13), Color.FromArgb(140, 140, 140), 8, 237);
        }
        return bmp;
    }

    private static Bitmap Tooltip()
    {
        var (bmp, g) = Canvas(900, 520, Color.FromArgb(60, 90, 60), Color.FromArgb(30, 50, 30));
        using (g)
        {
            string[] grid = ["Sword", "Shield", "Helmet", "Boots", "Ring", "Amulet"];
            for (int i = 0; i < grid.Length; i++)
            {
                using (var s = new SolidBrush(Color.FromArgb(60, 0, 0, 0))) g.FillRectangle(s, 30 + i * 120, 400, 110, 90);
                Centered(g, grid[i], F(16), Color.White, new RectangleF(30 + i * 120, 460, 110, 30));
            }
            using (var tip = new SolidBrush(Color.FromArgb(250, 16, 16, 20))) g.FillRectangle(tip, 180, 120, 340, 250);
            using (var pen = new Pen(Color.FromArgb(200, 170, 90), 2)) g.DrawRectangle(pen, 180, 120, 340, 250);
            Text(g, "Boots of the Wanderer", F(20, FontStyle.Bold), Color.FromArgb(120, 200, 255), 194, 130);
            Text(g, "Rare  ·  Feet", F(13), Color.FromArgb(170, 170, 170), 194, 160);
            Text(g, "Armor: 34", F(15), Color.White, 194, 188);
            Text(g, "+12 Agility", F(15), Color.FromArgb(120, 230, 120), 194, 210);
            Text(g, "+6% Movement speed", F(15), Color.FromArgb(120, 230, 120), 194, 232);
            Text(g, "Equip: Walking on roads restores", F(14), Color.FromArgb(230, 210, 140), 194, 262);
            Text(g, "1% health every 5 seconds.", F(14), Color.FromArgb(230, 210, 140), 194, 280);
            Text(g, "Sell price: 38 silver", F(13), Color.FromArgb(200, 200, 200), 194, 340);
        }
        return bmp;
    }

    private static Bitmap MixedPanel()
    {
        var (bmp, g) = Canvas(800, 420, Color.FromArgb(18, 26, 34), Color.FromArgb(12, 16, 22));
        using (g)
        {
            Text(g, "Season 3", F(44, FontStyle.Bold), Color.White, 30, 20);
            Text(g, "Rise of the Deep", F(24, FontStyle.Italic), Color.FromArgb(150, 210, 255), 34, 80);
            Text(g, "New zone", F(12, FontStyle.Bold), Color.FromArgb(255, 200, 90), 280, 46);
            Text(g, "Explore the sunken city, fight the leviathan and earn exclusive rewards.", F(14), Color.FromArgb(220, 220, 220), 34, 124);
            Text(g, "Ends in 12 days", F(10), Color.FromArgb(160, 160, 160), 34, 146);
            Text(g, "Battle Pass", F(32, FontStyle.Bold), Color.White, 34, 190);
            Text(g, "Tier 14", F(18), Color.FromArgb(255, 220, 120), 250, 200);
            Text(g, "Earn XP by completing daily and weekly challenges.", F(13), Color.FromArgb(200, 200, 200), 34, 236);
            Text(g, "*Some rewards require the premium track.", F(10, FontStyle.Italic), Color.FromArgb(140, 140, 140), 34, 256);
            using (var btn = new SolidBrush(Color.FromArgb(255, 200, 60))) g.FillRectangle(btn, 580, 350, 160, 46);
            Text(g, "BUY NOW", F(22, FontStyle.Bold), Color.FromArgb(20, 20, 20), 606, 358);
        }
        return bmp;
    }

    private static Bitmap LightForm()
    {
        var (bmp, g) = Canvas(700, 420, Color.FromArgb(248, 249, 251), Color.FromArgb(248, 249, 251));
        using (g)
        {
            var ink = Color.FromArgb(25, 25, 35);
            var hint = Color.FromArgb(130, 130, 140);
            Text(g, "Create your character", F(26, FontStyle.Bold), ink, 30, 20);
            string[] labels = ["Name", "Class", "Origin", "Difficulty"];
            string[] values = ["Enter a name", "Warrior", "Northern Isles", "Normal"];
            for (int i = 0; i < labels.Length; i++)
            {
                float y = 80 + i * 60;
                Text(g, labels[i], F(14, FontStyle.Bold), ink, 30, y);
                using (var box = new Pen(Color.FromArgb(200, 200, 210))) g.DrawRectangle(box, 30, y + 20, 300, 30);
                Text(g, values[i], F(14), i == 0 ? hint : ink, 38, y + 26);
            }
            Text(g, "Your name will be visible to other players.", F(12), hint, 350, 106);
            Text(g, "You can change difficulty at any time.", F(12), hint, 350, 286);
            Text(g, "Cancel", F(15), ink, 420, 370);
            Text(g, "Create", F(15, FontStyle.Bold), Color.FromArgb(0, 90, 200), 520, 370);
        }
        return bmp;
    }

    private static Bitmap ItalicScript()
    {
        var (bmp, g) = Canvas(1000, 460, Color.FromArgb(245, 235, 210), Color.FromArgb(225, 210, 180));
        using (g)
        {
            var ink = Color.FromArgb(60, 40, 20);
            Text(g, "A letter from your mother", F(40, FontStyle.Regular, "Gabriola"), ink, 40, 20);
            Text(g, "My dearest child, the harvest was poor this year,", F(24, FontStyle.Italic, "Georgia"), ink, 40, 100);
            Text(g, "but we are well and your father sends his love.", F(24, FontStyle.Italic, "Georgia"), ink, 40, 134);
            Text(g, "Please write to us when you reach the capital.", F(24, FontStyle.Italic, "Georgia"), ink, 40, 168);
            Text(g, "Ha ha! You fell for it again!", F(26, FontStyle.Bold, "Comic Sans MS"), Color.FromArgb(180, 30, 30), 40, 250);
            Text(g, "Condensed warning text that barely fits the panel", F(20, FontStyle.Regular, "Arial Narrow"), ink, 40, 320);
            Text(g, "Consolas: system.log rotated, 3 files archived", F(15, FontStyle.Regular, "Consolas"), ink, 40, 380);
        }
        return bmp;
    }

    private static Bitmap AllCaps()
    {
        var (bmp, g) = Canvas(1100, 460, Color.FromArgb(12, 18, 28), Color.FromArgb(6, 8, 14));
        using (g)
        {
            Centered(g, "MISSION COMPLETE", F(52, FontStyle.Bold), Color.FromArgb(255, 210, 60), new RectangleF(0, 30, 1100, 80));
            Centered(g, "OBJECTIVES UPDATED", F(22, FontStyle.Bold), Color.White, new RectangleF(0, 110, 1100, 34));
            string[] rows = ["ENEMIES DEFEATED", "SECRETS FOUND", "TIME ELAPSED", "ACCURACY", "TOTAL SCORE"];
            string[] vals = ["148", "7 / 12", "00:42:17", "64%", "1,245,900"];
            for (int i = 0; i < rows.Length; i++)
            {
                Text(g, rows[i], F(20, FontStyle.Bold), Color.FromArgb(200, 210, 230), 260, 180 + i * 36);
                TextRight(g, vals[i], F(20, FontStyle.Bold), Color.White, 840, 180 + i * 36);
            }
            Text(g, "PRESS A TO CONTINUE", F(14, FontStyle.Bold), Color.FromArgb(160, 160, 160), 460, 420);
        }
        return bmp;
    }

    private static Bitmap StatLines()
    {
        var (bmp, g) = Canvas(700, 340, Color.FromArgb(28, 20, 36), Color.FromArgb(16, 10, 22));
        using (g)
        {
            Text(g, "Shadow Blade", F(22, FontStyle.Bold), Color.FromArgb(200, 120, 255), 20, 14);
            string[] lines =
            [
                "ATK +12 / DEF 8",
                "SPD 4   CRIT 15%   EVA 3%",
                "HP 1200/1500   MP 300/300",
                "Fire RES +20%   Ice RES -10%",
                "Lv. 32   EXP 14,880 / 20,000",
                "Upgrade +3 (Max +10)",
            ];
            for (int i = 0; i < lines.Length; i++) Text(g, lines[i], F(16), Color.FromArgb(230, 230, 230), 20, 56 + i * 24);
            Text(g, "ATK", F(13, FontStyle.Bold), Color.FromArgb(255, 120, 120), 420, 60);
            Text(g, "DEF", F(13, FontStyle.Bold), Color.FromArgb(120, 170, 255), 470, 60);
            Text(g, "SPD", F(13, FontStyle.Bold), Color.FromArgb(120, 230, 120), 520, 60);
            Text(g, "LUK", F(13, FontStyle.Bold), Color.FromArgb(255, 220, 90), 570, 60);
            Text(g, "112", F(13), Color.White, 420, 80);
            Text(g, "64", F(13), Color.White, 470, 80);
            Text(g, "41", F(13), Color.White, 520, 80);
            Text(g, "9", F(13), Color.White, 570, 80);
            Text(g, "Bonus applies only during night time.", F(14, FontStyle.Italic), Color.FromArgb(180, 170, 200), 20, 210);
        }
        return bmp;
    }

    private static Bitmap ButtonRow()
    {
        var (bmp, g) = Canvas(900, 260, Color.FromArgb(34, 34, 40), Color.FromArgb(20, 20, 24));
        using (g)
        {
            string[] buttons = ["Accept", "Decline", "Trade", "Inspect", "Whisper", "Invite", "Ignore"];
            float x = 10;
            using var bf = F(15, FontStyle.Bold);
            foreach (var s in buttons)
            {
                float w = g.MeasureString(s, bf).Width + 16;
                using (var b = new SolidBrush(Color.FromArgb(70, 90, 130))) g.FillRectangle(b, x, 30, w, 32);
                Text(g, s, bf, Color.White, x + 8, 36);
                x += w + 4;
            }
            string[] small = ["Buy", "Sell", "Repair", "Repair all", "Buyback", "Sort", "Split stack", "Destroy"];
            x = 10;
            using var sf = F(12);
            foreach (var s in small)
            {
                float w = g.MeasureString(s, sf).Width + 8;
                using (var b = new SolidBrush(Color.FromArgb(90, 70, 50))) g.FillRectangle(b, x, 100, w, 22);
                Text(g, s, sf, Color.White, x + 4, 103);
                x += w + 2;
            }
            string[] big = ["Play", "Store", "Profile", "Quit"];
            for (int i = 0; i < big.Length; i++)
            {
                var r = new RectangleF(10 + i * 222, 170, 218, 60);
                using (var b = new SolidBrush(Color.FromArgb(40, 120, 80))) g.FillRectangle(b, r);
                Centered(g, big[i], F(26, FontStyle.Bold), Color.White, r);
            }
        }
        return bmp;
    }

    private static Bitmap VerticalList()
    {
        var (bmp, g) = Canvas(520, 420, Color.FromArgb(22, 22, 30), Color.FromArgb(14, 14, 20));
        using (g)
        {
            string[] items =
            [
                "Resume", "Save game", "Load game", "Controls", "Graphics", "Audio", "Accessibility",
                "Language", "Achievements", "Help and tips", "Return to title", "Quit to desktop",
            ];
            for (int i = 0; i < items.Length; i++)
            {
                if (i == 3)
                    using (var hl = new SolidBrush(Color.FromArgb(80, 255, 255, 255))) g.FillRectangle(hl, 20, 14 + i * 26, 220, 24);
                Text(g, items[i], F(18), Color.White, 30, 14 + i * 26);
            }
            Text(g, "Adjust key bindings and controller", F(13), Color.FromArgb(180, 180, 180), 260, 92);
            Text(g, "sensitivity.", F(13), Color.FromArgb(180, 180, 180), 260, 108);
        }
        return bmp;
    }

    private static Bitmap RotatedSkewed()
    {
        var (bmp, g) = Canvas(1000, 500, Color.FromArgb(40, 50, 70), Color.FromArgb(20, 24, 34));
        using (g)
        {
            var st = g.Save();
            g.TranslateTransform(80, 60);
            g.RotateTransform(8);
            Text(g, "Wanted: dead or alive", F(34, FontStyle.Bold), Color.FromArgb(255, 220, 140), 0, 0);
            g.Restore(st);
            st = g.Save();
            g.TranslateTransform(520, 200);
            g.RotateTransform(-12);
            Text(g, "Reward 5000 gold", F(28), Color.White, 0, 0);
            g.Restore(st);
            st = g.Save();
            using (var shear = new Matrix(1, 0, -0.35f, 1, 0, 0))
            {
                g.MultiplyTransform(shear);
                g.TranslateTransform(200, 330, MatrixOrder.Append);
                Text(g, "Speed lines make everything faster", F(30, FontStyle.Italic), Color.FromArgb(140, 230, 255), 0, 0);
            }
            g.Restore(st);
            st = g.Save();
            g.TranslateTransform(60, 470);
            g.RotateTransform(-3);
            Text(g, "Slightly tilted caption under the poster", F(20), Color.FromArgb(220, 220, 220), 0, 0);
            g.Restore(st);
        }
        return bmp;
    }

    private static Bitmap EdgeText()
    {
        var (bmp, g) = Canvas(700, 300, Color.FromArgb(30, 30, 30), Color.FromArgb(50, 50, 50));
        using (g)
        {
            Text(g, "Top left corner label", F(18), Color.White, -2, -3);
            TextRight(g, "Top right label", F(18), Color.White, 702, -3);
            Text(g, "Left edge text that keeps going", F(18), Color.White, -3, 140);
            TextRight(g, "Right edge", F(18), Color.White, 703, 140);
            Text(g, "Bottom left corner", F(18), Color.White, -2, 276);
            TextRight(g, "Bottom right corner", F(18), Color.White, 702, 276);
            Centered(g, "Centered at the bottom edge", F(18), Color.FromArgb(255, 220, 120), new RectangleF(0, 252, 700, 24));
        }
        return bmp;
    }

    private static Bitmap SpeechBubbles()
    {
        var (bmp, g) = Canvas(1000, 560, Color.White, Color.FromArgb(235, 235, 235));
        using (g)
        {
            var ink = Color.Black;
            (RectangleF Box, string[] Lines, float Px)[] bubbles =
            [
                (new RectangleF(30, 30, 170, 170), ["WHAT", "ARE YOU", "DOING", "HERE?!"], 22),
                (new RectangleF(240, 50, 150, 120), ["I just", "wanted", "to talk."], 18),
                (new RectangleF(440, 30, 240, 160), ["You shouldn't", "have come", "back after", "what happened."], 18),
                (new RectangleF(720, 40, 120, 100), ["...", "Fine."], 20),
                (new RectangleF(60, 300, 260, 200), ["Listen to me!", "If we don't", "leave tonight,", "they'll find us", "for sure!"], 20),
                (new RectangleF(400, 340, 110, 110), ["Huh?"], 24),
                (new RectangleF(560, 300, 300, 220), ["The old man said", "the key is hidden", "under the third", "stone from the", "well. Let's go!"], 17),
            ];
            using var pen = new Pen(Color.Black, 2);
            foreach (var (box, lines, px) in bubbles)
            {
                g.FillEllipse(Brushes.White, box);
                g.DrawEllipse(pen, box);
                using var f = F(px, FontStyle.Bold, "Comic Sans MS");
                float lh = px * 1.1f;
                float top = box.Y + (box.Height - lh * lines.Length) / 2;
                for (int i = 0; i < lines.Length; i++) Centered(g, lines[i], f, ink, new RectangleF(box.X, top + i * lh, box.Width, lh));
            }
        }
        return bmp;
    }

    private static Bitmap JaDialog()
    {
        var (bmp, g) = Canvas(1280, 560, Color.FromArgb(70, 90, 130), Color.FromArgb(30, 30, 50));
        using (g)
        {
            string ff = "Yu Gothic UI";
            using (var box = new SolidBrush(Color.FromArgb(220, 10, 10, 20))) g.FillRectangle(box, 60, 330, 1160, 200);
            Text(g, "【アリス】", F(26, FontStyle.Bold, ff), Color.FromArgb(255, 200, 220), 90, 345);
            Text(g, "ねえ、さっきの音、聞こえた？誰かがずっと私たちの後をつけてる気がするの。", F(26, FontStyle.Regular, ff), Color.White, 90, 395);
            Text(g, "暗くなる前に村へ戻ったほうがいいと思う。", F(26, FontStyle.Regular, ff), Color.White, 90, 437);
            Text(g, "オート", F(14, FontStyle.Regular, ff), Color.FromArgb(200, 200, 200), 980, 500);
            Text(g, "スキップ", F(14, FontStyle.Regular, ff), Color.FromArgb(200, 200, 200), 1040, 500);
            Text(g, "ログ", F(14, FontStyle.Regular, ff), Color.FromArgb(200, 200, 200), 1120, 500);
            Text(g, "セーブ", F(14, FontStyle.Regular, ff), Color.FromArgb(200, 200, 200), 1160, 500);
        }
        return bmp;
    }

    private static Bitmap JaMenu()
    {
        var (bmp, g) = Canvas(900, 480, Color.FromArgb(240, 236, 228), Color.FromArgb(220, 214, 200));
        using (g)
        {
            string ff = "Yu Gothic UI";
            var ink = Color.FromArgb(30, 30, 40);
            Text(g, "メインメニュー", F(30, FontStyle.Bold, ff), ink, 40, 24);
            string[] items = ["つづきから", "はじめから", "ロード", "コンフィグ", "ギャラリー", "おまけ", "ゲーム終了"];
            for (int i = 0; i < items.Length; i++) Text(g, items[i], F(20, FontStyle.Regular, ff), ink, 60, 90 + i * 34);
            Text(g, "音量設定", F(18, FontStyle.Bold, ff), ink, 400, 90);
            string[] cfg = ["BGM音量", "効果音", "ボイス", "テキスト速度", "オート速度"];
            string[] vals = ["80", "65", "100", "速い", "普通"];
            for (int i = 0; i < cfg.Length; i++)
            {
                Text(g, cfg[i], F(15, FontStyle.Regular, ff), ink, 400, 128 + i * 26);
                Text(g, vals[i], F(15, FontStyle.Regular, ff), ink, 560, 128 + i * 26);
            }
            Text(g, "※設定はゲーム終了時に自動で保存されます。", F(13, FontStyle.Regular, ff), Color.FromArgb(110, 110, 120), 400, 270);
        }
        return bmp;
    }

    private static Bitmap JaFurigana()
    {
        var (bmp, g) = Canvas(1000, 300, Color.FromArgb(20, 20, 30), Color.FromArgb(20, 20, 30));
        using (g)
        {
            string ff = "Yu Gothic UI";
            (string Base, string Ruby)[] parts = [("魔王", "まおう"), ("を", ""), ("倒", "たお"), ("すため、", ""), ("勇者", "ゆうしゃ"), ("は", ""), ("旅立", "たびだ"), ("った。", "")];
            float x = 60;
            using var bf = F(36, FontStyle.Regular, ff);
            using var rf = F(14, FontStyle.Regular, ff);
            foreach (var (b, r) in parts)
            {
                var bw = g.MeasureString(b, bf).Width;
                Text(g, b, bf, Color.White, x, 80);
                if (r.Length > 0)
                {
                    var rw = g.MeasureString(r, rf).Width;
                    Text(g, r, rf, Color.FromArgb(220, 220, 220), x + (bw - rw) / 2, 64);
                }
                x += bw - 8;
            }
            Text(g, "第一章　はじまりの村", F(22, FontStyle.Bold, ff), Color.FromArgb(255, 220, 150), 60, 180);
        }
        return bmp;
    }

    private static Bitmap JaVertical()
    {
        var (bmp, g) = Canvas(700, 520, Color.FromArgb(250, 248, 240), Color.FromArgb(250, 248, 240));
        using (g)
        {
            string ff = "Yu Gothic UI";
            using var fmt = new StringFormat(StringFormatFlags.DirectionVertical);
            using var f = F(24, FontStyle.Regular, ff);
            string[] cols = ["月が綺麗ですね。", "そうですね、とても。", "明日も会えますか。"];
            for (int i = 0; i < cols.Length; i++)
            {
                float x = 560 - i * 60;
                g.DrawString(cols[i], f, Brushes.Black, x, 40, fmt);
                var size = g.MeasureString(cols[i], f, new SizeF(60, 1000), fmt);
                Record(g, cols[i], 24, new RectangleF(x, 40, size.Width, size.Height));
            }
            Text(g, "横書きの説明文がここに入ります。", F(18, FontStyle.Regular, ff), Color.FromArgb(40, 40, 40), 40, 460);
        }
        return bmp;
    }

    private static Bitmap ZhUi()
    {
        var (bmp, g) = Canvas(960, 520, Color.FromArgb(30, 26, 40), Color.FromArgb(14, 12, 20));
        using (g)
        {
            string ff = "Microsoft YaHei UI";
            Text(g, "装备详情", F(28, FontStyle.Bold, ff), Color.FromArgb(255, 210, 120), 40, 24);
            (string, string)[] rows = [("攻击力", "+128"), ("防御力", "+64"), ("暴击率", "15%"), ("移动速度", "+8%"), ("生命值", "2400")];
            for (int i = 0; i < rows.Length; i++)
            {
                Text(g, rows[i].Item1, F(18, FontStyle.Regular, ff), Color.FromArgb(220, 220, 230), 40, 84 + i * 30);
                Text(g, rows[i].Item2, F(18, FontStyle.Regular, ff), Color.White, 200, 84 + i * 30);
            }
            Text(g, "传说这把剑曾属于一位守护北方王国的骑士，", F(17, FontStyle.Regular, ff), Color.FromArgb(200, 190, 160), 40, 260);
            Text(g, "在最后一战中，他用它击退了来自深渊的恶龙。", F(17, FontStyle.Regular, ff), Color.FromArgb(200, 190, 160), 40, 286);
            string[] btns = ["装备", "强化", "分解", "出售"];
            for (int i = 0; i < btns.Length; i++)
            {
                var r = new RectangleF(40 + i * 110, 360, 100, 40);
                using (var b = new SolidBrush(Color.FromArgb(90, 70, 130))) g.FillRectangle(b, r);
                Centered(g, btns[i], F(18, FontStyle.Bold, ff), Color.White, r);
            }
            Text(g, "需要等级 45", F(14, FontStyle.Regular, ff), Color.FromArgb(255, 110, 110), 40, 430);
        }
        return bmp;
    }

    private static Bitmap KoChat()
    {
        var (bmp, g) = Canvas(760, 300, Color.FromArgb(16, 18, 24), Color.FromArgb(10, 11, 15));
        using (g)
        {
            string ff = "Malgun Gothic";
            (string, string, Color)[] lines =
            [
                ("[길드] 하늘:", "오늘 밤 레이드 갈 사람 있어요?", Color.FromArgb(120, 220, 120)),
                ("[길드] 민수:", "저요, 십 분만 기다려 주세요", Color.FromArgb(120, 220, 120)),
                ("[거래] 상인:", "철광석 싸게 팝니다", Color.FromArgb(240, 180, 90)),
                ("[시스템]", "인벤토리가 거의 가득 찼습니다.", Color.FromArgb(255, 110, 110)),
                ("[파티] 지우:", "다리 앞에서 기다려 줘", Color.FromArgb(120, 170, 255)),
            ];
            using var f = F(17, FontStyle.Regular, ff);
            for (int i = 0; i < lines.Length; i++)
            {
                float y = 30 + i * 30;
                float w = Text(g, lines[i].Item1, f, lines[i].Item3, 20, y);
                Text(g, lines[i].Item2, f, Color.FromArgb(230, 230, 230), 24 + w, y);
            }
            Text(g, "채팅을 입력하려면 Enter 키를 누르세요", F(13, FontStyle.Regular, ff), Color.FromArgb(140, 140, 140), 20, 260);
        }
        return bmp;
    }

    private static Bitmap RuDialog()
    {
        var (bmp, g) = Canvas(1200, 520, Color.FromArgb(40, 50, 40), Color.FromArgb(16, 20, 16));
        using (g)
        {
            Text(g, "Инвентарь", F(20, FontStyle.Bold), Color.White, 40, 24);
            Text(g, "Навыки", F(20, FontStyle.Bold), Color.White, 200, 24);
            Text(g, "Карта", F(20, FontStyle.Bold), Color.White, 330, 24);
            Text(g, "Настройки", F(20, FontStyle.Bold), Color.White, 440, 24);
            using (var box = new SolidBrush(Color.FromArgb(225, 10, 12, 20))) g.FillRectangle(box, 40, 300, 1120, 190);
            Text(g, "Старый охотник", F(24, FontStyle.Bold), Color.FromArgb(255, 214, 120), 70, 315);
            Text(g, "Слушай внимательно. Волки этой зимой подошли к самой деревне,", F(24), Color.White, 70, 360);
            Text(g, "и если мы не найдём их логово до полнолуния, будет беда.", F(24), Color.White, 70, 396);
            Text(g, "Нажмите любую клавишу", F(13), Color.FromArgb(170, 170, 170), 980, 466);
        }
        return bmp;
    }

    private static Bitmap DeSettings()
    {
        var (bmp, g) = Canvas(1000, 480, Color.FromArgb(24, 28, 36), Color.FromArgb(12, 14, 20));
        using (g)
        {
            Text(g, "Grafikeinstellungen", F(28, FontStyle.Bold), Color.White, 40, 24);
            (string, string)[] rows =
            [
                ("Bildwiederholfrequenz", "144 Hz"),
                ("Kantenglättung", "Hoch"),
                ("Umgebungsverdeckung", "Aus"),
                ("Texturfilterung", "Anisotrop 16x"),
                ("Bewegungsunschärfe", "Ein"),
                ("Sichtweitenbegrenzung", "Mittel"),
            ];
            for (int i = 0; i < rows.Length; i++)
            {
                float y = 90 + i * 44;
                Text(g, rows[i].Item1, F(19), Color.FromArgb(220, 220, 230), 50, y);
                TextRight(g, rows[i].Item2, F(19, FontStyle.Bold), Color.FromArgb(120, 190, 255), 940, y);
            }
            Text(g, "Änderungen werden nach einem Neustart des Spiels wirksam.", F(15, FontStyle.Italic), Color.FromArgb(170, 170, 170), 50, 370);
            Text(g, "Zurücksetzen", F(17), Color.White, 640, 420);
            Text(g, "Übernehmen", F(17, FontStyle.Bold), Color.White, 800, 420);
        }
        return bmp;
    }

    private static Bitmap FrArticle()
    {
        var (bmp, g) = Canvas(1100, 440, Color.FromArgb(252, 251, 248), Color.FromArgb(244, 242, 238));
        using (g)
        {
            var ink = Color.FromArgb(25, 25, 25);
            Text(g, "Les secrets de la forêt oubliée", F(32, FontStyle.Bold), ink, 50, 24);
            Text(g, "Publié le 3 mars  ·  lecture de 6 minutes", F(14), Color.FromArgb(100, 100, 100), 50, 72);
            string[] para =
            [
                "Au cœur de la vallée, une forêt que personne n'ose traverser cache des ruines",
                "anciennes. Les villageois racontent qu'on y entend parfois des chants la nuit,",
                "et que ceux qui s'y aventurent seuls ne reviennent jamais tout à fait les mêmes.",
            ];
            for (int i = 0; i < para.Length; i++) Text(g, para[i], F(18), ink, 50, 116 + i * 25);
            Text(g, "À lire aussi", F(20, FontStyle.Bold), ink, 50, 230);
            string[] rel = ["La route du sel", "Vivre dans un village de pêcheurs", "Le grand hiver de 1641"];
            for (int i = 0; i < rel.Length; i++) Text(g, rel[i], F(16), Color.FromArgb(30, 90, 180), 50, 266 + i * 28);
        }
        return bmp;
    }
}
