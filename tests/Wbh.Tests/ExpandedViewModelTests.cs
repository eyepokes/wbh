using System;
using System.IO;
using System.Linq;
using Wbh.Core;
using Wbh.Core.ViewModels;
using Xunit;

namespace Wbh.Tests
{
    public class ExpandedViewModelTests
    {
        private sealed class Rig
        {
            public Rig(DateTime? now = null)
            {
                Clock = new FakeClock(now ?? Zones.Thursday, Zones.Helsinki);
                Settings = Zones.InMemorySettings();
                ZoneClock = new ZoneClock(Clock);
                Widget = new WidgetViewModel(Clock, ZoneClock, Settings);
                Expanded = new ExpandedViewModel(Clock, ZoneClock, Settings);
            }

            public FakeClock Clock { get; }

            public ZoneClock ZoneClock { get; }

            public SettingsService Settings { get; }

            public WidgetViewModel Widget { get; }

            public ExpandedViewModel Expanded { get; }

            public CountryGroupViewModel Group(string code) => Expanded.Groups.Single(g => g.Code == code);

            public ZoneRowViewModel Row(string code, string zone) => Group(code).Zones.Single(z => z.Name == zone);

            public string[] Listed => Expanded.Groups.Where(g => g.IsVisible).Select(g => g.Code).ToArray();
        }

        // ---- Rows ---------------------------------------------------------------------------

        [Fact]
        public void Rows_show_place_status_note_difference_time_and_day()
        {
            var rig = new Rig();

            var pacific = rig.Row("US", "Pacific");

            Assert.Equal("Pacific", pacific.Name);
            Assert.Equal("Los Angeles · UTC−8", pacific.Place);
            Assert.Equal("Closed", pacific.StatusLabel);
            Assert.Equal("Opens in 3h 26m", pacific.Note);
            Assert.Equal("−10h", pacific.Difference);
            Assert.Equal("5:34 AM", pacific.Time);
            Assert.Equal("Today", pacific.Day);
        }

        [Fact]
        public void Place_shows_half_hour_offsets()
        {
            var rig = new Rig();

            Assert.Equal("Bengaluru · UTC+5:30", rig.Row("IN", "India").Place);
            Assert.Equal("Adelaide · UTC+10:30", rig.Row("AU", "Central").Place);
        }

        [Fact]
        public void Lists_countries_and_zones_in_the_users_order()
        {
            var rig = new Rig();

            rig.Settings.Update(s => s.Countries!.Reverse());

            Assert.Equal(new[] { "NZ", "AU", "IN", "DE", "GB", "CA", "US" }, rig.Listed);
        }

        [Fact]
        public void The_widgets_status_filter_does_not_apply()
        {
            var rig = new Rig();

            rig.Widget.IsFilterOpen = true;

            Assert.Equal(3, rig.Widget.Groups.Count(g => g.IsVisible));
            Assert.Equal(7, rig.Listed.Length);
            Assert.True(rig.Row("US", "Pacific").IsVisible);
            Assert.Equal("4 zones", rig.Group("US").CountText);
        }

        // ---- Collapse -----------------------------------------------------------------------

        [Fact]
        public void Every_country_starts_expanded_whatever_the_widget_has()
        {
            var rig = new Rig();

            Assert.False(rig.Widget.Groups.Single(g => g.Code == "CA").IsExpanded);
            Assert.All(rig.Expanded.Groups, g => Assert.True(g.IsExpanded));
        }

        [Fact]
        public void Collapsing_here_is_kept_across_changes_but_not_saved_or_shared()
        {
            var rig = new Rig();

            rig.Group("US").ToggleCommand.Execute(null);
            rig.Settings.Update(s => s.Use24Hour = true);

            Assert.False(rig.Group("US").IsExpanded);
            Assert.True(rig.Widget.Groups.Single(g => g.Code == "US").IsExpanded);
            Assert.False(rig.Settings.Current.Countries!.Single(c => c.Code == "US").Collapsed);
            Assert.True(new ExpandedViewModel(rig.Clock, rig.ZoneClock, rig.Settings).Groups.Single(g => g.Code == "US").IsExpanded);
        }

        // ---- Search -------------------------------------------------------------------------

        [Fact]
        public void Search_by_city_keeps_the_whole_country()
        {
            var rig = new Rig();

            rig.Expanded.Query = "syd";

            Assert.Equal(new[] { "AU" }, rig.Listed);
            Assert.Equal(new[] { "Western", "Central", "Eastern" }, rig.Group("AU").Zones.Where(z => z.IsVisible).Select(z => z.Name).ToArray());
            Assert.Equal(string.Empty, rig.Expanded.EmptyText);
        }

