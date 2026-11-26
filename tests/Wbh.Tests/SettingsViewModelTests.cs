using System;
using System.Linq;
using Wbh.Core;
using Wbh.Core.ViewModels;
using Xunit;

namespace Wbh.Tests
{
    public class SettingsViewModelTests
    {
        private sealed class Rig
        {
            public Rig(string localZone = Zones.Helsinki)
            {
                Clock = new FakeClock(Zones.Thursday, localZone);
                ZoneClock = new ZoneClock(Clock);
                Settings = Zones.InMemorySettings();
                Startup = new FakeStartup();
                Widget = new WidgetViewModel(Clock, ZoneClock, Settings);
                View = new SettingsViewModel(Settings, Clock, ZoneClock, Startup);
            }

            public FakeClock Clock { get; }

            public ZoneClock ZoneClock { get; }

            public SettingsService Settings { get; }

            public FakeStartup Startup { get; }

            public WidgetViewModel Widget { get; }

            public SettingsViewModel View { get; }

            public SelectedCountryViewModel Country(string code) => View.Countries.Single(c => c.Code == code);
        }

        // ---- Navigation ---------------------------------------------------------------------

        [Fact]
        public void There_are_four_pages_and_selecting_one_shows_it()
        {
            var rig = new Rig();
            Assert.Equal(new[] { "General", "Countries & time zones", "Business hours", "Local time" }, rig.View.Navigation.Select(n => n.Title).ToArray());
            Assert.True(rig.View.IsGeneralPage);

            rig.View.SelectedNav = rig.View.Navigation[2];

            Assert.Equal("Business hours", rig.View.PageTitle);
            Assert.True(rig.View.IsBusinessHoursPage);
            Assert.False(rig.View.IsGeneralPage);
        }

        [Fact]
        public void The_local_time_link_opens_the_local_time_page()
        {
            var rig = new Rig();

            rig.View.GoToLocalTimeCommand.Execute(null);

            Assert.True(rig.View.IsLocalTimePage);
            Assert.Equal("Local time", rig.View.SelectedNav.Title);
        }

        // ---- General ------------------------------------------------------------------------

        [Fact]
        public void Theme_choice_is_saved()
        {
            var rig = new Rig();
            Assert.True(rig.View.IsThemeSystem);

            rig.View.IsThemeLight = true;

            Assert.Equal(AppSettings.ThemeLight, rig.Settings.Current.Theme);
            Assert.True(rig.View.IsThemeLight);
            Assert.False(rig.View.IsThemeSystem);
        }

        [Fact]
        public void Time_format_choice_changes_the_widget()
        {
            var rig = new Rig();

            rig.View.Is24Hour = true;

            Assert.Equal("15:34", rig.Widget.LocalTime);
            Assert.False(rig.View.Is12Hour);
            Assert.Equal("9:00", rig.View.StartText);
        }

        [Fact]
        public void Always_on_top_is_shared_with_the_widget_pin()
        {
            var rig = new Rig();

            rig.Widget.TogglePinCommand.Execute(null);
            Assert.True(rig.View.AlwaysOnTop);

            rig.View.AlwaysOnTop = false;
            Assert.False(rig.Widget.AlwaysOnTop);
        }

        [Fact]
        public void Start_with_windows_registers_and_unregisters()
        {
            var rig = new Rig();

            rig.View.StartWithWindows = true;
            Assert.True(rig.Startup.IsEnabled);

            rig.View.StartWithWindows = false;
            Assert.False(rig.Startup.IsEnabled);
        }

        [Fact]
        public void Start_with_windows_shows_the_real_registration()
        {
            var rig = new Rig();
            rig.View.StartWithWindows = true;

            // Removed outside the application.
            rig.Startup.IsEnabled = false;
            rig.View.RefreshExternalState();

            Assert.False(rig.View.StartWithWindows);
        }

        // ---- Business hours -----------------------------------------------------------------

        [Fact]
        public void Times_step_by_thirty_minutes()
        {
            var rig = new Rig();
            Assert.Equal("9:00 AM", rig.View.StartText);
            Assert.Equal("9:00 PM", rig.View.EndText);

            rig.View.EndLaterCommand.Execute(null);
            rig.View.StartEarlierCommand.Execute(null);

            Assert.Equal("9:30 PM", rig.View.EndText);
            Assert.Equal("8:30 AM", rig.View.StartText);
            Assert.Equal(21 * 60 + 30, rig.Settings.Current.BusinessHours!.EndMinutes);
        }

