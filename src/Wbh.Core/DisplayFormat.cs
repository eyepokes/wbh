using System;
using System.Globalization;

namespace Wbh.Core
{
    /// <summary>Turns times, offsets and statuses into the short texts the application shows.</summary>
    public static class DisplayFormat
    {
        private const char Minus = '−';   // typographic minus, same width as '+'
        private const char EnDash = '–';

        /// <summary>Time of day in the chosen format: "5:34 PM" or "17:34".</summary>
        public static string Time(DateTime time, bool use24Hour) => Time(time.TimeOfDay, use24Hour);

        /// <summary>Time of day in the chosen format: "5:34 PM" or "17:34".</summary>
        public static string Time(TimeSpan timeOfDay, bool use24Hour)
        {
            return use24Hour
                ? string.Format(CultureInfo.InvariantCulture, "{0}:{1:00}", timeOfDay.Hours, timeOfDay.Minutes)
                : Time12(timeOfDay);
        }

        /// <summary>12-hour time, for example "5:34 AM".</summary>
        public static string Time12(DateTime time) => Time12(time.TimeOfDay);

        /// <summary>12-hour time, for example "9:00 PM".</summary>
        public static string Time12(TimeSpan timeOfDay)
        {
            var hour = timeOfDay.Hours % 12;
            if (hour == 0)
            {
                hour = 12;
            }

            return string.Format(CultureInfo.InvariantCulture, "{0}:{1:00} {2}", hour, timeOfDay.Minutes, timeOfDay.Hours < 12 ? "AM" : "PM");
        }

        /// <summary>Difference from the user's local time, for example "−10h", "+8h30" or "±0h".</summary>
        public static string Difference(TimeSpan difference)
        {
            var minutes = (int)Math.Round(difference.TotalMinutes);
            if (minutes == 0)
            {
                return "±0h";
            }

            var abs = Math.Abs(minutes);
            var text = (minutes < 0 ? Minus : '+') + (abs / 60).ToString(CultureInfo.InvariantCulture) + "h";
            return abs % 60 == 0 ? text : text + (abs % 60).ToString("00", CultureInfo.InvariantCulture);
        }

        /// <summary>UTC offset, for example "UTC+2", "UTC−8" or "UTC+5:30".</summary>
        public static string UtcOffset(TimeSpan offset)
        {
            var minutes = (int)Math.Round(offset.TotalMinutes);
            var abs = Math.Abs(minutes);
            var text = "UTC" + (minutes < 0 ? Minus : '+') + (abs / 60).ToString(CultureInfo.InvariantCulture);
            return abs % 60 == 0 ? text : text + ":" + (abs % 60).ToString("00", CultureInfo.InvariantCulture);
        }

        /// <summary>UTC offset with both parts padded, for example "UTC+02:00".</summary>
        public static string UtcOffsetLong(TimeSpan offset)
        {
            var minutes = (int)Math.Round(offset.TotalMinutes);
            var abs = Math.Abs(minutes);
            return string.Format(CultureInfo.InvariantCulture, "UTC{0}{1:00}:{2:00}", minutes < 0 ? Minus : '+', abs / 60, abs % 60);
        }

        /// <summary>Business hours in short form: "9 AM–9 PM" or "9:00–21:00".</summary>
        public static string HoursRange(BusinessHoursConfig config, bool use24Hour = false)
        {
            return use24Hour
                ? Time(config.Start, true) + EnDash + Time(config.End, true)
                : Time12(config.Start).Replace(":00", string.Empty) + EnDash + Time12(config.End).Replace(":00", string.Empty);
        }

        /// <summary>A time range with spaces around the dash, for example "9:00 AM – 9:00 PM".</summary>
        public static string Range(TimeSpan from, TimeSpan to, bool use24Hour)
        {
            return Time(from, use24Hour) + " " + EnDash + " " + Time(to, use24Hour);
        }

        /// <summary>Zone count, for example "1 zone" or "4 zones".</summary>
        public static string ZoneCount(int count)
        {
            return count.ToString(CultureInfo.InvariantCulture) + (count == 1 ? " zone" : " zones");
        }

        /// <summary>Whole hours, for example "1 hour" or "3 hours".</summary>
        public static string Hours(int hours)
        {
            return hours.ToString(CultureInfo.InvariantCulture) + (hours == 1 ? " hour" : " hours");
        }

        /// <summary>A length of time to the nearest minute, for example "2h 26m", "45m" or "3h".</summary>
        public static string Duration(TimeSpan duration)
        {
            var minutes = (int)Math.Round(Math.Abs(duration.TotalMinutes));
            if (minutes < 60)
            {
                return minutes.ToString(CultureInfo.InvariantCulture) + "m";
            }

            var text = (minutes / 60).ToString(CultureInfo.InvariantCulture) + "h";
            return minutes % 60 == 0 ? text : text + " " + (minutes % 60).ToString(CultureInfo.InvariantCulture) + "m";
        }

        /// <summary>
        /// When the status next changes, in words: "Closes in 2h 26m", "Opens in 45m",
        /// "Closed 1h 10m ago", "Opens tomorrow", "Opens Mon".
        /// </summary>
        /// <param name="status">The zone's status.</param>
        /// <param name="zoneNow">The zone's wall-clock time now, used to tell "tomorrow" from a later day.</param>
        public static string StatusNote(StatusResult status, DateTime zoneNow)
        {
            if (status.Reason == StatusReason.JustClosed && status.SinceClosed.HasValue)
            {
                return "Closed " + Duration(status.SinceClosed.Value) + " ago";
            }

            if (!status.UntilNextChange.HasValue || !status.NextChangeLocal.HasValue)
            {
                return "No business days";
            }

            if (status.Status == ActivityStatus.Open)
            {
                return "Closes in " + Duration(status.UntilNextChange.Value);
            }

            // A far-off opening reads better as a day than as a large number of hours.
            if (status.Reason == StatusReason.OpensSoon || status.UntilNextChange.Value <= TimeSpan.FromHours(12))
            {
                return "Opens in " + Duration(status.UntilNextChange.Value);
            }

            var days = (status.NextChangeLocal.Value.Date - zoneNow.Date).Days;
            return days == 1
                ? "Opens tomorrow"
                : "Opens " + status.NextChangeLocal.Value.ToString("ddd", CultureInfo.InvariantCulture);
        }

        /// <summary>A zone's date relative to the user's: "Today", "Tomorrow" or "Yesterday".</summary>
        public static string RelativeDay(int dayOffsetFromLocal)
        {
            return dayOffsetFromLocal == 0 ? "Today" : dayOffsetFromLocal > 0 ? "Tomorrow" : "Yesterday";
        }

        public static string StatusLabel(StatusReason reason)
        {
            switch (reason)
            {
                case StatusReason.Open: return "Open";
                case StatusReason.OpensSoon: return "Opens soon";
                case StatusReason.JustClosed: return "Just closed";
                case StatusReason.Weekend: return "Weekend";
                default: return "Closed";
            }
        }
    }
}
