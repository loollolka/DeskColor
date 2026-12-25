using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;

namespace DeskColor;

sealed class MainForm : Form, IScaled
{
    readonly AppContext _app;
    Engine E => _app.E;
    bool _loading;
    readonly System.Windows.Forms.Timer _save = new() { Interval = 600 };
    Bitmap? _bg;

    // header
    readonly NSegments _tabs = new();
    readonly NDot _statusDot = new();
    Label _status = null!;
    readonly List<NPage> _pages = new();

    // colour
    readonly NSegments _display = new(), _channel = new();
    readonly NSlider _bright = Sl(0, 100, 50), _contrast = Sl(0, 100, 50), _gamma = Sl(30, 280, 100), _vib = Sl(0, 100, 50), _hue = Sl(0, 359, 0);
    readonly NValue _vBright = new(), _vContrast = new(), _vGamma = new(), _vVib = new(), _vHue = new();
    Label _rampWarn = null!, _nvNote = null!;

    // profiles
    readonly ListBox _profiles = new() { BorderStyle = BorderStyle.None, BackColor = T.ListBg, ForeColor = T.Text, DrawMode = DrawMode.OwnerDrawFixed, IntegralHeight = false, Font = T.Body };
    readonly NField _pName = new(), _pApps = new(true);
    readonly HotkeyBox _pKey = new();
    readonly NCheck _pToggle = new() { Text = Loc.T("Повторное нажатие — вернуть цвета, как были", "Press again to bring the previous colors back") };
    Label _pKeyWarn = null!;
    NPanel _pEdit = null!;

    // keys
    readonly Dictionary<string, Label> _actWarn = new();

    static NSlider Sl(int min, int max, int def) => new() { Minimum = min, Maximum = max, DefaultValue = def, Value = def };

    public MainForm(AppContext app)
    {
        _app = app;
        AutoScaleMode = AutoScaleMode.None; // see "size and scaling"
        Text = "DeskColor";
        FormBorderStyle = FormBorderStyle.None;
        ClientSize = new Size(W, H);
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = T.WinBot; ForeColor = T.Text; Font = T.Body;
        DoubleBuffered = true;
        try { Icon = Icon.ExtractAssociatedIcon(Environment.ProcessPath!); } catch { }

        BuildChrome();
        _pages.Add(ColorPage()); _pages.Add(ProfilesPage()); _pages.Add(KeysPage()); _pages.Add(SettingsPage());
        foreach (var p in _pages) Controls.Add(p);
        Remember(this, null);
        _tabs.SelectedIndexChanged += (_, _) => ShowPage(_tabs.SelectedIndex);
        ShowPage(0);

        _save.Tick += (_, _) => { _save.Stop(); E.Save(); };
        ReloadDisplays();
        ReloadProfiles();
        UpdateKeyWarnings();

        // Global hotkeys are off while a hotkey field waits for keys. They must work again as soon as the window
        // loses focus or hides, otherwise a fresh hotkey does nothing until the field is left.
        void Waiting(bool on) { if (ActiveControl is HotkeyBox) { if (on) _app.SuspendHotkeys(); else _app.RegisterHotkeys(); } }
        Activated += (_, _) => { FitDisplay(); Waiting(true); };
        Deactivate += (_, _) => Waiting(false);
        VisibleChanged += (_, _) => Waiting(Visible);
    }

    protected override bool ShowWithoutActivation => E.Demo;
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public int OpenTab { get => _tabs.SelectedIndex; set => _tabs.SelectedIndex = value; }

    void ShowPage(int i) { for (int k = 0; k < _pages.Count; k++) _pages[k].Visible = k == i; }

    // ================= size and scaling =================
    // Every number in this file is a pixel at 100 % Windows scaling. The constructor builds the window with them as they are,
    // Remember() notes where everything is, and Arrange() multiplies it for the display the window is on. WinForms' own scaling
    // is off: it does not know about list rows, painted text and strips that are as wide as their text.
    const int W = 1000, H = 680, HeaderHeight = 132, RowHeight = 40, Spare = 8; // Spare: free space under the lowest control of a tab
    public float Sc { get; private set; } = 1;
    int Px(float v) => (int)MathF.Round(v * Sc);

    readonly List<(Control c, Rectangle at, Font? font)> _plan = new();
    readonly List<Action> _rightAligned = new(); // things that end at a right edge and are as wide as their text
    bool _arranged;
    Size? _dragged; // its size when the mouse took the window

    void Remember(Control parent, NPage? page)
    {
        foreach (Control c in parent.Controls)
        {
            var font = c is Panel ? null : c.Font;
            if (c is not NPage) _plan.Add((c, c.Bounds, font));
            if (font != null)
            {
                // A control gets its window handle when its tab is first shown. If this display is not scaled like the main one,
                // WinForms enlarges the font at that moment, on top of ours.
                c.HandleCreated += (_, _) => SetFont(c, font);
                c.Enter += (_, _) => page?.Reveal(c);
                // Windows' own lists and edit boxes keep the wheel for themselves, even with nothing to scroll in them.
                if (c is ListBox or TextBox) c.MouseWheel += (_, e) => { if (ShowsAll(c)) page?.Wheel(e); };
            }
            Remember(c, c as NPage ?? page);
        }
    }

