# DeskColor

English | [Русский](README.ru.md)

Desktop color settings for **NVIDIA graphics cards** under Windows: brightness, contrast, gamma, digital vibrance and hue for each display, profiles with hotkeys, and profiles that turn on by themselves in games. It does the job of the "Adjust desktop color settings" page of the NVIDIA Control Panel.

**Made for NVIDIA graphics cards only.** On AMD and Intel graphics digital vibrance and hue do not work, see [Requirements](#requirements).

## Download

**[Download DeskColor-portable.exe](https://github.com/loollolka/DeskColor/releases/latest/download/DeskColor-portable.exe)** (50 MB, Windows 10 or 11, 64-bit, NVIDIA graphics card)

1. Put the file in a folder where it will stay. There is nothing to install.
2. Run it. The file has no paid signature, so Windows may show "Windows protected your PC": click "More info", then "Run anyway". The SHA-256 of every file is in the release notes, and you can build the program yourself, see below.
3. The close button hides the window in the tray near the clock, and the hotkeys keep working. To close the program for good, right-click the icon there and choose Exit.
4. To update, exit the program and replace the file. Your settings stay.
5. To remove it, turn off "Start with Windows" in Settings, press "Reset all displays" on the Color tab, exit the program, then delete the file and the folder `%APPDATA%\DeskColor`.

There is also a small [DeskColor.exe](https://github.com/loollolka/DeskColor/releases/latest/download/DeskColor.exe) (0.3 MB). It needs the [.NET 10 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/10.0).

The program starts in English. To switch to Russian, open Settings → Language.

## Screenshots

| | |
|---|---|
| **Color of each display**<br>[![Color](docs/color-en.jpg)](docs/color-en.jpg) | **Profiles**<br>[![Profiles](docs/profiles-en.jpg)](docs/profiles-en.jpg) |
| **Hotkeys**<br>[![Hotkeys](docs/hotkeys-en.jpg)](docs/hotkeys-en.jpg) | **Settings**<br>[![Settings](docs/settings-en.jpg)](docs/settings-en.jpg) |

The displays and profiles in the pictures are made up.

## What is inside

- **Color**: brightness, contrast and gamma for all channels or for red, green and blue separately, digital vibrance and hue. Every display has its own values.
- **Profiles**: save the current colors under a name and turn them on with a hotkey. Press it again to bring the previous colors back.
- **Profiles in games**: write the names of the .exe files, and the profile is on while the game is in front.
- **Hotkeys**: gamma, brightness, contrast and vibrance up and down, reset, next and previous profile, show or hide the window.
- **Watching**: every 2 seconds the program checks the colors and brings them back if a game, sleep or Windows reset them. This can be turned off.
- **Tray icon**, start with Windows, and a short notice on the screen when the colors change.

## Requirements

- **Windows 10 or 11, 64-bit.**
- **An NVIDIA graphics card with the NVIDIA driver installed.** Vibrance and hue go through that driver. The NVIDIA app and the NVIDIA Control Panel are not needed.
- **The display must be connected to the NVIDIA card.** On many laptops the built-in screen is driven by the Intel or AMD chip. For such a display vibrance and hue are greyed out, and the program says why.
- **AMD or Intel graphics without NVIDIA**: the program starts, but vibrance and hue stay grey. Brightness, contrast and gamma go through Windows and not through NVIDIA, so they should work there too, but this was not checked.

## Good to know

- **HDR**: with HDR on, Windows may ignore brightness, contrast and gamma or show them wrong. Microsoft calls the behavior in HDR [undefined](https://learn.microsoft.com/windows/win32/api/wingdi/nf-wingdi-setdevicegammaramp). Turn HDR off if you need these three.
- **Very strong values**: Windows can refuse some values without an error. The program notices this within a few seconds and shows a warning. "Remove the limit" in Settings writes the registry value `GdiIcmGammaRange` = 256 for the whole PC; it needs administrator rights and a restart. To undo it, run this as administrator and restart: `reg delete "HKLM\SOFTWARE\Microsoft\Windows NT\CurrentVersion\ICM" /v GdiIcmGammaRange /f`
- **Games that set their own gamma** reset the colors. The program brings them back within about 2 seconds. If a game does it all the time, use the setting in the game.
- **Night light, f.lux and similar programs** change the same gamma table and can conflict with this one. A monitor calibration (ICC profile) uses it too: it stays until you move brightness, contrast or gamma or press a reset button.
- The notice on the screen is not visible over games in exclusive full screen.
- After Exit the colors stay as they are, unless you turn on "Reset the colors to default when the program exits".
- The program does not touch the running game, it only looks at the name of the program in front. It does not go online.

## Building

1. Install the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0).
2. Double-click `build.cmd`. Both versions appear in the `dist` folder.

Every visible text is written in place as a pair, `Loc.T("русский", "English")`, see `Loc.cs`. The program can save every tab as PNG with made-up displays, without changing anything on the PC: `DeskColor.exe --shots <folder> --lang=en`.

The portable version contains .NET, see [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md). DeskColor is not affiliated with or endorsed by NVIDIA.
