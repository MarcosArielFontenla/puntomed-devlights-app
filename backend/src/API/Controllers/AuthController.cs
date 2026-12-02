using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using PuntoMed.API.Contracts.Auth;
using PuntoMed.API.Registration;
using PuntoMed.Modules.Identity.Application.Registration;

namespace PuntoMed.API.Controllers;

[ApiController]
[Route("api/auth")]
public sealed class AuthController(PatientRegistrationService registration, ILogger<AuthController> logger) : ControllerBase
{
    [HttpPost("register")]
    [AllowAnonymous]
    [EnableRateLimiting(RegistrationRateLimit.Policy)]
    [RegistrationBodyLimit]
    [Consumes("application/json")]
    [ProducesResponseType<PatientRegistrationResponse>(StatusCodes.Status201Created)]
    public async Task<IActionResult> Register(RegisterPatientRequest request, CancellationToken cancellationToken)
    {
        var result = await registration.RegisterAsync(request.DisplayName, request.Email, request.Password, cancellationToken);
        switch (result.Status)
        {
            case PatientRegistrationStatus.Created:
                return StatusCode(StatusCodes.Status201Created,
                    new PatientRegistrationResponse(result.UserId, result.PatientId));
            case PatientRegistrationStatus.Invalid:
                ModelState.AddModelError(result.Field!, result.Message!);
                return ValidationProblem(ModelState);
            case PatientRegistrationStatus.DuplicateEmail:
                return Problem(statusCode: StatusCodes.Status409Conflict, title: "El correo ya está registrado.",
                    extensions: new Dictionary<string, object?> { ["code"] = "email_already_registered" });
            case PatientRegistrationStatus.Unavailable:
                logger.LogWarning("Public registration requires the Patient role to be provisioned.");
                return Problem(statusCode: StatusCodes.Status503ServiceUnavailable,
                    title: "El registro no está disponible en este momento.");
            default:
                throw new InvalidOperationException("Unexpected registration result.");
        }
    }
}
