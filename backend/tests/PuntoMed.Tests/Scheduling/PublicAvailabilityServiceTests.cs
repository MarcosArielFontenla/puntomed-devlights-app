using PuntoMed.Modules.Scheduling.Application;
using PuntoMed.Modules.Scheduling.Domain;
using Xunit;

namespace PuntoMed.Tests.Scheduling;

public sealed class PublicAvailabilityServiceTests
{
    private static readonly Guid ProfessionalId = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");

    [Fact]
    public async Task Generates_complete_30_minute_slots_and_omits_incomplete_tail()
    {
        // 2026-12-07 is Monday (DayOfWeek = 1 in Scheduling).
        var clock = new FixedTimeProvider(new DateTimeOffset(2026, 12, 7, 8, 0, 0, TimeSpan.FromHours(-3)));
        var service = CreateService(
            intervals: [new WorkingInterval(1, new TimeOnly(9, 0), new TimeOnly(10, 15))],
            clock: clock);

        var result = await service.GetAvailableSlotsAsync(ProfessionalId, horizonDays: 1);

        Assert.NotNull(result);
        Assert.Equal("America/Argentina/Buenos_Aires", result.TimeZone);
        var day = Assert.Single(result.Days);
        Assert.Equal(new DateOnly(2026, 12, 7), day.Date);
        Assert.Equal(["09:00", "09:30"], day.Slots.Select(s => s.LocalStartTime));
        Assert.Equal(["09:30", "10:00"], day.Slots.Select(s => s.LocalEndTime));
        Assert.Equal(new DateTimeOffset(2026, 12, 7, 12, 0, 0, TimeSpan.Zero), day.Slots[0].StartsAtUtc);
        Assert.Equal(new DateTimeOffset(2026, 12, 7, 12, 30, 0, TimeSpan.Zero), day.Slots[0].EndsAtUtc);
    }

    [Theory]
    [InlineData(8, 59, 59, new[] { "09:00", "09:30", "10:00", "10:30", "11:00", "11:30" })]
    [InlineData(9, 0, 0, new[] { "09:30", "10:00", "10:30", "11:00", "11:30" })]
    [InlineData(11, 29, 59, new[] { "11:30" })]
    [InlineData(11, 30, 0, new string[0])]
    public async Task Controlled_clock_enforces_opening_and_closing_boundaries(
        int hour,
        int minute,
        int second,
        string[] expectedLocalStarts)
    {
        var clock = new FixedTimeProvider(new DateTimeOffset(2026, 12, 7, hour, minute, second, TimeSpan.FromHours(-3)));
        var service = CreateService(
            intervals: [new WorkingInterval(1, new TimeOnly(9, 0), new TimeOnly(12, 0))],
            clock: clock);

        var result = await service.GetAvailableSlotsAsync(ProfessionalId, horizonDays: 1);

        Assert.NotNull(result);
        var actualStarts = result.Days.SelectMany(d => d.Slots).Select(s => s.LocalStartTime).ToArray();
        Assert.Equal(expectedLocalStarts, actualStarts);
    }

    [Fact]
    public async Task Two_intervals_on_same_day_do_not_duplicate_slots_and_omit_occupied()
    {
        var clock = new FixedTimeProvider(new DateTimeOffset(2026, 12, 7, 8, 0, 0, TimeSpan.FromHours(-3)));
        var occupiedStart = new DateTimeOffset(2026, 12, 7, 9, 30, 0, TimeSpan.FromHours(-3)).ToUniversalTime();
        var occupiedEnd = new DateTimeOffset(2026, 12, 7, 10, 0, 0, TimeSpan.FromHours(-3)).ToUniversalTime();

        var service = CreateService(
            intervals:
            [
                new WorkingInterval(1, new TimeOnly(9, 0), new TimeOnly(10, 0)),
                new WorkingInterval(1, new TimeOnly(10, 0), new TimeOnly(11, 0)),
            ],
            occupied: [new OccupiedTimeRange(occupiedStart, occupiedEnd)],
            clock: clock);

        var result = await service.GetAvailableSlotsAsync(ProfessionalId, horizonDays: 1);

        Assert.NotNull(result);
        var day = Assert.Single(result.Days);
        Assert.Equal(["09:00", "10:00", "10:30"], day.Slots.Select(s => s.LocalStartTime));
        Assert.Equal(day.Slots.Select(s => s.StartsAtUtc).Distinct().Count(), day.Slots.Count);
    }

    [Theory]
    [InlineData(DayOfWeek.Monday, 1)]
    [InlineData(DayOfWeek.Tuesday, 2)]
    [InlineData(DayOfWeek.Wednesday, 3)]
    [InlineData(DayOfWeek.Thursday, 4)]
    [InlineData(DayOfWeek.Friday, 5)]
    [InlineData(DayOfWeek.Saturday, 6)]
    [InlineData(DayOfWeek.Sunday, 7)]
    public void Maps_dotnet_DayOfWeek_to_scheduling_convention(DayOfWeek dotNetDay, int expectedSchedulingDay)
    {
        Assert.Equal(expectedSchedulingDay, PublicAvailabilityService.ToSchedulingDayOfWeek(dotNetDay));
    }

    [Fact]
    public async Task Returns_null_when_professional_is_not_publicly_available()
    {
        var clock = new FixedTimeProvider(new DateTimeOffset(2026, 12, 7, 8, 0, 0, TimeSpan.FromHours(-3)));
        var service = CreateService(
            intervals: [new WorkingInterval(1, new TimeOnly(9, 0), new TimeOnly(12, 0))],
            isPubliclyAvailable: false,
            clock: clock);

        var result = await service.GetAvailableSlotsAsync(ProfessionalId, horizonDays: 7);

        Assert.Null(result);
    }

    private static PublicAvailabilityService CreateService(
        IReadOnlyList<WorkingInterval> intervals,
        IReadOnlyList<OccupiedTimeRange>? occupied = null,
        bool isPubliclyAvailable = true,
        TimeProvider? clock = null) =>
        new(
            new InMemoryScheduleStore(intervals),
            new StubVisibilityLookup(isPubliclyAvailable),
            new StubOccupancyLookup(occupied ?? []),
            clock ?? TimeProvider.System);

    private sealed class InMemoryScheduleStore(IReadOnlyList<WorkingInterval> intervals) : IWeeklyScheduleStore
    {
        public Task<IReadOnlyList<WorkingInterval>> GetAsync(Guid professionalId, CancellationToken cancellationToken = default) =>
            Task.FromResult(intervals);

        public Task<IReadOnlyList<WorkingInterval>> ReplaceAsync(Guid professionalId, IEnumerable<WorkingInterval> replacement, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
    }

    private sealed class StubVisibilityLookup(bool available) : IPublicProfessionalVisibilityLookup
    {
        public Task<bool> IsPubliclyAvailableAsync(Guid professionalId, CancellationToken cancellationToken = default) =>
            Task.FromResult(available);
    }

    private sealed class StubOccupancyLookup(IReadOnlyList<OccupiedTimeRange> occupied) : IProfessionalOccupancyLookup
    {
        public Task<IReadOnlyList<OccupiedTimeRange>> GetOccupiedRangesAsync(
            Guid professionalId,
            DateTimeOffset fromUtc,
            DateTimeOffset toUtc,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(occupied);
    }

    private sealed class FixedTimeProvider(DateTimeOffset utcNow) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => utcNow.ToUniversalTime();
    }
}
