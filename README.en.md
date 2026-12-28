<p align="center"><img src="assets/logo.png" width="140" alt="Loucetios logo"></p>

<p align="center"><a href="README.md">Français</a> · <b>English</b> · <a href="README.es.md">Español</a></p>

# Loucetios

Loucetios is a free Windows program that finds the best DCS World settings for your PC. It scans the hardware, the game options and the installed files, then suggests a matching configuration. Nothing is changed until you ask for it.

It never writes to the DCS installation folder, so that it stays compatible with the integrity check.

![Loucetios home page](docs/en/accueil.png)

*Screenshots made with a sample PC and sample flights. The figures shown are not a promised gain.*

## Contents

- [Project status](#project-status)
- [What Loucetios scans](#what-loucetios-scans)
- [Features](#features)
- [How to use it](#how-to-use-it)
- [Auto-test](#auto-test)
- [Integrity check](#integrity-check)
- [Limits](#limits)
- [Privacy](#privacy)
- [Frequently asked questions](#frequently-asked-questions)
- [Building](#building)

## Project status

The current version is 0.6.1. The [changelog](CHANGELOG.md) (in French) lists the changes in each version.

Loucetios is still being tested. The real gain has not been measured on a range of PCs, and passing the integrity check has not yet been tested on a server that enforces it. No executable is published here for now: you need to [build the program](#building).

| Configuration | Support |
|---|---|
| System | Windows 10 and 11, 64-bit |
| DCS World | Eagle Dynamics or Steam version |
| Display | Screen or VR |
| Languages | French, English, Simplified Chinese, Hindi, Spanish and Arabic |
| Installation | None, a single executable |
| Administrator rights | Never requested |

## What Loucetios scans

- **The PC:** processor, graphics card and its driver, system and video memory, screens, DCS drive, power plan, page file and OpenXR.
- **DCS:** location, version, current options, `autoexec.cfg`, shader caches and the game log.
- **Add-ons:** mods and export scripts, such as those of Tacview or SRS.

From this it estimates a graphics card level and a processor level, then picks settings to suit your screen resolution and your frame rate target. Each suggestion shows the current value, the suggested value, the expected impact and the reason. The sources of the rules are in [SOURCES.md](SOURCES.md) (in French).

![Suggested settings](docs/en/reglages.png)

## Features

| Page | What it does |
|---|---|
| Home | Choose a profile (Performance, Balanced or Quality), screen or VR, and a frame rate target |
| DCS settings | See each suggested setting and untick the ones you want to keep |
| Auto-test | Search for the best options automatically inside DCS |
| Measurements | Measure flights, compare them and find the component that holds you back |
| Flight mode | Close the programs you choose, start DCS, then put everything back |
| My presets | Save, apply and share as many configurations as you like |
| Scripts and mods | Measure the cost of export scripts, pause them and read the log analysis |
| PC and Windows | See advice for the PC, adjust Windows and export a report |
| Maintenance | Clean up, back up your controls and start the official DCS repair |

## How to use it

1. Close DCS.
2. Run `Loucetios.exe`. The program is not signed: Windows may show "Windows protected your PC".
3. On the home page, choose Performance, Balanced or Quality, then screen or VR.
4. Click "Optimize DCS". On the "DCS settings" page you can untick what you want to keep.
5. "Undo the last change" restores the previous values.

The Performance profile never suggests a more expensive value than yours.

### Auto-test

The "Auto-test" page searches for the best graphics options by itself. Allow about 20 to 40 minutes without touching the PC.

1. Loucetios starts DCS and opens a short scene on the free Caucasus map: a city, an airfield and clouds.
2. It measures your current options, then changes one setting at a time. The scene is reloaded between two trials, and DCS stays open.
3. It keeps the settings whose effect is greater than 2% and than the normal variation of the measurements, then checks them together.
4. It closes DCS, restores your original options and applies the result. "Undo the last change" cancels it.

![End of a full test suite, here with a simulated DCS](docs/en/autotest.png)

The **full test suite** runs the same search under heavy load. Allow 1 to 1.5 hours.

| Load | Content |
|---|---|
| Calm scene | The auto-test scene |
| 131 units | 96 vehicles, 4 ships and 31 aircraft |
| 361 units | 288 vehicles, 10 ships and 63 aircraft. The options are chosen here |
| 811 units | 680 vehicles, 20 ships and 111 aircraft |

The vehicles of both sides fire at each other on Senaki airfield. All units are immortal, so that the load stays the same from one trial to the next. Each load is measured before and after. If DCS cannot handle 811 units, the suite carries on without that level.

Requirements: DCS closed at the start, the Caucasus map installed and automatic login to DCS. The test runs on screen, not in VR. It does not cover the settings that DCS only reads at startup, such as resolution or textures, nor the cockpit settings.

The short auto-test never raises a setting: a calm scene does not show what it costs in multiplayer. The full test suite can do so with the Quality or Balanced profile, if the cost is measured with 361 units and the target still holds with 811.

The short auto-test has run in DCS on a single PC. The full test suite has only been checked with a simulated DCS.

### Presets

The "My presets" page saves your graphics, cockpit and VR options under a name, with no limit on how many. You can apply, rename, delete and share them. An imported preset does not change your screen resolution. Settings outside the DCS menu and Tacview settings are not included.

### Measuring a flight

1. On the "Measurements" page, turn on measuring.
2. Leave Loucetios open and fly for at least one minute.
3. Come back to the page and refresh it.

Loucetios shows the frame rate, the 1% lows, the stutters and the component that holds you back. The guided search changes a single setting between two flights and keeps it if it gains at least 3%.

![Measurements of a flight](docs/en/mesures.png)

The "Scripts and mods" page measures the cost of each export script and lets you pause it.

### Flight mode

Loucetios asks the programs you tick to close, switches Windows to "Best performance", starts DCS, then puts everything back. No program is ever force-closed.

### Settings outside the DCS menu

The Performance profile suggests two, written to `autoexec.cfg`. They are never ticked by default, because their gain has not been measured:

- objects shown up to 60 km instead of 80;
- no more replay recording.

## Integrity check

Loucetios never writes to the DCS installation folder. It only changes these items in `Saved Games\DCS`:

- `Config\options.lua`, the file that the DCS Options menu writes itself;
- `Config\autoexec.cfg`, only if you tick a setting outside the menu. Your own lines are kept;
- `Scripts\Hooks\loucetios_mesure.lua`, only while measuring is on;
- `Scripts\Hooks\loucetios_autotest.lua`, the missions `Missions\loucetios_autotest*.miz` and two files in `Logs`, only during the auto-test;
- `Scripts\Loucetios` and a three-line block at the top of `Scripts\Export.lua`, only if you measure or pause scripts. The other lines do not change;
- `Config\Input`, `Config\View` and `Scripts\Export.lua`, only when you restore a backup;
- old logs, replays and measurements, sent to the Recycle Bin if you tick them;
- `fxo` and `metashaders2`, the shader caches, only if you ask to empty them. DCS rebuilds them.

The suggested values are compared with those your version of DCS accepts (`optionsDb.lua`, read only).

Repairing DCS starts the official Eagle Dynamics tool, or the Steam one. That tool is then what changes the installation.

## Windows settings

Loucetios never asks for administrator rights. After you confirm, it can change the power mode, Game Mode, background recording and the graphics card used by DCS. The previous values can be restored from the same page.

## Limits

- The graphics card and processor levels on the home page are estimated from their names. Only the "Measurements" and "Auto-test" pages contain measurements.
- The processor temperature is not read: this needs a system driver.
- Loucetios does not change which cores DCS uses, because DCS already spreads them itself.
- The resolution of the VR headset is not detected.

## Privacy

This program will not transfer any information to other networked systems unless specifically requested by the user or the person installing or operating it.

Loucetios does not connect to the Internet. The measurements stay on your PC.

## Code signing policy

Signing is not active yet. The application to SignPath Foundation is planned. Once it is accepted, this section will carry their required notice and the list of roles.

## Frequently asked questions

**How many frames per second will I gain?**
It depends on the PC, the mission and the settings you start from. The "Measurements" page compares your own flights, before and after.

**Can I go back?**
Yes. Loucetios backs up your options before each change, and "Undo the last change" restores them.

**Why does Windows or my antivirus show a warning?**
The program is not signed yet, so an antivirus may flag it by mistake. If in doubt, do not open it: read the code, then build it yourself.

**Do I need to close DCS?**
Yes, to apply settings. DCS rewrites its options when it closes and would erase the changes.

**Does the DCS launcher keep the settings?**
Yes. It rewrites `options.lua` when it opens, but it reads your values first. Apply your settings while it is closed.

**How do I report a problem?**
Open an [issue](https://github.com/Complexfr/Loucetios/issues). You can attach the report from the "PC and Windows" page, after reading through it.

## Files

- Backups: `%LOCALAPPDATA%\Loucetios\sauvegardes`
- Presets: `%LOCALAPPDATA%\Loucetios\presets`
- Chosen language: `%LOCALAPPDATA%\Loucetios\langue.txt`
- Other Loucetios data: `%LOCALAPPDATA%\Loucetios`
- Report without a window: `Loucetios.exe --rapport report.txt`

## Uninstalling

1. Turn off measuring and turn the paused scripts back on.
2. Undo the Windows settings if you wish.
3. Delete `Loucetios.exe` and the `%LOCALAPPDATA%\Loucetios` folder.

## Building

With the .NET 8 SDK or later:

    dotnet build Loucetios.csproj -c Release

Tests, with a copy of your DCS files:

    dotnet run --project tests -- options.lua optionsDb.lua
    lua5.1 tests/sonde.lua
    lua5.1 tests/autotest.lua

Without any DCS file:

    python3 tests/langues.py
    dotnet run --project captures -- images

## Translating

Each language is a file in the `langues` folder: one line of French, its translation below, then a blank line. `tests/langues.py` reports missing texts. The translations have not been reviewed by native-speaking players yet: corrections are welcome.

## License

MIT. The auto-test scene comes from [DCS Graphics Optimizer](https://github.com/Fox3Luck/DCS-Graphics-Optimizer), also under the MIT license; the heavy scenes are derived from it by `missions/generer.py`: see [missions/LICENCE.txt](missions/LICENCE.txt). Loucetios is an independent project, not affiliated with Eagle Dynamics.
