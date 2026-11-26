using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Windows.Input;

namespace Wbh.Core.ViewModels
{
    public enum SettingsPage
    {
        General,
        Countries,
        BusinessHours,
        LocalTime,
    }

    /// <summary>One entry of the Settings navigation list.</summary>
    public sealed class SettingsNavItem
    {
        public SettingsNavItem(SettingsPage page, string title)
        {
            Page = page;
            Title = title;
        }

        public SettingsPage Page { get; }

        public string Title { get; }

        /// <summary>The title, so assistive tools announce the entry by name.</summary>
        public override string ToString() => Title;
    }

    /// <summary>One day of the week on the Business hours page.</summary>
    public sealed class DayToggleViewModel : ObservableObject
    {
        private readonly SettingsService _settings;

        public DayToggleViewModel(SettingsService settings, DayOfWeek day)
        {
            _settings = settings;
            Day = day;
        }

        public DayOfWeek Day { get; }

        public string Short => Day.ToString().Substring(0, 3);

        public string Full => Day.ToString();

        public bool IsOn
        {
            get => _settings.Current.BusinessHours!.BusinessDays!.Contains((int)Day);
            set
            {
                if (value != IsOn)
                {
                    _settings.Update(s =>
                    {
                        var days = s.BusinessHours!.BusinessDays!;
                        days.Remove((int)Day);
                        if (value)
                        {
                            days.Add((int)Day);
                        }
                    });
                }
            }
        }

        internal void Notify() => OnPropertyChanged(nameof(IsOn));
    }

    /// <summary>One stretch of the 24-hour colour bar.</summary>
    public sealed class LegendSegment
    {
        public LegendSegment(ActivityStatus status, int startMinutes, int endMinutes)
        {
            Status = status;
            StartMinutes = startMinutes;
            EndMinutes = endMinutes;
        }

        public ActivityStatus Status { get; }

        public int StartMinutes { get; }

        public int EndMinutes { get; }

        /// <summary>Relative width of the stretch, in hours.</summary>
        public double Hours => (EndMinutes - StartMinutes) / 60.0;
    }

    /// <summary>A zone of a selected country on the Countries &amp; time zones page.</summary>
    public sealed class SelectedZoneViewModel
    {
        private readonly Action<bool> _setShown;

        public SelectedZoneViewModel(string name, string detail, bool isShown, bool canMoveUp, bool canMoveDown, Action<bool> setShown, Action moveUp, Action moveDown)
        {
            Name = name;
            Detail = detail;
            _isShown = isShown;
            CanMoveUp = canMoveUp;
            CanMoveDown = canMoveDown;
            _setShown = setShown;
            MoveUpCommand = new RelayCommand(moveUp);
            MoveDownCommand = new RelayCommand(moveDown);
        }

        private bool _isShown;

        public string Name { get; }

        /// <summary>City and current offset, for example "New York · UTC−5".</summary>
        public string Detail { get; }

        public bool IsShown
        {
            get => _isShown;
            set
            {
                if (_isShown != value)
                {
                    _isShown = value;
                    _setShown(value);
                }
            }
        }

        public bool CanMoveUp { get; }

        public bool CanMoveDown { get; }

        public ICommand MoveUpCommand { get; }

        public ICommand MoveDownCommand { get; }
    }

    /// <summary>A selected country on the Countries &amp; time zones page.</summary>
    public sealed class SelectedCountryViewModel : ObservableObject
    {
        private bool _isOpen;

        public SelectedCountryViewModel(Country country, string summary, IReadOnlyList<SelectedZoneViewModel> zones, bool isOpen, bool canMoveUp, bool canMoveDown, Action moveUp, Action moveDown, Action remove)
        {
            Code = country.Code;
            Name = country.Name;
            Summary = summary;
            Zones = zones;
            _isOpen = isOpen;
            CanMoveUp = canMoveUp;
            CanMoveDown = canMoveDown;
            MoveUpCommand = new RelayCommand(moveUp);
            MoveDownCommand = new RelayCommand(moveDown);
            RemoveCommand = new RelayCommand(remove);
            ToggleCommand = new RelayCommand(() => IsOpen = !IsOpen);
        }

