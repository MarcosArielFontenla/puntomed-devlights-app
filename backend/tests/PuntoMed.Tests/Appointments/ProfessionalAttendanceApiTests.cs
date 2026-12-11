using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.Extensions.DependencyInjection;
using PuntoMed.Modules.Appointments.Application;
using PuntoMed.Modules.Appointments.Domain;
using PuntoMed.Modules.Appointments.Infrastructure;
using Xunit;

namespace PuntoMed.Tests.Appointments;

public sealed partial class BookingApiTests
{
    [BookingPostgresFact]
    public async Task Only_the_professional_can_record_attendance_for_an_ended_confirmed_appointment()
    {
        await using var host = await StartAppointmentsHostAsync();
        using var client = host.CreateClient();
        await using var scope = host.Services.CreateAsyncScope();
        var services = scope.ServiceProvider;
        var own = await CreateProfessionalAccountAsync(client, services);
        var other = await CreateProfessionalAccountAsync(client, services);
        var patient = await RegisterPatientAsync(client);
        var db = services.GetRequiredService<AppointmentsDbContext>();
        var past = new DateTimeOffset(2020, 7, 10, 14, 0, 0, TimeSpan.Zero);
        var now = DateTimeOffset.UtcNow;

        Appointment Entry(Guid professionalId, DateTimeOffset start, AppointmentStatus status = AppointmentStatus.Confirmed) =>
            new(Guid.NewGuid(), patient.PatientId, professionalId, start, start.AddMinutes(30), status, start.AddDays(-1));
        var attended = Entry(own.Id, past);
        var missed = Entry(own.Id, past.AddHours(1));
        var cancelled = Entry(own.Id, past.AddHours(2), AppointmentStatus.Cancelled);
        var contested = Entry(own.Id, past.AddHours(3));
        var future = Entry(own.Id, now.AddDays(1));
        var inProgress = Entry(own.Id, now.AddMinutes(-15));
        var foreign = Entry(other.Id, past);
        db.AddRange(attended, missed, cancelled, contested, future, inProgress, foreign);
        await db.SaveChangesAsync();

        const string agenda = "/api/appointments/me/agenda";
        async Task<HttpStatusCode> Record(Guid id, string status, string? token)
        {
            using var request = new HttpRequestMessage(HttpMethod.Patch, $"{agenda}/{id}/attendance")
            {
                Content = JsonContent.Create(new { status }),
            };
            if (token is not null) request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
            using var response = await client.SendAsync(request);
            return response.StatusCode;
        }

        async Task<AttendanceAgendaRow[]> ReadAgenda()
        {
            using var response = await SendAsync(client, HttpMethod.Get, agenda + "?date=2020-07-10", own.Token);
            response.EnsureSuccessStatusCode();
            return (await response.Content.ReadFromJsonAsync<AttendanceAgendaRow[]>())!;
        }
        var before = await ReadAgenda();
        Assert.True(Assert.Single(before, row => row.Id == attended.Id).CanRecordAttendance);
        Assert.False(Assert.Single(before, row => row.Id == cancelled.Id).CanRecordAttendance);
        Assert.DoesNotContain(before, row => row.Id == foreign.Id);

        Assert.Equal(HttpStatusCode.Unauthorized, await Record(attended.Id, "Completed", null));
        Assert.Equal(HttpStatusCode.Forbidden, await Record(attended.Id, "Completed", patient.Token));
        Assert.Equal(HttpStatusCode.NotFound, await Record(foreign.Id, "Completed", own.Token));
        Assert.Equal(HttpStatusCode.NotFound, await Record(Guid.NewGuid(), "Completed", own.Token));
        Assert.Equal(HttpStatusCode.BadRequest, await Record(attended.Id, "Cancelled", own.Token));
        foreach (var unavailable in new[] { future, inProgress, cancelled })
            Assert.Equal(HttpStatusCode.Conflict, await Record(unavailable.Id, "NoShow", own.Token));

        Assert.Equal(HttpStatusCode.NoContent, await Record(attended.Id, "Completed", own.Token));
        Assert.Equal(HttpStatusCode.NoContent, await Record(attended.Id, "Completed", own.Token));
        Assert.Equal(HttpStatusCode.Conflict, await Record(attended.Id, "NoShow", own.Token));
        Assert.Equal(HttpStatusCode.NoContent, await Record(missed.Id, "NoShow", own.Token));
        var competing = await Task.WhenAll(
            Record(contested.Id, "Completed", own.Token),
            Record(contested.Id, "NoShow", own.Token));
        Assert.Single(competing, result => result == HttpStatusCode.NoContent);
        Assert.Single(competing, result => result == HttpStatusCode.Conflict);

        var after = await ReadAgenda();
        Assert.Contains(after, row => row.Id == attended.Id && row.Status == "Completed" && !row.CanRecordAttendance);
        Assert.Contains(after, row => row.Id == missed.Id && row.Status == "NoShow" && !row.CanRecordAttendance);
        Assert.All(after, row => Assert.False(row.CanRecordAttendance));

        using var totals = await SendAsync(client, HttpMethod.Get, agenda + "/totals?date=2020-07-10", own.Token);
        Assert.Equal(new Totals(0, 1), await totals.Content.ReadFromJsonAsync<Totals>());
        using var list = await SendAsync(client, HttpMethod.Get, "/api/appointments/me", patient.Token);
        var rows = (await list.Content.ReadFromJsonAsync<PatientRow[]>())!;
        Assert.Contains(rows, row => row.Id == attended.Id && row.Status == "Completed");
        Assert.Contains(rows, row => row.Id == missed.Id && row.Status == "NoShow");
        Assert.Contains(rows, row => row.Id == future.Id && row.Status == "Confirmed");
        Assert.Contains(rows, row => row.Id == foreign.Id && row.Status == "Confirmed");

        var occupied = await services.GetRequiredService<IAppointmentOccupancyReader>()
            .GetOccupiedAsync(own.Id, past, past.AddHours(4));
        Assert.Equal(new[] { attended.StartsAt, missed.StartsAt, contested.StartsAt }, occupied.Select(slot => slot.StartsAt));
    }

    private sealed record AttendanceAgendaRow(Guid Id, string Status, bool CanRecordAttendance);
}
