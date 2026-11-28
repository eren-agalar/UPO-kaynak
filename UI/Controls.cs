namespace FpsAtolyesi.UI;

/// <summary>Elle çizilen tüm bileşenlerin tabanı. Üzerine gelince yumuşak (≈150 ms) geçiş animasyonu sağlar.</summary>
public class HControl : Control
{
    System.Windows.Forms.Timer anim;
    /// <summary>0 → 1 arası, fare üzerindeyken 1'e doğru yumuşakça artar.</summary>
    protected float HoverT;
    protected bool Hovered;

    public HControl()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                 ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
        BackColor = Color.Transparent;
        ForeColor = Fg;
    }

    protected void SetHover(bool on)
    {
        Hovered = on;
        if (anim == null)
        {
            anim = new System.Windows.Forms.Timer { Interval = 15 };
            anim.Tick += (_, _) =>
            {
                float target = Hovered ? 1 : 0;
                HoverT += (target - HoverT) * 0.28f;
                if (Math.Abs(target - HoverT) < 0.02f) { HoverT = target; anim.Stop(); }
                Invalidate();
            };
        }
        anim.Start();
    }

    protected override void Dispose(bool disposing) { if (disposing) anim?.Dispose(); base.Dispose(disposing); }
}

// ───────────────────────────── Buton ─────────────────────────────
public class HudButton : HControl
{
    public bool Primary { get; set; }
    /// <summary>İsteğe bağlı ikon (Theme.Ico).</summary>
    public string Icon;
    bool down;

    public HudButton(string text, bool primary = true, string icon = null)
    {
        Text = text; Primary = primary; Icon = icon; Font = FBold; Cursor = Cursors.Hand;
        Height = P(38); Margin = new Padding(0, 0, P(10), 0);
        TabStop = true;
        AccessibleRole = AccessibleRole.PushButton;
        FitWidth();
    }

    public void FitWidth() => Width = G.Measure(Text, Font).Width + P(Icon != null ? 62 : 44);

    protected override void OnMouseEnter(EventArgs e) { SetHover(true); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { down = false; SetHover(false); base.OnMouseLeave(e); }
    protected override void OnMouseDown(MouseEventArgs e) { down = true; Invalidate(); base.OnMouseDown(e); }
    protected override void OnMouseUp(MouseEventArgs e) { down = false; Invalidate(); base.OnMouseUp(e); }
    protected override void OnEnabledChanged(EventArgs e) { Invalidate(); base.OnEnabledChanged(e); }
    protected override void OnTextChanged(EventArgs e) { AccessibleName = Text; Invalidate(); base.OnTextChanged(e); }
    protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
    protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }
    protected override bool IsInputKey(Keys k) => k is Keys.Enter or Keys.Space || base.IsInputKey(k);
    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (Enabled && e.KeyCode is Keys.Enter or Keys.Space) { e.Handled = true; OnClick(EventArgs.Empty); }
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics; G.Hq(g);
        var r = new Rectangle(0, 0, Width - 1, Height - 1);
        int cut = P(9);
        using var path = G.Cut(r, cut);
        Color fg;
        if (!Enabled)
        {
            using var b = new SolidBrush(Card2); g.FillPath(b, path);
            using var p = new Pen(LineSoft, P(1.2f)); g.DrawPath(p, path);
            fg = Muted;
        }
        else if (Primary)
        {
            var top = Mix(Yellow, Color.White, .22f + .12f * HoverT);
            var bottom = down ? Mix(Yellow, Ink, .22f) : Mix(Yellow, Ink, .06f);
            using (var b = G.VGrad(r, top, bottom)) g.FillPath(b, path);
            if (HoverT > 0.01f) G.Glow(g, path, Yellow, 1.6f * HoverT);
            // Üst kenarda ince parlak çizgi (cam etkisi)
            using (var hl = new Pen(Alpha(Color.White, 90), 1)) g.DrawLine(hl, P(2), 1, r.Right - cut - 1, 1);
            fg = Ink;
        }
        else
        {
            using (var b = new SolidBrush(Alpha(Yellow, (int)(10 + 26 * HoverT + (down ? 20 : 0))))) g.FillPath(b, path);
            using (var p = new Pen(Mix(Alpha(Yellow, 255), Mix(Yellow, Color.White, .3f), HoverT), P(1.2f))) g.DrawPath(p, path);
            fg = Mix(Yellow, Color.White, .25f * HoverT);
        }

