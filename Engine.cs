using System.Text.Json;

namespace DeskColor;

public sealed class ChannelAdj
{
    public double Brightness { get; set; } = 50;  // 0..100 %
    public double Contrast { get; set; } = 50;    // 0..100 %
    public double Gamma { get; set; } = 1.0;      // 0.30..2.80
    public bool Neutral() => Math.Abs(Brightness - 50) < .01 && Math.Abs(Contrast - 50) < .01 && Math.Abs(Gamma - 1) < .001;
    public ChannelAdj Clone() => (ChannelAdj)MemberwiseClone();
}

public sealed class DisplayColor
{
    public ChannelAdj All { get; set; } = new();
    public ChannelAdj Red { get; set; } = new();
    public ChannelAdj Green { get; set; } = new();
    public ChannelAdj Blue { get; set; } = new();
    public int Vibrance { get; set; } = 50;  // NVCP %
    public int Hue { get; set; } = 0;        // degrees
    public bool RampNeutral() => All.Neutral() && Red.Neutral() && Green.Neutral() && Blue.Neutral();
    public ChannelAdj Ch(int i) => i switch { 1 => Red, 2 => Green, 3 => Blue, _ => All };
    public DisplayColor Clone() => new() { All = All.Clone(), Red = Red.Clone(), Green = Green.Clone(), Blue = Blue.Clone(), Vibrance = Vibrance, Hue = Hue };

    public ushort[] BuildRamp()
    {
        var r = new ushort[768];
        for (int c = 0; c < 3; c++)
        {
            var ch = Ch(c + 1);
            double b = Math.Clamp((All.Brightness - 50) + (ch.Brightness - 50), -50, 50) / 100.0;
            double k = Math.Clamp(50 + (All.Contrast - 50) + (ch.Contrast - 50), 0, 100) / 50.0;
            double g = Math.Clamp(All.Gamma * ch.Gamma, 0.1, 5);
            for (int i = 0; i < 256; i++)
            {
                double y = Math.Pow(i / 255.0, 1.0 / g);
                y = (y - 0.5) * k + 0.5 + b;
                r[c * 256 + i] = (ushort)Math.Round(Math.Clamp(y, 0, 1) * 65535);
            }
        }
        return r;
    }
}

public sealed class Hotkey
{
    public int Mods { get; set; }  // 1 Alt, 2 Ctrl, 4 Shift, 8 Win
    public int Vk { get; set; }
    public override string ToString()
    {
        if (Vk == 0) return "";
        var s = "";
        if ((Mods & 2) != 0) s += "Ctrl + ";
        if ((Mods & 1) != 0) s += "Alt + ";
        if ((Mods & 4) != 0) s += "Shift + ";
        if ((Mods & 8) != 0) s += "Win + ";
        var k = (Keys)Vk;
        string n = k switch
        {
            >= Keys.D0 and <= Keys.D9 => ((char)('0' + (k - Keys.D0))).ToString(),
            >= Keys.NumPad0 and <= Keys.NumPad9 => "Num " + (k - Keys.NumPad0),
            Keys.Add => "Num +", Keys.Subtract => "Num −", Keys.Multiply => "Num *", Keys.Divide => "Num /", Keys.Decimal => "Num .",
            Keys.Oemplus => "=", Keys.OemMinus => "-", Keys.Oemtilde => "`", Keys.OemOpenBrackets => "[", Keys.Oem6 => "]",
            Keys.Oem1 => ";", Keys.Oem7 => "'", Keys.Oemcomma => ",", Keys.OemPeriod => ".", Keys.OemQuestion => "/", Keys.Oem5 => "\\",
            Keys.Prior => "PgUp", Keys.Next => "PgDn", Keys.Return => "Enter", Keys.Space => "Пробел",
            Keys.Insert => "Ins", Keys.Delete => "Del", Keys.Scroll => "ScrollLock", Keys.Capital => "CapsLock",
            Keys.Left => "←", Keys.Right => "→", Keys.Up => "↑", Keys.Down => "↓",
            Keys.XButton1 => "Мышь 4", Keys.XButton2 => "Мышь 5",
            _ => k.ToString()
        };
        return s + n;
    }
}

public sealed class Profile
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Name { get; set; } = "Профиль";
    public Dictionary<string, DisplayColor> Colors { get; set; } = new();
    public Hotkey? Hotkey { get; set; }
    public bool Toggle { get; set; } = true;
    public List<string> Apps { get; set; } = new();
}

public sealed class AppSettings
{
    public Dictionary<string, DisplayColor> Current { get; set; } = new();
    public Dictionary<string, DisplayColor>? BeforeProfile { get; set; }
    public string? ActiveProfileId { get; set; }
    public List<Profile> Profiles { get; set; } = new();
    public Dictionary<string, Hotkey> Keys { get; set; } = new();
    public double GammaStep { get; set; } = 0.05;
    public int PercentStep { get; set; } = 2;
    public int VibranceStep { get; set; } = 5;
    public bool StartWithWindows { get; set; }
    public bool CloseToTray { get; set; } = true;
    public bool ShowOsd { get; set; } = true;
    public bool KeepApplied { get; set; } = true;
    public bool ResetOnExit { get; set; }
    public string? SelectedDisplay { get; set; }
}

