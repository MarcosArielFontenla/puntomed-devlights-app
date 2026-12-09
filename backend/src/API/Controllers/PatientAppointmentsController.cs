using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PuntoMed.API.Authentication;
using PuntoMed.Modules.Appointments.Application;
using PuntoMed.Modules.Identity.Application.Authentication;
using PuntoMed.Modules.Professionals.Application;

namespace PuntoMed.API.Controllers;

[ApiController]
[Authorize(Policy = IdentityAuthentication.PatientOnly)]
[Route("api/appointments/me")]
public sealed class PatientAppointmentsController(PatientAppointments appointments, ProfessionalNames professionals) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> List(CancellationToken ct)
    {
        if (HttpContext.Features.Get<CurrentAccount>()?.PatientId is not Guid patientId) return Forbid();
        var rows = await appointments.ListAsync(patientId, ct);
        var names = await professionals.GetAsync(rows.Select(a => a.ProfessionalId).Distinct().ToArray(), ct);
        return Ok(rows.Select(a => new { a.Id, a.StartsAtUtc, a.Status, ProfessionalName = names.GetValueOrDefault(a.ProfessionalId) }));
    }

    [HttpPost("{id:guid}/cancel")]
    public async Task<IActionResult> Cancel(Guid id, CancellationToken ct)
    {
        if (HttpContext.Features.Get<CurrentAccount>()?.PatientId is not Guid patientId) return Forbid();
        return await appointments.CancelAsync(patientId, id, ct) switch
        {
            CancellationResult.Cancelled => NoContent(),
            CancellationResult.Missing => NotFound(),
            _ => Problem(statusCode: 409, title: "El turno ya empezó y no se puede cancelar."),
        };
    }
}
