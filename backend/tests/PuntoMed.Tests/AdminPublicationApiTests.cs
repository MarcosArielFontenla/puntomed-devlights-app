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
using PuntoMed.Modules.Professionals.Application;
using PuntoMed.Modules.Professionals.Domain;
using PuntoMed.Modules.Professionals.Infrastructure;
using PuntoMed.Modules.Scheduling.Application;
using PuntoMed.Modules.Scheduling.Domain;
using PuntoMed.Modules.Scheduling.Infrastructure;
using Xunit;

namespace PuntoMed.Tests;

public sealed class AdminPublicationApiTests(FictionalJwtApiFactory factory) : IClassFixture<FictionalJwtApiFactory>
{
    private const string ConnectionVariable = "PUNTOMED_ADMIN_PUBLICATION_TEST_CONNECTION";
    private const string AdminPath = "/api/admin/professionals";

    [Fact]
    public async Task Anonymous_requests_to_administrative_routes_require_authentication()
    {
        using var client = factory.CreateClient();
        using var list = await client.GetAsync(AdminPath);
        using var patch = await client.PatchAsJsonAsync($"{AdminPath}/{Guid.NewGuid()}/publication", new { isPublished = true });
        Assert.Equal(HttpStatusCode.Unauthorized, list.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, patch.StatusCode);
    }

    [PublicationPostgresFact]
    public async Task Only_admin_can_publish_valid_profiles_and_unpublish_without_losing_existing_bookings()
    {
        var connection = new NpgsqlConnectionStringBuilder(Environment.GetEnvironmentVariable(ConnectionVariable));
        if (connection.Host != "127.0.0.1" || connection.Port == 55432 || connection.Database != "puntomed_admin_publication_test")
            throw new InvalidOperationException("A disposable local publication database is required.");

        await using var host = factory.WithWebHostBuilder(builder =>
            builder.UseSetting("ConnectionStrings:DefaultConnection", connection.ConnectionString));
        using var guest = host.CreateClient();
        using var admin = host.CreateClient();
        using var professional = host.CreateClient();
        using var patient = host.CreateClient();
        await using var scope = host.Services.CreateAsyncScope();
        var services = scope.ServiceProvider;
        var identities = services.GetRequiredService<IdentityDbContext>();
        var directory = services.GetRequiredService<DirectoryDbContext>();
        var professionals = services.GetRequiredService<ProfessionalsDbContext>();
        var appointments = services.GetRequiredService<AppointmentsDbContext>();
        DbContext[] contexts = [identities, directory, professionals, services.GetRequiredService<SchedulingDbContext>(), appointments];
        foreach (var db in contexts)
        {
            Assert.Equal(connection.ConnectionString, db.Database.GetConnectionString());
            await db.Database.MigrateAsync();
        }
        await services.SeedDirectoryDemoDataAsync();
        string suffix = Guid.NewGuid().ToString("N");
        var adminUser = new DemoAccountOptions { Email = $"admin-{suffix}@example.test", Password = Guid.NewGuid().ToString("N") };
        var profUser = new DemoAccountOptions { Email = $"prof-{suffix}@example.test", Password = Guid.NewGuid().ToString("N") };
        var patientUser = new DemoAccountOptions { Email = $"patient-{suffix}@example.test", Password = Guid.NewGuid().ToString("N") };
        await services.GetRequiredService<IdentityProvisioner>().ProvisionAsync(new() { Admin = adminUser, Professional = profUser });
        using var registered = await patient.PostAsJsonAsync("/api/auth/register", new { displayName = "Paciente Demo", patientUser.Email, patientUser.Password });
        Assert.Equal(HttpStatusCode.Created, registered.StatusCode);
        await LoginAsync(admin, adminUser);
        await LoginAsync(professional, profUser);
        await LoginAsync(patient, patientUser);

        var specialty = await directory.Specialties.FirstAsync(item => item.IsActive);
        var establishment = await directory.Establishments.Include(item => item.Locality).FirstAsync(item => item.IsActive && item.Locality.IsActive);
        var coverage = await directory.Coverages.FirstAsync(item => item.IsActive);
        var profile = new Professional
        {
            Id = Guid.NewGuid(), UserId = await identities.Users.Where(item => item.Email == profUser.Email).Select(item => item.Id).SingleAsync(),
            Name = "Profesional de prueba", Contact = "Contacto de prueba", SpecialtyId = specialty.Id, EstablishmentId = establishment.Id,
        };
        profile.Coverages.Add(new(profile.Id, coverage.Id));
        professionals.Add(profile);
        await professionals.SaveChangesAsync();
        var path = $"{AdminPath}/{profile.Id}/publication";
        var publicPath = $"/api/professionals/{profile.Id}";
        async Task SetPublication(HttpClient client, bool value, HttpStatusCode expected)
        {
            using var response = await client.PatchAsJsonAsync(path, new { isPublished = value });
            Assert.Equal(expected, response.StatusCode);
        }

        foreach (var (client, expected) in new[] { (guest, HttpStatusCode.Unauthorized), (professional, HttpStatusCode.Forbidden),
                     (patient, HttpStatusCode.Forbidden) })
        {
            using var list = await client.GetAsync(AdminPath);
            Assert.Equal(expected, list.StatusCode);
            await SetPublication(client, true, expected);
            await SetPublication(client, false, expected);
        }

        async Task<AdminProfessionalSummary> ReadAdminProfile() =>
            Assert.Single((await admin.GetFromJsonAsync<AdminProfessionalSummary[]>(AdminPath))!, p => p.Id == profile.Id);
        Assert.False((await ReadAdminProfile()).IsPublished);
        Assert.Equal(HttpStatusCode.NotFound, (await guest.GetAsync(publicPath)).StatusCode);
        using var malformed = await admin.PatchAsJsonAsync(path, new { });
        Assert.Equal(HttpStatusCode.BadRequest, malformed.StatusCode);
        using var missing = await admin.PatchAsJsonAsync($"{AdminPath}/{Guid.NewGuid()}/publication", new { isPublished = true });
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);

