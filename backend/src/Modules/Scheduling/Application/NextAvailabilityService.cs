using Microsoft.EntityFrameworkCore;
using PuntoMed.Modules.Scheduling.Domain;
using PuntoMed.Modules.Scheduling.Infrastructure;
using static PuntoMed.Modules.Scheduling.Application.PublicAvailabilityService;

namespace PuntoMed.Modules.Scheduling.Application;

public interface IBatchOccupancyLookup
{
    Task<ILookup<Guid, OccupiedTimeRange>> GetBatchAsync(Guid[] ids, DateTimeOffset from, DateTimeOffset to, CancellationToken ct);
}

public sealed class NextAvailabilityService(SchedulingDbContext db, IBatchOccupancyLookup occupancy, TimeProvider clock)
{
    public async Task<Dictionary<Guid, DateTimeOffset?>> ForPublishedAsync(Guid[] ids, CancellationToken ct)
    {
        if (ids.Length == 0) return [];
        var now = clock.GetUtcNow();
        var today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeBySystemTimeZoneId(now, TimeZoneId).DateTime);
        var rows = await db.WorkingSchedules.AsNoTracking().Where(s => ids.Contains(s.ProfessionalId))
            .Select(s => new { s.ProfessionalId, s.DayOfWeek, s.StartTime, s.EndTime }).ToListAsync(ct);
        var schedules = rows.ToLookup(s => s.ProfessionalId, s => new WorkingInterval(s.DayOfWeek, s.StartTime, s.EndTime));
        var taken = await occupancy.GetBatchAsync(ids, ToUtc(today, TimeOnly.MinValue),
            ToUtc(today.AddDays(DefaultHorizonDays), TimeOnly.MinValue), ct);
        return ids.ToDictionary(id => id, id => AvailableDays(schedules[id], taken[id].ToArray(), now, today,
            DefaultHorizonDays).FirstOrDefault()?.Slots[0].StartsAtUtc);
    }
}
