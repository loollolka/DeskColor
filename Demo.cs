using System.Drawing.Imaging;
using System.Globalization;

namespace DeskColor;

/// <summary>
/// Pictures for the README: DeskColor.exe --shots folder --lang=en|ru saves every tab as PNG.
/// Displays, profiles and keys are made up. Nothing on the PC changes: no colors, driver calls, registry,
/// settings file, hotkeys or tray icon. The window is drawn outside the visible screen and never takes focus.
/// </summary>
static class Demo
{
    static readonly string[] Tabs = { "color", "profiles", "hotkeys", "settings" };

    public static void Render(string folder, string lang)
    {
        Loc.Set(lang);
        CultureInfo.CurrentCulture = new CultureInfo(Loc.En ? "en-US" : "ru-RU"); // 1.25 or 1,25
        ApplicationConfiguration.Initialize();
        Directory.CreateDirectory(folder);

        NvApi.Pretend(NvState.Ok);
        using var form = Window(new AppContext(MakeEngine()));
        for (int i = 0; i < Tabs.Length; i++) { form.OpenTab = i; Shot(form, Path.Combine(folder, Tabs[i] + ".png")); }
    }

    /// <summary>An engine without a data folder: it never touches the disk or the hardware.</summary>
    public static Engine MakeEngine()
    {
        const string main = "demo-1", second = "demo-2";
        var e = new Engine(null);
        e.Displays.Add(new DisplayInfo { Gdi = @"\\.\DISPLAY1", Key = main, Name = Loc.T("Игровой монитор", "Game monitor"), Adapter = "NVIDIA GeForce RTX", Primary = true, Nv = 1 });
        e.Displays.Add(new DisplayInfo { Gdi = @"\\.\DISPLAY2", Key = second, Name = Loc.T("Второй монитор", "Second monitor"), Adapter = "NVIDIA GeForce RTX", Nv = 1 });

        static DisplayColor Look(double brightness, double contrast, double gamma, int vibrance) =>
            new() { All = new ChannelAdj { Brightness = brightness, Contrast = contrast, Gamma = gamma }, Vibrance = vibrance };
        static Hotkey Key(Keys k) => new() { Mods = 3, Vk = (int)k }; // Ctrl + Alt

        var game = new Profile { Name = Loc.T("Ночная игра", "Night game"), Hotkey = Key(Keys.D1), Apps = { "cs2.exe", "dota2.exe" } };
        game.Colors[main] = Look(54, 52, 1.25, 70);
        var movie = new Profile { Name = Loc.T("Кино", "Movies"), Hotkey = Key(Keys.D2) };
        movie.Colors[main] = Look(50, 55, 0.95, 60);
        var work = new Profile { Name = Loc.T("Работа", "Work"), Hotkey = Key(Keys.D3) };
        work.Colors[main] = Look(46, 50, 1, 50);

        e.S.Language = Loc.En ? "en" : "ru";
        e.S.Profiles.AddRange([game, movie, work]);
        e.S.ActiveProfileId = game.Id;
        e.S.Current[main] = game.Colors[main].Clone();
        e.S.StartWithWindows = true;
        foreach (var (id, k) in new[] { ("reset", Keys.D0), ("next", Keys.PageDown), ("prev", Keys.PageUp), ("gamma+", Keys.Add), ("gamma-", Keys.Subtract),
                                        ("vib+", Keys.Right), ("vib-", Keys.Left), ("show", Keys.C) })
            e.S.Keys[id] = Key(k);
        return e;
    }

    public static MainForm Window(AppContext app)
    {
        var f = new MainForm(app) { StartPosition = FormStartPosition.Manual, Location = new Point(-32000, -32000), ShowInTaskbar = false };
        f.Show();
        return f;
    }

    public static void Shot(Form f, string file)
    {
        Application.DoEvents();
        using var bmp = new Bitmap(f.Width, f.Height);
        f.DrawToBitmap(bmp, new Rectangle(Point.Empty, f.Size));
        bmp.Save(file, ImageFormat.Png);
    }
}
