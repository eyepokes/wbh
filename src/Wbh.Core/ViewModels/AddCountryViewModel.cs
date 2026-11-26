using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Linq;
using System.Windows.Input;

namespace Wbh.Core.ViewModels
{
    /// <summary>A zone that can be chosen for the country being added.</summary>
    public sealed class AddZoneViewModel : ObservableObject
    {
        private readonly Action _changed;
        private bool _isChosen;

        public AddZoneViewModel(CatalogZone zone, string offset, bool isChosen, Action changed)
        {
            Zone = zone;
            Offset = offset;
            _isChosen = isChosen;
            _changed = changed;
        }

        public CatalogZone Zone { get; }

        /// <summary>For example "Eastern · New York", or just "Tokyo" when zone and city are the same.</summary>
        public string Name => Zone.Name == Zone.City ? Zone.Name : Zone.Name + " · " + Zone.City;

        /// <summary>The zone's current offset, for example "UTC+11".</summary>
        public string Offset { get; }

        public bool IsChosen
        {
            get => _isChosen;
            set
            {
                if (Set(ref _isChosen, value))
                {
                    _changed();
                }
            }
        }
    }

    /// <summary>A catalog country in the Add country dialog.</summary>
    public sealed class AddCountryRowViewModel : ObservableObject
    {
        private bool _isOpen;

        public AddCountryRowViewModel(Country country, bool isAdded, string summary, IReadOnlyList<AddZoneViewModel> zones, Action<AddCountryRowViewModel> pick)
        {
            Country = country;
            IsAdded = isAdded;
            Summary = summary;
            Zones = zones;
            PickCommand = new RelayCommand(() => pick(this));
        }

        public Country Country { get; }

        public string Code => Country.Code;

        public string Name => Country.Name;

        /// <summary>For example "Tokyo · UTC+9" or "4 time zones · UTC−5 to UTC−2".</summary>
        public string Summary { get; }

        /// <summary>True when the country is already in the user's selection.</summary>
        public bool IsAdded { get; }

        public bool CanPick => !IsAdded;

        public IReadOnlyList<AddZoneViewModel> Zones { get; }

        /// <summary>True for the one country currently picked, whose zones are unfolded.</summary>
        public bool IsOpen
        {
            get => _isOpen;
            internal set => Set(ref _isOpen, value);
        }

        public ICommand PickCommand { get; }
    }

    /// <summary>
    /// State of the Add country dialog: the searchable catalog list, the picked country and the
    /// zones chosen for it. Nothing is changed until <see cref="Confirm"/>.
    /// </summary>
    public sealed class AddCountryViewModel : ObservableObject
    {
        private readonly SettingsService _settings;
        private readonly List<AddCountryRowViewModel> _all = new List<AddCountryRowViewModel>();
        private AddCountryRowViewModel? _picked;
        private string _query = string.Empty;

        public AddCountryViewModel(SettingsService settings, IClock clock, ZoneClock zoneClock)
        {
            _settings = settings ?? throw new ArgumentNullException(nameof(settings));
            var utcNow = clock.UtcNow;
            var selected = new HashSet<string>((settings.Current.Countries ?? new List<CountrySettings>()).Select(c => c.Code ?? string.Empty), StringComparer.OrdinalIgnoreCase);

            foreach (var country in settings.Catalog.Countries.OrderBy(c => c.Name, StringComparer.InvariantCultureIgnoreCase))
            {
                var zones = new List<AddZoneViewModel>();
                var offsets = new List<TimeSpan>();
                foreach (var zone in country.Zones)
                {
                    var time = zoneClock.Get(zone.WindowsId, utcNow);
                    if (time == null)
                    {
                        continue;
                    }

                    offsets.Add(time.UtcOffset);
                    zones.Add(new AddZoneViewModel(zone, DisplayFormat.UtcOffset(time.UtcOffset), zone.ShownByDefault, SelectionChanged));
                }

                if (zones.Count == 0)
                {
                    continue;
                }

                var summary = zones.Count == 1
                    ? zones[0].Name + " · " + zones[0].Offset
                    : zones.Count + " time zones · " + DisplayFormat.UtcOffset(offsets.Min()) + " to " + DisplayFormat.UtcOffset(offsets.Max());
                _all.Add(new AddCountryRowViewModel(country, selected.Contains(country.Code), summary, zones, Pick));
            }

            Filter();
        }

