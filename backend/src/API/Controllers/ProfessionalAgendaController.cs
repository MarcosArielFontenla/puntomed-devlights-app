using System.Globalization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PuntoMed.API.Authentication;
using PuntoMed.Modules.Appointments.Application;
using PuntoMed.Modules.Identity.Application.Authentication;
using PuntoMed.Modules.Identity.Application.Registration;
using PuntoMed.Modules.Professionals.Application;

namespace PuntoMed.API.Controllers;

[ApiController]
[Authorize(Policy = IdentityAuthentication.ProfessionalOnly)]
[Route("api/appointments/me/agenda")]
public sealed class ProfessionalAgendaController(ProfessionalAgenda agenda, IProfessionalStore professionals, PatientNames patients) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Get([FromQuery] string date, CancellationToken ct)
    {
        if (!DateOnly.TryParseExact(date, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var day)
            || day == DateOnly.MaxValue)
            return Problem(statusCode: 400, title: "Elegí una fecha válida.");
        if (HttpContext.Features.Get<CurrentAccount>() is not { } account) return Forbid();
        var profile = await professionals.FindByUserIdAsync(account.UserId, ct);
        if (profile is null) return Problem(statusCode: 404, title: "Tu cuenta todavía no tiene un perfil profesional vinculado.");
        var rows = await agenda.ForDayAsync(profile.Id, day, ct);
        var names = await patients.GetAsync(rows.Select(a => a.PatientId).Distinct().ToArray(), ct);
        return Ok(rows.Select(a => new { a.Id, a.StartsAtUtc, a.Status, PatientName = names.GetValueOrDefault(a.PatientId) }));
    }
}
