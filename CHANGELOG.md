# Changelog

All notable changes to World Business Hours are listed here. The format follows [Keep a Changelog](https://keepachangelog.com/en/1.1.0/), and versions follow [Semantic Versioning](https://semver.org/).

## [1.1.0] - 2026-11-26

### Added

- Every country and territory is now in the catalog: about 240 of them with over 300 time zones, up from 22 countries. The list comes from the Unicode CLDR mapping of Windows time zones to territories, and country names from Windows.
- Countries that were already in the catalog gain their remaining time zones as optional zones (for example more zones for Russia, Brazil and Canada).

## [1.0.0] - 2026-11-26

First public release.

### Added

- Desktop widget that shows, for each selected country and time zone, the current local time, the difference from your own time, and whether it is inside business hours: open, near hours, or closed. Status is shown by shape as well as colour.
- Compact and standard layouts. The standard layout adds when each zone's status next changes ("Closes in 2h 26m", "Opens Mon") and the zone's day relative to yours; selecting a zone shows its business hours in your own time.
- Expanded view: a larger resizable window with every zone's city, UTC offset, status in words, search, and shortcuts to add a country and open Settings.
- Catalog of 22 countries with their time zones, including zones that differ only by daylight saving rules (for example Sydney and Brisbane). Add, remove and reorder countries; choose and reorder their zones.
- Configurable business hours: start, end, business days, and warning periods before and after. Hours may cross midnight. A country can have its own hours and days.
- Status filter: all zones, open and near hours, or open only.
- System tray icon with show/hide on click, a menu, and a tooltip with status counts. Closing the widget hides it to the tray.
- Always on top, start with Windows, light and dark themes (or follow Windows), 12-hour and 24-hour time.
- Settings are saved to a JSON file as they change. Window positions and sizes are remembered. A damaged settings file is kept aside and defaults are used.
- `--settings <path>` start-up argument to use a different settings file.
- Daylight saving time is handled per zone from the time zone data in Windows; no fixed offsets are used. The widget follows changes to the system clock and time zone while running.

[1.1.0]: https://github.com/eyepokes/wbh/releases/tag/v1.1.0
[1.0.0]: https://github.com/eyepokes/wbh/releases/tag/v1.0.0