        [Theory]
        [InlineData("united", "US,GB")]
        [InlineData("GB", "GB")]
        [InlineData("pacific", "US,CA")]
        [InlineData("BERLIN", "DE")]
        [InlineData("  auck ", "NZ")]
        public void Search_matches_name_code_zone_or_city(string query, string expected)
        {
            var rig = new Rig();

            rig.Expanded.Query = query;

            Assert.Equal(expected.Split(','), rig.Listed);
        }

        [Fact]
        public void Search_ignores_accents()
        {
            var rig = new Rig();
            rig.Settings.Update(s => s.Countries!.Add(CountrySettings.FromCatalog(CountryCatalog.BuiltIn.Find("BR")!, false)));

            rig.Expanded.Query = "sao paulo";

            Assert.Equal(new[] { "BR" }, rig.Listed);
        }

        [Fact]
        public void Search_looks_only_at_shown_zones()
        {
            var rig = new Rig();

            // Hawaii is in the catalog for the United States but not shown.
            rig.Expanded.Query = "hawaii";

            Assert.Empty(rig.Listed);
        }

        [Fact]
        public void No_match_says_so_and_clearing_restores_the_list()
        {
            var rig = new Rig();

            rig.Expanded.Query = "zzz";
            Assert.Empty(rig.Listed);
            Assert.Equal("No countries match “zzz”.", rig.Expanded.EmptyText);
            Assert.True(rig.Expanded.HasEmptyText);

            rig.Expanded.Query = string.Empty;
            Assert.Equal(7, rig.Listed.Length);
            Assert.False(rig.Expanded.HasEmptyText);
        }

        [Fact]
        public void Counts_ignore_the_search()
        {
            var rig = new Rig();

            rig.Expanded.Query = "london";

            Assert.Equal("3 open now", rig.Expanded.OpenCountText);
            Assert.Equal("5 near hours", rig.Expanded.NearCountText);
            Assert.Equal("5 closed", rig.Expanded.ClosedCountText);
        }

        [Fact]
        public void Search_survives_a_settings_change()
        {
            var rig = new Rig();
            rig.Expanded.Query = "syd";

            rig.Settings.Update(s => s.Use24Hour = true);

            Assert.Equal(new[] { "AU" }, rig.Listed);
        }

        // ---- Header and legend --------------------------------------------------------------

        [Fact]
        public void Header_shows_local_time_date_zone_and_counts()
        {
            var rig = new Rig();

            Assert.Equal("3:34 PM", rig.Expanded.LocalTime);
            Assert.Equal("Thursday, November 26 · FLE Standard Time · UTC+2", rig.Expanded.LocalDateLine);
            Assert.Equal("3 open now", rig.Expanded.OpenCountText);
            Assert.Equal("5 near hours", rig.Expanded.NearCountText);
            Assert.Equal("5 closed", rig.Expanded.ClosedCountText);
        }

        [Fact]
        public void Header_follows_the_clock()
        {
            var rig = new Rig();

            rig.Clock.UtcNow = Zones.Utc(2026, 11, 26, 22, 30);
            rig.Expanded.Refresh();

            Assert.Equal("12:30 AM", rig.Expanded.LocalTime);
            Assert.StartsWith("Friday, November 27", rig.Expanded.LocalDateLine);
        }

        [Fact]
        public void Default_legend()
        {
            var rig = new Rig();

            Assert.Equal("Open · 9 AM–9 PM", rig.Expanded.OpenLegend);
            Assert.Equal("Near hours · 3h before / after", rig.Expanded.NearLegend);
            Assert.Equal("Closed · weekends off", rig.Expanded.ClosedLegend);
        }

        [Fact]
        public void Legend_follows_the_settings()
        {
            var rig = new Rig();

            rig.Settings.Update(s =>
            {
                s.BusinessHours!.WarningBeforeMinutes = 120;
                s.BusinessHours.WarningAfterMinutes = 60;
                s.BusinessHours.BusinessDays!.Add(6);
                s.BusinessHours.StartMinutes = 8 * 60;
                s.Use24Hour = true;
            });

            Assert.Equal("Open · 8:00–21:00", rig.Expanded.OpenLegend);
            Assert.Equal("Near hours · 2h before · 1h after", rig.Expanded.NearLegend);
            Assert.Equal("Closed · Sun off", rig.Expanded.ClosedLegend);
        }

        [Theory]
        [InlineData(new[] { 0, 1, 2, 3, 4, 5, 6 }, "Closed · no days off")]
        [InlineData(new[] { 2, 3, 4 }, "Closed · Mon, Fri, Sat, Sun off")]
        public void Closed_legend_names_the_days_off(int[] businessDays, string expected)
        {
            var rig = new Rig();

            rig.Settings.Update(s => s.BusinessHours!.BusinessDays = businessDays.ToList());

            Assert.Equal(expected, rig.Expanded.ClosedLegend);
        }

