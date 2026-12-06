using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using PuntoMed.Modules.Scheduling;
using PuntoMed.Modules.Scheduling.Application;
using PuntoMed.Modules.Scheduling.Domain;
using PuntoMed.Modules.Scheduling.Infrastructure;
using Xunit;

namespace PuntoMed.Tests.Scheduling;

public sealed class WeeklySchedulePersistenceTests(SchedulingPostgresFixture fixture)
    : IClassFixture<SchedulingPostgresFixture>
{
    private static readonly WorkingInterval[] FirstWeek = [Interval(1, 7, 12), Interval(3, 16, 20)];
    private static readonly WorkingInterval[] SecondWeek = [Interval(2, 8, 13), Interval(6, 9, 12)];

    [SchedulingPostgresFact]
    public async Task Migration_uses_its_own_history_and_local_time_column_types()
    {
        await using var scope = fixture.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<SchedulingDbContext>();
        Assert.Contains(await db.Database.GetAppliedMigrationsAsync(), migration => migration.EndsWith("_InitialScheduling"));
        Assert.False(db.Database.HasPendingModelChanges());

        var historySchemas = await db.Database.SqlQuery<string>($"""
            SELECT table_schema AS "Value" FROM information_schema.tables WHERE table_name = '__EFMigrationsHistory'
            """).ToListAsync();
        Assert.Equal("scheduling", Assert.Single(historySchemas));

        var columnTypes = await db.Database.SqlQuery<string>($"""
            SELECT data_type AS "Value" FROM information_schema.columns
            WHERE table_schema = 'scheduling' AND table_name = 'working_schedules'
                AND column_name IN ('StartTime', 'EndTime')
            """).ToListAsync();
        Assert.Equal(2, columnTypes.Count);
        Assert.All(columnTypes, type => Assert.Equal("time without time zone", type));
    }

    [SchedulingPostgresFact]
    public async Task Schedules_reload_in_order_and_are_independent_per_professional()
    {
        var first = Guid.NewGuid();
        var second = Guid.NewGuid();
        Assert.Empty(await ReadAsync(first));
        await SaveAsync(first, FirstWeek.Reverse());
        await SaveAsync(second, SecondWeek);
        Assert.Equal(FirstWeek, await ReadAsync(first));
        Assert.Equal(SecondWeek, await ReadAsync(second));
        await SaveAsync(first, []);
        Assert.Empty(await ReadAsync(first));
        Assert.Equal(SecondWeek, await ReadAsync(second));
        Assert.Equal(1, await OwnerCountAsync(first));
    }

    [SchedulingPostgresFact]
    public async Task A_first_save_can_be_empty_and_later_receive_intervals()
    {
        var professional = Guid.NewGuid();
        await SaveAsync(professional, []);
        Assert.Empty(await ReadAsync(professional));
        Assert.Equal(1, await OwnerCountAsync(professional));
        await SaveAsync(professional, FirstWeek);
        Assert.Equal(FirstWeek, await ReadAsync(professional));
    }

    [SchedulingPostgresFact]
    public async Task Invalid_replacement_preserves_the_saved_schedule()
    {
        var professional = Guid.NewGuid();
        await SaveAsync(professional, FirstWeek);
        await Assert.ThrowsAsync<ArgumentException>(() => SaveAsync(professional,
            [Interval(2, 7, 12), Interval(2, 9, 10)]));
        Assert.Equal(FirstWeek, await ReadAsync(professional));
    }

    [SchedulingPostgresFact]
    public async Task A_failure_after_delete_rolls_back_and_the_same_scope_can_retry()
    {
        var professional = Guid.NewGuid();
        await SaveAsync(professional, FirstWeek);
        var fault = new FailNextCommit();
        var services = new ServiceCollection();
        services.AddSchedulingModule(fixture.ConnectionString);
        services.AddDbContext<SchedulingDbContext>(options => options.AddInterceptors(fault));
        await using var provider = services.BuildServiceProvider();
        await using var scope = provider.CreateAsyncScope();
        var store = scope.ServiceProvider.GetRequiredService<IWeeklyScheduleStore>();

        await Assert.ThrowsAsync<InvalidOperationException>(() => store.ReplaceAsync(professional, SecondWeek));
        Assert.Equal(FirstWeek, await ReadAsync(professional));
        await store.ReplaceAsync(professional, SecondWeek);
        Assert.Equal(SecondWeek, await ReadAsync(professional));
    }

    [SchedulingPostgresFact]
    public async Task Concurrent_first_saves_create_one_owner_and_store_one_complete_schedule()
    {
        var professional = Guid.NewGuid();
        await RaceAsync(professional, FirstWeek, SecondWeek);
        Assert.Equal(1, await OwnerCountAsync(professional));
        AssertComplete(await ReadAsync(professional), FirstWeek, SecondWeek);
    }

    [SchedulingPostgresFact]
    public async Task Concurrent_replacements_after_clear_store_one_complete_schedule()
    {
        var professional = Guid.NewGuid();
        await SaveAsync(professional, FirstWeek);
        await SaveAsync(professional, []);
        await RaceAsync(professional, FirstWeek, SecondWeek);
        Assert.Equal(1, await OwnerCountAsync(professional));
        AssertComplete(await ReadAsync(professional), FirstWeek, SecondWeek);
    }

    [SchedulingPostgresFact]
    public async Task Second_first_save_waits_on_a_distinct_postgres_connection()
    {
        var professional = Guid.NewGuid();
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(20));
        var pause = new PauseBeforeCommit();
        var writerName = "schedule_test_" + Guid.NewGuid().ToString("N");
        var secondConnection = new NpgsqlConnectionStringBuilder(fixture.ConnectionString)
        {
            ApplicationName = writerName,
        };

        var firstServices = new ServiceCollection();
        firstServices.AddSchedulingModule(fixture.ConnectionString);
        firstServices.AddDbContext<SchedulingDbContext>(options => options.AddInterceptors(pause));
        await using var firstProvider = firstServices.BuildServiceProvider();
        await using var secondProvider = new ServiceCollection()
            .AddSchedulingModule(secondConnection.ConnectionString).BuildServiceProvider();
        await using var reader = fixture.Services.CreateAsyncScope();
        await using var first = firstProvider.CreateAsyncScope();
        await using var second = secondProvider.CreateAsyncScope();
        var firstWrite = first.ServiceProvider.GetRequiredService<IWeeklyScheduleStore>()
            .ReplaceAsync(professional, FirstWeek, timeout.Token);
        Task? secondWrite = null;
        try
        {
            var firstPid = await pause.Entered.Task.WaitAsync(timeout.Token);
            secondWrite = second.ServiceProvider.GetRequiredService<IWeeklyScheduleStore>()
                .ReplaceAsync(professional, SecondWeek, timeout.Token);
            var observer = reader.ServiceProvider.GetRequiredService<SchedulingDbContext>();
            while (true)
            {
                var waiting = await observer.Database.SqlQuery<int>($"""
                    SELECT pid AS "Value" FROM pg_stat_activity
                    WHERE application_name = {writerName} AND wait_event_type = 'Lock'
                    """).ToListAsync(timeout.Token);
                if (waiting.Count > 0)
                {
                    Assert.NotEqual(firstPid, Assert.Single(waiting));
                    break;
                }
                await Task.Delay(25, timeout.Token);
            }
            Assert.Empty(await ReadAsync(professional));
        }
        finally
        {
            pause.Release.TrySetResult();
            await firstWrite;
            if (secondWrite is not null) await secondWrite;
        }
        Assert.Equal(1, await OwnerCountAsync(professional));
        Assert.Equal(SecondWeek, await ReadAsync(professional));
    }

    [SchedulingPostgresFact]
    public async Task Database_rejects_invalid_weekdays_ranges_precision_and_duplicates()
    {
        var professional = Guid.NewGuid();
        await SaveAsync(professional, FirstWeek);
        await using var scope = fixture.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<SchedulingDbContext>();
        await AssertConstraintAsync(0, new TimeOnly(7, 0), new TimeOnly(12, 0), "23514");
        await AssertConstraintAsync(1, new TimeOnly(12, 0), new TimeOnly(7, 0), "23514");
        await AssertConstraintAsync(1, new TimeOnly(7, 0, 1), new TimeOnly(12, 0), "23514");
        await AssertConstraintAsync(1, new TimeOnly(7, 0), new TimeOnly(12, 0), "23505");

        async Task AssertConstraintAsync(int day, TimeOnly start, TimeOnly end, string sqlState)
        {
            var error = await Assert.ThrowsAsync<PostgresException>(() => db.Database.ExecuteSqlInterpolatedAsync($"""
                INSERT INTO scheduling.working_schedules ("Id", "ProfessionalId", "DayOfWeek", "StartTime", "EndTime")
                VALUES ({Guid.NewGuid()}, {professional}, {day}, {start}, {end})
                """));
            Assert.Equal(sqlState, error.SqlState);
            Assert.Equal("scheduling", error.SchemaName);
        }
    }

    private async Task RaceAsync(Guid professional, WorkingInterval[] first, WorkingInterval[] second)
    {
        var start = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(20));
        var left = SaveAfterSignalAsync(first);
        var right = SaveAfterSignalAsync(second);
        start.SetResult();
        await Task.WhenAll(left, right).WaitAsync(timeout.Token);

        async Task SaveAfterSignalAsync(WorkingInterval[] intervals)
        {
            await using var scope = fixture.Services.CreateAsyncScope();
            var store = scope.ServiceProvider.GetRequiredService<IWeeklyScheduleStore>();
            await start.Task.WaitAsync(timeout.Token);
            await store.ReplaceAsync(professional, intervals, timeout.Token);
        }
    }

    private async Task SaveAsync(Guid professional, IEnumerable<WorkingInterval> intervals)
    {
        await using var scope = fixture.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<IWeeklyScheduleStore>().ReplaceAsync(professional, intervals);
    }

    private async Task<IReadOnlyList<WorkingInterval>> ReadAsync(Guid professional)
    {
        await using var scope = fixture.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<IWeeklyScheduleStore>().GetAsync(professional);
    }

    private async Task<int> OwnerCountAsync(Guid professional)
    {
        await using var scope = fixture.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<SchedulingDbContext>();
        return (await db.Database.SqlQuery<int>($"""
            SELECT count(*)::int AS "Value" FROM scheduling.schedule_owners WHERE "ProfessionalId" = {professional}
            """).ToListAsync()).Single();
    }

    private static void AssertComplete(IReadOnlyList<WorkingInterval> actual, WorkingInterval[] first, WorkingInterval[] second) =>
        Assert.True(actual.SequenceEqual(first) || actual.SequenceEqual(second),
            "The persisted schedule must exactly match one complete replacement.");

    private static WorkingInterval Interval(int day, int start, int end) =>
        new(day, new TimeOnly(start, 0), new TimeOnly(end, 0));

    private sealed class PauseBeforeCommit : SaveChangesInterceptor
    {
        internal TaskCompletionSource<int> Entered { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        internal TaskCompletionSource Release { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public override async ValueTask<int> SavedChangesAsync(SaveChangesCompletedEventData eventData, int result,
            CancellationToken cancellationToken = default)
        {
            var connection = (NpgsqlConnection)eventData.Context!.Database.GetDbConnection();
            Entered.TrySetResult(connection.ProcessID);
            await Release.Task.WaitAsync(cancellationToken);
            return result;
        }
    }

    private sealed class FailNextCommit : SaveChangesInterceptor
    {
        private bool fail = true;

        public override ValueTask<int> SavedChangesAsync(SaveChangesCompletedEventData eventData, int result,
            CancellationToken cancellationToken = default)
        {
            if (fail)
            {
                fail = false;
                throw new InvalidOperationException("Simulated failure before the replacement transaction commits.");
            }
            return ValueTask.FromResult(result);
        }
    }
}

public sealed class SchedulingPostgresFixture : IAsyncLifetime
{
    internal const string ConnectionVariable = "PUNTOMED_SCHEDULING_TEST_CONNECTION";
    internal string ConnectionString { get; private set; } = "";
    internal ServiceProvider Services { get; private set; } = null!;

    public async Task InitializeAsync()
    {
        var value = Environment.GetEnvironmentVariable(ConnectionVariable);
        if (string.IsNullOrWhiteSpace(value))
        {
            return;
        }
        var connection = new NpgsqlConnectionStringBuilder(value);
        if (connection.Host != "127.0.0.1" || connection.Port == 55432 ||
            connection.Database != "puntomed_scheduling_test")
        {
            throw new InvalidOperationException("Scheduling integration tests require a disposable local database.");
        }

        ConnectionString = connection.ConnectionString;
        Services = new ServiceCollection().AddSchedulingModule(ConnectionString).BuildServiceProvider();
        await using var scope = Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<SchedulingDbContext>().Database.MigrateAsync();
    }

    public async Task DisposeAsync()
    {
        if (Services is not null)
        {
            await Services.DisposeAsync();
        }
    }
}

internal sealed class SchedulingPostgresFactAttribute : FactAttribute
{
    public SchedulingPostgresFactAttribute()
    {
        if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable(SchedulingPostgresFixture.ConnectionVariable)))
        {
            Skip = "Requires an isolated local PostgreSQL database for Scheduling.";
        }
    }
}
