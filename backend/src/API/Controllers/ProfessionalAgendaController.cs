using System.Globalization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PuntoMed.API.Authentication;
using PuntoMed.Modules.Appointments.Application;
using PuntoMed.Modules.Appointments.Domain;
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
        return Ok(rows.Select(a => new { a.Id, a.StartsAtUtc, a.Status, a.CanRecordAttendance,
            PatientName = names.GetValueOrDefault(a.PatientId) }));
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

    [HttpPatch("{id:guid}/attendance")]
    public async Task<IActionResult> RecordAttendance(Guid id, AttendanceInput input, CancellationToken ct)
    {
        var outcome = input.Status switch
        {
            nameof(AppointmentStatus.Completed) => AppointmentStatus.Completed,
            nameof(AppointmentStatus.NoShow) => AppointmentStatus.NoShow,
            _ => (AppointmentStatus?)null,
        };
        if (outcome is null) return Problem(statusCode: 400, title: "Elegí Atendido o Ausente.");

        var (failure, professionalId) = await ResolveProfessionalAsync(ct);
        if (failure is not null) return failure;

        return await agenda.RecordAttendanceAsync(professionalId, id, outcome.Value, ct) switch
        {
            AttendanceResult.Saved => NoContent(),
            AttendanceResult.Missing => Problem(statusCode: 404, title: "No encontramos ese turno en tu agenda."),
            _ => Problem(statusCode: 409, title: "Solo se puede registrar la atención de un turno confirmado que ya terminó."),
        };
    }

    // Valida la fecha y resuelve el profesional desde la cuenta autenticada.
    private async Task<(IActionResult? Failure, Guid ProfessionalId, DateOnly Day)> ResolveAsync(string date, CancellationToken ct)
    {
        if (!DateOnly.TryParseExact(date, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var day)
            || day == DateOnly.MaxValue)
            return (Problem(statusCode: 400, title: "Elegí una fecha válida."), default, default);
        var (failure, professionalId) = await ResolveProfessionalAsync(ct);
        return (failure, professionalId, day);
    }

    private async Task<(IActionResult? Failure, Guid ProfessionalId)> ResolveProfessionalAsync(CancellationToken ct)
    {
        if (HttpContext.Features.Get<CurrentAccount>() is not { } account) return (Forbid(), default);
        var profile = await professionals.FindByUserIdAsync(account.UserId, ct);
        if (profile is null)
            return (Problem(statusCode: 404, title: "Tu cuenta todavía no tiene un perfil profesional vinculado."), default);
        return (null, profile.Id);
    }
}

public sealed record AttendanceInput(string Status);
