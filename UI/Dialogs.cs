namespace FpsAtolyesi.UI;

/// <summary>
/// Windows'un gri MessageBox'ı yerine UPO temasıyla çizilen mesaj penceresi. MessageBox.Show ile aynı imzaları kullanır.
/// Enter varsayılan düğmeyi, Esc iptal/hayır düğmesini çalıştırır.
/// </summary>
public static class HudMessageBox
{
    public static DialogResult Show(IWin32Window owner, string text) => Show(owner, text, "UPO");
    public static DialogResult Show(IWin32Window owner, string text, string caption) => Show(owner, text, caption, MessageBoxButtons.OK);
    public static DialogResult Show(IWin32Window owner, string text, string caption, MessageBoxButtons buttons) =>
        Show(owner, text, caption, buttons, MessageBoxIcon.None);
    public static DialogResult Show(IWin32Window owner, string text, string caption, MessageBoxButtons buttons, MessageBoxIcon icon) =>
        Show(owner, text, caption, buttons, icon, MessageBoxDefaultButton.Button1);

    public static DialogResult Show(IWin32Window owner, string text, string caption, MessageBoxButtons buttons, MessageBoxIcon icon, MessageBoxDefaultButton def)
    {
        using var d = new HudDialog(text, caption, buttons, icon, def);
        if (owner is Form f && !f.Visible) owner = null;   // tepsiye gizliyken pencere ortasında değil ekran ortasında aç
        if (owner == null) d.StartPosition = FormStartPosition.CenterScreen;
        return d.ShowDialog(owner);
    }
}

public class HudDialog : Form
{
    readonly List<(HudButton b, DialogResult r)> btns = new();
    readonly int defIndex;
    readonly Color accent;
    readonly string glyph;

    public HudDialog(string text, string caption, MessageBoxButtons buttons, MessageBoxIcon icon, MessageBoxDefaultButton def)
    {
        Text = caption ?? "UPO";
        AutoScaleMode = AutoScaleMode.None;
        FormBorderStyle = FormBorderStyle.FixedDialog; MaximizeBox = MinimizeBox = false; ShowInTaskbar = false;
        StartPosition = FormStartPosition.CenterParent; BackColor = Card; ForeColor = Fg; Font = FBody;
        KeyPreview = true; DoubleBuffered = true;

        (accent, glyph) = icon switch
        {
            MessageBoxIcon.Error => (Red, Theme.Ico.Warn),
            MessageBoxIcon.Warning => (Amber, Theme.Ico.Warn),
            MessageBoxIcon.Question => (Yellow, Theme.Ico.Info),
            MessageBoxIcon.Information => (Cyan, Theme.Ico.Info),
            _ => (Yellow, Theme.Ico.Info),
        };

        var spec = buttons switch
        {
            MessageBoxButtons.YesNo => new[] { (L.T("EVET"), DialogResult.Yes), (L.T("HAYIR"), DialogResult.No) },
            MessageBoxButtons.YesNoCancel => new[] { (L.T("EVET"), DialogResult.Yes), (L.T("HAYIR"), DialogResult.No), (L.T("İPTAL"), DialogResult.Cancel) },
            MessageBoxButtons.OKCancel => new[] { (L.T("TAMAM"), DialogResult.OK), (L.T("İPTAL"), DialogResult.Cancel) },
            MessageBoxButtons.RetryCancel => new[] { (L.T("TEKRAR DENE"), DialogResult.Retry), (L.T("İPTAL"), DialogResult.Cancel) },
            _ => new[] { (L.T("TAMAM"), DialogResult.OK) },
        };
        defIndex = Math.Min(spec.Length - 1, def switch { MessageBoxDefaultButton.Button2 => 1, MessageBoxDefaultButton.Button3 => 2, _ => 0 });

        // Boyut: metne göre 440–640 px genişlik
        int textW = Math.Clamp(G.Measure(text, FBody).Width + P(20), P(340), P(540));
        int textH = TextRenderer.MeasureText(text ?? "", FBody, new Size(textW, int.MaxValue), TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix).Height;
        ClientSize = new Size(textW + P(112), Math.Min(P(560), textH + P(130)));

        var msg = new TextBlock(text, FBody, Fg) { Location = new Point(P(84), P(28)), Width = textW };
        var scroll = new Panel { Location = new Point(P(84), P(28)), Size = new Size(textW + P(10), ClientSize.Height - P(118)), AutoScroll = true, BackColor = Card };
        msg.Location = Point.Empty;
        scroll.Controls.Add(msg);
        Controls.Add(scroll);

        var row = new FlowLayoutPanel
        {
            FlowDirection = FlowDirection.RightToLeft, WrapContents = false, BackColor = Color.Transparent,
            Height = P(46), Dock = DockStyle.Bottom, Padding = new Padding(P(14), P(4), P(10), 0),
        };
        for (int i = spec.Length - 1; i >= 0; i--)
        {
            var (label, res) = spec[i];
            var b = new HudButton(label, i == defIndex) { Margin = new Padding(P(10), 0, 0, 0) };
            var r = res;
            b.Click += (_, _) => { DialogResult = r; Close(); };
            btns.Insert(0, (b, r));
            row.Controls.Add(b);
        }
        var foot = new Panel { Dock = DockStyle.Bottom, Height = P(66), BackColor = Card2, Padding = new Padding(0, P(8), 0, 0) };
        foot.Controls.Add(row);
        Controls.Add(foot);
    }

    protected override void OnHandleCreated(EventArgs e) { base.OnHandleCreated(e); Native.DarkTitleBar(Handle); }
    protected override void OnShown(EventArgs e) { base.OnShown(e); btns[defIndex].b.Focus(); }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.KeyCode == Keys.Escape)
        {
            var cancel = btns.FirstOrDefault(x => x.r is DialogResult.Cancel or DialogResult.No);
            DialogResult = cancel.b != null ? cancel.r : btns[0].r;
            e.Handled = true; Close();
        }
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        var g = e.Graphics; G.Hq(g);
        // Üst vurgu şeridi
        using (var lb = new LinearGradientBrush(new Rectangle(0, 0, Width, P(3)), accent, Alpha(accent, 0), 0f)) g.FillRectangle(lb, 0, 0, Width, P(3));
        // İkon rozeti
        var ir = new Rectangle(P(24), P(26), P(42), P(42));
        using (var path = G.Cut(ir, P(9)))
        {
            G.Glow(g, path, accent, 1.2f, 3);
            using var b = G.VGrad(ir, Alpha(accent, 60), Alpha(accent, 14)); g.FillPath(b, path);
            using var p = new Pen(accent, P(1.4f)); g.DrawPath(p, path);
        }
        G.Icon(g, glyph, FIcon, Mix(accent, Color.White, .2f), ir);
    }
}