    static bool ShowsAll(Control c) => c is ListBox l ? l.Items.Count * l.ItemHeight <= l.Height
        : c is not TextBox t || (t.GetLineFromCharIndex(t.TextLength) + 1) * t.Font.Height <= t.Height;

    void SetFont(Control c, Font font) => c.Font = T.At(font, Sc, pixels: c is TextBox or NValue);

    void Arrange(float scale)
    {
        Sc = scale; _arranged = true;
        _bg?.Dispose(); _bg = null;
        foreach (var (c, at, font) in _plan)
        {
            if (font != null) SetFont(c, font);
            var r = Rectangle.FromLTRB(Px(at.Left), Px(at.Top), Px(at.Right), Px(at.Bottom));
            if (c is TextBox) continue; // NField places its box itself
            if (c is Label { AutoSize: true }) c.Location = r.Location;
            else c.Bounds = r;
            if (c is NSegments s) s.Fit();
            if (c is ListBox list) list.ItemHeight = Px(RowHeight);
        }
        foreach (var place in _rightAligned) place();
        foreach (var page in _pages) page.Placed(Px(_plan.Where(p => p.c.Parent == page).Max(p => p.at.Bottom) + Spare));
    }

    /// <summary>
    /// Gives the window the scaling and the size for the display it is on. It never gets larger than the free part of the screen:
    /// when it is too wide everything is drawn a little smaller, when it is too high the tabs scroll.
    /// </summary>
    /// <param name="at">Where the window is or goes to.</param>
    /// <param name="center">Puts it in the middle of the display instead.</param>
    /// <param name="whole">Nothing of it may stick out of the screen.</param>
    void Place(Rectangle at, bool center = false, bool whole = false)
    {
        if (WindowState != FormWindowState.Normal) return; // minimized: Activated comes here again
        var free = Desk.Free(at);
        // The lower limits are for the moment when Windows switches displays and names one without any size.
        float scale = Math.Clamp(free.Width / (float)W, .5f, DeviceDpi / 96f);
        if (scale != Sc || !_arranged) Arrange(scale);
        var size = new Size(Px(W), Math.Clamp(free.Height, Px(240), Px(H)));
        var p = at.Location;
        if (center) p = new Point(free.X + (free.Width - size.Width) / 2, free.Y + (free.Height - size.Height) / 2);
        else if (_dragged == null) // under the mouse it must not jump
        {
            // A window with a new size has to be all visible. One that was only moved may stick out where the user put it,
            // but the title bar stays within reach, also after its display was switched off.
            var bar = new Rectangle(p.X, p.Y, size.Width, Px(40));
            bar.Intersect(Desk.Free(bar));
            if (whole || size != Size || bar.Width < Px(120) || bar.Height < Px(20))
                p = new Point(Math.Clamp(p.X, free.Left, Math.Max(free.Left, free.Right - size.Width)), Math.Clamp(p.Y, free.Top, Math.Max(free.Top, free.Bottom - size.Height)));
        }
        Bounds = new Rectangle(p, size);
        foreach (var page in _pages) page.SetBounds(0, Px(HeaderHeight), size.Width, size.Height - Px(HeaderHeight));
    }

    /// <summary>Checks scaling and size again, after displays, their resolution or the taskbar may have changed.</summary>
    public void FitDisplay() { if (IsHandleCreated) Place(Bounds); }

    // Windows raises these two around dragging as well.
    protected override void OnResizeBegin(EventArgs e) { _dragged = Size; base.OnResizeBegin(e); }
    protected override void OnResizeEnd(EventArgs e)
    {
        bool other = _dragged != Size; // dropped on a display with other scaling
        _dragged = null;
        Place(Bounds, whole: other);
        base.OnResizeEnd(e);
    }

    // Moved to a display with other scaling, or the scaling was changed in Windows.
    protected override void OnDpiChanged(DpiChangedEventArgs e)
    {
        e.Cancel = true; // WinForms leaves the sizes alone
        base.OnDpiChanged(e);
        _arranged = false; // but it has given every control another font already
        Place(e.SuggestedRectangle);
    }
    // Windows asks for the new size first, to keep the title bar under the mouse.
    protected override bool OnGetDpiScaledSize(int oldDpi, int newDpi, ref Size size)
    {
        size = new Size(W * newDpi / 96, H * newDpi / 96);
        return true;
    }

    protected override void OnMouseWheel(MouseEventArgs e) { _pages[OpenTab].Wheel(e); base.OnMouseWheel(e); }

    // ================= window chrome =================
    protected override CreateParams CreateParams
    {
        get
        {
            var cp = base.CreateParams;
            cp.Style |= 0x20000;              // WS_MINIMIZEBOX: taskbar minimise/restore
            cp.ClassStyle |= 0x20000;         // CS_DROPSHADOW
            cp.ExStyle |= 0x02000000;         // WS_EX_COMPOSITED: no flicker
            return cp;
        }
    }

