using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.Serialization;

namespace Wbh.Core
{
    /// <summary>
    /// Everything the user can change, in the shape it is saved to disk. Members are nullable
    /// where "missing from the file" has to be told apart from a real value; <see cref="Normalize"/>
    /// fills the gaps and removes anything that cannot be used.
    /// </summary>
    [DataContract]
    public sealed class AppSettings
    {
        public const string ThemeSystem = "system";
        public const string ThemeLight = "light";
        public const string ThemeDark = "dark";

        public const string FilterAll = "all";
        public const string FilterOpenAndNear = "openAndNear";
        public const string FilterOpen = "open";

        /// <summary>Countries collapsed in the compact widget when there are no saved preferences.</summary>
        public static readonly IReadOnlyList<string> DefaultCollapsedCountries = new[] { "CA", "DE", "IN" };

        [DataMember(Name = "version", Order = 0)]
        public int Version { get; set; } = 1;

        [DataMember(Name = "businessHours", Order = 1)]
        public BusinessHoursSettings? BusinessHours { get; set; }

        /// <summary>Selected countries in display order.</summary>
        [DataMember(Name = "countries", Order = 2)]
        public List<CountrySettings>? Countries { get; set; }

        /// <summary>"system", "light" or "dark".</summary>
        [DataMember(Name = "theme", Order = 3)]
        public string? Theme { get; set; }

        [DataMember(Name = "use24Hour", Order = 4)]
        public bool Use24Hour { get; set; }

        [DataMember(Name = "alwaysOnTop", Order = 5)]
        public bool AlwaysOnTop { get; set; }

        /// <summary>True for the compact layout, false for the standard one. Missing means compact.</summary>
        [DataMember(Name = "compactMode", Order = 8)]
        public bool? CompactMode { get; set; }

        /// <summary>Which zones the widget lists: "all", "openAndNear" or "open".</summary>
        [DataMember(Name = "statusFilter", Order = 9)]
        public string? StatusFilter { get; set; }

        /// <summary>Widget position in device-independent pixels; null until the widget has been placed.</summary>
        [DataMember(Name = "windowLeft", Order = 6)]
        public double? WindowLeft { get; set; }

        [DataMember(Name = "windowTop", Order = 7)]
        public double? WindowTop { get; set; }

        /// <summary>Expanded view position and size; null until that window has been opened and closed once.</summary>
        [DataMember(Name = "expandedLeft", Order = 10)]
        public double? ExpandedLeft { get; set; }

        [DataMember(Name = "expandedTop", Order = 11)]
        public double? ExpandedTop { get; set; }

        [DataMember(Name = "expandedWidth", Order = 12)]
        public double? ExpandedWidth { get; set; }

        [DataMember(Name = "expandedHeight", Order = 13)]
        public double? ExpandedHeight { get; set; }

        /// <summary>Widget size in the compact layout; null until the user resizes it.</summary>
        [DataMember(Name = "compactWidth", Order = 14)]
        public double? CompactWidth { get; set; }

        [DataMember(Name = "compactHeight", Order = 15)]
        public double? CompactHeight { get; set; }

        /// <summary>Widget size in the standard layout; null until the user resizes it.</summary>
        [DataMember(Name = "standardWidth", Order = 16)]
        public double? StandardWidth { get; set; }

        [DataMember(Name = "standardHeight", Order = 17)]
        public double? StandardHeight { get; set; }

        /// <summary>
        /// The business hours that apply to a country: its own start, end and days when it has
        /// them, otherwise the general ones. Warning periods are always the general ones.
        /// </summary>
        public BusinessHoursConfig HoursFor(CountrySettings? country)
        {
            var general = ToBusinessHours();
            var own = country?.Hours;
            if (own == null)
            {
                return general;
            }

            own.Normalize();
            return new BusinessHoursConfig(
                TimeSpan.FromMinutes(own.StartMinutes!.Value),
                TimeSpan.FromMinutes(own.EndMinutes!.Value),
                own.BusinessDays!.Select(d => (DayOfWeek)d),
                general.WarningBefore,
                general.WarningAfter);
        }

        /// <summary>The settings a first run starts with.</summary>
        public static AppSettings CreateDefault(CountryCatalog catalog)
        {
            var settings = new AppSettings();
            settings.Normalize(catalog);
            return settings;
        }