        public string Code { get; }

        public string Name { get; }

        /// <summary>For example "4 of 7 time zones shown", followed by the country's own hours when it has them.</summary>
        public string Summary { get; }

        /// <summary>The country's own business hours controls.</summary>
        public CountryHoursViewModel? Hours { get; internal set; }

        public IReadOnlyList<SelectedZoneViewModel> Zones { get; }

        /// <summary>Whether the zone list of this country is unfolded in Settings.</summary>
        public bool IsOpen
        {
            get => _isOpen;
            set => Set(ref _isOpen, value);
        }

        public bool CanMoveUp { get; }

        public bool CanMoveDown { get; }

        public ICommand MoveUpCommand { get; }

        public ICommand MoveDownCommand { get; }

        public ICommand RemoveCommand { get; }

        public ICommand ToggleCommand { get; }
    }

    /// <summary>
    /// State and actions of the Settings window. Every change goes straight to the
    /// <see cref="SettingsService"/>, which saves it and updates the widget; this class then
    /// re-reads what it shows.
    /// </summary>
    public sealed class SettingsViewModel : ObservableObject
    {
        private const int StepMinutes = 30;
        private const int MinutesPerDay = 24 * 60;

        private static readonly DayOfWeek[] WeekOrder =
        {
            DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday, DayOfWeek.Thursday,
            DayOfWeek.Friday, DayOfWeek.Saturday, DayOfWeek.Sunday,
        };

        private readonly SettingsService _settings;
        private readonly IClock _clock;
        private readonly ZoneClock _zoneClock;
        private readonly IStartupRegistration _startup;
        private SettingsNavItem _selectedNav;

        public SettingsViewModel(SettingsService settings, IClock clock, ZoneClock zoneClock, IStartupRegistration startup)
        {
            _settings = settings ?? throw new ArgumentNullException(nameof(settings));
            _clock = clock ?? throw new ArgumentNullException(nameof(clock));
            _zoneClock = zoneClock ?? throw new ArgumentNullException(nameof(zoneClock));
            _startup = startup ?? throw new ArgumentNullException(nameof(startup));

            Navigation = new[]
            {
                new SettingsNavItem(SettingsPage.General, "General"),
                new SettingsNavItem(SettingsPage.Countries, "Countries & time zones"),
                new SettingsNavItem(SettingsPage.BusinessHours, "Business hours"),
                new SettingsNavItem(SettingsPage.LocalTime, "Local time"),
            };
            _selectedNav = Navigation[0];
            Days = WeekOrder.Select(d => new DayToggleViewModel(settings, d)).ToList();

            StartEarlierCommand = new RelayCommand(() => StepHours(h => h.StartMinutes = Wrap(h.StartMinutes!.Value - StepMinutes)));
            StartLaterCommand = new RelayCommand(() => StepHours(h => h.StartMinutes = Wrap(h.StartMinutes!.Value + StepMinutes)));
            EndEarlierCommand = new RelayCommand(() => StepHours(h => h.EndMinutes = Wrap(h.EndMinutes!.Value - StepMinutes)));
            EndLaterCommand = new RelayCommand(() => StepHours(h => h.EndMinutes = Wrap(h.EndMinutes!.Value + StepMinutes)));
            WarningBeforeLessCommand = new RelayCommand(() => StepHours(h => h.WarningBeforeMinutes = ClampWarning(h.WarningBeforeMinutes!.Value - 60)));
            WarningBeforeMoreCommand = new RelayCommand(() => StepHours(h => h.WarningBeforeMinutes = ClampWarning(h.WarningBeforeMinutes!.Value + 60)));
            WarningAfterLessCommand = new RelayCommand(() => StepHours(h => h.WarningAfterMinutes = ClampWarning(h.WarningAfterMinutes!.Value - 60)));
            WarningAfterMoreCommand = new RelayCommand(() => StepHours(h => h.WarningAfterMinutes = ClampWarning(h.WarningAfterMinutes!.Value + 60)));
            GoToLocalTimeCommand = new RelayCommand(() => Page = SettingsPage.LocalTime);

            _settings.Changed += (s, e) => Reload();
            Reload();
        }

