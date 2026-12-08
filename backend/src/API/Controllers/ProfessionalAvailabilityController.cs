using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PuntoMed.Modules.Scheduling.Application;

namespace PuntoMed.API.Controllers;

[ApiController]
[AllowAnonymous]
[ResponseCache(Location = ResponseCacheLocation.None, NoStore = true)]
[Route("api/professionals/{id:guid}/availability")]
public sealed class ProfessionalAvailabilityController(PublicAvailabilityService availability) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType<PublicAvailabilityResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<PublicAvailabilityResponse>> Get(
        Guid id,
        [FromQuery] int? days,
        CancellationToken cancellationToken)
    {
        var horizonDays = days ?? PublicAvailabilityService.DefaultHorizonDays;
        if (horizonDays < 1 || horizonDays > PublicAvailabilityService.MaxHorizonDays)
        {
            return BadRequest(new ValidationProblemDetails(new Dictionary<string, string[]>
            {
                ["days"] = [$"El horizonte de consulta debe estar entre 1 y {PublicAvailabilityService.MaxHorizonDays} días."],
            })
            {
                Status = StatusCodes.Status400BadRequest,
                Title = "Revisá los parámetros de consulta.",
            });
        }

        var response = await availability.GetAvailableSlotsAsync(id, horizonDays, cancellationToken);
        return response is null ? NotFound() : Ok(response);
    }
}
