namespace PuntoMed.Modules.Directory.Domain;

/// <summary>
/// Especialidad médica.
/// </summary>
public class Specialty : IAdminCatalogEntry
{
    public Guid Id { get; set; }

    public string Name { get; set; } = string.Empty;

    public bool IsActive { get; set; } = true;
}