        /// <summary>
        /// Makes the settings safe to use: fills in missing parts with defaults, drops countries and
        /// zones the catalog does not know, adds catalog zones a stored country is missing (hidden),
        /// and replaces out-of-range numbers with their defaults.
        /// </summary>
        public void Normalize(CountryCatalog catalog)
        {
            Version = 1;
            BusinessHours = BusinessHours ?? new BusinessHoursSettings();
            BusinessHours.Normalize();

            if (Theme != ThemeLight && Theme != ThemeDark)
            {
                Theme = ThemeSystem;
            }

            CompactMode = CompactMode ?? true;
            if (StatusFilter != FilterOpenAndNear && StatusFilter != FilterOpen)
            {
                StatusFilter = FilterAll;
            }

            if (WindowLeft is double left && (double.IsNaN(left) || double.IsInfinity(left))) WindowLeft = null;
            if (WindowTop is double top && (double.IsNaN(top) || double.IsInfinity(top))) WindowTop = null;
            if (WindowLeft == null || WindowTop == null)
            {
                WindowLeft = null;
                WindowTop = null;
            }

            // The expanded view's bounds are used all together or not at all.
            if (!IsUsable(ExpandedLeft, -100000, 100000) || !IsUsable(ExpandedTop, -100000, 100000) ||
                !IsUsable(ExpandedWidth, 200, 10000) || !IsUsable(ExpandedHeight, 200, 10000))
            {
                ExpandedLeft = null;
                ExpandedTop = null;
                ExpandedWidth = null;
                ExpandedHeight = null;
            }

            // A widget size is a width and a height, or nothing.
            if (!IsUsable(CompactWidth, 200, 10000) || !IsUsable(CompactHeight, 200, 10000))
            {
                CompactWidth = null;
                CompactHeight = null;
            }

            if (!IsUsable(StandardWidth, 200, 10000) || !IsUsable(StandardHeight, 200, 10000))
            {
                StandardWidth = null;
                StandardHeight = null;
            }

            Countries = Countries == null ? DefaultCountries(catalog) : NormalizeCountries(Countries, catalog);
        }

        private static bool IsUsable(double? value, double min, double max)
        {
            return value is double number && !double.IsNaN(number) && number >= min && number <= max;
        }

        /// <summary>The business hours in the form the status calculator takes.</summary>
        public BusinessHoursConfig ToBusinessHours()
        {
            var hours = BusinessHours ?? new BusinessHoursSettings();
            hours.Normalize();
            return new BusinessHoursConfig(
                TimeSpan.FromMinutes(hours.StartMinutes!.Value),
                TimeSpan.FromMinutes(hours.EndMinutes!.Value),
                hours.BusinessDays!.Select(d => (DayOfWeek)d),
                TimeSpan.FromMinutes(hours.WarningBeforeMinutes!.Value),
                TimeSpan.FromMinutes(hours.WarningAfterMinutes!.Value));
        }

        private static List<CountrySettings> DefaultCountries(CountryCatalog catalog)
        {
            var result = new List<CountrySettings>();
            foreach (var code in catalog.DefaultCountryCodes)
            {
                var country = catalog.Find(code);
                if (country != null)
                {
                    result.Add(CountrySettings.FromCatalog(country, DefaultCollapsedCountries.Contains(country.Code)));
                }
            }

            return result;
        }

        private static List<CountrySettings> NormalizeCountries(List<CountrySettings> stored, CountryCatalog catalog)
        {
            var result = new List<CountrySettings>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var item in stored)
            {
                var country = item?.Code == null ? null : catalog.Find(item.Code);
                if (item == null || country == null || !seen.Add(country.Code))
                {
                    continue;
                }

                var zones = new List<ZoneSettings>();
                var seenZones = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (var zone in item.Zones ?? new List<ZoneSettings>())
                {
                    if (zone?.Id != null && country.Zones.Any(z => SameId(z.WindowsId, zone.Id)) && seenZones.Add(zone.Id))
                    {
                        zones.Add(zone);
                    }
                }

                // Zones the catalog has but the file does not (for example after the catalog grew)
                // are added hidden, so nothing new appears uninvited.
                foreach (var zone in country.Zones)
                {
                    if (seenZones.Add(zone.WindowsId))
                    {
                        zones.Add(new ZoneSettings { Id = zone.WindowsId, Shown = false });
                    }
                }

                item.Hours?.Normalize();
                result.Add(new CountrySettings { Code = country.Code, Collapsed = item.Collapsed, Zones = zones, Hours = item.Hours });
            }

            return result;
        }

        internal static bool SameId(string? a, string? b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
    }

    [DataContract]
    public sealed class BusinessHoursSettings
    {
        public const int DefaultStartMinutes = 9 * 60;
        public const int DefaultEndMinutes = 21 * 60;
        public const int DefaultWarningMinutes = 3 * 60;
        public const int MaxWarningMinutes = 6 * 60;