        // ---- Navigation ---------------------------------------------------------------------

        public IReadOnlyList<SettingsNavItem> Navigation { get; }

        public SettingsNavItem SelectedNav
        {
            get => _selectedNav;
            set
            {
                if (value != null && Set(ref _selectedNav, value))
                {
                    OnPropertyChanged(nameof(Page));
                    OnPropertyChanged(nameof(PageTitle));
                    OnPropertyChanged(nameof(IsGeneralPage));
                    OnPropertyChanged(nameof(IsCountriesPage));
                    OnPropertyChanged(nameof(IsBusinessHoursPage));
                    OnPropertyChanged(nameof(IsLocalTimePage));
                }
            }
        }

        public SettingsPage Page
        {
            get => _selectedNav.Page;
            set => SelectedNav = Navigation.First(n => n.Page == value);
        }

        public string PageTitle => _selectedNav.Title;

        public bool IsGeneralPage => Page == SettingsPage.General;

        public bool IsCountriesPage => Page == SettingsPage.Countries;

        public bool IsBusinessHoursPage => Page == SettingsPage.BusinessHours;

        public bool IsLocalTimePage => Page == SettingsPage.LocalTime;

        public ICommand GoToLocalTimeCommand { get; }

        // ---- General ------------------------------------------------------------------------

        /// <summary>Whether Windows will start the application at sign-in. Reads the real registration.</summary>
        public bool StartWithWindows
        {
            get => _startup.IsEnabled;
            set
            {
                if (value != _startup.IsEnabled)
                {
                    _startup.SetEnabled(value);
                }

                OnPropertyChanged(nameof(StartWithWindows));
            }
        }

        public bool AlwaysOnTop
        {
            get => _settings.Current.AlwaysOnTop;
            set
            {
                if (value != AlwaysOnTop)
                {
                    _settings.Update(s => s.AlwaysOnTop = value);
                }
            }
        }

        /// <summary>True for the compact widget layout, false for the standard one.</summary>
        public bool CompactMode
        {
            get => _settings.Current.CompactMode ?? true;
            set
            {
                if (value != CompactMode)
                {
                    _settings.Update(s => s.CompactMode = value);
                }
            }
        }

        public bool IsFilterAll
        {
            get => _settings.Current.StatusFilter == AppSettings.FilterAll;
            set => SetFilter(value, AppSettings.FilterAll);
        }

        public bool IsFilterOpenAndNear
        {
            get => _settings.Current.StatusFilter == AppSettings.FilterOpenAndNear;
            set => SetFilter(value, AppSettings.FilterOpenAndNear);
        }

        public bool IsFilterOpen
        {
            get => _settings.Current.StatusFilter == AppSettings.FilterOpen;
            set => SetFilter(value, AppSettings.FilterOpen);
        }

        public bool IsThemeSystem
        {
            get => _settings.Current.Theme == AppSettings.ThemeSystem;
            set => SetTheme(value, AppSettings.ThemeSystem);
        }

        public bool IsThemeLight
        {
            get => _settings.Current.Theme == AppSettings.ThemeLight;
            set => SetTheme(value, AppSettings.ThemeLight);
        }

        public bool IsThemeDark
        {
            get => _settings.Current.Theme == AppSettings.ThemeDark;
            set => SetTheme(value, AppSettings.ThemeDark);
        }

        public bool Is12Hour
        {
            get => !_settings.Current.Use24Hour;
            set => SetUse24Hour(value, false);
        }

        public bool Is24Hour
        {
            get => _settings.Current.Use24Hour;
            set => SetUse24Hour(value, true);
        }

        /// <summary>The detected zone and offset, for example "FLE Standard Time · UTC+02:00".</summary>
        public string LocalZoneSummary => LocalZoneName + " · " + LocalOffsetText;

        // ---- Business hours -----------------------------------------------------------------

        public string StartText => DisplayFormat.Time(Config.Start, _settings.Current.Use24Hour);

        public string EndText => DisplayFormat.Time(Config.End, _settings.Current.Use24Hour);

        public string WarningBeforeText => DisplayFormat.Hours((int)Config.WarningBefore.TotalHours);

