using ClaimsModule.Application.Abstractions;
using ClaimsModule.Application.Common;
using ClaimsModule.Domain.Auditing;
using ClaimsModule.Domain.Claims;
using ClaimsModule.Domain.Common;
using ClaimsModule.Domain.Documents;
using ClaimsModule.Domain.Policies;
using ClaimsModule.Domain.ReferenceData;
using ClaimsModule.Domain.Reserves;
using ClaimsModule.Domain.Shared;
using ClaimsModule.Persistence.Conventions;
using ClaimsModule.Persistence.Idempotency;
using ClaimsModule.Persistence.Sequences;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Logging;

namespace ClaimsModule.Persistence;

public sealed class ClaimsDbContext(
    DbContextOptions<ClaimsDbContext> options,
    ICurrentUser currentUser,
    IDomainEventDispatcher domainEventDispatcher,
    TimeProvider timeProvider,
    ILogger<ClaimsDbContext> logger) : DbContext(options), IUnitOfWork
{
    private const int MaxDispatchRounds = 10;
    private readonly List<IDomainEvent> _eventsAwaitingCommit = [];

    public DbSet<Claim> Claims => Set<Claim>();

    public DbSet<ReserveComponent> ReserveComponents => Set<ReserveComponent>();

    public DbSet<ClaimDocument> ClaimDocuments => Set<ClaimDocument>();

    public DbSet<Policy> Policies => Set<Policy>();

    public DbSet<CauseOfLossCode> CauseOfLossCodes => Set<CauseOfLossCode>();

    public DbSet<AuditLogEntry> AuditLogEntries => Set<AuditLogEntry>();

    public DbSet<ClaimNumberSequence> ClaimNumberSequences => Set<ClaimNumberSequence>();

    public DbSet<IdempotencyRecord> IdempotencyRecords => Set<IdempotencyRecord>();

    // Read by the global query filter on every query. Without an organisation context it is Guid.Empty,
    // so tenant-owned data is never returned unfiltered.
    internal Guid CurrentOrganisationId => currentUser.OrganisationId ?? Guid.Empty;

    Task IUnitOfWork.SaveChangesAsync(CancellationToken cancellationToken) => SaveChangesAsync(cancellationToken);

    public async Task<TResult> ExecuteInTransactionAsync<TResult>(
        Func<CancellationToken, Task<TResult>> operation,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(operation);

        if (Database.CurrentTransaction is not null)
        {
            return await operation(cancellationToken);
        }

        var strategy = Database.CreateExecutionStrategy();
        var result = await strategy.ExecuteAsync(
            async ct =>
            {
                await using var transaction = await Database.BeginTransactionAsync(ct);
                try
                {
                    var value = await operation(ct);
                    await transaction.CommitAsync(ct);
                    return value;
                }
                catch
                {
                    _eventsAwaitingCommit.Clear();
                    throw;
                }
            },
            cancellationToken);

        await PublishCommittedEventsAsync(cancellationToken);
        return result;
    }

    public async Task<bool> TryAcquireTransactionLockAsync(string resource, TimeSpan timeout, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(resource);
        var transaction = Database.CurrentTransaction
            ?? throw new InvalidOperationException("A transaction-scoped lock requires an active transaction.");

        var connection = Database.GetDbConnection();
        await using var command = connection.CreateCommand();
        command.Transaction = transaction.GetDbTransaction();
        command.CommandText = "DECLARE @result int; EXEC @result = sp_getapplock @Resource = @resource, @LockMode = 'Exclusive', @LockOwner = 'Transaction', @LockTimeout = @timeout; SELECT @result;";
        AddParameter(command, "@resource", System.Data.DbType.String, resource);
        AddParameter(command, "@timeout", System.Data.DbType.Int32, (int)timeout.TotalMilliseconds);

        var result = Convert.ToInt32(await command.ExecuteScalarAsync(cancellationToken), System.Globalization.CultureInfo.InvariantCulture);
        return result >= 0;
    }

    public override async Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        await DispatchDomainEventsAsync(cancellationToken);
        PromoteChangedAggregates();
        EnforceTenantOnWrites();
        ApplyAuditColumnsAndSoftDelete();
        GuardAppendOnlyAuditLog();

        int affected;
        try
        {
            affected = await base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
        }
        catch (DbUpdateConcurrencyException ex)
        {
            _eventsAwaitingCommit.Clear();
            throw new ConcurrencyConflictException("The record was modified by another user. Reload it and try again.", ex);
        }

        foreach (var entry in ChangeTracker.Entries<AggregateRoot>())
        {
            entry.Entity.AcceptChanges();
        }

        if (Database.CurrentTransaction is null)
        {
            await PublishCommittedEventsAsync(cancellationToken);
        }

        return affected;
    }

    public override int SaveChanges(bool acceptAllChangesOnSuccess) =>
        throw new NotSupportedException("Use SaveChangesAsync: saving dispatches domain events asynchronously.");

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(ClaimsDbContext).Assembly);
        modelBuilder.ApplyClaimsConventions(this);
    }

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        configurationBuilder.Properties<decimal>().HavePrecision(19, 4);
        configurationBuilder.Properties<DateTimeOffset>().HavePrecision(7);
        configurationBuilder.Properties<Money>().HaveConversion<MoneyConverter>().HavePrecision(19, 4);
        configurationBuilder.Properties<ClaimNumber>().HaveConversion<ClaimNumberConverter>();
        configurationBuilder.Properties<GlIdempotencyKey>().HaveConversion<GlIdempotencyKeyConverter>();
    }

    private static void AddParameter(System.Data.Common.DbCommand command, string name, System.Data.DbType type, object value)
    {
        var parameter = command.CreateParameter();
        parameter.ParameterName = name;
        parameter.DbType = type;
        parameter.Value = value;
        command.Parameters.Add(parameter);
    }

    private async Task DispatchDomainEventsAsync(CancellationToken cancellationToken)
    {
        for (var round = 0; round < MaxDispatchRounds; round++)
        {
            var events = ChangeTracker.Entries<AggregateRoot>()
                .Select(e => e.Entity)
                .Where(a => a.DomainEvents.Count > 0)
                .ToList()
                .SelectMany(a => a.DequeueDomainEvents())
                .OrderBy(e => e.OccurredAt)
                .ToList();

            if (events.Count == 0)
            {
                return;
            }

            await domainEventDispatcher.DispatchAsync(events, cancellationToken);
            _eventsAwaitingCommit.AddRange(events);
        }

        throw new InvalidOperationException("Domain event handlers kept raising new events; possible event loop.");
    }

    // A change to a child entity must still update the root row (UpdatedAt, RowVer) — decision D-07.
    private void PromoteChangedAggregates()
    {
        foreach (var entry in ChangeTracker.Entries<AggregateRoot>())
        {
            if (entry.Entity.HasUnsavedChanges && entry.State == EntityState.Unchanged)
            {
                entry.State = EntityState.Modified;
            }
        }
    }

    // Decision Q11: tenant-owned rows can only be written for the caller's organisation, never without one.
    private void EnforceTenantOnWrites()
    {
        var tenantEntries = ChangeTracker.Entries()
            .Where(e => e.State is EntityState.Added or EntityState.Modified or EntityState.Deleted)
            .Where(e => ModelConventions.IsTenantOwned(e.Metadata))
            .ToList();

        if (tenantEntries.Count == 0)
        {
            return;
        }

        if (currentUser.OrganisationId is not { } organisationId || organisationId == Guid.Empty)
        {
            throw new ForbiddenAccessException("Changes require an organisation context.");
        }

        foreach (var entry in tenantEntries)
        {
            if ((Guid)entry.Property(ShadowProperties.OrganisationId).CurrentValue! != organisationId)
            {
                throw new ForbiddenAccessException("Data of another organisation cannot be changed.");
            }
        }
    }

    private void ApplyAuditColumnsAndSoftDelete()
    {
        var now = timeProvider.GetUtcNow();
        var userId = currentUser.UserId;

        foreach (var entry in ChangeTracker.Entries())
        {
            if (entry.Metadata.IsOwned() || entry.Metadata.FindProperty(ShadowProperties.CreatedAt) is null
                || entry.Metadata.ClrType == typeof(AuditLogEntry) || entry.Metadata.ClrType == typeof(ClaimNumberSequence)
                || entry.Metadata.ClrType == typeof(IdempotencyRecord))
            {
                continue;
            }

            switch (entry.State)
            {
                case EntityState.Added:
                    entry.Property(ShadowProperties.CreatedAt).CurrentValue = now;
                    entry.Property(ShadowProperties.UserCreated).CurrentValue = userId;
                    break;

                case EntityState.Modified:
                    entry.Property(ShadowProperties.UpdatedAt).CurrentValue = now;
                    entry.Property(ShadowProperties.UserModified).CurrentValue = userId;
                    break;

                case EntityState.Deleted:
                    entry.State = EntityState.Modified;
                    entry.Property(ShadowProperties.IsDeleted).CurrentValue = true;
                    entry.Property(ShadowProperties.DeletedAt).CurrentValue = now;
                    entry.Property(ShadowProperties.UpdatedAt).CurrentValue = now;
                    entry.Property(ShadowProperties.UserModified).CurrentValue = userId;
                    break;
            }
        }
    }

    // BR-A-01: audit entries are insert-only (the database trigger is the second line of defence).
    private void GuardAppendOnlyAuditLog()
    {
        if (ChangeTracker.Entries<AuditLogEntry>().Any(e => e.State is EntityState.Modified or EntityState.Deleted))
        {
            throw new InvalidOperationException("ClaimAuditLogs is append-only: audit entries cannot be updated or deleted.");
        }
    }

    private async Task PublishCommittedEventsAsync(CancellationToken cancellationToken)
    {
        if (_eventsAwaitingCommit.Count == 0)
        {
            return;
        }

        var events = _eventsAwaitingCommit.ToList();
        _eventsAwaitingCommit.Clear();

        try
        {
            await domainEventDispatcher.DispatchCommittedAsync(events, cancellationToken);
        }
        catch (Exception ex)
        {
            // The transaction is already committed; a failed side effect must not turn it into an error.
            logger.LogError(ex, "Publishing {Count} committed domain events failed.", events.Count);
        }
    }
}