        // ---- Selection ----------------------------------------------------------------------

        [Fact]
        public void Selecting_a_zone_shows_its_detail_without_touching_the_widget()
        {
            var rig = new Rig();
            rig.Settings.Update(s => s.CompactMode = false);

            rig.Row("US", "Pacific").SelectCommand.Execute(null);

            var detail = rig.Group("US").Detail!;
            Assert.Equal("United States · Pacific (UTC−8)", detail.Title);
            Assert.Equal("Business hours there: 9:00 AM – 9:00 PM", detail.There);
            Assert.Equal("Your time: 7:00 PM – 7:00 AM", detail.Here);
            Assert.DoesNotContain(rig.Widget.Groups.SelectMany(g => g.Zones), z => z.IsSelected);
        }

        [Fact]
        public void Selection_works_while_the_widget_is_compact_and_can_be_cleared()
        {
            var rig = new Rig();
            Assert.True(rig.Widget.IsCompact);
            var london = rig.Row("GB", "London");

            london.SelectCommand.Execute(null);
            Assert.True(london.IsSelected);

            london.SelectCommand.Execute(null);
            Assert.False(london.IsSelected);
            Assert.Null(rig.Group("GB").Detail);
        }

        // ---- Changes made elsewhere ---------------------------------------------------------

        [Fact]
        public void A_country_added_through_the_dialog_appears_in_both_lists()
        {
            var rig = new Rig();
            var dialog = new AddCountryViewModel(rig.Settings, rig.Clock, rig.ZoneClock);
            dialog.Rows.Single(r => r.Code == "JP").PickCommand.Execute(null);

            Assert.True(dialog.Confirm());

            Assert.Contains("JP", rig.Listed);
            Assert.Contains(rig.Widget.Groups, g => g.Code == "JP");
        }

        [Fact]
        public void After_detaching_it_no_longer_follows_the_settings()
        {
            var rig = new Rig();

            rig.Expanded.Detach();
            rig.Settings.Update(s => s.Countries!.Clear());

            Assert.Equal(7, rig.Expanded.Groups.Count);
            Assert.Empty(rig.Widget.Groups);
        }

        // ---- Remembered bounds --------------------------------------------------------------

        [Fact]
        public void Expanded_view_bounds_are_saved_and_restored()
        {
            using (var folder = new TempFolder())
            {
                var service = new SettingsService(folder.SettingsFile, CountryCatalog.BuiltIn);
                service.Update(s => { s.ExpandedLeft = 120; s.ExpandedTop = -30; s.ExpandedWidth = 600; s.ExpandedHeight = 500; }, notify: false);

                var restored = new SettingsService(folder.SettingsFile, CountryCatalog.BuiltIn).Current;

                Assert.Equal(120, restored.ExpandedLeft);
                Assert.Equal(-30, restored.ExpandedTop);
                Assert.Equal(600, restored.ExpandedWidth);
                Assert.Equal(500, restored.ExpandedHeight);
            }
        }

        [Fact]
        public void An_older_file_has_no_expanded_view_bounds()
        {
            using (var folder = new TempFolder())
            {
                File.WriteAllText(folder.SettingsFile, @"{ ""theme"": ""dark"" }");

                var loaded = SettingsStore.Load(folder.SettingsFile, CountryCatalog.BuiltIn, out _);

                Assert.Null(loaded.ExpandedWidth);
                Assert.Null(loaded.ExpandedLeft);
            }
        }

        [Theory]
        [InlineData(@"{ ""expandedLeft"": 10, ""expandedTop"": 10, ""expandedWidth"": 5, ""expandedHeight"": 500 }")]
        [InlineData(@"{ ""expandedLeft"": 10, ""expandedTop"": 10, ""expandedWidth"": 600 }")]
        [InlineData(@"{ ""expandedLeft"": 10, ""expandedTop"": 10, ""expandedWidth"": 600, ""expandedHeight"": 99999 }")]
        public void Unusable_expanded_view_bounds_are_dropped_together(string json)
        {
            using (var folder = new TempFolder())
            {
                File.WriteAllText(folder.SettingsFile, json);

                var loaded = SettingsStore.Load(folder.SettingsFile, CountryCatalog.BuiltIn, out var invalid);

                Assert.False(invalid);
                Assert.Null(loaded.ExpandedLeft);
                Assert.Null(loaded.ExpandedTop);
                Assert.Null(loaded.ExpandedWidth);
                Assert.Null(loaded.ExpandedHeight);
            }
        }
    }
}
