using System;
using Wbh.Core;
using Xunit;

namespace Wbh.Tests
{
    public class ActivityStatusTests
    {
        private static readonly DayOfWeek[] Weekdays =
        {
            DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday, DayOfWeek.Thursday, DayOfWeek.Friday,
        };

        private static readonly DayOfWeek[] EveryDay =
        {
            DayOfWeek.Sunday, DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday,
            DayOfWeek.Thursday, DayOfWeek.Friday, DayOfWeek.Saturday,
        };

        private static BusinessHoursConfig Config(double startHour, double endHour, double before = 3, double after = 3, DayOfWeek[]? days = null)
        {
            return new BusinessHoursConfig(
                TimeSpan.FromHours(startHour),
                TimeSpan.FromHours(endHour),
                days ?? Weekdays,
                TimeSpan.FromHours(before),
                TimeSpan.FromHours(after));
        }

        /// <summary>Evaluates a wall-clock time in a zone without daylight saving, in the week of Monday 2026-11-23.</summary>
        private static StatusResult At(DayOfWeek day, int hour, int minute, BusinessHoursConfig? config = null)
        {
            // 2026-11-22 is a Sunday, so adding the DayOfWeek value lands on the wanted day.
            var date = new DateTime(2026, 11, 22).AddDays((int)day);
            var instant = new DateTime(date.Year, date.Month, date.Day, hour, minute, 0, DateTimeKind.Utc);
            return ActivityStatusCalculator.Evaluate(instant, TimeZoneInfo.Utc, config ?? BusinessHoursConfig.Default);
        }

        [Fact]
        public void Defaults_are_nine_to_nine_on_weekdays_with_three_hour_warnings()
        {
            Assert.Equal(ActivityStatus.Open, At(DayOfWeek.Tuesday, 12, 0).Status);
            Assert.Equal(ActivityStatus.Near, At(DayOfWeek.Tuesday, 7, 0).Status);
            Assert.Equal(ActivityStatus.Closed, At(DayOfWeek.Tuesday, 3, 0).Status);
        }

        [Fact]
        public void Open_inside_business_hours()
        {
            var result = At(DayOfWeek.Wednesday, 10, 30);

            Assert.Equal(ActivityStatus.Open, result.Status);
            Assert.Equal(StatusReason.Open, result.Reason);
        }

        [Fact]
        public void Start_is_inclusive_and_end_is_exclusive()
        {
            Assert.Equal(ActivityStatus.Open, At(DayOfWeek.Wednesday, 9, 0).Status);
            Assert.Equal(ActivityStatus.Open, At(DayOfWeek.Wednesday, 20, 59).Status);
            Assert.NotEqual(ActivityStatus.Open, At(DayOfWeek.Wednesday, 21, 0).Status);
            Assert.NotEqual(ActivityStatus.Open, At(DayOfWeek.Wednesday, 8, 59).Status);
        }

        [Fact]
        public void Near_hours_before_opening()
        {
            var result = At(DayOfWeek.Monday, 6, 30);

            Assert.Equal(ActivityStatus.Near, result.Status);
            Assert.Equal(StatusReason.OpensSoon, result.Reason);
        }

        [Fact]
        public void Near_hours_after_closing()
        {
            var result = At(DayOfWeek.Monday, 22, 15);

            Assert.Equal(ActivityStatus.Near, result.Status);
            Assert.Equal(StatusReason.JustClosed, result.Reason);
        }

        [Fact]
        public void Warning_period_edges()
        {
            Assert.Equal(ActivityStatus.Near, At(DayOfWeek.Monday, 6, 0).Status);
            Assert.Equal(ActivityStatus.Closed, At(DayOfWeek.Monday, 5, 59).Status);
            Assert.Equal(ActivityStatus.Near, At(DayOfWeek.Monday, 23, 59).Status);
            Assert.Equal(ActivityStatus.Closed, At(DayOfWeek.Tuesday, 0, 0).Status);
        }

        [Fact]
        public void Zero_length_warning_period_goes_straight_from_closed_to_open()
        {
            var config = Config(9, 21, before: 0);

            Assert.Equal(ActivityStatus.Closed, At(DayOfWeek.Monday, 8, 59, config).Status);
            Assert.Equal(ActivityStatus.Open, At(DayOfWeek.Monday, 9, 0, config).Status);
        }

