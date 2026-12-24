using System.Drawing.Drawing2D;
using System.Drawing.Text;

namespace DeskColor;

/// <summary>Style tokens: dark neon theme, silver scheme.</summary>
static class T
{
    static Color H(string h) => ColorTranslator.FromHtml("#" + h);
    public static readonly Color
        WinTop = H("0f1116"), WinBot = H("0a0b0f"), PanelTop = H("16181e"), PanelBot = H("101217"),
        Text = H("eceef3"), Text2 = H("9198a8"), Text3 = H("626877"),
        AccA = H("e3e7ef"), AccB = H("9aa3b5"), AccText = H("0b0e16"), NumA = H("f4f6fa"), NumB = H("9aa3b8"),
        Ghost = H("121419"), GhostText = H("e4e7ee"), Link = H("d6dbe6"), Ok = H("34f5c5"), Warn = H("ff8a78"),
        Field = H("0d0e12"), ListBg = H("131519"),
        Hair = Color.FromArgb(26, 200, 210, 230), Track = Color.FromArgb(40, 200, 210, 230),
        Glow = Color.FromArgb(56, 220, 228, 245), Aura1 = Color.FromArgb(26, 200, 210, 230), Aura2 = Color.FromArgb(26, 160, 170, 190),
        E1 = Color.FromArgb(140, 230, 235, 245), E2 = Color.FromArgb(31, 150, 160, 180), E3 = Color.FromArgb(107, 200, 205, 220);

    static bool Has(string f) => new InstalledFontCollection().Families.Any(x => x.Name == f);
    static readonly string Disp = Has("Bahnschrift") ? "Bahnschrift" : "Segoe UI";
    public static readonly Font
        H1 = new(Disp, 19.5f), H2 = new(Disp, 12.75f), Num = new(Disp, 12f), Osd = new(Disp, 15f),
        Body = new("Segoe UI", 10.5f), Semi = new("Segoe UI Semibold", 10.5f), Small = new("Segoe UI", 9.75f),
        Mono = new(Has("Cascadia Mono") ? "Cascadia Mono" : "Consolas", 8.5f);

    public static GraphicsPath Round(RectangleF r, float rad)
    {
        var p = new GraphicsPath();
        float d = Math.Min(rad * 2, Math.Min(r.Width, r.Height));
        if (d <= 1) { p.AddRectangle(r); return p; }
        p.AddArc(r.X, r.Y, d, d, 180, 90);
        p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        p.CloseFigure();
        return p;
    }

    public static Brush Edge(RectangleF r)
    {
        var b = new LinearGradientBrush(new RectangleF(r.X - 1, r.Y - 1, r.Width + 2, r.Height + 2), E1, E3, 35f);
        b.InterpolationColors = new ColorBlend { Colors = new[] { E1, E2, E3 }, Positions = new[] { 0f, .5f, 1f } };
        return b;
    }

    public static void Hq(Graphics g)
    {
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
    }

    /// <summary>Glass panel: vertical gradient fill + 1px gradient edge.</summary>
    public static void Panel(Graphics g, RectangleF r, float rad, Color top, Color bot)
    {
        r = new RectangleF(r.X + .5f, r.Y + .5f, r.Width - 1, r.Height - 1);
        using var path = Round(r, rad);
        using (var f = new LinearGradientBrush(r, top, bot, 90f)) g.FillPath(f, path);
        using var eb = Edge(r);
        using var pen = new Pen(eb, 1f);
        g.DrawPath(pen, path);
    }

    public static void GradText(Graphics g, string s, Font f, RectangleF r, Color a, Color b, StringFormat? sf = null)
    {
        var sz = g.MeasureString(s, f);
        var gr = new RectangleF(r.X, r.Y, Math.Max(1, sz.Width), Math.Max(1, sz.Height));
        using var br = new LinearGradientBrush(gr, a, b, 0f);
        g.DrawString(s, f, br, r, sf ?? StringFormat.GenericTypographic);
    }

    public static Label Lbl(Control parent, string text, Font font, Color color, int x, int y, int w = 0, int h = 0)
    {
        var l = new Label { Text = text, Font = font, ForeColor = color, BackColor = Color.Transparent, Location = new Point(x, y), AutoSize = w == 0 };
        if (w > 0) l.Size = new Size(w, h > 0 ? h : 22);
        parent.Controls.Add(l);
        return l;
    }
}

