using FpsAtolyesi.Pages;

namespace FpsAtolyesi.UI;

/// <summary>Uygulama genelinde paylaşılan son tarama sonucu.</summary>
public static class AppState
{
    public static ScanResult Last;
    public static SysInfo Sys;
    public static event Action<ScanResult> Scanned;

    public static void SetScan(ScanResult r)
    {
        Last = r;
        var items = r.Items.Where(i => !i.Info).ToDictionary(i => i.Id, i => i.Ok);
        if (State.Data.BeforeScore == null)
        {
            State.Data.BeforeScore = r.Score; State.Data.BeforeTime = r.Time; State.Data.BeforeItems = items;
        }
        State.Data.LastScore = r.Score; State.Data.LastTime = r.Time; State.Data.LastItems = items;
        State.Save();
        Scanned?.Invoke(r);
    }

    public static async Task Scan()
    {
        Log.W(L.T("Sistem taranıyor… (hiçbir ayar değiştirilmez)"));
        var r = await Task.Run(() => Scanner.Run(Sys));
        SetScan(r);
        Log.Ok(L.F("[OK] Tarama bitti · Skor {0}/100 · {1} eksik bulundu", r.Score, r.Missing));
    }
}

public class NavItem : HControl
{
    public readonly string Num, Title, Icon;
    bool selected;
    public bool Selected { get => selected; set { selected = value; Invalidate(); } }
    public NavItem(string num, string title, string icon = null)
    {
        Num = num; Title = title; Icon = icon; Height = P(46); Cursor = Cursors.Hand;
        TabStop = true; AccessibleRole = AccessibleRole.PageTab; AccessibleName = title;
    }
    protected override void OnMouseEnter(EventArgs e) { SetHover(true); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { SetHover(false); base.OnMouseLeave(e); }
    protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
    protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }
    protected override bool IsInputKey(Keys k) => k is Keys.Enter or Keys.Space || base.IsInputKey(k);
    protected override void OnKeyDown(KeyEventArgs e) { base.OnKeyDown(e); if (e.KeyCode is Keys.Enter or Keys.Space) { e.Handled = true; OnClick(EventArgs.Empty); } }
    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics; G.Hq(g);
        g.Clear(Card);
        var band = new Rectangle(P(10), P(3), Width - P(20), Height - P(6));
        if (selected)
        {
            using (var path = G.Cut(band, P(8)))
            {
                using var b = new LinearGradientBrush(band, Alpha(Yellow, 40), Alpha(Yellow, 4), 0f); g.FillPath(b, path);
                using var p = new Pen(Alpha(Yellow, 70)); g.DrawPath(p, path);
            }
            using var bar = new SolidBrush(Yellow);
            g.FillRectangle(bar, 0, P(10), P(3), Height - P(20));
            using var glow = new SolidBrush(Alpha(Yellow, 40));
            g.FillRectangle(glow, 0, P(6), P(8), Height - P(12));
        }
        else if (HoverT > 0.01f)
        {
            using var path = G.Cut(band, P(8));
            using var b = new SolidBrush(Alpha(Card3, (int)(200 * HoverT))); g.FillPath(b, path);
        }
        var fgc = selected ? Fg : Mix(Muted, Fg, .35f + .4f * HoverT);
        int x = P(24);
        if (Icon != null)
        {
            G.Icon(g, Icon, FIcon, selected ? Yellow : Mix(Muted, Fg, .2f + .5f * HoverT), new Rectangle(x, 0, P(24), Height));
            x += P(36);
        }
        G.Text(g, Title, selected ? FBold : FBody, fgc, new Rectangle(x, 0, Width - x - P(44), Height),
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
        G.Text(g, Num, FTiny, selected ? Alpha(Yellow, 220) : Alpha(Muted, 140), new Rectangle(0, 0, Width - P(22), Height), TextFormatFlags.Right | TextFormatFlags.VerticalCenter);
        if (Focused && ShowFocusCues) G.Focus(g, band);
    }
}

public class HeaderBar : HControl
{
    public string Hw1 = L.T("Donanım okunuyor…"), Hw2 = "";
    public int Score = -1;
    public HeaderBar() { Height = P(78); BackColor = Card; }
    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics; G.Hq(g);
        using (var bg = G.VGrad(ClientRectangle, Card2, Card)) g.FillRectangle(bg, ClientRectangle);
        // Alt kenar: vurgu → camgöbeği → saydam
        var bl = new Rectangle(0, Height - P(2), Width, P(2));
        using (var lb = new LinearGradientBrush(bl, Yellow, Alpha(Cyan, 0), 0f)
               { InterpolationColors = new ColorBlend { Colors = new[] { Yellow, Alpha(Cyan, 180), Alpha(Cyan, 0) }, Positions = new[] { 0f, .45f, 1f } } })
            g.FillRectangle(lb, bl);

