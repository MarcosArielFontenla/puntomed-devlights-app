using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using PuntoMed.Modules.Identity;
using PuntoMed.Modules.Identity.Domain;
using PuntoMed.Modules.Identity.Infrastructure.Persistence;
using Xunit;

namespace PuntoMed.Tests;

public sealed class IdentityPersistenceTests
{
    internal const string ConnectionVariable = "PUNTOMED_IDENTITY_TEST_CONNECTION";

    [Fact]
    public void Identity_migration_and_history_use_the_identity_schema()
    {
        using var provider = new ServiceCollection().AddIdentityModule(null).BuildServiceProvider();
        using var scope = provider.CreateScope();
        using var context = scope.ServiceProvider.GetRequiredService<IdentityDbContext>();

        Assert.Equal("identity", context.Model.GetDefaultSchema());
        Assert.All(context.Model.GetEntityTypes(), entity => Assert.Equal("identity", entity.GetSchema()));
        Assert.EndsWith("_InitialIdentity", Assert.Single(context.Database.GetMigrations()));
        Assert.False(context.Database.HasPendingModelChanges());

        var sql = context.GetService<IMigrator>().GenerateScript();
        Assert.Contains("""CREATE TABLE IF NOT EXISTS identity."__EFMigrationsHistory" (""", sql);
        Assert.Contains("""CREATE TABLE identity."Patients" (""", sql);
        Assert.Contains("""CREATE UNIQUE INDEX "IX_Patients_UserId" ON identity."Patients" ("UserId");""", sql);
        Assert.Contains("""CREATE UNIQUE INDEX "EmailIndex" ON identity."AspNetUsers" ("NormalizedEmail");""", sql);
        Assert.Contains("""REFERENCES identity."AspNetUsers" ("Id") ON DELETE RESTRICT""", sql);
    }

    [LocalIdentityPostgresFact]
    public async Task Patient_round_trips_in_a_new_context()
    {
        await using var context = CreateLocalContext();
        await using var transaction = await context.Database.BeginTransactionAsync();
        var user = CreateUser();
        var patient = new Patient(user.Id, "  Ana María  ");
        context.AddRange(user, patient);
        await context.SaveChangesAsync();

        await using var reader = CreateLocalContext();
        reader.Database.SetDbConnection(context.Database.GetDbConnection());
        await reader.Database.UseTransactionAsync(transaction.GetDbTransaction());
        var stored = await reader.Patients.AsNoTracking().SingleAsync(row => row.Id == patient.Id);

        Assert.NotSame(patient, stored);
        Assert.Equal(patient.Id, stored.Id);
        Assert.Equal(user.Id, stored.UserId);
        Assert.Equal("Ana María", stored.DisplayName);
    }

    [LocalIdentityPostgresFact]
    public async Task Patient_requires_an_existing_user()
    {
        await using var context = CreateLocalContext();
        await using var transaction = await context.Database.BeginTransactionAsync();
        context.Patients.Add(new Patient(Guid.NewGuid(), "Ana"));

        await AssertConstraintViolation(context, PostgresErrorCodes.ForeignKeyViolation,
            "FK_Patients_AspNetUsers_UserId");
    }

    [LocalIdentityPostgresFact]
    public async Task User_cannot_have_two_patient_profiles()
    {
        await using var context = CreateLocalContext();
        await using var transaction = await context.Database.BeginTransactionAsync();
        var user = CreateUser();
        context.AddRange(user, new Patient(user.Id, "Ana"));
        await context.SaveChangesAsync();
        context.ChangeTracker.Clear();
        context.Patients.Add(new Patient(user.Id, "Eva"));

        await AssertConstraintViolation(context, PostgresErrorCodes.UniqueViolation, "IX_Patients_UserId");
    }

