using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PuntoMed.Modules.Directory.Application;

namespace PuntoMed.API.Controllers;

/// <summary>
/// Búsqueda pública (sin sesión) de establecimientos. Controller aparte de DirectoryController
/// para no modificarlo; comparte el prefijo de ruta del directorio.
/// </summary>
[ApiController]
[AllowAnonymous]
[Route("api/directory/establishments/search")]
public sealed class EstablishmentSearchController(EstablishmentSearchService search) : ControllerBase
{
    // GET /api/directory/establishments/search?localityId=...&specialtyId=...&emergency24h=true
    // Ambos parámetros son opcionales y combinables. Un Guid mal formado => 400 automático
    // ([ApiController] valida el model binding). La ruta literal "search" no choca con
    // establishments/{id:guid} porque "search" no es un Guid.
    [HttpGet]
    [ProducesResponseType<IReadOnlyList<EstablishmentDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<IReadOnlyList<EstablishmentDto>>> Search(
        [FromQuery] Guid? localityId,
        [FromQuery] Guid? specialtyId,
        [FromQuery] bool? emergency24h, // true = solo centros que declaran guardia de 24 hs
        CancellationToken cancellationToken)
        => Ok(await search.SearchAsync(localityId, specialtyId, emergency24h == true, cancellationToken));
}
