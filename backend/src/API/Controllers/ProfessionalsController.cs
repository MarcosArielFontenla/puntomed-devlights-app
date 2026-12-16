using PuntoMed.Modules.Scheduling.Application;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using PuntoMed.API.Authentication;
using PuntoMed.API.Contracts.Professionals;
using PuntoMed.Modules.Identity.Application.Authentication;
using PuntoMed.Modules.Professionals.Application;

namespace PuntoMed.API.Controllers;

[ApiController]
[Route("api/professionals")]
public sealed class ProfessionalsController(
    PublicProfessionalProfileService profileService,
    OwnProfessionalProfileService ownProfileService) : ControllerBase
{
    [AllowAnonymous]
    [ResponseCache(Location = ResponseCacheLocation.None, NoStore = true)]
    [HttpGet("next-availability")]
    public async Task<IActionResult> Next([FromServices] PublicProfessionalSearch search,
        [FromServices] NextAvailabilityService availability, [FromQuery] Guid? localityId,
        [FromQuery] Guid? specialtyId, [FromQuery] Guid? coverageId, [FromQuery] Guid? establishmentId, CancellationToken ct)
    {
        var profiles = await search.SearchAsync(localityId, specialtyId, coverageId, ct, establishmentId);
        return Ok(await availability.ForPublishedAsync(profiles.Select(p => p.Id).ToArray(), ct));
    }

    [HttpGet("search")]
    [AllowAnonymous]
    public async Task<ActionResult<IReadOnlyList<ProfessionalSearchResult>>> Search([FromServices] PublicProfessionalSearch search,
        [FromQuery] Guid? localityId, [FromQuery] Guid? specialtyId, [FromQuery] Guid? coverageId,
        [FromQuery] Guid? establishmentId, CancellationToken ct)
    {
        if (Request.Query.TryGetValue(nameof(establishmentId), out var values) &&
            (values.Count != 1 || establishmentId is null))
        {
            ModelState.AddModelError(nameof(establishmentId), "Ingresá un único ID de establecimiento válido.");
            return ValidationProblem(ModelState);
        }
        return Ok(await search.SearchAsync(localityId, specialtyId, coverageId, ct, establishmentId));
    }

    [HttpGet("{id:guid}")]
    [AllowAnonymous]
    [ProducesResponseType<PublicProfessionalProfileResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetPublicProfile(Guid id, CancellationToken cancellationToken)
    {
        var profile = await profileService.GetByIdAsync(id, cancellationToken);
        return profile is null ? NotFound() : Ok(profile);
    }

    [HttpGet("me")]
    [Authorize(Policy = IdentityAuthentication.ProfessionalOnly)]
    [ProducesResponseType<OwnProfessionalProfileResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetOwnProfile(CancellationToken cancellationToken)
    {
        var account = HttpContext.Features.Get<CurrentAccount>()
            ?? throw new InvalidOperationException("Authenticated account state is missing.");

        var profile = await ownProfileService.GetByUserIdAsync(account.UserId, cancellationToken);
        return profile is null ? NotFound() : Ok(profile);
    }

    [HttpPut("me")]
    [Authorize(Policy = IdentityAuthentication.ProfessionalOnly)]
    [Consumes("application/json")]
    [ProducesResponseType<OwnProfessionalProfileResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> UpdateOwnProfile(
        UpdateOwnProfessionalProfileRequest request,
        CancellationToken cancellationToken)
    {
        var account = HttpContext.Features.Get<CurrentAccount>()
            ?? throw new InvalidOperationException("Authenticated account state is missing.");

        var command = new UpdateOwnProfessionalProfileCommand(
            request.Contact,
            request.SpecialtyId,
            request.EstablishmentId,
            request.AcceptsPrivateCare,
            request.CoverageIds ?? []);

        var result = await ownProfileService.UpdateByUserIdAsync(account.UserId, command, cancellationToken);
        return result.Status switch
        {
            UpdateOwnProfessionalProfileStatus.Updated => Ok(result.Profile),
            UpdateOwnProfessionalProfileStatus.NotFound => NotFound(),
            UpdateOwnProfessionalProfileStatus.ValidationFailed => BadRequest(
                new ValidationProblemDetails(new Dictionary<string, string[]>(result.Errors!))
                {
                    Status = StatusCodes.Status400BadRequest,
                    Title = "Revisá los datos del perfil."
                }),
            _ => throw new InvalidOperationException("Unexpected update result.")
        };
    }
}