        [Fact]
        public void Closed_at_night()
        {
            var result = At(DayOfWeek.Tuesday, 3, 0);

            Assert.Equal(ActivityStatus.Closed, result.Status);
            Assert.Equal(StatusReason.Closed, result.Reason);
        }

        [Fact]
        public void Weekend_daytime_is_closed()
        {
            var result = At(DayOfWeek.Saturday, 12, 0);

            Assert.Equal(ActivityStatus.Closed, result.Status);
            Assert.Equal(StatusReason.Weekend, result.Reason);
        }

        [Fact]
        public void Before_warning_of_a_monday_session_reaches_into_sunday()
        {
            var result = At(DayOfWeek.Sunday, 23, 0, Config(1, 13));

            Assert.Equal(ActivityStatus.Near, result.Status);
            Assert.Equal(StatusReason.OpensSoon, result.Reason);
        }

        [Fact]
        public void After_warning_of_a_friday_session_reaches_into_saturday()
        {
            var result = At(DayOfWeek.Saturday, 1, 0, Config(11, 23));

            Assert.Equal(ActivityStatus.Near, result.Status);
            Assert.Equal(StatusReason.JustClosed, result.Reason);
        }

        [Fact]
        public void Hours_crossing_midnight_are_open_after_midnight_on_a_weekday()
        {
            Assert.Equal(ActivityStatus.Open, At(DayOfWeek.Wednesday, 2, 0, Config(22, 6)).Status);
            Assert.Equal(ActivityStatus.Open, At(DayOfWeek.Wednesday, 23, 0, Config(22, 6)).Status);
            Assert.NotEqual(ActivityStatus.Open, At(DayOfWeek.Wednesday, 12, 0, Config(22, 6)).Status);
        }

        [Fact]
        public void A_session_started_on_friday_stays_open_into_saturday()
        {
            Assert.Equal(ActivityStatus.Open, At(DayOfWeek.Saturday, 3, 0, Config(22, 6)).Status);
        }

        [Fact]
        public void No_session_starts_on_a_non_business_day()
        {
            Assert.Equal(ActivityStatus.Closed, At(DayOfWeek.Saturday, 23, 0, Config(22, 6)).Status);

            // Monday's small hours belong to a Sunday session, which does not exist.
            Assert.NotEqual(ActivityStatus.Open, At(DayOfWeek.Monday, 3, 0, Config(22, 6)).Status);
        }

        [Fact]
        public void Equal_start_and_end_means_a_full_day_session()
        {
            var config = Config(9, 9);

            Assert.Equal(ActivityStatus.Open, At(DayOfWeek.Wednesday, 3, 0, config).Status);
            Assert.Equal(ActivityStatus.Closed, At(DayOfWeek.Sunday, 12, 0, config).Status);
        }

        [Fact]
        public void Overlapping_warning_periods_report_near_hours()
        {
            var result = At(DayOfWeek.Tuesday, 1, 0, Config(6, 23));

            Assert.Equal(ActivityStatus.Near, result.Status);
        }

        [Fact]
        public void Open_takes_precedence_over_a_warning_period()
        {
            // The after-warning of one full-day session overlaps the next session.
            var result = At(DayOfWeek.Wednesday, 10, 0, Config(9, 9));

            Assert.Equal(ActivityStatus.Open, result.Status);
        }

        [Fact]
        public void Next_change_while_open_is_the_closing_time()
        {
            var result = At(DayOfWeek.Thursday, 18, 34);

            Assert.Equal(StatusChange.Closes, result.NextChange);
            Assert.Equal(new DateTime(2026, 11, 26, 21, 0, 0), result.NextChangeLocal);
            Assert.Equal(new TimeSpan(2, 26, 0), result.UntilNextChange);
        }

        [Fact]
        public void Next_change_on_a_weekend_is_monday_morning()
        {
            var result = At(DayOfWeek.Saturday, 10, 0);

            Assert.Equal(StatusChange.Opens, result.NextChange);
            Assert.Equal(new DateTime(2026, 11, 30, 9, 0, 0), result.NextChangeLocal);
            Assert.Equal(TimeSpan.FromHours(47), result.UntilNextChange);
        }

