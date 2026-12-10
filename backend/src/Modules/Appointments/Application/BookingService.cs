using System.Data;
using Microsoft.EntityFrameworkCore;
using PuntoMed.Modules.Appointments.Domain;
using PuntoMed.Modules.Appointments.Infrastructure;

namespace PuntoMed.Modules.Appointments.Application;

public interface IBookableSlotLookup
{
    Task<DateTimeOffset?> FindEndAsync(Guid professionalId, DateTimeOffset startsAt, CancellationToken cancellationToken);
}

public sealed record BookingConfirmation(Guid Id, Guid ProfessionalId, DateTimeOffset StartsAtUtc, DateTimeOffset EndsAtUtc);

public sealed class BookingService(AppointmentsDbContext db, IBookableSlotLookup slots, TimeProvider clock)
{
    public async Task<BookingConfirmation?> ConfirmAsync(Guid patientId, Guid professionalId,
        DateTimeOffset startsAt, CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, cancellationToken);
        // Serializa las reservas del profesional entre instancias de la API. La consulta posterior
        // al bloqueo ve las reservas confirmadas por la transacción anterior.
        await db.Database.ExecuteSqlInterpolatedAsync(
            $"SELECT pg_advisory_xact_lock(hashtextextended({professionalId.ToString("D")}, 0))", cancellationToken);

        var end = await slots.FindEndAsync(professionalId, startsAt, cancellationToken);
        var now = clock.GetUtcNow();
        if (end is null || startsAt <= now) return null;

        var appointment = new Appointment(Guid.NewGuid(), patientId, professionalId, startsAt,
            end.Value, AppointmentStatus.Confirmed, now);
        db.Appointments.Add(appointment);
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return new BookingConfirmation(appointment.Id, professionalId, appointment.StartsAt, appointment.EndsAt);
    }
}
