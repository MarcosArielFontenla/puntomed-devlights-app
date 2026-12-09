namespace PuntoMed.Modules.Directory.Domain;

/// <summary>
/// Establecimiento de salud (clínica, centro médico, consultorios...).
/// </summary>
public class Establishment : IAdminCatalogEntry
{
    public Guid Id { get; set; }

    public string Name { get; set; } = string.Empty;

    public string Address { get; set; } = string.Empty;

    // Contacto
    public string Phone { get; set; } = string.Empty;
    public string? Email { get; set; }

    // Relación con la localidad 
    public Guid LocalityId { get; set; }
    public Locality Locality { get; set; } = null!;

    public bool IsActive { get; set; } = true;
}
