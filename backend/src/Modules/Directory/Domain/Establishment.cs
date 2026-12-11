namespace PuntoMed.Modules.Directory.Domain;

/// <summary>
/// Establecimiento de salud.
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

    /// <summary>
    /// Indicador DECLARATIVO de guardia de 24 horas: lo carga el Admin y se muestra como dato
    /// ficticio de demostración. No es un estado en tiempo real ni implica atención garantizada.
    /// </summary>
    public bool HasEmergency24h { get; set; }

    public double? Latitude { get; set; }
    public double? Longitude { get; set; }

    public bool IsActive { get; set; } = true;
}