/// <summary>Base for painted controls with transparent background.</summary>
abstract class NControl : Control
{
    protected NControl()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                 ControlStyles.SupportsTransparentBackColor | ControlStyles.ResizeRedraw, true);
        BackColor = Color.Transparent;
        ForeColor = T.Text;
        Font = T.Body;
    }
    protected float Sc => DeviceDpi / 96f;
    protected bool Hover, Down;
    protected override void OnMouseEnter(EventArgs e) { Hover = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { Hover = false; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnMouseDown(MouseEventArgs e) { Down = true; Invalidate(); base.OnMouseDown(e); }
    protected override void OnMouseUp(MouseEventArgs e) { Down = false; Invalidate(); base.OnMouseUp(e); }
    protected override void OnTextChanged(EventArgs e) { Invalidate(); base.OnTextChanged(e); }
}

/// <summary>Panel: radius 16, gradient glass, gradient edge.</summary>
sealed class NPanel : Panel
{
    public NPanel()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                 ControlStyles.SupportsTransparentBackColor | ControlStyles.ResizeRedraw, true);
        BackColor = Color.Transparent;
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        T.Hq(e.Graphics);
        T.Panel(e.Graphics, ClientRectangle, 16 * DeviceDpi / 96f, T.PanelTop, T.PanelBot);
    }
}

sealed class NButton : NControl
{
    public bool Primary;
    public NButton() { Cursor = Cursors.Hand; Font = T.Semi; }
    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics; T.Hq(g);
        float pad = Primary ? 6 * Sc : 0;
        var r = new RectangleF(pad, pad, Width - pad * 2, Height - pad * 2);
        float rad = 12 * Sc;
        if (Primary)
        {
            for (int i = 4; i >= 1; i--) // soft glow
            {
                var gr = RectangleF.Inflate(r, i * 1.4f * Sc, i * 1.4f * Sc);
                using var gp = T.Round(gr, rad + i * Sc);
                using var gb = new SolidBrush(Color.FromArgb(Hover ? 16 : 10, 220, 228, 245));
                g.FillPath(gb, gp);
            }
            using var p = T.Round(r, rad);
            using var fill = new LinearGradientBrush(r, Down ? T.AccB : T.AccA, T.AccB, 0f);
            g.FillPath(fill, p);
            TextRenderer.DrawText(g, Text, Font, Rectangle.Round(r), T.AccText, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        }
        else
        {
            var c = Down ? Color.FromArgb(10, 11, 14) : Hover ? Color.FromArgb(27, 30, 37) : T.Ghost;
            T.Panel(g, r, rad, c, c);
            TextRenderer.DrawText(g, Text, Font, Rectangle.Round(r), Enabled ? T.GhostText : T.Text3, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        }
    }
}

/// <summary>Slider: thin track, accent fill, glowing thumb. Double-click — default value.</summary>
sealed class NSlider : NControl
{
    int _min, _max = 100, _val;
    public int DefaultValue;
    public event EventHandler? ValueChanged;
    public int Minimum { get => _min; set { _min = value; Value = _val; } }
    public int Maximum { get => _max; set { _max = value; Value = _val; } }
    public int Value
    {
        get => _val;
        set { var v = Math.Clamp(value, _min, _max); if (v == _val) return; _val = v; Invalidate(); ValueChanged?.Invoke(this, EventArgs.Empty); }
    }
    public NSlider() { SetStyle(ControlStyles.Selectable, true); TabStop = true; Cursor = Cursors.Hand; Height = 28; }

