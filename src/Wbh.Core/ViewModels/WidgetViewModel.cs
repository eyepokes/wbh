using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Windows.Input;

namespace Wbh.Core.ViewModels
{
    /// <summary>One time zone row: indicator, name, difference from local time, current time.</summary>
    public sealed class ZoneRowViewModel : ObservableObject
    {
        private ActivityStatus _status = ActivityStatus.Closed;
        private string _statusLabel = string.Empty;
        private string _time = string.Empty;
        private string _difference = string.Empty;
        private string _note = string.Empty;
        private string _day = string.Empty;
        private string _place = string.Empty;
        private bool _isVisible = true;
        private bool _isSelected;

        public ZoneRowViewModel(CatalogZone zone, TimeZoneInfo timeZone, Action<ZoneRowViewModel>? select = null)
        {
            Zone = zone;
            TimeZone = timeZone;
            SelectCommand = new RelayCommand(() => select?.Invoke(this));
        }

        public CatalogZone Zone { get; }

        public TimeZoneInfo TimeZone { get; }

        public string Name => Zone.Name;

        public ActivityStatus Status
        {
            get => _status;
            private set => Set(ref _status, value);
        }

        /// <summary>The status in words, for example "Opens soon".</summary>
        public string StatusLabel
        {
            get => _statusLabel;
            private set => Set(ref _statusLabel, value);
        }

        /// <summary>Current time in the zone, for example "5:34 AM".</summary>
        public string Time
        {
            get => _time;
            private set => Set(ref _time, value);
        }

        /// <summary>Difference from the user's local time, for example "−10h".</summary>
        public string Difference
        {
            get => _difference;
            private set => Set(ref _difference, value);
        }

        /// <summary>When the status next changes, for example "Closes in 2h 26m".</summary>
        public string Note
        {
            get => _note;
            private set => Set(ref _note, value);
        }

        /// <summary>"Today", "Tomorrow" or "Yesterday" relative to the user's date.</summary>
        public string Day
        {
            get => _day;
            private set => Set(ref _day, value);
        }

        /// <summary>The zone's city and current offset, for example "Los Angeles · UTC−8".</summary>
        public string Place
        {
            get => _place;
            private set => Set(ref _place, value);
        }

        /// <summary>False while a filter or search hides this zone.</summary>
        public bool IsVisible
        {
            get => _isVisible;
            internal set => Set(ref _isVisible, value);
        }

        /// <summary>True for the zone whose detail is shown.</summary>
        public bool IsSelected
        {
            get => _isSelected;
            internal set => Set(ref _isSelected, value);
        }

        /// <summary>Selects this zone, or clears the selection if it is already selected.</summary>
        public ICommand SelectCommand { get; }

        /// <summary>The most recent reading; kept for the detail block.</summary>
        internal ZoneTime? LastTime { get; private set; }

        internal void Update(ZoneTime time, StatusResult status, bool use24Hour)
        {
            LastTime = time;
            Status = status.Status;
            StatusLabel = DisplayFormat.StatusLabel(status.Reason);
            Time = DisplayFormat.Time(time.LocalTime, use24Hour);
            Difference = DisplayFormat.Difference(time.DifferenceFromLocal);
            Note = DisplayFormat.StatusNote(status, time.LocalTime);
            Day = DisplayFormat.RelativeDay(time.DayOffsetFromLocal);
            Place = Zone.City + " · " + DisplayFormat.UtcOffset(time.UtcOffset);
        }
    }

    /// <summary>What the detail block says about the selected zone.</summary>
    public sealed class ZoneDetailViewModel
    {
        public ZoneDetailViewModel(string title, string there, string here)
        {
            Title = title;
            There = there;
            Here = here;
        }

        /// <summary>For example "United States · Pacific (UTC−8)".</summary>
        public string Title { get; }

        /// <summary>For example "Business hours there: 9:00 AM – 9:00 PM".</summary>
        public string There { get; }

        /// <summary>For example "Your time: 7:00 PM – 7:00 AM".</summary>
        public string Here { get; }
    }

