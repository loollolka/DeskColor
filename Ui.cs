using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Runtime.InteropServices;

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
    /// <summary>Sizes for 100 % scaling. At() gives the font for the display the window is on.</summary>
    public static readonly Font
        H1 = new(Disp, 19.5f), H2 = new(Disp, 12.75f), Num = new(Disp, 12f), Osd = new(Disp, 15f),
        Body = new("Segoe UI", 10.5f), Semi = new("Segoe UI Semibold", 10.5f), Small = new("Segoe UI", 9.75f),
        Mono = new(Has("Cascadia Mono") ? "Cascadia Mono" : "Consolas", 8.5f);

    /// <summary>Dpi of the main display when the program started: labels and TextRenderer turn points into pixels with it on every display.</summary>
    static readonly int StartDpi = new Control().DeviceDpi;
    static readonly Dictionary<(Font, int, bool), Font> Sized = new();

    /// <summary>The font for a window drawn <paramref name="s"/> times larger than at 100 % scaling, always whole pixels high.</summary>
    /// <param name="f">One of the fonts above.</param>
    /// <param name="s">1 at 100 %, 1.5 at 150 %.</param>
    /// <param name="pixels">true for GDI+ text and edit boxes, false for labels and TextRenderer.</param>
    public static Font At(Font f, float s, bool pixels = false)
    {
        if (s == 1 && StartDpi == 96 && !pixels) return f;
        // The nearest size; a half goes down, so that no line gets longer than at 100 % compared with its place.
        int px = (int)Math.Ceiling(Math.Ceiling(f.Size * 96 / 72) * s - .5);
        if (Sized.TryGetValue((f, px, pixels), out var r)) return r;
        // TextRenderer rounds up to the next pixel, a quarter less keeps it from taking one too many.
        r = pixels ? new Font(f.FontFamily, px, f.Style, GraphicsUnit.Pixel) : new Font(f.FontFamily, (px - .25f) * 72 / StartDpi, f.Style);
        return Sized[(f, px, pixels)] = r;
    }

    /// <summary>How many times larger than at 100 % scaling the window around this control is drawn.</summary>
    public static float Sc(Control c) => (c.TopLevelControl as IScaled)?.Sc ?? 1;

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

    /// <summary>Thickness of frames in whole pixels, so that they stay sharp: 1, from 200 % scaling on 2.</summary>
    public static float Line(float s) => Math.Max(1, MathF.Floor(s + .01f));
    /// <summary>Where the pen runs for a frame just inside of <paramref name="r"/>.</summary>
    public static RectangleF Rim(RectangleF r, float s) => RectangleF.Inflate(r, -Line(s) / 2, -Line(s) / 2);

    /// <summary>Glass panel: vertical gradient fill + gradient edge.</summary>
    public static void Panel(Graphics g, RectangleF r, float rad, Color top, Color bot, float s)
    {
        r = Rim(r, s);
        using var path = Round(r, rad);
        using (var f = new LinearGradientBrush(r, top, bot, 90f)) g.FillPath(f, path);
        using var eb = Edge(r);
        using var pen = new Pen(eb, Line(s));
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

/// <summary>A window that draws everything Sc times larger than at 100 % scaling.</summary>
interface IScaled { float Sc { get; } }

/// <summary>What Windows says about the display at a place on the desktop. --shots puts a made-up display here.</summary>
static class Desk
{
    [DllImport("user32.dll")] static extern IntPtr MonitorFromPoint(Point p, int nearest);
    [DllImport("shcore.dll")] static extern int GetDpiForMonitor(IntPtr monitor, int type, out int x, out int y);

    /// <summary>The display without its taskbar.</summary>
    public static Func<Rectangle, Rectangle> Free = r => Screen.FromRectangle(r).WorkingArea;
    /// <summary>Scaling of the display, 96 = 100 %.</summary>
    public static Func<Rectangle, int> Dpi = r =>
        GetDpiForMonitor(MonitorFromPoint(new Point(r.X + r.Width / 2, r.Y + r.Height / 2), 2), 0, out int x, out _) == 0 ? x : 96;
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
    protected float Sc => T.Sc(this);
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
        T.Panel(e.Graphics, ClientRectangle, 16 * T.Sc(this), T.PanelTop, T.PanelBot, T.Sc(this));
    }
}

