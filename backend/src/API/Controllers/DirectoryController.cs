using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PuntoMed.Modules.Directory.Application;

namespace PuntoMed.API.Controllers;

/// <summary>
/// Consulta pública (sin sesión) de la oferta inicial.
/// El controller solo expone HTTP: la lógica vive en IDirectoryService.
/// </summary>
[ApiController]
[AllowAnonymous] // explícito: cuando llegue la autenticación global, este directorio sigue siendo público
[Route("api/directory")]
public class DirectoryController(IDirectoryService directory) : ControllerBase
{

    // GET /api/directory/localities
    [HttpGet("localities")]
    public async Task<ActionResult<IReadOnlyList<LocalityDto>>> GetLocalities(CancellationToken ct)
        => Ok(await directory.GetLocalitiesAsync(ct));

    // GET /api/directory/specialties
    [HttpGet("specialties")]
    public async Task<ActionResult<IReadOnlyList<CatalogItemDto>>> GetSpecialties(CancellationToken ct)
        => Ok(await directory.GetSpecialtiesAsync(ct));

    // GET /api/directory/coverages
    [HttpGet("coverages")]
    public async Task<ActionResult<IReadOnlyList<CatalogItemDto>>> GetCoverages(CancellationToken ct)
        => Ok(await directory.GetCoveragesAsync(ct));

    // GET /api/directory/establishments
    [HttpGet("establishments")]
    public async Task<ActionResult<IReadOnlyList<EstablishmentDto>>> GetEstablishments(CancellationToken ct)
        => Ok(await directory.GetEstablishmentsAsync(ct));

    // GET /api/directory/establishments/5
    [HttpGet("establishments/{id:int}")]
    [ProducesResponseType(typeof(EstablishmentDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<EstablishmentDto>> GetEstablishment(int id, CancellationToken ct)
    {
        var establishment = await directory.GetEstablishmentAsync(id, ct);

        // Inexistente o inactivo => 404
        return establishment is null ? NotFound() : Ok(establishment);
    }
}