        var tr = ClientRectangle;
        if (Icon != null)
        {
            var ts = G.Measure(Text, Font);
            int iw = P(18), gap = P(8), total = iw + gap + ts.Width;
            int x0 = (Width - total) / 2;
            G.Icon(g, Icon, FIconSmall, fg, new Rectangle(x0, 0, iw, Height));
            tr = new Rectangle(x0 + iw + gap, 0, ts.Width + P(2), Height);
            G.Text(g, Text, Font, fg, tr, TextFormatFlags.Left | TextFormatFlags.VerticalCenter);
        }
        else G.Text(g, Text, Font, fg, tr, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        if (Focused && ShowFocusCues) G.Focus(g, r);
    }
}

// ───────────────────────────── HUD kartı ─────────────────────────────
public class HudPanel : Panel
{
    public Color Border = Line;
    public Color Accent = Yellow;

    public HudPanel()
    {
        DoubleBuffered = true; ResizeRedraw = true;
        BackColor = Card; Padding = new Padding(P(16));
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        var g = e.Graphics; G.Hq(g);
        var r = new Rectangle(0, 0, Width - 1, Height - 1);
        int c = P(12);
        using (var path = G.Cut(r, c)) using (var p = new Pen(Border == Line ? LineSoft : Border, 1)) g.DrawPath(p, path);
        // Üst kenarda vurgu renginden saydama giden ince ışık çizgisi
        int lw = Math.Min(Width / 2, P(260));
        if (lw > 4)
            using (var lb = new LinearGradientBrush(new Rectangle(1, 0, lw, 2), Alpha(Accent, 150), Alpha(Accent, 0), 0f))
                g.FillRectangle(lb, 1, 0, lw, 1);
        // Köşe parantezleri
        using var a = new Pen(Accent, P(2)) { StartCap = LineCap.Square, EndCap = LineCap.Square };
        int l = P(18);
        g.DrawLine(a, 1, 1, l, 1); g.DrawLine(a, 1, 1, 1, l);
        g.DrawLine(a, r.Right - 1, r.Bottom - 1, r.Right - l, r.Bottom - 1); g.DrawLine(a, r.Right - 1, r.Bottom - 1, r.Right - 1, r.Bottom - l);
        // Kesik köşede küçük çentik
        using var n = new Pen(Alpha(Accent, 120), P(1.5f));
        g.DrawLine(n, r.Right - c + P(3), P(3), r.Right - P(3), c - P(3));
    }

    protected override void OnPaintBackground(PaintEventArgs e)
    {
        e.Graphics.Clear(Parent?.BackColor ?? Bg);
        G.Hq(e.Graphics);
        using var path = G.Cut(new Rectangle(0, 0, Width - 1, Height - 1), P(12));
        using var b = new SolidBrush(BackColor);
        e.Graphics.FillPath(b, path);
    }
}

// ───────────────────────────── Kaydırılabilir liste ─────────────────────────────
public class ListPanel : Panel
{
    public ListPanel() { AutoScroll = true; BackColor = Card; DoubleBuffered = true; }
    protected override void OnHandleCreated(EventArgs e) { base.OnHandleCreated(e); Native.DarkScroll(Handle); }

    public void SetRows(IList<Control> rows)
    {
        SuspendLayout();
        var old = Controls.Cast<Control>().ToList();
        Controls.Clear();
        foreach (var c in old) c.Dispose();
        for (int i = rows.Count - 1; i >= 0; i--) { rows[i].Dock = DockStyle.Top; Controls.Add(rows[i]); }
        ResumeLayout();
        AutoScrollPosition = Point.Empty;
    }
}

// ───────────────────────────── Liste satırı ─────────────────────────────
public enum RowStatus { None, Ok, Warn, Bad, Info }
public enum RowMode { Plain, Check, Switch }

public class RowItem : HControl
{
    string title, sub, tag;
    Color tagColor = Muted;
    RowStatus status;
    bool isChecked;

    public RowMode Mode;
    public bool IsHeader;
    public object Data;
    public event EventHandler Toggled;

    public string Title { get => title; set { title = value; AccessibleName = value; Invalidate(); } }
    public string Sub { get => sub; set { sub = value; Invalidate(); } }
    public string Tag2 { get => tag; set { tag = value; Invalidate(); } }
    public Color TagColor { get => tagColor; set { tagColor = value; Invalidate(); } }
    public RowStatus Status { get => status; set { status = value; Invalidate(); } }
    public bool Checked { get => isChecked; set { isChecked = value; Invalidate(); } }