        var optionsMissing = new Professional
        {
            Id = Guid.NewGuid(), UserId = Guid.NewGuid(), Name = "Sin modalidad", Contact = "Contacto ficticio",
            SpecialtyId = specialty.Id, EstablishmentId = establishment.Id,
        };
        professionals.Add(optionsMissing);
        await professionals.SaveChangesAsync();
        using var noCare = await admin.PatchAsJsonAsync($"{AdminPath}/{optionsMissing.Id}/publication", new { isPublished = true });
        Assert.Equal(HttpStatusCode.Conflict, noCare.StatusCode);

        using var ownEdit = await professional.PutAsJsonAsync("/api/professionals/me", new {
            contact = profile.Contact, profile.SpecialtyId, profile.EstablishmentId, acceptsPrivateCare = false,
            coverageIds = new[] { coverage.Id }, isPublished = true,
        });
        Assert.True(ownEdit.IsSuccessStatusCode || ownEdit.StatusCode == HttpStatusCode.BadRequest);
        Assert.False((await ReadAdminProfile()).IsPublished);

        // El listado administrativo conserva los nombres de referencias inactivas.
        specialty.IsActive = false;
        await directory.SaveChangesAsync();
        var draft = await ReadAdminProfile();
        Assert.Equal(specialty.Name, draft.Specialty.Name);
        Assert.Equal(establishment.Name, draft.Establishment.Name);
        await SetPublication(admin, true, HttpStatusCode.Conflict);
        specialty.IsActive = true;
        establishment.IsActive = false;
        await directory.SaveChangesAsync();
        await SetPublication(admin, true, HttpStatusCode.Conflict);
        establishment.IsActive = true;
        establishment.Locality.IsActive = false;
        await directory.SaveChangesAsync();
        await SetPublication(admin, true, HttpStatusCode.Conflict);
        establishment.Locality.IsActive = true;
        coverage.IsActive = false;
        await directory.SaveChangesAsync();
        await SetPublication(admin, true, HttpStatusCode.Conflict);
        coverage.IsActive = true;
        await directory.SaveChangesAsync();

        await SetPublication(admin, true, HttpStatusCode.NoContent);
        await SetPublication(admin, true, HttpStatusCode.NoContent);
        Assert.True((await ReadAdminProfile()).IsPublished);
        Assert.Equal(profile.Id, (await guest.GetFromJsonAsync<PublicProfessionalProfileResponse>(publicPath))!.Id);
        await services.GetRequiredService<IWeeklyScheduleStore>().ReplaceAsync(profile.Id, Enumerable.Range(1, 7)
            .Select(day => new WorkingInterval(day, new TimeOnly(10, 0), new TimeOnly(11, 0))));
        var slots = (await guest.GetFromJsonAsync<PublicAvailabilityResponse>(publicPath + "/availability"))!.Days[1].Slots;
        Task<HttpResponseMessage> Book(int slot) => patient.PostAsJsonAsync("/api/appointments",
            new { professionalId = profile.Id, startsAtUtc = slots[slot].StartsAtUtc });
        using var first = await Book(0);
        Assert.Equal(HttpStatusCode.Created, first.StatusCode);
        var receipt = (await first.Content.ReadFromJsonAsync<BookingConfirmation>())!;

        coverage.IsActive = false;
        await directory.SaveChangesAsync();
        await SetPublication(admin, false, HttpStatusCode.NoContent);
        await SetPublication(admin, false, HttpStatusCode.NoContent);
        Assert.False((await ReadAdminProfile()).IsPublished);
        Assert.Equal(HttpStatusCode.NotFound, (await guest.GetAsync(publicPath)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await guest.GetAsync(publicPath + "/availability")).StatusCode);
        using var another = await Book(1);
        Assert.Equal(HttpStatusCode.Conflict, another.StatusCode);
        var retained = await appointments.Appointments.AsNoTracking().SingleAsync(item => item.ProfessionalId == profile.Id);
        Assert.Equal(receipt.Id, retained.Id);
        Assert.Equal(AppointmentStatus.Confirmed, retained.Status);
        coverage.IsActive = true;
        await directory.SaveChangesAsync();
        await professionals.Professionals.Where(p => p.Id == profile.Id)
            .ExecuteUpdateAsync(set => set.SetProperty(p => p.IsActive, false));
        await SetPublication(admin, true, HttpStatusCode.Conflict);
    }

    private static async Task LoginAsync(HttpClient client, DemoAccountOptions user)
    {
        using var response = await client.PostAsJsonAsync("/api/auth/login", new { user.Email, user.Password });
        response.EnsureSuccessStatusCode();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer",
            (await response.Content.ReadFromJsonAsync<LoginResponse>())!.AccessToken);
    }

    private sealed class PublicationPostgresFactAttribute : FactAttribute
    {
        public PublicationPostgresFactAttribute()
        {
            if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable(ConnectionVariable)))
                Skip = "Requires isolated PostgreSQL for administrative publication.";
        }
    }
}
