using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Wbh.Core;
using Wbh.Core.ViewModels;
using Xunit;

namespace Wbh.Tests
{
    public class SettingsTests
    {
        private static readonly CountryCatalog Catalog = CountryCatalog.BuiltIn;

        private static string[] Codes(AppSettings settings) => settings.Countries!.Select(c => c.Code!).ToArray();

        private static CountrySettings Country(AppSettings settings, string code) => settings.Countries!.Single(c => c.Code == code);

        [Fact]
        public void Defaults_match_the_first_run_state()
        {
            var settings = AppSettings.CreateDefault(Catalog);

            Assert.Equal(new[] { "US", "CA", "GB", "DE", "IN", "AU", "NZ" }, Codes(settings));
            Assert.Equal(new[] { "CA", "DE", "IN" }, settings.Countries!.Where(c => c.Collapsed).Select(c => c.Code).ToArray());
            Assert.Equal(Catalog.Find("US")!.Zones.Count, Country(settings, "US").Zones!.Count);
            Assert.Equal(4, Country(settings, "US").Zones!.Count(z => z.Shown));
            Assert.Equal(540, settings.BusinessHours!.StartMinutes);
            Assert.Equal(1260, settings.BusinessHours.EndMinutes);
            Assert.Equal(new[] { 1, 2, 3, 4, 5 }, settings.BusinessHours.BusinessDays);
            Assert.Equal(180, settings.BusinessHours.WarningBeforeMinutes);
            Assert.Equal(180, settings.BusinessHours.WarningAfterMinutes);
            Assert.Equal(AppSettings.ThemeSystem, settings.Theme);
            Assert.False(settings.Use24Hour);
            Assert.False(settings.AlwaysOnTop);
            Assert.Null(settings.WindowLeft);
        }

        [Fact]
        public void Save_and_load_restore_every_preference()
        {
            using (var folder = new TempFolder())
            {
                var saved = AppSettings.CreateDefault(Catalog);
                saved.BusinessHours!.StartMinutes = 8 * 60;
                saved.BusinessHours.EndMinutes = 18 * 60;
                saved.BusinessHours.BusinessDays = new List<int> { 1, 2, 3, 4, 5, 6 };
                saved.BusinessHours.WarningBeforeMinutes = 120;
                saved.BusinessHours.WarningAfterMinutes = 0;
                saved.Countries!.RemoveAll(c => c.Code == "DE");
                saved.Countries.Reverse();
                Country(saved, "AU").Collapsed = true;
                var us = Country(saved, "US");
                us.Zones!.Reverse();
                us.Zones.Single(z => z.Id == "Hawaiian Standard Time").Shown = true;
                saved.Theme = AppSettings.ThemeLight;
                saved.Use24Hour = true;
                saved.AlwaysOnTop = true;
                saved.WindowLeft = 1234.5;
                saved.WindowTop = -20;

                SettingsStore.Save(folder.SettingsFile, saved);
                var loaded = SettingsStore.Load(folder.SettingsFile, Catalog, out var invalid);

                Assert.False(invalid);
                Assert.Equal(480, loaded.BusinessHours!.StartMinutes);
                Assert.Equal(1080, loaded.BusinessHours.EndMinutes);
                Assert.Equal(new[] { 1, 2, 3, 4, 5, 6 }, loaded.BusinessHours.BusinessDays);
                Assert.Equal(120, loaded.BusinessHours.WarningBeforeMinutes);
                Assert.Equal(0, loaded.BusinessHours.WarningAfterMinutes);
                Assert.Equal(new[] { "NZ", "AU", "IN", "GB", "CA", "US" }, Codes(loaded));
                Assert.True(Country(loaded, "AU").Collapsed);
                Assert.Equal(us.Zones.Select(z => z.Id).ToArray(), Country(loaded, "US").Zones!.Select(z => z.Id).ToArray());
                Assert.True(Country(loaded, "US").Zones!.Single(z => z.Id == "Hawaiian Standard Time").Shown);
                Assert.Equal(AppSettings.ThemeLight, loaded.Theme);
                Assert.True(loaded.Use24Hour);
                Assert.True(loaded.AlwaysOnTop);
                Assert.Equal(1234.5, loaded.WindowLeft);
                Assert.Equal(-20, loaded.WindowTop);
            }
        }