    /// <summary>A country with its shown zones; can be collapsed.</summary>
    public sealed class CountryGroupViewModel : ObservableObject
    {
        private readonly Action<bool>? _expandedChanged;
        private bool _isExpanded;
        private bool _isVisible = true;
        private string _countText = string.Empty;
        private ZoneDetailViewModel? _detail;

        public CountryGroupViewModel(Country country, IReadOnlyList<ZoneRowViewModel> zones, bool isExpanded, Action<bool>? expandedChanged = null, BusinessHoursConfig? hours = null)
        {
            Country = country;
            Zones = zones;
            Hours = hours ?? BusinessHoursConfig.Default;
            _isExpanded = isExpanded;
            _expandedChanged = expandedChanged;
            _countText = DisplayFormat.ZoneCount(zones.Count);
            ToggleCommand = new RelayCommand(() => IsExpanded = !IsExpanded);
        }

        public Country Country { get; }

        public string Code => Country.Code;

        public string Name => Country.Name;

        public IReadOnlyList<ZoneRowViewModel> Zones { get; }

        /// <summary>The business hours that apply to this country: its own, or the general ones.</summary>
        internal BusinessHoursConfig Hours { get; }

        /// <summary>How many zones are listed, for example "4 zones".</summary>
        public string CountText
        {
            get => _countText;
            private set => Set(ref _countText, value);
        }

        /// <summary>False while a filter or search hides every zone of this country.</summary>
        public bool IsVisible
        {
            get => _isVisible;
            private set => Set(ref _isVisible, value);
        }

        public bool IsExpanded
        {
            get => _isExpanded;
            set
            {
                if (Set(ref _isExpanded, value))
                {
                    _expandedChanged?.Invoke(value);
                }
            }
        }

        /// <summary>Detail of the selected zone, when it belongs to this country; otherwise null.</summary>
        public ZoneDetailViewModel? Detail
        {
            get => _detail;
            internal set
            {
                if (Set(ref _detail, value))
                {
                    OnPropertyChanged(nameof(HasDetail));
                }
            }
        }

        public bool HasDetail => _detail != null;

        public ICommand ToggleCommand { get; }

        internal void UpdateVisibility()
        {
            var visible = Zones.Count(z => z.IsVisible);
            IsVisible = visible > 0;
            CountText = DisplayFormat.ZoneCount(visible);
        }
    }

    /// <summary>
    /// The list of countries and zones with their times and statuses, shared by the widget and the
    /// expanded view. <see cref="Refresh"/> recomputes every row from one captured instant, so all
    /// times and statuses on screen belong to the same moment. The list is rebuilt whenever the
    /// settings change.
    ///
    /// Subclasses decide which rows are listed, whether a zone can be selected, and where the
    /// collapsed state of a country lives. Each window has its own instance, so selection and
    /// collapse never leak from one window to the other.
    /// </summary>
    public abstract class DashboardViewModel : ObservableObject
    {
        private string? _selectedKey;
        private string _localTime = string.Empty;
        private string _localOffset = string.Empty;
        private string _hoursText = string.Empty;
        private string _emptyText = string.Empty;
        private int _openCount;
        private int _nearCount;
        private int _closedCount;

        protected DashboardViewModel(IClock clock, ZoneClock zoneClock, SettingsService settings)
        {
            Clock = clock ?? throw new ArgumentNullException(nameof(clock));
            ZoneClock = zoneClock ?? throw new ArgumentNullException(nameof(zoneClock));
            Settings = settings ?? throw new ArgumentNullException(nameof(settings));
            Settings.Changed += OnSettingsChanged;
        }

        public ObservableCollection<CountryGroupViewModel> Groups { get; } = new ObservableCollection<CountryGroupViewModel>();

        /// <summary>The user's local time, for example "3:34 PM".</summary>
        public string LocalTime
        {
            get => _localTime;
            private set => Set(ref _localTime, value);
        }

        /// <summary>The user's local UTC offset, for example "UTC+2".</summary>
        public string LocalOffset
        {
            get => _localOffset;
            private set => Set(ref _localOffset, value);
        }

