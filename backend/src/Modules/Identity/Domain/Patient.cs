namespace PuntoMed.Modules.Identity.Domain;

public sealed class Patient
{
    public Patient(Guid userId, string displayName)
    {
        if (userId == Guid.Empty)
        {
            throw new ArgumentException("El identificador de usuario es obligatorio.", nameof(userId));
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(displayName);

        Id = Guid.NewGuid();
        UserId = userId;
        DisplayName = displayName.Trim();
    }

    public Guid Id { get; private set; }
    public Guid UserId { get; private set; }
    public string DisplayName { get; private set; }
}
