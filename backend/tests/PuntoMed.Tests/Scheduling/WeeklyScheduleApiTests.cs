using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.AspNetCore.Hosting;
using PuntoMed.Modules.Directory;
using PuntoMed.Modules.Directory.Infrastructure;
using PuntoMed.Modules.Professionals.Domain;
using PuntoMed.Modules.Professionals.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using Npgsql;
using PuntoMed.Modules.Identity.Domain;
using PuntoMed.Modules.Identity.Infrastructure.Persistence;
using PuntoMed.Modules.Scheduling.Application;
using PuntoMed.Modules.Scheduling.Infrastructure;
using Xunit;

namespace PuntoMed.Tests.Scheduling;

public sealed class WeeklyScheduleApiTests(SchedulingApiFixture fixture) : IClassFixture<SchedulingApiFixture>
{
    private const string Path = "/api/scheduling/me/weekly-schedule";
    private const string Empty = """{"intervals":[]}""";
    private const string Morning = """{"intervals":[{"dayOfWeek":1,"startTime":"07:00","endTime":"12:00"}]}""";
    private const string Afternoon = """{"intervals":[{"dayOfWeek":1,"startTime":"16:00","endTime":"20:00"}]}""";

    [SchedulingApiPostgresTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Authentication_and_role_policy_guard_both_operations(bool replace)
    {
        await AssertStatusAsync(HttpStatusCode.Unauthorized, replace);
        await AssertStatusAsync(HttpStatusCode.Unauthorized, replace, "invalid-token");
        await AssertStatusAsync(HttpStatusCode.Unauthorized, replace, fixture.ExpiredToken());
        await AssertStatusAsync(HttpStatusCode.Unauthorized, replace, fixture.Token("revoked"));
        await AssertStatusAsync(HttpStatusCode.Forbidden, replace, fixture.Token("patient"));
        await AssertStatusAsync(HttpStatusCode.Forbidden, replace, fixture.Token("admin"));
    }

    [SchedulingApiPostgresTheory]
    [InlineData("unlinked", HttpStatusCode.Forbidden)]
    [InlineData("inactive", HttpStatusCode.Forbidden)]
    [InlineData("ambiguous", HttpStatusCode.InternalServerError)]
    [InlineData("unavailable", HttpStatusCode.InternalServerError)]
    [InlineData("invalid", HttpStatusCode.InternalServerError)]
    public async Task Ownership_denials_and_failures_never_mutate_schedules(string account, HttpStatusCode status)
    {
        var token = fixture.Token(account == "invalid" ? "a" : account);
        await using var faultHost = status == HttpStatusCode.InternalServerError
            ? fixture.CreateFaultHost(account) : null;
        using var faultClient = faultHost?.CreateClient();
        var before = await fixture.SnapshotAsync();
        foreach (var replace in new[] { false, true })
        {
            using var response = await SendAsync(replace, token, Afternoon, client: faultClient);
            Assert.Equal(status, response.StatusCode);
            Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
            var body = await response.Content.ReadAsStringAsync();
            Assert.DoesNotContain("Fictional ownership", body);
            Assert.DoesNotContain("stackTrace", body);
            Assert.DoesNotContain("professionalId", body, StringComparison.OrdinalIgnoreCase);
            if (status == HttpStatusCode.Forbidden)
            {
                using var problem = JsonDocument.Parse(body);
                Assert.Equal("schedule_access_denied", problem.RootElement.GetProperty("code").GetString());
            }
        }
        Assert.Equal(before, await fixture.SnapshotAsync());
    }

    [SchedulingApiPostgresFact]
    public async Task Two_professionals_keep_independent_schedules_and_active_unpublished_owner_can_edit()
    {
        var a = fixture.Token("a");
        var b = fixture.Token("b");
        var unpublished = fixture.Token("unpublished");
        await AssertScheduleAsync(HttpMethod.Put, a, Empty);
        await AssertScheduleAsync(HttpMethod.Put, b, Empty);
        await AssertScheduleAsync(HttpMethod.Get, a, Empty);
        await AssertScheduleAsync(HttpMethod.Put, a, Morning);
        await AssertScheduleAsync(HttpMethod.Put, b, Afternoon);
        await AssertScheduleAsync(HttpMethod.Put, unpublished, Morning);
        await AssertScheduleAsync(HttpMethod.Get, unpublished, Morning);
        await AssertScheduleAsync(HttpMethod.Get, a, Morning);
        await AssertScheduleAsync(HttpMethod.Get, b, Afternoon);
        var saved = await fixture.SnapshotAsync();
        foreach (var owner in new[] { "a", "b", "unpublished" })
        {
            Assert.Contains($"owner:{fixture.ProfessionalId(owner)}", saved);
            Assert.DoesNotContain($"owner:{fixture.UserId(owner)}", saved);
        }
        await AssertScheduleAsync(HttpMethod.Put, a, Empty);
        await AssertScheduleAsync(HttpMethod.Get, a, Empty);
        await AssertScheduleAsync(HttpMethod.Get, b, Afternoon);
    }

    [SchedulingApiPostgresTheory]
    [InlineData("{}")]
    [InlineData("""{"intervals":null}""")]
    [InlineData("""{"intervals":[null]}""")]
    [InlineData("""{"intervals":[],"userId":"00000000-0000-0000-0000-000000000001"}""")]
    [InlineData("""{"intervals":[],"professionalId":"00000000-0000-0000-0000-000000000002"}""")]
    [InlineData("""{"intervals":[{"dayOfWeek":1,"startTime":"07:00","endTime":"12:00","professionalId":"00000000-0000-0000-0000-000000000002"}]}""")]
    [InlineData("""{"intervals":[{"dayOfWeek":1,"startTime":"7:00","endTime":"12:00"}]}""")]
    [InlineData("""{"intervals":[{"dayOfWeek":1,"startTime":"07:00:00","endTime":"12:00"}]}""")]
    [InlineData("""{"intervals":[{"dayOfWeek":1,"startTime":"07:00","endTime":"24:00"}]}""")]
    [InlineData("""{"intervals":[{"dayOfWeek":1,"startTime":"12:00","endTime":"07:00"}]}""")]
    [InlineData("""{"intervals":[{"dayOfWeek":1,"startTime":"07:00","endTime":"12:00"},{"dayOfWeek":1,"startTime":"08:00","endTime":"10:00"}]}""")]
    public async Task Invalid_payloads_return_safe_validation_and_preserve_previous_schedule(string body)
    {
        var token = fixture.Token("a");
        await AssertScheduleAsync(HttpMethod.Put, token, Morning);
        using var response = await SendAsync(true, token, body);
        await AssertInvalidAsync(response);
        await AssertScheduleAsync(HttpMethod.Get, token, Morning);
    }

    [SchedulingApiPostgresFact]
    public async Task Rejects_query_ownership_inputs_and_returns_canonical_order_and_minute_precision()
    {
        var token = fixture.Token("a");
        var before = await fixture.SnapshotAsync();
        using (var get = await SendAsync(false, token, path: Path + "?userId=ignored"))
        {
            await AssertInvalidAsync(get);
        }
        using (var put = await SendAsync(true, token, Empty, Path + "?professionalId=ignored"))
        {
            await AssertInvalidAsync(put);
        }
        Assert.Equal(before, await fixture.SnapshotAsync());

        const string unordered = """{"intervals":[{"dayOfWeek":6,"startTime":"09:00","endTime":"12:00"},{"dayOfWeek":1,"startTime":"07:00","endTime":"12:00"}]}""";
        const string ordered = """{"intervals":[{"dayOfWeek":1,"startTime":"07:00","endTime":"12:00"},{"dayOfWeek":6,"startTime":"09:00","endTime":"12:00"}]}""";
        await AssertScheduleAsync(HttpMethod.Put, token, ordered, unordered);
        await AssertScheduleAsync(HttpMethod.Get, token, ordered);
    }

    [SchedulingApiPostgresFact]
    public async Task Host_without_the_ownership_adapter_fails_closed()
    {
        await using var host = fixture.Root.WithWebHostBuilder(builder =>
        {
            fixture.ConfigureDatabases(builder);
            builder.UseEnvironment("Development");
            builder.ConfigureTestServices(services => services.RemoveAll<IScheduleProfessionalLookup>());
        });
        var before = await fixture.SnapshotAsync();
        var error = Assert.Throws<AggregateException>(() => host.CreateClient());
        Assert.Contains(nameof(IScheduleProfessionalLookup), error.Message);
        Assert.Equal(before, await fixture.SnapshotAsync());
    }

    [SchedulingApiPostgresFact]
    public async Task Fresh_migrations_use_independent_histories() => await fixture.VerifyMigrationHistoriesAsync();

    [SchedulingApiPostgresFact]
    public async Task Professionals_upgrade_checks_duplicates_and_enforces_unique_ownership() =>
        await fixture.VerifyProfessionalsUpgradeAsync();

    private async Task AssertStatusAsync(HttpStatusCode status, bool replace, string? token = null)
    {
        using var response = await SendAsync(replace, token, Empty);
        Assert.Equal(status, response.StatusCode);
        if (status == HttpStatusCode.Unauthorized)
        {
            Assert.Equal("Bearer", Assert.Single(response.Headers.WwwAuthenticate).Scheme);
        }
    }

    private static async Task AssertInvalidAsync(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        using var problem = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal("invalid_weekly_schedule", problem.RootElement.GetProperty("code").GetString());
        Assert.True(problem.RootElement.TryGetProperty("errors", out _));
    }

    private async Task AssertScheduleAsync(HttpMethod method, string token, string expected, string? request = null)
    {
        using var response = await SendAsync(method == HttpMethod.Put, token, request ?? expected);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.True(response.Headers.CacheControl?.NoStore);
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        using var expectation = JsonDocument.Parse(expected);
        Assert.Equal("America/Argentina/Buenos_Aires", document.RootElement.GetProperty("timeZone").GetString());
        Assert.True(JsonElement.DeepEquals(expectation.RootElement.GetProperty("intervals"),
            document.RootElement.GetProperty("intervals")));
        Assert.Equal(2, document.RootElement.EnumerateObject().Count());
    }

    private async Task<HttpResponseMessage> SendAsync(bool replace, string? token, string body = Empty, string path = Path, HttpClient? client = null)
    {
        using var request = new HttpRequestMessage(replace ? HttpMethod.Put : HttpMethod.Get, path);
        if (replace) request.Content = new StringContent(body, Encoding.UTF8, "application/json");
        if (token is not null) request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return await (client ?? fixture.Client).SendAsync(request);
    }
}

public sealed class SchedulingApiFixture : IAsyncLifetime
{
    internal const string ConnectionVariable = "PUNTOMED_SCHEDULING_API_TEST_CONNECTION";
    private readonly Dictionary<string, (Guid UserId, string Token)> accounts = [];
    private readonly Dictionary<string, Guid> profileIds = [];
    private string connection = "";
    private WebApplicationFactory<Program>? host;
    internal FictionalJwtApiFactory Root { get; } = new();
    internal HttpClient Client { get; private set; } = null!;