        /// <summary>Shown zones that are open, whatever is listed.</summary>
        public int OpenCount
        {
            get => _openCount;
            private set => Set(ref _openCount, value);
        }

        public int NearCount
        {
            get => _nearCount;
            private set => Set(ref _nearCount, value);
        }

        public int ClosedCount
        {
            get => _closedCount;
            private set => Set(ref _closedCount, value);
        }

        /// <summary>Configured business hours, for example "9 AM–9 PM".</summary>
        public string HoursText
        {
            get => _hoursText;
            private set => Set(ref _hoursText, value);
        }

        /// <summary>Why the list is empty, or an empty string when it is not.</summary>
        public string EmptyText
        {
            get => _emptyText;
            private set
            {
                if (Set(ref _emptyText, value))
                {
                    OnPropertyChanged(nameof(HasEmptyText));
                }
            }
        }

        public bool HasEmptyText => _emptyText.Length > 0;

        /// <summary>For example "5 open, 2 near hours, 3 closed".</summary>
        public string Summary => OpenCount + " open, " + NearCount + " near hours, " + ClosedCount + " closed";

        protected IClock Clock { get; }

        protected ZoneClock ZoneClock { get; }

        protected SettingsService Settings { get; }

        /// <summary>The business hours in effect; re-read from the settings at each rebuild.</summary>
        protected BusinessHoursConfig Config { get; private set; } = BusinessHoursConfig.Default;

        protected bool Use24Hour { get; private set; }

        /// <summary>Whether clicking a zone selects it.</summary>
        protected abstract bool SelectionEnabled { get; }

        /// <summary>Stops following the settings. Call when the window that owns this view model closes.</summary>
        public void Detach()
        {
            Settings.Changed -= OnSettingsChanged;
        }

        /// <summary>Recomputes local time, every row, what is listed, and the counts from the current instant.</summary>
        public void Refresh()
        {
            var utcNow = Clock.UtcNow;
            var local = ZoneClock.GetLocal(utcNow);
            LocalTime = DisplayFormat.Time(local.LocalTime, Use24Hour);
            LocalOffset = DisplayFormat.UtcOffset(local.UtcOffset);

            int open = 0, near = 0, closed = 0;
            foreach (var group in Groups)
            {
                foreach (var row in group.Zones)
                {
                    var time = ZoneClock.Get(row.Zone.WindowsId, utcNow);
                    if (time == null)
                    {
                        continue;
                    }

                    var status = ActivityStatusCalculator.Evaluate(utcNow, row.TimeZone, group.Hours);
                    row.Update(time, status, Use24Hour);
                    row.IsVisible = IsListed(group, row);
                    switch (status.Status)
                    {
                        case ActivityStatus.Open: open++; break;
                        case ActivityStatus.Near: near++; break;
                        default: closed++; break;
                    }
                }

                group.UpdateVisibility();
                var selected = group.Zones.FirstOrDefault(z => z.IsSelected);
                group.Detail = selected == null ? null : BuildDetail(group, selected);
            }

            OpenCount = open;
            NearCount = near;
            ClosedCount = closed;
            OnPropertyChanged(nameof(Summary));
            EmptyText = Groups.Count == 0
                ? "No countries selected. Add some in Settings."
                : Groups.Any(g => g.IsVisible) ? string.Empty : DescribeNothingListed();
            OnRefreshed(local);
        }

        /// <summary>Builds the list for the first time. Subclasses call this at the end of their constructor.</summary>
        protected void Start() => Rebuild();

        /// <summary>Whether a zone is listed right now (after its status has been updated).</summary>
        protected abstract bool IsListed(CountryGroupViewModel group, ZoneRowViewModel row);

        /// <summary>The text shown when countries are selected but none is listed.</summary>
        protected abstract string DescribeNothingListed();

        /// <summary>Whether a country starts collapsed.</summary>
        protected abstract bool IsCollapsed(CountrySettings country);

