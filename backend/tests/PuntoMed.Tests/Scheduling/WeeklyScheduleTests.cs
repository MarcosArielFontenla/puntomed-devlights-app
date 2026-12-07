using PuntoMed.Modules.Scheduling.Domain;
using Xunit;

namespace PuntoMed.Tests.Scheduling;

public sealed class WeeklyScheduleTests
{
    private static readonly Guid ProfessionalId = Guid.NewGuid();

    [Theory]
    [InlineData(0)]
    [InlineData(8)]
    public void Rejects_out_of_range_iso_weekdays(int day) =>
        Assert.Throws<ArgumentOutOfRangeException>(() => WeeklySchedule.Create(ProfessionalId, [Interval(day, 7, 12)]));

    [Fact]
    public void Rejects_empty_professional_even_for_an_empty_week() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => WeeklySchedule.Create(Guid.Empty, []));

    [Theory]
    [InlineData(7, 7)]
    [InlineData(12, 7)]
    [InlineData(23, 1)]
    public void Rejects_equal_reversed_and_overnight_intervals(int start, int end) =>
        Assert.Throws<ArgumentException>(() => WeeklySchedule.Create(ProfessionalId, [Interval(1, start, end)]));

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Rejects_subminute_precision_at_either_boundary(bool atStart)
    {
        var interval = atStart
            ? new WorkingInterval(1, new TimeOnly(7, 0).Add(TimeSpan.FromTicks(1)), new TimeOnly(12, 0))
            : new WorkingInterval(1, new TimeOnly(7, 0), new TimeOnly(12, 0, 1));
        Assert.Throws<ArgumentException>(() => WeeklySchedule.Create(ProfessionalId, [interval]));
    }

    [Theory]
    [InlineData(7, 12)]
    [InlineData(11, 13)]
    [InlineData(8, 10)]
    public void Rejects_duplicate_partial_and_contained_overlaps(int start, int end) =>
        Assert.Throws<ArgumentException>(() =>
            WeeklySchedule.Create(ProfessionalId, [Interval(1, 7, 12), Interval(1, start, end)]));

    [Fact]
    public void Accepts_adjacent_intervals_and_orders_by_iso_day_then_start()
    {
        var schedule = WeeklySchedule.Create(ProfessionalId,
            [Interval(7, 7, 12), Interval(1, 12, 16), Interval(1, 16, 20), Interval(1, 7, 12)]);
        Assert.Equal(new[] { 1, 1, 1, 7 }, schedule.Select(interval => interval.DayOfWeek));
        Assert.Equal(new[] { 7, 12, 16, 7 }, schedule.Select(interval => interval.StartTime.Hour));
        Assert.All(schedule, interval =>
        {
            Assert.NotEqual(Guid.Empty, interval.Id);
            Assert.Equal(ProfessionalId, interval.ProfessionalId);
        });
        Assert.Equal(4, schedule.Select(interval => interval.Id).Distinct().Count());
    }

    [Fact]
    public void Accepts_an_empty_week() => Assert.Empty(WeeklySchedule.Create(ProfessionalId, []));

    [Fact]
    public void Reference_week_fits_96_complete_slots_without_crossing_interval_boundaries()
    {
        var intervals = Enumerable.Range(1, 5)
            .SelectMany(day => new[] { Interval(day, 7, 12), Interval(day, 16, 20) })
            .Append(Interval(6, 9, 12));
        var schedule = WeeklySchedule.Create(ProfessionalId, intervals);
        var slots = schedule.SelectMany(interval => CompleteSlots(interval).Select(slot => (Interval: interval, Slot: slot))).ToList();

        Assert.Equal(48d, schedule.Sum(interval => (interval.EndTime - interval.StartTime).TotalHours));
        Assert.Equal(96, slots.Count);
        foreach (var day in Enumerable.Range(1, 5))
        {
            var morning = slots.Where(entry => entry.Interval.DayOfWeek == day && entry.Interval.StartTime.Hour == 7)
                .Select(entry => entry.Slot).ToList();
            var afternoon = slots.Where(entry => entry.Interval.DayOfWeek == day && entry.Interval.StartTime.Hour == 16)
                .Select(entry => entry.Slot).ToList();
            Assert.Equal(10, morning.Count);
            Assert.Equal(8, afternoon.Count);
            Assert.Equal(18, slots.Count(entry => entry.Interval.DayOfWeek == day));
            Assert.Equal((new TimeOnly(11, 30), new TimeOnly(12, 0)), morning[^1]);
            Assert.Equal((new TimeOnly(19, 30), new TimeOnly(20, 0)), afternoon[^1]);
        }
        Assert.Equal(6, slots.Count(entry => entry.Interval.DayOfWeek == 6));
        Assert.DoesNotContain(slots, entry => entry.Interval.DayOfWeek == 7);
        Assert.DoesNotContain(slots, entry => entry.Interval.DayOfWeek <= 5 &&
            entry.Slot.Start < new TimeOnly(16, 0) && entry.Slot.End > new TimeOnly(12, 0));
        Assert.All(slots, entry => Assert.InRange(entry.Slot.End, entry.Interval.StartTime, entry.Interval.EndTime));
    }

    [Fact]
    public void A_non_aligned_closing_time_fits_no_partial_slot()
    {
        var interval = Assert.Single(WeeklySchedule.Create(ProfessionalId,
            [new WorkingInterval(1, new TimeOnly(23, 0), new TimeOnly(23, 59))]));
        Assert.Equal((new TimeOnly(23, 0), new TimeOnly(23, 30)), Assert.Single(CompleteSlots(interval)));
    }

    private static WorkingInterval Interval(int day, int start, int end) =>
        new(day, new TimeOnly(start, 0), new TimeOnly(end, 0));

    private static IEnumerable<(TimeOnly Start, TimeOnly End)> CompleteSlots(WorkingSchedule interval)
    {
        var duration = TimeSpan.FromMinutes(30);
        var start = interval.StartTime.ToTimeSpan();
        var end = interval.EndTime.ToTimeSpan();
        while (start + duration <= end)
        {
            yield return (TimeOnly.FromTimeSpan(start), TimeOnly.FromTimeSpan(start + duration));
            start += duration;
        }
    }
}
