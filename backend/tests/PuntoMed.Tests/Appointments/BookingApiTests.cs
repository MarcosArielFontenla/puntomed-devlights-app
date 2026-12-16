using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using PuntoMed.API.Contracts.Auth;
using PuntoMed.Modules.Appointments.Application;
using PuntoMed.Modules.Appointments.Domain;
using PuntoMed.Modules.Appointments.Infrastructure;
using PuntoMed.Modules.Directory;
using PuntoMed.Modules.Directory.Infrastructure;
using PuntoMed.Modules.Identity.Infrastructure.Persistence;
using PuntoMed.Modules.Identity.Infrastructure.Provisioning;
using PuntoMed.Modules.Professionals.Domain;
using PuntoMed.Modules.Professionals.Infrastructure;
using PuntoMed.Modules.Scheduling.Application;
using PuntoMed.Modules.Scheduling.Domain;
using PuntoMed.Modules.Scheduling.Infrastructure;
using Xunit;

namespace PuntoMed.Tests.Appointments;

public sealed partial class BookingApiTests(FictionalJwtApiFactory factory) : IClassFixture<FictionalJwtApiFactory>
{
    internal const string ConnectionVariable = "PUNTOMED_BOOKING_API_TEST_CONNECTION";

    [BookingPostgresFact]
    public async Task Next_slot_matches_detail_and_skips_a_slot_taken_by_another_patient()
    {
        await using var host = await StartAppointmentsHostAsync();
        using var client = host.CreateClient();
        await using var scope = host.Services.CreateAsyncScope();
        var services = scope.ServiceProvider;
        var profile = await CreateProfileAsync(services, Guid.NewGuid());
        var empty = await CreateProfileAsync(services, Guid.NewGuid());
        await services.GetRequiredService<IWeeklyScheduleStore>().ReplaceAsync(profile.Id,
            Enumerable.Range(1, 7).Select(day => new WorkingInterval(day, new TimeOnly(10, 0), new TimeOnly(12, 0))));
        var detail = await client.GetFromJsonAsync<PublicAvailabilityResponse>($"/api/professionals/{profile.Id}/availability");
        var slots = detail!.Days.SelectMany(day => day.Slots).ToArray();
        const string path = "/api/professionals/next-availability";
        var next = await client.GetFromJsonAsync<Dictionary<Guid, DateTimeOffset?>>(path);
        Assert.Null(next![empty.Id]);
        Assert.Equal(slots[0].StartsAtUtc, next[profile.Id]);
        var patient = await RegisterPatientAsync(client);
        using var response = await PostBookingAsync(client, patient.Token, profile.Id, slots[0].StartsAtUtc);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var updated = await client.GetFromJsonAsync<Dictionary<Guid, DateTimeOffset?>>(path);
        Assert.Equal(slots[1].StartsAtUtc, updated![profile.Id]);
    }

