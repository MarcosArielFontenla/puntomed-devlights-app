using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using PuntoMed.Modules.Appointments.Domain;
using PuntoMed.Modules.Appointments.Infrastructure;
using PuntoMed.Modules.Identity.Infrastructure.Persistence;
using PuntoMed.Modules.Identity.Infrastructure.Provisioning;
using Xunit;

namespace PuntoMed.Tests.Appointments;

public sealed partial class BookingApiTests
{
    [BookingPostgresFact]
    public async Task Agenda_filters_own_profile_and_local_day_and_refreshes_status()
    {
        await using var host = await StartAppointmentsHostAsync();
        using var client = host.CreateClient();
        await using var scope = host.Services.CreateAsyncScope();
        var services = scope.ServiceProvider;
        async Task<(Guid Id, string Token)> ProfessionalAsync()
        {
            var email = $"agenda-{Guid.NewGuid():N}@example.test";
            var password = Guid.NewGuid().ToString("N");
            await services.GetRequiredService<IdentityProvisioner>().ProvisionAsync(new IdentityProvisioningOptions
            {
                Professional = new DemoAccountOptions { Email = email, Password = password }
            });
            var id = await services.GetRequiredService<IdentityDbContext>().Users.Where(u => u.Email == email).Select(u => u.Id).SingleAsync();
            var profile = await CreateProfileAsync(services, id);
            return (profile.Id, await LoginAsync(client, email, password));
        }
        var first = await ProfessionalAsync();
        var second = await ProfessionalAsync();
        var patient = await RegisterPatientAsync(client);
        var db = services.GetRequiredService<AppointmentsDbContext>();
        var midnight = new DateTimeOffset(2030, 6, 12, 3, 0, 0, TimeSpan.Zero);
        Appointment Entry(Guid professionalId, DateTimeOffset start) =>
            new(Guid.NewGuid(), patient.PatientId, professionalId, start, start.AddMinutes(30), AppointmentStatus.Confirmed, midnight.AddDays(-3));
        var early = Entry(first.Id, midnight);
        var late = Entry(first.Id, midnight.AddHours(23));
        var foreign = Entry(second.Id, midnight);
        db.AddRange(late, Entry(first.Id, midnight.AddDays(1)), early, Entry(first.Id, midnight.AddMinutes(-30)), foreign);
        await db.SaveChangesAsync();

        const string url = "/api/appointments/me/agenda?date=2030-06-12";
        using var guest = await SendAsync(client, HttpMethod.Get, url, null);
        Assert.Equal(HttpStatusCode.Unauthorized, guest.StatusCode);
        using var forbidden = await SendAsync(client, HttpMethod.Get, url, patient.Token);
        Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);
        using var invalid = await SendAsync(client, HttpMethod.Get, "/api/appointments/me/agenda?date=2030-02-31", first.Token);
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        async Task<AgendaRow[]> Load(string token, string path)
        {
            using var response = await SendAsync(client, HttpMethod.Get, path, token);
            response.EnsureSuccessStatusCode();
            return (await response.Content.ReadFromJsonAsync<AgendaRow[]>())!;
        }
        var own = await Load(first.Token, url + "&professionalId=" + second.Id);
        Assert.Equal(new[] { early.Id, late.Id }, own.Select(r => r.Id));
        Assert.All(own, r => { Assert.Equal("Paciente Demo", r.PatientName); Assert.Equal("Confirmed", r.Status); });
        Assert.Equal(foreign.Id, Assert.Single(await Load(second.Token, url)).Id);
        Assert.Empty(await Load(first.Token, "/api/appointments/me/agenda?date=2030-06-20"));
        await db.Appointments.Where(a => a.Id == late.Id)
            .ExecuteUpdateAsync(update => update.SetProperty(a => a.Status, AppointmentStatus.Cancelled));
        Assert.Equal("Cancelled", (await Load(first.Token, url))[1].Status);
    }

    private sealed record AgendaRow(Guid Id, string Status, string PatientName);
}
