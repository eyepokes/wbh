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
        /// Completes the hand-written countries with the generated table of every country and
        /// territory. A hand-written country keeps its names and default zones and gains, as
        /// optional zones, any Windows zone it was missing. Countries that are only in the
        /// generated table follow in name order; a country with one or two zones shows them
        /// all by default, a larger one shows its first and leaves the rest to be picked.
        /// </summary>
        private static IEnumerable<Country> WithEveryCountry(Country[] curated)
        {
            var generated = GeneratedCatalog.Zones.GroupBy(z => z[0], StringComparer.OrdinalIgnoreCase)
                .ToDictionary(g => g.Key, g => g.ToList(), StringComparer.OrdinalIgnoreCase);
            var result = new List<Country>();

            foreach (var country in curated)
            {
                var zones = country.Zones.ToList();
                if (generated.TryGetValue(country.Code, out var all))
                {
                    foreach (var zone in all)
                    {
                        // Skip a zone already present, and one for a city the country already
                        // lists under another identifier (it would show as a second row with the
                        // same name and the same time).
                        if (!zones.Any(z => string.Equals(z.WindowsId, zone[2], StringComparison.OrdinalIgnoreCase)
                                            || string.Equals(z.City, zone[3], StringComparison.OrdinalIgnoreCase)))
                        {
                            zones.Add(new CatalogZone(zone[3], zone[3], zone[2], false));
                        }
                    }

                    generated.Remove(country.Code);
                }

                result.Add(new Country(country.Code, country.Name, zones.ToArray()));
            }

            foreach (var entry in generated.OrderBy(g => g.Value[0][1], StringComparer.OrdinalIgnoreCase))
            {
                var all = entry.Value;
                var zones = all.Select((zone, index) => new CatalogZone(zone[3], zone[3], zone[2], all.Count <= 2 || index == 0)).ToArray();
                result.Add(new Country(all[0][0], all[0][1], zones));
            }

            return result;
        }

        /// <summary>
        /// The countries that ship with the application. Regions whose clocks can differ at any
        /// time of year are separate zones even when they share a standard offset (Sydney and
        /// Brisbane, Denver and Phoenix).
        /// </summary>
        public static CountryCatalog BuiltIn { get; } = new CountryCatalog(
            WithEveryCountry(new[]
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

                // Added in 1.1. The Add country dialog sorts by name, so the order here is free.
                // Europe
                new Country("AT", "Austria", new CatalogZone("Vienna", "Vienna", "W. Europe Standard Time", true)),
                new Country("BE", "Belgium", new CatalogZone("Brussels", "Brussels", "Romance Standard Time", true)),
                new Country("BG", "Bulgaria", new CatalogZone("Sofia", "Sofia", "FLE Standard Time", true)),
                new Country("HR", "Croatia", new CatalogZone("Zagreb", "Zagreb", "Central European Standard Time", true)),
                new Country("CY", "Cyprus", new CatalogZone("Nicosia", "Nicosia", "GTB Standard Time", true)),
                new Country("CZ", "Czechia", new CatalogZone("Prague", "Prague", "Central Europe Standard Time", true)),
                new Country("DK", "Denmark", new CatalogZone("Copenhagen", "Copenhagen", "Romance Standard Time", true)),
                new Country("EE", "Estonia", new CatalogZone("Tallinn", "Tallinn", "FLE Standard Time", true)),
                new Country("FI", "Finland", new CatalogZone("Helsinki", "Helsinki", "FLE Standard Time", true)),
                new Country("GR", "Greece", new CatalogZone("Athens", "Athens", "GTB Standard Time", true)),
                new Country("HU", "Hungary", new CatalogZone("Budapest", "Budapest", "Central Europe Standard Time", true)),
                new Country("IS", "Iceland", new CatalogZone("Reykjavik", "Reykjavik", "Greenwich Standard Time", true)),
                new Country("IT", "Italy", new CatalogZone("Rome", "Rome", "W. Europe Standard Time", true)),
                new Country("LV", "Latvia", new CatalogZone("Riga", "Riga", "FLE Standard Time", true)),
                new Country("LT", "Lithuania", new CatalogZone("Vilnius", "Vilnius", "FLE Standard Time", true)),
                new Country("LU", "Luxembourg", new CatalogZone("Luxembourg", "Luxembourg", "W. Europe Standard Time", true)),
                new Country("MT", "Malta", new CatalogZone("Valletta", "Valletta", "W. Europe Standard Time", true)),
                new Country("MD", "Moldova", new CatalogZone("Chisinau", "Chisinau", "E. Europe Standard Time", true)),
                new Country("NO", "Norway", new CatalogZone("Oslo", "Oslo", "W. Europe Standard Time", true)),
                new Country("PT", "Portugal",
                    new CatalogZone("Mainland", "Lisbon", "GMT Standard Time", true),
                    new CatalogZone("Azores", "Ponta Delgada", "Azores Standard Time", false)),
                new Country("RO", "Romania", new CatalogZone("Bucharest", "Bucharest", "GTB Standard Time", true)),
                new Country("RU", "Russia",
                    new CatalogZone("Moscow", "Moscow", "Russian Standard Time", true),
                    new CatalogZone("Kaliningrad", "Kaliningrad", "Kaliningrad Standard Time", false),
                    new CatalogZone("Yekaterinburg", "Yekaterinburg", "Ekaterinburg Standard Time", false),
                    new CatalogZone("Novosibirsk", "Novosibirsk", "N. Central Asia Standard Time", false),
                    new CatalogZone("Vladivostok", "Vladivostok", "Vladivostok Standard Time", false)),
                new Country("RS", "Serbia", new CatalogZone("Belgrade", "Belgrade", "Central Europe Standard Time", true)),
                new Country("SK", "Slovakia", new CatalogZone("Bratislava", "Bratislava", "Central Europe Standard Time", true)),
                new Country("SI", "Slovenia", new CatalogZone("Ljubljana", "Ljubljana", "Central Europe Standard Time", true)),
                new Country("TR", "Turkey", new CatalogZone("Istanbul", "Istanbul", "Turkey Standard Time", true)),
                new Country("UA", "Ukraine", new CatalogZone("Kyiv", "Kyiv", "FLE Standard Time", true)),

                // Caucasus and the Middle East
                new Country("AM", "Armenia", new CatalogZone("Yerevan", "Yerevan", "Caucasus Standard Time", true)),
                new Country("AZ", "Azerbaijan", new CatalogZone("Baku", "Baku", "Azerbaijan Standard Time", true)),
                new Country("GE", "Georgia", new CatalogZone("Tbilisi", "Tbilisi", "Georgian Standard Time", true)),
                new Country("KW", "Kuwait", new CatalogZone("Kuwait City", "Kuwait City", "Arab Standard Time", true)),
                new Country("QA", "Qatar", new CatalogZone("Doha", "Doha", "Arab Standard Time", true)),
                new Country("SA", "Saudi Arabia", new CatalogZone("Riyadh", "Riyadh", "Arab Standard Time", true)),

                // Africa
                new Country("EG", "Egypt", new CatalogZone("Cairo", "Cairo", "Egypt Standard Time", true)),
                new Country("KE", "Kenya", new CatalogZone("Nairobi", "Nairobi", "E. Africa Standard Time", true)),
                new Country("NG", "Nigeria", new CatalogZone("Lagos", "Lagos", "W. Central Africa Standard Time", true)),

                // Asia
                new Country("BD", "Bangladesh", new CatalogZone("Dhaka", "Dhaka", "Bangladesh Standard Time", true)),
                new Country("CN", "China", new CatalogZone("Beijing", "Shanghai", "China Standard Time", true)),
                new Country("HK", "Hong Kong", new CatalogZone("Hong Kong", "Hong Kong", "China Standard Time", true)),
                new Country("ID", "Indonesia",
                    new CatalogZone("Western", "Jakarta", "SE Asia Standard Time", true),
                    new CatalogZone("Central", "Bali", "Singapore Standard Time", false),
                    new CatalogZone("Eastern", "Jayapura", "Tokyo Standard Time", false)),
                new Country("MY", "Malaysia", new CatalogZone("Kuala Lumpur", "Kuala Lumpur", "Singapore Standard Time", true)),
                new Country("PK", "Pakistan", new CatalogZone("Karachi", "Karachi", "Pakistan Standard Time", true)),
                new Country("PH", "Philippines", new CatalogZone("Manila", "Manila", "Singapore Standard Time", true)),
                new Country("KR", "South Korea", new CatalogZone("Seoul", "Seoul", "Korea Standard Time", true)),
                new Country("TW", "Taiwan", new CatalogZone("Taipei", "Taipei", "Taipei Standard Time", true)),
                new Country("TH", "Thailand", new CatalogZone("Bangkok", "Bangkok", "SE Asia Standard Time", true)),
                new Country("VN", "Vietnam", new CatalogZone("Ho Chi Minh City", "Ho Chi Minh City", "SE Asia Standard Time", true)),

                // South America
                new Country("CL", "Chile", new CatalogZone("Santiago", "Santiago", "Pacific SA Standard Time", true)),
                new Country("CO", "Colombia", new CatalogZone("Bogotá", "Bogotá", "SA Pacific Standard Time", true)),
                new Country("PE", "Peru", new CatalogZone("Lima", "Lima", "SA Pacific Standard Time", true)),
            }),
            new[] { "US", "CA", "GB", "DE", "IN", "AU", "NZ" });
    }
}
