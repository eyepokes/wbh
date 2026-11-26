using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Wbh.Core;
using Wbh.Core.ViewModels;
using Xunit;

namespace Wbh.Tests
{
    public class CountryHoursAndSizeTests
    {
        private sealed class Rig
        {
            public Rig(DateTime now)
            {
                Clock = new FakeClock(now, Zones.Helsinki);
                Settings = Zones.InMemorySettings();
                var zoneClock = new ZoneClock(Clock);
                Widget = new WidgetViewModel(Clock, zoneClock, Settings);
                View = new SettingsViewModel(Settings, Clock, zoneClock, new FakeStartup());
            }

            public FakeClock Clock { get; }

            public SettingsService Settings { get; }

            public WidgetViewModel Widget { get; }

            public SettingsViewModel View { get; }

            public ZoneRowViewModel Row(string code, string zone) => Widget.Groups.Single(g => g.Code == code).Zones.Single(z => z.Name == zone);

            public CountrySettings Stored(string code) => Settings.Current.Countries!.Single(c => c.Code == code);

            public CountryHoursViewModel Hours(string code) => View.Countries.Single(c => c.Code == code).Hours!;

            public void SetOwnHours(string code, int startHour, int endHour, params int[] days)
            {
                Settings.Update(s => s.Countries!.Single(c => c.Code == code).Hours = new CountryHoursSettings
                {
                    StartMinutes = startHour * 60,
                    EndMinutes = endHour * 60,
                    BusinessDays = days.Length == 0 ? new List<int> { 1, 2, 3, 4, 5 } : days.ToList(),
                });
            }
        }

        // Tuesday 2026-11-24 07:00 UTC: 08:00 in Berlin, 07:00 in London.
        private static readonly DateTime TuesdayMorning = Zones.Utc(2026, 11, 24, 7, 0);

        // ---- Status with a country's own hours ----------------------------------------------

        [Fact]
        public void A_country_with_earlier_hours_is_open_while_others_are_not()
        {
            var rig = new Rig(TuesdayMorning);
            Assert.Equal(ActivityStatus.Near, rig.Row("DE", "Berlin").Status);

            rig.SetOwnHours("DE", 7, 15);

            Assert.Equal(ActivityStatus.Open, rig.Row("DE", "Berlin").Status);
            Assert.Equal("Closes in 7h", rig.Row("DE", "Berlin").Note);
            Assert.Equal(ActivityStatus.Near, rig.Row("GB", "London").Status);
        }

        [Fact]
        public void A_country_can_have_different_business_days()
        {
            // Sunday 2026-11-29 08:00 UTC: 08:00 in London, 13:30 in India.
            var rig = new Rig(Zones.Utc(2026, 11, 29, 8, 0));
            Assert.Equal(ActivityStatus.Closed, rig.Row("IN", "India").Status);

            rig.SetOwnHours("IN", 9, 21, 0, 1, 2, 3, 4);

            Assert.Equal(ActivityStatus.Open, rig.Row("IN", "India").Status);
            Assert.Equal(ActivityStatus.Closed, rig.Row("GB", "London").Status);
        }

        [Fact]
        public void Warning_periods_stay_general()
        {
            // 03:30 UTC on Tuesday is 04:30 in Berlin: inside the 3 hours before a 07:00 start.
            var rig = new Rig(Zones.Utc(2026, 11, 24, 3, 30));
            rig.SetOwnHours("DE", 7, 15);
            Assert.Equal(ActivityStatus.Near, rig.Row("DE", "Berlin").Status);

            rig.Settings.Update(s => s.BusinessHours!.WarningBeforeMinutes = 60);

            Assert.Equal(ActivityStatus.Closed, rig.Row("DE", "Berlin").Status);
        }

        [Fact]
        public void A_general_change_leaves_own_hours_alone()
        {
            var rig = new Rig(TuesdayMorning);
            rig.SetOwnHours("DE", 7, 15);

            rig.Settings.Update(s => s.BusinessHours!.StartMinutes = 6 * 60);

            Assert.Equal(7 * 60, rig.Stored("DE").Hours!.StartMinutes);
            Assert.Equal(ActivityStatus.Open, rig.Row("GB", "London").Status);
            Assert.Equal("6 AM–9 PM", rig.Widget.HoursText);
        }

