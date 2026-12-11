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
    public async Task Agenda_totals_count_only_the_authenticated_professionals_agenda_for_the_argentine_day()
    {
        await using var host = await StartAppointmentsHostAsync();
        using var client = host.CreateClient();
        await using var scope = host.Services.CreateAsyncScope();
        var services = scope.ServiceProvider;
        async Task<(Guid Id, string Token)> ProfessionalAsync()
        {
            var email = $"totals-{Guid.NewGuid():N}@example.test";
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
        var midnight = new DateTimeOffset(2030, 7, 10, 3, 0, 0, TimeSpan.Zero); // 00:00 ART
        Appointment Entry(Guid professionalId, DateTimeOffset start, AppointmentStatus status) =>
            new(Guid.NewGuid(), patient.PatientId, professionalId, start, start.AddMinutes(30), status, midnight.AddDays(-3));
        db.AddRange(
            Entry(first.Id, midnight, AppointmentStatus.Confirmed),
            Entry(first.Id, midnight.AddHours(4), AppointmentStatus.Confirmed),
            Entry(first.Id, midnight.AddHours(8), AppointmentStatus.Cancelled),
            Entry(first.Id, midnight.AddMinutes(-30), AppointmentStatus.Confirmed),   // día anterior: no cuenta
            Entry(first.Id, midnight.AddDays(1), AppointmentStatus.Cancelled),        // día siguiente: no cuenta
            Entry(second.Id, midnight, AppointmentStatus.Confirmed),
            Entry(second.Id, midnight.AddHours(1), AppointmentStatus.Cancelled),
            Entry(second.Id, midnight.AddHours(2), AppointmentStatus.Cancelled));
        await db.SaveChangesAsync();

        const string url = "/api/appointments/me/agenda/totals?date=2030-07-10";
        using var guest = await SendAsync(client, HttpMethod.Get, url, null);
        Assert.Equal(HttpStatusCode.Unauthorized, guest.StatusCode);
        using var forbidden = await SendAsync(client, HttpMethod.Get, url, patient.Token);
        Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);
        using var invalid = await SendAsync(client, HttpMethod.Get, "/api/appointments/me/agenda/totals?date=2030-02-31", first.Token);
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);

        async Task<Totals> Load(string token, string path)
        {
            using var response = await SendAsync(client, HttpMethod.Get, path, token);
            response.EnsureSuccessStatusCode();
            return (await response.Content.ReadFromJsonAsync<Totals>())!;
        }

        // Cada profesional ve solo sus cifras; un professionalId en la URL no cambia el resultado
        Assert.Equal(new Totals(2, 1), await Load(first.Token, url + "&professionalId=" + second.Id));
        Assert.Equal(new Totals(1, 2), await Load(second.Token, url));
        // Un día vacío devuelve ceros
        Assert.Equal(new Totals(0, 0), await Load(first.Token, "/api/appointments/me/agenda/totals?date=2030-07-20"));
        // Los totales coinciden con el listado de la misma agenda
        using var list = await SendAsync(client, HttpMethod.Get, "/api/appointments/me/agenda?date=2030-07-10", first.Token);
        var rows = (await list.Content.ReadFromJsonAsync<TotalsAgendaRow[]>())!;
        Assert.Equal(2, rows.Count(r => r.Status == "Confirmed"));
        Assert.Equal(1, rows.Count(r => r.Status == "Cancelled"));
    }

    private sealed record Totals(int Confirmed, int Cancelled);
    private sealed record TotalsAgendaRow(Guid Id, string Status);
}