    public async Task InitializeAsync()
    {
        var value = Environment.GetEnvironmentVariable(ConnectionVariable);
        if (string.IsNullOrWhiteSpace(value)) return;

        var config = new NpgsqlConnectionStringBuilder(value);
        if (config.Host != "127.0.0.1" || config.Port == 55432 || config.Database != "puntomed_scheduling_api_test")
        {
            throw new InvalidOperationException("The Scheduling API tests require disposable local PostgreSQL.");
        }

        connection = config.ConnectionString;
        host = Root.WithWebHostBuilder(ConfigureDatabases);
        Client = host.CreateClient();

        await using var scope = host.Services.CreateAsyncScope();
        var identity = scope.ServiceProvider.GetRequiredService<IdentityDbContext>();
        var scheduling = scope.ServiceProvider.GetRequiredService<SchedulingDbContext>();
        var directory = scope.ServiceProvider.GetRequiredService<DirectoryDbContext>();
        var professionals = scope.ServiceProvider.GetRequiredService<ProfessionalsDbContext>();
        DbContext[] contexts = [identity, directory, professionals, scheduling];
        foreach (var context in contexts)
        {
            Assert.Equal(connection, context.Database.GetConnectionString());
            await context.Database.MigrateAsync();
        }
        await host.Services.SeedDirectoryDemoDataAsync();
        var specialtyId = await directory.Specialties.Where(item => item.IsActive).Select(item => item.Id).FirstAsync();
        var establishmentId = await directory.Establishments.Where(item => item.IsActive).Select(item => item.Id).FirstAsync();

        var manager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var roles = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole<Guid>>>();
        foreach (var role in new[] { IdentityRoles.Professional, IdentityRoles.Patient, IdentityRoles.Admin })
        {
            Assert.True((await roles.CreateAsync(new IdentityRole<Guid>(role) { Id = Guid.NewGuid() })).Succeeded);
        }

        foreach (var name in new[] { "a", "b", "unpublished", "inactive", "unlinked", "ambiguous", "unavailable", "patient", "admin", "revoked" })
        {
            var role = name == "patient" ? IdentityRoles.Patient : name == "admin" ? IdentityRoles.Admin : IdentityRoles.Professional;
            var email = $"schedule.{name}@example.test";
            var password = Guid.NewGuid().ToString("N");
            var user = new ApplicationUser { Email = email, UserName = email };
            Assert.True((await manager.CreateAsync(user, password)).Succeeded);
            Assert.True((await manager.AddToRoleAsync(user, role)).Succeeded);
            using var login = await Client.PostAsJsonAsync("/api/auth/login", new { email, password });
            Assert.Equal(HttpStatusCode.OK, login.StatusCode);
            using var grant = JsonDocument.Parse(await login.Content.ReadAsStringAsync());
            accounts.Add(name, (user.Id, grant.RootElement.GetProperty("accessToken").GetString()!));

            if (name == "revoked")
            {
                user.IsActive = false;
                Assert.True((await manager.UpdateAsync(user)).Succeeded);
            }

            if (name is "a" or "b" or "inactive" or "unpublished")
            {
                var profile = new Professional
                {
                    Id = Guid.NewGuid(), UserId = user.Id, IsActive = name != "inactive",
                    IsPublished = name != "unpublished", Name = $"Profesional {name}",
                    Contact = "Contacto ficticio", SpecialtyId = specialtyId, EstablishmentId = establishmentId,
                    AcceptsPrivateCare = true,
                };
                professionals.Add(profile);
                profileIds.Add(name, profile.Id);
            }
        }
        await professionals.SaveChangesAsync();
    }