        [Fact]
        public void The_detail_block_shows_the_countrys_own_hours()
        {
            var rig = new Rig(TuesdayMorning);
            rig.Settings.Update(s => s.CompactMode = false);
            rig.SetOwnHours("DE", 7, 15);

            rig.Row("DE", "Berlin").SelectCommand.Execute(null);

            var detail = rig.Widget.Groups.Single(g => g.Code == "DE").Detail!;
            Assert.Equal("Business hours there: 7:00 AM – 3:00 PM", detail.There);
            Assert.Equal("Your time: 8:00 AM – 4:00 PM", detail.Here);
        }

        // ---- Editing in Settings ------------------------------------------------------------

        [Fact]
        public void Without_own_hours_the_entry_shows_the_general_ones()
        {
            var rig = new Rig(TuesdayMorning);

            var hours = rig.Hours("DE");

            Assert.False(hours.IsCustom);
            Assert.Equal("9:00 AM", hours.StartText);
            Assert.Equal("9:00 PM", hours.EndText);
            Assert.Equal(new[] { "Mon", "Tue", "Wed", "Thu", "Fri", "Sat", "Sun" }, hours.Days.Select(d => d.Short).ToArray());
            Assert.Equal("1 of 1 time zone shown", rig.View.Countries.Single(c => c.Code == "DE").Summary);
        }

        [Fact]
        public void Switching_on_starts_from_the_general_hours_and_marks_the_entry()
        {
            var rig = new Rig(TuesdayMorning);
            rig.Settings.Update(s => s.BusinessHours!.StartMinutes = 8 * 60);

            rig.Hours("DE").IsCustom = true;

            var stored = rig.Stored("DE").Hours!;
            Assert.Equal(8 * 60, stored.StartMinutes);
            Assert.Equal(21 * 60, stored.EndMinutes);
            Assert.Equal(new[] { 1, 2, 3, 4, 5 }, stored.BusinessDays);
            Assert.True(rig.Hours("DE").IsCustom);
            Assert.Equal("1 of 1 time zone shown · own hours 8:00 AM – 9:00 PM", rig.View.Countries.Single(c => c.Code == "DE").Summary);
            Assert.Null(rig.Stored("GB").Hours);
        }

        [Fact]
        public void Editing_changes_the_country_and_the_widget_follows()
        {
            var rig = new Rig(TuesdayMorning);
            rig.Hours("DE").IsCustom = true;

            for (var i = 0; i < 4; i++)
            {
                rig.Hours("DE").StartEarlierCommand.Execute(null);
            }

            rig.Hours("DE").EndLaterCommand.Execute(null);
            rig.Hours("DE").Days.Single(d => d.Day == DayOfWeek.Saturday).IsOn = true;

            Assert.Equal("7:00 AM", rig.Hours("DE").StartText);
            Assert.Equal("9:30 PM", rig.Hours("DE").EndText);
            Assert.Equal(new[] { 1, 2, 3, 4, 5, 6 }, rig.Stored("DE").Hours!.BusinessDays);
            Assert.Equal(ActivityStatus.Open, rig.Row("DE", "Berlin").Status);
            Assert.Equal("9:00 AM", rig.View.StartText);
        }

        [Fact]
        public void Editing_does_nothing_while_own_hours_are_off()
        {
            var rig = new Rig(TuesdayMorning);

            rig.Hours("DE").StartEarlierCommand.Execute(null);
            rig.Hours("DE").Days[5].IsOn = true;

            Assert.Null(rig.Stored("DE").Hours);
            Assert.Equal(9 * 60, rig.Settings.Current.BusinessHours!.StartMinutes);
        }