    RectangleF Track => new(10 * Sc, Height / 2f - 2 * Sc, Width - 20 * Sc, 4 * Sc);
    float Pos(int v) => Track.Left + (_max == _min ? 0 : (v - _min) / (float)(_max - _min) * Track.Width);

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics; T.Hq(g);
        var t = Track;
        using (var p = T.Round(t, t.Height / 2)) using (var b = new SolidBrush(T.Track)) g.FillPath(b, p);
        float x = Pos(_val);
        var fill = new RectangleF(t.Left, t.Top, Math.Max(t.Height, x - t.Left), t.Height);
        using (var p = T.Round(fill, t.Height / 2)) using (var b = new LinearGradientBrush(new RectangleF(t.Left - 1, t.Top, t.Width + 2, t.Height), T.AccB, T.AccA, 0f)) g.FillPath(b, p);
        float cy = Height / 2f, gr = (Focused || Hover ? 11 : 9) * Sc, r = 7 * Sc;
        using (var b = new SolidBrush(Enabled ? T.Glow : Color.Transparent)) g.FillEllipse(b, x - gr, cy - gr, gr * 2, gr * 2);
        using (var b = new SolidBrush(Enabled ? T.AccA : T.Text3)) g.FillEllipse(b, x - r, cy - r, r * 2, r * 2);
        using (var b = new SolidBrush(T.PanelBot)) g.FillEllipse(b, x - 2.5f * Sc, cy - 2.5f * Sc, 5 * Sc, 5 * Sc);
    }

    void SetFromX(int px) { var t = Track; Value = _min + (int)Math.Round((px - t.Left) / t.Width * (_max - _min)); }
    protected override void OnMouseDown(MouseEventArgs e) { Focus(); if (e.Button == MouseButtons.Left) SetFromX(e.X); base.OnMouseDown(e); }
    protected override void OnMouseMove(MouseEventArgs e) { if (e.Button == MouseButtons.Left) SetFromX(e.X); base.OnMouseMove(e); }
    protected override void OnMouseDoubleClick(MouseEventArgs e) { Value = DefaultValue; base.OnMouseDoubleClick(e); }
    protected override void OnMouseWheel(MouseEventArgs e) { Value += Math.Sign(e.Delta); ((HandledMouseEventArgs)e).Handled = true; }
    protected override void OnEnter(EventArgs e) { Invalidate(); base.OnEnter(e); }
    protected override void OnLeave(EventArgs e) { Invalidate(); base.OnLeave(e); }
    protected override bool IsInputKey(Keys k) => k is Keys.Left or Keys.Right or Keys.Up or Keys.Down || base.IsInputKey(k);
    protected override void OnKeyDown(KeyEventArgs e)
    {
        switch (e.KeyCode)
        {
            case Keys.Left: case Keys.Down: Value--; break;
            case Keys.Right: case Keys.Up: Value++; break;
            case Keys.PageDown: Value -= 10; break;
            case Keys.PageUp: Value += 10; break;
            case Keys.Home: Value = _min; break;
            case Keys.End: Value = _max; break;
        }
        base.OnKeyDown(e);
    }
}

/// <summary>Segmented switch (tabs, channel, display). Selected segment gets the accent fill.</summary>
sealed class NSegments : NControl
{
    public readonly List<string> Items = new();
    int _sel;
    public event EventHandler? SelectedIndexChanged;
    public int SelectedIndex { get => _sel; set { if (value == _sel) return; _sel = value; Invalidate(); SelectedIndexChanged?.Invoke(this, EventArgs.Empty); } }
    public NSegments() { Cursor = Cursors.Hand; Font = T.Semi; Height = 40; }

    public void SetItems(IEnumerable<string> items, int sel)
    {
        Items.Clear(); Items.AddRange(items); _sel = Math.Clamp(sel, 0, Math.Max(0, Items.Count - 1));
        using var g = CreateGraphics();
        Width = (int)(Items.Sum(i => TextRenderer.MeasureText(g, i, Font).Width + 28 * Sc) + 8 * Sc);
        Invalidate();
    }