    public void SetTag(string t, Color c) { tag = t; tagColor = c; Invalidate(); }

    public RowItem(string title, string sub = null, RowMode mode = RowMode.Plain)
    {
        this.title = title; this.sub = sub; Mode = mode;
        AccessibleName = title; AccessibleDescription = sub;
        Height = P(string.IsNullOrEmpty(sub) ? 42 : 58);
        if (mode != RowMode.Plain)
        {
            Cursor = Cursors.Hand; TabStop = true;
            AccessibleRole = AccessibleRole.CheckButton;
        }
        else TabStop = false;
    }

    public static RowItem Header(string text) => new(text) { IsHeader = true, Height = P(36) };

    bool Interactive => Mode != RowMode.Plain && Enabled && !IsHeader;
    protected override void OnMouseEnter(EventArgs e) { if (Interactive) SetHover(true); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { SetHover(false); base.OnMouseLeave(e); }
    protected override void OnEnabledChanged(EventArgs e) { Invalidate(); base.OnEnabledChanged(e); }
    protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
    protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }
    protected override bool IsInputKey(Keys k) => k == Keys.Space || base.IsInputKey(k);
    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.KeyCode == Keys.Space && Interactive) { e.Handled = true; Toggle(); }
    }

    protected override void OnClick(EventArgs e)
    {
        base.OnClick(e);
        if (!Interactive) return;
        Toggle();
    }

    void Toggle()
    {
        Checked = !Checked;
        Toggled?.Invoke(this, EventArgs.Empty);
    }

    static Color StatusColor(RowStatus s) => s switch { RowStatus.Ok => Cyan, RowStatus.Warn => Amber, RowStatus.Bad => Red, _ => Muted };

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics; G.Hq(g);
        g.Clear(Card);
        if (IsHeader)
        {
            int hx = P(14), hy = Height - P(13);
            using (var b = new SolidBrush(Yellow)) g.FillRectangle(b, hx, hy - P(3), P(3), P(10));
            G.Text(g, Fmt.Upper(title), FTiny, Yellow, new Rectangle(hx + P(10), 0, Width - P(38), Height - P(6)), TextFormatFlags.Left | TextFormatFlags.Bottom);
            return;
        }
        // Üzerine gelince: soldan sağa sönen vurgu bandı ve solda ince çizgi
        if (HoverT > 0.01f)
        {
            var hr = new Rectangle(P(4), P(2), Width - P(8), Height - P(4));
            using (var hb = new LinearGradientBrush(hr, Alpha(Card3, (int)(255 * HoverT)), Alpha(Card2, (int)(200 * HoverT)), 0f)) g.FillRectangle(hb, hr);
            using var lb = new SolidBrush(Alpha(Yellow, (int)(220 * HoverT)));
            g.FillRectangle(lb, P(4), P(8), P(2), Height - P(16));
        }
        using (var lp = new Pen(LineSoft)) g.DrawLine(lp, P(14), Height - 1, Width - P(14), Height - 1);

        int x = P(16);
        var dim = !Enabled;
        if (Mode == RowMode.Check)
        {
            int s = P(18);
            var br = new RectangleF(x, (Height - s) / 2f, s, s);
            using var path = G.Round(br, P(4));
            if (isChecked && !dim)
            {
                using (var b = G.VGrad(Rectangle.Round(br), Mix(Yellow, Color.White, .2f), Yellow)) g.FillPath(b, path);
                G.Glow(g, path, Yellow, .8f, 2);
                G.Check(g, Rectangle.Round(br), Ink, P(2.2f));
            }
            else
            {
                using (var b = new SolidBrush(Card2)) g.FillPath(b, path);
                using var p = new Pen(dim ? Line : Mix(Muted, Yellow, HoverT * .6f), P(1.3f)); g.DrawPath(p, path);
                if (isChecked) G.Check(g, Rectangle.Round(br), Muted, P(2f));
            }
            x += s + P(14);
        }
        if (status != RowStatus.None)
        {
            int d = P(8);
            var c = dim ? Line : StatusColor(status);
            var dr = new Rectangle(x, (Height - d) / 2, d, d);
            if (!dim) using (var halo = new SolidBrush(Alpha(c, 45))) g.FillEllipse(halo, Rectangle.Inflate(dr, P(4), P(4)));
            using (var b = new SolidBrush(c)) g.FillEllipse(b, dr);
            x += d + P(14);
        }

        int right = Width - P(16);
        if (Mode == RowMode.Switch)
        {
            int sw = P(70), sh = P(26);
            var sr = new RectangleF(right - sw, (Height - sh) / 2f, sw, sh);
            using (var path = G.Round(sr, sh / 2f))
            {
                if (isChecked) { using var b = G.VGrad(Rectangle.Round(sr), Alpha(Cyan, 70), Alpha(Cyan, 35)); g.FillPath(b, path); G.Glow(g, path, Cyan, .7f, 2); }
                else { using var b = new SolidBrush(Card2); g.FillPath(b, path); }
                using var p = new Pen(isChecked ? Cyan : Mix(Line, Muted, HoverT), P(1.2f));
                g.DrawPath(p, path);
            }
            float k = sh - P(8);
            float kx = isChecked ? sr.Right - k - P(4) : sr.X + P(4);
            using (var kb = new SolidBrush(isChecked ? Cyan : Muted)) g.FillEllipse(kb, kx, sr.Y + P(4), k, k);
            var txtR = isChecked ? new Rectangle((int)sr.X + P(8), (int)sr.Y, sw - (int)k - P(12), sh) : new Rectangle((int)(sr.X + k + P(8)), (int)sr.Y, sw - (int)k - P(12), sh);
            G.Text(g, isChecked ? L.T("AÇIK") : L.T("KAPALI"), FTiny, isChecked ? Cyan : Muted, txtR, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            right -= sw + P(14);
        }
        if (!string.IsNullOrEmpty(tag))
        {
            var ts = G.Measure(tag, FTiny);
            int th = P(22);
            var tr = new Rectangle(right - ts.Width - P(20), (Height - th) / 2, ts.Width + P(20), th);
            var col = dim ? Muted : tagColor;
            using (var path = G.Round(tr, th / 2f))
            {
                using var b = new SolidBrush(Alpha(col, dim ? 12 : 28)); g.FillPath(b, path);
                using var p = new Pen(Alpha(col, dim ? 60 : 140)); g.DrawPath(p, path);
            }
            G.Text(g, tag, FTiny, col, tr, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            right = tr.Left - P(12);
        }

        var fg = dim ? Muted : Fg;
        if (string.IsNullOrEmpty(sub))
            G.Text(g, title, FBold, fg, new Rectangle(x, 0, right - x, Height), TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
        else
        {
            G.Text(g, title, FBold, fg, new Rectangle(x, P(10), right - x, P(20)), TextFormatFlags.Left | TextFormatFlags.Top | TextFormatFlags.EndEllipsis);
            G.Text(g, sub, FSmall, Mix(Muted, Fg, .1f), new Rectangle(x, P(32), right - x, P(18)), TextFormatFlags.Left | TextFormatFlags.Top | TextFormatFlags.EndEllipsis);
        }
        if (Focused && ShowFocusCues && Interactive) G.Focus(g, new Rectangle(P(4), 0, Width - P(8), Height));
    }
}

// ───────────────────────────── Skor ibresi ─────────────────────────────
public class Gauge : HControl
{
    float val, target = -1;
    readonly System.Windows.Forms.Timer timer = new() { Interval = 16 };
    public string Label = L.T("SİSTEM SKORU");

    public Gauge()
    {
        timer.Tick += (_, _) =>
        {
            if (target < 0) { timer.Stop(); return; }
            val += (target - val) * 0.12f;
            if (Math.Abs(target - val) < 0.3f) { val = target; timer.Stop(); }
            Invalidate();
        };
    }

    public void SetValue(int v) { if (target < 0) val = 0; target = v; timer.Start(); }
    public void Reset() { target = -1; val = 0; Invalidate(); }

    protected override void Dispose(bool disposing) { if (disposing) timer.Dispose(); base.Dispose(disposing); }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics; G.Hq(g);
        int size = Math.Min(Width, Height) - P(16);
        var r = new RectangleF((Width - size) / 2f, (Height - size) / 2f + P(6), size, size);
        float th = P(12);
        var arc = RectangleF.Inflate(r, -th, -th);
        var cx = r.X + r.Width / 2; var cy = r.Y + r.Height / 2;

        // İç zemin: merkezden dışa koyulaşan daire
        var inner = RectangleF.Inflate(arc, -th * 1.6f, -th * 1.6f);
        using (var gp = new GraphicsPath())
        {
            gp.AddEllipse(inner);
            using var pb = new PathGradientBrush(gp) { CenterColor = Card2, SurroundColors = new[] { Card } };
            g.FillPath(pb, gp);
        }
        // Dış ince halka
        using (var op = new Pen(LineSoft, 1)) g.DrawArc(op, RectangleF.Inflate(arc, th, th), 135, 270);
        using (var p = new Pen(Card2, th) { StartCap = LineCap.Round, EndCap = LineCap.Round }) g.DrawArc(p, arc, 135, 270);
        // Tikler
        for (int i = 0; i <= 50; i++)
        {
            double a = (135 + 270.0 * i / 50) * Math.PI / 180;
            float r1 = arc.Width / 2 - th, r2 = r1 - (i % 5 == 0 ? P(9) : P(4));
            bool lit = target >= 0 && i * 2 <= val;
            var tc = lit ? Alpha(ScoreColor((int)Math.Round(val)), i % 5 == 0 ? 230 : 120) : i % 5 == 0 ? Muted : Line;
            using var tp = new Pen(tc, i % 5 == 0 ? P(1.6f) : 1);
            g.DrawLine(tp, cx + (float)Math.Cos(a) * r1, cy + (float)Math.Sin(a) * r1, cx + (float)Math.Cos(a) * r2, cy + (float)Math.Sin(a) * r2);
        }
        var col = target < 0 ? Muted : ScoreColor((int)Math.Round(val));
        if (target >= 0 && val > 0.5f)
        {
            float sweep = 270 * val / 100f;
            using (var glow = new Pen(Alpha(col, 34), th * 2.4f) { StartCap = LineCap.Round, EndCap = LineCap.Round }) g.DrawArc(glow, arc, 135, sweep);
            using (var vp = new Pen(col, th) { StartCap = LineCap.Round, EndCap = LineCap.Round }) g.DrawArc(vp, arc, 135, sweep);
            using (var hp = new Pen(Alpha(Color.White, 70), th * .25f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                g.DrawArc(hp, RectangleF.Inflate(arc, -th * .22f, -th * .22f), 135, sweep);
            // Uçta parlak nokta
            double ea = (135 + sweep) * Math.PI / 180;
            float ex = cx + (float)Math.Cos(ea) * arc.Width / 2, ey = cy + (float)Math.Sin(ea) * arc.Height / 2;
            using (var hb = new SolidBrush(Alpha(Color.White, 220))) g.FillEllipse(hb, ex - th * .22f, ey - th * .22f, th * .44f, th * .44f);
        }
        var txt = target < 0 ? "--" : ((int)Math.Round(val)).ToString();
        var c = new Rectangle((int)r.X, (int)(cy - P(42)), (int)r.Width, P(64));
        G.Text(g, txt, FHuge, target < 0 ? Muted : Fg, c, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        G.Text(g, "/ 100", FSmallBold, Muted, new Rectangle((int)r.X, (int)cy + P(22), (int)r.Width, P(18)), TextFormatFlags.HorizontalCenter);
        G.Text(g, Label, FTiny, col, new Rectangle((int)r.X, (int)cy + P(42), (int)r.Width, P(16)), TextFormatFlags.HorizontalCenter);
    }
}

// ───────────────────────────── Segmentli çubuk ─────────────────────────────
public class SegBar : HControl
{
    int value = -1;
    public string Label = "";
    public Color? FixedColor;
    public string RightText;
    public int Value { get => value; set { this.value = value; Invalidate(); } }

    public SegBar() { Height = P(46); }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics; G.Hq(g);
        var col = FixedColor ?? (value < 0 ? Muted : ScoreColor(value));
        G.Text(g, Label, FTiny, Muted, new Rectangle(0, 0, Width, P(16)), TextFormatFlags.Left);
        G.Text(g, RightText ?? (value < 0 ? "--/100" : value + "/100"), FBold, Fg, new Rectangle(0, 0, Width, P(18)), TextFormatFlags.Right);
        int seg = P(7), gap = P(3), y = P(24), h = P(14);
        int n = Math.Max(1, (Width + gap) / (seg + gap));
        int on = value < 0 ? 0 : (int)Math.Round(n * value / 100.0);
        using var bOff = new SolidBrush(Card2);
        for (int i = 0; i < n; i++)
        {
            var sr = new RectangleF(i * (seg + gap), y, seg, h);
            using var path = G.Round(sr, P(1.5f));
            if (i < on)
            {
                // Soldan sağa hafifçe parlaklaşan dolgu
                var c = Mix(Mix(col, Bg, .35f), col, on <= 1 ? 1 : i / (float)(on - 1));
                using var b = new SolidBrush(c); g.FillPath(b, path);
            }
            else g.FillPath(bOff, path);
        }
        if (on > 0)
        {
            var last = new RectangleF((on - 1) * (seg + gap), y, seg, h);
            using var gp = G.Round(last, P(1.5f));
            G.Glow(g, gp, col, 1.2f, 3);
        }
    }
}

// ───────────────────────────── İlerleme satırı ─────────────────────────────
public class ProgressRow : HControl
{
    double value;
    string detail = "", title;
    public string Title { get => title; set { title = value; Invalidate(); } }
    public Color BarColor = Cyan;
    public double Value { get => value; set { this.value = Math.Clamp(value, 0, 100); Invalidate(); } }
    public string Detail { get => detail; set { detail = value; Invalidate(); } }

    public ProgressRow(string title) { this.title = title; Height = P(70); }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics; G.Hq(g);
        G.Text(g, title, FHead, Fg, new Rectangle(0, 0, Width, P(24)), TextFormatFlags.Left | TextFormatFlags.VerticalCenter);
        G.Text(g, Fmt.Pct(Math.Round(value)), FHead, BarColor, new Rectangle(0, 0, Width, P(24)), TextFormatFlags.Right | TextFormatFlags.VerticalCenter);
        var br = new RectangleF(0, P(31), Width - 1, P(10));
        using (var path = G.Round(br, br.Height / 2))
        using (var b = new SolidBrush(Card2)) g.FillPath(b, path);
        if (value > 0)
        {
            var fr = new RectangleF(br.X, br.Y, Math.Max(br.Height, (float)(br.Width * value / 100)), br.Height);
            using var path = G.Round(fr, fr.Height / 2);
            using (var lb = new LinearGradientBrush(new RectangleF(br.X, br.Y, br.Width + 1, br.Height), Mix(BarColor, Bg, .45f), BarColor, 0f)) g.FillPath(lb, path);
            G.Glow(g, path, BarColor, .8f, 2);
            using var hl = new Pen(Alpha(Color.White, 60), 1);
            g.DrawLine(hl, fr.X + fr.Height / 2, fr.Y + 1, fr.Right - fr.Height / 2, fr.Y + 1);
        }
        G.Text(g, detail, FSmall, Muted, new Rectangle(0, P(48), Width, P(20)), TextFormatFlags.Left | TextFormatFlags.EndEllipsis);
    }
}

// ───────────────────────────── Başlık ─────────────────────────────
public class PageHeader : HControl
{
    readonly string num, kicker, title, desc;

    public PageHeader(string num, string kicker, string title, string desc)
    { this.num = num; this.kicker = kicker; this.title = title; this.desc = desc; Height = P(96); }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics; G.Hq(g);
        var nb = new Rectangle(P(2), P(6), P(66), P(66));
        using (var path = G.Cut(nb, P(12)))
        {
            G.Glow(g, path, Yellow, 1f, 3);
            using var b = G.VGrad(nb, Alpha(Yellow, 46), Alpha(Yellow, 10)); g.FillPath(b, path);
            using var p = new Pen(Yellow, P(1.5f)); g.DrawPath(p, path);
        }
        G.Text(g, num, FNum, Mix(Yellow, Color.White, .15f), nb, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        int x = P(88);
        var ks = G.Measure(Fmt.Upper(kicker), FTiny);
        G.Text(g, Fmt.Upper(kicker), FTiny, Cyan, new Rectangle(x, P(2), ks.Width + P(4), P(16)), TextFormatFlags.Left);
        using (var kl = new LinearGradientBrush(new Rectangle(x + ks.Width + P(10), P(9), P(120), 2), Alpha(Cyan, 140), Alpha(Cyan, 0), 0f))
            g.FillRectangle(kl, x + ks.Width + P(10), P(9), P(120), 1);
        G.Text(g, Fmt.Upper(title), FTitle, Fg, new Rectangle(x, P(16), Width - x, P(38)), TextFormatFlags.Left | TextFormatFlags.VerticalCenter);
        G.Text(g, desc, FBody, Muted, new Rectangle(x, P(56), Width - x, P(40)), TextFormatFlags.Left | TextFormatFlags.Top | TextFormatFlags.WordBreak | TextFormatFlags.EndEllipsis);
    }
}

// ───────────────────────────── Metin bloğu (otomatik yükseklik) ─────────────────────────────
public class TextBlock : HControl
{
    public Color TextColor = Muted;
    public TextBlock(string text, Font f = null, Color? color = null) { Text = text; Font = f ?? FBody; if (color.HasValue) TextColor = color.Value; Height = P(20); }
    protected override void OnTextChanged(EventArgs e) { base.OnTextChanged(e); Fit(); Invalidate(); }
    protected override void OnSizeChanged(EventArgs e) { base.OnSizeChanged(e); Fit(); }
    void Fit()
    {
        if (Width <= 0) return;
        int h = TextRenderer.MeasureText(Text ?? "", Font, new Size(Width, int.MaxValue), TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix).Height + P(4);
        if (h != Height) Height = h;
    }
    protected override void OnPaint(PaintEventArgs e) =>
        TextRenderer.DrawText(e.Graphics, Text, Font, ClientRectangle, TextColor, TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix | TextFormatFlags.Left | TextFormatFlags.Top);
}

// ───────────────────────────── Rozet ─────────────────────────────
public class Badge : HControl
{
    public Color Color = Cyan;
    public Badge(string text, Color? c = null) { Text = text; if (c.HasValue) Color = c.Value; Height = P(32); }
    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics; G.Hq(g);
        var w = Math.Min(Width - 1, G.Measure(Text, FTiny).Width + P(48));
        var r = new Rectangle(0, P(2), w, Height - P(5));
        using (var path = G.Round(r, r.Height / 2f))
        {
            using var b = new SolidBrush(Alpha(Color, 24)); g.FillPath(b, path);
            using var p = new Pen(Alpha(Color, 150)); g.DrawPath(p, path);
        }
        G.Check(g, new Rectangle(P(10), (Height - P(16)) / 2, P(16), P(16)), Color, P(2f));
        G.Text(g, Text, FTiny, Color, new Rectangle(P(32), 0, w - P(32), Height), TextFormatFlags.Left | TextFormatFlags.VerticalCenter);
    }
}

