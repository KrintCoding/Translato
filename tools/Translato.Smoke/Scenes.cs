using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;

namespace Translato.Smoke;

public static class Scenes
{
    public static readonly (string Name, Func<Bitmap> Draw)[] All =
    [
        ("01-dialog", Dialog),
        ("02-stats-table", StatsTable),
        ("03-two-columns", TwoColumns),
        ("04-quest-log", QuestLog),
        ("05-settings-menu", SettingsMenu),
        ("06-mixed-sizes", MixedSizes),
        ("07-light-page", LightPage),
        ("08-stylized", Stylized),
        ("09-chat", Chat),
        ("10-github-list", GithubList),
    ];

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

    private static void Text(Graphics g, string s, Font f, Color c, float x, float y)
    {
        using var b = new SolidBrush(c);
        g.DrawString(s, f, b, x, y);
    }

    private static void Centered(Graphics g, string s, Font f, Color c, RectangleF r)
    {
        using var b = new SolidBrush(c);
        using var fmt = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
        g.DrawString(s, f, b, r, fmt);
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
                var size = g.MeasureString(rows[i].Item2, f);
                Text(g, rows[i].Item2, f, Color.FromArgb(120, 190, 255), 930 - size.Width, y);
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
            path.AddString("You defeated the dragon", new FontFamily("Segoe UI"), (int)FontStyle.Bold, 40, new PointF(300, 180), StringFormat.GenericDefault);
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
}
