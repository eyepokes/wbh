using System;
using System.IO;
using System.Linq;
using Wbh.Core;
using Wbh.Core.ViewModels;
using Xunit;

namespace Wbh.Tests
{
    public class StatusNoteTests
    {
        private static readonly DayOfWeek[] Weekdays =
        {
            DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday, DayOfWeek.Thursday, DayOfWeek.Friday,
        };

        /// <summary>The status and its note for a wall-clock time in the week of Monday 2026-11-23, in a zone without daylight saving.</summary>
        private static string Note(DayOfWeek day, int hour, int minute, out StatusResult result, BusinessHoursConfig? config = null)
        {
            var date = new DateTime(2026, 11, 22).AddDays((int)day);
            var instant = new DateTime(date.Year, date.Month, date.Day, hour, minute, 0, DateTimeKind.Utc);
            result = ActivityStatusCalculator.Evaluate(instant, TimeZoneInfo.Utc, config ?? BusinessHoursConfig.Default);
            return DisplayFormat.StatusNote(result, instant);
        }

        [Fact]
        public void Open_zone_says_when_it_closes()
        {
            Assert.Equal("Closes in 2h 26m", Note(DayOfWeek.Thursday, 18, 34, out _));
            Assert.Equal("Closes in 12h", Note(DayOfWeek.Thursday, 9, 0, out _));
        }

        [Fact]
        public void Zone_about_to_open_says_when()
        {
            Assert.Equal("Opens in 45m", Note(DayOfWeek.Monday, 8, 15, out _));
            Assert.Equal("Opens in 2h 30m", Note(DayOfWeek.Monday, 6, 30, out _));
        }

        [Fact]
        public void Just_closed_zone_says_how_long_ago()
        {
            var note = Note(DayOfWeek.Monday, 22, 10, out var result);

            Assert.Equal(StatusReason.JustClosed, result.Reason);
            Assert.Equal(new TimeSpan(1, 10, 0), result.SinceClosed);
            Assert.Equal("Closed 1h 10m ago", note);
        }

        [Fact]
        public void Time_since_closing_is_reported_only_when_just_closed()
        {
            Note(DayOfWeek.Wednesday, 12, 0, out var open);
            Note(DayOfWeek.Wednesday, 7, 0, out var opensSoon);
            Note(DayOfWeek.Wednesday, 3, 0, out var closed);
            Note(DayOfWeek.Saturday, 12, 0, out var weekend);

            Assert.Null(open.SinceClosed);
            Assert.Null(opensSoon.SinceClosed);
            Assert.Null(closed.SinceClosed);
            Assert.Null(weekend.SinceClosed);
        }

        [Fact]
        public void Closed_zone_opening_within_twelve_hours_gives_the_time()
        {
            Assert.Equal("Opens in 8h 30m", Note(DayOfWeek.Tuesday, 0, 30, out _));
        }

        [Fact]
        public void Closed_zone_opening_the_next_day_says_tomorrow()
        {
            Assert.Equal("Opens tomorrow", Note(DayOfWeek.Sunday, 12, 0, out _));
        }

        [Fact]
        public void Closed_zone_opening_after_a_weekend_names_the_day()
        {
            Assert.Equal("Opens Mon", Note(DayOfWeek.Saturday, 10, 0, out _));
        }

        [Fact]
        public void No_business_days_is_said_plainly()
        {
            var never = new BusinessHoursConfig(TimeSpan.FromHours(9), TimeSpan.FromHours(21), new DayOfWeek[0], TimeSpan.FromHours(3), TimeSpan.FromHours(3));

            Assert.Equal("No business days", Note(DayOfWeek.Wednesday, 12, 0, out _, never));
        }

        [Theory]
        [InlineData(0, "0m")]
        [InlineData(45, "45m")]
        [InlineData(60, "1h")]
        [InlineData(146, "2h 26m")]
        [InlineData(2820, "47h")]
        public void Durations_are_given_in_hours_and_minutes(int minutes, string expected)
        {
            Assert.Equal(expected, DisplayFormat.Duration(TimeSpan.FromMinutes(minutes)));
        }

        [Fact]
        public void A_duration_just_short_of_a_minute_boundary_rounds_to_it()
        {
            // Refreshes run a few milliseconds after the minute, so 2h 25m 59.95s must read 2h 26m.
            Assert.Equal("2h 26m", DisplayFormat.Duration(TimeSpan.FromMinutes(146) - TimeSpan.FromMilliseconds(50)));
        }
    }