// ───────────────────────────── Uyarı şeridi ─────────────────────────────
public class HazardStripe : HControl
{
    public HazardStripe(string text) { Text = text; Height = P(34); }
    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics; G.Hq(g);
        var r = ClientRectangle;
        using (var b = new SolidBrush(Alpha(Amber, 14))) g.FillRectangle(b, r);
        g.SetClip(r);
        using (var yb = new SolidBrush(Alpha(Amber, 150)))
            for (int x = -Height; x < Width + Height; x += P(22))
                g.FillPolygon(yb, new[] { new Point(x, Height), new Point(x + P(8), Height), new Point(x + P(8) + Height, 0), new Point(x + Height, 0) });
        g.ResetClip();
        var ts = G.Measure(Text, FSmallBold);
        var tr = new Rectangle((Width - ts.Width) / 2 - P(16), P(5), ts.Width + P(32), Height - P(10));
        using (var path = G.Cut(tr, P(6)))
        {
            using var bb = new SolidBrush(Bg); g.FillPath(bb, path);
            using var p = new Pen(Alpha(Amber, 160)); g.DrawPath(p, path);
        }
        G.Text(g, Text, FSmallBold, Amber, tr, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
    }
}

// ───────────────────────────── Büyük anahtar ─────────────────────────────
public class BigToggle : HControl
{
    bool on;
    public bool On { get => on; set { on = value; Invalidate(); } }
    public string Caption = "";
    public event EventHandler Requested;
    public BigToggle() { Height = P(64); Cursor = Cursors.Hand; TabStop = true; AccessibleRole = AccessibleRole.CheckButton; }
    protected override void OnClick(EventArgs e) { base.OnClick(e); if (Enabled) Requested?.Invoke(this, EventArgs.Empty); }
    protected override void OnEnabledChanged(EventArgs e) { Invalidate(); base.OnEnabledChanged(e); }
    protected override void OnMouseEnter(EventArgs e) { SetHover(true); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { SetHover(false); base.OnMouseLeave(e); }
    protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
    protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }
    protected override bool IsInputKey(Keys k) => k is Keys.Space or Keys.Enter || base.IsInputKey(k);
    protected override void OnKeyDown(KeyEventArgs e) { base.OnKeyDown(e); if (Enabled && e.KeyCode is Keys.Space or Keys.Enter) { e.Handled = true; Requested?.Invoke(this, EventArgs.Empty); } }
    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics; G.Hq(g);
        var col = !Enabled ? Muted : on ? Red : Cyan;
        var sr = new RectangleF(P(4), P(8), P(130), P(48));
        using (var path = G.Round(sr, sr.Height / 2))
        {
            if (Enabled) G.Glow(g, path, col, .8f + HoverT, 3);
            using var b = G.VGrad(Rectangle.Round(sr), Alpha(col, 60), Alpha(col, 22)); g.FillPath(b, path);
            using var p = new Pen(col, P(2)); g.DrawPath(p, path);
        }
        float k = sr.Height - P(10);
        float kx = on ? sr.Right - k - P(5) : sr.X + P(5);
        using (var kb = G.VGrad(new Rectangle((int)kx, (int)(sr.Y + P(5)), (int)k, (int)k), Color.White, Mix(Fg, Muted, .4f))) g.FillEllipse(kb, kx, sr.Y + P(5), k, k);
        var tr = on ? new Rectangle((int)sr.X + P(10), (int)sr.Y, (int)(sr.Width - k - P(16)), (int)sr.Height)
                    : new Rectangle((int)(sr.X + k + P(10)), (int)sr.Y, (int)(sr.Width - k - P(16)), (int)sr.Height);
        G.Text(g, on ? L.T("AÇIK") : L.T("KAPALI"), FHead, col, tr, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        G.Text(g, Caption, FHead, Fg, new Rectangle((int)sr.Right + P(20), 0, Width - (int)sr.Right - P(20), Height), TextFormatFlags.Left | TextFormatFlags.VerticalCenter);
        if (Focused && ShowFocusCues) G.Focus(g, Rectangle.Round(RectangleF.Inflate(sr, P(5), P(5))));
    }
}

