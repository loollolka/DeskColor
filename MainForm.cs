using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;

namespace DeskColor;

sealed class MainForm : Form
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
    readonly List<Control> _pages = new();

    // colour
    readonly NSegments _display = new(), _channel = new();
    readonly NSlider _bright = Sl(0, 100, 50), _contrast = Sl(0, 100, 50), _gamma = Sl(30, 280, 100), _vib = Sl(0, 100, 50), _hue = Sl(0, 359, 0);
    readonly NValue _vBright = new(), _vContrast = new(), _vGamma = new(), _vVib = new(), _vHue = new();
    Label _rampWarn = null!, _nvNote = null!;

    // profiles
    readonly ListBox _profiles = new() { BorderStyle = BorderStyle.None, BackColor = T.ListBg, ForeColor = T.Text, DrawMode = DrawMode.OwnerDrawFixed, IntegralHeight = false, Font = T.Body };
    readonly NField _pName = new(), _pApps = new(true);
    readonly HotkeyBox _pKey = new();
    readonly NCheck _pToggle = new() { Text = "Повторное нажатие — вернуть цвета, как были" };
    Label _pKeyWarn = null!;
    NPanel _pEdit = null!;

    // keys
    readonly Dictionary<string, Label> _actWarn = new();

    static NSlider Sl(int min, int max, int def) => new() { Minimum = min, Maximum = max, DefaultValue = def, Value = def };

    public MainForm(AppContext app)
    {
        _app = app;
        AutoScaleDimensions = new SizeF(96f, 96f);
        AutoScaleMode = AutoScaleMode.Dpi;
        Text = "DeskColor";
        FormBorderStyle = FormBorderStyle.None;
        ClientSize = new Size(1000, 680);
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = T.WinBot; ForeColor = T.Text; Font = T.Body;
        DoubleBuffered = true;
        try { Icon = Icon.ExtractAssociatedIcon(Environment.ProcessPath!); } catch { }

        BuildChrome();
        _pages.Add(ColorPage()); _pages.Add(ProfilesPage()); _pages.Add(KeysPage()); _pages.Add(SettingsPage());
        foreach (var p in _pages) { p.Location = new Point(0, 132); p.Size = new Size(1000, 548); Controls.Add(p); }
        _tabs.SelectedIndexChanged += (_, _) => ShowPage(_tabs.SelectedIndex);
        ShowPage(0);

        _save.Tick += (_, _) => { _save.Stop(); E.Save(); };
        ReloadDisplays();
        ReloadProfiles();
        UpdateKeyWarnings();
    }

    void ShowPage(int i) { for (int k = 0; k < _pages.Count; k++) _pages[k].Visible = k == i; }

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
    }

    void BuildChrome()
    {
        var close = new NTitleButton { Close = true, Location = new Point(1000 - 46, 0) };
        close.Click += (_, _) => Close();
        var min = new NTitleButton { Location = new Point(1000 - 92, 0) };
        min.Click += (_, _) => WindowState = FormWindowState.Minimized;
        Controls.Add(close); Controls.Add(min);
        var title = T.Lbl(this, "DeskColor", T.Semi, T.Text2, 44, 10);
        title.MouseDown += Drag;

        T.Lbl(this, "Цвет рабочего стола", T.H1, T.Text, 22, 54);
        _statusDot.Location = new Point(22, 96); Controls.Add(_statusDot);
        _status = T.Lbl(this, "", T.Small, T.Text2, 44, 95);

        _tabs.SetItems(new[] { "Цвет", "Профили", "Клавиши", "Настройки" }, 0);
        _tabs.Location = new Point(1000 - 24 - _tabs.Width, 62);
        Controls.Add(_tabs);
    }

    void Drag(object? s, MouseEventArgs e)
    {
        if (e.Button != MouseButtons.Left) return;
        ReleaseCapture(); SendMessage(Handle, 0xA1, 2, IntPtr.Zero);
    }
    protected override void OnMouseDown(MouseEventArgs e) { if (e.Y < LogicalToDeviceUnits(40)) Drag(this, e); base.OnMouseDown(e); }

    protected override void OnResize(EventArgs e) { _bg?.Dispose(); _bg = null; Invalidate(); base.OnResize(e); }

    protected override void OnPaintBackground(PaintEventArgs e)
    {
        if (_bg == null || _bg.Size != ClientSize) { _bg?.Dispose(); _bg = PaintBg(ClientSize); }
        e.Graphics.DrawImage(_bg, 0, 0);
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
        float ly = 40 * Sc;
        using (var lb = new LinearGradientBrush(new RectangleF(16 * Sc, ly, sz.Width - 32 * Sc, 1), Color.Transparent, Color.Transparent, 0f))
        {
            lb.InterpolationColors = new ColorBlend { Colors = new[] { Color.Transparent, T.Hair, T.Hair, Color.Transparent }, Positions = new[] { 0f, .2f, .8f, 1f } };
            g.FillRectangle(lb, 16 * Sc, ly, sz.Width - 32 * Sc, 1);
        }
        // app icon: three colour discs
        Color[] cs = { Color.FromArgb(230, 255, 90, 90), Color.FromArgb(230, 80, 230, 120), Color.FromArgb(230, 80, 150, 255) };
        float ix = 18 * Sc, iy = 12 * Sc, d = 10 * Sc;
        for (int i = 0; i < 3; i++) using (var b = new SolidBrush(cs[i])) g.FillEllipse(b, ix + new[] { 0, 6, 3 }[i] * Sc, iy + new[] { 0, 0, 5 }[i] * Sc, d, d);
        // window edge
        using (var eb = T.Edge(new RectangleF(0, 0, sz.Width, sz.Height))) using (var pen = new Pen(eb, 1f))
        using (var path = T.Round(new RectangleF(.5f, .5f, sz.Width - 1, sz.Height - 1), 8 * Sc)) g.DrawPath(pen, path);
        return bmp;
    }
    float Sc => DeviceDpi / 96f;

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
        var prof = E.S.Profiles.FirstOrDefault(p => p.Id == E.S.ActiveProfileId)?.Name ?? "нет";
        bool nv = NvApi.Available;
        _statusDot.Color = nv ? T.Ok : T.Warn; _statusDot.Invalidate();
        _status.Text = $"NVIDIA: {NvApi.Status}  ·  мониторов: {E.Displays.Count}  ·  профиль: {prof}";
    }

    static Control Page() => new Panel { BackColor = Color.Transparent };
    static NPanel Box(Control page, int x, int y, int w, int h) { var p = new NPanel { Location = new Point(x, y), Size = new Size(w, h) }; page.Controls.Add(p); return p; }
    static NButton Btn(Control parent, string text, int x, int y, int w, EventHandler h, bool primary = false)
    {
        var b = new NButton { Text = text, Primary = primary, Location = new Point(x - (primary ? 6 : 0), y - (primary ? 6 : 0)), Size = new Size(w + (primary ? 12 : 0), 44 + (primary ? 12 : 0)) };
        b.Click += h; parent.Controls.Add(b); return b;
    }

    // ================= colour =================
    Control ColorPage()
    {
        var page = Page();
        var pd = Box(page, 24, 0, 952, 98);
        T.Lbl(pd, "Дисплей", T.Mono, T.Text2, 18, 14);
        _display.Location = new Point(18, 40); pd.Controls.Add(_display);
        _display.SelectedIndexChanged += (_, _) => { if (!_loading && Cur() is { } d) { E.S.SelectedDisplay = d.Key; ReloadValues(); } };

        var pc = Box(page, 24, 110, 560, 300);
        T.Lbl(pc, "Яркость, контрастность, гамма", T.H2, T.Text, 18, 14);
        _channel.SetItems(new[] { "Все каналы", "Красный", "Зелёный", "Синий" }, 0);
        _channel.Location = new Point(18, 52); pc.Controls.Add(_channel);
        _channel.SelectedIndexChanged += (_, _) => ReloadValues();
        int y = 112;
        Row(pc, "Яркость", _bright, _vBright, ref y, 360);
        Row(pc, "Контрастность", _contrast, _vContrast, ref y, 360);
        Row(pc, "Гамма", _gamma, _vGamma, ref y, 360);
        T.Lbl(pc, "Двойной щелчок по ползунку — стандартное значение", T.Mono, T.Text3, 18, 262);

        var pn = Box(page, 596, 110, 380, 300);
        T.Lbl(pn, "NVIDIA", T.H2, T.Text, 18, 14);
        T.Lbl(pn, "Для всех каналов сразу", T.Small, T.Text2, 18, 42);
        y = 112;
        T.Lbl(pn, "Цифровая интенсивность", T.Body, T.Text2, 18, y - 26);
        _vib.Location = new Point(10, y - 2); _vib.Size = new Size(280, 28); pn.Controls.Add(_vib);
        _vVib.Location = new Point(300, y - 2); pn.Controls.Add(_vVib);
        _vib.ValueChanged += (_, _) => OnSlider();
        y += 76;
        T.Lbl(pn, "Оттенок", T.Body, T.Text2, 18, y - 26);
        _hue.Location = new Point(10, y - 2); _hue.Size = new Size(280, 28); pn.Controls.Add(_hue);
        _vHue.Location = new Point(300, y - 2); pn.Controls.Add(_vHue);
        _hue.ValueChanged += (_, _) => OnSlider();
        _nvNote = T.Lbl(pn, "", T.Small, T.Text2, 18, 236, 344, 50);

        Btn(page, "Восстановить этот дисплей", 24, 424, 250, (_, _) =>
        {
            if (Cur() is not { } d) return;
            E.S.Current[d.Key] = new DisplayColor(); E.S.ActiveProfileId = null;
            E.Apply(d, true); E.Save(); ReloadValues(); UpdateStatus();
        });
        Btn(page, "Сбросить все дисплеи", 286, 424, 220, (_, _) => E.Reset());
        _rampWarn = T.Lbl(page, "", T.Small, T.Warn, 524, 424, 452, 50);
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
        _display.SetItems(E.Displays.Select((d, i) => $"{i + 1}.  {d.Name.Trim()}{(d.Primary ? "  · основной" : "")}"), sel);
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
        _nvNote.Text = nv ? "Интенсивность 50% — как у драйвера по умолчанию, 0% — чёрно-белое изображение."
                          : "Недоступно: этот монитор не на видеокарте NVIDIA (" + NvApi.Status + ").";
        _loading = false;
        UpdateValues();
        _rampWarn.Text = E.RampError;
    }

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
        _rampWarn.Text = E.RampError;
        _save.Stop(); _save.Start();
    }

    // ================= profiles =================
    Profile? CurProfile() => _profiles.SelectedIndex >= 0 && _profiles.SelectedIndex < E.S.Profiles.Count ? E.S.Profiles[_profiles.SelectedIndex] : null;

    Control ProfilesPage()
    {
        var page = Page();
        var pl = Box(page, 24, 0, 320, 490);
        T.Lbl(pl, "Профили", T.H2, T.Text, 18, 14);
        T.Lbl(pl, "Двойной щелчок — применить", T.Small, T.Text2, 18, 42);
        _profiles.Location = new Point(12, 76); _profiles.Size = new Size(296, 330); _profiles.ItemHeight = 40;
        _profiles.DrawItem += DrawProfile;
        _profiles.SelectedIndexChanged += (_, _) => { LoadProfileEditor(); _profiles.Invalidate(); };
        _profiles.DoubleClick += (_, _) => { if (CurProfile() is { } pr) E.ApplyProfile(pr, false); };
        pl.Controls.Add(_profiles);
        Btn(pl, "Новый", 12, 422, 140, (_, _) =>
        {
            var pr = new Profile { Name = "Профиль " + (E.S.Profiles.Count + 1) };
            E.SaveToProfile(pr);
            E.S.Profiles.Add(pr);
            AfterProfilesChanged(); _profiles.SelectedIndex = _profiles.Items.Count - 1;
        });
        Btn(pl, "Удалить", 164, 422, 144, (_, _) =>
        {
            if (CurProfile() is not { } pr) return;
            if (MessageBox.Show($"Удалить профиль «{pr.Name}»?", "DeskColor", MessageBoxButtons.YesNo) != DialogResult.Yes) return;
            E.S.Profiles.Remove(pr); if (E.S.ActiveProfileId == pr.Id) E.S.ActiveProfileId = null;
            AfterProfilesChanged();
        });

        var ed = _pEdit = Box(page, 356, 0, 620, 490);
        T.Lbl(ed, "Настройки профиля", T.H2, T.Text, 18, 14);
        T.Lbl(ed, "«Новый» берёт текущие цвета со вкладки «Цвет»", T.Small, T.Text2, 18, 42);
        T.Lbl(ed, "Название", T.Body, T.Text2, 18, 92);
        _pName.Location = new Point(200, 82); _pName.Size = new Size(400, 40); ed.Controls.Add(_pName);
        _pName.Box.TextChanged += (_, _) => { if (!_loading && CurProfile() is { } pr) { pr.Name = _pName.Box.Text; _profiles.Invalidate(); _app.BuildTrayMenu(); E.Save(); UpdateStatus(); } };
        T.Lbl(ed, "Горячая клавиша", T.Body, T.Text2, 18, 144);
        _pKey.Location = new Point(200, 136); _pKey.Size = new Size(240, 36); ed.Controls.Add(_pKey);
        _pKeyWarn = T.Lbl(ed, "", T.Small, T.Warn, 452, 144);
        HookBox(_pKey, () => { if (CurProfile() is { } pr) pr.Hotkey = _pKey.Value; });
        _pToggle.Location = new Point(200, 184); _pToggle.Size = new Size(400, 28); ed.Controls.Add(_pToggle);
        _pToggle.CheckedChanged += (_, _) => { if (!_loading && CurProfile() is { } pr) { pr.Toggle = _pToggle.Checked; E.Save(); } };
        T.Lbl(ed, "Включать сам в программах", T.Body, T.Text2, 18, 236, 170, 44);
        _pApps.Location = new Point(200, 230); _pApps.Size = new Size(400, 76); ed.Controls.Add(_pApps);
        _pApps.Box.Leave += (_, _) => SaveApps();
        T.Lbl(ed, "Имена .exe через запятую: cs2.exe, dota2.exe. Пока игра в фокусе — профиль\nвключён, свернули — цвета возвращаются.", T.Small, T.Text2, 200, 314, 410, 44);
        Btn(ed, "Применить профиль", 200, 422, 190, (_, _) => { if (CurProfile() is { } pr) E.ApplyProfile(pr, false); }, primary: true);
        Btn(ed, "Записать текущие цвета", 402, 422, 198, (_, _) =>
        {
            if (CurProfile() is not { } pr) return;
            E.SaveToProfile(pr); E.Save();
            E.ShowOsd(pr.Name, "текущие цвета сохранены");
        });
        return page;
    }

    void DrawProfile(object? s, DrawItemEventArgs e)
    {
        var g = e.Graphics; T.Hq(g);
        using (var bg = new SolidBrush(T.ListBg)) g.FillRectangle(bg, e.Bounds);
        if (e.Index < 0 || e.Index >= E.S.Profiles.Count) return;
        var p = E.S.Profiles[e.Index];
        float sc = DeviceDpi / 96f;
        var r = new RectangleF(e.Bounds.X + 2, e.Bounds.Y + 3 * sc, e.Bounds.Width - 4, e.Bounds.Height - 6 * sc);
        if ((e.State & DrawItemState.Selected) != 0) T.Panel(g, r, 10 * sc, T.Ghost, T.Ghost);
        bool active = p.Id == E.S.ActiveProfileId;
        if (active) using (var b = new SolidBrush(T.Ok)) g.FillEllipse(b, r.X + 12 * sc, r.Y + r.Height / 2 - 4 * sc, 8 * sc, 8 * sc);
        TextRenderer.DrawText(g, p.Name, T.Semi, new Rectangle((int)(r.X + 28 * sc), (int)r.Y, (int)(r.Width - 28 * sc), (int)r.Height), T.Text, TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
        if (p.Hotkey is { Vk: > 0 } h)
            TextRenderer.DrawText(g, h.ToString(), T.Mono, new Rectangle((int)r.X, (int)r.Y, (int)(r.Width - 10 * sc), (int)r.Height), T.Text3, TextFormatFlags.VerticalCenter | TextFormatFlags.Right);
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

    Control KeysPage()
    {
        var page = Page();
        var pk = Box(page, 24, 0, 620, 532);
        T.Lbl(pk, "Горячие клавиши", T.H2, T.Text, 18, 14);
        T.Lbl(pk, "Щёлкните поле и нажмите сочетание. Backspace / Del / Esc — убрать.\n«+ / −» меняют монитор, на котором сейчас игра или активное окно.", T.Small, T.Text2, 18, 42, 590, 40);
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
        T.Lbl(ps, "Шаг «+ / −»", T.H2, T.Text, 18, 14);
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
        Step("Гамма", 1, 50, (int)Math.Round(E.S.GammaStep * 100), v => (v / 100.0).ToString("0.00"), v => E.S.GammaStep = v / 100.0);
        Step("Яркость и контрастность", 1, 25, E.S.PercentStep, v => v + "%", v => E.S.PercentStep = v);
        Step("Цифровая интенсивность", 1, 25, E.S.VibranceStep, v => v + "%", v => E.S.VibranceStep = v);
        return page;
    }

    void UpdateKeyWarnings()
    {
        const string busy = "занято другой программой";
        foreach (var (id, w) in _actWarn) w.Text = _app.FailedKeys.Contains("act:" + id) ? busy : "";
        _pKeyWarn.Text = CurProfile() is { } pr && _app.FailedKeys.Contains("prof:" + pr.Id) ? busy : "";
    }

    // ================= settings =================
    Control SettingsPage()
    {
        var page = Page();
        var pb = Box(page, 24, 0, 952, 250);
        T.Lbl(pb, "Поведение", T.H2, T.Text, 18, 14);
        int y = 58;
        void Chk(string t, bool v, Action<bool> set)
        {
            var c = new NCheck { Text = t, Checked = v, Location = new Point(18, y), Size = new Size(900, 28) };
            c.CheckedChanged += (_, _) => { set(c.Checked); E.Save(); };
            pb.Controls.Add(c); y += 36;
        }
        Chk("Запускать вместе с Windows (свёрнутой в трей)", E.S.StartWithWindows, v => { E.S.StartWithWindows = v; Engine.SetAutostart(v); });
        Chk("Крестик сворачивает в трей (выход — через значок в трее)", E.S.CloseToTray, v => E.S.CloseToTray = v);
        Chk("Показывать надпись на экране при переключении", E.S.ShowOsd, v => E.S.ShowOsd = v);
        Chk("Следить и возвращать цвета, если их сбросила игра или Windows", E.S.KeepApplied, v => E.S.KeepApplied = v);
        Chk("При выходе из программы сбрасывать цвета на стандартные", E.S.ResetOnExit, v => E.S.ResetOnExit = v);

        var pg = Box(page, 24, 262, 952, 130);
        T.Lbl(pg, "Диапазон гаммы Windows", T.H2, T.Text, 18, 14);
        bool unlocked = Engine.GammaRangeUnlocked();
        var dot = new NDot { Color = unlocked ? T.Ok : T.Warn, Location = new Point(16, 50) }; pg.Controls.Add(dot);
        T.Lbl(pg, unlocked ? "Расширенный диапазон включён" : "Стандартный: очень сильные значения гаммы и яркости Windows может не принять",
              T.Small, T.Text2, 40, 49);
        Btn(pg, "Снять ограничение (нужны права администратора)", 520, 40, 410, (_, _) =>
        {
            try
            {
                var psi = new System.Diagnostics.ProcessStartInfo("reg.exe",
                    @"add ""HKLM\SOFTWARE\Microsoft\Windows NT\CurrentVersion\ICM"" /v GdiIcmGammaRange /t REG_DWORD /d 256 /f")
                { UseShellExecute = true, Verb = "runas", WindowStyle = System.Diagnostics.ProcessWindowStyle.Hidden };
                System.Diagnostics.Process.Start(psi)?.WaitForExit();
                MessageBox.Show(Engine.GammaRangeUnlocked() ? "Готово. Перезагрузите компьютер, чтобы это заработало." : "Не получилось записать настройку.", "DeskColor");
            }
            catch { MessageBox.Show("Отменено.", "DeskColor"); }
        });

        T.Lbl(page, "Мониторы: " + string.Join(";  ", E.Displays.Select(d => $"{d.Name.Trim()} — {d.Adapter}")), T.Mono, T.Text3, 28, 410);
        T.Lbl(page, "В режиме HDR гамма не меняется (ограничение Windows). Надпись на экране не видна в «эксклюзивном» полноэкранном режиме игр.\n" +
                    "«Ночной свет» Windows и другие программы цвета могут спорить с этой.", T.Small, T.Text2, 28, 434, 940, 44);
        Btn(page, "Выйти из программы", 756, 484, 220, (_, _) => _app.ExitApp());
        return page;
    }
}
