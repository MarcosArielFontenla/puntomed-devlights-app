using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PuntoMed.API.Authentication;
using PuntoMed.Modules.Directory.Application;

namespace PuntoMed.API.Controllers;

[ApiController]
[Authorize(Policy = IdentityAuthentication.AdminOnly)]
[Route("api/admin/directory")]
public sealed class AdminDirectoryController(AdminDirectoryService directory) : ControllerBase
{
    [HttpGet]
    public Task<AdminDirectorySnapshot> List(CancellationToken ct) => directory.ListAsync(ct);

    [HttpPost("specialties")]
    [HttpPut("specialties/{id:guid}")]
    public async Task<IActionResult> Specialty([FromRoute] Guid? id, NamedCatalogInput input, CancellationToken ct) =>
        Respond(await directory.SaveSpecialtyAsync(id, input, ct), id is null);

    [HttpPost("coverages")]
    [HttpPut("coverages/{id:guid}")]
    public async Task<IActionResult> Coverage([FromRoute] Guid? id, NamedCatalogInput input, CancellationToken ct) =>
        Respond(await directory.SaveCoverageAsync(id, input, ct), id is null);

    [HttpPost("localities")]
    [HttpPut("localities/{id:guid}")]
    public async Task<IActionResult> Locality([FromRoute] Guid? id, LocalityInput input, CancellationToken ct) =>
        Respond(await directory.SaveLocalityAsync(id, input, ct), id is null);

    [HttpPost("establishments")]
    [HttpPut("establishments/{id:guid}")]
    public async Task<IActionResult> Establishment([FromRoute] Guid? id, EstablishmentInput input, CancellationToken ct) =>
        Respond(await directory.SaveEstablishmentAsync(id, input, ct), id is null);

    [HttpPatch("{catalog}/{id:guid}/status")]
    public async Task<IActionResult> Status(string catalog, Guid id, CatalogStatusInput input, CancellationToken ct) =>
        Respond(await directory.SetActiveAsync(catalog, id, input.IsActive!.Value, ct), false);

    private IActionResult Respond(CatalogWriteResult result, bool created) => result.Status switch
    {
        CatalogWriteStatus.Saved => StatusCode(created ? 201 : 200, new { result.Id }),
        CatalogWriteStatus.Missing => Problem(statusCode: 404, title: "No encontramos el registro solicitado."),
        CatalogWriteStatus.Duplicate => Problem(statusCode: 409, title: "Ya existe un registro con esos datos en el catálogo."),
        CatalogWriteStatus.InvalidLocality => Problem(statusCode: 400, title: "Seleccioná una localidad activa."),
        _ => throw new InvalidOperationException()
    };
}

public sealed record CatalogStatusInput([Required] bool? IsActive);