    public class FilterAndLayoutTests
    {
        private sealed class Rig
        {
            public Rig(DateTime? now = null)
            {
                Clock = new FakeClock(now ?? Zones.Thursday, Zones.Helsinki);
                Settings = Zones.InMemorySettings();
                var zoneClock = new ZoneClock(Clock);
                Widget = new WidgetViewModel(Clock, zoneClock, Settings);
                View = new SettingsViewModel(Settings, Clock, zoneClock, new FakeStartup());
            }

            public FakeClock Clock { get; }

            public SettingsService Settings { get; }

            public WidgetViewModel Widget { get; }

            public SettingsViewModel View { get; }

            public CountryGroupViewModel Group(string code) => Widget.Groups.Single(g => g.Code == code);

            public ZoneRowViewModel Row(string code, string zone) => Group(code).Zones.Single(z => z.Name == zone);

            public string[] VisibleGroups => Widget.Groups.Where(g => g.IsVisible).Select(g => g.Code).ToArray();

            public string[] VisibleRows(string code) => Group(code).Zones.Where(z => z.IsVisible).Select(z => z.Name).ToArray();

            public void Standard() => Settings.Update(s => s.CompactMode = false);
        }

        // ---- Settings -----------------------------------------------------------------------

        [Fact]
        public void Defaults_are_compact_mode_and_all_zones()
        {
            var settings = AppSettings.CreateDefault(CountryCatalog.BuiltIn);

            Assert.True(settings.CompactMode);
            Assert.Equal(AppSettings.FilterAll, settings.StatusFilter);
        }

        [Fact]
        public void Layout_and_filter_are_saved_and_restored()
        {
            using (var folder = new TempFolder())
            {
                var service = new SettingsService(folder.SettingsFile, CountryCatalog.BuiltIn);
                service.Update(s => { s.CompactMode = false; s.StatusFilter = AppSettings.FilterOpenAndNear; });

                var restored = new SettingsService(folder.SettingsFile, CountryCatalog.BuiltIn).Current;

                Assert.False(restored.CompactMode);
                Assert.Equal(AppSettings.FilterOpenAndNear, restored.StatusFilter);
            }
        }

        [Fact]
        public void A_file_from_an_earlier_version_gets_the_defaults()
        {
            using (var folder = new TempFolder())
            {
                File.WriteAllText(folder.SettingsFile, @"{ ""theme"": ""dark"", ""use24Hour"": true }");

                var loaded = SettingsStore.Load(folder.SettingsFile, CountryCatalog.BuiltIn, out var invalid);

                Assert.False(invalid);
                Assert.True(loaded.CompactMode);
                Assert.Equal(AppSettings.FilterAll, loaded.StatusFilter);
                Assert.True(loaded.Use24Hour);
            }
        }

        [Fact]
        public void An_unknown_filter_value_falls_back_to_all()
        {
            using (var folder = new TempFolder())
            {
                File.WriteAllText(folder.SettingsFile, @"{ ""statusFilter"": ""purple"" }");

                Assert.Equal(AppSettings.FilterAll, SettingsStore.Load(folder.SettingsFile, CountryCatalog.BuiltIn, out _).StatusFilter);
            }
        }

        // ---- Filter -------------------------------------------------------------------------

        [Fact]
        public void With_no_filter_everything_is_listed()
        {
            var rig = new Rig();

            Assert.True(rig.Widget.IsFilterAll);
            Assert.Equal(7, rig.VisibleGroups.Length);
            Assert.Equal(string.Empty, rig.Widget.EmptyText);
            Assert.False(rig.Widget.HasEmptyText);
        }

        [Fact]
        public void Open_only_lists_open_zones_and_counts_them()
        {
            // 15:34 UTC on a Thursday: US Eastern and Central are open, Mountain and Pacific near hours.
            var rig = new Rig(Zones.Utc(2026, 11, 26, 15, 34));

            rig.Widget.IsFilterOpen = true;

            Assert.Equal(new[] { "Eastern", "Central" }, rig.VisibleRows("US"));
            Assert.Equal("2 zones", rig.Group("US").CountText);
            Assert.True(rig.Widget.IsFilterOpen);
            Assert.False(rig.Widget.IsFilterAll);
        }

        [Fact]
        public void A_country_with_nothing_to_list_is_hidden()
        {
            var rig = new Rig();

            rig.Widget.IsFilterOpen = true;

            // At 13:34 UTC only London, Berlin and India are open.
            Assert.Equal(new[] { "GB", "DE", "IN" }, rig.VisibleGroups);
            Assert.False(rig.Group("AU").IsVisible);
        }

