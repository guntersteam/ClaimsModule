using ClaimsModule.Application.Abstractions;
using ClaimsModule.Domain.Common;
using ClaimsModule.Domain.Shared;
using ClaimsModule.Persistence.Seed;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace ClaimsModule.Persistence.IntegrationTests.Infrastructure;

// One throwaway database per test run: created from the migrations, dropped afterwards.
// Server: ConnectionStrings__ClaimsDb (CI: SQL Server 2022 container), otherwise LocalDB.
public sealed class DatabaseFixture : IAsyncLifetime
{
    private const string LocalDb = "Server=(localdb)\\MSSQLLocalDB;Trusted_Connection=True;TrustServerCertificate=True";

    public DatabaseFixture()
    {
        var server = Environment.GetEnvironmentVariable("ConnectionStrings__ClaimsDb");
        var builder = new SqlConnectionStringBuilder(string.IsNullOrWhiteSpace(server) ? LocalDb : server)
        {
            InitialCatalog = $"ClaimsModuleTests_{Guid.NewGuid():N}",
        };
        ConnectionString = builder.ConnectionString;
    }

    public string ConnectionString { get; }

    public static Guid SeededOrganisationId => SeedData.DefaultOrganisationId;

    public ClaimsDbContext CreateContext(ICurrentUser user, IDomainEventDispatcher? dispatcher = null, ICorrelationContext? correlation = null)
    {
        var options = new DbContextOptionsBuilder<ClaimsDbContext>();
        DependencyInjection.ConfigureDbContext(options, ConnectionString);
        return new ClaimsDbContext(options.Options, user, dispatcher ?? new RecordingDispatcher(), TimeProvider.System, NullLogger<ClaimsDbContext>.Instance);
    }

    public async Task<T?> ScalarAsync<T>(string sql)
    {
        await using var connection = new SqlConnection(ConnectionString);
        await connection.OpenAsync();
        await using var command = new SqlCommand(sql, connection);
        var value = await command.ExecuteScalarAsync();
        return value is null or DBNull ? default : (T)value;
    }

    public async Task ExecuteAsync(string sql)
    {
        await using var connection = new SqlConnection(ConnectionString);
        await connection.OpenAsync();
        await using var command = new SqlCommand(sql, connection);
        await command.ExecuteNonQueryAsync();
    }

    public async Task InitializeAsync()
    {
        await using var context = CreateContext(TestUser.For(SeededOrganisationId));
        await context.Database.MigrateAsync();
    }

    public async Task DisposeAsync()
    {
        await using var context = CreateContext(TestUser.For(SeededOrganisationId));
        await context.Database.EnsureDeletedAsync();
    }
}

[CollectionDefinition(Name)]
public sealed class DatabaseCollection : ICollectionFixture<DatabaseFixture>
{
    public const string Name = "Database";
}

public sealed class TestUser : ICurrentUser
{
    public bool IsAuthenticated => UserId is not null;

    public bool IsSystem => false;

    public Guid? UserId { get; init; }

    public string? DisplayName => "test-user";

    public UserRole? Role { get; init; }

    public Guid? OrganisationId { get; init; }

    public static TestUser For(Guid? organisationId) =>
        new() { UserId = Guid.NewGuid(), Role = UserRole.Handler, OrganisationId = organisationId };
}

public sealed class FixedCorrelation(Guid correlationId) : ICorrelationContext
{
    public Guid CorrelationId { get; } = correlationId;
}

public sealed class RecordingDispatcher : IDomainEventDispatcher
{
    public List<IDomainEvent> BeforeCommit { get; } = [];

    public List<IDomainEvent> AfterCommit { get; } = [];

    public Task DispatchAsync(IReadOnlyCollection<IDomainEvent> domainEvents, CancellationToken cancellationToken = default)
    {
        BeforeCommit.AddRange(domainEvents);
        return Task.CompletedTask;
    }

    public Task DispatchCommittedAsync(IReadOnlyCollection<IDomainEvent> domainEvents, CancellationToken cancellationToken = default)
    {
        AfterCommit.AddRange(domainEvents);
        return Task.CompletedTask;
    }
}
