namespace PuntoMed.Modules.Directory.Application;

/// <summary>Ítem de catálogo (especialidades, coberturas).</summary>
public sealed record CatalogItemDto(int Id, string Name);

public sealed record LocalityDto(int Id, string Name, string Province);

/// <summary>Establecimiento con localidad, dirección y contacto (criterio de aceptación).</summary>
public sealed record EstablishmentDto(
    int Id,
    string Name,
    string Address,
    int LocalityId,
    string LocalityName,
    string Province,
    string Phone,
    string? Email
);
