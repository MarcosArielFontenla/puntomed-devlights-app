using System.Text.Json.Serialization;
using PuntoMed.API.Registration;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PuntoMed.API.Authentication;
using PuntoMed.Modules.Professionals.Application;

namespace PuntoMed.API.Controllers;

[ApiController]
[Authorize(Policy = IdentityAuthentication.AdminOnly)]
[Route("api/admin/professionals")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class AdminProfessionalsController(ProfessionalPublicationService service) : ControllerBase
{
    [HttpPost]
    public async Task<IActionResult> Create(CreateProfessionalRequest request,
        [FromServices] AdminProfessionalCreation creation, CancellationToken ct)
    {
        var result = await creation.CreateAsync(request, ct);
        if (result.Duplicate) return Problem(statusCode: StatusCodes.Status409Conflict,
            detail: "Ese correo ya tiene una cuenta.");
        if (result.Profile is not null) return StatusCode(StatusCodes.Status201Created, result.Profile);
        ModelState.AddModelError(result.Field!, result.Error!);
        return ValidationProblem(ModelState);
    }

    [HttpPut("{id:guid}/registration")]
    public async Task<IActionResult> UpdateRegistration(Guid id, RegistrationRequest request, CancellationToken ct) =>
        await service.UpdateRegistrationAsync(id, request.RegistrationNumber, request.Jurisdiction, ct)
            ? NoContent() : NotFound();

    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<AdminProfessionalSummary>>> List(CancellationToken cancellationToken)
        => Ok(await service.ListAsync(cancellationToken));

    [HttpPatch("{id:guid}/publication")]
    public async Task<IActionResult> SetPublication(Guid id, UpdatePublicationRequest request, CancellationToken cancellationToken)
    {
        var result = await service.SetPublishedAsync(id, request.IsPublished, cancellationToken);
        return result switch
        {
            PublicationResult.Saved => NoContent(),
            PublicationResult.NotFound => NotFound(),
            PublicationResult.InactiveProfile => ConflictProblem("El perfil debe estar activo para publicarlo."),
            PublicationResult.InvalidCareOptions => ConflictProblem("Revisá las coberturas activas y la opción de atención particular."),
            PublicationResult.InvalidDirectoryReferences => ConflictProblem("Revisá la especialidad, el establecimiento y su localidad. Deben estar activos."),
            _ => throw new InvalidOperationException("Resultado de publicación desconocido.")
        };
    }

    private ObjectResult ConflictProblem(string detail) => Problem(title: "No se pudo publicar el perfil.",
        detail: detail, statusCode: StatusCodes.Status409Conflict);
}

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record UpdatePublicationRequest([property: JsonRequired] bool IsPublished);