        public string WarningAfterText => DisplayFormat.Hours((int)Config.WarningAfter.TotalHours);

        public IReadOnlyList<DayToggleViewModel> Days { get; }

        public ICommand StartEarlierCommand { get; }

        public ICommand StartLaterCommand { get; }

        public ICommand EndEarlierCommand { get; }

        public ICommand EndLaterCommand { get; }

        public ICommand WarningBeforeLessCommand { get; }

        public ICommand WarningBeforeMoreCommand { get; }

        public ICommand WarningAfterLessCommand { get; }

        public ICommand WarningAfterMoreCommand { get; }

        /// <summary>The 24-hour colour bar for a business day, left to right from midnight.</summary>
        public IReadOnlyList<LegendSegment> Legend { get; private set; } = new LegendSegment[0];

        /// <summary>The five labels under the bar: midnight, 6, noon, 18, midnight.</summary>
        public IReadOnlyList<string> LegendAxis => _settings.Current.Use24Hour
            ? new[] { "0:00", "6:00", "12:00", "18:00", "24:00" }
            : new[] { "12 AM", "6 AM", "12 PM", "6 PM", "12 AM" };

        /// <summary>The open period, for example "9:00 AM – 9:00 PM".</summary>
        public string OpenRange => DisplayFormat.Range(Config.Start, Config.End, _settings.Current.Use24Hour);

        public string OpenDescription => "Inside business hours: " + OpenRange + ". A good time to reach out.";

        public string NearDescription
        {
            get
            {
                var ranges = Ranges(ActivityStatus.Near);
                return (ranges.Count == 0
                    ? "No warning period is set"
                    : "Approaching or just after business hours: " + string.Join(" and ", ranges))
                    + ". Messages may be read, replies are less likely.";
            }
        }

        public string ClosedDescription
        {
            get
            {
                var ranges = Ranges(ActivityStatus.Closed);
                return "Outside both periods" + (ranges.Count == 0 ? string.Empty : " (" + string.Join(", ", ranges) + ")")
                    + ", and on days that aren’t business days.";
            }
        }

        // ---- Countries ----------------------------------------------------------------------

        public ObservableCollection<SelectedCountryViewModel> Countries { get; } = new ObservableCollection<SelectedCountryViewModel>();

        /// <summary>Creates the state for one showing of the Add country dialog.</summary>
        public AddCountryViewModel CreateAddCountry() => new AddCountryViewModel(_settings, _clock, _zoneClock);

        // ---- Local time ---------------------------------------------------------------------

        public string LocalZoneName => _clock.LocalZone.Id;

        public string LocalOffsetText => DisplayFormat.UtcOffsetLong(_zoneClock.GetLocal(_clock.UtcNow).UtcOffset);

        /// <summary>For example "Thursday 3:34 PM".</summary>
        public string LocalNowText
        {
            get
            {
                var local = _zoneClock.GetLocal(_clock.UtcNow);
                return local.DayOfWeek + " " + DisplayFormat.Time(local.LocalTime, _settings.Current.Use24Hour);
            }
        }

        public string DaylightSavingText
        {
            get
            {
                var zone = _clock.LocalZone;
                if (!zone.SupportsDaylightSavingTime)
                {
                    return "Not observed in this zone";
                }

                return zone.IsDaylightSavingTime(DateTime.SpecifyKind(_clock.UtcNow, DateTimeKind.Utc)) ? "In effect now" : "Not in effect now";
            }
        }

        /// <summary>
        /// Re-reads values that can change outside Settings: the clock, the system time zone and
        /// the start-with-Windows registration.
        /// </summary>
        public void RefreshExternalState()
        {
            OnAllPropertiesChanged();
        }

        // ---- Internals ----------------------------------------------------------------------

        private BusinessHoursConfig Config => _settings.Current.ToBusinessHours();

        private void SetTheme(bool selected, string theme)
        {
            if (selected && _settings.Current.Theme != theme)
            {
                _settings.Update(s => s.Theme = theme);
            }
        }

        private void SetFilter(bool selected, string filter)
        {
            if (selected && _settings.Current.StatusFilter != filter)
            {
                _settings.Update(s => s.StatusFilter = filter);
            }
        }