/// <summary>One tab. When the window is lower than the tab, the wheel, the Tab key and a thin bar at the right edge scroll it.</summary>
sealed class NPage : Panel
{
    int _full, _top;       // height of the content; how much of it is above the upper edge
    float _grab = -1;      // where the bar is held with the mouse
    float _rest;           // of the wheel: touchpads send many steps smaller than a pixel
    bool _hover;

    public NPage() { SetStyle(ControlStyles.ResizeRedraw, true); BackColor = Color.Transparent; }

    public bool Scrolls => _full > Height;

    /// <summary>Call after placing the controls as if nothing were scrolled.</summary>
    /// <param name="full">Height of the content in pixels.</param>
    public void Placed(int full)
    {
        int top = _full > 0 ? _top * full / _full : 0;
        _full = full; _top = 0;
        ScrollTo(top);
    }

    public void ScrollTo(int top)
    {
        top = Math.Clamp(top, 0, Math.Max(0, _full - Height));
        if (top == _top) return;
        foreach (Control c in Controls) c.Top += _top - top;
        _top = top;
        Invalidate(true); // the glass shows the window behind it, so nothing can be moved as a finished picture
    }

    /// <summary>Scrolls to a control that got the focus from the keyboard. Under a mouse button nothing may slip away.</summary>
    public void Reveal(Control c)
    {
        if (!Scrolls || MouseButtons != MouseButtons.None) return;
        var r = RectangleToClient(c.RectangleToScreen(c.ClientRectangle));
        int gap = (int)(14 * T.Sc(this));
        if (r.Top < gap) ScrollTo(_top + r.Top - gap);
        else if (r.Bottom > Height - gap) ScrollTo(_top + r.Bottom - Height + gap);
    }

    /// <summary>The movable part of the bar, in the free strip right of the panels.</summary>
    RectangleF Bar(out float room)
    {
        float s = T.Sc(this), track = Height - 12 * s, len = Math.Max(40 * s, track * Height / _full);
        room = track - len;
        return new RectangleF(Width - 15 * s, room * _top / Math.Max(1, _full - Height), 6 * s, len);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        if (!Scrolls) return;
        var g = e.Graphics; T.Hq(g);
        var r = Bar(out _);
        using (var p = T.Round(new RectangleF(r.X, 0, r.Width, Height - 12 * T.Sc(this)), r.Width / 2)) using (var b = new SolidBrush(T.Hair)) g.FillPath(b, p);
        using (var p = T.Round(r, r.Width / 2)) using (var b = new SolidBrush(_hover || _grab >= 0 ? T.AccA : T.AccB)) g.FillPath(b, p);
    }

    protected override void OnResize(EventArgs e) { base.OnResize(e); ScrollTo(_top); }
    protected override void OnMouseWheel(MouseEventArgs e) { Wheel(e); base.OnMouseWheel(e); }
    public void Wheel(MouseEventArgs e)
    {
        if (!Scrolls || e is HandledMouseEventArgs { Handled: true }) return;
        int lines = SystemInformation.MouseWheelScrollLines; // -1: a whole page
        _rest += e.Delta / 120f * (lines < 0 ? Height * .9f : lines * 20 * T.Sc(this));
        int px = (int)_rest; _rest -= px;
        ScrollTo(_top - px);
        if (e is HandledMouseEventArgs h) h.Handled = true;
    }

