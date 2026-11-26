using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Wbh.Core.ViewModels
{
    /// <summary>
    /// The expanded view: every shown zone in detail, with a search field instead of the widget's
    /// status filter. Its selection, search text and collapsed countries are its own and are not
    /// remembered; it starts with every country expanded.
    /// </summary>
    public sealed class ExpandedViewModel : DashboardViewModel
    {
        private readonly HashSet<string> _collapsed = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private string _query = string.Empty;
        private string _localDateLine = string.Empty;

        public ExpandedViewModel(IClock clock, ZoneClock zoneClock, SettingsService settings)
            : base(clock, zoneClock, settings)
        {
            Start();
        }

        /// <summary>Search text: keeps countries whose name, code, zone name or city matches.</summary>
        public string Query
        {
            get => _query;
            set
            {
                if (Set(ref _query, value ?? string.Empty))
                {
                    Refresh();
                }
            }
        }

        /// <summary>For example "Thursday, November 26 · FLE Standard Time · UTC+2".</summary>
        public string LocalDateLine
        {
            get => _localDateLine;
            private set => Set(ref _localDateLine, value);
        }

        public string OpenCountText => OpenCount + " open now";

        public string NearCountText => NearCount + " near hours";

        public string ClosedCountText => ClosedCount + " closed";

        /// <summary>For example "Open · 9 AM–9 PM".</summary>
        public string OpenLegend => "Open · " + HoursText;

        /// <summary>For example "Near hours · 3h before / after" or "Near hours · 2h before · 1h after".</summary>
        public string NearLegend
        {
            get
            {
                var before = DisplayFormat.Duration(Config.WarningBefore);
                var after = DisplayFormat.Duration(Config.WarningAfter);
                return "Near hours · " + (before == after ? before + " before / after" : before + " before · " + after + " after");
            }
        }

        /// <summary>For example "Closed · weekends off" or "Closed · Sun off".</summary>
        public string ClosedLegend
        {
            get
            {
                // Monday first, as a week is usually read.
                var week = new[] { DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday, DayOfWeek.Thursday, DayOfWeek.Friday, DayOfWeek.Saturday, DayOfWeek.Sunday };
                var off = week.Where(d => !Config.IsBusinessDay(d)).ToList();
                string text;
                if (off.Count == 0)
                {
                    text = "no days off";
                }
                else if (off.Count == 2 && off[0] == DayOfWeek.Saturday && off[1] == DayOfWeek.Sunday)
                {
                    text = "weekends off";
                }
                else
                {
                    text = string.Join(", ", off.Select(d => d.ToString().Substring(0, 3))) + " off";
                }

                return "Closed · " + text;
            }
        }

        protected override bool SelectionEnabled => true;

        protected override bool IsListed(CountryGroupViewModel group, ZoneRowViewModel row)
        {
            // A matching country keeps all of its zones, so the match stays in context.
            var query = _query.Trim();
            return query.Length == 0
                || Contains(group.Name, query)
                || string.Equals(group.Code, query, StringComparison.OrdinalIgnoreCase)
                || group.Zones.Any(z => Contains(z.Zone.Name, query) || Contains(z.Zone.City, query));
        }

        protected override string DescribeNothingListed() => "No countries match “" + _query.Trim() + "”.";

        protected override bool IsCollapsed(CountrySettings country) => _collapsed.Contains(country.Code ?? string.Empty);

        protected override void OnCollapsedChanged(string countryCode, bool collapsed)
        {
            if (collapsed)
            {
                _collapsed.Add(countryCode);
            }
            else
            {
                _collapsed.Remove(countryCode);
            }
        }

        protected override void OnRebuilding()
        {
            OnPropertyChanged(nameof(OpenLegend));
            OnPropertyChanged(nameof(NearLegend));
            OnPropertyChanged(nameof(ClosedLegend));
        }

        protected override void OnRefreshed(ZoneTime local)
        {
            LocalDateLine = local.LocalTime.ToString("dddd, MMMM d", CultureInfo.InvariantCulture)
                + " · " + Clock.LocalZone.Id
                + " · " + DisplayFormat.UtcOffset(local.UtcOffset);
            OnPropertyChanged(nameof(OpenCountText));
            OnPropertyChanged(nameof(NearCountText));
            OnPropertyChanged(nameof(ClosedCountText));
            OnPropertyChanged(nameof(OpenLegend));
        }

        private static bool Contains(string text, string query)
        {
            // Ignore case and accents, so "sao paulo" finds "São Paulo".
            return CultureInfo.InvariantCulture.CompareInfo.IndexOf(text, query, CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace) >= 0;
        }
    }
}