        [Fact]
        public void Times_wrap_around_midnight()
        {
            var rig = new Rig();
            rig.Settings.Update(s => { s.BusinessHours!.StartMinutes = 0; s.BusinessHours.EndMinutes = 23 * 60 + 30; });

            rig.View.StartEarlierCommand.Execute(null);
            rig.View.EndLaterCommand.Execute(null);

            Assert.Equal("11:30 PM", rig.View.StartText);
            Assert.Equal("12:00 AM", rig.View.EndText);
        }

        [Fact]
        public void Warning_periods_step_by_one_hour_between_zero_and_six()
        {
            var rig = new Rig();
            Assert.Equal("3 hours", rig.View.WarningBeforeText);

            for (var i = 0; i < 5; i++) rig.View.WarningBeforeMoreCommand.Execute(null);
            Assert.Equal("6 hours", rig.View.WarningBeforeText);

            for (var i = 0; i < 9; i++) rig.View.WarningAfterLessCommand.Execute(null);
            Assert.Equal("0 hours", rig.View.WarningAfterText);

            rig.View.WarningAfterMoreCommand.Execute(null);
            Assert.Equal("1 hour", rig.View.WarningAfterText);
        }

        [Fact]
        public void Days_are_listed_monday_first_and_can_be_switched()
        {
            var rig = new Rig();
            Assert.Equal(new[] { "Mon", "Tue", "Wed", "Thu", "Fri", "Sat", "Sun" }, rig.View.Days.Select(d => d.Short).ToArray());
            Assert.Equal(new[] { true, true, true, true, true, false, false }, rig.View.Days.Select(d => d.IsOn).ToArray());

            rig.View.Days[5].IsOn = true;
            rig.View.Days[0].IsOn = false;

            Assert.Equal(new[] { 2, 3, 4, 5, 6 }, rig.Settings.Current.BusinessHours!.BusinessDays);
            Assert.True(rig.View.Days[5].IsOn);
        }

        [Fact]
        public void Changing_the_start_time_changes_the_widget_while_settings_is_open()
        {
            // New York is at 8:34 AM: near hours with a 9:00 start, open once the start is 8:30.
            var rig = new Rig();
            Assert.Equal(ActivityStatus.Near, rig.Widget.Groups[0].Zones[0].Status);

            rig.View.StartEarlierCommand.Execute(null);

            Assert.Equal(ActivityStatus.Open, rig.Widget.Groups[0].Zones[0].Status);
        }

        // ---- Legend -------------------------------------------------------------------------

        private static string Bar(SettingsViewModel view)
        {
            return string.Join(" ", view.Legend.Select(s => s.Status + ":" + s.StartMinutes / 60.0 + "-" + s.EndMinutes / 60.0));
        }

        [Fact]
        public void Default_legend()
        {
            var rig = new Rig();

            Assert.Equal("Closed:0-6 Near:6-9 Open:9-21 Near:21-24", Bar(rig.View));
            Assert.Equal(24, rig.View.Legend.Sum(s => s.Hours));
            Assert.Equal("9:00 AM – 9:00 PM", rig.View.OpenRange);
            Assert.Equal("Inside business hours: 9:00 AM – 9:00 PM. A good time to reach out.", rig.View.OpenDescription);
            Assert.Equal("Approaching or just after business hours: 6:00 AM – 9:00 AM and 9:00 PM – 12:00 AM. Messages may be read, replies are less likely.", rig.View.NearDescription);
            Assert.Equal("Outside both periods (12:00 AM – 6:00 AM), and on days that aren’t business days.", rig.View.ClosedDescription);
        }

        [Fact]
        public void Legend_for_hours_crossing_midnight()
        {
            var rig = new Rig();

            rig.Settings.Update(s => { s.BusinessHours!.StartMinutes = 22 * 60; s.BusinessHours.EndMinutes = 6 * 60; });

            Assert.Equal("Open:0-6 Near:6-9 Closed:9-19 Near:19-22 Open:22-24", Bar(rig.View));
            Assert.Equal("10:00 PM – 6:00 AM", rig.View.OpenRange);
            Assert.Contains("(9:00 AM – 7:00 PM)", rig.View.ClosedDescription);
        }

