using System;
using System.Linq;
using Wbh.Core;
using Wbh.Core.ViewModels;
using Xunit;

namespace Wbh.Tests
{
    public class CountryCatalogTests
    {
        private static readonly CountryCatalog Catalog = CountryCatalog.BuiltIn;

        private static string[] Names(string code, bool shownByDefault)
        {
            return Catalog.Find(code)!.Zones.Where(z => z.ShownByDefault == shownByDefault).Select(z => z.Name).ToArray();
        }

        [Fact]
        public void Every_zone_identifier_resolves_on_this_machine()
        {
            foreach (var zone in Catalog.Countries.SelectMany(c => c.Zones))
            {
                Assert.NotNull(TimeZoneInfo.FindSystemTimeZoneById(zone.WindowsId));
            }
        }

        [Fact]
        public void Every_country_has_a_two_letter_code_a_name_and_at_least_one_default_zone()
        {
            foreach (var country in Catalog.Countries)
            {
                Assert.Equal(2, country.Code.Length);
                Assert.False(string.IsNullOrWhiteSpace(country.Name));
                Assert.Contains(country.Zones, z => z.ShownByDefault);
            }
        }

        [Fact]
        public void Default_countries_are_in_the_stated_order()
        {
            var codes = Catalog.DefaultSelection().Select(s => s.Country.Code).ToArray();

            Assert.Equal(new[] { "US", "CA", "GB", "DE", "IN", "AU", "NZ" }, codes);
        }

        [Fact]
        public void United_states_defaults_and_optional_zones()
        {
            Assert.Equal(new[] { "Eastern", "Central", "Mountain", "Pacific" }, Names("US", true));
            Assert.Equal(new[] { "Alaska", "Hawaii", "Arizona" }, Names("US", false).Take(3).ToArray());
        }

        [Fact]
        public void Canada_defaults_and_optional_zones()
        {
            Assert.Equal(new[] { "Eastern", "Pacific" }, Names("CA", true));
            Assert.Equal(new[] { "Atlantic", "Central", "Mountain", "Saskatchewan", "Newfoundland" }, Names("CA", false).Take(5).ToArray());
        }

        [Fact]
        public void Australia_defaults_and_optional_zones()
        {
            Assert.Equal(new[] { "Western", "Central", "Eastern" }, Names("AU", true));
            Assert.Equal(new[] { "Queensland", "Northern Territory" }, Names("AU", false).Take(2).ToArray());
        }

        [Fact]
        public void Built_in_catalog_covers_the_22_countries()
        {
            var names = Catalog.Countries.Select(c => c.Name).ToArray();

            Assert.Equal(
                new[]
                {
                    "Argentina", "Australia", "Brazil", "Canada", "France", "Germany", "India", "Ireland", "Israel", "Japan", "Mexico",
                    "Netherlands", "New Zealand", "Poland", "Singapore", "South Africa", "Spain", "Sweden", "Switzerland",
                    "United Arab Emirates", "United Kingdom", "United States",
                },
                names.Take(22).ToArray());

            // Every country and territory Windows has time zone data for, each listed once.
            Assert.True(Catalog.Countries.Count > 200);
            Assert.Equal(Catalog.Countries.Count, Catalog.Countries.Select(c => c.Code).Distinct().Count());
            Assert.Equal(Catalog.Countries.Count, Catalog.Countries.Select(c => c.Name).Distinct().Count());
            foreach (var code in new[] { "IT", "UA", "MD", "KZ", "TR", "KR", "CL", "NG", "PT", "RU", "ID" })
            {
                Assert.NotNull(Catalog.Find(code));
            }
        }

        [Theory]
        [InlineData("BR", 4)]
        [InlineData("MX", 4)]
        [InlineData("ES", 2)]
        public void Multi_zone_countries_have_one_default_zone(string code, int zoneCount)
        {
            var country = Catalog.Find(code)!;

            Assert.True(country.Zones.Count >= zoneCount);
            Assert.Single(country.Zones, z => z.ShownByDefault);
        }

        [Fact]
        public void Zone_identifiers_are_unique_within_a_country()
        {
            foreach (var country in Catalog.Countries)
            {
                Assert.Equal(country.Zones.Count, country.Zones.Select(z => z.WindowsId).Distinct().Count());
            }
        }

        [Fact]
        public void No_city_appears_twice_within_a_country()
        {
            foreach (var country in Catalog.Countries)
            {
                Assert.Equal(country.Zones.Count, country.Zones.Select(z => z.City).Distinct(StringComparer.OrdinalIgnoreCase).Count());
            }
        }

        [Fact]
        public void New_zealand_has_exactly_one_zone()
        {
            Assert.Single(Catalog.Find("NZ")!.Zones, z => z.ShownByDefault);
        }

        [Fact]
        public void Default_selection_contains_only_default_zones()
        {
            var us = Catalog.DefaultSelection().Single(s => s.Country.Code == "US");

            Assert.Equal(4, us.Zones.Count);
            Assert.All(us.Zones, z => Assert.True(z.ShownByDefault));
        }

        [Fact]
        public void Regions_with_different_daylight_saving_rules_are_separate_zones()
        {
            string Id(string code, string city) => Catalog.Find(code)!.Zones.First(z => z.City == city).WindowsId;

            Assert.NotEqual(Id("AU", "Sydney"), Id("AU", "Brisbane"));
            Assert.NotEqual(Id("AU", "Adelaide"), Id("AU", "Darwin"));
            Assert.NotEqual(Id("US", "Denver"), Id("US", "Phoenix"));
            Assert.NotEqual(Id("CA", "Winnipeg"), Id("CA", "Regina"));
        }

        [Fact]
        public void A_country_added_as_data_gets_times_and_statuses_without_logic_changes()
        {
            var catalog = new CountryCatalog(
                Catalog.Countries.Concat(new[]
                {
                    new Country("ZZ", "Testland",
                        new CatalogZone("East", "Sao Paulo", "E. South America Standard Time", true),
                        new CatalogZone("West", "Manaus", "SA Western Standard Time", true)),
                }),
                new[] { "ZZ" });
            var now = Zones.Utc(2026, 11, 26, 13, 34);
            var clock = new FakeClock(now, Zones.Helsinki);

            var widget = new WidgetViewModel(clock, new ZoneClock(clock), Zones.InMemorySettings(catalog));

            var rows = widget.Groups.Single().Zones;
            Assert.Equal(new[] { "10:34 AM", "9:34 AM" }, rows.Select(r => r.Time).ToArray());
            Assert.All(rows, r => Assert.Equal(ActivityStatus.Open, r.Status));
        }
    }
}
