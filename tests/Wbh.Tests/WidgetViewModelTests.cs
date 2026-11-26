using System;
using System.Collections.Generic;
using System.Linq;
using Wbh.Core;
using Wbh.Core.ViewModels;
using Xunit;

namespace Wbh.Tests
{
    public class WidgetViewModelTests
    {
        // Thursday 2026-11-26 15:34 in Helsinki.
        private static readonly DateTime Thursday = Zones.Utc(2026, 11, 26, 13, 34);

        private static WidgetViewModel Create(FakeClock clock)
        {
            return new WidgetViewModel(clock, new ZoneClock(clock), Zones.InMemorySettings());
        }

        private static ZoneRowViewModel Row(WidgetViewModel widget, string country, string zone)
        {
            return widget.Groups.Single(g => g.Code == country).Zones.Single(z => z.Name == zone);
        }

        [Fact]
        public void Header_shows_local_time_and_offset()
        {
            var widget = Create(new FakeClock(Thursday, Zones.Helsinki));

            Assert.Equal("3:34 PM", widget.LocalTime);
            Assert.Equal("UTC+2", widget.LocalOffset);
        }

        [Fact]
        public void Row_shows_status_name_difference_and_time()
        {
            var widget = Create(new FakeClock(Thursday, Zones.Helsinki));

            var pacific = Row(widget, "US", "Pacific");

            Assert.Equal(ActivityStatus.Closed, pacific.Status);
            Assert.Equal("Closed", pacific.StatusLabel);
            Assert.Equal("Pacific", pacific.Name);
            Assert.Equal("−10h", pacific.Difference);
            Assert.Equal("5:34 AM", pacific.Time);
        }

        [Fact]
        public void Half_hour_difference_is_shown_with_minutes()
        {
            var widget = Create(new FakeClock(Thursday, Zones.Helsinki));

            Assert.Equal("+8h30", Row(widget, "AU", "Central").Difference);
            Assert.Equal("+3h30", Row(widget, "IN", "India").Difference);
        }

        [Fact]
        public void Groups_show_code_name_and_zone_count()
        {
            var widget = Create(new FakeClock(Thursday, Zones.Helsinki));

            var us = widget.Groups[0];
            var nz = widget.Groups.Last();

            Assert.Equal("US", us.Code);
            Assert.Equal("United States", us.Name);
            Assert.Equal("4 zones", us.CountText);
            Assert.Equal("1 zone", nz.CountText);
        }

        [Fact]
        public void Canada_germany_and_india_start_collapsed()
        {
            var widget = Create(new FakeClock(Thursday, Zones.Helsinki));

            var collapsed = widget.Groups.Where(g => !g.IsExpanded).Select(g => g.Code).ToArray();

            Assert.Equal(new[] { "CA", "DE", "IN" }, collapsed);
        }

        [Fact]
        public void Toggling_a_group_collapses_and_expands_it()
        {
            var widget = Create(new FakeClock(Thursday, Zones.Helsinki));
            var us = widget.Groups[0];
            var changes = new List<string?>();
            us.PropertyChanged += (s, e) => changes.Add(e.PropertyName);

            us.ToggleCommand.Execute(null);
            Assert.False(us.IsExpanded);
            us.ToggleCommand.Execute(null);
            Assert.True(us.IsExpanded);

            Assert.Equal(new[] { "IsExpanded", "IsExpanded" }, changes.ToArray());
        }

        [Fact]
        public void Footer_counts_every_shown_zone_including_collapsed_groups()
        {
            var widget = Create(new FakeClock(Thursday, Zones.Helsinki));

            // Open: London, Berlin, India. Near: US Eastern/Central/Mountain, Canada Eastern, Perth.
            // Closed: US Pacific, Canada Pacific, Adelaide, Sydney, Auckland.
            Assert.Equal(3, widget.OpenCount);
            Assert.Equal(5, widget.NearCount);
            Assert.Equal(5, widget.ClosedCount);
            Assert.Equal("9 AM–9 PM", widget.HoursText);
        }

        [Fact]
        public void Refresh_advances_times_and_statuses_and_notifies()
        {
            var clock = new FakeClock(Thursday, Zones.Helsinki);
            var widget = Create(clock);
            var eastern = Row(widget, "US", "Eastern");
            var changed = new List<string?>();
            eastern.PropertyChanged += (s, e) => changed.Add(e.PropertyName);
            Assert.Equal("8:34 AM", eastern.Time);
            Assert.Equal(ActivityStatus.Near, eastern.Status);

            clock.UtcNow = Zones.Utc(2026, 11, 26, 14, 0);
            widget.Refresh();

            Assert.Equal("4:00 PM", widget.LocalTime);
            Assert.Equal("9:00 AM", eastern.Time);
            Assert.Equal(ActivityStatus.Open, eastern.Status);
            Assert.Contains("Time", changed);
            Assert.Contains("Status", changed);
        }

        [Fact]
        public void A_time_zone_change_moves_the_header_and_every_difference()
        {
            var clock = new FakeClock(Thursday, Zones.Helsinki);
            var widget = Create(clock);
            clock.Changed += (s, e) => widget.Refresh();

            clock.SetLocalZone(Zones.London);

            Assert.Equal("1:34 PM", widget.LocalTime);
            Assert.Equal("UTC+0", widget.LocalOffset);
            Assert.Equal("−8h", Row(widget, "US", "Pacific").Difference);
            Assert.Equal("±0h", Row(widget, "GB", "London").Difference);
        }

        [Fact]
        public void Zones_unknown_to_windows_are_left_out()
        {
            var clock = new FakeClock(Thursday, Zones.Helsinki);
            var country = new Country("XX", "Test",
                new CatalogZone("Real", "London", Zones.London, true),
                new CatalogZone("Missing", "Nowhere", "No Such Standard Time", true));
            var catalog = new CountryCatalog(new[] { country }, new[] { "XX" });

            var widget = new WidgetViewModel(clock, new ZoneClock(clock), Zones.InMemorySettings(catalog));

            Assert.Equal(new[] { "Real" }, widget.Groups.Single().Zones.Select(z => z.Name).ToArray());
            Assert.Equal(1, widget.OpenCount + widget.NearCount + widget.ClosedCount);
        }

        [Theory]
        [InlineData(0, 0, "12:00 AM")]
        [InlineData(0, 4, "12:04 AM")]
        [InlineData(9, 0, "9:00 AM")]
        [InlineData(12, 0, "12:00 PM")]
        [InlineData(23, 59, "11:59 PM")]
        public void Twelve_hour_time_format(int hour, int minute, string expected)
        {
            Assert.Equal(expected, DisplayFormat.Time12(new TimeSpan(hour, minute, 0)));
        }

        [Theory]
        [InlineData(0, "UTC+0")]
        [InlineData(120, "UTC+2")]
        [InlineData(-480, "UTC−8")]
        [InlineData(330, "UTC+5:30")]
        [InlineData(-210, "UTC−3:30")]
        public void Utc_offset_format(int minutes, string expected)
        {
            Assert.Equal(expected, DisplayFormat.UtcOffset(TimeSpan.FromMinutes(minutes)));
        }
    }
}
