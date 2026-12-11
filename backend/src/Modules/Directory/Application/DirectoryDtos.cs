namespace PuntoMed.Modules.Directory.Application;

/// <summary>
/// Ítem de catálogo (especialidades, coberturas).
/// </summary>
public sealed record CatalogItemDto(Guid Id, string Name);

public sealed record LocalityDto(Guid Id, string Name, string Province);

/// <summary>
/// Establecimiento con localidad, dirección y contacto (criterio de aceptación).
/// </summary>
public sealed record EstablishmentDto(
    Guid Id,
    string Name,
    string Address,
    Guid LocalityId,
    string LocalityName,
    string Province,
    string Phone,
    string? Email,
    // Guardia de 24 hs DECLARADA por el establecimiento
    bool HasEmergency24h = false,
    double? Latitude = null,
    double? Longitude = null
);
