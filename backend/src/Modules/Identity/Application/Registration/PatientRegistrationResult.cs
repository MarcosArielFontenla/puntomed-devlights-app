namespace PuntoMed.Modules.Identity.Application.Registration;

public enum PatientRegistrationStatus { Created, Invalid, DuplicateEmail, Unavailable }

public sealed record PatientRegistrationResult(
    PatientRegistrationStatus Status,
    Guid UserId = default,
    Guid PatientId = default,
    string? Field = null,
    string? Message = null);
