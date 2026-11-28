namespace FpsAtolyesi.UI;

public static class Theme
{
    // v1.6: daha derin, katmanlı yüzeyler (zemin → kart → yükseltilmiş kart) ve daha yumuşak çizgiler.
    public static readonly Color Bg = Color.FromArgb(8, 10, 15);
    public static readonly Color Card = Color.FromArgb(14, 18, 25);
    public static readonly Color Card2 = Color.FromArgb(22, 28, 38);
    public static readonly Color Card3 = Color.FromArgb(30, 37, 50);
    public static readonly Color Line = Color.FromArgb(38, 46, 61);
    public static readonly Color LineSoft = Color.FromArgb(27, 33, 45);
    public static readonly Color Fg = Color.FromArgb(236, 240, 246);
    public static readonly Color Muted = Color.FromArgb(140, 152, 172);
    /// <summary>Vurgu rengi (Ayarlar'dan değiştirilebilir).</summary>
    public static Color Yellow = Color.FromArgb(247, 197, 35);
    /// <summary>Uyarılar ve orta skorlar için sabit sarı/amber.</summary>
    public static readonly Color Amber = Color.FromArgb(247, 197, 35);

    public static readonly (string id, string name, Color c)[] Accents =
    {
        ("yellow", L.T("SARI"), Color.FromArgb(247, 197, 35)),
        ("red", L.T("KIRMIZI"), Color.FromArgb(255, 86, 72)),
        ("blue", L.T("MAVİ"), Color.FromArgb(64, 156, 255)),
        ("green", L.T("YEŞİL"), Color.FromArgb(64, 222, 128)),
        ("purple", L.T("MOR"), Color.FromArgb(176, 120, 255)),
    };
    public static readonly Color Cyan = Color.FromArgb(40, 226, 210);
    public static readonly Color Red = Color.FromArgb(242, 84, 84);
    public static readonly Color Green = Color.FromArgb(76, 217, 123);
    public static readonly Color Ink = Color.FromArgb(14, 14, 14);

    public static float S = 1f;
    public static int P(float v) => (int)Math.Round(v * S);

    public static Font FBody, FBold, FSmall, FSmallBold, FTiny, FHead, FTitle, FHuge, FMono, FNum, FIcon, FIconSmall, FIconLarge;
    /// <summary>İkon yazı tipi: Windows 11'de Segoe Fluent Icons, Windows 10'da Segoe MDL2 Assets (aynı kod noktaları).</summary>
    public static string IconFont = "Segoe MDL2 Assets";

    public static void Init()
    {
        using (var g = Graphics.FromHwnd(IntPtr.Zero)) S = g.DpiX / 96f;
        foreach (var a in Accents) if (a.id == Settings.S.Accent) Yellow = a.c;
        string head = Has("Bahnschrift SemiBold") ? "Bahnschrift SemiBold" : Has("Bahnschrift") ? "Bahnschrift" : "Segoe UI Semibold";
        string body = Has("Segoe UI Variable Text") ? "Segoe UI Variable Text" : "Segoe UI";
        string bodyBold = Has("Segoe UI Variable Text Semibold") ? "Segoe UI Variable Text Semibold" : Has("Segoe UI Semibold") ? "Segoe UI Semibold" : "Segoe UI";
        string mono = Has("Cascadia Mono") ? "Cascadia Mono" : "Consolas";
        IconFont = Has("Segoe Fluent Icons") ? "Segoe Fluent Icons" : "Segoe MDL2 Assets";
        FBody = new Font(body, 9.75f);
        FBold = new Font(bodyBold, 9.75f, bodyBold == "Segoe UI" ? FontStyle.Bold : FontStyle.Regular);
        FSmall = new Font(body, 8.75f);
        FSmallBold = new Font(bodyBold, 8.5f, bodyBold == "Segoe UI" ? FontStyle.Bold : FontStyle.Regular);
        FTiny = new Font(head, 7.75f);
        FHead = new Font(head, 11.5f);
        FTitle = new Font(head, 20f);
        FNum = new Font(head, 26f);
        FHuge = new Font(head, 42f);
        FMono = new Font(mono, 9f);
        FIcon = new Font(IconFont, 12f);
        FIconSmall = new Font(IconFont, 9.5f);
        FIconLarge = new Font(IconFont, 20f);
    }

    static bool Has(string n) { try { using var f = new FontFamily(n); return true; } catch { return false; } }

