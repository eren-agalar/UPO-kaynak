namespace FpsAtolyesi.UI;

/// <summary>
/// Sistem tepsisi simgesi: skor ipucu, temalı sağ tık menüsü ve bildirimler.
/// UPO yalnızca açıkken tepside durur; Windows başlangıcına eklenmez, arka planda kendiliğinden çalışmaz.
/// </summary>
public sealed class Tray : IDisposable
{
    readonly MainForm f;
    readonly NotifyIcon icon;
    readonly ContextMenuStrip menu;
    readonly ToolStripMenuItem header, closeToTray, minToTray;
    bool hiddenTipShown;
    public ContextMenuStrip Menu => menu;

    public Tray(MainForm form)
    {
        f = form;
        menu = new ContextMenuStrip { Renderer = new HudMenuRenderer(), ShowImageMargin = true, Font = FBody, ImageScalingSize = new Size(P(16), P(16)) };
        header = new ToolStripMenuItem("UPO v" + MainForm.AppVersion) { Enabled = false, Image = Glyph(Theme.Ico.Bolt, Yellow) };
        var open = new ToolStripMenuItem(L.T("UPO'yu aç"), Glyph(Theme.Ico.Open, Fg), (_, _) => ShowWindow()) { Font = FBold };
        var scan = new ToolStripMenuItem(L.T("Sistemi tara"), Glyph(Theme.Ico.Scan, Cyan), async (_, _) => await ScanFromTray());
        var opt = new ToolStripMenuItem(L.T("Tek Tık Optimizasyon"), Glyph(Theme.Ico.Bolt, Fg), (_, _) => ShowPage(1));
        var clean = new ToolStripMenuItem(L.T("Temizlik Merkezi"), Glyph(Theme.Ico.Broom, Fg), (_, _) => ShowPage(3));
        var undo = new ToolStripMenuItem(L.T("Tümünü Geri Al"), Glyph(Theme.Ico.Undo, Fg), (_, _) => ShowPage(7));
        minToTray = new ToolStripMenuItem(L.T("Simge durumunda tepsiye gizle"), null, (_, _) => Toggle(ref Settings.S.TrayOnMinimize)) { Checked = Settings.S.TrayOnMinimize };
        closeToTray = new ToolStripMenuItem(L.T("Kapatınca tepsiye küçült"), null, (_, _) => Toggle(ref Settings.S.TrayOnClose)) { Checked = Settings.S.TrayOnClose };
        var exit = new ToolStripMenuItem(L.T("Çıkış"), Glyph(Theme.Ico.Exit, Red), (_, _) => f.ExitFromTray());
        menu.Items.AddRange(new ToolStripItem[]
        {
            header, new ToolStripSeparator(), open, scan, new ToolStripSeparator(), opt, clean, undo,
            new ToolStripSeparator(), minToTray, closeToTray, new ToolStripSeparator(), exit,
        });
        menu.Opening += (_, _) => { minToTray.Checked = Settings.S.TrayOnMinimize; closeToTray.Checked = Settings.S.TrayOnClose; };

        icon = new NotifyIcon { Icon = f.Icon ?? SystemIcons.Application, Text = "UPO", ContextMenuStrip = menu, Visible = true };
        icon.MouseClick += (_, e) => { if (e.Button == MouseButtons.Left) ShowWindow(); };
        icon.BalloonTipClicked += (_, _) => ShowWindow();
        Settings.Changed += () => { minToTray.Checked = Settings.S.TrayOnMinimize; closeToTray.Checked = Settings.S.TrayOnClose; };
    }

    static void Toggle(ref bool v) { v = !v; Settings.Save(); }

    public void UpdateScore(ScanResult r)
    {
        var t = L.F("UPO · Skor {0}/100 · {1} eksik", r.Score, r.Missing);
        icon.Text = t.Length > 63 ? t[..63] : t;
        header.Text = L.F("UPO v{0} · Skor {1}/100", MainForm.AppVersion, r.Score);
    }

    public void Notify(string title, string text, ToolTipIcon kind = ToolTipIcon.Info) => icon.ShowBalloonTip(4000, title, text, kind);

    /// <summary>Pencere tepsiye gizlendiğinde (yalnızca ilk sefer) kısa bir bilgi gösterir.</summary>
    public void OnHidden()
    {
        if (hiddenTipShown) return;
        hiddenTipShown = true;
        Notify("UPO", L.T("UPO tepside açık kalmaya devam ediyor. Açmak için simgeye tıklayın; kapatmak için sağ tık → Çıkış."));
    }

    public void ShowWindow()
    {
        if (f.IsDisposed) return;
        f.Show();
        if (f.WindowState == FormWindowState.Minimized) f.WindowState = FormWindowState.Normal;
        f.ShowInTaskbar = true;
        f.Activate();
        f.BringToFront();
    }

    void ShowPage(int idx) { ShowWindow(); f.Show(idx); }