        /// <summary>The countries matching the search text, alphabetical.</summary>
        public ObservableCollection<AddCountryRowViewModel> Rows { get; } = new ObservableCollection<AddCountryRowViewModel>();

        /// <summary>Search text: matches country name, country code, zone name or city, ignoring case and accents.</summary>
        public string Query
        {
            get => _query;
            set
            {
                if (Set(ref _query, value ?? string.Empty))
                {
                    Filter();
                }
            }
        }

        public bool IsEmpty => Rows.Count == 0;

        public string EmptyText => "No countries match “" + _query.Trim() + "”.";

        /// <summary>The picked country, or null.</summary>
        public AddCountryRowViewModel? Picked => _picked;

        /// <summary>For example "Brazil · 2 of 4 time zones selected".</summary>
        public string SelectionText
        {
            get
            {
                if (_picked == null)
                {
                    return "Select a country to choose its time zones.";
                }

                var total = _picked.Zones.Count;
                return _picked.Name + " · " + _picked.Zones.Count(z => z.IsChosen) + " of " + total + (total == 1 ? " time zone" : " time zones") + " selected";
            }
        }

        /// <summary>True while a country is picked and at least one of its zones is chosen.</summary>
        public bool CanAdd => _picked != null && _picked.Zones.Any(z => z.IsChosen);

        /// <summary>Adds the picked country with the chosen zones to the end of the selection.</summary>
        /// <returns>False when nothing could be added.</returns>
        public bool Confirm()
        {
            if (!CanAdd || _picked == null)
            {
                return false;
            }

            var picked = _picked;
            var chosen = new HashSet<string>(picked.Zones.Where(z => z.IsChosen).Select(z => z.Zone.WindowsId), StringComparer.OrdinalIgnoreCase);
            _settings.Update(s =>
            {
                s.Countries!.RemoveAll(c => AppSettings.SameId(c.Code, picked.Code));
                s.Countries.Add(new CountrySettings
                {
                    Code = picked.Code,
                    Collapsed = false,
                    Zones = picked.Country.Zones.Select(z => new ZoneSettings { Id = z.WindowsId, Shown = chosen.Contains(z.WindowsId) }).ToList(),
                });
            });
            return true;
        }

        private void Pick(AddCountryRowViewModel row)
        {
            if (row.IsAdded)
            {
                return;
            }

            var next = _picked == row ? null : row;
            if (_picked != null)
            {
                _picked.IsOpen = false;
            }

            _picked = next;
            if (_picked != null)
            {
                _picked.IsOpen = true;
            }

            OnPropertyChanged(nameof(Picked));
            SelectionChanged();
        }

        private void SelectionChanged()
        {
            OnPropertyChanged(nameof(SelectionText));
            OnPropertyChanged(nameof(CanAdd));
        }

        private void Filter()
        {
            var query = _query.Trim();
            Rows.Clear();
            foreach (var row in _all)
            {
                if (query.Length == 0 || Matches(row.Country, query))
                {
                    Rows.Add(row);
                }
            }

            OnPropertyChanged(nameof(IsEmpty));
            OnPropertyChanged(nameof(EmptyText));
        }

        private static bool Matches(Country country, string query)
        {
            return Contains(country.Name, query)
                || string.Equals(country.Code, query, StringComparison.OrdinalIgnoreCase)
                || country.Zones.Any(z => Contains(z.Name, query) || Contains(z.City, query));
        }

        private static bool Contains(string text, string query)
        {
            // Ignore case and accents, so "sao paulo" finds "São Paulo".
            return CultureInfo.InvariantCulture.CompareInfo.IndexOf(text, query, CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace) >= 0;
        }
    }
}
