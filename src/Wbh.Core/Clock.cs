using System;
using Microsoft.Win32;

namespace Wbh.Core
{
    /// <summary>
    /// The single source of "now" and of the local time zone. Everything else takes its time
    /// from here, which is what makes daylight saving and zone-change behaviour testable.
    /// </summary>
    public interface IClock
    {
        /// <summary>The current instant in UTC.</summary>
        DateTime UtcNow { get; }

        /// <summary>The time zone currently configured in Windows.</summary>
        TimeZoneInfo LocalZone { get; }

        /// <summary>Raised when the system clock or the system time zone was changed.</summary>
        event EventHandler? Changed;
    }

    /// <summary>The real clock, backed by Windows.</summary>
    public sealed class SystemClock : IClock, IDisposable
    {
        public SystemClock()
        {
            SystemEvents.TimeChanged += OnSystemTimeChanged;
        }

        public DateTime UtcNow => DateTime.UtcNow;

        public TimeZoneInfo LocalZone => TimeZoneInfo.Local;

        public event EventHandler? Changed;

        private void OnSystemTimeChanged(object? sender, EventArgs e)
        {
            // TimeZoneInfo.Local is cached by the framework; without this the application
            // would keep using the zone that was active when it started.
            TimeZoneInfo.ClearCachedData();
            Changed?.Invoke(this, EventArgs.Empty);
        }

        public void Dispose()
        {
            SystemEvents.TimeChanged -= OnSystemTimeChanged;
        }
    }
}
