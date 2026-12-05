namespace PuntoMed.Modules.Professionals.Domain;

/// <summary>
/// Perfil profesional dentro del módulo Professionals.
/// </summary>
public sealed class Professional
{
    public Guid Id { get; init; }
    public Guid UserId { get; init; }
    public Guid SpecialtyId { get; init; }
    public Guid EstablishmentId { get; init; }
    public string Name { get; init; } = string.Empty;
    public string Contact { get; init; } = string.Empty;
    public bool AcceptsPrivateCare { get; init; }
    public bool IsPublished { get; init; }
    public bool IsActive { get; init; } = true;
    public ICollection<ProfessionalCoverage> Coverages { get; init; } = new List<ProfessionalCoverage>();
}
