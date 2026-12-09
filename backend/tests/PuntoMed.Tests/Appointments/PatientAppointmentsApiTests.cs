using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using PuntoMed.Modules.Appointments.Application;
using PuntoMed.Modules.Appointments.Domain;
using PuntoMed.Modules.Appointments.Infrastructure;
using PuntoMed.Modules.Scheduling.Application;
using PuntoMed.Modules.Scheduling.Domain;
using Xunit;

namespace PuntoMed.Tests.Appointments;

public sealed partial class BookingApiTests
{
    [BookingPostgresFact]
    public async Task Only_owner_can_cancel_future_booking_and_retry_preserves_the_rebooked_slot()
    {
        await using var host = await StartAppointmentsHostAsync();
        using var client = host.CreateClient();
        await using var scope = host.Services.CreateAsyncScope();
        var services = scope.ServiceProvider;
        var profile = await CreateProfileAsync(services, Guid.NewGuid());
        await services.GetRequiredService<IWeeklyScheduleStore>().ReplaceAsync(profile.Id,
            Enumerable.Range(1, 7).Select(day => new WorkingInterval(day, new TimeOnly(10, 0), new TimeOnly(11, 0))));
        var availabilityUrl = $"/api/professionals/{profile.Id}/availability";
        var availability = await client.GetFromJsonAsync<PublicAvailabilityResponse>(availabilityUrl);
        var slot = availability!.Days[1].Slots[0];
        var owner = await RegisterPatientAsync(client);
        var other = await RegisterPatientAsync(client);
        using var booked = await PostBookingAsync(client, owner.Token, profile.Id, slot.StartsAtUtc);
        var receipt = await booked.Content.ReadFromJsonAsync<BookingConfirmation>();
        var db = services.GetRequiredService<AppointmentsDbContext>();
        var past = new Appointment(Guid.NewGuid(), owner.PatientId, profile.Id, slot.StartsAtUtc.AddDays(-20),
            slot.EndsAtUtc.AddDays(-20), AppointmentStatus.Confirmed, slot.StartsAtUtc.AddDays(-21));
        db.Add(past);
        await db.SaveChangesAsync();

        const string list = "/api/appointments/me";
        Task<HttpResponseMessage> Cancel(Guid id, string token) => SendAsync(client, HttpMethod.Post, $"{list}/{id}/cancel", token);
        using var anonymous = await SendAsync(client, HttpMethod.Get, list, null);
        Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);
        using var otherList = await SendAsync(client, HttpMethod.Get, list + "?patientId=" + owner.PatientId, other.Token);
        Assert.Empty((await otherList.Content.ReadFromJsonAsync<PatientRow[]>())!);
        using var foreign = await Cancel(receipt!.Id, other.Token);
        Assert.Equal(HttpStatusCode.NotFound, foreign.StatusCode);
        using var old = await Cancel(past.Id, owner.Token);
        Assert.Equal(HttpStatusCode.Conflict, old.StatusCode);
        using var cancelled = await Cancel(receipt.Id, owner.Token);
        Assert.Equal(HttpStatusCode.NoContent, cancelled.StatusCode);
        var released = await client.GetFromJsonAsync<PublicAvailabilityResponse>(availabilityUrl);
        Assert.Contains(released!.Days.SelectMany(day => day.Slots), s => s.StartsAtUtc == slot.StartsAtUtc);
        using var newBooking = await PostBookingAsync(client, other.Token, profile.Id, slot.StartsAtUtc);
        Assert.Equal(HttpStatusCode.Created, newBooking.StatusCode);
        using var retry = await Cancel(receipt.Id, owner.Token);
        Assert.Equal(HttpStatusCode.NoContent, retry.StatusCode);
        using var ownList = await SendAsync(client, HttpMethod.Get, list, owner.Token);
        var rows = (await ownList.Content.ReadFromJsonAsync<PatientRow[]>())!;
        Assert.Equal(2, rows.Length);
        Assert.Contains(rows, a => a.Id == receipt.Id && a.Status == "Cancelled" && a.ProfessionalName == profile.Name);
        Assert.Contains(rows, a => a.Id == past.Id && a.Status == "Confirmed");
        Assert.True(await db.Appointments.AnyAsync(a => a.PatientId == other.PatientId && a.Status == AppointmentStatus.Confirmed));
    }

    private sealed record PatientRow(Guid Id, string Status, string ProfessionalName);
}