    bool OnBar(MouseEventArgs e) => Scrolls && e.X >= Width - 22 * T.Sc(this);
    protected override void OnMouseDown(MouseEventArgs e)
    {
        if (e.Button == MouseButtons.Left && OnBar(e))
        {
            var r = Bar(out _);
            if (e.Y >= r.Top && e.Y <= r.Bottom) _grab = e.Y - r.Top;
            else ScrollTo(_top + (int)(Height * .9f) * (e.Y < r.Top ? -1 : 1));
        }
        base.OnMouseDown(e);
    }
    protected override void OnMouseMove(MouseEventArgs e)
    {
        if (_grab >= 0) { Bar(out float room); if (room > 0) ScrollTo((int)((e.Y - _grab) / room * (_full - Height))); }
        if (_hover != OnBar(e)) { _hover = !_hover; Invalidate(); }
        base.OnMouseMove(e);
    }
    protected override void OnMouseUp(MouseEventArgs e) { if (_grab >= 0) { _grab = -1; Invalidate(); } base.OnMouseUp(e); }
    protected override void OnMouseLeave(EventArgs e) { if (_hover) { _hover = false; Invalidate(); } base.OnMouseLeave(e); }

    /// <summary>The scrolling tab around a control, or null when there is nothing to scroll.</summary>
    public static NPage? Around(Control c)
    {
        for (var p = c.Parent; p != null; p = p.Parent) if (p is NPage { Scrolls: true } page) return page;
        return null;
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
            T.Panel(g, r, rad, c, c, Sc);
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
    protected override void OnMouseWheel(MouseEventArgs e)
    {
        if (!Focused && NPage.Around(this) != null) { base.OnMouseWheel(e); return; } // scrolling past must not change the colors
        Value += Math.Sign(e.Delta); ((HandledMouseEventArgs)e).Handled = true;
    }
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
        Fit();
        Invalidate();
    }

    /// <summary>The width follows the texts at the present scaling.</summary>
    public void Fit() => Width = (int)(Items.Sum(CellWidth) + 8 * Sc);
    float CellWidth(string text) => TextRenderer.MeasureText(text, Font).Width + 28 * Sc;

    List<RectangleF> Cells()
    {
        var res = new List<RectangleF>();
        float x = 4 * Sc;
        foreach (var it in Items)
        {
            float w = CellWidth(it);
            res.Add(new RectangleF(x, 4 * Sc, w, Height - 8 * Sc)); x += w;
        }
        return res;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics; T.Hq(g);
        T.Panel(g, ClientRectangle, 12 * Sc, T.Ghost, T.Ghost, Sc);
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
            else T.Panel(g, r, r.Height / 2, T.Field, T.Field, Sc);
        }
        float k = 14 * Sc, kx = _on ? r.Right - k - 3 * Sc : r.X + 3 * Sc;
        using (var b = new SolidBrush(_on ? T.AccText : T.Text2)) g.FillEllipse(b, kx, Height / 2f - k / 2, k, k);
        TextRenderer.DrawText(g, Text, Font, new Point((int)(r.Right + 12 * Sc), (int)(Height / 2f - TextRenderer.MeasureText(Text, Font).Height / 2f)), T.Text);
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
        var r = T.Rim(ClientRectangle, Sc);
        using var p = T.Round(r, 10 * Sc);
        using (var b = new SolidBrush(T.Field)) e.Graphics.FillPath(b, p);
        if (Box.Focused) { using var eb = T.Edge(r); using var pen = new Pen(eb, T.Line(Sc)); e.Graphics.DrawPath(pen, p); }
        else { using var pen = new Pen(T.Track, T.Line(Sc)); e.Graphics.DrawPath(pen, p); }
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
        var r = T.Rim(ClientRectangle, Sc);
        using var p = T.Round(r, 9 * Sc);
        using (var b = new SolidBrush(T.Field)) g.FillPath(b, p);
        if (Focused) { using var eb = T.Edge(r); using var pen = new Pen(eb, T.Line(Sc)); g.DrawPath(pen, p); }
        else { using var pen = new Pen(T.Track, T.Line(Sc)); g.DrawPath(pen, p); }
        var txt = _v?.ToString();
        var show = Focused ? (string.IsNullOrEmpty(txt) ? Loc.T("нажмите сочетание…", "press a combination…") : txt) : (string.IsNullOrEmpty(txt) ? Loc.T("не задано", "not set") : txt);
        TextRenderer.DrawText(g, show, T.At(string.IsNullOrEmpty(txt) ? T.Small : T.Semi, Sc),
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