// ───────────────────────────── Kalkan ─────────────────────────────
public class Shield : HControl
{
    public Shield() { Height = P(150); }
    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics; G.Hq(g);
        float h = Height - P(16), w = h * .82f, x = (Width - w) / 2, y = P(8);
        var pts = new[]
        {
            new PointF(x + w / 2, y), new PointF(x + w, y + h * .16f), new PointF(x + w, y + h * .5f),
            new PointF(x + w / 2, y + h), new PointF(x, y + h * .5f), new PointF(x, y + h * .16f),
        };
        using (var gp = new GraphicsPath())
        {
            gp.AddPolygon(pts);
            G.Glow(g, gp, Yellow, 2f, 5);
            using var b = new LinearGradientBrush(new RectangleF(x, y, w, h), Card3, Bg, 90f);
            g.FillPath(b, gp);
            using var p = new Pen(Yellow, P(3)) { LineJoin = LineJoin.Round }; g.DrawPath(p, gp);
        }
        // İç ince çizgi
        using (var gp2 = new GraphicsPath())
        {
            float i = P(9);
            gp2.AddPolygon(new[]
            {
                new PointF(x + w / 2, y + i), new PointF(x + w - i, y + h * .16f + i * .5f), new PointF(x + w - i, y + h * .5f),
                new PointF(x + w / 2, y + h - i * 1.3f), new PointF(x + i, y + h * .5f), new PointF(x + i, y + h * .16f + i * .5f),
            });
            using var p2 = new Pen(Alpha(Yellow, 70), 1); g.DrawPath(p2, gp2);
        }
        float lw = w * .34f, lh = lw * .8f, lx = x + (w - lw) / 2, ly = y + h * .44f;
        using (var sp = new Pen(Fg, P(5))) g.DrawArc(sp, lx + lw * .18f, ly - lw * .5f, lw * .64f, lw * .7f, 180, 180);
        using (var lb = G.VGrad(new Rectangle((int)lx, (int)ly, (int)lw, (int)lh), Mix(Yellow, Color.White, .2f), Yellow)) g.FillRectangle(lb, lx, ly, lw, lh);
        using (var kb = new SolidBrush(Ink)) g.FillEllipse(kb, lx + lw / 2 - P(5), ly + lh * .3f, P(10), P(10));
    }
}
