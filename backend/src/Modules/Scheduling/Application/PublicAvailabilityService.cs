using System.Globalization;
using PuntoMed.Modules.Scheduling.Domain;

namespace PuntoMed.Modules.Scheduling.Application;

public sealed class PublicAvailabilityService(
    IWeeklyScheduleStore scheduleStore,
    IPublicProfessionalVisibilityLookup visibilityLookup,
    IProfessionalOccupancyLookup occupancyLookup,
    TimeProvider timeProvider)
{
    public const string TimeZoneId = "America/Argentina/Buenos_Aires";
    public const int DefaultHorizonDays = 14;
    public const int MaxHorizonDays = 30;
    private static readonly TimeSpan SlotDuration = TimeSpan.FromMinutes(30);
    private static readonly TimeZoneInfo ArgentinaTimeZone = TimeZoneInfo.FindSystemTimeZoneById(TimeZoneId);

    public async Task<PublicAvailabilityResponse?> GetAvailableSlotsAsync(
        Guid professionalId,
        int horizonDays = DefaultHorizonDays,
        CancellationToken cancellationToken = default)
    {
        if (professionalId == Guid.Empty)
        {
            return null;
        }

        if (horizonDays < 1 || horizonDays > MaxHorizonDays)
        {
            throw new ArgumentOutOfRangeException(nameof(horizonDays), $"Horizon must be between 1 and {MaxHorizonDays} days.");
        }

        if (!await visibilityLookup.IsPubliclyAvailableAsync(professionalId, cancellationToken))
        {
            return null;
        }

        var intervals = await scheduleStore.GetAsync(professionalId, cancellationToken);
        if (intervals.Count == 0)
        {
            return new PublicAvailabilityResponse(professionalId, TimeZoneId, []);
        }

        var nowUtc = timeProvider.GetUtcNow().ToUniversalTime();
        var nowLocal = TimeZoneInfo.ConvertTime(nowUtc, ArgentinaTimeZone);
        var startDate = DateOnly.FromDateTime(nowLocal.DateTime);
        var endDateExclusive = startDate.AddDays(horizonDays);

        var windowStartUtc = ToUtc(startDate, TimeOnly.MinValue);
        var windowEndUtc = ToUtc(endDateExclusive, TimeOnly.MinValue);
        var occupiedRanges = await occupancyLookup.GetOccupiedRangesAsync(
            professionalId,
            windowStartUtc,
            windowEndUtc,
            cancellationToken);

        return new PublicAvailabilityResponse(professionalId, TimeZoneId,
            AvailableDays(intervals, occupiedRanges, nowUtc, startDate, horizonDays).ToList());
    }

    internal static IEnumerable<AvailableDay> AvailableDays(IEnumerable<WorkingInterval> intervals,
        IReadOnlyList<OccupiedTimeRange> occupiedRanges, DateTimeOffset nowUtc, DateOnly startDate, int horizonDays)
    {
        var intervalsByDay = intervals
            .GroupBy(interval => interval.DayOfWeek)
            .ToDictionary(
                group => group.Key,
                group => group.OrderBy(i => i.StartTime).ToArray());

        for (var offset = 0; offset < horizonDays; offset++)
        {
            var date = startDate.AddDays(offset);
            var schedulingDayOfWeek = ToSchedulingDayOfWeek(date.DayOfWeek);
            if (!intervalsByDay.TryGetValue(schedulingDayOfWeek, out var dayIntervals))
            {
                continue;
            }

            var daySlots = BuildDaySlots(date, dayIntervals, nowUtc, occupiedRanges);
            if (daySlots.Count > 0)
            {
                yield return new AvailableDay(date, daySlots);
            }
        }
    }

    private static List<AvailableSlot> BuildDaySlots(
        DateOnly date,
        IReadOnlyList<WorkingInterval> dayIntervals,
        DateTimeOffset nowUtc,
        IReadOnlyList<OccupiedTimeRange> occupiedRanges)
    {
        var slots = new List<AvailableSlot>();
        var seenStarts = new HashSet<DateTimeOffset>();

        foreach (var interval in dayIntervals)
        {
            var cursor = interval.StartTime.ToTimeSpan();
            var limit = interval.EndTime.ToTimeSpan();

            while (cursor + SlotDuration <= limit)
            {
                var localStart = TimeOnly.FromTimeSpan(cursor);
                var localEnd = TimeOnly.FromTimeSpan(cursor + SlotDuration);
                var slotStartUtc = ToUtc(date, localStart);
                var slotEndUtc = ToUtc(date, localEnd);

                // Regla única: se omiten slots cuyo inicio ya pasó o coincide con el instante actual.
                if (slotStartUtc > nowUtc &&
                    !IsOccupied(slotStartUtc, slotEndUtc, occupiedRanges) &&
                    seenStarts.Add(slotStartUtc))
                {
                    slots.Add(new AvailableSlot(
                        slotStartUtc,
                        slotEndUtc,
                        localStart.ToString("HH:mm", CultureInfo.InvariantCulture),
                        localEnd.ToString("HH:mm", CultureInfo.InvariantCulture)));
                }

                cursor += SlotDuration;
            }
        }

        return slots;
    }

    private static bool IsOccupied(
        DateTimeOffset slotStartUtc,
        DateTimeOffset slotEndUtc,
        IReadOnlyList<OccupiedTimeRange> occupiedRanges)
    {
        for (var i = 0; i < occupiedRanges.Count; i++)
        {
            var occupied = occupiedRanges[i];
            if (slotStartUtc < occupied.EndsAt && slotEndUtc > occupied.StartsAt)
            {
                return true;
            }
        }

        return false;
    }

    internal static DateTimeOffset ToUtc(DateOnly date, TimeOnly time)
    {
        var unspecified = date.ToDateTime(time, DateTimeKind.Unspecified);
        var offset = ArgentinaTimeZone.GetUtcOffset(unspecified);
        return new DateTimeOffset(unspecified, offset).ToUniversalTime();
    }

    public static int ToSchedulingDayOfWeek(DayOfWeek dayOfWeek) =>
        ((int)dayOfWeek + 6) % 7 + 1;
}