        [Fact]
        public void Saved_file_is_readable_json_in_the_expected_place()
        {
            using (var folder = new TempFolder())
            {
                SettingsStore.Save(folder.SettingsFile, AppSettings.CreateDefault(Catalog));

                var text = File.ReadAllText(folder.SettingsFile);
                Assert.Contains("\"businessHours\"", text);
                Assert.Contains("\"startMinutes\": 540", text.Replace("\":", "\": ").Replace("  ", " "));
                Assert.False(File.Exists(folder.SettingsFile + ".tmp"));
            }
        }

        [Fact]
        public void Missing_file_gives_defaults_without_error()
        {
            using (var folder = new TempFolder())
            {
                var loaded = SettingsStore.Load(folder.SettingsFile, Catalog, out var invalid);

                Assert.False(invalid);
                Assert.Equal(7, loaded.Countries!.Count);
            }
        }

        [Theory]
        [InlineData("this is not json")]
        [InlineData("{ \"countries\": [ { \"code\": ")]
        [InlineData("")]
        public void Unreadable_file_gives_defaults_and_is_kept_under_another_name(string content)
        {
            using (var folder = new TempFolder())
            {
                File.WriteAllText(folder.SettingsFile, content);

                var loaded = SettingsStore.Load(folder.SettingsFile, Catalog, out var invalid);

                Assert.True(invalid);
                Assert.Equal(7, loaded.Countries!.Count);
                Assert.Equal(540, loaded.BusinessHours!.StartMinutes);
                Assert.False(File.Exists(folder.SettingsFile));
                Assert.Equal(content, File.ReadAllText(SettingsStore.InvalidFilePath(folder.SettingsFile)));
            }
        }

        [Fact]
        public void Unknown_countries_and_zones_are_dropped_and_the_rest_keep_their_order()
        {
            using (var folder = new TempFolder())
            {
                File.WriteAllText(folder.SettingsFile, @"{
                    ""countries"": [
                        { ""code"": ""NZ"", ""zones"": [ { ""id"": ""New Zealand Standard Time"", ""shown"": true } ] },
                        { ""code"": ""QQ"", ""zones"": [ { ""id"": ""Nowhere Standard Time"", ""shown"": true } ] },
                        { ""code"": ""GB"", ""zones"": [ { ""id"": ""Nowhere Standard Time"", ""shown"": true }, { ""id"": ""GMT Standard Time"", ""shown"": true } ] },
                        { ""code"": ""NZ"", ""zones"": [] }
                    ]
                }");

                var loaded = SettingsStore.Load(folder.SettingsFile, Catalog, out var invalid);

                Assert.False(invalid);
                Assert.Equal(new[] { "NZ", "GB" }, Codes(loaded));
                Assert.Equal(new[] { "GMT Standard Time" }, Country(loaded, "GB").Zones!.Select(z => z.Id).ToArray());
            }
        }

        [Fact]
        public void Catalog_zones_missing_from_a_stored_country_are_added_hidden()
        {
            using (var folder = new TempFolder())
            {
                File.WriteAllText(folder.SettingsFile, @"{ ""countries"": [ { ""code"": ""AU"", ""zones"": [ { ""id"": ""AUS Eastern Standard Time"", ""shown"": true } ] } ] }");

                var loaded = SettingsStore.Load(folder.SettingsFile, Catalog, out _);

                var zones = Country(loaded, "AU").Zones!;
                Assert.Equal(Catalog.Find("AU")!.Zones.Count, zones.Count);
                Assert.Equal("AUS Eastern Standard Time", zones[0].Id);
                Assert.Equal(1, zones.Count(z => z.Shown));
            }
        }

