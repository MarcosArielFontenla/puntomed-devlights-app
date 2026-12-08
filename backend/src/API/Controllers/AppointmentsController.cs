using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PuntoMed.API.Authentication;
using PuntoMed.Modules.Appointments.Application;
using PuntoMed.Modules.Identity.Application.Authentication;

namespace PuntoMed.API.Controllers;

[ApiController]
[Authorize(Policy = IdentityAuthentication.PatientOnly)]
[Route("api/appointments")]
public sealed class AppointmentsController(BookingService bookings) : ControllerBase
{
    [HttpPost]
    [ProducesResponseType<BookingConfirmation>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<BookingConfirmation>> Confirm(ConfirmAppointmentRequest request, CancellationToken cancellationToken)
    {
        if (HttpContext.Features.Get<CurrentAccount>()?.PatientId is not Guid patientId) return Forbid();
        if (request.ProfessionalId == Guid.Empty || request.StartsAtUtc == default)
            return Problem(statusCode: 400, title: "Elegí un profesional y un horario válido.");

        var confirmation = await bookings.ConfirmAsync(patientId, request.ProfessionalId, request.StartsAtUtc, cancellationToken);
        if (confirmation is null) return Problem(statusCode: 409, title: "El horario seleccionado ya no está disponible.");
        return StatusCode(StatusCodes.Status201Created, confirmation);
    }
}

public sealed record ConfirmAppointmentRequest(Guid ProfessionalId, DateTimeOffset StartsAtUtc);