        [Fact]
        public void Legend_without_warning_periods()
        {
            var rig = new Rig();

            rig.Settings.Update(s => { s.BusinessHours!.WarningBeforeMinutes = 0; s.BusinessHours.WarningAfterMinutes = 0; });

            Assert.Equal("Closed:0-9 Open:9-21 Closed:21-24", Bar(rig.View));
            Assert.StartsWith("No warning period is set.", rig.View.NearDescription);
            Assert.Contains("(9:00 PM – 9:00 AM)", rig.View.ClosedDescription);
        }

        // ---- Countries ----------------------------------------------------------------------

        [Fact]
        public void Countries_are_listed_in_widget_order_with_a_summary()
        {
            var rig = new Rig();

            Assert.Equal(new[] { "US", "CA", "GB", "DE", "IN", "AU", "NZ" }, rig.View.Countries.Select(c => c.Code).ToArray());
            Assert.StartsWith("4 of ", rig.Country("US").Summary);
            Assert.StartsWith("1 of ", rig.Country("NZ").Summary);
            Assert.Equal("New York · UTC−5", rig.Country("US").Zones[0].Detail);
        }

        [Fact]
        public void Moving_a_country_reorders_settings_and_widget()
        {
            var rig = new Rig();

            rig.Country("AU").MoveUpCommand.Execute(null);

            Assert.Equal(new[] { "US", "CA", "GB", "DE", "AU", "IN", "NZ" }, rig.View.Countries.Select(c => c.Code).ToArray());
            Assert.Equal(new[] { "US", "CA", "GB", "DE", "AU", "IN", "NZ" }, rig.Widget.Groups.Select(g => g.Code).ToArray());
        }

        [Fact]
        public void First_and_last_countries_cannot_move_past_the_ends()
        {
            var rig = new Rig();

            Assert.False(rig.Country("US").CanMoveUp);
            Assert.True(rig.Country("US").CanMoveDown);
            Assert.True(rig.Country("NZ").CanMoveUp);
            Assert.False(rig.Country("NZ").CanMoveDown);

            rig.Country("US").MoveUpCommand.Execute(null);
            Assert.Equal("US", rig.View.Countries[0].Code);
        }

        [Fact]
        public void Removing_a_country_removes_it_everywhere_and_makes_it_addable_again()
        {
            var rig = new Rig();

            rig.Country("DE").RemoveCommand.Execute(null);

            Assert.DoesNotContain(rig.View.Countries, c => c.Code == "DE");
            Assert.DoesNotContain(rig.Widget.Groups, g => g.Code == "DE");
            Assert.False(rig.View.CreateAddCountry().Rows.Single(r => r.Code == "DE").IsAdded);
        }

        [Fact]
        public void Switching_zones_on_and_off_changes_the_widget()
        {
            var rig = new Rig();

            rig.Country("US").Zones.Single(z => z.Name == "Hawaii").IsShown = true;
            rig.Country("US").Zones.Single(z => z.Name == "Mountain").IsShown = false;

            Assert.Equal(new[] { "Eastern", "Central", "Pacific", "Hawaii" }, rig.Widget.Groups[0].Zones.Select(z => z.Name).ToArray());
            Assert.StartsWith("4 of ", rig.Country("US").Summary);
        }

        [Fact]
        public void Moving_a_zone_reorders_it_in_the_widget()
        {
            var rig = new Rig();

            for (var i = 0; i < 3; i++)
            {
                rig.Country("US").Zones.Single(z => z.Name == "Pacific").MoveUpCommand.Execute(null);
            }

            Assert.Equal(new[] { "Pacific", "Eastern", "Central", "Mountain" }, rig.Widget.Groups[0].Zones.Select(z => z.Name).ToArray());
            Assert.False(rig.Country("US").Zones[0].CanMoveUp);
        }

        [Fact]
        public void An_unfolded_country_stays_unfolded_after_a_change()
        {
            var rig = new Rig();
            rig.Country("US").ToggleCommand.Execute(null);

            rig.Country("US").Zones.Single(z => z.Name == "Alaska").IsShown = true;

            Assert.True(rig.Country("US").IsOpen);
            Assert.False(rig.Country("CA").IsOpen);
        }

        // ---- Local time ---------------------------------------------------------------------