        private void SetUse24Hour(bool selected, bool use24Hour)
        {
            if (selected && _settings.Current.Use24Hour != use24Hour)
            {
                _settings.Update(s => s.Use24Hour = use24Hour);
            }
        }

        private void StepHours(Action<BusinessHoursSettings> change)
        {
            _settings.Update(s => change(s.BusinessHours!));
        }

        private static int Wrap(int minutes) => ((minutes % MinutesPerDay) + MinutesPerDay) % MinutesPerDay;

        private static int ClampWarning(int minutes) => Math.Max(0, Math.Min(BusinessHoursSettings.MaxWarningMinutes, minutes));

        private void Reload()
        {
            Legend = BuildLegend();
            RebuildCountries();
            foreach (var day in Days)
            {
                day.Notify();
            }

            OnAllPropertiesChanged();
        }

        /// <summary>
        /// Asks the status calculator about every quarter hour of a mid-week day on which every day
        /// is a business day, and merges equal neighbours. Reusing the calculator means hours that
        /// cross midnight and overlapping warnings are drawn by the same rules the widget uses.
        /// </summary>
        private IReadOnlyList<LegendSegment> BuildLegend()
        {
            const int slot = 15;
            var config = Config;
            var everyDay = new BusinessHoursConfig(config.Start, config.End, (DayOfWeek[])Enum.GetValues(typeof(DayOfWeek)), config.WarningBefore, config.WarningAfter);
            var day = new DateTime(2026, 11, 25, 0, 0, 0, DateTimeKind.Utc);

            var segments = new List<LegendSegment>();
            var start = 0;
            var current = ActivityStatusCalculator.Evaluate(day, TimeZoneInfo.Utc, everyDay).Status;
            for (var minute = slot; minute <= MinutesPerDay; minute += slot)
            {
                var status = minute == MinutesPerDay ? (ActivityStatus?)null : ActivityStatusCalculator.Evaluate(day.AddMinutes(minute), TimeZoneInfo.Utc, everyDay).Status;
                if (status != current)
                {
                    segments.Add(new LegendSegment(current, start, minute));
                    start = minute;
                    current = status ?? current;
                }
            }

            return segments;
        }

        /// <summary>The time ranges of one status on the bar; a range that wraps past midnight is given as one.</summary>
        private List<string> Ranges(ActivityStatus status)
        {
            var use24Hour = _settings.Current.Use24Hour;
            var mine = Legend.Where(s => s.Status == status).ToList();
            var ranges = new List<string>();
            var wraps = Legend.Count > 1 && Legend[0].Status == status && Legend[Legend.Count - 1].Status == status;
            foreach (var segment in mine)
            {
                if (wraps && (segment == Legend[0] || segment == Legend[Legend.Count - 1]))
                {
                    continue;
                }

                ranges.Add(DisplayFormat.Range(TimeSpan.FromMinutes(segment.StartMinutes), TimeSpan.FromMinutes(segment.EndMinutes), use24Hour));
            }

            if (wraps)
            {
                ranges.Add(DisplayFormat.Range(TimeSpan.FromMinutes(Legend[Legend.Count - 1].StartMinutes), TimeSpan.FromMinutes(Legend[0].EndMinutes), use24Hour));
            }

            return ranges;
        }

