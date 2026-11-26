using System;
using System.Linq;
using Wbh.Core;
using Xunit;

namespace Wbh.Tests
{
    public class ZoneClockTests
    {
        private static readonly DateTime Thursday = Zones.Utc(2026, 11, 26, 13, 34);

        [Fact]
        public void Fake_clock_lets_a_test_set_the_instant_and_the_local_zone()
        {
            var clock = new FakeClock(Thursday, Zones.Helsinki);
            clock.UtcNow = Zones.Utc(2027, 1, 1, 0, 0);
            clock.SetLocalZone(Zones.London);

            Assert.Equal(Zones.Utc(2027, 1, 1, 0, 0), clock.UtcNow);
            Assert.Equal(Zones.London, clock.LocalZone.Id);
        }

        [Fact]
        public void Local_time_comes_from_the_system_zone()
        {
            var zones = new ZoneClock(new FakeClock(Thursday, Zones.Helsinki));

            var local = zones.GetLocal(Thursday);

            Assert.Equal(new DateTime(2026, 11, 26, 15, 34, 0), local.LocalTime);
            Assert.Equal(DayOfWeek.Thursday, local.DayOfWeek);
            Assert.Equal(TimeSpan.FromHours(2), local.UtcOffset);
            Assert.Equal(TimeSpan.Zero, local.DifferenceFromLocal);
        }

        [Fact]
        public void Zones_can_be_on_a_different_calendar_date()
        {
            var zones = new ZoneClock(new FakeClock(Thursday, Zones.Helsinki));

            var auckland = zones.Get(Zones.Auckland, Thursday)!;
            var losAngeles = zones.Get(Zones.LosAngeles, Thursday)!;

            Assert.Equal(new DateTime(2026, 11, 27, 2, 34, 0), auckland.LocalTime);
            Assert.Equal(DayOfWeek.Friday, auckland.DayOfWeek);
            Assert.Equal(1, auckland.DayOffsetFromLocal);
            Assert.Equal(new DateTime(2026, 11, 26, 5, 34, 0), losAngeles.LocalTime);
            Assert.Equal(DayOfWeek.Thursday, losAngeles.DayOfWeek);
            Assert.Equal(0, losAngeles.DayOffsetFromLocal);
        }

        [Fact]
        public void Daylight_saving_is_applied_per_zone_within_one_country()
        {
            var now = Zones.Utc(2026, 11, 26, 3, 0);
            var zones = new ZoneClock(new FakeClock(now, Zones.Helsinki));

            var sydney = zones.Get(Zones.Sydney, now)!;
            var brisbane = zones.Get(Zones.Brisbane, now)!;

            Assert.Equal(new TimeSpan(14, 0, 0), sydney.LocalTime.TimeOfDay);
            Assert.Equal(TimeSpan.FromHours(11), sydney.UtcOffset);
            Assert.Equal(new TimeSpan(13, 0, 0), brisbane.LocalTime.TimeOfDay);
            Assert.Equal(TimeSpan.FromHours(10), brisbane.UtcOffset);
        }

        [Fact]
        public void Offset_changes_across_a_daylight_saving_transition()
        {
            var zones = new ZoneClock(new FakeClock(Thursday, Zones.Helsinki));

            var before = zones.Get(Zones.NewYork, Zones.Utc(2026, 3, 8, 6, 59))!;
            var after = zones.Get(Zones.NewYork, Zones.Utc(2026, 3, 8, 7, 0))!;

            Assert.Equal(new DateTime(2026, 3, 8, 1, 59, 0), before.LocalTime);
            Assert.Equal(TimeSpan.FromHours(-5), before.UtcOffset);
            Assert.Equal(new DateTime(2026, 3, 8, 3, 0, 0), after.LocalTime);
            Assert.Equal(TimeSpan.FromHours(-4), after.UtcOffset);
        }

        [Fact]
        public void Difference_from_local_handles_half_hour_zones()
        {
            var zones = new ZoneClock(new FakeClock(Thursday, Zones.Helsinki));

            var adelaide = zones.Get(Zones.Adelaide, Thursday)!;

            Assert.Equal(new TimeSpan(8, 30, 0), adelaide.DifferenceFromLocal);
        }

        [Fact]
        public void Difference_is_zero_for_a_zone_with_the_local_offset()
        {
            var zones = new ZoneClock(new FakeClock(Thursday, Zones.Helsinki));

            // Same offset as Helsinki in November, but a different Windows zone.
            var kyiv = zones.Get("E. Europe Standard Time", Thursday)!;

            Assert.Equal(TimeSpan.Zero, kyiv.DifferenceFromLocal);
        }

        [Fact]
        public void Unknown_zones_are_skipped_and_the_rest_are_reported()
        {
            var zones = new ZoneClock(new FakeClock(Thursday, Zones.Helsinki));

            var result = zones.GetAll(new[] { Zones.London, "No Such Standard Time", Zones.Sydney }, Thursday);

            Assert.Null(zones.Get("No Such Standard Time", Thursday));
            Assert.Equal(new[] { Zones.London, Zones.Sydney }, result.Select(z => z.ZoneId).ToArray());
        }

        [Fact]
        public void A_system_time_zone_change_moves_the_local_reference_and_every_difference()
        {
            var clock = new FakeClock(Thursday, Zones.Helsinki);
            var zones = new ZoneClock(clock);
            var notified = 0;
            clock.Changed += (s, e) => notified++;

            var sydneyBefore = zones.Get(Zones.Sydney, Thursday)!;
            clock.SetLocalZone(Zones.London);
            var localAfter = zones.GetLocal(Thursday);
            var sydneyAfter = zones.Get(Zones.Sydney, Thursday)!;
            var newYorkAfter = zones.Get(Zones.NewYork, Thursday)!;

            Assert.Equal(1, notified);
            Assert.Equal(new TimeSpan(13, 34, 0), localAfter.LocalTime.TimeOfDay);
            Assert.Equal(TimeSpan.Zero, localAfter.UtcOffset);
            Assert.Equal(TimeSpan.FromHours(9), sydneyBefore.DifferenceFromLocal);
            Assert.Equal(TimeSpan.FromHours(11), sydneyAfter.DifferenceFromLocal);
            Assert.Equal(TimeSpan.FromHours(-5), newYorkAfter.DifferenceFromLocal);
        }

        [Fact]
        public void System_clock_reports_the_windows_zone_and_the_current_instant()
        {
            using (var clock = new SystemClock())
            {
                Assert.Equal(TimeZoneInfo.Local.Id, clock.LocalZone.Id);
                Assert.True((DateTime.UtcNow - clock.UtcNow).Duration() < TimeSpan.FromSeconds(5));
            }
        }
    }
}
