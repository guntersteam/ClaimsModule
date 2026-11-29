using ClaimsModule.Application.Abstractions;
using ClaimsModule.Domain.Common;
using ClaimsModule.Domain.Shared;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Microsoft.Extensions.Logging.Abstractions;

namespace ClaimsModule.Persistence;

// Used by `dotnet ef` so migrations can be created and applied without booting the API host.
// Connection string: environment variable ConnectionStrings__ClaimsDb, falling back to LocalDB.
internal sealed class DesignTimeDbContextFactory : IDesignTimeDbContextFactory<ClaimsDbContext>
{
    private const string FallbackConnectionString =
        "Server=(localdb)\\MSSQLLocalDB;Database=ClaimsModule;Trusted_Connection=True;TrustServerCertificate=True";

    public ClaimsDbContext CreateDbContext(string[] args)
    {
        var connectionString = Environment.GetEnvironmentVariable($"ConnectionStrings__{DependencyInjection.ConnectionStringName}")
            ?? FallbackConnectionString;

        var options = new DbContextOptionsBuilder<ClaimsDbContext>();
        DependencyInjection.ConfigureDbContext(options, connectionString);

        return new ClaimsDbContext(options.Options, new DesignTimeUser(), new NoDispatch(), TimeProvider.System, NullLogger<ClaimsDbContext>.Instance);
    }

    private sealed class DesignTimeUser : ICurrentUser
    {
        public bool IsAuthenticated => false;

        public bool IsSystem => true;

        public Guid? UserId => null;

        public string? DisplayName => null;

        public UserRole? Role => null;

        public Guid? OrganisationId => null;
    }

    private sealed class NoDispatch : IDomainEventDispatcher
    {
        public Task DispatchAsync(IReadOnlyCollection<IDomainEvent> domainEvents, CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task DispatchCommittedAsync(IReadOnlyCollection<IDomainEvent> domainEvents, CancellationToken cancellationToken = default) => Task.CompletedTask;
    }
}