    List<RectangleF> Cells()
    {
        var res = new List<RectangleF>();
        using var g = CreateGraphics();
        float x = 4 * Sc;
        foreach (var it in Items)
        {
            float w = TextRenderer.MeasureText(g, it, Font).Width + 28 * Sc;
            res.Add(new RectangleF(x, 4 * Sc, w, Height - 8 * Sc)); x += w;
        }
        return res;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics; T.Hq(g);
        T.Panel(g, ClientRectangle, 12 * Sc, T.Ghost, T.Ghost);
        var cells = Cells();
        for (int i = 0; i < cells.Count; i++)
        {
            var r = cells[i];
            if (i == _sel)
            {
                using var p = T.Round(r, 9 * Sc);
                using var b = new LinearGradientBrush(r, T.AccA, T.AccB, 0f);
                g.FillPath(b, p);
            }
            TextRenderer.DrawText(g, Items[i], Font, Rectangle.Round(r), i == _sel ? T.AccText : T.Text2, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        }
    }

    protected override void OnMouseClick(MouseEventArgs e)
    {
        var cells = Cells();
        for (int i = 0; i < cells.Count; i++) if (cells[i].Contains(e.Location)) { SelectedIndex = i; break; }
        base.OnMouseClick(e);
    }
}

/// <summary>On/off switch with a label.</summary>
sealed class NCheck : NControl
{
    bool _on;
    public event EventHandler? CheckedChanged;
    public bool Checked { get => _on; set { if (_on == value) return; _on = value; Invalidate(); CheckedChanged?.Invoke(this, EventArgs.Empty); } }
    public NCheck() { Cursor = Cursors.Hand; Height = 28; }
    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics; T.Hq(g);
        var r = new RectangleF(1, Height / 2f - 10 * Sc, 38 * Sc, 20 * Sc);
        using (var p = T.Round(r, r.Height / 2))
        {
            if (_on) { using var b = new LinearGradientBrush(r, T.AccA, T.AccB, 0f); g.FillPath(b, p); }
            else T.Panel(g, r, r.Height / 2, T.Field, T.Field);
        }
        float k = 14 * Sc, kx = _on ? r.Right - k - 3 * Sc : r.X + 3 * Sc;
        using (var b = new SolidBrush(_on ? T.AccText : T.Text2)) g.FillEllipse(b, kx, Height / 2f - k / 2, k, k);
        TextRenderer.DrawText(g, Text, Font, new Point((int)(r.Right + 12 * Sc), (int)(Height / 2f - Font.Height / 2f)), Hover ? T.Text : T.Text);
    }
    protected override void OnClick(EventArgs e) { Checked = !Checked; base.OnClick(e); }
}

/// <summary>Number painted with the accent gradient (slider values).</summary>
sealed class NValue : NControl
{
    public NValue() { Font = T.Num; Size = new Size(70, 28); }
    protected override void OnPaint(PaintEventArgs e)
    {
        T.Hq(e.Graphics);
        T.GradText(e.Graphics, Text, Font, new RectangleF(0, 3 * Sc, Width, Height), T.NumA, T.NumB);
    }
}

/// <summary>Status dot with glow ring.</summary>
sealed class NDot : NControl
{
    public Color Color = T.Ok;
    public NDot() { Size = new Size(18, 18); }
    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics; T.Hq(g);
        float c = Width / 2f, s = Sc;
        using (var b = new SolidBrush(Color.FromArgb(25, Color))) g.FillEllipse(b, c - 8 * s, c - 8 * s, 16 * s, 16 * s);
        using (var b = new SolidBrush(Color.FromArgb(46, Color))) g.FillEllipse(b, c - 6 * s, c - 6 * s, 12 * s, 12 * s);
        using (var b = new SolidBrush(Color)) g.FillEllipse(b, c - 4 * s, c - 4 * s, 8 * s, 8 * s);
    }
}

/// <summary>Rounded field hosting a borderless TextBox.</summary>
sealed class NField : NControl
{
    public readonly TextBox Box = new() { BorderStyle = BorderStyle.None, BackColor = T.Field, ForeColor = T.Text, Font = T.Body };
    public NField(bool multi = false)
    {
        Box.Multiline = multi;
        if (multi) Box.ScrollBars = ScrollBars.None;
        Controls.Add(Box);
        Box.Enter += (_, _) => Invalidate(); Box.Leave += (_, _) => Invalidate();
        Height = 40;
    }
    protected override void OnLayout(LayoutEventArgs e)
    {
        int px = (int)(12 * Sc), py = Box.Multiline ? (int)(9 * Sc) : (Height - Box.PreferredHeight) / 2;
        Box.SetBounds(px, py, Width - px * 2, Box.Multiline ? Height - py * 2 : Box.PreferredHeight);
        base.OnLayout(e);
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        T.Hq(e.Graphics);
        var r = new RectangleF(.5f, .5f, Width - 1, Height - 1);
        using var p = T.Round(r, 10 * Sc);
        using (var b = new SolidBrush(T.Field)) e.Graphics.FillPath(b, p);
        if (Box.Focused) { using var eb = T.Edge(r); using var pen = new Pen(eb); e.Graphics.DrawPath(pen, p); }
        else { using var pen = new Pen(T.Track); e.Graphics.DrawPath(pen, p); }
    }
}

