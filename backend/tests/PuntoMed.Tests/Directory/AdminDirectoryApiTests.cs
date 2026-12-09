using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using PuntoMed.API.Contracts.Auth;
using PuntoMed.Modules.Appointments.Domain;
using PuntoMed.Modules.Appointments.Infrastructure;
using PuntoMed.Modules.Directory;
using PuntoMed.Modules.Directory.Application;
using PuntoMed.Modules.Directory.Infrastructure;
using PuntoMed.Modules.Identity.Infrastructure.Persistence;
using PuntoMed.Modules.Identity.Infrastructure.Provisioning;
using PuntoMed.Modules.Professionals.Domain;
using PuntoMed.Modules.Professionals.Infrastructure;
using PuntoMed.Modules.Scheduling.Application;
using PuntoMed.Modules.Scheduling.Domain;
using PuntoMed.Modules.Scheduling.Infrastructure;
using Xunit;

namespace PuntoMed.Tests.Directory;

public sealed class AdminDirectoryApiTests(FictionalJwtApiFactory factory) : IClassFixture<FictionalJwtApiFactory>
{
    private const string Base = "/api/admin/directory";
    private const string ConnectionVariable = "PUNTOMED_ADMIN_DIRECTORY_TEST_CONNECTION";

    [Fact]
    public async Task Anonymous_requests_cannot_read_or_modify_admin_catalogs()
    {
        using var client = factory.CreateClient();
        using var read = await client.GetAsync(Base);
        using var write = await client.PostAsJsonAsync(Base + "/coverages", new { name = "Demo" });
        Assert.Equal(HttpStatusCode.Unauthorized, read.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, write.StatusCode);
    }

    [AdminDirectoryPostgresFact]
    public async Task Admin_manages_all_catalogs_and_deactivation_preserves_confirmed_bookings()
    {
        var connection = new NpgsqlConnectionStringBuilder(Environment.GetEnvironmentVariable(ConnectionVariable));
        if (connection.Host != "127.0.0.1" || connection.Port == 55432 || connection.Database != "puntomed_admin_directory_test")
            throw new InvalidOperationException("Requires a disposable local Directory Admin test database.");
        await using var host = factory.WithWebHostBuilder(builder =>
            builder.UseSetting("ConnectionStrings:DefaultConnection", connection.ConnectionString));
        using var admin = host.CreateClient();
        using var professional = host.CreateClient();
        using var patient = host.CreateClient();
        await using var scope = host.Services.CreateAsyncScope();
        var services = scope.ServiceProvider;
        var directory = services.GetRequiredService<DirectoryDbContext>();
        var professionals = services.GetRequiredService<ProfessionalsDbContext>();
        var appointments = services.GetRequiredService<AppointmentsDbContext>();
        DbContext[] contexts = [directory, professionals, appointments, services.GetRequiredService<SchedulingDbContext>(),
            services.GetRequiredService<IdentityDbContext>()];
        foreach (var db in contexts)
        {
            Assert.Equal(connection.ConnectionString, db.Database.GetConnectionString());
            await db.Database.MigrateAsync();
        }
        await host.Services.SeedDirectoryDemoDataAsync();
        var initialCount = await directory.Specialties.CountAsync();
        var seed = await directory.Specialties.AsNoTracking().FirstAsync();
        var unique = Guid.NewGuid().ToString("N");
        var password = Guid.NewGuid().ToString("N");
        var adminMail = $"admin-{unique}@example.test";
        var staffMail = $"staff-{unique}@example.test";
        var patientMail = $"patient-{unique}@example.test";
        await services.GetRequiredService<IdentityProvisioner>().ProvisionAsync(new IdentityProvisioningOptions
        {
            Admin = new() { Email = adminMail, Password = password },
            Professional = new() { Email = staffMail, Password = password },
        });
        using var registered = await patient.PostAsJsonAsync("/api/auth/register", new { displayName = "Paciente Demo", email = patientMail, password });
        Assert.Equal(HttpStatusCode.Created, registered.StatusCode);
        await LoginAsync(patient, patientMail, password);
        await LoginAsync(admin, adminMail, password);
        await LoginAsync(professional, staffMail, password);
        foreach (var denied in new[] { patient, professional })
        {
            using var read = await denied.GetAsync(Base);
            using var write = await denied.PatchAsJsonAsync($"{Base}/specialties/{seed.Id}/status", new { isActive = false });
            Assert.Equal(HttpStatusCode.Forbidden, read.StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, write.StatusCode);
        }

        using var rename = await admin.PutAsJsonAsync($"{Base}/specialties/{seed.Id}", new { name = unique + " demo" });
        rename.EnsureSuccessStatusCode();
        await host.Services.SeedDirectoryDemoDataAsync();
        Assert.Equal(initialCount, await directory.Specialties.CountAsync());
        Assert.False(await directory.Specialties.AnyAsync(x => x.Name == seed.Name));

        var specialty = await ExerciseCatalogAsync(admin, "specialties", new { name = unique }, new { name = unique + " editada" });
        await ExerciseCatalogAsync(admin, "coverages", new { name = unique }, new { name = unique + " editada" });
        var locality = await ExerciseCatalogAsync(admin, "localities", new { name = unique, province = "Corrientes" },
            new { name = unique, province = "Chaco" });
        var centerInput = new { name = unique, localityId = locality, address = "Calle ficticia 1", phone = "000-000", email = (string?)null };
        var center = await ExerciseCatalogAsync(admin, "establishments", centerInput, centerInput with { address = "Calle ficticia 2" });

        using var invalidName = await admin.PostAsJsonAsync(Base + "/specialties", new { name = " " });
        using var tooLong = await admin.PostAsJsonAsync(Base + "/coverages", new { name = new string('x', 101) });
        using var invalidEmail = await admin.PostAsJsonAsync(Base + "/establishments", centerInput with { email = "abc" });
        using var invalidLocality = await admin.PostAsJsonAsync(Base + "/establishments", centerInput with { localityId = Guid.NewGuid() });
        using var missing = await admin.PutAsJsonAsync($"{Base}/specialties/{Guid.NewGuid()}", new { name = unique });
        Assert.Equal(HttpStatusCode.BadRequest, invalidName.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, tooLong.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, invalidEmail.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, invalidLocality.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);

        var profile = new Professional { Id = Guid.NewGuid(), UserId = Guid.NewGuid(), Name = "Profesional de prueba",
            Contact = "Contacto ficticio", IsPublished = true, SpecialtyId = specialty, EstablishmentId = center, AcceptsPrivateCare = true };
        professionals.Add(profile);
        await professionals.SaveChangesAsync();
        await services.GetRequiredService<IWeeklyScheduleStore>().ReplaceAsync(profile.Id,
            Enumerable.Range(1, 7).Select(day => new WorkingInterval(day, new TimeOnly(10, 0), new TimeOnly(11, 0))));
        var availabilityUrl = $"/api/professionals/{profile.Id}/availability";
        var availability = await patient.GetFromJsonAsync<PublicAvailabilityResponse>(availabilityUrl);
        var slots = availability!.Days[1].Slots;
        var payload = new { professionalId = profile.Id, startsAtUtc = slots[0].StartsAtUtc };
        using var booked = await patient.PostAsJsonAsync("/api/appointments", payload);
        Assert.Equal(HttpStatusCode.Created, booked.StatusCode);

        await SetStatusAsync(admin, "establishments", center, false);
        using var unavailable = await patient.GetAsync(availabilityUrl);
        Assert.Equal(HttpStatusCode.NotFound, unavailable.StatusCode);
        using var blocked = await patient.PostAsJsonAsync("/api/appointments", payload with { startsAtUtc = slots[1].StartsAtUtc });
        Assert.Equal(HttpStatusCode.Conflict, blocked.StatusCode);
        var booking = await appointments.Appointments.AsNoTracking().SingleAsync(a => a.ProfessionalId == profile.Id);
        Assert.Equal(AppointmentStatus.Confirmed, booking.Status);
        Assert.Equal(slots[0].StartsAtUtc, booking.StartsAt);

        await SetStatusAsync(admin, "localities", locality, false);
        using var inactiveReference = await admin.PatchAsJsonAsync($"{Base}/establishments/{center}/status", new { isActive = true });
        Assert.Equal(HttpStatusCode.BadRequest, inactiveReference.StatusCode);
        await SetStatusAsync(admin, "localities", locality, true);
        await SetStatusAsync(admin, "establishments", center, true);
        await SetStatusAsync(admin, "localities", locality, false);
        using var hidden = await patient.GetAsync($"/api/directory/establishments/{center}");
        Assert.Equal(HttpStatusCode.NotFound, hidden.StatusCode);
        var snapshot = await admin.GetFromJsonAsync<AdminDirectorySnapshot>(Base);
        Assert.Contains(snapshot!.Localities, x => x.Id == locality && !x.IsActive && x.Province == "Chaco");
        Assert.Contains(snapshot.Establishments, x => x.Id == center && x.Address == "Calle ficticia 2");
    }

