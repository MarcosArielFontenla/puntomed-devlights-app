using System.Globalization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PuntoMed.API.Authentication;
using PuntoMed.API.Contracts.Scheduling;
using PuntoMed.Modules.Identity.Application.Authentication;
using PuntoMed.Modules.Scheduling.Application;
using PuntoMed.Modules.Scheduling.Domain;

namespace PuntoMed.API.Controllers;

[ApiController]
[Authorize(Policy = IdentityAuthentication.ProfessionalOnly)]
[ResponseCache(Location = ResponseCacheLocation.None, NoStore = true)]
[Route("api/scheduling/me/weekly-schedule")]
public sealed class WeeklyScheduleController(ProfessionalWeeklyScheduleService schedules) : ControllerBase
{
    private const string TimeFormat = "HH:mm";
    internal const string InvalidRequestTitle = "Revisá los datos del horario semanal.";
    internal const string InvalidRequestCode = "invalid_weekly_schedule";

    [HttpGet]
    public async Task<ActionResult<WeeklyScheduleResponse>> Get(CancellationToken cancellationToken)
    {
        if (HasOwnershipInput()) return Invalid("query", "El horario se determina por la cuenta autenticada.");
        return Respond(await schedules.GetAsync(GetUserId(), cancellationToken));
    }

    [HttpPut]
    public async Task<ActionResult<WeeklyScheduleResponse>> Put(ReplaceWeeklyScheduleRequest request, CancellationToken cancellationToken)
    {
        if (HasOwnershipInput()) return Invalid("query", "El horario se determina por la cuenta autenticada.");
        if (request.Intervals is null)
        {
            return Invalid("intervals", "Enviá la lista de franjas. Usá una lista vacía para borrar el horario.");
        }

        var intervals = new List<WorkingInterval>(request.Intervals.Length);
        for (var index = 0; index < request.Intervals.Length; index++)
        {
            var interval = request.Intervals[index];
            if (interval is null ||
                !TimeOnly.TryParseExact(interval.StartTime, TimeFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out var start) ||
                !TimeOnly.TryParseExact(interval.EndTime, TimeFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out var end))
            {
                return Invalid($"intervals[{index}]", "Ingresá los horarios en formato HH:mm.");
            }
            intervals.Add(new WorkingInterval(interval.DayOfWeek, start, end));
        }

        try
        {
            return Respond(await schedules.ReplaceAsync(GetUserId(), intervals, cancellationToken));
        }
        catch (InvalidWeeklyScheduleException)
        {
            return Invalid("intervals", "Usá días del 1 al 7 y franjas del mismo día que no se superpongan.");
        }
    }

    private Guid GetUserId() => HttpContext.Features.Get<CurrentAccount>()?.UserId
        ?? throw new InvalidOperationException("Authenticated account state is missing.");

    private bool HasOwnershipInput() =>
        Request.Query.ContainsKey("userId") || Request.Query.ContainsKey("professionalId");

    private ActionResult<WeeklyScheduleResponse> Respond(IReadOnlyList<WorkingInterval>? intervals)
    {
        if (intervals is null)
        {
            return Problem(statusCode: StatusCodes.Status403Forbidden,
                title: "No podés gestionar un horario con esta cuenta.",
                extensions: new Dictionary<string, object?> { ["code"] = "schedule_access_denied" });
        }

        return Ok(new WeeklyScheduleResponse("America/Argentina/Buenos_Aires", intervals.Select(interval =>
            new WeeklyIntervalDto(interval.DayOfWeek, interval.StartTime.ToString(TimeFormat, CultureInfo.InvariantCulture),
                interval.EndTime.ToString(TimeFormat, CultureInfo.InvariantCulture))).ToArray()));
    }

    private ActionResult<WeeklyScheduleResponse> Invalid(string field, string message) =>
        BadRequest(CreateValidationProblem(field, message));

    internal static ValidationProblemDetails CreateValidationProblem(string field, string message) =>
        new(new Dictionary<string, string[]> { [field] = [message] })
        {
            Status = StatusCodes.Status400BadRequest,
            Title = InvalidRequestTitle,
            Extensions = { ["code"] = InvalidRequestCode },
        };
}