        [Fact]
        public void Local_time_page_for_a_zone_with_daylight_saving_in_winter()
        {
            var rig = new Rig();

            Assert.Equal("FLE Standard Time", rig.View.LocalZoneName);
            Assert.Equal("UTC+02:00", rig.View.LocalOffsetText);
            Assert.Equal("Thursday 3:34 PM", rig.View.LocalNowText);
            Assert.Equal("Not in effect now", rig.View.DaylightSavingText);
            Assert.Equal("FLE Standard Time · UTC+02:00", rig.View.LocalZoneSummary);
        }

        [Fact]
        public void Local_time_page_in_summer_and_for_a_zone_without_daylight_saving()
        {
            var summer = new Rig();
            summer.Clock.UtcNow = Zones.Utc(2026, 7, 1, 12, 0);
            Assert.Equal("In effect now", summer.View.DaylightSavingText);
            Assert.Equal("UTC+03:00", summer.View.LocalOffsetText);

            var india = new Rig("India Standard Time");
            Assert.Equal("Not observed in this zone", india.View.DaylightSavingText);
            Assert.Equal("UTC+05:30", india.View.LocalOffsetText);
        }

        [Fact]
        public void A_system_zone_change_shows_after_a_refresh()
        {
            var rig = new Rig();
            var notified = false;
            rig.View.PropertyChanged += (s, e) => notified = true;

            rig.Clock.SetLocalZone(Zones.London);
            rig.View.RefreshExternalState();

            Assert.True(notified);
            Assert.Equal("GMT Standard Time", rig.View.LocalZoneName);
            Assert.Equal("UTC+00:00", rig.View.LocalOffsetText);
        }
    }

    public class AddCountryViewModelTests
    {
        private static AddCountryViewModel Create(out SettingsService settings, DateTime? now = null)
        {
            var clock = new FakeClock(now ?? Zones.Thursday, Zones.Helsinki);
            settings = Zones.InMemorySettings();
            return new AddCountryViewModel(settings, clock, new ZoneClock(clock));
        }

        [Fact]
        public void Lists_every_catalog_country_alphabetically()
        {
            var dialog = Create(out _);

            Assert.Equal(CountryCatalog.BuiltIn.Countries.Count, dialog.Rows.Count);
            Assert.True(dialog.Rows.Count > 200);
            Assert.Equal(
                dialog.Rows.Select(r => r.Name).OrderBy(n => n, StringComparer.InvariantCultureIgnoreCase).ToArray(),
                dialog.Rows.Select(r => r.Name).ToArray());
        }

        [Fact]
        public void Selected_countries_are_marked_added_and_cannot_be_picked()
        {
            var dialog = Create(out _);
            var canada = dialog.Rows.Single(r => r.Code == "CA");

            canada.PickCommand.Execute(null);

            Assert.True(canada.IsAdded);
            Assert.False(canada.CanPick);
            Assert.False(canada.IsOpen);
            Assert.Null(dialog.Picked);
            Assert.Equal(7, dialog.Rows.Count(r => r.IsAdded));
        }

        [Fact]
        public void Offsets_are_computed_for_the_current_moment()
        {
            var november = Create(out _).Rows.Single(r => r.Code == "AU");
            Assert.Equal("UTC+11", november.Zones.Single(z => z.Zone.City == "Sydney").Offset);
            Assert.Equal("UTC+10", november.Zones.Single(z => z.Zone.City == "Brisbane").Offset);

            var july = Create(out _, Zones.Utc(2026, 7, 1, 12, 0)).Rows.Single(r => r.Code == "AU");
            Assert.Equal("UTC+10", july.Zones.Single(z => z.Zone.City == "Sydney").Offset);
        }

        [Fact]
        public void Summary_describes_single_and_multi_zone_countries()
        {
            var dialog = Create(out _);

            Assert.Equal("Tokyo · UTC+9", dialog.Rows.Single(r => r.Code == "JP").Summary);
            Assert.EndsWith(" time zones · UTC−5 to UTC−2", dialog.Rows.Single(r => r.Code == "BR").Summary);
            Assert.Equal("Brasília · São Paulo", dialog.Rows.Single(r => r.Code == "BR").Zones[0].Name);
        }

        [Theory]
        [InlineData("tokyo", "JP")]
        [InlineData("JAPAN", "JP")]
        [InlineData("sao paulo", "BR")]
        [InlineData("canary", "ES")]
        [InlineData("emirates", "AE")]
        public void Search_matches_name_code_zone_or_city(string query, string expectedCodes)
        {
            var dialog = Create(out _);

            dialog.Query = query;

            Assert.Equal(expectedCodes.Split(',').OrderBy(c => c).ToArray(), dialog.Rows.Select(r => r.Code).OrderBy(c => c).ToArray());
            Assert.False(dialog.IsEmpty);
        }