        // Logo: altıgen içinde şimşek
        int lx = P(22), ls = P(42), ly = (Height - ls) / 2;
        using (var hex = Hex(new RectangleF(lx, ly, ls, ls)))
        {
            G.Glow(g, hex, Yellow, 1.4f, 4);
            using var hb = G.VGrad(new Rectangle(lx, ly, ls, ls), Alpha(Yellow, 60), Alpha(Yellow, 12)); g.FillPath(hb, hex);
            using var hp = new Pen(Yellow, P(1.6f)) { LineJoin = LineJoin.Round }; g.DrawPath(hp, hex);
        }
        G.Icon(g, Theme.Ico.Bolt, FIcon, Mix(Yellow, Color.White, .2f), new Rectangle(lx, ly, ls, ls));

        int x = lx + ls + P(14);
        var t1 = "UPO";
        var s1 = G.Measure(t1, FTitle);
        G.Text(g, t1, FTitle, Fg, new Rectangle(x, P(14), s1.Width + P(4), P(32)), TextFormatFlags.Left | TextFormatFlags.VerticalCenter);
        var vText = "v" + MainForm.AppVersion;
        var vs = G.Measure(vText, FTiny);
        var vr = new Rectangle(x + s1.Width + P(10), P(20), vs.Width + P(16), P(20));
        using (var vp = G.Round(vr, vr.Height / 2f))
        {
            using var vb = new SolidBrush(Alpha(Cyan, 26)); g.FillPath(vb, vp);
            using var vpp = new Pen(Alpha(Cyan, 150)); g.DrawPath(vpp, vp);
        }
        G.Text(g, vText, FTiny, Cyan, vr, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        G.Text(g, "ULTIMATE PERFORMANCE OPTIMIZER", FTiny, Yellow, new Rectangle(x, P(46), P(320), P(16)), TextFormatFlags.Left | TextFormatFlags.VerticalCenter);
        int leftEnd = Math.Max(vr.Right, x + G.Measure("ULTIMATE PERFORMANCE OPTIMIZER", FTiny).Width) + P(24);

        // Skor çipi: küçük halka + sayı
        int cw = P(132), ch = P(52);
        var chip = new Rectangle(Width - cw - P(22), (Height - ch) / 2, cw, ch);
        var sc = Score < 0 ? Muted : ScoreColor(Score);
        using (var path = G.Cut(chip, P(10)))
        {
            if (Score >= 0) G.Glow(g, path, sc, .9f, 3);
            using var b = G.VGrad(chip, Alpha(sc, 34), Alpha(sc, 8)); g.FillPath(b, path);
            using var p = new Pen(Alpha(sc, 200), P(1.3f)); g.DrawPath(p, path);
        }
        int rs = P(30);
        var ring = new Rectangle(chip.X + P(12), chip.Y + (ch - rs) / 2, rs, rs);
        using (var rp = new Pen(Card3, P(4))) g.DrawEllipse(rp, ring);
        if (Score > 0) using (var rp2 = new Pen(sc, P(4)) { StartCap = LineCap.Round, EndCap = LineCap.Round }) g.DrawArc(rp2, ring, -90, 360f * Score / 100);
        int tx = ring.Right + P(12);
        G.Text(g, L.T("SKOR"), FTiny, Muted, new Rectangle(tx, chip.Y + P(8), chip.Right - tx - P(8), P(14)), TextFormatFlags.Left);
        G.Text(g, Score < 0 ? "--" : Score.ToString(), FTitle, sc, new Rectangle(tx - P(2), chip.Y + P(20), chip.Right - tx - P(8), P(28)), TextFormatFlags.Left | TextFormatFlags.VerticalCenter);

        // Donanım bilgisi (sağa yaslı, ikonlu)
        int hr = chip.Left - P(22);
        if (hr - leftEnd > P(120))
        {
            var w1 = Math.Min(G.Measure(Hw1, FSmallBold).Width, hr - leftEnd - P(26));
            G.Text(g, Hw1, FSmallBold, Fg, new Rectangle(hr - w1, P(18), w1, P(20)), TextFormatFlags.Right | TextFormatFlags.EndEllipsis);
            G.Icon(g, Theme.Ico.Chip, FIconSmall, Yellow, new Rectangle(hr - w1 - P(24), P(18), P(18), P(20)));
            var w2 = Math.Min(G.Measure(Hw2, FSmall).Width, hr - leftEnd - P(26));
            G.Text(g, Hw2, FSmall, Muted, new Rectangle(hr - w2, P(42), w2, P(20)), TextFormatFlags.Right | TextFormatFlags.EndEllipsis);
            if (!string.IsNullOrEmpty(Hw2)) G.Icon(g, Theme.Ico.Gpu, FIconSmall, Muted, new Rectangle(hr - w2 - P(24), P(42), P(18), P(20)));
        }
    }