        [Fact]
        public void Out_of_range_and_missing_values_fall_back_to_defaults()
        {
            using (var folder = new TempFolder())
            {
                File.WriteAllText(folder.SettingsFile, @"{
                    ""businessHours"": { ""startMinutes"": 1500, ""endMinutes"": 1020, ""warningBeforeMinutes"": -5, ""businessDays"": [ 1, 9, 1, 0 ] },
                    ""theme"": ""purple""
                }");

                var loaded = SettingsStore.Load(folder.SettingsFile, Catalog, out var invalid);

                Assert.False(invalid);
                Assert.Equal(540, loaded.BusinessHours!.StartMinutes);
                Assert.Equal(1020, loaded.BusinessHours.EndMinutes);
                Assert.Equal(180, loaded.BusinessHours.WarningBeforeMinutes);
                Assert.Equal(180, loaded.BusinessHours.WarningAfterMinutes);
                Assert.Equal(new[] { 0, 1 }, loaded.BusinessHours.BusinessDays);
                Assert.Equal(AppSettings.ThemeSystem, loaded.Theme);
                Assert.Equal(7, loaded.Countries!.Count);
            }
        }

        [Fact]
        public void An_empty_country_list_is_kept_empty()
        {
            using (var folder = new TempFolder())
            {
                File.WriteAllText(folder.SettingsFile, @"{ ""countries"": [] }");

                Assert.Empty(SettingsStore.Load(folder.SettingsFile, Catalog, out _).Countries!);
            }
        }

        [Fact]
        public void Service_update_saves_at_once_and_notifies()
        {
            using (var folder = new TempFolder())
            {
                var service = new SettingsService(folder.SettingsFile, Catalog);
                var notified = 0;
                service.Changed += (s, e) => notified++;

                service.Update(s => s.BusinessHours!.WarningBeforeMinutes = 120);

                Assert.Equal(1, notified);
                Assert.Null(service.LastSaveError);
                var reloaded = new SettingsService(folder.SettingsFile, Catalog);
                Assert.Equal(120, reloaded.Current.BusinessHours!.WarningBeforeMinutes);
            }
        }

        [Fact]
        public void Quiet_update_saves_without_notifying()
        {
            using (var folder = new TempFolder())
            {
                var service = new SettingsService(folder.SettingsFile, Catalog);
                var notified = 0;
                service.Changed += (s, e) => notified++;

                service.Update(s => { s.WindowLeft = 10; s.WindowTop = 20; }, notify: false);

                Assert.Equal(0, notified);
                Assert.Equal(10, new SettingsService(folder.SettingsFile, Catalog).Current.WindowLeft);
            }
        }

        [Fact]
        public void A_failed_save_keeps_the_change_in_effect_and_does_not_throw()
        {
            using (var folder = new TempFolder())
            {
                // A file where the settings folder should be makes the folder impossible to create.
                var blocker = Path.Combine(folder.Path, "blocker");
                File.WriteAllText(blocker, "x");
                var service = new SettingsService(Path.Combine(blocker, "settings.json"), Catalog);

                service.Update(s => s.Use24Hour = true);

                Assert.True(service.Current.Use24Hour);
                Assert.NotNull(service.LastSaveError);
            }
        }

        [Fact]
        public void Service_reports_an_invalid_file()
        {
            using (var folder = new TempFolder())
            {
                File.WriteAllText(folder.SettingsFile, "{{{");

                Assert.True(new SettingsService(folder.SettingsFile, Catalog).LoadedFromInvalidFile);
            }
        }

        // ---- The widget follows the settings ------------------------------------------------

        private static WidgetViewModel Widget(SettingsService settings, FakeClock? clock = null)
        {
            clock = clock ?? new FakeClock(Zones.Thursday, Zones.Helsinki);
            return new WidgetViewModel(clock, new ZoneClock(clock), settings);
        }

        [Fact]
        public void Widget_shows_countries_and_zones_in_the_stored_order()
        {
            var settings = Zones.InMemorySettings();
            var widget = Widget(settings);

            settings.Update(s =>
            {
                s.Countries!.Reverse();
                Country(s, "US").Zones!.Reverse();
            });

            Assert.Equal(new[] { "NZ", "AU", "IN", "DE", "GB", "CA", "US" }, widget.Groups.Select(g => g.Code).ToArray());
            Assert.Equal(new[] { "Pacific", "Mountain", "Central", "Eastern" }, widget.Groups.Last().Zones.Select(z => z.Name).ToArray());
        }

