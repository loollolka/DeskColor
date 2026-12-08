using System.Runtime.InteropServices;

namespace DeskColor;

public sealed class DisplayInfo
{
    public string Gdi = "", Name = "", Key = "", Adapter = "";
    public bool Primary;
    public IntPtr Nv;
    public override string ToString() => $"{Name}{(Primary ? " (основной)" : "")} — {Gdi.Replace(@"\\.\", "")}";
}

public static class Native
{
    // ---------- gamma ramp ----------
    [DllImport("gdi32.dll", CharSet = CharSet.Unicode)] static extern IntPtr CreateDC(string drv, string dev, string? o, IntPtr i);
    [DllImport("gdi32.dll")] static extern bool DeleteDC(IntPtr hdc);
    [DllImport("gdi32.dll")] static extern bool SetDeviceGammaRamp(IntPtr hdc, ushort[] ramp);
    [DllImport("gdi32.dll")] static extern bool GetDeviceGammaRamp(IntPtr hdc, [Out] ushort[] ramp);

    public static bool SetRamp(string gdi, ushort[] ramp)
    {
        var dc = CreateDC("DISPLAY", gdi, null, IntPtr.Zero);
        if (dc == IntPtr.Zero) return false;
        try { return SetDeviceGammaRamp(dc, ramp); } finally { DeleteDC(dc); }
    }

    public static ushort[]? GetRamp(string gdi)
    {
        var dc = CreateDC("DISPLAY", gdi, null, IntPtr.Zero);
        if (dc == IntPtr.Zero) return null;
        try { var r = new ushort[768]; return GetDeviceGammaRamp(dc, r) ? r : null; } finally { DeleteDC(dc); }
    }

    // ---------- displays ----------
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct DISPLAY_DEVICE
    {
        public int cb;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string DeviceName;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string DeviceString;
        public int StateFlags;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string DeviceID;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string DeviceKey;
    }
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern bool EnumDisplayDevices(string? dev, uint i, ref DISPLAY_DEVICE dd, uint flags);

