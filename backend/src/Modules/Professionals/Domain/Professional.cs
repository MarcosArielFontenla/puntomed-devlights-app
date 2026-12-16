namespace PuntoMed.Modules.Professionals.Domain;

/// <summary>
/// Perfil profesional dentro del módulo Professionals.
/// </summary>
public sealed class Professional
{
    public Guid Id { get; init; }
    public Guid UserId { get; init; }
    public Guid SpecialtyId { get; set; }
    public Guid EstablishmentId { get; set; }
    public string Name { get; init; } = string.Empty;
    public string? RegistrationNumber { get; private set; }
    public string? Jurisdiction { get; private set; }

    public void SetRegistration(string number, string jurisdiction)
    {
        RegistrationNumber = number.Trim();
        Jurisdiction = jurisdiction.Trim();
    }

    public string Contact { get; set; } = string.Empty;
    public bool AcceptsPrivateCare { get; set; }
    private bool isPublished;
    public bool IsPublished { get => isPublished; init => isPublished = value; }
    public bool IsActive { get; init; } = true;
    public ICollection<ProfessionalCoverage> Coverages { get; init; } = new List<ProfessionalCoverage>();

    public void SetPublished(bool published) => isPublished = published;

    public void UpdateOwnProfile(string contact, Guid specialtyId, Guid establishmentId, bool acceptsPrivateCare)
    {
        Contact = contact;
        SpecialtyId = specialtyId;
        EstablishmentId = establishmentId;
        AcceptsPrivateCare = acceptsPrivateCare;
    }
}
