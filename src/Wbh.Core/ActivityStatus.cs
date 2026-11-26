using System;
using System.Collections.Generic;
using System.Linq;

namespace Wbh.Core
{
    public enum ActivityStatus
    {
        /// <summary>Inside business hours.</summary>
        Open,

        /// <summary>Inside a warning period just before or just after business hours.</summary>
        Near,

        /// <summary>Outside business hours and warning periods.</summary>
        Closed,
    }

    public enum StatusReason
    {
        Open,
        OpensSoon,
        JustClosed,
        Closed,
        Weekend,
    }

    public enum StatusChange
    {
        Opens,
        Closes,
    }

    /// <summary>The status of one zone at one instant, and when it next opens or closes.</summary>
    public sealed class StatusResult
    {
        public StatusResult(ActivityStatus status, StatusReason reason, StatusChange? nextChange, DateTime? nextChangeLocal, DateTime? nextChangeUtc, TimeSpan? untilNextChange, TimeSpan? sinceClosed = null)
        {
            Status = status;
            Reason = reason;
            NextChange = nextChange;
            NextChangeLocal = nextChangeLocal;
            NextChangeUtc = nextChangeUtc;
            UntilNextChange = untilNextChange;
            SinceClosed = sinceClosed;
        }

        /// <summary>
        /// While the reason is <see cref="StatusReason.JustClosed"/>: how long ago business hours
        /// ended, on the zone's wall clock. Null for every other reason.
        /// </summary>
        public TimeSpan? SinceClosed { get; }

        public ActivityStatus Status { get; }

        public StatusReason Reason { get; }

        /// <summary>Whether the zone next opens or closes. Null when no day is a business day.</summary>
        public StatusChange? NextChange { get; }

        /// <summary>Wall-clock time in the zone at which the next change happens.</summary>
        public DateTime? NextChangeLocal { get; }

        /// <summary>The instant of the next change.</summary>
        public DateTime? NextChangeUtc { get; }

        /// <summary>Real elapsed time until the next change, correct across daylight saving transitions.</summary>
        public TimeSpan? UntilNextChange { get; }
    }

    /// <summary>
    /// Classifies a zone as open, near hours or closed.
    ///
    /// The model is a list of sessions. A session starts at the configured start time on a
    /// business day and runs for the configured length, so one that crosses midnight still
    /// belongs to the day it started on: a Friday 22:00-06:00 session is open at 03:00 on
    /// Saturday even though Saturday is not a business day. Warning periods extend each
    /// session outward on the wall clock. Open wins over near hours, which wins over closed.
    /// </summary>
    public static class ActivityStatusCalculator
    {
        // Sessions starting this many days back can still be running or in their after-warning.
        private const int DaysBack = 2;

        // Far enough ahead to reach the next business day from any day of the week.
        private const int DaysAhead = 8;

        public static StatusResult Evaluate(DateTime utcNow, TimeZoneInfo zone, BusinessHoursConfig config)
        {
            if (zone == null) throw new ArgumentNullException(nameof(zone));
            if (config == null) throw new ArgumentNullException(nameof(config));

            var utc = DateTime.SpecifyKind(utcNow, DateTimeKind.Utc);
            var local = DateTime.SpecifyKind(utc + zone.GetUtcOffset(utc), DateTimeKind.Unspecified);
            var sessions = BuildSessions(local.Date, config);

            var current = sessions.FirstOrDefault(s => s.Start <= local && local < s.End);
            if (current != null)
            {
                // Back-to-back sessions (24-hour days) count as one continuous open period.
                var end = current.End;
                foreach (var session in sessions)
                {
                    if (session.Start > current.Start && session.Start <= end && session.End > end)
                    {
                        end = session.End;
                    }
                }

                return Result(ActivityStatus.Open, StatusReason.Open, StatusChange.Closes, end, zone, utc);
            }

            var nextStart = sessions.Where(s => s.Start > local).Select(s => (DateTime?)s.Start).FirstOrDefault();
            var change = nextStart.HasValue ? StatusChange.Opens : (StatusChange?)null;

            if (sessions.Any(s => s.Start - config.WarningBefore <= local && local < s.Start))
            {
                return Result(ActivityStatus.Near, StatusReason.OpensSoon, change, nextStart, zone, utc);
            }

            var justEnded = sessions.Where(s => s.End <= local && local < s.End + config.WarningAfter).Select(s => (DateTime?)s.End).Max();
            if (justEnded.HasValue)
            {
                return Result(ActivityStatus.Near, StatusReason.JustClosed, change, nextStart, zone, utc, local - justEnded.Value);
            }

            var reason = config.IsBusinessDay(local.DayOfWeek) ? StatusReason.Closed : StatusReason.Weekend;
            return Result(ActivityStatus.Closed, reason, change, nextStart, zone, utc);
        }

        private static List<Session> BuildSessions(DateTime localDate, BusinessHoursConfig config)
        {
            var sessions = new List<Session>();
            for (var offset = -DaysBack; offset <= DaysAhead; offset++)
            {
                var day = localDate.AddDays(offset);
                if (config.IsBusinessDay(day.DayOfWeek))
                {
                    var start = day + config.Start;
                    sessions.Add(new Session(start, start + config.SessionLength));
                }
            }

            return sessions;
        }

        private static StatusResult Result(ActivityStatus status, StatusReason reason, StatusChange? change, DateTime? changeLocal, TimeZoneInfo zone, DateTime utcNow, TimeSpan? sinceClosed = null)
        {
            if (change == null || changeLocal == null)
            {
                return new StatusResult(status, reason, null, null, null, null, sinceClosed);
            }

            var changeUtc = ToUtc(changeLocal.Value, zone, utcNow);
            return new StatusResult(status, reason, change, changeLocal, changeUtc, changeUtc - utcNow, sinceClosed);
        }

        /// <summary>
        /// Converts a wall-clock time in a zone to an instant. A time skipped by a spring-forward
        /// moves to the first valid time after it; a time repeated by a fall-back resolves to its
        /// first occurrence that is still in the future.
        /// </summary>
        private static DateTime ToUtc(DateTime wall, TimeZoneInfo zone, DateTime utcNow)
        {
            while (zone.IsInvalidTime(wall))
            {
                wall = wall.AddMinutes(1);
            }

            if (zone.IsAmbiguousTime(wall))
            {
                var candidates = zone.GetAmbiguousTimeOffsets(wall)
                    .Select(offset => DateTime.SpecifyKind(wall - offset, DateTimeKind.Utc))
                    .OrderBy(instant => instant)
                    .ToList();
                foreach (var candidate in candidates)
                {
                    if (candidate > utcNow)
                    {
                        return candidate;
                    }
                }

                return candidates[candidates.Count - 1];
            }

            return TimeZoneInfo.ConvertTimeToUtc(wall, zone);
        }

        private sealed class Session
        {
            public Session(DateTime start, DateTime end)
            {
                Start = start;
                End = end;
            }

            public DateTime Start { get; }

            public DateTime End { get; }
        }
    }
}