    [StructLayout(LayoutKind.Sequential)] struct LUID { public uint Low; public int High; }
    [StructLayout(LayoutKind.Sequential)] struct PATH_SOURCE { public LUID adapterId; public uint id, modeInfoIdx, statusFlags; }
    [StructLayout(LayoutKind.Sequential)]
    struct PATH_TARGET
    {
        public LUID adapterId; public uint id, modeInfoIdx, outputTechnology, rotation, scaling, rrNum, rrDen, scanLineOrdering;
        public int targetAvailable; public uint statusFlags;
    }
    [StructLayout(LayoutKind.Sequential)] struct PATH_INFO { public PATH_SOURCE src; public PATH_TARGET tgt; public uint flags; }
    [StructLayout(LayoutKind.Sequential, Size = 64)] struct MODE_INFO { public uint infoType, id; public LUID adapterId; }
    [StructLayout(LayoutKind.Sequential)] struct HEADER { public uint type, size; public LUID adapterId; public uint id; }
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct SOURCE_NAME { public HEADER h; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string gdi; }
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct TARGET_NAME
    {
        public HEADER h; public uint flags, outputTechnology; public ushort mfg, product; public uint connector;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 64)] public string friendly;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string path;
    }
    [DllImport("user32.dll")] static extern int GetDisplayConfigBufferSizes(uint f, out uint np, out uint nm);
    [DllImport("user32.dll")] static extern int QueryDisplayConfig(uint f, ref uint np, [Out] PATH_INFO[] p, ref uint nm, [Out] MODE_INFO[] m, IntPtr t);
    [DllImport("user32.dll")] static extern int DisplayConfigGetDeviceInfo(ref SOURCE_NAME r);
    [DllImport("user32.dll")] static extern int DisplayConfigGetDeviceInfo(ref TARGET_NAME r);

    static Dictionary<string, (string name, string path)> FriendlyNames()
    {
        var res = new Dictionary<string, (string, string)>(StringComparer.OrdinalIgnoreCase);
        try
        {
            if (GetDisplayConfigBufferSizes(2, out var np, out var nm) != 0) return res;
            var p = new PATH_INFO[np]; var m = new MODE_INFO[nm];
            if (QueryDisplayConfig(2, ref np, p, ref nm, m, IntPtr.Zero) != 0) return res;
            for (int i = 0; i < np; i++)
            {
                var s = new SOURCE_NAME { h = new HEADER { type = 1, size = (uint)Marshal.SizeOf<SOURCE_NAME>(), adapterId = p[i].src.adapterId, id = p[i].src.id } };
                if (DisplayConfigGetDeviceInfo(ref s) != 0) continue;
                var t = new TARGET_NAME { h = new HEADER { type = 2, size = (uint)Marshal.SizeOf<TARGET_NAME>(), adapterId = p[i].tgt.adapterId, id = p[i].tgt.id } };
                if (DisplayConfigGetDeviceInfo(ref t) != 0) continue;
                res[s.gdi] = (t.friendly, t.path);
            }
        }
        catch { }
        return res;
    }

    public static List<DisplayInfo> EnumerateDisplays()
    {
        var names = FriendlyNames();
        var list = new List<DisplayInfo>();
        for (uint i = 0; ; i++)
        {
            var dd = new DISPLAY_DEVICE { cb = Marshal.SizeOf<DISPLAY_DEVICE>() };
            if (!EnumDisplayDevices(null, i, ref dd, 0)) break;
            if ((dd.StateFlags & 1) == 0) continue; // attached to desktop
            var d = new DisplayInfo { Gdi = dd.DeviceName, Adapter = dd.DeviceString, Primary = (dd.StateFlags & 4) != 0 };
            if (names.TryGetValue(d.Gdi, out var n))
            {
                d.Name = string.IsNullOrWhiteSpace(n.name) ? "Монитор" : n.name;
                d.Key = string.IsNullOrWhiteSpace(n.path) ? d.Gdi : n.path;
            }
            else { d.Name = "Монитор"; d.Key = d.Gdi; }
            d.Nv = NvApi.HandleFor(d.Gdi);
            list.Add(d);
        }
        return list;
    }

    // ---------- monitors / foreground ----------
    [StructLayout(LayoutKind.Sequential)] public struct RECT { public int L, T, R, B; }
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct MONITORINFOEX { public int cb; public RECT mon, work; public int flags; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string dev; }
    [DllImport("user32.dll")] static extern IntPtr MonitorFromWindow(IntPtr h, uint f);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern bool GetMonitorInfo(IntPtr m, ref MONITORINFOEX mi);
    [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);

    /// <summary>GDI name and rect of the monitor that holds the foreground window.</summary>
    public static (string gdi, Rectangle rect) ForegroundMonitor()
    {
        var mi = new MONITORINFOEX { cb = Marshal.SizeOf<MONITORINFOEX>() };
        var m = MonitorFromWindow(GetForegroundWindow(), 2);
        if (m == IntPtr.Zero || !GetMonitorInfo(m, ref mi)) return ("", Screen.PrimaryScreen!.Bounds);
        return (mi.dev, Rectangle.FromLTRB(mi.mon.L, mi.mon.T, mi.mon.R, mi.mon.B));
    }

    public static string ProcessNameOf(IntPtr hwnd)
    {
        try
        {
            GetWindowThreadProcessId(hwnd, out var pid);
            if (pid == 0) return "";
            using var p = System.Diagnostics.Process.GetProcessById((int)pid);
            return p.ProcessName;
        }
        catch { return ""; }
    }

    public delegate void WinEventProc(IntPtr hook, uint ev, IntPtr hwnd, int obj, int child, uint thread, uint time);
    [DllImport("user32.dll")] public static extern IntPtr SetWinEventHook(uint min, uint max, IntPtr mod, WinEventProc proc, uint pid, uint tid, uint flags);

    // ---------- hotkeys ----------
    [DllImport("user32.dll")] public static extern bool RegisterHotKey(IntPtr h, int id, int mods, int vk);
    [DllImport("user32.dll")] public static extern bool UnregisterHotKey(IntPtr h, int id);
    [DllImport("user32.dll")] public static extern short GetKeyState(int vk);
}

/// <summary>Hidden top-level window: hotkeys, display change and resume broadcasts.</summary>
public sealed class MsgWindow : NativeWindow
{
    public event Action<int>? Hotkey;
    public event Action? DisplayChanged;
    public MsgWindow() => CreateHandle(new CreateParams { Caption = "DeskColorHost" });
    protected override void WndProc(ref Message m)
    {
        if (m.Msg == 0x0312) Hotkey?.Invoke((int)m.WParam);
        else if (m.Msg == 0x007E) DisplayChanged?.Invoke();
        else if (m.Msg == 0x0218 && (int)m.WParam == 0x12) DisplayChanged?.Invoke(); // resume from sleep
        base.WndProc(ref m);
    }
}

/// <summary>NVIDIA driver API: digital vibrance and hue (same calls as the old control panel).</summary>
public static class NvApi
{
    [DllImport("nvapi64.dll", EntryPoint = "nvapi_QueryInterface", CallingConvention = CallingConvention.Cdecl)]
    static extern IntPtr QueryInterface(uint id);

    [StructLayout(LayoutKind.Sequential)] struct DvcInfo { public uint Ver; public int Cur, Min, Max; }
    [StructLayout(LayoutKind.Sequential)] struct DvcInfoEx { public uint Ver; public int Cur, Min, Max, Def; }
    [StructLayout(LayoutKind.Sequential)] struct HueInfo { public uint Ver; public int Cur, Def; }

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int InitFn();
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int HandleFn([MarshalAs(UnmanagedType.LPStr)] string name, out IntPtr h);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int GetDvcFn(IntPtr h, uint o, ref DvcInfo i);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int SetDvcFn(IntPtr h, uint o, int lvl);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int GetDvcExFn(IntPtr h, uint o, ref DvcInfoEx i);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int SetDvcExFn(IntPtr h, uint o, ref DvcInfoEx i);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int GetHueFn(IntPtr h, uint o, ref HueInfo i);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int SetHueFn(IntPtr h, uint o, int a);