        [Fact]
        public void Widget_shows_only_zones_that_are_switched_on()
        {
            var settings = Zones.InMemorySettings();
            var widget = Widget(settings);

            settings.Update(s =>
            {
                var zones = Country(s, "US").Zones!;
                zones.Single(z => z.Id == "Hawaiian Standard Time").Shown = true;
                zones.Single(z => z.Id == "Mountain Standard Time").Shown = false;
            });

            Assert.Equal(new[] { "Eastern", "Central", "Pacific", "Hawaii" }, widget.Groups[0].Zones.Select(z => z.Name).ToArray());
            Assert.Equal("4 zones", widget.Groups[0].CountText);
        }

        [Fact]
        public void A_country_with_no_shown_zones_is_not_listed_but_stays_selected()
        {
            var settings = Zones.InMemorySettings();
            var widget = Widget(settings);

            settings.Update(s => Country(s, "NZ").Zones!.ForEach(z => z.Shown = false));

            Assert.DoesNotContain(widget.Groups, g => g.Code == "NZ");
            Assert.Contains(settings.Current.Countries!, c => c.Code == "NZ");
        }

        [Fact]
        public void Collapsing_a_group_is_saved_and_restored()
        {
            using (var folder = new TempFolder())
            {
                var settings = new SettingsService(folder.SettingsFile, Catalog);
                var widget = Widget(settings);
                var rebuilds = 0;
                widget.Groups.CollectionChanged += (s, e) => rebuilds++;

                widget.Groups.Single(g => g.Code == "AU").ToggleCommand.Execute(null);

                Assert.Equal(0, rebuilds);
                var restarted = Widget(new SettingsService(folder.SettingsFile, Catalog));
                Assert.False(restarted.Groups.Single(g => g.Code == "AU").IsExpanded);
                Assert.True(restarted.Groups.Single(g => g.Code == "US").IsExpanded);
            }
        }

        [Fact]
        public void Twenty_four_hour_format_applies_to_rows_header_and_footer()
        {
            // 15:34 UTC: London is at 3:34 PM, Helsinki at 5:34 PM.
            var clock = new FakeClock(Zones.Utc(2026, 11, 26, 15, 34), Zones.Helsinki);
            var settings = Zones.InMemorySettings();
            var widget = Widget(settings, clock);
            Assert.Equal("5:34 PM", widget.LocalTime);

            settings.Update(s => s.Use24Hour = true);

            Assert.Equal("17:34", widget.LocalTime);
            Assert.Equal("15:34", widget.Groups.Single(g => g.Code == "GB").Zones[0].Time);
            Assert.Equal("9:00–21:00", widget.HoursText);
        }

        [Fact]
        public void Changing_business_hours_changes_statuses_at_once()
        {
            // New York is at 8:34 AM on a Thursday: near hours with a 9:00 start.
            var settings = Zones.InMemorySettings();
            var widget = Widget(settings);
            var eastern = widget.Groups[0].Zones[0];
            Assert.Equal(ActivityStatus.Near, eastern.Status);

            settings.Update(s => s.BusinessHours!.StartMinutes = 8 * 60);

            Assert.Equal(ActivityStatus.Open, widget.Groups[0].Zones[0].Status);
            Assert.Equal("8 AM–9 PM", widget.HoursText);
        }

        [Fact]
        public void Pin_command_switches_always_on_top_and_saves_it()
        {
            var settings = Zones.InMemorySettings();
            var widget = Widget(settings);
            var changed = new List<string?>();
            widget.PropertyChanged += (s, e) => changed.Add(e.PropertyName);

            widget.TogglePinCommand.Execute(null);

            Assert.True(widget.AlwaysOnTop);
            Assert.True(settings.Current.AlwaysOnTop);
            Assert.Contains("AlwaysOnTop", changed);
        }
    }
}
