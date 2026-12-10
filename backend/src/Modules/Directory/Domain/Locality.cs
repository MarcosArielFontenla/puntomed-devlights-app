namespace PuntoMed.Modules.Directory.Domain;

/// <summary>
/// Localidad donde puede estar un establecimiento.
/// </summary>
public class Locality : IAdminCatalogEntry
{
    public Guid Id { get; set; }

    public string Name { get; set; } = string.Empty;

    public string Province { get; set; } = string.Empty;

    public bool IsActive { get; set; } = true;
}