    [LocalIdentityPostgresFact]
    public async Task Normalized_email_must_be_unique()
    {
        await using var context = CreateLocalContext();
        await using var transaction = await context.Database.BeginTransactionAsync();
        var first = CreateUser();
        var second = CreateUser();
        second.Email = first.Email!.ToUpperInvariant();
        second.NormalizedEmail = first.NormalizedEmail;
        context.AddRange(first, second);

        await AssertConstraintViolation(context, PostgresErrorCodes.UniqueViolation, "EmailIndex");
    }

    [LocalIdentityPostgresFact]
    public async Task User_with_a_patient_profile_cannot_be_deleted()
    {
        await using var context = CreateLocalContext();
        await using var transaction = await context.Database.BeginTransactionAsync();
        var user = CreateUser();
        context.AddRange(user, new Patient(user.Id, "Ana"));
        await context.SaveChangesAsync();
        context.ChangeTracker.Clear();

        var error = await Assert.ThrowsAsync<PostgresException>(
            () => context.Users.Where(row => row.Id == user.Id).ExecuteDeleteAsync());
        // PostgreSQL 18 reports ON DELETE RESTRICT with 23001 instead of 23503.
        Assert.Contains(error.SqlState, new[] { PostgresErrorCodes.ForeignKeyViolation, PostgresErrorCodes.RestrictViolation });
        Assert.Equal("identity", error.SchemaName);
        Assert.Equal("FK_Patients_AspNetUsers_UserId", error.ConstraintName);
    }

    [LocalIdentityPostgresFact]
    public async Task Applied_migration_is_recorded_in_the_identity_schema()
    {
        await using var context = CreateLocalContext();
        var migration = Assert.Single(context.Database.GetMigrations());
        Assert.Contains(migration, await context.Database.GetAppliedMigrationsAsync());

        var tables = await context.Database.SqlQuery<string>(
            $"""
             SELECT table_name AS "Value"
             FROM information_schema.tables
             WHERE table_schema = {"identity"}
             """).ToListAsync();
        Assert.Contains("Patients", tables);
        Assert.Contains("AspNetUsers", tables);
        Assert.Contains("__EFMigrationsHistory", tables);
    }

    private static ApplicationUser CreateUser()
    {
        var email = $"identity-test-{Guid.NewGuid():N}@example.test";
        return new ApplicationUser
        {
            Email = email,
            NormalizedEmail = email.ToUpperInvariant(),
            UserName = email,
            NormalizedUserName = email.ToUpperInvariant(),
        };
    }

    private static async Task AssertConstraintViolation(
        IdentityDbContext context, string sqlState, string constraint)
    {
        var error = await Assert.ThrowsAsync<DbUpdateException>(() => context.SaveChangesAsync());
        AssertPostgresConstraint(Assert.IsType<PostgresException>(error.InnerException), sqlState, constraint);
    }

    private static void AssertPostgresConstraint(PostgresException error, string sqlState, string constraint)
    {
        Assert.Equal(sqlState, error.SqlState);
        Assert.Equal("identity", error.SchemaName);
        Assert.Equal(constraint, error.ConstraintName);
    }

    private static IdentityDbContext CreateLocalContext()
    {
        var connection = new NpgsqlConnectionStringBuilder(Environment.GetEnvironmentVariable(ConnectionVariable));
        if (connection.Host != "127.0.0.1" || connection.Port == 55432 ||
            connection.Database != "puntomed_identity_persistence_test")
        {
            throw new InvalidOperationException("Persistence tests require an isolated local PostgreSQL database.");
        }

        var options = new DbContextOptionsBuilder<IdentityDbContext>()
            .UseNpgsql(connection.ConnectionString,
                postgres => postgres.MigrationsHistoryTable("__EFMigrationsHistory", "identity"))
            .Options;

        return new IdentityDbContext(options);
    }
}

internal sealed class LocalIdentityPostgresFactAttribute : FactAttribute
{
    public LocalIdentityPostgresFactAttribute()
    {
        if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable(IdentityPersistenceTests.ConnectionVariable)))
        {
            Skip = "Requires the migration to be applied and an explicit local PostgreSQL connection.";
        }
    }
}