        [Fact]
        public void Open_and_near_hides_only_closed_zones()
        {
            var rig = new Rig();

            rig.Widget.IsFilterOpenAndNear = true;

            Assert.Equal(new[] { "Eastern", "Central", "Mountain" }, rig.VisibleRows("US"));
            Assert.Equal(new[] { "Western" }, rig.VisibleRows("AU"));
            Assert.Equal(new[] { "US", "CA", "GB", "DE", "IN", "AU" }, rig.VisibleGroups);
        }

        [Fact]
        public void A_zone_appears_when_it_opens()
        {
            var rig = new Rig();
            rig.Widget.IsFilterOpen = true;
            Assert.False(rig.Group("US").IsVisible);

            rig.Clock.UtcNow = Zones.Utc(2026, 11, 26, 14, 0);
            rig.Widget.Refresh();

            Assert.True(rig.Group("US").IsVisible);
            Assert.Equal(new[] { "Eastern" }, rig.VisibleRows("US"));
            Assert.Equal("1 zone", rig.Group("US").CountText);
        }

        [Fact]
        public void Footer_counts_ignore_the_filter()
        {
            var rig = new Rig();

            rig.Widget.IsFilterOpen = true;

            Assert.Equal(3, rig.Widget.OpenCount);
            Assert.Equal(5, rig.Widget.NearCount);
            Assert.Equal(5, rig.Widget.ClosedCount);
            Assert.Equal("3 open, 5 near hours, 5 closed", rig.Widget.Summary);
        }

        [Fact]
        public void An_empty_list_says_why()
        {
            // Saturday noon UTC: a weekend everywhere.
            var rig = new Rig(Zones.Utc(2026, 11, 28, 12, 0));

            rig.Widget.IsFilterOpen = true;
            Assert.Equal("No zones are open right now.", rig.Widget.EmptyText);
            Assert.True(rig.Widget.HasEmptyText);

            rig.Widget.IsFilterOpenAndNear = true;
            Assert.Equal("No zones are open or near business hours right now.", rig.Widget.EmptyText);

            rig.Widget.IsFilterAll = true;
            Assert.Equal(string.Empty, rig.Widget.EmptyText);
        }

        [Fact]
        public void No_countries_selected_says_so()
        {
            var rig = new Rig();

            rig.Settings.Update(s => s.Countries!.Clear());

            Assert.Equal("No countries selected. Add some in Settings.", rig.Widget.EmptyText);
        }

        [Fact]
        public void Filter_choice_is_shared_between_settings_and_widget()
        {
            var rig = new Rig();

            rig.View.IsFilterOpen = true;
            Assert.True(rig.Widget.IsFilterOpen);
            Assert.Equal(AppSettings.FilterOpen, rig.Settings.Current.StatusFilter);

            rig.Widget.IsFilterAll = true;
            Assert.True(rig.View.IsFilterAll);
            Assert.False(rig.View.IsFilterOpen);
        }

        [Fact]
        public void A_filter_change_keeps_collapsed_groups_collapsed()
        {
            var rig = new Rig();

            rig.Widget.IsFilterOpenAndNear = true;

            Assert.False(rig.Group("CA").IsExpanded);
            Assert.True(rig.Group("US").IsExpanded);
        }

        // ---- Standard layout ----------------------------------------------------------------

        [Fact]
        public void Compact_mode_switch_changes_the_layout()
        {
            var rig = new Rig();
            Assert.True(rig.Widget.IsCompact);
            Assert.True(rig.View.CompactMode);

            rig.View.CompactMode = false;

            Assert.False(rig.Widget.IsCompact);
            Assert.False(rig.Settings.Current.CompactMode);
        }

        [Fact]
        public void Rows_carry_the_status_change_line()
        {
            var rig = new Rig();

            Assert.Equal("Opens in 26m", rig.Row("US", "Eastern").Note);
            Assert.Equal("Opens in 3h 26m", rig.Row("US", "Pacific").Note);
            Assert.Equal("Closes in 7h 26m", rig.Row("GB", "London").Note);
            Assert.Equal("Closed 34m ago", rig.Row("AU", "Western").Note);
            Assert.Equal("Opens in 6h 26m", rig.Row("NZ", "Auckland").Note);
        }

        [Fact]
        public void Rows_carry_the_day_relative_to_the_user()
        {
            var rig = new Rig();

            Assert.Equal("Today", rig.Row("US", "Pacific").Day);
            Assert.Equal("Today", rig.Row("AU", "Western").Day);
            Assert.Equal("Tomorrow", rig.Row("AU", "Eastern").Day);
            Assert.Equal("Tomorrow", rig.Row("NZ", "Auckland").Day);
        }

