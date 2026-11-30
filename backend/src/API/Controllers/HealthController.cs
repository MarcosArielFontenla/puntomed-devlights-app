using Microsoft.AspNetCore.Mvc;

namespace PuntoMed.API.Controllers;

[ApiController]
[Route("health")]
public sealed class HealthController : ControllerBase
{
    [HttpGet]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public HealthResponse Get() => new("ok");
}

public sealed record HealthResponse(string Status);
