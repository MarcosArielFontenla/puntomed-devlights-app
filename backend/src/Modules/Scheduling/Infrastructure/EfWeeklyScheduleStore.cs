using System.Data;
using Microsoft.EntityFrameworkCore;
using PuntoMed.Modules.Scheduling.Application;
using PuntoMed.Modules.Scheduling.Domain;

namespace PuntoMed.Modules.Scheduling.Infrastructure;

internal sealed class EfWeeklyScheduleStore(SchedulingDbContext context) : IWeeklyScheduleStore, IWeeklyScheduleInitializer
{
    public async Task<IReadOnlyList<WorkingInterval>> GetAsync(Guid professionalId,
        CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfEqual(professionalId, Guid.Empty);
        return await ForProfessional(professionalId)
            .OrderBy(interval => interval.DayOfWeek)
            .ThenBy(interval => interval.StartTime)
            .Select(interval => new WorkingInterval(interval.DayOfWeek, interval.StartTime, interval.EndTime))
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<WorkingInterval>> ReplaceAsync(Guid professionalId, IEnumerable<WorkingInterval> intervals,
        CancellationToken cancellationToken = default)
    {
        var replacement = WeeklySchedule.Create(professionalId, intervals);

        await using var transaction = await context.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, cancellationToken);
        // La fila permanece al vaciar la semana y serializa también el primer guardado.
        await context.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO scheduling.schedule_owners ("ProfessionalId") VALUES ({professionalId})
            ON CONFLICT ("ProfessionalId") DO NOTHING
            """, cancellationToken);
        await context.Database.ExecuteSqlInterpolatedAsync($"""
            SELECT "ProfessionalId" FROM scheduling.schedule_owners WHERE "ProfessionalId" = {professionalId} FOR UPDATE
            """, cancellationToken);

        await ForProfessional(professionalId).ExecuteDeleteAsync(cancellationToken);
        context.WorkingSchedules.AddRange(replacement);
        try
        {
            await context.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }
        finally
        {
            foreach (var interval in replacement)
            {
                context.Entry(interval).State = EntityState.Detached;
            }
        }

        return replacement.Select(interval => new WorkingInterval(
            interval.DayOfWeek, interval.StartTime, interval.EndTime)).ToArray();
    }

    public async Task<bool> InitializeAsync(Guid professionalId, IEnumerable<WorkingInterval> intervals, CancellationToken ct)
    {
        var initial = WeeklySchedule.Create(professionalId, intervals);
        await using var transaction = await context.Database.BeginTransactionAsync(ct);
        var created = await context.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO scheduling.schedule_owners ("ProfessionalId") VALUES ({professionalId})
            ON CONFLICT ("ProfessionalId") DO NOTHING
            """, ct);
        if (created == 0) return false;

        context.WorkingSchedules.AddRange(initial);
        await context.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return true;
    }

    private IQueryable<WorkingSchedule> ForProfessional(Guid professionalId) =>
        context.WorkingSchedules.Where(interval => interval.ProfessionalId == professionalId);
}