        [Fact]
        public void Next_change_during_the_before_warning_is_the_opening()
        {
            var result = At(DayOfWeek.Monday, 6, 30);

            Assert.Equal(StatusChange.Opens, result.NextChange);
            Assert.Equal(new TimeSpan(2, 30, 0), result.UntilNextChange);
        }

        [Fact]
        public void Countdown_is_real_elapsed_time_across_a_spring_forward()
        {
            var newYork = TimeZoneInfo.FindSystemTimeZoneById(Zones.NewYork);

            // 00:30 local on Sunday 2026-03-08; clocks jump from 02:00 to 03:00 that night.
            var result = ActivityStatusCalculator.Evaluate(Zones.Utc(2026, 3, 8, 5, 30), newYork, Config(9, 21, days: EveryDay));

            Assert.Equal(StatusChange.Opens, result.NextChange);
            Assert.Equal(new DateTime(2026, 3, 8, 9, 0, 0), result.NextChangeLocal);
            Assert.Equal(new TimeSpan(7, 30, 0), result.UntilNextChange);
        }

        [Fact]
        public void Countdown_is_real_elapsed_time_across_a_fall_back()
        {
            var newYork = TimeZoneInfo.FindSystemTimeZoneById(Zones.NewYork);

            // 00:30 local on Sunday 2026-11-01; clocks go back from 02:00 to 01:00 that night.
            var result = ActivityStatusCalculator.Evaluate(Zones.Utc(2026, 11, 1, 4, 30), newYork, Config(9, 21, days: EveryDay));

            Assert.Equal(new TimeSpan(9, 30, 0), result.UntilNextChange);
        }

        [Fact]
        public void Opening_time_inside_a_skipped_hour_moves_to_the_first_valid_time()
        {
            var newYork = TimeZoneInfo.FindSystemTimeZoneById(Zones.NewYork);

            // Opening at 02:30 does not exist on 2026-03-08; the first valid time is 03:00.
            var result = ActivityStatusCalculator.Evaluate(Zones.Utc(2026, 3, 8, 5, 30), newYork, Config(2.5, 12, days: EveryDay));

            Assert.Equal(Zones.Utc(2026, 3, 8, 7, 0), result.NextChangeUtc);
            Assert.Equal(new TimeSpan(1, 30, 0), result.UntilNextChange);
        }

        [Fact]
        public void No_business_days_means_always_closed_with_no_next_change()
        {
            var result = At(DayOfWeek.Wednesday, 12, 0, Config(9, 21, days: new DayOfWeek[0]));

            Assert.Equal(ActivityStatus.Closed, result.Status);
            Assert.Null(result.NextChange);
            Assert.Null(result.UntilNextChange);
        }

        [Fact]
        public void Same_inputs_give_the_same_result()
        {
            var first = At(DayOfWeek.Friday, 20, 15);
            var second = At(DayOfWeek.Friday, 20, 15);

            Assert.Equal(first.Status, second.Status);
            Assert.Equal(first.Reason, second.Reason);
            Assert.Equal(first.NextChange, second.NextChange);
            Assert.Equal(first.NextChangeUtc, second.NextChangeUtc);
        }

        [Fact]
        public void Status_follows_the_zone_wall_clock_not_the_instant()
        {
            var instant = Zones.Utc(2026, 11, 26, 13, 34);
            var london = TimeZoneInfo.FindSystemTimeZoneById(Zones.London);
            var losAngeles = TimeZoneInfo.FindSystemTimeZoneById(Zones.LosAngeles);
            var auckland = TimeZoneInfo.FindSystemTimeZoneById(Zones.Auckland);

            Assert.Equal(ActivityStatus.Open, ActivityStatusCalculator.Evaluate(instant, london, BusinessHoursConfig.Default).Status);
            Assert.Equal(ActivityStatus.Closed, ActivityStatusCalculator.Evaluate(instant, losAngeles, BusinessHoursConfig.Default).Status);
            Assert.Equal(ActivityStatus.Closed, ActivityStatusCalculator.Evaluate(instant, auckland, BusinessHoursConfig.Default).Status);
        }
    }
}