    static bool _tried;
    static HandleFn? _handle; static GetDvcFn? _getDvc; static SetDvcFn? _setDvc;
    static GetDvcExFn? _getDvcEx; static SetDvcExFn? _setDvcEx; static GetHueFn? _getHue; static SetHueFn? _setHue;
    public static string Status = "не проверено";

    static T? Fn<T>(uint id) where T : Delegate
    {
        var p = QueryInterface(id);
        return p == IntPtr.Zero ? null : Marshal.GetDelegateForFunctionPointer<T>(p);
    }

    public static bool Available
    {
        get
        {
            if (_tried) return _handle != null;
            _tried = true;
            try
            {
                var init = Fn<InitFn>(0x0150E828);
                if (init == null || init() != 0) { Status = "драйвер NVIDIA не ответил"; return false; }
                _handle = Fn<HandleFn>(0x35C29134);
                _getDvc = Fn<GetDvcFn>(0x4085DE45); _setDvc = Fn<SetDvcFn>(0x172409B4);
                _getDvcEx = Fn<GetDvcExFn>(0x0E45002D); _setDvcEx = Fn<SetDvcExFn>(0x4A82C2B1);
                _getHue = Fn<GetHueFn>(0x95B64341); _setHue = Fn<SetHueFn>(0xF5A0F22C);
                Status = _handle != null ? "работает" : "нет нужных функций";
            }
            catch (DllNotFoundException) { Status = "нет драйвера NVIDIA"; }
            catch (Exception e) { Status = "ошибка: " + e.Message; }
            return _handle != null;
        }
    }

    public static IntPtr HandleFor(string gdi)
    {
        if (!Available) return IntPtr.Zero;
        try { return _handle!(gdi, out var h) == 0 ? h : IntPtr.Zero; } catch { return IntPtr.Zero; }
    }

    public sealed class Vib { public int Cur, Min, Max, Def; public bool Ex; }

    public static Vib? GetVibrance(IntPtr h)
    {
        if (h == IntPtr.Zero) return null;
        try
        {
            if (_getDvcEx != null)
            {
                var e = new DvcInfoEx { Ver = (uint)(Marshal.SizeOf<DvcInfoEx>() | (1 << 16)) };
                if (_getDvcEx(h, 0, ref e) == 0 && e.Max > e.Min) return new Vib { Cur = e.Cur, Min = e.Min, Max = e.Max, Def = e.Def, Ex = true };
            }
            if (_getDvc != null)
            {
                var i = new DvcInfo { Ver = (uint)(Marshal.SizeOf<DvcInfo>() | (1 << 16)) };
                if (_getDvc(h, 0, ref i) == 0) return new Vib { Cur = i.Cur, Min = i.Min, Max = i.Max, Def = i.Min };
            }
        }
        catch { }
        return null;
    }

    public static bool SetVibranceLevel(IntPtr h, int level, Vib v)
    {
        try
        {
            if (v.Ex && _setDvcEx != null)
            {
                var e = new DvcInfoEx { Ver = (uint)(Marshal.SizeOf<DvcInfoEx>() | (1 << 16)), Cur = level, Min = v.Min, Max = v.Max, Def = v.Def };
                return _setDvcEx(h, 0, ref e) == 0;
            }
            return _setDvc != null && _setDvc(h, 0, level) == 0;
        }
        catch { return false; }
    }

    // NVCP percent: 50% = driver default, 0% = min (grey), 100% = max.
    public static int PercentToLevel(int p, Vib v) => p >= 50
        ? v.Def + (int)Math.Round((p - 50) / 50.0 * (v.Max - v.Def))
        : v.Def - (int)Math.Round((50 - p) / 50.0 * (v.Def - v.Min));

    public static int LevelToPercent(int l, Vib v) => l >= v.Def
        ? 50 + (v.Max == v.Def ? 0 : (int)Math.Round((l - v.Def) * 50.0 / (v.Max - v.Def)))
        : 50 - (v.Def == v.Min ? 0 : (int)Math.Round((v.Def - l) * 50.0 / (v.Def - v.Min)));

    public static int? GetHue(IntPtr h)
    {
        if (h == IntPtr.Zero || _getHue == null) return null;
        try { var i = new HueInfo { Ver = (uint)(Marshal.SizeOf<HueInfo>() | (1 << 16)) }; return _getHue(h, 0, ref i) == 0 ? i.Cur : null; }
        catch { return null; }
    }

    public static bool SetHue(IntPtr h, int angle)
    {
        try { return _setHue != null && _setHue(h, 0, angle) == 0; } catch { return false; }
    }
}