        [Fact]
        public void Search_with_no_match_says_so_and_clearing_it_restores_the_list()
        {
            var dialog = Create(out _);

            dialog.Query = "zzz";
            Assert.True(dialog.IsEmpty);
            Assert.Equal("No countries match “zzz”.", dialog.EmptyText);

            dialog.Query = string.Empty;
            Assert.True(dialog.Rows.Count > 200);
        }

        [Fact]
        public void Picking_a_country_preselects_its_default_zones()
        {
            var dialog = Create(out _);
            Assert.False(dialog.CanAdd);
            Assert.Equal("Select a country to choose its time zones.", dialog.SelectionText);

            var brazil = dialog.Rows.Single(r => r.Code == "BR");
            brazil.PickCommand.Execute(null);

            Assert.True(brazil.IsOpen);
            Assert.Equal(new[] { true, false, false, false }, brazil.Zones.Take(4).Select(z => z.IsChosen).ToArray());
            Assert.Equal(1, brazil.Zones.Count(z => z.IsChosen));
            Assert.StartsWith("Brazil · 1 of ", dialog.SelectionText);
            Assert.True(dialog.CanAdd);
        }

        [Fact]
        public void Only_one_country_is_picked_at_a_time()
        {
            var dialog = Create(out _);
            var brazil = dialog.Rows.Single(r => r.Code == "BR");
            var japan = dialog.Rows.Single(r => r.Code == "JP");

            brazil.PickCommand.Execute(null);
            japan.PickCommand.Execute(null);

            Assert.False(brazil.IsOpen);
            Assert.True(japan.IsOpen);
            Assert.Equal("Japan · 1 of 1 time zone selected", dialog.SelectionText);

            japan.PickCommand.Execute(null);
            Assert.Null(dialog.Picked);
            Assert.False(dialog.CanAdd);
        }

        [Fact]
        public void Adding_appends_the_country_expanded_with_the_chosen_zones()
        {
            var dialog = Create(out var settings);
            var brazil = dialog.Rows.Single(r => r.Code == "BR");
            brazil.PickCommand.Execute(null);
            brazil.Zones.Single(z => z.Zone.City == "Manaus").IsChosen = true;
            Assert.StartsWith("Brazil · 2 of ", dialog.SelectionText);

            Assert.True(dialog.Confirm());

            var added = settings.Current.Countries!.Last();
            Assert.Equal("BR", added.Code);
            Assert.False(added.Collapsed);
            Assert.Equal(CountryCatalog.BuiltIn.Find("BR")!.Zones.Count, added.Zones!.Count);
            Assert.Equal(new[] { "E. South America Standard Time", "SA Western Standard Time" }, added.Zones.Where(z => z.Shown).Select(z => z.Id).ToArray());
            Assert.Equal(8, settings.Current.Countries!.Count);
        }

        [Fact]
        public void Add_is_unavailable_with_no_zone_chosen()
        {
            var dialog = Create(out var settings);
            var japan = dialog.Rows.Single(r => r.Code == "JP");
            japan.PickCommand.Execute(null);

            japan.Zones[0].IsChosen = false;

            Assert.False(dialog.CanAdd);
            Assert.False(dialog.Confirm());
            Assert.Equal(7, settings.Current.Countries!.Count);
        }

        [Fact]
        public void Not_confirming_leaves_the_selection_unchanged()
        {
            var dialog = Create(out var settings);
            var notified = 0;
            settings.Changed += (s, e) => notified++;

            dialog.Rows.Single(r => r.Code == "FR").PickCommand.Execute(null);
            dialog.Query = "fr";

            Assert.Equal(0, notified);
            Assert.Equal(7, settings.Current.Countries!.Count);
        }

        [Fact]
        public void The_choice_survives_a_search()
        {
            var dialog = Create(out _);
            var spain = dialog.Rows.Single(r => r.Code == "ES");
            spain.PickCommand.Execute(null);
            spain.Zones[1].IsChosen = true;

            dialog.Query = "madrid";

            Assert.Same(spain, dialog.Rows.Single());
            Assert.True(dialog.Rows[0].Zones[1].IsChosen);
            Assert.True(dialog.CanAdd);
        }
    }
}