    [BookingPostgresFact]
    public async Task Two_patients_confirming_the_same_slot_receive_one_receipt_and_one_conflict()
    {
        var connection = new NpgsqlConnectionStringBuilder(Environment.GetEnvironmentVariable(ConnectionVariable));
        if (connection.Host != "127.0.0.1" || connection.Port == 55432 || connection.Database != "puntomed_booking_api_test")
            throw new InvalidOperationException("Booking tests require a disposable local PostgreSQL database.");

        await using var host = factory.WithWebHostBuilder(builder =>
            builder.UseSetting("ConnectionStrings:DefaultConnection", connection.ConnectionString));
        using var client = host.CreateClient();
        await using var scope = host.Services.CreateAsyncScope();
        var services = scope.ServiceProvider;
        var directory = services.GetRequiredService<DirectoryDbContext>();
        var professionals = services.GetRequiredService<ProfessionalsDbContext>();
        var appointments = services.GetRequiredService<AppointmentsDbContext>();
        DbContext[] contexts = [directory, professionals, services.GetRequiredService<IdentityDbContext>(),
            services.GetRequiredService<SchedulingDbContext>(), appointments];
        foreach (var db in contexts)
        {
            Assert.Equal(connection.ConnectionString, db.Database.GetConnectionString());
            await db.Database.MigrateAsync();
        }
        await host.Services.SeedDirectoryDemoDataAsync();
        var demoPassword = Guid.NewGuid().ToString("N");
        var staffEmail = $"staff-{Guid.NewGuid():N}@example.test";
        await services.GetRequiredService<IdentityProvisioner>().ProvisionAsync(new IdentityProvisioningOptions
        {
            Professional = new DemoAccountOptions { Email = staffEmail, Password = demoPassword },
        });

        var profile = new Professional
        {
            Id = Guid.NewGuid(), UserId = Guid.NewGuid(), Name = "Profesional de prueba", IsPublished = true,
            Contact = "Contacto ficticio", AcceptsPrivateCare = true,
            SpecialtyId = await directory.Specialties.Where(s => s.IsActive).Select(s => s.Id).FirstAsync(),
            EstablishmentId = await directory.Establishments.Where(e => e.IsActive).Select(e => e.Id).FirstAsync(),
        };
        professionals.Add(profile);
        await professionals.SaveChangesAsync();
        await services.GetRequiredService<IWeeklyScheduleStore>().ReplaceAsync(profile.Id,
            Enumerable.Range(1, 7).Select(day => new WorkingInterval(day, new TimeOnly(10, 0), new TimeOnly(11, 0))));
        var availabilityUrl = $"/api/professionals/{profile.Id}/availability";
        var availability = await client.GetFromJsonAsync<PublicAvailabilityResponse>(availabilityUrl);
        var slots = availability!.Days[1].Slots;
        var start = slots[0].StartsAtUtc;
        var first = await RegisterPatientAsync(client);
        var second = await RegisterPatientAsync(client);
        Task<HttpResponseMessage> Book(string? token, DateTimeOffset time) => PostBookingAsync(client, token, profile.Id, time);

        using var guest = await Book(null, start);
        Assert.Equal(HttpStatusCode.Unauthorized, guest.StatusCode);
        using var staff = await Book(await LoginAsync(client, staffEmail, demoPassword), start);
        Assert.Equal(HttpStatusCode.Forbidden, staff.StatusCode);
        using var past = await Book(first.Token, start.AddDays(-15));
        using var offGrid = await Book(first.Token, start.AddMinutes(1));
        Assert.Equal(HttpStatusCode.Conflict, past.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, offGrid.StatusCode);

        // Retener la clave hasta ver dos sesiones esperando evita que el test pase con dos POST secuenciales.
        Task<HttpResponseMessage[]> race;
        await using (var gate = await appointments.Database.BeginTransactionAsync())
        {
            await appointments.Database.ExecuteSqlInterpolatedAsync(
                $"SELECT pg_advisory_xact_lock(hashtextextended({profile.Id.ToString("D")}, 0))");
            race = Task.WhenAll(Book(first.Token, start), Book(second.Token, start));
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
            while (await appointments.Database.SqlQueryRaw<int>("""
                SELECT count(*)::int AS "Value" FROM pg_locks
                WHERE locktype = 'advisory' AND NOT granted
                  AND database = (SELECT oid FROM pg_database WHERE datname = current_database())
                """).SingleAsync(timeout.Token) < 2)
            {
                await Task.Delay(20, timeout.Token);
            }
            await gate.CommitAsync();
        }
        var responses = await race;
        using var winner = Assert.Single(responses, r => r.StatusCode == HttpStatusCode.Created);
        using var loser = Assert.Single(responses, r => r.StatusCode == HttpStatusCode.Conflict);
        var receipt = await winner.Content.ReadFromJsonAsync<BookingConfirmation>();
        var stored = await appointments.Appointments.AsNoTracking().SingleAsync(a => a.ProfessionalId == profile.Id);
        Assert.Equal(winner == responses[0] ? first.PatientId : second.PatientId, stored.PatientId);
        Assert.Equal(AppointmentStatus.Confirmed, stored.Status);
        Assert.Equal(new BookingConfirmation(stored.Id, profile.Id, start, slots[0].EndsAtUtc), receipt);
        Assert.Equal((start, slots[0].EndsAtUtc), (stored.StartsAt, stored.EndsAt));
        var updated = await client.GetFromJsonAsync<PublicAvailabilityResponse>(availabilityUrl);
        Assert.DoesNotContain(updated!.Days.SelectMany(day => day.Slots), slot => slot.StartsAtUtc == start);
        Assert.Contains(updated.Days.SelectMany(day => day.Slots), slot => slot.StartsAtUtc == slots[1].StartsAtUtc);

        var establishment = directory.Establishments.Where(e => e.Id == profile.EstablishmentId);
        await establishment.ExecuteUpdateAsync(update => update.SetProperty(e => e.IsActive, false));
        try
        {
            using var inactive = await Book(first.Token, slots[1].StartsAtUtc);
            Assert.Equal(HttpStatusCode.Conflict, inactive.StatusCode);
        }
        finally
        {
            await establishment.ExecuteUpdateAsync(update => update.SetProperty(e => e.IsActive, true));
        }
        await professionals.Professionals.Where(p => p.Id == profile.Id)
            .ExecuteUpdateAsync(update => update.SetProperty(p => p.IsPublished, false));
        using var unpublished = await Book(first.Token, slots[1].StartsAtUtc);
        Assert.Equal(HttpStatusCode.Conflict, unpublished.StatusCode);
        Assert.Equal(stored.Id, await appointments.Appointments.Where(a => a.ProfessionalId == profile.Id).Select(a => a.Id).SingleAsync());
    }

    private static async Task<(Guid PatientId, string Token)> RegisterPatientAsync(HttpClient client)
    {
        var email = $"paciente-{Guid.NewGuid():N}@example.test";
        var password = Guid.NewGuid().ToString("N");
        using var response = await client.PostAsJsonAsync("/api/auth/register", new { displayName = "Paciente Demo", email, password });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var patient = await response.Content.ReadFromJsonAsync<PatientRegistrationResponse>();
        return (patient!.PatientId, await LoginAsync(client, email, password));
    }

    private static async Task<string> LoginAsync(HttpClient client, string email, string password)
    {
        using var response = await client.PostAsJsonAsync("/api/auth/login", new { email, password });
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<LoginResponse>())!.AccessToken;
    }

    private static async Task<HttpResponseMessage> PostBookingAsync(HttpClient client, string? token, Guid professionalId, DateTimeOffset startsAtUtc)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/appointments")
        {
            Content = JsonContent.Create(new { professionalId, startsAtUtc }),
        };
        if (token is not null) request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return await client.SendAsync(request);
    }

    private sealed class BookingPostgresFactAttribute : FactAttribute
    {
        public BookingPostgresFactAttribute()
        {
            if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable(ConnectionVariable)))
                Skip = "Requires disposable PostgreSQL for the booking API.";
        }
    }
}
