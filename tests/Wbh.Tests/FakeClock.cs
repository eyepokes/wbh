using System;
using Wbh.Core;

namespace Wbh.Tests
{
    /// <summary>A clock whose instant and local zone are set by the test.</summary>
    internal sealed class FakeClock : IClock
    {
        public FakeClock(DateTime utcNow, string localZoneId)
        {
            UtcNow = DateTime.SpecifyKind(utcNow, DateTimeKind.Utc);
            LocalZone = TimeZoneInfo.FindSystemTimeZoneById(localZoneId);
        }

        public DateTime UtcNow { get; set; }

        public TimeZoneInfo LocalZone { get; private set; }

        public event EventHandler? Changed;

        /// <summary>Simulates the user changing the Windows time zone.</summary>
        public void SetLocalZone(string zoneId)
        {
            LocalZone = TimeZoneInfo.FindSystemTimeZoneById(zoneId);
            Changed?.Invoke(this, EventArgs.Empty);
        }
    }

    /// <summary>Stands in for the Windows start-up registration.</summary>
    internal sealed class FakeStartup : IStartupRegistration
    {
        public bool IsEnabled { get; set; }

        public void SetEnabled(bool enabled) => IsEnabled = enabled;
    }

    /// <summary>A temporary folder for settings files, removed when the test ends.</summary>
    internal sealed class TempFolder : IDisposable
    {
        public TempFolder()
        {
            Path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "wbh-tests", Guid.NewGuid().ToString("N"));
            System.IO.Directory.CreateDirectory(Path);
        }

        public string Path { get; }

        public string SettingsFile => System.IO.Path.Combine(Path, "settings.json");

        public void Dispose()
        {
            try
            {
                System.IO.Directory.Delete(Path, true);
            }
            catch (System.IO.IOException)
            {
            }
        }
    }

    internal static class Zones
    {
        /// <summary>Thursday 2026-11-26 15:34 in Helsinki.</summary>
        public static readonly DateTime Thursday = Utc(2026, 11, 26, 13, 34);

        /// <summary>Settings kept in memory only, starting from defaults.</summary>
        public static SettingsService InMemorySettings(CountryCatalog? catalog = null)
        {
            return new SettingsService(null, catalog ?? CountryCatalog.BuiltIn);
        }

        public const string Helsinki = "FLE Standard Time";
        public const string London = "GMT Standard Time";
        public const string NewYork = "Eastern Standard Time";
        public const string LosAngeles = "Pacific Standard Time";
        public const string Denver = "Mountain Standard Time";
        public const string Phoenix = "US Mountain Standard Time";
        public const string Sydney = "AUS Eastern Standard Time";
        public const string Brisbane = "E. Australia Standard Time";
        public const string Adelaide = "Cen. Australia Standard Time";
        public const string Auckland = "New Zealand Standard Time";

        public static DateTime Utc(int year, int month, int day, int hour, int minute)
        {
            return new DateTime(year, month, day, hour, minute, 0, DateTimeKind.Utc);
        }
    }
}