    public static Color Mix(Color a, Color b, float t) =>
        Color.FromArgb((int)(a.R + (b.R - a.R) * t), (int)(a.G + (b.G - a.G) * t), (int)(a.B + (b.B - a.B) * t));
    public static Color Alpha(Color c, int a) => Color.FromArgb(a, c);
    public static Color ScoreColor(int v) => v < 60 ? Red : v < 85 ? Amber : Cyan;

    /// <summary>Arayüz ikonları (Segoe MDL2 / Fluent kod noktaları; iki yazı tipinde de aynıdır).</summary>
    public static class Ico
    {
        public const string Scan = "\uE721", Bolt = "\uE945", Power = "\uE7E8", Broom = "\uEA99", Repair = "\uE90F", Compare = "\uE8AB",
            Shield = "\uEA18", Undo = "\uE7A7", Chip = "\uE950", Settings = "\uE713", Cpu = "\uE9D9", Gpu = "\uE7F4", Check = "\uE73E",
            Warn = "\uE7BA", Info = "\uE946", Open = "\uE8A7", Exit = "\uE7E8", Tray = "\uE8B9", Sync = "\uE895", Play = "\uE768";
    }
}

static class G
{
    public static void Hq(Graphics g)
    {
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
    }

    /// <summary>HUD tarzı köşesi kesik dikdörtgen.</summary>
    public static GraphicsPath Cut(Rectangle r, int c)
    {
        var p = new GraphicsPath();
        p.AddPolygon(new[]
        {
            new Point(r.Left, r.Top), new Point(r.Right - c, r.Top), new Point(r.Right, r.Top + c),
            new Point(r.Right, r.Bottom), new Point(r.Left + c, r.Bottom), new Point(r.Left, r.Bottom - c),
        });
        return p;
    }

    public static GraphicsPath Round(RectangleF r, float rad)
    {
        var p = new GraphicsPath();
        float d = rad * 2;
        p.AddArc(r.X, r.Y, d, d, 180, 90);
        p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        p.CloseFigure();
        return p;
    }

    /// <summary>İki renk arasında dikey geçiş (üst → alt).</summary>
    public static LinearGradientBrush VGrad(Rectangle r, Color top, Color bottom) =>
        new(new Rectangle(r.X, r.Y - 1, Math.Max(1, r.Width), Math.Max(2, r.Height + 2)), top, bottom, 90f);

    /// <summary>Yumuşak dış parlama: yolu giderek incelen yarı saydam kalemlerle çizer.</summary>
    public static void Glow(Graphics g, GraphicsPath path, Color c, float strength = 1f, int steps = 4)
    {
        for (int i = steps; i >= 1; i--)
        {
            using var p = new Pen(Color.FromArgb((int)Math.Clamp(18 * strength / i, 0, 255), c), Theme.P(i * 2.2f)) { LineJoin = LineJoin.Round };
            g.DrawPath(p, path);
        }
    }

    /// <summary>Klavye odak halkası (erişilebilirlik).</summary>
    public static void Focus(Graphics g, Rectangle r)
    {
        using var p = new Pen(Theme.Alpha(Theme.Fg, 200), Theme.P(1.2f)) { DashStyle = DashStyle.Dot };
        g.DrawRectangle(p, Rectangle.Inflate(r, -Theme.P(3), -Theme.P(3)));
    }

    public static void Icon(Graphics g, string glyph, Font f, Color c, Rectangle r) =>
        TextRenderer.DrawText(g, glyph, f, r, c, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);

    public static void Text(Graphics g, string s, Font f, Color c, Rectangle r, TextFormatFlags fl = TextFormatFlags.Left | TextFormatFlags.VerticalCenter)
        => TextRenderer.DrawText(g, s ?? "", f, r, c, fl | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding);

    public static Size Measure(string s, Font f) => TextRenderer.MeasureText(s ?? "", f, Size.Empty, TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding);

    public static void Check(Graphics g, Rectangle r, Color c, float w)
    {
        using var pen = new Pen(c, w) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round };
        g.DrawLines(pen, new[]
        {
            new PointF(r.Left + r.Width * .2f, r.Top + r.Height * .52f),
            new PointF(r.Left + r.Width * .42f, r.Top + r.Height * .74f),
            new PointF(r.Left + r.Width * .8f, r.Top + r.Height * .3f),
        });
    }
}