    internal void ConfigureDatabases(Microsoft.AspNetCore.Hosting.IWebHostBuilder builder) =>
        builder.UseSetting("ConnectionStrings:DefaultConnection", connection);

    internal WebApplicationFactory<Program> CreateFaultHost(string fault) =>
        Root.WithWebHostBuilder(builder =>
        {
            ConfigureDatabases(builder);
            builder.ConfigureTestServices(services => services.AddScoped<IScheduleProfessionalLookup>(
                _ => new FaultLookup(fault)));
        });

    internal async Task VerifyMigrationHistoriesAsync()
    {
        await using var db = new NpgsqlConnection(connection);
        await db.OpenAsync();
        foreach (var (schema, expected) in new[]
        {
            ("identity", "InitialIdentity"), ("directory", "InitialDirectory"),
            ("professionals", "AddUniqueIndexOnProfessionalUserId"), ("scheduling", "InitialScheduling"),
        })
        {
            await using var cmd = new NpgsqlCommand(
                $"""SELECT count(*) FROM {schema}."__EFMigrationsHistory" WHERE "MigrationId" LIKE @suffix""", db);
            cmd.Parameters.AddWithValue("suffix", "%_" + expected);
            Assert.Equal(1L, await cmd.ExecuteScalarAsync());
        }
    }