    static GraphicsPath Hex(RectangleF r)
    {
        var p = new GraphicsPath();
        float cx = r.X + r.Width / 2, cy = r.Y + r.Height / 2, rad = r.Width / 2;
        var pts = new PointF[6];
        for (int i = 0; i < 6; i++) { double a = Math.PI / 180 * (60 * i - 90); pts[i] = new PointF(cx + rad * (float)Math.Cos(a), cy + rad * (float)Math.Sin(a)); }
        p.AddPolygon(pts);
        return p;
    }
}

public class LogTitle : HControl
{
    readonly DateTime start = DateTime.Now;
    readonly System.Windows.Forms.Timer t = new() { Interval = 1000 };
    bool blink;
    public LogTitle() { Height = P(30); t.Tick += (_, _) => { blink = !blink; Invalidate(); }; t.Start(); }
    protected override void Dispose(bool d) { if (d) t.Dispose(); base.Dispose(d); }
    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics; G.Hq(g);
        var dot = new Rectangle(P(14), (Height - P(8)) / 2, P(8), P(8));
        if (blink) using (var h = new SolidBrush(Alpha(Red, 50))) g.FillEllipse(h, Rectangle.Inflate(dot, P(4), P(4)));
        using (var b = new SolidBrush(blink ? Red : Alpha(Red, 110))) g.FillEllipse(b, dot);
        G.Text(g, L.T("CANLI KAYIT"), FTiny, Fg, new Rectangle(P(30), 0, P(200), Height));
        var el = DateTime.Now - start;
        G.Text(g, $"REC {(int)el.TotalHours:00}:{el.Minutes:00}:{el.Seconds:00}", FTiny, Cyan, new Rectangle(0, 0, Width - P(14), Height), TextFormatFlags.Right | TextFormatFlags.VerticalCenter);
        using var lb = new LinearGradientBrush(new Rectangle(P(14), Height - 1, Math.Max(2, Width - P(28)), 1), Alpha(Cyan, 60), Alpha(Cyan, 0), 0f);
        g.FillRectangle(lb, P(14), Height - 1, Width - P(28), 1);
    }
}

public class StatusStrip2 : HControl
{
    string busy;
    int dots;
    readonly System.Windows.Forms.Timer t = new() { Interval = 350 };
    public string Busy { get => busy; set { busy = value; if (value != null) t.Start(); else t.Stop(); Invalidate(); } }
    public StatusStrip2() { Height = P(30); t.Tick += (_, _) => { dots = (dots + 1) % 4; Invalidate(); }; }
    protected override void Dispose(bool d) { if (d) t.Dispose(); base.Dispose(d); }
    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics; G.Hq(g);
        g.Clear(Card);
        using (var p = new Pen(LineSoft)) g.DrawLine(p, 0, 0, Width, 0);
        G.Icon(g, Theme.Ico.Shield, FIconSmall, Alpha(Cyan, 200), new Rectangle(P(14), 0, P(16), Height));
        G.Text(g, (Settings.S.AutoUpdate && Updater.Configured ? L.F("Sıfır veri toplama · Yalnızca güncelleme kontrolü · Her değişiklik yedeklenir ({0} kayıt)", Backup.Entries.Count) : L.F("Sıfır veri toplama · İnternete bağlanmaz · Her değişiklik yedeklenir ({0} kayıt)", Backup.Entries.Count)),
            FSmall, Muted, new Rectangle(P(38), 0, Width / 2 + P(120), Height));
        var label = busy != null ? busy + new string('.', dots) : L.T("Hazır");
        var col = busy != null ? Amber : Cyan;
        var ls = G.Measure(label, FSmallBold);
        var pill = new Rectangle(Width - ls.Width - P(46), (Height - P(20)) / 2, ls.Width + P(32), P(20));
        using (var path = G.Round(pill, pill.Height / 2f))
        {
            using var b = new SolidBrush(Alpha(col, 22)); g.FillPath(b, path);
            using var pp = new Pen(Alpha(col, 110)); g.DrawPath(pp, path);
        }
        using (var db = new SolidBrush(col)) g.FillEllipse(db, pill.X + P(9), pill.Y + (pill.Height - P(6)) / 2, P(6), P(6));
        G.Text(g, label, FSmallBold, col, new Rectangle(pill.X + P(20), pill.Y, pill.Width - P(22), pill.Height), TextFormatFlags.Left | TextFormatFlags.VerticalCenter);
    }
}

