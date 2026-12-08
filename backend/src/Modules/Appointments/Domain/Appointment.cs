namespace PuntoMed.Modules.Appointments.Domain;

/// <summary>
/// Turno reservado entre un paciente y un profesional, persistido con instantes UTC.
/// </summary>
public sealed class Appointment
{
    public Guid Id { get; private set; }
    public Guid PatientId { get; private set; }
    public Guid ProfessionalId { get; private set; }
    public DateTimeOffset StartsAt { get; private set; }
    public DateTimeOffset EndsAt { get; private set; }
    public AppointmentStatus Status { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }

    private Appointment()
    {
    }

    public Appointment(
        Guid id,
        Guid patientId,
        Guid professionalId,
        DateTimeOffset startsAt,
        DateTimeOffset endsAt,
        AppointmentStatus status,
        DateTimeOffset createdAt)
    {
        ArgumentOutOfRangeException.ThrowIfEqual(id, Guid.Empty);
        ArgumentOutOfRangeException.ThrowIfEqual(patientId, Guid.Empty);
        ArgumentOutOfRangeException.ThrowIfEqual(professionalId, Guid.Empty);

        var startsAtUtc = startsAt.ToUniversalTime();
        var endsAtUtc = endsAt.ToUniversalTime();
        if (startsAtUtc >= endsAtUtc)
        {
            throw new ArgumentException("Appointment end time must be after start time.", nameof(endsAt));
        }

        if (!Enum.IsDefined(status))
        {
            throw new ArgumentOutOfRangeException(nameof(status));
        }

        Id = id;
        PatientId = patientId;
        ProfessionalId = professionalId;
        StartsAt = startsAtUtc;
        EndsAt = endsAtUtc;
        Status = status;
        CreatedAt = createdAt.ToUniversalTime();
    }
}