        /// <summary>Called when the user collapses or expands a country.</summary>
        protected abstract void OnCollapsedChanged(string countryCode, bool collapsed);

        /// <summary>Called before the list is rebuilt, for subclasses to re-read their own settings.</summary>
        protected virtual void OnRebuilding()
        {
        }

        /// <summary>Called after every refresh with the user's local time.</summary>
        protected virtual void OnRefreshed(ZoneTime local)
        {
        }

        private void OnSettingsChanged(object? sender, EventArgs e) => Rebuild();

        /// <summary>Selects a zone for the detail block; selecting it again clears the selection.</summary>
        private void ToggleSelection(ZoneRowViewModel row)
        {
            if (!SelectionEnabled)
            {
                return;
            }

            var wasSelected = row.IsSelected;
            foreach (var group in Groups)
            {
                foreach (var zone in group.Zones)
                {
                    zone.IsSelected = false;
                }

                group.Detail = null;
            }

            _selectedKey = null;
            if (wasSelected)
            {
                return;
            }

            var owner = Groups.First(g => g.Zones.Contains(row));
            row.IsSelected = true;
            _selectedKey = Key(owner.Code, row.Zone.WindowsId);
            owner.Detail = BuildDetail(owner, row);
        }

        private ZoneDetailViewModel? BuildDetail(CountryGroupViewModel group, ZoneRowViewModel row)
        {
            var time = row.LastTime;
            if (time == null)
            {
                return null;
            }

            // The same business hours, read on the user's own clock.
            var shift = time.DifferenceFromLocal;
            return new ZoneDetailViewModel(
                group.Name + " · " + row.Name + " (" + DisplayFormat.UtcOffset(time.UtcOffset) + ")",
                "Business hours there: " + DisplayFormat.Range(group.Hours.Start, group.Hours.End, Use24Hour),
                "Your time: " + DisplayFormat.Range(WrapDay(group.Hours.Start - shift), WrapDay(group.Hours.End - shift), Use24Hour));
        }

        private static TimeSpan WrapDay(TimeSpan time)
        {
            var day = TimeSpan.FromHours(24).Ticks;
            return TimeSpan.FromTicks(((time.Ticks % day) + day) % day);
        }

        private static string Key(string countryCode, string zoneId) => countryCode + "|" + zoneId;

        /// <summary>Rebuilds the groups from the current settings and refreshes everything.</summary>
        private void Rebuild()
        {
            var settings = Settings.Current;
            Config = settings.ToBusinessHours();
            Use24Hour = settings.Use24Hour;
            HoursText = DisplayFormat.HoursRange(Config, Use24Hour);
            OnRebuilding();
            if (!SelectionEnabled)
            {
                _selectedKey = null;
            }

            Groups.Clear();
            foreach (var item in settings.Countries ?? new List<CountrySettings>())
            {
                var country = Settings.Catalog.Find(item.Code ?? string.Empty);
                if (country == null)
                {
                    continue;
                }

                // Hidden zones and zones Windows cannot resolve are left out.
                var rows = new List<ZoneRowViewModel>();
                foreach (var zoneSetting in (item.Zones ?? new List<ZoneSettings>()).Where(z => z.Shown))
                {
                    var zone = country.Zones.FirstOrDefault(z => AppSettings.SameId(z.WindowsId, zoneSetting.Id));
                    var timeZone = zone == null ? null : ZoneClock.Resolve(zone.WindowsId);
                    if (zone != null && timeZone != null)
                    {
                        rows.Add(new ZoneRowViewModel(zone, timeZone, ToggleSelection)
                        {
                            IsSelected = _selectedKey == Key(country.Code, zone.WindowsId),
                        });
                    }
                }

                if (rows.Count == 0)
                {
                    continue;
                }

                var code = country.Code;
                Groups.Add(new CountryGroupViewModel(country, rows, !IsCollapsed(item), expanded => OnCollapsedChanged(code, !expanded), settings.HoursFor(item)));
            }

            // The selected zone may have been removed or hidden by the change.
            if (_selectedKey != null && !Groups.SelectMany(g => g.Zones).Any(z => z.IsSelected))
            {
                _selectedKey = null;
            }

            Refresh();
        }
    }