/// <summary>Records a key combination. Backspace / Delete / Esc clears.</summary>
sealed class HotkeyBox : NControl
{
    Hotkey? _v;
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public Hotkey? Value { get => _v; set { _v = value; Invalidate(); } }
    public event Action? ValueChanged;
    public HotkeyBox() { SetStyle(ControlStyles.Selectable, true); TabStop = true; Cursor = Cursors.Hand; Size = new Size(220, 34); Font = T.Small; }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics; T.Hq(g);
        var r = new RectangleF(.5f, .5f, Width - 1, Height - 1);
        using var p = T.Round(r, 9 * Sc);
        using (var b = new SolidBrush(T.Field)) g.FillPath(b, p);
        if (Focused) { using var eb = T.Edge(r); using var pen = new Pen(eb); g.DrawPath(pen, p); }
        else { using var pen = new Pen(T.Track); g.DrawPath(pen, p); }
        var txt = _v?.ToString();
        var show = Focused ? (string.IsNullOrEmpty(txt) ? Loc.T("нажмите сочетание…", "press a combination…") : txt) : (string.IsNullOrEmpty(txt) ? Loc.T("не задано", "not set") : txt);
        TextRenderer.DrawText(g, show, string.IsNullOrEmpty(txt) ? T.Small : T.Semi,
            new Rectangle((int)(12 * Sc), 0, Width, Height), string.IsNullOrEmpty(txt) ? T.Text3 : T.Text, TextFormatFlags.VerticalCenter);
    }
    protected override void OnMouseDown(MouseEventArgs e) { Focus(); base.OnMouseDown(e); }
    protected override void OnEnter(EventArgs e) { Invalidate(); base.OnEnter(e); }
    protected override void OnLeave(EventArgs e) { Invalidate(); base.OnLeave(e); }
    // Tab moves on: a global hotkey on a plain Tab would break the key everywhere.
    static bool IsTab(Keys k) => (k & Keys.KeyCode) == Keys.Tab && (k & (Keys.Control | Keys.Alt)) == 0;
    protected override bool IsInputKey(Keys k) => !IsTab(k);

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (msg.Msg is not (0x100 or 0x104) || IsTab(keyData)) return base.ProcessCmdKey(ref msg, keyData);
        var key = keyData & Keys.KeyCode;
        if (key is Keys.ControlKey or Keys.ShiftKey or Keys.Menu or Keys.LWin or Keys.RWin) return true;
        if (keyData is Keys.Back or Keys.Delete or Keys.Escape) { Value = null; ValueChanged?.Invoke(); return true; }
        int mods = 0;
        if ((keyData & Keys.Alt) != 0) mods |= 1;
        if ((keyData & Keys.Control) != 0) mods |= 2;
        if ((keyData & Keys.Shift) != 0) mods |= 4;
        if (Native.GetKeyState(0x5B) < 0 || Native.GetKeyState(0x5C) < 0) mods |= 8;
        Value = new Hotkey { Mods = mods, Vk = (int)key };
        ValueChanged?.Invoke();
        return true;
    }
}

/// <summary>Title-bar button drawn with thin lines.</summary>
sealed class NTitleButton : NControl
{
    public bool Close;
    public NTitleButton() { Size = new Size(46, 40); }
    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics; T.Hq(g);
        if (Hover) using (var b = new SolidBrush(Close ? Color.FromArgb(70, 232, 17, 35) : Color.FromArgb(18, 255, 255, 255))) g.FillRectangle(b, ClientRectangle);
        float cx = Width / 2f, cy = Height / 2f, s = 5 * Sc;
        using var pen = new Pen(Hover ? T.Text : T.Text2, 1.1f * Sc);
        if (Close) { g.DrawLine(pen, cx - s, cy - s, cx + s, cy + s); g.DrawLine(pen, cx + s, cy - s, cx - s, cy + s); }
        else g.DrawLine(pen, cx - s, cy + .5f, cx + s, cy + .5f);
    }
}
