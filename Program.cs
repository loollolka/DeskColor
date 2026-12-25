namespace DeskColor;

static class Program
{
    [STAThread]
    static void Main(string[] args)
    {
        if (args.Contains("--selftest")) { SelfTest(args.Last()); return; }
        int shots = Array.IndexOf(args, "--shots");
        if (shots >= 0)
        {
            if (shots + 1 < args.Length) Demo.Render(args[shots + 1], args);
            return;
        }
        using var mutex = new Mutex(true, "DeskColor.Single", out bool first);
        var showEvt = new EventWaitHandle(false, EventResetMode.AutoReset, "DeskColor.Show");
        if (!first) { showEvt.Set(); return; }
        ApplicationConfiguration.Initialize();
        Application.Run(new AppContext(new Engine(Engine.DefaultDir), args.Contains("--tray"), showEvt));
    }

    /// <summary>Non-visual check: reads everything and writes the same values back.</summary>
    static void SelfTest(string outFile)
    {
        var sb = new System.Text.StringBuilder();
        try
        {
            sb.AppendLine("NVAPI: " + NvApi.Available + " / " + NvApi.Status);
            foreach (var d in Native.EnumerateDisplays())
            {
                sb.AppendLine($"Display {d.Gdi} name='{d.Name}' primary={d.Primary} adapter='{d.Adapter}' nv={d.Nv != IntPtr.Zero} key={d.Key}");
                var r = Native.GetRamp(d.Gdi);
                sb.AppendLine($"  ramp read={r != null} R[0,128,255]={r?[0]},{r?[128]},{r?[255]}");
                if (r != null) sb.AppendLine("  ramp write-same=" + Native.SetRamp(d.Gdi, r));
                var v = NvApi.GetVibrance(d.Nv);
                if (v != null)
                {
                    sb.AppendLine($"  vibrance cur={v.Cur} min={v.Min} max={v.Max} def={v.Def} ex={v.Ex} -> {NvApi.LevelToPercent(v.Cur, v)}%");
                    sb.AppendLine("  vibrance write-same=" + NvApi.SetVibranceLevel(d.Nv, v.Cur, v));
                }
                var h = NvApi.GetHue(d.Nv);
                sb.AppendLine($"  hue={h}" + (h != null ? " write-same=" + NvApi.SetHue(d.Nv, h.Value) : ""));
            }
            var c = new DisplayColor(); c.All.Gamma = 1.5; c.All.Brightness = 60;
            var ramp = c.BuildRamp();
            sb.AppendLine($"math gamma1.5 bright60: [0]={ramp[0]} [64]={ramp[64]} [128]={ramp[128]} [255]={ramp[255]}; neutral[128]={new DisplayColor().BuildRamp()[128]}");
            sb.AppendLine("gamma range unlocked: " + new Engine(Engine.DefaultDir).GammaRangeUnlocked());
        }
        catch (Exception e) { sb.AppendLine("EXC " + e); }
        File.WriteAllText(outFile, sb.ToString());
    }
}

/// <summary>Owns the engine, tray icon, hotkeys, watchers. The window is created on demand.</summary>
sealed class AppContext : ApplicationContext
{
    public readonly Engine E;
    readonly MsgWindow _msg = new();
    readonly NotifyIcon _tray = new();
    readonly OsdForm _osd = new();
    readonly Dictionary<int, Action> _hk = new();
    public readonly HashSet<string> FailedKeys = new();
    MainForm? _form;
    readonly Native.WinEventProc? _fgProc;
    readonly System.Windows.Forms.Timer _watch = new() { Interval = 2000 };
    readonly SynchronizationContext _ui;

    /// <summary>For --shots: only the data behind a window, without tray icon, hotkeys and watchers.</summary>
    public AppContext(Engine demo) { E = demo; _ui = new WindowsFormsSynchronizationContext(); }