    /// <summary>
    /// The small desktop widget: lists zones according to the status filter, in a compact or a
    /// standard layout, and remembers which countries are collapsed.
    /// </summary>
    public sealed class WidgetViewModel : DashboardViewModel
    {
        private string _filter = AppSettings.FilterAll;

        public WidgetViewModel(IClock clock, ZoneClock zoneClock, SettingsService settings)
            : base(clock, zoneClock, settings)
        {
            TogglePinCommand = new RelayCommand(() => AlwaysOnTop = !AlwaysOnTop);
            ShowAllCommand = new RelayCommand(() => IsFilterAll = true);
            ShowOpenAndNearCommand = new RelayCommand(() => IsFilterOpenAndNear = true);
            ShowOpenCommand = new RelayCommand(() => IsFilterOpen = true);
            Start();
        }

        /// <summary>True for the compact layout, false for the standard one.</summary>
        public bool IsCompact => Settings.Current.CompactMode ?? true;

        /// <summary>Whether the widget stays above other windows. Changing it is saved.</summary>
        public bool AlwaysOnTop
        {
            get => Settings.Current.AlwaysOnTop;
            set
            {
                if (Settings.Current.AlwaysOnTop != value)
                {
                    Settings.Update(s => s.AlwaysOnTop = value);
                }
            }
        }

        public bool IsFilterAll
        {
            get => _filter == AppSettings.FilterAll;
            set => SetFilter(value, AppSettings.FilterAll);
        }

        public bool IsFilterOpenAndNear
        {
            get => _filter == AppSettings.FilterOpenAndNear;
            set => SetFilter(value, AppSettings.FilterOpenAndNear);
        }

        public bool IsFilterOpen
        {
            get => _filter == AppSettings.FilterOpen;
            set => SetFilter(value, AppSettings.FilterOpen);
        }

        public ICommand TogglePinCommand { get; }

        /// <summary>Filter choices, for menus.</summary>
        public ICommand ShowAllCommand { get; }

        public ICommand ShowOpenAndNearCommand { get; }

        public ICommand ShowOpenCommand { get; }

        // The compact layout has no detail block, so there is nothing to select for.
        protected override bool SelectionEnabled => !IsCompact;

        protected override bool IsListed(CountryGroupViewModel group, ZoneRowViewModel row)
        {
            switch (_filter)
            {
                case AppSettings.FilterOpen: return row.Status == ActivityStatus.Open;
                case AppSettings.FilterOpenAndNear: return row.Status != ActivityStatus.Closed;
                default: return true;
            }
        }

        protected override string DescribeNothingListed()
        {
            return _filter == AppSettings.FilterOpen
                ? "No zones are open right now."
                : "No zones are open or near business hours right now.";
        }

        protected override bool IsCollapsed(CountrySettings country) => country.Collapsed;

        protected override void OnCollapsedChanged(string countryCode, bool collapsed)
        {
            // Saved, but nothing else shows this, so nobody needs to be told.
            Settings.Update(s =>
            {
                var stored = s.Countries?.FirstOrDefault(c => AppSettings.SameId(c.Code, countryCode));
                if (stored != null)
                {
                    stored.Collapsed = collapsed;
                }
            }, notify: false);
        }

        protected override void OnRebuilding()
        {
            _filter = Settings.Current.StatusFilter ?? AppSettings.FilterAll;
            OnPropertyChanged(nameof(AlwaysOnTop));
            OnPropertyChanged(nameof(IsCompact));
            OnPropertyChanged(nameof(IsFilterAll));
            OnPropertyChanged(nameof(IsFilterOpenAndNear));
            OnPropertyChanged(nameof(IsFilterOpen));
        }

        private void SetFilter(bool selected, string filter)
        {
            if (selected && _filter != filter)
            {
                Settings.Update(s => s.StatusFilter = filter);
            }
        }
    }
}