    internal async Task VerifyProfessionalsUpgradeAsync()
    {
        var upgradeConnection = new NpgsqlConnectionStringBuilder(connection)
        {
            Database = "puntomed_scheduling_upgrade_test",
        }.ConnectionString;
        var directoryOptions = new DbContextOptionsBuilder<DirectoryDbContext>().UseNpgsql(upgradeConnection,
            postgres => postgres.MigrationsHistoryTable("__EFMigrationsHistory", "directory")).Options;
        await using var directory = new DirectoryDbContext(directoryOptions);
        await directory.Database.MigrateAsync();
        var options = new DbContextOptionsBuilder<ProfessionalsDbContext>().UseNpgsql(upgradeConnection,
            postgres => postgres.MigrationsHistoryTable("__EFMigrationsHistory", "professionals")).Options;
        await using var db = new ProfessionalsDbContext(options);
        var migrator = db.GetService<IMigrator>();
        await migrator.MigrateAsync("20261204224650_AddProfessionalIsActive");
        var userId = Guid.NewGuid();
        Professional Profile() => new()
        {
            Id = Guid.NewGuid(), UserId = userId, SpecialtyId = Guid.NewGuid(),
            EstablishmentId = Guid.NewGuid(), Name = "Profesional ficticio", Contact = "Contacto ficticio",
        };

        var existing = Profile();
        // Escribir con el esquema histórico, anterior a matrícula y jurisdicción.
        Task InsertLegacy(Professional p) => db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO professionals.professionals
                ("Id","UserId","SpecialtyId","EstablishmentId","Name","Contact","AcceptsPrivateCare","IsPublished","IsActive")
            VALUES ({p.Id},{p.UserId},{p.SpecialtyId},{p.EstablishmentId},{p.Name},{p.Contact},false,false,true)
            """);
        await InsertLegacy(existing);
        await using (var transaction = await db.Database.BeginTransactionAsync())
        {
            await InsertLegacy(Profile());
            await Assert.ThrowsAsync<InvalidOperationException>(() =>
                db.Professionals.Where(p => p.UserId == userId).Select(p => p.Id).SingleOrDefaultAsync());
            await transaction.RollbackAsync();
            db.ChangeTracker.Clear();
        }

        var duplicates = await db.Database.SqlQueryRaw<int>("""
            SELECT count(*)::int AS "Value" FROM (
                SELECT "UserId" FROM professionals.professionals GROUP BY "UserId" HAVING count(*) > 1
            ) AS duplicates
            """).SingleAsync();
        Assert.Equal(0, duplicates);
        await migrator.MigrateAsync();
        var migrated = await new EfProfessionalStore(db).FindByUserIdAsync(userId, default);
        Assert.Equal(existing.Id, migrated?.Id);
        Assert.Null(migrated!.RegistrationNumber);
        Assert.Null(migrated.Jurisdiction);

        db.Add(Profile());
        var error = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
        var violation = Assert.IsType<PostgresException>(error.InnerException);
        Assert.Equal(PostgresErrorCodes.UniqueViolation, violation.SqlState);
        Assert.Equal("IX_professionals_UserId", violation.ConstraintName);
    }

    internal string Token(string account) => accounts[account].Token;
    internal Guid UserId(string account) => accounts[account].UserId;
    internal Guid ProfessionalId(string account) => profileIds[account];

    internal string ExpiredToken()
    {
        var now = DateTime.UtcNow;
        return new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Issuer = FictionalJwtApiFactory.Issuer,
            Audience = FictionalJwtApiFactory.Audience,
            IssuedAt = now.AddMinutes(-16),
            NotBefore = now.AddMinutes(-16),
            Expires = now.AddMinutes(-1),
            Claims = new Dictionary<string, object>
            {
                ["sub"] = accounts["a"].UserId.ToString("D"),
                ["role"] = IdentityRoles.Professional,
                ["jti"] = Guid.NewGuid().ToString("D"),
            },
            SigningCredentials = new SigningCredentials(new SymmetricSecurityKey(Root.SigningKey),
                SecurityAlgorithms.HmacSha256),
        });
    }

    internal async Task<string[]> SnapshotAsync()
    {
        await using var scope = host!.Services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<SchedulingDbContext>();
        return (await context.Database.SqlQueryRaw<string>("""
            SELECT 'owner:' || "ProfessionalId"::text AS "Value" FROM scheduling.schedule_owners
            UNION ALL
            SELECT row_to_json(interval)::text AS "Value" FROM scheduling.working_schedules AS interval
            ORDER BY 1
            """).ToListAsync()).ToArray();
    }

    public async Task DisposeAsync()
    {
        Client?.Dispose();
        if (host is not null) await host.DisposeAsync();
        await Root.DisposeAsync();
    }

    private sealed class FaultLookup(string fault) : IScheduleProfessionalLookup
    {
        public Task<ScheduleProfessional?> FindByUserIdAsync(Guid userId, CancellationToken cancellationToken) =>
            fault == "invalid"
                ? Task.FromResult<ScheduleProfessional?>(new ScheduleProfessional(Guid.Empty, true))
                : throw new InvalidOperationException($"Fictional ownership failure: {fault}");
    }

}

internal sealed class SchedulingApiPostgresFactAttribute : FactAttribute
{
    public SchedulingApiPostgresFactAttribute()
    {
        if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable(SchedulingApiFixture.ConnectionVariable)))
        {
            Skip = "Requires disposable PostgreSQL for the Scheduling API.";
        }
    }
}

internal sealed class SchedulingApiPostgresTheoryAttribute : TheoryAttribute
{
    public SchedulingApiPostgresTheoryAttribute()
    {
        if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable(SchedulingApiFixture.ConnectionVariable)))
        {
            Skip = "Requires disposable PostgreSQL for the Scheduling API.";
        }
    }
}