        [Fact]
        public void A_zone_behind_the_user_can_be_on_yesterday()
        {
            // 01:30 in Helsinki on Friday is still Thursday in Los Angeles.
            var rig = new Rig(Zones.Utc(2026, 11, 26, 23, 30));

            Assert.Equal("Yesterday", rig.Row("US", "Pacific").Day);
        }

        // ---- Selection and detail -----------------------------------------------------------

        [Fact]
        public void Selecting_a_zone_shows_its_hours_there_and_in_local_time()
        {
            var rig = new Rig();
            rig.Standard();

            rig.Row("US", "Pacific").SelectCommand.Execute(null);

            var detail = rig.Group("US").Detail!;
            Assert.True(rig.Row("US", "Pacific").IsSelected);
            Assert.True(rig.Group("US").HasDetail);
            Assert.Equal("United States · Pacific (UTC−8)", detail.Title);
            Assert.Equal("Business hours there: 9:00 AM – 9:00 PM", detail.There);
            Assert.Equal("Your time: 7:00 PM – 7:00 AM", detail.Here);
        }

        [Fact]
        public void Detail_for_a_half_hour_zone_ahead_of_the_user()
        {
            var rig = new Rig();
            rig.Standard();

            rig.Row("IN", "India").SelectCommand.Execute(null);

            Assert.Equal("India · India (UTC+5:30)", rig.Group("IN").Detail!.Title);
            Assert.Equal("Your time: 5:30 AM – 5:30 PM", rig.Group("IN").Detail!.Here);
        }

        [Fact]
        public void Selecting_the_same_zone_again_clears_it()
        {
            var rig = new Rig();
            rig.Standard();
            var pacific = rig.Row("US", "Pacific");

            pacific.SelectCommand.Execute(null);
            pacific.SelectCommand.Execute(null);

            Assert.False(pacific.IsSelected);
            Assert.Null(rig.Group("US").Detail);
            Assert.False(rig.Group("US").HasDetail);
        }

        [Fact]
        public void Only_one_zone_is_selected_at_a_time()
        {
            var rig = new Rig();
            rig.Standard();

            rig.Row("US", "Pacific").SelectCommand.Execute(null);
            rig.Row("GB", "London").SelectCommand.Execute(null);

            Assert.False(rig.Row("US", "Pacific").IsSelected);
            Assert.Null(rig.Group("US").Detail);
            Assert.True(rig.Row("GB", "London").IsSelected);
            Assert.Equal(1, rig.Widget.Groups.SelectMany(g => g.Zones).Count(z => z.IsSelected));
        }

        [Fact]
        public void Selection_is_ignored_in_the_compact_layout()
        {
            var rig = new Rig();

            rig.Row("US", "Pacific").SelectCommand.Execute(null);

            Assert.False(rig.Row("US", "Pacific").IsSelected);
            Assert.Null(rig.Group("US").Detail);
        }

        [Fact]
        public void Selection_survives_a_settings_change_and_follows_the_time_format()
        {
            var rig = new Rig();
            rig.Standard();
            rig.Row("US", "Pacific").SelectCommand.Execute(null);

            rig.Settings.Update(s => s.Use24Hour = true);

            Assert.True(rig.Row("US", "Pacific").IsSelected);
            Assert.Equal("Your time: 19:00 – 7:00", rig.Group("US").Detail!.Here);
        }

        [Fact]
        public void Selection_is_dropped_when_switching_back_to_compact()
        {
            var rig = new Rig();
            rig.Standard();
            rig.Row("US", "Pacific").SelectCommand.Execute(null);

            rig.Settings.Update(s => s.CompactMode = true);

            Assert.DoesNotContain(rig.Widget.Groups.SelectMany(g => g.Zones), z => z.IsSelected);
            Assert.Null(rig.Group("US").Detail);
        }

        [Fact]
        public void Detail_follows_business_hours_changes()
        {
            var rig = new Rig();
            rig.Standard();
            rig.Row("GB", "London").SelectCommand.Execute(null);
            Assert.Equal("Your time: 11:00 AM – 11:00 PM", rig.Group("GB").Detail!.Here);

            rig.View.StartLaterCommand.Execute(null);

            Assert.Equal("Business hours there: 9:30 AM – 9:00 PM", rig.Group("GB").Detail!.There);
            Assert.Equal("Your time: 11:30 AM – 11:00 PM", rig.Group("GB").Detail!.Here);
        }
    }
}