        [Fact]
        public void Switching_off_returns_the_country_to_the_general_hours()
        {
            var rig = new Rig(TuesdayMorning);
            rig.SetOwnHours("DE", 7, 15);
            Assert.Equal(ActivityStatus.Open, rig.Row("DE", "Berlin").Status);

            rig.Hours("DE").IsCustom = false;

            Assert.Null(rig.Stored("DE").Hours);
            Assert.Equal(ActivityStatus.Near, rig.Row("DE", "Berlin").Status);
            Assert.Equal("9:00 AM", rig.Hours("DE").StartText);
        }

        [Fact]
        public void An_unfolded_entry_stays_unfolded_while_editing()
        {
            var rig = new Rig(TuesdayMorning);
            rig.View.Countries.Single(c => c.Code == "DE").ToggleCommand.Execute(null);

            rig.Hours("DE").IsCustom = true;
            rig.Hours("DE").StartLaterCommand.Execute(null);

            Assert.True(rig.View.Countries.Single(c => c.Code == "DE").IsOpen);
        }

        // ---- Persistence --------------------------------------------------------------------

        [Fact]
        public void Own_hours_and_widget_sizes_are_saved_and_restored()
        {
            using (var folder = new TempFolder())
            {
                var service = new SettingsService(folder.SettingsFile, CountryCatalog.BuiltIn);
                service.Update(s =>
                {
                    s.Countries!.Single(c => c.Code == "DE").Hours = new CountryHoursSettings { StartMinutes = 420, EndMinutes = 900, BusinessDays = new List<int> { 1, 2, 3, 4 } };
                    s.CompactWidth = 340;
                    s.CompactHeight = 420;
                });

                var restored = new SettingsService(folder.SettingsFile, CountryCatalog.BuiltIn).Current;

                var hours = restored.Countries!.Single(c => c.Code == "DE").Hours!;
                Assert.Equal(420, hours.StartMinutes);
                Assert.Equal(900, hours.EndMinutes);
                Assert.Equal(new[] { 1, 2, 3, 4 }, hours.BusinessDays);
                Assert.Null(restored.Countries!.Single(c => c.Code == "GB").Hours);
                Assert.Equal(340, restored.CompactWidth);
                Assert.Equal(420, restored.CompactHeight);
                Assert.Null(restored.StandardWidth);
            }
        }

        [Fact]
        public void An_older_file_has_no_own_hours_or_sizes()
        {
            using (var folder = new TempFolder())
            {
                File.WriteAllText(folder.SettingsFile, @"{ ""countries"": [ { ""code"": ""DE"", ""zones"": [ { ""id"": ""W. Europe Standard Time"", ""shown"": true } ] } ] }");

                var loaded = SettingsStore.Load(folder.SettingsFile, CountryCatalog.BuiltIn, out var invalid);

                Assert.False(invalid);
                Assert.Null(loaded.Countries!.Single().Hours);
                Assert.Null(loaded.CompactWidth);
                Assert.Null(loaded.StandardHeight);
            }
        }

        [Fact]
        public void Unusable_own_hours_and_sizes_are_corrected()
        {
            using (var folder = new TempFolder())
            {
                File.WriteAllText(folder.SettingsFile, @"{
                    ""compactWidth"": 340, ""standardWidth"": 50, ""standardHeight"": 640,
                    ""countries"": [ { ""code"": ""DE"", ""zones"": [], ""hours"": { ""startMinutes"": 5000, ""endMinutes"": 900, ""businessDays"": [ 9, 2, 2 ] } } ]
                }");

                var loaded = SettingsStore.Load(folder.SettingsFile, CountryCatalog.BuiltIn, out var invalid);

                Assert.False(invalid);
                var hours = loaded.Countries!.Single().Hours!;
                Assert.Equal(540, hours.StartMinutes);
                Assert.Equal(900, hours.EndMinutes);
                Assert.Equal(new[] { 2 }, hours.BusinessDays);
                Assert.Null(loaded.CompactWidth);
                Assert.Null(loaded.StandardWidth);
                Assert.Null(loaded.StandardHeight);
            }
        }
    }
}