    [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr h, int a, ref int v, int s);
    [DllImport("user32.dll")] static extern bool ReleaseCapture();
    [DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr h, int m, IntPtr w, IntPtr l);

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        int round = 2, dark = 1;
        DwmSetWindowAttribute(Handle, 33, ref round, 4); // rounded corners (Win 11)
        DwmSetWindowAttribute(Handle, 20, ref dark, 4);
        Place(Bounds, center: StartPosition == FormStartPosition.CenterScreen);
        StartPosition = FormStartPosition.Manual;
    }

    void BuildChrome()
    {
        var close = new NTitleButton { Close = true, Location = new Point(1000 - 46, 0) };
        close.Click += (_, _) => Close();
        var min = new NTitleButton { Location = new Point(1000 - 92, 0) };
        min.Click += (_, _) => WindowState = FormWindowState.Minimized;
        Controls.Add(close); Controls.Add(min);
        var title = T.Lbl(this, "DeskColor  ·  " + Loc.T("для видеокарт NVIDIA", "for NVIDIA graphics cards"), T.Semi, T.Text2, 44, 10);
        title.MouseDown += Drag;

        T.Lbl(this, Loc.T("Цвет рабочего стола", "Desktop color"), T.H1, T.Text, 22, 54);
        _statusDot.Location = new Point(22, 96); Controls.Add(_statusDot);
        _status = T.Lbl(this, "", T.Small, T.Text2, 44, 95);

        _tabs.SetItems(new[] { Loc.T("Цвет", "Color"), Loc.T("Профили", "Profiles"), Loc.T("Клавиши", "Hotkeys"), Loc.T("Настройки", "Settings") }, 0);
        _tabs.Top = 62;
        _rightAligned.Add(() => _tabs.Left = Px(1000 - 24) - _tabs.Width);
        Controls.Add(_tabs);
    }

    void Drag(object? s, MouseEventArgs e)
    {
        if (e.Button != MouseButtons.Left) return;
        ReleaseCapture(); SendMessage(Handle, 0xA1, 2, IntPtr.Zero);
    }
    protected override void OnMouseDown(MouseEventArgs e) { if (e.Y < Px(40)) Drag(this, e); base.OnMouseDown(e); }

    protected override void OnResize(EventArgs e) { _bg?.Dispose(); _bg = null; Invalidate(); base.OnResize(e); }

    protected override void OnPaintBackground(PaintEventArgs e)
    {
        if (_bg == null || _bg.Size != ClientSize) { _bg?.Dispose(); _bg = PaintBg(ClientSize); }
        e.Graphics.DrawImage(_bg, 0, 0, _bg.Width, _bg.Height); // with the size: without it GDI+ converts between the dpi of picture and screen
    }

    Bitmap PaintBg(Size sz)
    {
        var bmp = new Bitmap(Math.Max(1, sz.Width), Math.Max(1, sz.Height));
        using var g = Graphics.FromImage(bmp);
        T.Hq(g);
        var r = new Rectangle(Point.Empty, sz);
        using (var b = new LinearGradientBrush(r, T.WinTop, T.WinBot, 90f)) g.FillRectangle(b, r);
        void Aura(float cx, float cy, float rx, float ry, Color c)
        {
            using var p = new GraphicsPath(); p.AddEllipse(cx - rx, cy - ry, rx * 2, ry * 2);
            using var pb = new PathGradientBrush(p) { CenterColor = c, SurroundColors = new[] { Color.FromArgb(0, c) } };
            g.FillPath(pb, p);
        }
        Aura(sz.Width * .08f, sz.Height * .04f, 520 * Sc, 420 * Sc, T.Aura1);
        Aura(sz.Width * .96f, sz.Height * .96f, 560 * Sc, 480 * Sc, T.Aura2);
        int step = (int)(22 * Sc);
        using (var dot = new SolidBrush(Color.FromArgb(13, 255, 255, 255)))
            for (int y = step / 2; y < sz.Height; y += step)
                for (int x = step / 2; x < sz.Width; x += step) g.FillRectangle(dot, x, y, 1.2f * Sc, 1.2f * Sc);
        // title bar hair line fading to the edges
        float ly = 40 * Sc, line = T.Line(Sc);
        using (var lb = new LinearGradientBrush(new RectangleF(16 * Sc, ly, sz.Width - 32 * Sc, line), Color.Transparent, Color.Transparent, 0f))
        {
            lb.InterpolationColors = new ColorBlend { Colors = new[] { Color.Transparent, T.Hair, T.Hair, Color.Transparent }, Positions = new[] { 0f, .2f, .8f, 1f } };
            g.FillRectangle(lb, 16 * Sc, ly, sz.Width - 32 * Sc, line);
        }
        // app icon: three colour discs
        Color[] cs = { Color.FromArgb(230, 255, 90, 90), Color.FromArgb(230, 80, 230, 120), Color.FromArgb(230, 80, 150, 255) };
        float ix = 18 * Sc, iy = 12 * Sc, d = 10 * Sc;
        for (int i = 0; i < 3; i++) using (var b = new SolidBrush(cs[i])) g.FillEllipse(b, ix + new[] { 0, 6, 3 }[i] * Sc, iy + new[] { 0, 0, 5 }[i] * Sc, d, d);
        // window edge
        using (var eb = T.Edge(new RectangleF(0, 0, sz.Width, sz.Height))) using (var pen = new Pen(eb, line))
        using (var path = T.Round(T.Rim(r, Sc), 8 * Sc)) g.DrawPath(pen, path);
        return bmp;
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        E.Save();
        if (e.CloseReason == CloseReason.UserClosing)
        {
            e.Cancel = true;
            if (E.S.CloseToTray) Hide(); else _app.ExitApp();
        }
        base.OnFormClosing(e);
    }

    void UpdateStatus()
    {
        var prof = E.S.Profiles.FirstOrDefault(p => p.Id == E.S.ActiveProfileId)?.Name ?? Loc.T("нет", "none");
        bool nv = NvApi.Available && E.Displays.Any(d => d.Nv != IntPtr.Zero);
        string card = nv || !NvApi.Available ? NvApi.Status : Loc.T("к этой карте не подключён ни один монитор", "no display is connected to this card");
        _statusDot.Color = nv ? T.Ok : T.Warn; _statusDot.Invalidate();
        _status.Text = $"NVIDIA: {card}  ·  {Loc.T("мониторов", "displays")}: {E.Displays.Count}  ·  {Loc.T("профиль", "profile")}: {prof}";
    }

    /// <summary>What the NVIDIA part can do for this display.</summary>
    static string NvNote(DisplayInfo d) =>
        d.Nv != IntPtr.Zero ? Loc.T("Интенсивность 50% — как у драйвера по умолчанию, 0% — чёрно-белое изображение.",
                                    "Vibrance 50% is the driver default, 0% is a black and white picture.")
        : NvApi.Available ? Loc.T($"Этот монитор подключён не к видеокарте NVIDIA ({d.Adapter}): интенсивность и оттенок для него не работают.",
                                  $"This display is not connected to the NVIDIA card ({d.Adapter}): vibrance and hue do not work for it.")
        : Loc.T($"DeskColor сделан для видеокарт NVIDIA ({NvApi.Status}). Интенсивность и оттенок здесь не работают, остальное меняет сама Windows.",
                $"DeskColor is made for NVIDIA graphics cards ({NvApi.Status}). Vibrance and hue do not work here, the rest goes through Windows.");

    static NPanel Box(Control page, int x, int y, int w, int h) { var p = new NPanel { Location = new Point(x, y), Size = new Size(w, h) }; page.Controls.Add(p); return p; }
    static NButton Btn(Control parent, string text, int x, int y, int w, EventHandler h, bool primary = false)
    {
        var b = new NButton { Text = text, Primary = primary, Location = new Point(x - (primary ? 6 : 0), y - (primary ? 6 : 0)), Size = new Size(w + (primary ? 12 : 0), 44 + (primary ? 12 : 0)) };
        b.Click += h; parent.Controls.Add(b); return b;
    }

    // ================= colour =================
    NPage ColorPage()
    {
        var page = new NPage();
        var pd = Box(page, 24, 0, 952, 98);
        T.Lbl(pd, Loc.T("Дисплей", "Display"), T.Mono, T.Text2, 18, 14);
        _display.Location = new Point(18, 40); pd.Controls.Add(_display);
        _display.SelectedIndexChanged += (_, _) => { if (!_loading && Cur() is { } d) { E.S.SelectedDisplay = d.Key; ReloadValues(); } };

        var pc = Box(page, 24, 110, 560, 300);
        T.Lbl(pc, Loc.T("Яркость, контрастность, гамма", "Brightness, contrast, gamma"), T.H2, T.Text, 18, 14);
        _channel.SetItems(new[] { Loc.T("Все каналы", "All channels"), Loc.T("Красный", "Red"), Loc.T("Зелёный", "Green"), Loc.T("Синий", "Blue") }, 0);
        _channel.Location = new Point(18, 52); pc.Controls.Add(_channel);
        _channel.SelectedIndexChanged += (_, _) => ReloadValues();
        int y = 112;
        Row(pc, Loc.T("Яркость", "Brightness"), _bright, _vBright, ref y, 360);
        Row(pc, Loc.T("Контрастность", "Contrast"), _contrast, _vContrast, ref y, 360);
        Row(pc, Loc.T("Гамма", "Gamma"), _gamma, _vGamma, ref y, 360);
        T.Lbl(pc, Loc.T("Двойной щелчок по ползунку — стандартное значение", "Double-click a slider for the default value"), T.Mono, T.Text3, 18, 262);

        var pn = Box(page, 596, 110, 380, 300);
        T.Lbl(pn, Loc.T("Только NVIDIA", "NVIDIA only"), T.H2, T.Text, 18, 14);
        T.Lbl(pn, Loc.T("Для всех каналов сразу", "For all channels at once"), T.Small, T.Text2, 18, 42);
        y = 112;
        T.Lbl(pn, Loc.T("Цифровая интенсивность", "Digital vibrance"), T.Body, T.Text2, 18, y - 26);
        _vib.Location = new Point(10, y - 2); _vib.Size = new Size(280, 28); pn.Controls.Add(_vib);
        _vVib.Location = new Point(300, y - 2); pn.Controls.Add(_vVib);
        _vib.ValueChanged += (_, _) => OnSlider();
        y += 76;
        T.Lbl(pn, Loc.T("Оттенок", "Hue"), T.Body, T.Text2, 18, y - 26);
        _hue.Location = new Point(10, y - 2); _hue.Size = new Size(280, 28); pn.Controls.Add(_hue);
        _vHue.Location = new Point(300, y - 2); pn.Controls.Add(_vHue);
        _hue.ValueChanged += (_, _) => OnSlider();
        _nvNote = T.Lbl(pn, "", T.Small, T.Text2, 18, 234, 346, 58);

        Btn(page, Loc.T("Восстановить этот дисплей", "Reset this display"), 24, 424, 250, (_, _) =>
        {
            if (Cur() is not { } d) return;
            E.S.Current[d.Key] = new DisplayColor(); E.S.ActiveProfileId = null;
            E.Apply(d, true); E.Save(); ReloadValues(); UpdateStatus();
        });
        Btn(page, Loc.T("Сбросить все дисплеи", "Reset all displays"), 286, 424, 220, (_, _) => E.Reset());
        _rampWarn = T.Lbl(page, "", T.Small, T.Warn, 524, 420, 452, 58);
        return page;
    }

    void Row(Control p, string name, NSlider s, NValue v, ref int y, int sw)
    {
        T.Lbl(p, name, T.Body, T.Text2, 18, y + 3);
        s.Location = new Point(150, y); s.Size = new Size(sw - 50, 28); p.Controls.Add(s);
        v.Location = new Point(150 + sw - 40, y); p.Controls.Add(v);
        s.ValueChanged += (_, _) => OnSlider();
        y += 44;
    }

    DisplayInfo? Cur() => _display.SelectedIndex >= 0 && _display.SelectedIndex < E.Displays.Count ? E.Displays[_display.SelectedIndex] : null;

    public void ReloadDisplays()
    {
        if (InvokeRequired) { BeginInvoke(ReloadDisplays); return; }
        _loading = true;
        var sel = E.Displays.FindIndex(d => d.Key == E.S.SelectedDisplay);
        if (sel < 0) sel = Math.Max(0, E.Displays.FindIndex(d => d.Primary));
        _display.SetItems(E.Displays.Select((d, i) => $"{i + 1}.  {d.Title}{(d.Primary ? Loc.T("  · основной", "  · main") : "")}"), sel);
        _loading = false;
        ReloadValues();
    }

    public void ReloadValues()
    {
        if (InvokeRequired) { BeginInvoke(ReloadValues); return; }
        UpdateStatus();
        _profiles.Invalidate();
        if (Cur() is not { } d) return;
        _loading = true;
        var c = E.Get(d.Key);
        var ch = c.Ch(_channel.SelectedIndex);
        _bright.Value = (int)Math.Round(ch.Brightness);
        _contrast.Value = (int)Math.Round(ch.Contrast);
        _gamma.Value = (int)Math.Round(ch.Gamma * 100);
        _vib.Value = c.Vibrance;
        _hue.Value = c.Hue;
        bool nv = d.Nv != IntPtr.Zero;
        _vib.Enabled = _hue.Enabled = nv;
        _nvNote.Text = NvNote(d); _nvNote.ForeColor = nv ? T.Text2 : T.Warn;
        _loading = false;
        UpdateValues();
        ShowRampWarning(d);
    }

    void ShowRampWarning(DisplayInfo d) => _rampWarn.Text = !E.RampRefused(d.Key) ? "" : Loc.T(
        "Эти цвета не держатся: значение слишком сильное для Windows, включён HDR или свои цвета ставит другая программа. Ограничение Windows снимается во вкладке «Настройки».",
        "These colors do not stay: the value is too strong for Windows, HDR is on, or another program sets its own colors. The Windows limit can be removed on the Settings tab.");

    void UpdateValues()
    {
        _vBright.Text = _bright.Value + "%";
        _vContrast.Text = _contrast.Value + "%";
        _vGamma.Text = (_gamma.Value / 100.0).ToString("0.00");
        _vVib.Text = _vib.Value + "%";
        _vHue.Text = _hue.Value + "°";
    }

    void OnSlider()
    {
        UpdateValues();
        if (_loading || Cur() is not { } d) return;
        var c = E.Get(d.Key);
        var ch = c.Ch(_channel.SelectedIndex);
        ch.Brightness = _bright.Value; ch.Contrast = _contrast.Value; ch.Gamma = _gamma.Value / 100.0;
        c.Vibrance = _vib.Value; c.Hue = _hue.Value;
        E.Apply(d);
        ShowRampWarning(d);
        _save.Stop(); _save.Start();
    }

    // ================= profiles =================
    Profile? CurProfile() => _profiles.SelectedIndex >= 0 && _profiles.SelectedIndex < E.S.Profiles.Count ? E.S.Profiles[_profiles.SelectedIndex] : null;

    NPage ProfilesPage()
    {
        var page = new NPage();
        var pl = Box(page, 24, 0, 320, 490);
        T.Lbl(pl, Loc.T("Профили", "Profiles"), T.H2, T.Text, 18, 14);
        T.Lbl(pl, Loc.T("Двойной щелчок — применить", "Double-click to apply"), T.Small, T.Text2, 18, 42);
        _profiles.Location = new Point(12, 76); _profiles.Size = new Size(296, 330); _profiles.ItemHeight = RowHeight;
        _profiles.DrawItem += DrawProfile;
        _profiles.SelectedIndexChanged += (_, _) => { LoadProfileEditor(); _profiles.Invalidate(); };
        _profiles.DoubleClick += (_, _) => { if (CurProfile() is { } pr) E.ApplyProfile(pr, false); };
        pl.Controls.Add(_profiles);
        Btn(pl, Loc.T("Новый", "New"), 12, 422, 140, (_, _) =>
        {
            var pr = new Profile { Name = Loc.T("Профиль ", "Profile ") + (E.S.Profiles.Count + 1) };
            E.SaveToProfile(pr);
            E.S.Profiles.Add(pr);
            AfterProfilesChanged(); _profiles.SelectedIndex = _profiles.Items.Count - 1;
        });
        Btn(pl, Loc.T("Удалить", "Delete"), 164, 422, 144, (_, _) =>
        {
            if (CurProfile() is not { } pr) return;
            if (MessageBox.Show(Loc.T($"Удалить профиль «{pr.Name}»?", $"Delete the profile \"{pr.Name}\"?"), "DeskColor", MessageBoxButtons.YesNo) != DialogResult.Yes) return;
            E.S.Profiles.Remove(pr); if (E.S.ActiveProfileId == pr.Id) E.S.ActiveProfileId = null;
            AfterProfilesChanged();
        });

        var ed = _pEdit = Box(page, 356, 0, 620, 490);
        T.Lbl(ed, Loc.T("Настройки профиля", "Profile settings"), T.H2, T.Text, 18, 14);
        T.Lbl(ed, Loc.T("«Новый» берёт текущие цвета со вкладки «Цвет»", "\"New\" takes the current colors from the Color tab"), T.Small, T.Text2, 18, 42);
        T.Lbl(ed, Loc.T("Название", "Name"), T.Body, T.Text2, 18, 92);
        _pName.Location = new Point(200, 82); _pName.Size = new Size(400, 40); ed.Controls.Add(_pName);
        _pName.Box.TextChanged += (_, _) => { if (!_loading && CurProfile() is { } pr) { pr.Name = _pName.Box.Text; _profiles.Invalidate(); _app.BuildTrayMenu(); E.Save(); UpdateStatus(); } };
        T.Lbl(ed, Loc.T("Горячая клавиша", "Hotkey"), T.Body, T.Text2, 18, 144);
        _pKey.Location = new Point(200, 136); _pKey.Size = new Size(240, 36); ed.Controls.Add(_pKey);
        _pKeyWarn = T.Lbl(ed, "", T.Small, T.Warn, 452, 144);
        HookBox(_pKey, () => { if (CurProfile() is { } pr) pr.Hotkey = _pKey.Value; });
        _pToggle.Location = new Point(200, 184); _pToggle.Size = new Size(400, 28); ed.Controls.Add(_pToggle);
        _pToggle.CheckedChanged += (_, _) => { if (!_loading && CurProfile() is { } pr) { pr.Toggle = _pToggle.Checked; E.Save(); } };
        T.Lbl(ed, Loc.T("Включать сам в программах", "Turn on by itself in these programs"), T.Body, T.Text2, 18, 236, 170, 44);
        _pApps.Location = new Point(200, 230); _pApps.Size = new Size(400, 76); ed.Controls.Add(_pApps);
        _pApps.Box.Leave += (_, _) => SaveApps();
        T.Lbl(ed, Loc.T("Имена .exe через запятую: cs2.exe, dota2.exe. Пока игра в фокусе — профиль включён, свернули — цвета возвращаются.",
              "Names of .exe files, separated by commas: cs2.exe, dota2.exe. The profile is on while the game is in front; leave the game and the colors come back."), T.Small, T.Text2, 200, 314, 400, 76);
        Btn(ed, Loc.T("Применить профиль", "Apply profile"), 200, 422, 190, (_, _) => { if (CurProfile() is { } pr) E.ApplyProfile(pr, false); }, primary: true);
        Btn(ed, Loc.T("Записать текущие цвета", "Save current colors"), 402, 422, 198, (_, _) =>
        {
            if (CurProfile() is not { } pr) return;
            E.SaveToProfile(pr); E.Save();
            E.ShowOsd(pr.Name, Loc.T("текущие цвета сохранены", "current colors saved"));
        });
        return page;
    }

    void DrawProfile(object? s, DrawItemEventArgs e)
    {
        var g = e.Graphics; T.Hq(g);
        using (var bg = new SolidBrush(T.ListBg)) g.FillRectangle(bg, e.Bounds);
        if (e.Index < 0 || e.Index >= E.S.Profiles.Count) return;
        var p = E.S.Profiles[e.Index];
        float sc = Sc;
        var r = new RectangleF(e.Bounds.X + 2 * sc, e.Bounds.Y + 3 * sc, e.Bounds.Width - 4 * sc, e.Bounds.Height - 6 * sc);
        if ((e.State & DrawItemState.Selected) != 0) T.Panel(g, r, 10 * sc, T.Ghost, T.Ghost, sc);
        bool active = p.Id == E.S.ActiveProfileId;
        if (active) using (var b = new SolidBrush(T.Ok)) g.FillEllipse(b, r.X + 12 * sc, r.Y + r.Height / 2 - 4 * sc, 8 * sc, 8 * sc);
        TextRenderer.DrawText(g, p.Name, T.At(T.Semi, sc), new Rectangle((int)(r.X + 28 * sc), (int)r.Y, (int)(r.Width - 28 * sc), (int)r.Height), T.Text, TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
        if (p.Hotkey is { Vk: > 0 } h)
            TextRenderer.DrawText(g, h.ToString(), T.At(T.Mono, sc), new Rectangle((int)r.X, (int)r.Y, (int)(r.Width - 10 * sc), (int)r.Height), T.Text3, TextFormatFlags.VerticalCenter | TextFormatFlags.Right);
    }

    void SaveApps()
    {
        if (CurProfile() is not { } pr) return;
        pr.Apps = _pApps.Box.Text.Split(new[] { ',', ';', '\n', '\r' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToList();
        E.Save();
    }

    void LoadProfileEditor()
    {
        var pr = CurProfile();
        _pEdit.Enabled = pr != null;
        _loading = true;
        _pName.Box.Text = pr?.Name ?? "";
        _pKey.Value = pr?.Hotkey;
        _pToggle.Checked = pr?.Toggle ?? true;
        _pApps.Box.Text = pr == null ? "" : string.Join(", ", pr.Apps);
        _loading = false;
        UpdateKeyWarnings();
    }

    void ReloadProfiles()
    {
        var sel = CurProfile()?.Id;
        _profiles.Items.Clear();
        foreach (var pr in E.S.Profiles) _profiles.Items.Add(pr.Id);
        var idx = E.S.Profiles.FindIndex(x => x.Id == sel);
        if (idx < 0 && _profiles.Items.Count > 0) idx = 0;
        _profiles.SelectedIndex = idx;
        LoadProfileEditor();
    }

    void AfterProfilesChanged() { E.Save(); _app.RegisterHotkeys(); _app.BuildTrayMenu(); ReloadProfiles(); UpdateStatus(); }

    // ================= keys =================
    void HookBox(HotkeyBox b, Action set)
    {
        b.Enter += (_, _) => _app.SuspendHotkeys();
        b.Leave += (_, _) => _app.RegisterHotkeys();
        b.ValueChanged += () => { set(); E.Save(); _app.RegisterHotkeys(); _app.SuspendHotkeys(); _profiles.Invalidate(); UpdateKeyWarnings(); };
    }

    NPage KeysPage()
    {
        var page = new NPage();
        var pk = Box(page, 24, 0, 620, 532);
        T.Lbl(pk, Loc.T("Горячие клавиши", "Hotkeys"), T.H2, T.Text, 18, 14);
        T.Lbl(pk, Loc.T("Щёлкните поле и нажмите сочетание. Backspace / Del / Esc — убрать.\n«+ / −» меняют монитор, на котором сейчас игра или активное окно.",
              "Click a field and press a combination. Backspace / Del / Esc clears it.\n\"+ / −\" change the display with the game or the active window."), T.Small, T.Text2, 18, 42, 590, 40);
        int y = 92;
        foreach (var (id, label) in Engine.Actions)
        {
            T.Lbl(pk, label, T.Body, T.Text2, 18, y + 6);
            var box = new HotkeyBox { Location = new Point(250, y), Size = new Size(220, 34), Value = E.S.Keys.GetValueOrDefault(id) };
            HookBox(box, () => { if (box.Value == null) E.S.Keys.Remove(id); else E.S.Keys[id] = box.Value; });
            pk.Controls.Add(box);
            _actWarn[id] = T.Lbl(pk, "", T.Small, T.Warn, 480, y + 7);
            y += 36;
        }

        var ps = Box(page, 656, 0, 320, 300);
        T.Lbl(ps, Loc.T("Шаг «+ / −»", "Step of \"+ / −\""), T.H2, T.Text, 18, 14);
        int sy = 70;
        void Step(string name, int min, int max, int val, Func<int, string> fmt, Action<int> set)
        {
            T.Lbl(ps, name, T.Body, T.Text2, 18, sy);
            var s = new NSlider { Minimum = min, Maximum = max, DefaultValue = val, Location = new Point(10, sy + 26), Size = new Size(220, 28) };
            s.Value = val;
            var v = new NValue { Location = new Point(240, sy + 26), Text = fmt(val) };
            s.ValueChanged += (_, _) => { v.Text = fmt(s.Value); set(s.Value); _save.Stop(); _save.Start(); };
            ps.Controls.Add(s); ps.Controls.Add(v);
            sy += 72;
        }
        Step(Loc.T("Гамма", "Gamma"), 1, 50, (int)Math.Round(E.S.GammaStep * 100), v => (v / 100.0).ToString("0.00"), v => E.S.GammaStep = v / 100.0);
        Step(Loc.T("Яркость и контрастность", "Brightness and contrast"), 1, 25, E.S.PercentStep, v => v + "%", v => E.S.PercentStep = v);
        Step(Loc.T("Цифровая интенсивность", "Digital vibrance"), 1, 25, E.S.VibranceStep, v => v + "%", v => E.S.VibranceStep = v);
        return page;
    }

    void UpdateKeyWarnings()
    {
        string busy = Loc.T("уже занято", "already in use"); // by another program or by another action here
        foreach (var (id, w) in _actWarn) w.Text = _app.FailedKeys.Contains("act:" + id) ? busy : "";
        _pKeyWarn.Text = CurProfile() is { } pr && _app.FailedKeys.Contains("prof:" + pr.Id) ? busy : "";
    }

    // ================= settings =================
    NPage SettingsPage()
    {
        var page = new NPage();
        var pb = Box(page, 24, 0, 952, 250);
        T.Lbl(pb, Loc.T("Поведение", "Behavior"), T.H2, T.Text, 18, 14);
        var lang = new NSegments { Top = 14 }; pb.Controls.Add(lang);
        lang.SetItems(new[] { "English", "Русский" }, Loc.En ? 0 : 1);
        lang.SelectedIndexChanged += (_, _) => _app.SetLanguage(lang.SelectedIndex == 1 ? "ru" : "en");
        var langName = T.Lbl(pb, Loc.T("Язык / Language", "Language"), T.Body, T.Text2, 0, 23, 160, 22); langName.TextAlign = ContentAlignment.MiddleRight;
        _rightAligned.Add(() => { lang.Left = Px(952 - 18) - lang.Width; langName.Left = lang.Left - Px(176); });
        int y = 58;
        void Chk(string t, bool v, Action<bool> set)
        {
            var c = new NCheck { Text = t, Checked = v, Location = new Point(18, y), Size = new Size(900, 28) };
            c.CheckedChanged += (_, _) => { set(c.Checked); E.Save(); };
            pb.Controls.Add(c); y += 36;
        }
        Chk(Loc.T("Запускать вместе с Windows (свёрнутой в трей)", "Start with Windows (hidden in the tray)"), E.S.StartWithWindows, v => { E.S.StartWithWindows = v; E.SetAutostart(v); });
        Chk(Loc.T("Крестик сворачивает в трей (выход — через значок в трее)", "The close button hides the window in the tray (to quit, right-click the tray icon)"), E.S.CloseToTray, v => E.S.CloseToTray = v);
        Chk(Loc.T("Показывать надпись на экране при переключении", "Show a notice on the screen when the colors change"), E.S.ShowOsd, v => E.S.ShowOsd = v);
        Chk(Loc.T("Следить и возвращать цвета, если их сбросила игра или Windows", "Watch the colors and bring them back if a game or Windows resets them"), E.S.KeepApplied, v => E.S.KeepApplied = v);
        Chk(Loc.T("При выходе из программы сбрасывать цвета на стандартные", "Reset the colors to default when the program exits"), E.S.ResetOnExit, v => E.S.ResetOnExit = v);

        var pg = Box(page, 24, 262, 952, 130);
        T.Lbl(pg, Loc.T("Диапазон гаммы Windows", "Windows gamma range"), T.H2, T.Text, 18, 14);
        bool unlocked = E.GammaRangeUnlocked();
        var dot = new NDot { Color = unlocked ? T.Ok : T.Warn, Location = new Point(16, 50) }; pg.Controls.Add(dot);
        T.Lbl(pg, unlocked ? Loc.T("Расширенный диапазон включён", "The extended range is on")
                       : Loc.T("Стандартный: очень сильные значения гаммы и яркости Windows может не принять", "Standard: Windows may refuse very strong gamma and brightness values"),
              T.Small, T.Text2, 40, 49, 470, 44);
        Btn(pg, Loc.T("Снять ограничение (нужны права администратора)", "Remove the limit (needs administrator rights)"), 520, 40, 410, (_, _) =>
        {
            try
            {
                var psi = new System.Diagnostics.ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "reg.exe"),
                    @"add ""HKLM\SOFTWARE\Microsoft\Windows NT\CurrentVersion\ICM"" /v GdiIcmGammaRange /t REG_DWORD /d 256 /f")
                { UseShellExecute = true, Verb = "runas", WindowStyle = System.Diagnostics.ProcessWindowStyle.Hidden };
                System.Diagnostics.Process.Start(psi)?.WaitForExit();
                MessageBox.Show(E.GammaRangeUnlocked() ? Loc.T("Готово. Перезагрузите компьютер, чтобы это заработало.", "Done. Restart the computer for this to take effect.")
                                                       : Loc.T("Не получилось записать настройку.", "The setting could not be written."), "DeskColor");
            }
            catch { MessageBox.Show(Loc.T("Отменено.", "Cancelled."), "DeskColor"); }
        });

        T.Lbl(page, $"DeskColor {typeof(MainForm).Assembly.GetName().Version?.ToString(3)}  ·  " +
                    string.Join(";  ", E.Displays.Select(d => $"{d.Title}: {d.Adapter}")), T.Mono, T.Text3, 28, 408, 940, 18).AutoEllipsis = true;
        T.Lbl(page, Loc.T(
            "Программа сделана для видеокарт NVIDIA: интенсивность и оттенок меняет драйвер NVIDIA, и только на мониторах, подключённых к такой карте. " +
            "Яркость, контрастность и гамму меняет Windows.\n" +
            "В режиме HDR Windows может не применять яркость, контрастность и гамму. Надпись на экране не видна в «эксклюзивном» полноэкранном режиме игр. " +
            "«Ночной свет» Windows и другие программы цвета могут спорить с этой.",
            "Made for NVIDIA graphics cards: vibrance and hue go through the NVIDIA driver and work only on displays connected to such a card. " +
            "Brightness, contrast and gamma go through Windows.\n" +
            "With HDR on, Windows may not apply brightness, contrast and gamma. The on-screen notice is not visible over games in exclusive full screen. " +
            "Windows Night light and other color programs can conflict with this one."), T.Small, T.Text2, 28, 432, 700, 96);
        Btn(page, Loc.T("Выйти из программы", "Exit the program"), 756, 484, 220, (_, _) => _app.ExitApp());
        return page;
    }
}
