using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using PuntoMed.API.Authentication;
using PuntoMed.API.Contracts.Auth;
using PuntoMed.API.Registration;
using PuntoMed.Modules.Identity.Application.Registration;
using PuntoMed.Modules.Identity.Application.Authentication;

namespace PuntoMed.API.Controllers;

[ApiController]
[Route("api/auth")]
public sealed class AuthController(PatientRegistrationService registration, ILogger<AuthController> logger) : ControllerBase
{
    internal const string InvalidInputTitle = "Revisá los datos enviados.";

    [HttpPost("login")]
    [AllowAnonymous]
    [EnableRateLimiting(RegistrationRateLimit.LoginPolicy)]
    [AuthBodyLimit]
    [Consumes("application/json")]
    public async Task<ActionResult<LoginResponse>> Login(LoginRequest request, [FromServices] AccountLoginService login,
        [FromServices] AccessTokenIssuer tokens, CancellationToken cancellationToken)
    {
        var result = await login.LoginAsync(request.Email, request.Password, cancellationToken);
        if (result.Status == LoginStatus.Invalid)
        {
            ModelState.AddModelError(result.Field!, result.Field == "email"
                ? "Ingresá un correo electrónico válido de hasta 256 caracteres."
                : "Ingresá una contraseña de hasta 128 caracteres.");
            return ValidationProblem(title: InvalidInputTitle, modelStateDictionary: ModelState);
        }
        if (result.Status == LoginStatus.Rejected)
        {
            return Problem(statusCode: StatusCodes.Status401Unauthorized, title: IdentityAuthentication.InvalidCredentials);
        }
        return Ok(tokens.Issue(result.UserId, result.Role!));
    }

    [HttpGet("me")]
    [Authorize]
    public ActionResult<CurrentUserResponse> Me()
    {
        var account = HttpContext.Features.Get<CurrentAccount>()
            ?? throw new InvalidOperationException("Authenticated account state is missing.");
        return Ok(new CurrentUserResponse(account.UserId, account.Role, account.PatientId));
    }

    [HttpPost("register")]
    [AllowAnonymous]
    [EnableRateLimiting(RegistrationRateLimit.Policy)]
    [AuthBodyLimit]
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
                return ValidationProblem(title: InvalidInputTitle, modelStateDictionary: ModelState);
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
