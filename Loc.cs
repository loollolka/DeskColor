namespace DeskColor;

/// <summary>
/// Interface language. Every visible text sits in the code as a pair: Loc.T("русский", "English").
/// English is the default; Settings → Language switches it at once, the window and the tray menu are built again.
/// Numbers follow the Windows regional settings of the person running the program.
/// </summary>
static class Loc
{
    public static bool En { get; private set; } = true;

    /// <param name="lang">"ru" or "en"; null or anything else means English.</param>
    public static void Set(string? lang) => En = lang != "ru";

    public static string T(string ru, string en) => En ? en : ru;
}
