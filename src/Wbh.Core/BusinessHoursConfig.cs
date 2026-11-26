using System;
using System.Collections.Generic;

namespace Wbh.Core
{
    /// <summary>
    /// When a place counts as "at work": the daily hours, the days of the week they apply to,
    /// and how long before and after to show a warning. All times are wall-clock times in the
    /// zone being evaluated.
    /// </summary>
    public sealed class BusinessHoursConfig
    {
        private static readonly TimeSpan Day = TimeSpan.FromHours(24);
        private readonly bool[] _businessDays = new bool[7];

        /// <param name="start">Time of day the business session starts.</param>
        /// <param name="end">Time of day it ends. At or before <paramref name="start"/> means it ends the next day.</param>
        /// <param name="businessDays">Days on which a session starts.</param>
        /// <param name="warningBefore">How long before the start to report "near hours".</param>
        /// <param name="warningAfter">How long after the end to report "near hours".</param>
        public BusinessHoursConfig(TimeSpan start, TimeSpan end, IEnumerable<DayOfWeek> businessDays, TimeSpan warningBefore, TimeSpan warningAfter)
        {
            if (start < TimeSpan.Zero || start >= Day) throw new ArgumentOutOfRangeException(nameof(start));
            if (end < TimeSpan.Zero || end >= Day) throw new ArgumentOutOfRangeException(nameof(end));
            if (warningBefore < TimeSpan.Zero) throw new ArgumentOutOfRangeException(nameof(warningBefore));
            if (warningAfter < TimeSpan.Zero) throw new ArgumentOutOfRangeException(nameof(warningAfter));
            if (businessDays == null) throw new ArgumentNullException(nameof(businessDays));

            Start = start;
            End = end;
            WarningBefore = warningBefore;
            WarningAfter = warningAfter;
            foreach (var day in businessDays)
            {
                _businessDays[(int)day] = true;
            }
        }

        /// <summary>09:00-21:00, Monday to Friday, 3 hours of warning before and after.</summary>
        public static BusinessHoursConfig Default { get; } = new BusinessHoursConfig(
            TimeSpan.FromHours(9),
            TimeSpan.FromHours(21),
            new[] { DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday, DayOfWeek.Thursday, DayOfWeek.Friday },
            TimeSpan.FromHours(3),
            TimeSpan.FromHours(3));

        public TimeSpan Start { get; }

        public TimeSpan End { get; }

        public TimeSpan WarningBefore { get; }

        public TimeSpan WarningAfter { get; }

        /// <summary>Length of one session. Equal start and end means a full 24 hours.</summary>
        public TimeSpan SessionLength => End > Start ? End - Start : End - Start + Day;

        public bool IsBusinessDay(DayOfWeek day) => _businessDays[(int)day];
    }
}