    public AppContext(Engine engine, bool tray, EventWaitHandle showEvt)
    {
        E = engine;
        _ui = SynchronizationContext.Current ?? new WindowsFormsSynchronizationContext();
        E.Load();
        E.RefreshDisplays();
        E.ApplyAll();
        if (E.FirstRun) E.Save();

        E.Osd += (a, b) => _osd.Popup(a, b);
        E.ToggleWindow += () => { if (_form is { Visible: true }) _form.Hide(); else ShowWindow(); };
        E.Changed += () => { _form?.ReloadValues(); BuildTrayMenu(); };

        _msg.Hotkey += id => { if (_hk.TryGetValue(id, out var a)) a(); };
        _msg.DisplayChanged += () =>
        {
            var t = new System.Windows.Forms.Timer { Interval = 1500 };
            t.Tick += (_, _) => { t.Dispose(); E.RefreshDisplays(); E.ApplyAll(); _form?.ReloadDisplays(); _form?.FitDisplay(); };
            t.Start();
        };

        _watch.Tick += (_, _) => { if (E.S.KeepApplied) E.Watch(); };
        _watch.Start();

        _fgProc = (_, _, hwnd, _, _, _, _) => E.OnForeground(Native.ProcessNameOf(hwnd));
        Native.SetWinEventHook(3, 3, IntPtr.Zero, _fgProc, 0, 0, 0); // EVENT_SYSTEM_FOREGROUND, out of context
        E.OnForeground(Native.ProcessNameOf(Native.GetForegroundWindow()));

        _tray.Icon = AppIcon();
        _tray.Visible = true;
        _tray.MouseClick += (_, e) => { if (e.Button == MouseButtons.Left) ShowWindow(); };
        BuildTrayMenu();
        RegisterHotkeys();

        // second launch -> show window
        ThreadPool.RegisterWaitForSingleObject(showEvt, (_, _) => _ui.Post(_ => ShowWindow(), null), null, -1, false);

        if (!tray) ShowWindow();
    }

    public void ShowWindow()
    {
        if (_form == null || _form.IsDisposed) _form = new MainForm(this);
        _form.Show();
        if (_form.WindowState == FormWindowState.Minimized) _form.WindowState = FormWindowState.Normal;
        _form.Activate();
    }

    /// <summary>Switches the language at once: builds the tray menu and the open window again.</summary>
    public void SetLanguage(string lang)
    {
        E.S.Language = lang; Loc.Set(lang); E.Save();
        _ui.Post(_ => // later: the click that got us here has to finish before its window goes away
        {
            BuildTrayMenu();
            if (_form is not { IsDisposed: false } old) return;
            _form = new MainForm(this) { StartPosition = FormStartPosition.Manual, Bounds = old.Bounds, OpenTab = old.OpenTab };
            _form.Show();
            old.Dispose();
            RegisterHotkeys();
        }, null);
    }

    public void BuildTrayMenu()
    {
        if (E.Demo) return;
        _tray.Text = Loc.T("DeskColor — цвет рабочего стола", "DeskColor: desktop color");
        var m = new ContextMenuStrip();
        m.Items.Add(Loc.T("Открыть", "Open"), null, (_, _) => ShowWindow());
        m.Items.Add(new ToolStripSeparator());
        foreach (var p in E.S.Profiles)
        {
            var it = new ToolStripMenuItem(p.Name, null, (_, _) => E.ApplyProfile(p, false)) { Checked = p.Id == E.S.ActiveProfileId };
            m.Items.Add(it);
        }
        m.Items.Add(Loc.T("Сбросить цвета", "Reset colors"), null, (_, _) => E.Reset());
        m.Items.Add(new ToolStripSeparator());
        m.Items.Add(Loc.T("Выход", "Exit"), null, (_, _) => ExitApp());
        var old = _tray.ContextMenuStrip;
        _tray.ContextMenuStrip = m;
        old?.Dispose();
    }

    public void SuspendHotkeys()
    {
        foreach (var id in _hk.Keys) Native.UnregisterHotKey(_msg.Handle, id);
        _hk.Clear();
    }

