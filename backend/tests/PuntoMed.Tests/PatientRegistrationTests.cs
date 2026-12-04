using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Npgsql;
using PuntoMed.Modules.Identity.Domain;
using PuntoMed.Modules.Identity.Infrastructure.Persistence;
using Xunit;

namespace PuntoMed.Tests;

public sealed class PatientRegistrationTests
{
    internal const string ConnectionVariable = "PUNTOMED_PATIENT_REGISTRATION_TEST_CONNECTION";
    private const string Path = "/api/auth/register";
    private const string Password = " frase de prueba ficticia ";

    [Theory]
    [InlineData("""{"displayName":"Ana","email":"ana@example.test","password":"secret-sentinel","role":"Admin"}""")]
    [InlineData("""{"displayName":"Ana","email":"ana@example.test","password":"secret-sentinel","roles":["Professional"]}""")]
    [InlineData("""{"displayName":"Ana","email":"ana@example.test","password":"secret-sentinel","userId":"arbitrary"}""")]
    [InlineData("""{"displayName":"Ana","email":"ana@example.test","password":"secret-sentinel","isActive":false}""")]
    [InlineData("""{"password":"secret-sentinel","displayName":""")]
    public async Task Malformed_or_unexpected_JSON_returns_safe_validation_problem(string json)
    {
        using var logs = new CapturedLogs();
        using var factory = new FictionalJwtApiFactory().WithWebHostBuilder(
            builder => builder.ConfigureLogging(logging => logging.AddProvider(logs)));
        using var client = factory.CreateClient();
        using var response = await client.PostAsync(Path, new StringContent(json, Encoding.UTF8, "application/json"));
        using var problem = await AssertProblemAsync(response, HttpStatusCode.BadRequest, "errors");
        Assert.Equal("Revisá los datos enviados.", problem.RootElement.GetProperty("title").GetString());
        Assert.DoesNotContain("secret-sentinel", await response.Content.ReadAsStringAsync());
        Assert.DoesNotContain(logs.Messages, message => message.Contains("secret-sentinel", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("", "ana@example.test", "displayName")]
    [InlineData("   ", "ana@example.test", "displayName")]
    [InlineData("Ana\0María", "ana@example.test", "displayName")]
    [InlineData("Ana", "no-es-correo", "email")]
    [InlineData("Ana", "Ana <ana@example.test>", "email")]
    [InlineData("Ana", "ana\0@example.test", "email")]
    public async Task Invalid_fields_return_validation_problem(string name, string email, string field)
    {
        await using var factory = new FictionalJwtApiFactory();
        using var client = factory.CreateClient();
        using var response = await RegisterAsync(client, email, name);
        using var json = await AssertProblemAsync(response, HttpStatusCode.BadRequest, "errors");
        Assert.True(json.RootElement.GetProperty("errors").TryGetProperty(field, out _));
    }

    [Fact]
    public async Task Name_and_email_lengths_are_checked_before_writing()
    {
        await using var factory = new FictionalJwtApiFactory();
        using var client = factory.CreateClient();
        using var nameResponse = await RegisterAsync(client, "ana@example.test", new string('a', 101));
        using var emailResponse = await RegisterAsync(client, new string('a', 250) + "@example.test");
        using var nameProblem = await AssertProblemAsync(nameResponse, HttpStatusCode.BadRequest, "errors");
        using var emailProblem = await AssertProblemAsync(emailResponse, HttpStatusCode.BadRequest, "errors");
        Assert.True(nameProblem.RootElement.GetProperty("errors").TryGetProperty("displayName", out _));
        Assert.True(emailProblem.RootElement.GetProperty("errors").TryGetProperty("email", out _));
    }

    [Fact]
    public async Task Rate_limit_ignores_client_forwarded_headers_and_returns_retry_after()
    {
        await using var factory = new FictionalJwtApiFactory();
        using var client = factory.CreateClient();
        for (var attempt = 0; attempt < 6; attempt++)
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, Path)
            {
                Content = JsonContent.Create(new { displayName = "", email = "ana@example.test", password = Password }),
            };
            request.Headers.Add("X-Forwarded-For", $"192.0.2.{attempt + 1}");
            using var response = await client.SendAsync(request);
            using var problem = await AssertProblemAsync(response,
                attempt < 5 ? HttpStatusCode.BadRequest : HttpStatusCode.TooManyRequests);
            if (attempt == 5)
            {
                Assert.NotNull(response.Headers.RetryAfter);
            }
        }
        using var health = await client.GetAsync("/health");
        Assert.Equal(HttpStatusCode.OK, health.StatusCode);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Body_limit_covers_requests_with_and_without_content_length(bool declareLength)
    {
        await using var factory = new FictionalJwtApiFactory();
        using var client = factory.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Post, Path)
        {
            Content = new UnboundedContent(new byte[8193]),
        };
        request.Content.Headers.ContentType = new("application/json");
        if (declareLength)
        {
            request.Content.Headers.ContentLength = 8193;
        }
        using var response = await client.SendAsync(request);
        using var problem = await AssertProblemAsync(response, HttpStatusCode.RequestEntityTooLarge);
    }

