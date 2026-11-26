# World Business Hours

A small Windows 11 desktop widget that shows, for a set of countries and their time zones, the current local time and whether it is inside business hours there.

It is one executable, `wbh.exe`. It needs nothing installed: it runs on the .NET Framework and WPF that are part of Windows 11.

## Using it

- The widget lives in the notification area (tray). Click the tray icon to hide or show the widget; right-click it for Show/Hide, Settings and Exit. Its tooltip shows how many zones are open, near hours and closed.
- Closing the widget (Alt+F4) hides it to the tray. To end the application, choose Exit from the tray icon or from the widget's right-click menu.
- The first button in the widget header opens the expanded view: a larger, resizable window with every zone's city, offset, status in words and next change, a search field, and shortcuts to add a country and open Settings. It is also in the tray menu and the widget's right-click menu.
- The gear button in the widget header opens Settings; the pin button keeps the widget above other windows.
- Drag the widget's edges to resize it; the size is remembered separately for the compact and the standard layout.
- A country can have its own business hours and days: in Settings, Countries & time zones, unfold the country and switch on "Own business hours".
- Right-click the widget to choose which zones it lists: all, open and near hours, or open only.
- With compact mode switched off in Settings, each row also shows when its status changes ("Closes in 2h 26m") and clicking a row shows that zone's business hours in your own time.
- Settings has four pages: General (start with Windows, always on top, compact mode, zone filter, theme, time format), Countries & time zones (add, remove, reorder, choose zones), Business hours (start, end, business days, warning periods), and Local time.
- Every change is applied and saved at once.

## Where settings are kept

| What | Where |
|---|---|
| Preferences | `%LOCALAPPDATA%\WorldBusinessHours\settings.json` |
| A settings file that could not be read | Kept beside it as `settings.invalid.json`; the widget starts with defaults |
| Start with Windows | The current user's `Run` registry key, value `WorldBusinessHours` |

Deleting `settings.json` returns the widget to its defaults.

## Build and test

Both commands need only the .NET SDK command line. No IDE is required.

| Command | What it does |
|---|---|
| `build.cmd` | Builds the release executable to `src\Wbh.App\bin\Release\net48\wbh.exe` and checks the packaging rules |
| `test.cmd` | Runs the unit tests |

The release build fails if `wbh.exe` is 5 MB or larger, or if any `.dll` ends up beside it.

## Layout

| Path | Contents |
|---|---|
| `src/Wbh.Core` | Time zone, activity status, country catalog and view model logic. No UI dependency. |
| `src/Wbh.App` | The WPF widget. Compiles the `Wbh.Core` sources directly so the output stays a single file. |
| `tests/Wbh.Tests` | Unit tests for `Wbh.Core`. |

## Measured footprint

Measured on the development machine (Windows 11, 64-bit), not estimated.

| Build | Executable size | Idle working set | Committed (private) memory |
|---|---|---|---|
| Probe: empty frameless window | 8.5 KB | 2.9 MB | 83.8 MB |
| Compact widget, 13 zones shown | 43 KB | 14.2 MB | 92.6 MB |
| With Settings and Add country (Settings closed) | 119 KB | 9.8 MB | 96.3 MB |
| With tray icon, filter and standard layout | 148 KB | 4.6 MB | 90.6 MB |
| With the expanded view (closed) | 163 KB | 4.2 MB | 90.7 MB |
| With resizing, per-country hours and animation | 174 KB | 5.2 MB | 91.8 MB |

Notes on the memory numbers:

- The widget renders in software and hands its idle memory back to Windows after each repaint, which is why the resident (working set) figure is small.
- Committed memory is what WPF and the graphics drivers reserve; most of it is not resident while the widget is idle. Without the two measures above, the same empty window measured 105 MB working set and 120 MB committed.
