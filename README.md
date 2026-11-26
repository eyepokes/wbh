# World Business Hours

A small Windows 11 desktop widget that shows which of your clients' countries are inside business hours right now.

For each country and time zone you pick, it shows the local time there, how far it is from your own time, and whether people are at work: **open**, **near hours** (shortly before or after), or **closed**. It is one executable of about 175 KB with nothing to install.

<p>
  <img src="docs/screenshots/widget-compact-dark.png" alt="Compact widget, dark theme" width="300">
  <img src="docs/screenshots/widget-standard.png" alt="Standard widget with a zone selected" width="335">
</p>

## Download

Get `wbh.exe` from the [latest release](https://github.com/eyepokes/wbh/releases/latest) and run it. There is no installer; put the file wherever you like.

- **Requirements:** Windows 11. Nothing else needs to be installed. It should also run on Windows 10 with .NET Framework 4.8, but that has not been tested.
- **First run:** the file is not code-signed, so Windows may show "Windows protected your PC". Choose *More info*, then *Run anyway*. Each release lists the SHA-256 checksum of `wbh.exe` if you want to verify the download.

## Using it

- **Tray icon.** The widget lives in the notification area. Click the icon to hide or show the widget; right-click it for the menu. Closing the widget (Alt+F4) only hides it; choose *Exit* from the tray icon or the widget's right-click menu to quit.
- **Header buttons.** Open the expanded view, keep the widget on top of other windows, open Settings.
- **Countries.** Click a country to collapse or expand it. Collapsed countries still show one status dot per zone.
- **Filter.** Right-click the widget to list all zones, open and near hours, or open only.
- **Resize.** Drag the widget's edges. Drag its header to move it.

| Status | Shown as | Meaning |
|---|---|---|
| Open | Filled green dot | Inside business hours |
| Near hours | Half-filled yellow dot | Within the warning period before the start or after the end |
| Closed | Red ring | Outside both, or not a business day |

### Expanded view

A larger window with every zone's city and UTC offset, its status in words, when that status changes, and a search field. Selecting a zone shows its business hours there and in your own time.

<img src="docs/screenshots/expanded-view.png" alt="Expanded view" width="480">

### Settings

| Page | What you can change |
|---|---|
| General | Start with Windows, always on top, compact or standard layout, which zones are listed, theme, 12- or 24-hour time |
| Countries & time zones | Add, remove and reorder countries; choose and reorder their zones; give a country its own business hours |
| Business hours | Start, end, business days, warning period before and after |
| Local time | The time zone Windows reports, which everything is measured from |

Every change is applied and saved at once.

<p>
  <img src="docs/screenshots/settings-business-hours.png" alt="Settings, business hours" width="440">
  <img src="docs/screenshots/settings-countries.png" alt="Settings, countries and time zones" width="440">
</p>
<p>
  <img src="docs/screenshots/add-country.png" alt="Add country dialog" width="300">
  <img src="docs/screenshots/widget-compact-light.png" alt="Compact widget, light theme" width="300">
</p>

### Time zones and daylight saving

The catalog covers every country and territory that Windows has time zone data for, with all of their zones; it is generated from the [Unicode CLDR](https://cldr.unicode.org/) mapping of Windows time zones to territories by `tools\make-catalog.ps1`.

Times come from the time zone data in Windows, per zone and for the current moment; no fixed offsets are stored. Regions whose clocks can differ are separate zones (Sydney and Brisbane, Denver and Phoenix). The widget follows changes to your system clock and time zone while it runs.

### Where settings are kept

| What | Where |
|---|---|
| Preferences | `%LOCALAPPDATA%\WorldBusinessHours\settings.json` |
| A settings file that could not be read | Kept beside it as `settings.invalid.json`; the widget starts with defaults |
| Start with Windows | The current user's `Run` registry key, value `WorldBusinessHours` |

Deleting `settings.json` returns the widget to its defaults. To keep settings somewhere else, for example next to the executable on a USB stick, start it with `wbh.exe --settings <path>`.

## Building from source

You need the [.NET SDK](https://dotnet.microsoft.com/download) (9 or later) on Windows. No IDE is required.

| Command | What it does |
|---|---|
| `build.cmd` | Builds `src\Wbh.App\bin\Release\net48\wbh.exe` and checks the packaging rules |
| `test.cmd` | Runs the unit tests |

The application targets the .NET Framework 4.8 and WPF that ship with Windows, which is why the executable is small and needs no runtime. The release build fails if `wbh.exe` reaches 5 MB or if any library ends up beside it.

| Path | Contents |
|---|---|
| `src/Wbh.Core` | Time zones, status rules, country catalog, settings and view models. No UI dependency. |
| `src/Wbh.App` | The WPF windows. Compiles the `Wbh.Core` sources directly so the output stays one file. |
| `tests/Wbh.Tests` | Unit tests for `Wbh.Core`. |
| `tools` | Scripts that regenerate the icon and the screenshots, and the publishing script. |

Screenshots are retaken with `tools\make-screenshots.ps1` after a build; it runs the application on a temporary settings file and does not touch your own.

## Footprint

Measured on Windows 11, 64-bit, with the widget idle.

| Executable | Memory in use | Memory reserved |
|---|---|---|
| 174 KB | about 5 MB | about 92 MB |

The widget draws in software and gives idle memory back to Windows after each refresh, once a minute. The reserved figure is what WPF sets aside; most of it is not in use while the widget is idle.

## Licence

[MIT](LICENSE)
