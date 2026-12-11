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
        var (failure, professionalId, day) = await ResolveAsync(date, ct);
        if (failure is not null) return failure;
        var rows = await agenda.ForDayAsync(professionalId, day, ct);
        var names = await patients.GetAsync(rows.Select(a => a.PatientId).Distinct().ToArray(), ct);
        return Ok(rows.Select(a => new { a.Id, a.StartsAtUtc, a.Status, PatientName = names.GetValueOrDefault(a.PatientId) }));
    }

    // GET /api/appointments/me/agenda/totals?date=2030-06-12
    // Cantidad de turnos confirmados y cancelados de mi agenda en ese día: { confirmed, cancelled }.
    [HttpGet("totals")]
    [ProducesResponseType<AgendaTotals>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Totals([FromQuery] string date, CancellationToken ct)
    {
        var (failure, professionalId, day) = await ResolveAsync(date, ct);
        if (failure is not null) return failure;
        return Ok(await agenda.TotalsForDayAsync(professionalId, day, ct));
    }

    // Valida la fecha y resuelve el profesional desde la cuenta autenticada.
    private async Task<(IActionResult? Failure, Guid ProfessionalId, DateOnly Day)> ResolveAsync(string date, CancellationToken ct)
    {
        if (!DateOnly.TryParseExact(date, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var day)
            || day == DateOnly.MaxValue)
            return (Problem(statusCode: 400, title: "Elegí una fecha válida."), default, default);
        if (HttpContext.Features.Get<CurrentAccount>() is not { } account) return (Forbid(), default, default);
        var profile = await professionals.FindByUserIdAsync(account.UserId, ct);
        if (profile is null)
            return (Problem(statusCode: 404, title: "Tu cuenta todavía no tiene un perfil profesional vinculado."), default, default);
        return (null, profile.Id, day);
    }
}