public class MainForm : Form
{
    public static MainForm I;
    public const string Designer = "Eren Ağalar";
    /// <summary>Komut satırı: --page N (1-10) veya bir .upobackup dosyası.</summary>
    public static string[] StartArgs = Array.Empty<string>();
    public static readonly string AppVersion = Updater.CurrentVersion;
    public bool Busy { get; private set; }
    public event Action BusyChanged;
    string busyLabel;

    readonly HeaderBar header = new();
    readonly StatusStrip2 status = new();
    readonly RichTextBox log = new();
    readonly Panel body = new();
    readonly List<NavItem> navs = new();
    readonly PageBase[] pages;
    PageBase current;

    public MainForm()
    {
        I = this;
        Text = "UPO · Ultimate Performance Optimizer";
        AutoScaleMode = AutoScaleMode.None;
        BackColor = Bg; ForeColor = Fg; Font = FBody;
        StartPosition = FormStartPosition.CenterScreen;
        var wa = Screen.PrimaryScreen?.WorkingArea ?? new Rectangle(0, 0, 1920, 1040);
        Size = new Size(Math.Min(P(1260), wa.Width), Math.Min(P(840), wa.Height));
        MinimumSize = new Size(Math.Min(P(1000), wa.Width), Math.Min(P(660), wa.Height));
        if (P(1260) > wa.Width || P(840) > wa.Height) WindowState = FormWindowState.Maximized;
        try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }

        pages = new PageBase[]
        {
            new ScanPage(), new OptimizePage(), new StartupPage(), new CleanPage(),
            new RepairPage(), new ComparePage(), new VbsPage(), new RestorePage(), new HardwarePage(), new SettingsPage(),
        };
        string[] names = { L.T("Sistem Taraması"), L.T("Tek Tık Optimizasyon"), L.T("Başlangıç Uygulamaları"), L.T("Temizlik Merkezi"),
                           L.T("Windows Onarımı"), L.T("Önce / Sonra"), L.T("Bellek Bütünlüğü (VBS)"), L.T("Tümünü Geri Al"), L.T("Donanım Testi"), L.T("Ayarlar") };

        string[] icons = { Theme.Ico.Scan, Theme.Ico.Bolt, Theme.Ico.Power, Theme.Ico.Broom, Theme.Ico.Repair, Theme.Ico.Compare,
                           Theme.Ico.Shield, Theme.Ico.Undo, Theme.Ico.Chip, Theme.Ico.Settings };

        // Kenar çubuğu
        var side = new Panel { BackColor = Card, Width = P(250), Padding = new Padding(0, P(14), 0, P(10)) };
        var sideFoot = new TextBlock(L.T("Tüm işlemler yalnızca bu bilgisayarda yapılır. Hiçbir veri toplanmaz veya gönderilmez."), FSmall);
        var navHost = new Panel { BackColor = Card };
        for (int i = 0; i < pages.Length; i++)
        {
            var n = new NavItem((i + 1).ToString("00"), names[i], icons[i]);
            int idx = i;
            n.Click += (_, _) => Show(idx);
            navs.Add(n);
        }
        for (int i = navs.Count - 1; i >= 0; i--) { navs[i].Dock = DockStyle.Top; navHost.Controls.Add(navs[i]); }
        sideFoot.Margin = Padding.Empty;
        var footWrap = new Panel { BackColor = Card, Height = P(70), Padding = new Padding(P(18), P(8), P(14), 0) };
        footWrap.Controls.Add(sideFoot); sideFoot.Dock = DockStyle.Fill;
        PageBase.Compose(side, navHost, (footWrap, DockStyle.Bottom));
        // Ekran kısaysa alttaki açıklama menü öğelerinin üstüne binmesin.
        side.Resize += (_, _) => footWrap.Visible = side.ClientSize.Height - footWrap.Height >= navs.Count * navs[0].Height + side.Padding.Vertical + P(8);

