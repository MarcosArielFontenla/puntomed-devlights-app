namespace PuntoMed.Modules.Directory.Domain;

/// <summary>
/// Cobertura médica (obra social / prepaga). Solo es un catálogo informativo:
/// no se valida ninguna afiliación.
/// </summary>
public class Coverage : IAdminCatalogEntry
{
    public Guid Id { get; set; }

    public string Name { get; set; } = string.Empty;

    public bool IsActive { get; set; } = true;
}