public sealed class Engine
{
    public static readonly (string id, string label)[] Actions =
    {
        ("reset", "Сбросить цвета (стандарт)"),
        ("next", "Следующий профиль"), ("prev", "Предыдущий профиль"),
        ("gamma+", "Гамма +"), ("gamma-", "Гамма −"),
        ("bright+", "Яркость +"), ("bright-", "Яркость −"),
        ("contrast+", "Контрастность +"), ("contrast-", "Контрастность −"),
        ("vib+", "Цифровая интенсивность +"), ("vib-", "Цифровая интенсивность −"),
        ("show", "Показать / скрыть окно"),
    };

    static readonly string Dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "DeskColor");
    static readonly string FilePath = Path.Combine(Dir, "settings.json");
    static readonly JsonSerializerOptions Json = new() { WriteIndented = true };

    public AppSettings S = new();
    public bool FirstRun;
    public List<DisplayInfo> Displays = new();
    readonly Dictionary<string, ushort[]> _owned = new();   // displays whose ramp we changed
    public string RampError = "";

    public event Action? Changed;                         // state changed outside the UI
    public event Action<string, string>? Osd;             // title, subtitle
    public event Action? ToggleWindow;

    // ---------- persistence ----------
    public void Load()
    {
        try
        {
            if (File.Exists(FilePath)) S = JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(FilePath)) ?? new();
            else FirstRun = true;
        }
        catch { S = new(); }
    }

    public void Save()
    {
        try { Directory.CreateDirectory(Dir); File.WriteAllText(FilePath, JsonSerializer.Serialize(S, Json)); } catch { }
    }

    // ---------- displays & applying ----------
    public void RefreshDisplays()
    {
        Displays = Native.EnumerateDisplays();
        if (FirstRun)
            foreach (var d in Displays) // keep what the driver already has
            {
                var c = Get(d.Key);
                var v = NvApi.GetVibrance(d.Nv);
                if (v != null) c.Vibrance = NvApi.LevelToPercent(v.Cur, v);
                c.Hue = NvApi.GetHue(d.Nv) ?? 0;
            }
    }

    public DisplayColor Get(string key)
    {
        if (!S.Current.TryGetValue(key, out var c)) S.Current[key] = c = new DisplayColor();
        return c;
    }

    /// <summary>Writes one display's state to hardware. Ramp is left alone while neutral unless we changed it before.</summary>
    public bool Apply(DisplayInfo d, bool forceRamp = false)
    {
        var c = Get(d.Key);
        bool ok = true;
        if (forceRamp || !c.RampNeutral() || _owned.ContainsKey(d.Key))
        {
            var ramp = c.BuildRamp();
            if (Native.SetRamp(d.Gdi, ramp))
            {
                if (c.RampNeutral()) _owned.Remove(d.Key); else _owned[d.Key] = ramp;
                RampError = "";
            }
            else
            {
                ok = false;
                RampError = "Windows не принял такую гамму/яркость (слишком сильное значение или включён HDR). " +
                            "Снимите ограничение во вкладке «Настройки».";
            }
        }
        if (d.Nv != IntPtr.Zero)
        {
            var v = NvApi.GetVibrance(d.Nv);
            if (v != null)
            {
                int lvl = Math.Clamp(NvApi.PercentToLevel(c.Vibrance, v), v.Min, v.Max);
                if (v.Cur != lvl) NvApi.SetVibranceLevel(d.Nv, lvl, v);
            }
            var h = NvApi.GetHue(d.Nv);
            if (h != null && h != c.Hue) NvApi.SetHue(d.Nv, c.Hue);
        }
        return ok;
    }

    public void ApplyAll(bool forceRamp = false) { foreach (var d in Displays) Apply(d, forceRamp); }

    /// <summary>Re-applies if Windows, a game or sleep reset the colors.</summary>
    public void Watch()
    {
        foreach (var d in Displays)
        {
            if (_owned.TryGetValue(d.Key, out var want))
            {
                var cur = Native.GetRamp(d.Gdi);
                if (cur != null)
                    for (int i = 0; i < 768; i++)
                        if (Math.Abs(cur[i] - want[i]) > 600) { Native.SetRamp(d.Gdi, want); break; }
            }
            if (d.Nv != IntPtr.Zero) Apply(d, false);
        }
    }

    // ---------- profiles ----------
    Dictionary<string, DisplayColor> Snapshot() => S.Current.ToDictionary(k => k.Key, k => k.Value.Clone());

    void SetState(Dictionary<string, DisplayColor> state)
    {
        foreach (var d in Displays)
            S.Current[d.Key] = state.TryGetValue(d.Key, out var c) ? c.Clone() : new DisplayColor();
        ApplyAll();
        Save();
        Changed?.Invoke();
    }

    public void SaveToProfile(Profile p) => p.Colors = Snapshot();

    public void ApplyProfile(Profile p, bool fromHotkey)
    {
        if (fromHotkey && p.Toggle && S.ActiveProfileId == p.Id)
        {
            S.ActiveProfileId = null;
            SetState(S.BeforeProfile ?? new());
            S.BeforeProfile = null;
            ShowOsd(p.Name, "выключен");
            return;
        }
        if (S.ActiveProfileId == null) S.BeforeProfile = Snapshot();
        S.ActiveProfileId = p.Id;
        SetState(p.Colors);
        ShowOsd(p.Name, "профиль включён");
    }

    public void Reset()
    {
        S.ActiveProfileId = null; S.BeforeProfile = null;
        foreach (var d in Displays) S.Current[d.Key] = new DisplayColor();
        ApplyAll(forceRamp: true);
        Save();
        Changed?.Invoke();
        ShowOsd("Стандартные цвета", "всё сброшено");
    }

    void Cycle(int dir)
    {
        if (S.Profiles.Count == 0) { ShowOsd("Нет профилей", "создайте их в программе"); return; }
        int i = S.Profiles.FindIndex(p => p.Id == S.ActiveProfileId);
        i = i < 0 ? (dir > 0 ? 0 : S.Profiles.Count - 1) : (i + dir + S.Profiles.Count) % S.Profiles.Count;
        ApplyProfile(S.Profiles[i], false);
    }

    // ---------- hotkey actions ----------
    public void RunAction(string id)
    {
        switch (id)
        {
            case "reset": Reset(); return;
            case "next": Cycle(1); return;
            case "prev": Cycle(-1); return;
            case "show": ToggleWindow?.Invoke(); return;
        }
        var (gdi, _) = Native.ForegroundMonitor();
        var d = Displays.FirstOrDefault(x => string.Equals(x.Gdi, gdi, StringComparison.OrdinalIgnoreCase))
                ?? Displays.FirstOrDefault(x => x.Primary) ?? Displays.FirstOrDefault();
        if (d == null) return;
        var c = Get(d.Key);
        string title, val;
        int sign = id.EndsWith('+') ? 1 : -1;
        switch (id.TrimEnd('+', '-'))
        {
            case "gamma":
                c.All.Gamma = Math.Round(Math.Clamp(c.All.Gamma + sign * S.GammaStep, 0.3, 2.8), 2);
                title = "Гамма"; val = c.All.Gamma.ToString("0.00"); break;
            case "bright":
                c.All.Brightness = Math.Clamp(c.All.Brightness + sign * S.PercentStep, 0, 100);
                title = "Яркость"; val = c.All.Brightness + "%"; break;
            case "contrast":
                c.All.Contrast = Math.Clamp(c.All.Contrast + sign * S.PercentStep, 0, 100);
                title = "Контрастность"; val = c.All.Contrast + "%"; break;
            case "vib":
                c.Vibrance = Math.Clamp(c.Vibrance + sign * S.VibranceStep, 0, 100);
                title = "Цифровая интенсивность"; val = c.Vibrance + "%"; break;
            default: return;
        }
        bool ok = Apply(d);
        Save();
        Changed?.Invoke();
        ShowOsd(title + " " + val, ok ? d.Name : "Windows не принял значение");
    }

    public void ShowOsd(string a, string b) { if (S.ShowOsd) Osd?.Invoke(a, b); }

    // ---------- auto-switch by running game ----------
    string? _autoId;
    public void OnForeground(string exe)
    {
        if (exe.Length == 0 || exe.Equals("DeskColor", StringComparison.OrdinalIgnoreCase)) return;
        var p = S.Profiles.FirstOrDefault(p => p.Apps.Any(a =>
            string.Equals(Path.GetFileNameWithoutExtension(a.Trim()), exe, StringComparison.OrdinalIgnoreCase)));
        if (p != null)
        {
            if (_autoId == p.Id) return;
            if (_autoId != null || S.ActiveProfileId != p.Id) { _autoId = p.Id; ApplyProfile(p, false); }
            else _autoId = p.Id;
        }
        else if (_autoId != null)
        {
            var name = S.Profiles.FirstOrDefault(x => x.Id == _autoId)?.Name ?? "";
            _autoId = null;
            S.ActiveProfileId = null;
            SetState(S.BeforeProfile ?? new());
            S.BeforeProfile = null;
            ShowOsd(name, "игра свёрнута — цвета возвращены");
        }
    }

    // ---------- autostart / gamma range ----------
    const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    public static void SetAutostart(bool on)
    {
        using var k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(RunKey, true);
        if (k == null) return;
        if (on) k.SetValue("DeskColor", $"\"{Environment.ProcessPath}\" --tray");
        else k.DeleteValue("DeskColor", false);
    }

    public static bool GammaRangeUnlocked()
    {
        using var k = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion\ICM");
        return k?.GetValue("GdiIcmGammaRange") is int v && v >= 256;
    }
}
