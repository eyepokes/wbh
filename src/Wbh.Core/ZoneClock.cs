using System;
using System.Collections.Generic;

namespace Wbh.Core
{
    /// <summary>The wall-clock reading of one time zone at one instant.</summary>
    public sealed class ZoneTime
    {
        public ZoneTime(string zoneId, DateTime localTime, TimeSpan utcOffset, TimeSpan differenceFromLocal, int dayOffsetFromLocal)
        {
            ZoneId = zoneId;
            LocalTime = localTime;
            UtcOffset = utcOffset;
            DifferenceFromLocal = differenceFromLocal;
            DayOffsetFromLocal = dayOffsetFromLocal;
        }

        /// <summary>Windows time zone identifier.</summary>
        public string ZoneId { get; }

        /// <summary>Wall-clock date and time in the zone.</summary>
        public DateTime LocalTime { get; }

        /// <summary>The zone's offset from UTC at this instant, daylight saving included.</summary>
        public TimeSpan UtcOffset { get; }

        /// <summary>This zone's offset minus the user's local offset at this instant.</summary>
        public TimeSpan DifferenceFromLocal { get; }

        /// <summary>Calendar days ahead of (positive) or behind (negative) the user's local date.</summary>
        public int DayOffsetFromLocal { get; }

        public DayOfWeek DayOfWeek => LocalTime.DayOfWeek;
    }

    /// <summary>
    /// Converts an instant into the wall-clock time of tracked zones, using the time zone rules
    /// that Windows provides. No offsets are stored anywhere; they are computed per instant.
    /// </summary>
    public sealed class ZoneClock
    {
        private readonly IClock _clock;
        private readonly Dictionary<string, TimeZoneInfo?> _zones = new Dictionary<string, TimeZoneInfo?>(StringComparer.OrdinalIgnoreCase);

        public ZoneClock(IClock clock)
        {
            _clock = clock ?? throw new ArgumentNullException(nameof(clock));
        }

        /// <summary>Resolves a Windows time zone identifier, or returns null when Windows does not know it.</summary>
        public TimeZoneInfo? Resolve(string zoneId)
        {
            if (_zones.TryGetValue(zoneId, out var cached))
            {
                return cached;
            }

            TimeZoneInfo? zone;
            try
            {
                zone = TimeZoneInfo.FindSystemTimeZoneById(zoneId);
            }
            catch (TimeZoneNotFoundException)
            {
                zone = null;
            }
            catch (InvalidTimeZoneException)
            {
                zone = null;
            }

            _zones[zoneId] = zone;
            return zone;
        }

        /// <summary>The user's local time at the given instant.</summary>
        public ZoneTime GetLocal(DateTime utcNow)
        {
            var local = _clock.LocalZone;
            return Convert(utcNow, local.Id, local, local);
        }

        /// <summary>The time in one zone at the given instant, or null when the zone is unknown to Windows.</summary>
        public ZoneTime? Get(string zoneId, DateTime utcNow)
        {
            var zone = Resolve(zoneId);
            return zone == null ? null : Convert(utcNow, zoneId, zone, _clock.LocalZone);
        }

        /// <summary>The time in each zone at the given instant. Zones unknown to Windows are skipped.</summary>
        public IReadOnlyList<ZoneTime> GetAll(IEnumerable<string> zoneIds, DateTime utcNow)
        {
            var result = new List<ZoneTime>();
            foreach (var id in zoneIds)
            {
                var time = Get(id, utcNow);
                if (time != null)
                {
                    result.Add(time);
                }
            }

            return result;
        }

        private static ZoneTime Convert(DateTime utcNow, string zoneId, TimeZoneInfo zone, TimeZoneInfo local)
        {
            var utc = DateTime.SpecifyKind(utcNow, DateTimeKind.Utc);
            var zoneOffset = zone.GetUtcOffset(utc);
            var localOffset = local.GetUtcOffset(utc);

            // Unspecified kind: these are wall-clock readings, not instants.
            var zoneWall = DateTime.SpecifyKind(utc + zoneOffset, DateTimeKind.Unspecified);
            var localWall = DateTime.SpecifyKind(utc + localOffset, DateTimeKind.Unspecified);

            return new ZoneTime(
                zoneId,
                zoneWall,
                zoneOffset,
                zoneOffset - localOffset,
                (zoneWall.Date - localWall.Date).Days);
        }
    }
}