        private void RebuildCountries()
        {
            var open = new HashSet<string>(Countries.Where(c => c.IsOpen).Select(c => c.Code), StringComparer.OrdinalIgnoreCase);
            var utcNow = _clock.UtcNow;
            var stored = _settings.Current.Countries ?? new List<CountrySettings>();

            Countries.Clear();
            for (var i = 0; i < stored.Count; i++)
            {
                var item = stored[i];
                var country = _settings.Catalog.Find(item.Code ?? string.Empty);
                if (country == null)
                {
                    continue;
                }

                var code = country.Code;
                var zoneSettings = item.Zones ?? new List<ZoneSettings>();
                var zones = new List<SelectedZoneViewModel>();
                for (var j = 0; j < zoneSettings.Count; j++)
                {
                    var zone = country.Zones.FirstOrDefault(z => AppSettings.SameId(z.WindowsId, zoneSettings[j].Id));
                    if (zone == null)
                    {
                        continue;
                    }

                    var id = zone.WindowsId;
                    var time = _zoneClock.Get(id, utcNow);
                    var detail = zone.City + (time == null ? string.Empty : " · " + DisplayFormat.UtcOffset(time.UtcOffset));
                    zones.Add(new SelectedZoneViewModel(
                        zone.Name,
                        detail,
                        zoneSettings[j].Shown,
                        j > 0,
                        j < zoneSettings.Count - 1,
                        shown => EditCountry(code, c => c.Zones!.First(z => AppSettings.SameId(z.Id, id)).Shown = shown),
                        () => EditCountry(code, c => Move(c.Zones!, c.Zones!.FindIndex(z => AppSettings.SameId(z.Id, id)), -1)),
                        () => EditCountry(code, c => Move(c.Zones!, c.Zones!.FindIndex(z => AppSettings.SameId(z.Id, id)), +1))));
                }

                var shownCount = zoneSettings.Count(z => z.Shown);
                var summary = shownCount + " of " + zoneSettings.Count + (zoneSettings.Count == 1 ? " time zone" : " time zones") + " shown";
                var effective = _settings.Current.HoursFor(item);
                if (item.Hours != null)
                {
                    summary += " · own hours " + DisplayFormat.Range(effective.Start, effective.End, _settings.Current.Use24Hour);
                }

                var hours = new CountryHoursViewModel(
                    item.Hours != null,
                    DisplayFormat.Time(effective.Start, _settings.Current.Use24Hour),
                    DisplayFormat.Time(effective.End, _settings.Current.Use24Hour),
                    WeekOrder.Select(day => new CountryDayViewModel(day, effective.IsBusinessDay(day), on => EditCountry(code, c =>
                    {
                        if (c.Hours != null)
                        {
                            c.Hours.BusinessDays!.Remove((int)day);
                            if (on)
                            {
                                c.Hours.BusinessDays.Add((int)day);
                            }
                        }
                    }))).ToList(),
                    custom => EditCountry(code, c => c.Hours = custom ? CopyGeneralHours() : null),
                    by => EditCountry(code, c =>
                    {
                        if (c.Hours != null)
                        {
                            c.Hours.StartMinutes = Wrap(c.Hours.StartMinutes!.Value + by);
                        }
                    }),
                    by => EditCountry(code, c =>
                    {
                        if (c.Hours != null)
                        {
                            c.Hours.EndMinutes = Wrap(c.Hours.EndMinutes!.Value + by);
                        }
                    }));

                Countries.Add(new SelectedCountryViewModel(
                    country,
                    summary,
                    zones,
                    open.Contains(code),
                    i > 0,
                    i < stored.Count - 1,
                    () => _settings.Update(s => Move(s.Countries!, s.Countries!.FindIndex(c => AppSettings.SameId(c.Code, code)), -1)),
                    () => _settings.Update(s => Move(s.Countries!, s.Countries!.FindIndex(c => AppSettings.SameId(c.Code, code)), +1)),
                    () => _settings.Update(s => s.Countries!.RemoveAll(c => AppSettings.SameId(c.Code, code))))
                {
                    Hours = hours,
                });
            }
        }

        /// <summary>A country's own hours start out as a copy of the general ones.</summary>
        private CountryHoursSettings CopyGeneralHours()
        {
            var general = _settings.Current.BusinessHours!;
            return new CountryHoursSettings
            {
                StartMinutes = general.StartMinutes,
                EndMinutes = general.EndMinutes,
                BusinessDays = new List<int>(general.BusinessDays!),
            };
        }

        private void EditCountry(string code, Action<CountrySettings> change)
        {
            _settings.Update(s =>
            {
                var country = s.Countries!.FirstOrDefault(c => AppSettings.SameId(c.Code, code));
                if (country != null)
                {
                    change(country);
                }
            });
        }

        private static void Move<T>(List<T> list, int index, int by)
        {
            var target = index + by;
            if (index < 0 || target < 0 || target >= list.Count)
            {
                return;
            }

            var item = list[index];
            list.RemoveAt(index);
            list.Insert(target, item);
        }
    }
}