    async Task ScanFromTray()
    {
        bool hidden = !f.Visible;
        if (!hidden) f.Show(0);
        if (!await f.RunBusy(L.T("Sistem taranıyor"), AppState.Scan)) return;
        if (hidden && AppState.Last is ScanResult r)
            Notify(L.F("Skor {0}/100", r.Score), r.Missing == 0 ? L.T("Her şey yerli yerinde.") : L.F("{0} eksik bulundu. Düzeltmek için tıklayın.", r.Missing),
                r.Missing == 0 ? ToolTipIcon.Info : ToolTipIcon.Warning);
    }

    /// <summary>İkon yazı tipindeki bir simgeyi menü resmine çevirir.</summary>
    static Bitmap Glyph(string glyph, Color c)
    {
        int s = P(16);
        var bmp = new Bitmap(s, s);
        using var g = Graphics.FromImage(bmp);
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
        using var font2 = new Font(IconFont, s * .72f, GraphicsUnit.Pixel);
        using var b = new SolidBrush(c);
        var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
        g.DrawString(glyph, font2, b, new RectangleF(0, 0, s, s), sf);
        return bmp;
    }

    public void Dispose()
    {
        icon.Visible = false;
        icon.Dispose();
        menu.Dispose();
    }
}

/// <summary>Koyu temalı menü çizici (tepsi menüsü ve diğer açılır menüler için).</summary>
public class HudMenuRenderer : ToolStripProfessionalRenderer
{
    public HudMenuRenderer() : base(new HudColors()) { RoundedEdges = false; }

    protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e)
    {
        using var b = new SolidBrush(Card);
        e.Graphics.FillRectangle(b, e.AffectedBounds);
    }

    protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e)
    {
        var r = new Rectangle(0, 0, e.ToolStrip.Width - 1, e.ToolStrip.Height - 1);
        using (var p = new Pen(Line)) e.Graphics.DrawRectangle(p, r);
        using var a = new Pen(Yellow, P(2));
        e.Graphics.DrawLine(a, 1, 1, P(16), 1); e.Graphics.DrawLine(a, 1, 1, 1, P(16));
    }

    protected override void OnRenderImageMargin(ToolStripRenderEventArgs e)
    {
        using var b = new SolidBrush(Card);
        e.Graphics.FillRectangle(b, e.AffectedBounds);
    }

    protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e)
    {
        var g = e.Graphics; G.Hq(g);
        var r = new Rectangle(P(3), 1, e.Item.Width - P(6), e.Item.Height - 2);
        if (e.Item.Selected && e.Item.Enabled)
        {
            using var path = G.Cut(r, P(6));
            using (var b = new LinearGradientBrush(r, Alpha(Yellow, 46), Alpha(Yellow, 8), 0f)) g.FillPath(b, path);
            using var bar = new SolidBrush(Yellow);
            g.FillRectangle(bar, r.X, r.Y + P(4), P(2), r.Height - P(8));
        }
    }

    protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
    {
        if (!e.Item.Enabled)
        {
            // Devre dışı öğe = menü başlığı: sistem gri rengi yerine vurgu rengiyle çiz.
            TextRenderer.DrawText(e.Graphics, e.Text, FTiny, e.TextRectangle, Yellow, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
            return;
        }
        e.TextColor = e.Item.Selected ? Fg : Mix(Muted, Fg, .55f);
        base.OnRenderItemText(e);
    }

    protected override void OnRenderSeparator(ToolStripSeparatorRenderEventArgs e)
    {
        int y = e.Item.Height / 2;
        using var p = new Pen(LineSoft);
        e.Graphics.DrawLine(p, P(10), y, e.Item.Width - P(10), y);
    }

    protected override void OnRenderItemCheck(ToolStripItemImageRenderEventArgs e)
    {
        var g = e.Graphics; G.Hq(g);
        int s = P(14);
        var r = new Rectangle(e.ImageRectangle.X + (e.ImageRectangle.Width - s) / 2, e.ImageRectangle.Y + (e.ImageRectangle.Height - s) / 2, s, s);
        using var path = G.Round(r, P(3));
        using (var b = new SolidBrush(Yellow)) g.FillPath(b, path);
        G.Check(g, r, Ink, P(2f));
    }

    protected override void OnRenderArrow(ToolStripArrowRenderEventArgs e) { e.ArrowColor = Muted; base.OnRenderArrow(e); }

    class HudColors : ProfessionalColorTable
    {
        public override Color MenuBorder => Line;
        public override Color MenuItemBorder => Color.Transparent;
        public override Color MenuItemSelected => Card2;
        public override Color ToolStripDropDownBackground => Card;
        public override Color ImageMarginGradientBegin => Card;
        public override Color ImageMarginGradientMiddle => Card;
        public override Color ImageMarginGradientEnd => Card;
        public override Color SeparatorDark => LineSoft;
        public override Color SeparatorLight => LineSoft;
    }
}
