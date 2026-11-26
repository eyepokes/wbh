using System;
using System.Collections.Generic;
using System.Linq;

namespace Wbh.Core
{
    /// <summary>One time zone of a country. Holds a reference to a Windows zone, never an offset.</summary>
    public sealed class CatalogZone
    {
        public CatalogZone(string name, string city, string windowsId, bool shownByDefault)
        {
            Name = name;
            City = city;
            WindowsId = windowsId;
            ShownByDefault = shownByDefault;
        }

        /// <summary>Display name, for example "Eastern".</summary>
        public string Name { get; }

        /// <summary>A representative city, for example "New York".</summary>
        public string City { get; }

        /// <summary>Windows time zone identifier, for example "Eastern Standard Time".</summary>
        public string WindowsId { get; }

        /// <summary>False for optional zones that the user has to switch on.</summary>
        public bool ShownByDefault { get; }
    }

    public sealed class Country
    {
        public Country(string code, string name, params CatalogZone[] zones)
        {
            if (zones == null || zones.Length == 0) throw new ArgumentException("A country needs at least one time zone.", nameof(zones));
            Code = code;
            Name = name;
            Zones = zones;
        }

        /// <summary>Two-letter country code, for example "US".</summary>
        public string Code { get; }

        public string Name { get; }

        public IReadOnlyList<CatalogZone> Zones { get; }
    }

    /// <summary>A country together with the zones of it that are shown.</summary>
    public sealed class CountrySelection
    {
        public CountrySelection(Country country, IReadOnlyList<CatalogZone> zones)
        {
            Country = country;
            Zones = zones;
        }

        public Country Country { get; }

        public IReadOnlyList<CatalogZone> Zones { get; }
    }

    /// <summary>
    /// The list of known countries and their time zones. It is plain data: adding a country
    /// or zone here needs no change to the time zone or status logic.
    /// </summary>
    public sealed class CountryCatalog
    {
        public CountryCatalog(IEnumerable<Country> countries, IEnumerable<string> defaultCountryCodes)
        {
            Countries = countries.ToList();
            DefaultCountryCodes = defaultCountryCodes.ToList();
        }

        public IReadOnlyList<Country> Countries { get; }

        /// <summary>Codes of the countries shown on first run, in display order.</summary>
        public IReadOnlyList<string> DefaultCountryCodes { get; }

        public Country? Find(string code)
        {
            return Countries.FirstOrDefault(c => string.Equals(c.Code, code, StringComparison.OrdinalIgnoreCase));
        }

        /// <summary>What is shown when there are no saved preferences.</summary>
        public IReadOnlyList<CountrySelection> DefaultSelection()
        {
            var result = new List<CountrySelection>();
            foreach (var code in DefaultCountryCodes)
            {
                var country = Find(code);
                if (country != null)
                {
                    result.Add(new CountrySelection(country, country.Zones.Where(z => z.ShownByDefault).ToList()));
                }
            }

            return result;
        }