    [PatientRegistrationPostgresFact]
    public async Task Registration_is_atomic_and_concurrent_requests_share_the_unique_email_constraint()
    {
        var connection = new NpgsqlConnectionStringBuilder(Environment.GetEnvironmentVariable(ConnectionVariable));
        Assert.Equal("127.0.0.1", connection.Host);
        Assert.NotEqual(55432, connection.Port);
        Assert.Equal("puntomed_patient_registration_test", connection.Database);
        using var logs = new CapturedLogs();
        var writes = new RegistrationWrites();
        await using var factory = new FictionalJwtApiFactory().WithWebHostBuilder(builder =>
        {
            builder.ConfigureLogging(logging => logging.AddProvider(logs));
            builder.ConfigureTestServices(services => services.AddDbContext<IdentityDbContext>(options =>
                options.UseNpgsql(connection.ConnectionString).AddInterceptors(writes)));
        });
        using var client = factory.CreateClient();
        await using var inspection = factory.Services.CreateAsyncScope();
        var context = inspection.ServiceProvider.GetRequiredService<IdentityDbContext>();
        Assert.Equal(connection.ConnectionString, context.Database.GetConnectionString());
        Assert.Empty(await context.Users.ToListAsync());
        Assert.Empty(await context.Roles.ToListAsync());

        using (var absent = await RegisterAsync(client, "absent@example.test"))
        using (await AssertProblemAsync(absent, HttpStatusCode.ServiceUnavailable))
        {
            Assert.Empty(await context.Users.ToListAsync());
        }
        var roles = inspection.ServiceProvider.GetRequiredService<RoleManager<IdentityRole<Guid>>>();
        foreach (var name in new[] { IdentityRoles.Patient, IdentityRoles.Admin, IdentityRoles.Professional })
        {
            Assert.True((await roles.CreateAsync(new IdentityRole<Guid>(name) { Id = Guid.NewGuid() })).Succeeded);
        }

        var email = "ana.o'brien@example.test";
        using var created = await RegisterAsync(client, $"  {email}  ", "  Ana María  ");
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        using var createdBody = JsonDocument.Parse(await created.Content.ReadAsStringAsync());
        Assert.Equal(2, createdBody.RootElement.EnumerateObject().Count());
        var userId = createdBody.RootElement.GetProperty("userId").GetGuid();
        var patientId = createdBody.RootElement.GetProperty("patientId").GetGuid();
        var patient = await context.Patients.AsNoTracking().SingleAsync();
        var user = await context.Users.AsNoTracking().SingleAsync();
        Assert.Equal(userId, user.Id);
        Assert.Equal(userId, patient.UserId);
        Assert.Equal(patientId, patient.Id);
        Assert.Equal("Ana María", patient.DisplayName);
        Assert.Equal(email, user.Email);
        Assert.True(user.IsActive);
        Assert.NotNull(user.PasswordHash);
        Assert.NotEqual(Password, user.PasswordHash);
        var hasher = inspection.ServiceProvider.GetRequiredService<IPasswordHasher<ApplicationUser>>();
        Assert.NotEqual(PasswordVerificationResult.Failed, hasher.VerifyHashedPassword(user, user.PasswordHash, Password));
        Assert.Equal(PasswordVerificationResult.Failed, hasher.VerifyHashedPassword(user, user.PasswordHash, Password.Trim()));
        var users = inspection.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        Assert.Equal(users.NormalizeEmail(email), user.NormalizedEmail);
        Assert.Equal(users.NormalizeName(email), user.NormalizedUserName);
        Assert.Equal(new[] { IdentityRoles.Patient }, await users.GetRolesAsync(user));

        foreach (var duplicate in new[] { email, email.ToUpperInvariant() })
        {
            using var response = await RegisterAsync(client, duplicate);
            using var problem = await AssertProblemAsync(response, HttpStatusCode.Conflict, "code");
            Assert.Equal("email_already_registered", problem.RootElement.GetProperty("code").GetString());
            Assert.DoesNotContain(email, await response.Content.ReadAsStringAsync(), StringComparison.OrdinalIgnoreCase);
        }
        await using var rollbackFactory = factory.WithWebHostBuilder(_ => { });
        using var rollbackClient = rollbackFactory.CreateClient();
        foreach (var step in new[] { "user", "role", "profile" })
        {
            using var failure = await RegisterAsync(rollbackClient, $"rollback-{step}@example.test");
            using var problem = await AssertProblemAsync(failure, HttpStatusCode.InternalServerError);
            Assert.Equal(1, await context.Users.CountAsync());
            Assert.Equal(1, await context.Patients.CountAsync());
            Assert.Equal(1, await context.UserRoles.CountAsync());
            Assert.DoesNotContain("Simulated internal failure", await failure.Content.ReadAsStringAsync());
        }

        // Each request obtains its own scope. The interceptor waits for both before either insert.
        await using var concurrentFactory = factory.WithWebHostBuilder(_ => { });
        using var concurrentClient = concurrentFactory.CreateClient();
        var race = await Task.WhenAll(RegisterAsync(concurrentClient, "race@example.test"),
            RegisterAsync(concurrentClient, "RACE@example.test"));
        foreach (var response in race)
        {
            response.Dispose();
        }
        Assert.Equal(2, writes.RacingContexts.Distinct().Count());
        Assert.Equal(new[] { HttpStatusCode.Created, HttpStatusCode.Conflict }, race.Select(r => r.StatusCode).Order());
        Assert.Equal(2, await context.Users.CountAsync());
        Assert.Equal(2, await context.Patients.CountAsync());
        Assert.Equal(2, await context.UserRoles.CountAsync());

        foreach (var invalidPassword in new[] { new string('a', 14), new string('b', 129) })
        {
            using var response = await RegisterAsync(concurrentClient, "invalid@example.test", password: invalidPassword);
            using var problem = await AssertProblemAsync(response, HttpStatusCode.BadRequest, "errors");
            Assert.True(problem.RootElement.GetProperty("errors").TryGetProperty("password", out _));
            Assert.DoesNotContain(invalidPassword, await response.Content.ReadAsStringAsync());
        }
        Assert.Equal(2, await context.Users.CountAsync());
        Assert.DoesNotContain(logs.Messages, message => message.Contains(Password, StringComparison.Ordinal) ||
            message.Contains(user.PasswordHash, StringComparison.Ordinal));
    }