    private static async Task<Guid> ExerciseCatalogAsync(HttpClient admin, string catalog, object initial, object edit)
    {
        var url = $"{Base}/{catalog}";
        using var created = await admin.PostAsJsonAsync(url, initial);
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var id = (await created.Content.ReadFromJsonAsync<IdResponse>())!.Id;
        using var duplicate = await admin.PostAsJsonAsync(url, initial);
        Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);
        using var updated = await admin.PutAsJsonAsync($"{url}/{id}", edit);
        updated.EnsureSuccessStatusCode();
        await SetStatusAsync(admin, catalog, id, false);
        await SetStatusAsync(admin, catalog, id, false);
        var publicUrl = "/api/directory/" + catalog;
        Assert.DoesNotContain((await admin.GetFromJsonAsync<IdResponse[]>(publicUrl))!, x => x.Id == id);
        await SetStatusAsync(admin, catalog, id, true);
        Assert.Contains((await admin.GetFromJsonAsync<IdResponse[]>(publicUrl))!, x => x.Id == id);
        return id;
    }

    private static async Task SetStatusAsync(HttpClient admin, string catalog, Guid id, bool isActive)
    {
        using var response = await admin.PatchAsJsonAsync($"{Base}/{catalog}/{id}/status", new { isActive });
        response.EnsureSuccessStatusCode();
    }

    private static async Task LoginAsync(HttpClient client, string email, string password)
    {
        using var response = await client.PostAsJsonAsync("/api/auth/login", new { email, password });
        response.EnsureSuccessStatusCode();
        var login = await response.Content.ReadFromJsonAsync<LoginResponse>();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", login!.AccessToken);
    }

    private sealed record IdResponse(Guid Id);
    private sealed class AdminDirectoryPostgresFactAttribute : FactAttribute
    {
        public AdminDirectoryPostgresFactAttribute()
        {
            if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable(ConnectionVariable)))
                Skip = "Requires isolated PostgreSQL for administrative Directory tests.";
        }
    }
}