        /// <summary>Minutes after midnight.</summary>
        [DataMember(Name = "startMinutes", Order = 0)]
        public int? StartMinutes { get; set; }

        /// <summary>Minutes after midnight; at or before the start means the next day.</summary>
        [DataMember(Name = "endMinutes", Order = 1)]
        public int? EndMinutes { get; set; }

        /// <summary>0 = Sunday ... 6 = Saturday.</summary>
        [DataMember(Name = "businessDays", Order = 2)]
        public List<int>? BusinessDays { get; set; }

        [DataMember(Name = "warningBeforeMinutes", Order = 3)]
        public int? WarningBeforeMinutes { get; set; }

        [DataMember(Name = "warningAfterMinutes", Order = 4)]
        public int? WarningAfterMinutes { get; set; }

        public void Normalize()
        {
            StartMinutes = InRange(StartMinutes, 0, 1439) ? StartMinutes : DefaultStartMinutes;
            EndMinutes = InRange(EndMinutes, 0, 1439) ? EndMinutes : DefaultEndMinutes;
            WarningBeforeMinutes = InRange(WarningBeforeMinutes, 0, MaxWarningMinutes) ? WarningBeforeMinutes : DefaultWarningMinutes;
            WarningAfterMinutes = InRange(WarningAfterMinutes, 0, MaxWarningMinutes) ? WarningAfterMinutes : DefaultWarningMinutes;
            BusinessDays = BusinessDays == null
                ? new List<int> { 1, 2, 3, 4, 5 }
                : BusinessDays.Where(d => d >= 0 && d <= 6).Distinct().OrderBy(d => d).ToList();
        }

        private static bool InRange(int? value, int min, int max) => value.HasValue && value.Value >= min && value.Value <= max;
    }

    [DataContract]
    public sealed class CountrySettings
    {
        /// <summary>Two-letter country code from the catalog.</summary>
        [DataMember(Name = "code", Order = 0)]
        public string? Code { get; set; }

        [DataMember(Name = "collapsed", Order = 1)]
        public bool Collapsed { get; set; }

        /// <summary>Every zone of the country in display order, shown or not.</summary>
        [DataMember(Name = "zones", Order = 2)]
        public List<ZoneSettings>? Zones { get; set; }

        /// <summary>This country's own business hours, or null to use the general ones.</summary>
        [DataMember(Name = "hours", Order = 3)]
        public CountryHoursSettings? Hours { get; set; }

        public static CountrySettings FromCatalog(Country country, bool collapsed)
        {
            return new CountrySettings
            {
                Code = country.Code,
                Collapsed = collapsed,
                Zones = country.Zones.Select(z => new ZoneSettings { Id = z.WindowsId, Shown = z.ShownByDefault }).ToList(),
            };
        }
    }

    /// <summary>Business hours of one country, replacing the general start, end and business days.</summary>
    [DataContract]
    public sealed class CountryHoursSettings
    {
        /// <summary>Minutes after midnight.</summary>
        [DataMember(Name = "startMinutes", Order = 0)]
        public int? StartMinutes { get; set; }

        /// <summary>Minutes after midnight; at or before the start means the next day.</summary>
        [DataMember(Name = "endMinutes", Order = 1)]
        public int? EndMinutes { get; set; }

        /// <summary>0 = Sunday ... 6 = Saturday.</summary>
        [DataMember(Name = "businessDays", Order = 2)]
        public List<int>? BusinessDays { get; set; }

        public void Normalize()
        {
            StartMinutes = StartMinutes.HasValue && StartMinutes >= 0 && StartMinutes <= 1439 ? StartMinutes : BusinessHoursSettings.DefaultStartMinutes;
            EndMinutes = EndMinutes.HasValue && EndMinutes >= 0 && EndMinutes <= 1439 ? EndMinutes : BusinessHoursSettings.DefaultEndMinutes;
            BusinessDays = BusinessDays == null
                ? new List<int> { 1, 2, 3, 4, 5 }
                : BusinessDays.Where(d => d >= 0 && d <= 6).Distinct().OrderBy(d => d).ToList();
        }
    }

    [DataContract]
    public sealed class ZoneSettings
    {
        /// <summary>Windows time zone identifier, as in the catalog.</summary>
        [DataMember(Name = "id", Order = 0)]
        public string? Id { get; set; }

        [DataMember(Name = "shown", Order = 1)]
        public bool Shown { get; set; }
    }
}