    public void RegisterHotkeys()
    {
        if (E.Demo) return;
        SuspendHotkeys();
        FailedKeys.Clear();
        int id = 1;
        void Reg(string key, Hotkey? h, Action a)
        {
            if (h == null || h.Vk == 0) return;
            if (Native.RegisterHotKey(_msg.Handle, id, h.Mods | 0x4000, h.Vk)) _hk[id] = a; // MOD_NOREPEAT
            else FailedKeys.Add(key);
            id++;
        }
        foreach (var (aid, _) in Engine.Actions)
            Reg("act:" + aid, E.S.Keys.GetValueOrDefault(aid), () => E.RunAction(aid));
        foreach (var p in E.S.Profiles)
            Reg("prof:" + p.Id, p.Hotkey, () => E.ApplyProfile(p, true));
    }

    public void ExitApp()
    {
        if (E.S.ResetOnExit) E.Reset();
        E.Save();
        SuspendHotkeys();
        _tray.Visible = false;
        _tray.Dispose();
        _form?.Dispose();
        ExitThread();
    }

    static Icon AppIcon()
    {
        try { return new Icon(Icon.ExtractAssociatedIcon(Environment.ProcessPath!)!, SystemInformation.SmallIconSize); }
        catch { return MakeIcon(); } // e.g. started from a network folder
    }

    static Icon MakeIcon()
    {
        using var bmp = new Bitmap(32, 32);
        using (var g = Graphics.FromImage(bmp))
        {
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            Color[] cs = { Color.Red, Color.Lime, Color.DodgerBlue };
            for (int i = 0; i < 3; i++)
                using (var b = new SolidBrush(Color.FromArgb(220, cs[i])))
                    g.FillEllipse(b, new[] { 2, 12, 7 }[i], new[] { 4, 4, 14 }[i], 18, 18);
        }
        return Icon.FromHandle(bmp.GetHicon());
    }
}

/// <summary>Small on-screen notice in the app style; never takes focus, clicks pass through.</summary>
sealed class OsdForm : Form
{
    string _a = "", _b = "";
    float _s = 1; // 1.5 on a display scaled to 150 %
    readonly System.Windows.Forms.Timer _t = new() { Interval = 1600 };

    public OsdForm()
    {
        FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; TopMost = true; StartPosition = FormStartPosition.Manual;
        BackColor = T.PanelBot; Opacity = 0.95; DoubleBuffered = true; AutoScaleMode = AutoScaleMode.None;
        _t.Tick += (_, _) => { _t.Stop(); Hide(); };
    }
    protected override bool ShowWithoutActivation => true;
    protected override CreateParams CreateParams
    {
        get { var cp = base.CreateParams; cp.ExStyle |= 0x08000000 | 0x80 | 0x20 | 0x8; return cp; } // noactivate, toolwindow, transparent, topmost
    }
    [System.Runtime.InteropServices.DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr h, int a, ref int v, int s);
    protected override void OnHandleCreated(EventArgs e) { base.OnHandleCreated(e); int r = 2; DwmSetWindowAttribute(Handle, 33, ref r, 4); }
    protected override void OnDpiChanged(DpiChangedEventArgs e) { e.Cancel = true; base.OnDpiChanged(e); } // Popup() has set the size already

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics; T.Hq(g);
        T.Panel(g, ClientRectangle, 8 * _s, T.PanelTop, T.PanelBot, _s);
        T.GradText(g, _a, T.At(T.Osd, _s, pixels: true), new RectangleF(18 * _s, 12 * _s, Width, 30 * _s), T.NumA, T.NumB);
        TextRenderer.DrawText(g, _b, T.At(T.Small, _s), new Point((int)(19 * _s), (int)(46 * _s)), T.Text2);
    }

    public void Popup(string a, string b)
    {
        _a = a; _b = b;
        var (_, mon) = Native.ForegroundMonitor();
        _s = Desk.Dpi(mon) / 96f; // of the display it appears on now, not of the one it was on before
        int w = (int)(Math.Max(TextRenderer.MeasureText(a, T.At(T.Osd, _s)).Width, TextRenderer.MeasureText(b, T.At(T.Small, _s)).Width) + 44 * _s);
        Bounds = new Rectangle(mon.Left + (mon.Width - w) / 2, mon.Top + (int)(60 * _s), w, (int)(76 * _s));
        Invalidate();
        if (!Visible) Show();
        _t.Stop(); _t.Start();
    }
}