        // Canlı kayıt
        logWrap = new Panel { BackColor = Card, Height = P(150), Padding = new Padding(P(14), 0, P(6), P(6)) };
        log.BackColor = Color.FromArgb(8, 10, 14); log.ForeColor = Cyan; log.BorderStyle = BorderStyle.None; log.ReadOnly = true;
        log.Font = FMono; log.DetectUrls = false; log.ScrollBars = RichTextBoxScrollBars.Vertical; log.HideSelection = false;
        var logTitle = new LogTitle();
        var logInner = new Panel { BackColor = log.BackColor, Padding = new Padding(P(10), P(6), P(4), P(4)) };
        logInner.Controls.Add(log); log.Dock = DockStyle.Fill;
        PageBase.Compose(logWrap, logInner, (logTitle, DockStyle.Top));

        body.BackColor = Bg;
        sep = new Panel { BackColor = Line, Height = 1 };
        PageBase.Compose(this, body, (header, DockStyle.Top), (status, DockStyle.Bottom), (logWrap, DockStyle.Bottom), (sep, DockStyle.Bottom), (side, DockStyle.Left));

        Log.Line += OnLog;
        SetLogVisible(Settings.S.ShowLog);
        Show(0);
    }

    protected override void OnHandleCreated(EventArgs e) { base.OnHandleCreated(e); Native.DarkTitleBar(Handle); Native.DarkScroll(log.Handle); }

    // ───── Sistem tepsisi ─────
    Tray tray;
    bool exiting;
    public Tray TrayIcon => tray;

    /// <summary>Tepsi menüsünden "Çıkış": tepsiye küçültme ayarını yok sayıp uygulamayı kapatır.</summary>
    public void ExitFromTray() { exiting = true; Close(); }

    /// <summary>Program kapanırken (güncelleme, yeniden açma) tepside "hayalet" simge kalmasın.</summary>
    public void DisposeTray() { try { tray?.Dispose(); } catch { } tray = null; }

    /// <summary>İkinci kez açılmaya çalışılınca mevcut pencereyi öne getirir.</summary>
    public void BringUp() { if (tray != null) tray.ShowWindow(); else { Show(); if (WindowState == FormWindowState.Minimized) WindowState = FormWindowState.Normal; Activate(); } }

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        if (tray != null && WindowState == FormWindowState.Minimized && Settings.S.TrayOnMinimize && Visible)
        {
            Hide();
            tray.OnHidden();
        }
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        if (!exiting && tray != null && e.CloseReason == CloseReason.UserClosing && Settings.S.TrayOnClose)
        {
            e.Cancel = true;
            Hide();
            tray.OnHidden();
            return;
        }
        base.OnFormClosing(e);
    }

    protected override void OnFormClosed(FormClosedEventArgs e) { DisposeTray(); base.OnFormClosed(e); }

    protected override async void OnShown(EventArgs e)
    {
        base.OnShown(e);
        try { tray = new Tray(this); AppState.Scanned += r => tray?.UpdateScore(r); }
        catch (Exception ex) { Diag.Write("Tray", ex); }
        Log.W(L.F("UPO · Ultimate Performance Optimizer v{0} başlatıldı.", AppVersion));
        // Güncellemeden sonraki ilk açılışta haber ver.
        if (State.Data.LastVersion != AppVersion)
        {
            if (State.Data.LastVersion != null && UpdateManifest.IsNewer(AppVersion, State.Data.LastVersion))
                Log.Ok(L.F("[OK] UPO v{0} sürümüne güncellendi (önceki: v{1}).", AppVersion, State.Data.LastVersion));
            State.Data.LastVersion = AppVersion; State.Save();
        }
        Log.Dim(L.F("Yedek klasörü: {0}", Paths.Data));
        if (Backup.Entries.Count > 0) Log.Dim(L.F("Önceki oturumlardan {0} yedek kaydı var (Modül 08 ile geri alınabilir).", Backup.Entries.Count));
        AppState.Scanned += r => { header.Score = r.Score; header.Invalidate(); status.Invalidate(); };
        await RunBusy(L.T("Donanım okunuyor"), async () =>
        {
            AppState.Sys = await Task.Run(SysInfo.Load);
            var s = AppState.Sys;
            header.Hw1 = $"{s.Cpu}  |  {s.Gpu}";
            header.Hw2 = $"{s.Os}  ·  {s.RamText}";
            header.Invalidate();
            Log.Dim($"{s.Cpu} | {s.Gpu} | {s.RamText} | {s.Os}");
        });
        if (Settings.S.AutoScan) await RunBusy(L.T("Sistem taranıyor"), AppState.Scan);
        else Log.Dim(L.T("Açılışta otomatik tarama kapalı (Ayarlar). Taramak için Modül 01."));
        await CheckResets();

        // Komut satırı: kaldırıcı "--page 8" ile açar; .upobackup dosyasına çift tıklanınca dosya yolu gelir.
        int pi = Array.IndexOf(StartArgs, "--page");
        if (pi >= 0 && pi + 1 < StartArgs.Length && int.TryParse(StartArgs[pi + 1], out var page) && page >= 1 && page <= pages.Length) Show(page - 1);
        var file = StartArgs.FirstOrDefault(a => a.EndsWith(".upobackup", StringComparison.OrdinalIgnoreCase) && File.Exists(a));
        if (Settings.S.AutoUpdate) _ = CheckForUpdates(false);
        if (file != null && pages.OfType<SettingsPage>().FirstOrDefault() is SettingsPage sp)
        {
            Show(Array.IndexOf(pages, sp));
            sp.ImportFile(file);
        }
    }

    void OnLog(string s, LogKind k)
    {
        if (!IsHandleCreated || IsDisposed) return;
        if (InvokeRequired) { BeginInvoke(() => OnLog(s, k)); return; }
        if (log.TextLength > 300_000) { log.Select(0, 150_000); log.SelectedText = ""; }
        log.SelectionStart = log.TextLength;
        log.SelectionLength = 0;
        log.SelectionColor = Muted;
        log.AppendText($"[{DateTime.Now:HH:mm:ss}] ");
        log.SelectionColor = k switch { LogKind.Ok => Cyan, LogKind.Warn => Amber, LogKind.Error => Red, LogKind.Dim => Muted, _ => Fg };
        log.AppendText(s + "\n");
        log.ScrollToCaret();
        status.Invalidate();
    }

    public void Show(int idx)
    {
        for (int i = 0; i < navs.Count; i++) navs[i].Selected = i == idx;
        var p = pages[idx];
        if (current == p) return;
        body.SuspendLayout();
        if (current != null) body.Controls.Remove(current);
        current = p;
        p.Dock = DockStyle.Fill;
        body.Controls.Add(p);
        body.ResumeLayout();
        p.OnShow();
    }

    public async Task<bool> RunBusy(string label, Func<Task> work)
    {
        if (Busy)
        {
            HudMessageBox.Show(this, L.F("Şu anda başka bir işlem sürüyor: {0}.\nLütfen bitmesini bekleyin.", busyLabel), "UPO", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return false;
        }
        Busy = true; busyLabel = label; status.Busy = label; BusyChanged?.Invoke();
        try { await work(); return true; }
        catch (OperationCanceledException) { Log.Warn(L.T("İşlem durduruldu.")); return false; }
        catch (Exception ex)
        {
            Diag.Write($"RunBusy \"{label}\"\n{ex}");
            Log.Err(L.T("Hata: ") + ex.Message);
            HudMessageBox.Show(this, ex.Message, "UPO · Hata", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return false;
        }
        finally { Busy = false; busyLabel = null; status.Busy = null; BusyChanged?.Invoke(); }
    }

    /// <summary>
    /// Açılışta: UPO'nun uyguladığı ayarlardan sıfırlanan var mı (çoğunlukla büyük Windows güncellemelerinden sonra)?
    /// Varsa listeyi gösterip tekrar uygulamayı önerir. Reddedilen liste, değişmedikçe tekrar sorulmaz.
    /// </summary>
    async Task CheckResets()
    {
        try
        {
            var build = ResetCheck.WindowsBuild();
            var prevBuild = State.Data.LastWinBuild;
            bool updated = prevBuild != null && prevBuild != build;
            if (prevBuild != build) { State.Data.LastWinBuild = build; State.Save(); }
            if (updated) Log.Dim(L.F("Windows güncellenmiş: {0} → {1}", prevBuild, build));
            if (Backup.Entries.Count == 0) { State.Data.AppliedTweaks = new(); State.Save(); return; }

            var list = await Task.Run(ResetCheck.Find);
            if (list.Count == 0) { await Task.Run(() => ResetCheck.Remember()); return; }
            var sig = ResetCheck.Signature(list, build);
            Log.Warn(L.F("[!] UPO'nun uyguladığı {0} ayar sıfırlanmış: {1}", list.Count, string.Join(", ", list.Select(t => t.Title))));
            // Reddedilen ayarlar listede tutulur: Windows sürümü değişip yine sıfırlanmış görünürlerse tekrar sorulur.
            var keep = list.Select(t => t.Id).ToList();
            if (State.Data.ResetDismissed == sig) { Log.Dim(L.T("Bu liste daha önce reddedildi; tekrar uygulamak için Modül 02.")); await Task.Run(() => ResetCheck.Remember(keep)); return; }

            var names = string.Join("\n", list.Take(12).Select(t => "• " + t.Title)) + (list.Count > 12 ? L.F("\n… ve {0} ayar daha", list.Count - 12) : "");
            var msg = updated
                ? L.F("Windows güncellendi ({0} → {1}). Bu güncelleme UPO'nun uyguladığı {2} ayarı sıfırlamış:\n\n{3}\n\nTekrar uygulansın mı?", prevBuild, build, list.Count, names)
                : L.F("UPO'nun daha önce uyguladığı {0} ayar artık uygulanmış görünmüyor (Windows güncellemesi, başka bir program veya elle değiştirilmiş olabilir):\n\n{1}\n\nTekrar uygulansın mı?", list.Count, names);
            if (!Confirm(msg, L.T("Sıfırlanan ayarlar")))
            {
                State.Data.ResetDismissed = sig; State.Save();
                await Task.Run(() => ResetCheck.Remember(keep));
                Log.Dim(L.T("Sıfırlanan ayarlar uygulanmadı. Liste değişmedikçe tekrar sorulmayacak."));
                return;
            }
            await RunBusy(L.T("Sıfırlanan ayarlar uygulanıyor"), async () =>
            {
                var prof = ResetCheck.ProfileFor();
                int ok = 0; bool restart = false;
                foreach (var t in list)
                {
                    try
                    {
                        await Task.Run(() => t.Apply(prof));
                        Log.Ok("  [OK] " + t.Title);
                        ok++; restart |= t.NeedsRestart;
                    }
                    catch (Exception ex) { Log.Err($"  [X] {t.Title}: {ex.Message}"); }
                }
                Log.Ok(L.F("[OK] {0}/{1} ayar yeniden uygulandı.", ok, list.Count));
                State.Data.ResetDismissed = null; State.Save();
                await Task.Run(() => ResetCheck.Remember());
                await AppState.Scan();
                if (restart) AskRestart(L.T("Bazı ayarların (ör. GPU zamanlaması) tam olarak geçerli olması için yeniden başlatma gerekiyor."));
            });
        }
        catch (Exception ex) { Diag.Write("CheckResets\n" + ex); }
    }

    public bool Confirm(string msg, string title = null, bool warn = false) =>
        HudMessageBox.Show(this, msg, "UPO · " + (title ?? L.T("Onay")), MessageBoxButtons.YesNo, warn ? MessageBoxIcon.Warning : MessageBoxIcon.Question) == DialogResult.Yes;

    bool updateDialogOpen;

    /// <summary>Güncelleme kontrolü. manual=false ise sessizdir (hata ve "güncel" mesajı göstermez).</summary>
    public async Task CheckForUpdates(bool manual)
    {
        if (!Updater.Configured)
        {
            if (manual) HudMessageBox.Show(this, L.T("Güncelleme sunucusu henüz ayarlanmamış."), "UPO", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }
        try
        {
            if (manual) Log.W(L.T("Güncellemeler kontrol ediliyor…"));
            var m = await Updater.Check();
            Settings.S.LastUpdateCheck = DateTime.Now; Settings.Save();
            if (m == null)
            {
                if (manual) { Log.Ok(L.F("[OK] UPO güncel (v{0}).", Updater.CurrentVersion)); HudMessageBox.Show(this, L.F("UPO güncel (v{0}).", Updater.CurrentVersion), "UPO"); }
                return;
            }
            Log.Ok(L.F("[OK] Yeni sürüm bulundu: v{0}", m.Version));
            if (!manual && m.Version == Settings.S.SkipVersion) { Log.Dim(L.F("v{0} atlanacak sürüm olarak işaretli.", m.Version)); return; }
            // Bir işlem sürüyorsa bitmesini bekle, sonra göster.
            while (Busy && !manual) await Task.Delay(2000);
            if (updateDialogOpen) return;
            updateDialogOpen = true;
            try { using var d = new UpdateDialog(m); d.ShowDialog(this); }
            finally { updateDialogOpen = false; }
        }
        catch (Exception ex)
        {
            Log.Dim(L.T("Güncelleme kontrolü yapılamadı: ") + ex.Message);
            if (manual) HudMessageBox.Show(this, L.T("Güncelleme kontrolü yapılamadı: ") + ex.Message, "UPO", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    Panel logWrap, sep;
    public void SetLogVisible(bool on) { logWrap.Visible = on; sep.Visible = on; }

    public void AskRestart(string why)
    {
        if (Settings.S.Restart == "never")
        {
            Log.Warn("[!] " + why + L.T(" Uygun olduğunuzda bilgisayarı yeniden başlatın."));
            return;
        }
        // Varsayılan seçenek "Hayır": başka bir yerde yazarken basılan Enter bilgisayarı yeniden başlatmasın.
        if (HudMessageBox.Show(this, why + L.T("\n\nBilgisayar şimdi yeniden başlatılsın mı? (Açık işlerinizi kaydedin.)\n\nDaha sonra kendiniz de yeniden başlatabilirsiniz."),
                L.T("UPO · Yeniden başlatma"), MessageBoxButtons.YesNo, MessageBoxIcon.Information, MessageBoxDefaultButton.Button2) != DialogResult.Yes)
        {
            Log.Dim(L.T("Yeniden başlatma ertelendi. Uygun olduğunuzda bilgisayarı yeniden başlatın."));
            return;
        }
        ProcRunner.Capture("shutdown.exe", "/r /t 60 /c \"UPO: 60 saniye icinde yeniden baslatilacak. Iptal etmek icin uygulamadaki Iptal dugmesine basin.\"");
        Log.Warn(L.T("[!] Bilgisayar 60 saniye içinde yeniden başlatılacak."));
        // Son bir şans: varsayılan seçenek "İptal" olduğundan yanlışlıkla basılan Enter yeniden başlatmayı durdurur.
        if (HudMessageBox.Show(this, L.T("Bilgisayar 60 saniye içinde yeniden başlatılacak.\n\nİşlerinizi kaydettiyseniz Tamam'a basın.\nVazgeçmek için İptal'e basın."),
                L.T("UPO · Yeniden başlatma"), MessageBoxButtons.OKCancel, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) != DialogResult.OK)
        {
            ProcRunner.Capture("shutdown.exe", "/a");
            Log.Ok(L.T("[OK] Yeniden başlatma iptal edildi."));
        }
    }
}

/// <summary>"EVET" yazarak onaylama penceresi (riskli işlemler için).</summary>
public class TypeConfirm : Form
{
    public TypeConfirm(string title, string message)
    {
        Text = "UPO · " + title;
        AutoScaleMode = AutoScaleMode.None;
        FormBorderStyle = FormBorderStyle.FixedDialog; MaximizeBox = MinimizeBox = false; ShowInTaskbar = false;
        StartPosition = FormStartPosition.CenterParent; BackColor = Card; ForeColor = Fg; Font = FBody;
        ClientSize = new Size(P(520), P(300));
        var msg = new TextBlock(message, FBody, Fg);
        var hint = new TextBlock(L.T("Devam etmek için aşağıya EVET yazın:"), FSmallBold, Yellow);
        var tb = new TextBox { BackColor = Bg, ForeColor = Fg, BorderStyle = BorderStyle.FixedSingle, Font = FHead, CharacterCasing = CharacterCasing.Upper };
        var ok = new HudButton(L.T("ONAYLA")) { Enabled = false };
        var cancel = new HudButton(L.T("VAZGEÇ"), false);
        tb.TextChanged += (_, _) => ok.Enabled = tb.Text.Trim() == L.T("EVET");
        ok.Click += (_, _) => { DialogResult = DialogResult.OK; Close(); };
        cancel.Click += (_, _) => { DialogResult = DialogResult.Cancel; Close(); };
        var row = new FlowLayoutPanel { Height = P(46), BackColor = Card, FlowDirection = FlowDirection.RightToLeft, WrapContents = false };
        row.Controls.Add(cancel); row.Controls.Add(ok);
        Padding = new Padding(P(20));
        PageBase.Compose(this, null, (msg, DockStyle.Top), (PageBase.Gap(12), DockStyle.Top), (hint, DockStyle.Top), (PageBase.Gap(6), DockStyle.Top), (tb, DockStyle.Top), (row, DockStyle.Bottom));
        AcceptButton = null;
        tb.KeyDown += (_, e) => { if (e.KeyCode == Keys.Enter && ok.Enabled) { DialogResult = DialogResult.OK; Close(); } };
    }
    protected override void OnHandleCreated(EventArgs e) { base.OnHandleCreated(e); Native.DarkTitleBar(Handle); }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        var g = e.Graphics; G.Hq(g);
        using var lb = new LinearGradientBrush(new Rectangle(0, 0, Width, P(3)), Red, Alpha(Red, 0), 0f);
        g.FillRectangle(lb, 0, 0, Width, P(3));
    }
}