        /// <summary>
        /// The countries that ship with the application. Regions whose clocks can differ at any
        /// time of year are separate zones even when they share a standard offset (Sydney and
        /// Brisbane, Denver and Phoenix).
        /// </summary>
        public static CountryCatalog BuiltIn { get; } = new CountryCatalog(
            new[]
            {
                // Alphabetical by name; this is the order of the Add country dialog.
                new Country("AR", "Argentina",
                    new CatalogZone("Buenos Aires", "Buenos Aires", "Argentina Standard Time", true)),
                new Country("AU", "Australia",
                    new CatalogZone("Western", "Perth", "W. Australia Standard Time", true),
                    new CatalogZone("Central", "Adelaide", "Cen. Australia Standard Time", true),
                    new CatalogZone("Eastern", "Sydney", "AUS Eastern Standard Time", true),
                    new CatalogZone("Queensland", "Brisbane", "E. Australia Standard Time", false),
                    new CatalogZone("Northern Territory", "Darwin", "AUS Central Standard Time", false)),
                new Country("BR", "Brazil",
                    new CatalogZone("Brasília", "São Paulo", "E. South America Standard Time", true),
                    new CatalogZone("Amazon", "Manaus", "SA Western Standard Time", false),
                    new CatalogZone("Acre", "Rio Branco", "SA Pacific Standard Time", false),
                    new CatalogZone("Fernando de Noronha", "Fernando de Noronha", "UTC-02", false)),
                new Country("CA", "Canada",
                    new CatalogZone("Eastern", "Toronto", "Eastern Standard Time", true),
                    new CatalogZone("Pacific", "Vancouver", "Pacific Standard Time", true),
                    new CatalogZone("Atlantic", "Halifax", "Atlantic Standard Time", false),
                    new CatalogZone("Central", "Winnipeg", "Central Standard Time", false),
                    new CatalogZone("Mountain", "Edmonton", "Mountain Standard Time", false),
                    new CatalogZone("Saskatchewan", "Regina", "Canada Central Standard Time", false),
                    new CatalogZone("Newfoundland", "St. John's", "Newfoundland Standard Time", false)),
                new Country("FR", "France",
                    new CatalogZone("Paris", "Paris", "Romance Standard Time", true)),
                new Country("DE", "Germany",
                    new CatalogZone("Berlin", "Berlin", "W. Europe Standard Time", true)),
                new Country("IN", "India",
                    new CatalogZone("India", "Bengaluru", "India Standard Time", true)),
                new Country("IE", "Ireland",
                    new CatalogZone("Dublin", "Dublin", "GMT Standard Time", true)),
                new Country("IL", "Israel",
                    new CatalogZone("Jerusalem", "Tel Aviv", "Israel Standard Time", true)),
                new Country("JP", "Japan",
                    new CatalogZone("Tokyo", "Tokyo", "Tokyo Standard Time", true)),
                new Country("MX", "Mexico",
                    new CatalogZone("Central", "Mexico City", "Central Standard Time (Mexico)", true),
                    new CatalogZone("Southeast", "Cancún", "Eastern Standard Time (Mexico)", false),
                    new CatalogZone("Pacific", "Mazatlán", "Mountain Standard Time (Mexico)", false),
                    new CatalogZone("Northwest", "Tijuana", "Pacific Standard Time (Mexico)", false)),
                new Country("NL", "Netherlands",
                    new CatalogZone("Amsterdam", "Amsterdam", "W. Europe Standard Time", true)),
                new Country("NZ", "New Zealand",
                    new CatalogZone("Auckland", "Auckland", "New Zealand Standard Time", true)),
                new Country("PL", "Poland",
                    new CatalogZone("Warsaw", "Warsaw", "Central European Standard Time", true)),
                new Country("SG", "Singapore",
                    new CatalogZone("Singapore", "Singapore", "Singapore Standard Time", true)),
                new Country("ZA", "South Africa",
                    new CatalogZone("Johannesburg", "Johannesburg", "South Africa Standard Time", true)),
                new Country("ES", "Spain",
                    new CatalogZone("Peninsula", "Madrid", "Romance Standard Time", true),
                    new CatalogZone("Canary Islands", "Las Palmas", "GMT Standard Time", false)),
                new Country("SE", "Sweden",
                    new CatalogZone("Stockholm", "Stockholm", "W. Europe Standard Time", true)),
                new Country("CH", "Switzerland",
                    new CatalogZone("Zurich", "Zurich", "W. Europe Standard Time", true)),
                new Country("AE", "United Arab Emirates",
                    new CatalogZone("Dubai", "Dubai", "Arabian Standard Time", true)),
                new Country("GB", "United Kingdom",
                    new CatalogZone("London", "London", "GMT Standard Time", true)),
                new Country("US", "United States",
                    new CatalogZone("Eastern", "New York", "Eastern Standard Time", true),
                    new CatalogZone("Central", "Chicago", "Central Standard Time", true),
                    new CatalogZone("Mountain", "Denver", "Mountain Standard Time", true),
                    new CatalogZone("Pacific", "Los Angeles", "Pacific Standard Time", true),
                    new CatalogZone("Alaska", "Anchorage", "Alaskan Standard Time", false),
                    new CatalogZone("Hawaii", "Honolulu", "Hawaiian Standard Time", false),
                    new CatalogZone("Arizona", "Phoenix", "US Mountain Standard Time", false)),
            },
            new[] { "US", "CA", "GB", "DE", "IN", "AU", "NZ" });
    }
}