    private static Task<HttpResponseMessage> RegisterAsync(HttpClient client, string email,
        string displayName = "Ana", string password = Password) =>
        client.PostAsJsonAsync(Path, new { displayName, email, password });

    private static async Task<JsonDocument> AssertProblemAsync(HttpResponseMessage response,
        HttpStatusCode status, string? property = null)
    {
        Assert.Equal(status, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal((int)status, document.RootElement.GetProperty("status").GetInt32());
        if (property is not null)
        {
            Assert.True(document.RootElement.TryGetProperty(property, out _));
        }
        return document;
    }

    private sealed class UnboundedContent(byte[] body) : HttpContent
    {
        protected override bool TryComputeLength(out long length)
        {
            length = 0;
            return false;
        }
        protected override Task SerializeToStreamAsync(Stream stream, TransportContext? context) =>
            stream.WriteAsync(body).AsTask();
    }

    private sealed class RegistrationWrites : SaveChangesInterceptor
    {
        private readonly TaskCompletionSource _ready = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private int _arrivals;
        public ConcurrentBag<Guid> RacingContexts { get; } = [];

        public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(
            DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
        {
            var context = eventData.Context!;
            var user = context.ChangeTracker.Entries<ApplicationUser>().SingleOrDefault();
            if ((user?.Entity.Email == "rollback-user@example.test" && user.State == EntityState.Added) ||
                (user?.Entity.Email == "rollback-role@example.test" &&
                    context.ChangeTracker.Entries<IdentityUserRole<Guid>>().Any(entry => entry.State == EntityState.Added)) ||
                (user?.Entity.Email == "rollback-profile@example.test" &&
                    context.ChangeTracker.Entries<Patient>().Any(entry => entry.State == EntityState.Added)))
            {
                throw new InvalidOperationException("Simulated internal failure");
            }

            if (context.ChangeTracker.Entries<ApplicationUser>().Any(entry =>
                entry.State == EntityState.Added && entry.Entity.NormalizedEmail == "RACE@EXAMPLE.TEST"))
            {
                RacingContexts.Add(context.ContextId.InstanceId);
                if (Interlocked.Increment(ref _arrivals) == 2)
                {
                    _ready.SetResult();
                }
                await _ready.Task.WaitAsync(TimeSpan.FromSeconds(10), cancellationToken);
            }
            return result;
        }
    }

    private sealed class CapturedLogs : ILoggerProvider
    {
        public ConcurrentQueue<string> Messages { get; } = new();
        public ILogger CreateLogger(string categoryName) => new CaptureLogger(Messages);
        public void Dispose() { }

        private sealed class CaptureLogger(ConcurrentQueue<string> messages) : ILogger
        {
            public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
            public bool IsEnabled(LogLevel logLevel) => true;
            public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
                Func<TState, Exception?, string> formatter) =>
                messages.Enqueue(formatter(state, exception) + exception?.ToString());
        }
    }
}

internal sealed class PatientRegistrationPostgresFactAttribute : FactAttribute
{
    public PatientRegistrationPostgresFactAttribute()
    {
        if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable(PatientRegistrationTests.ConnectionVariable)))
        {
            Skip = "Requires an isolated local PostgreSQL database for registration tests.";
        }
    }
}
