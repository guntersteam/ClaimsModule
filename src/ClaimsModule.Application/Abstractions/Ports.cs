using ClaimsModule.Domain.Claims;
using ClaimsModule.Domain.Common;
using ClaimsModule.Domain.Shared;

namespace ClaimsModule.Application.Abstractions;

/// <summary>Coordinates persistence of all aggregates changed by one command (Unit of Work, [T] §2.4).</summary>
public interface IUnitOfWork
{
    /// <summary>Dispatches pending domain events (in-transaction handlers such as audit) and saves all changes.</summary>
    Task SaveChangesAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Runs <paramref name="operation"/> in a database transaction. After commit, publishes the committed domain
    /// events (side effects outside the database, such as Hangfire jobs).
    /// </summary>
    Task<TResult> ExecuteInTransactionAsync<TResult>(Func<CancellationToken, Task<TResult>> operation, CancellationToken cancellationToken = default);
}

/// <summary>The caller of the current request, or the system when running a background job.</summary>
public interface ICurrentUser
{
    bool IsAuthenticated { get; }

    /// <summary>True for background jobs: no user, access across all tenants.</summary>
    bool IsSystem { get; }

    Guid? UserId { get; }

    string? DisplayName { get; }

    UserRole? Role { get; }

    Guid? OrganisationId { get; }
}

/// <summary>Correlation id of the current HTTP request (§14.2), propagated to every audit entry.</summary>
public interface ICorrelationContext
{
    Guid? CorrelationId { get; }
}

/// <summary>Atomic, gap-free claim number generation (§5.3). Must run inside the command's transaction.</summary>
public interface IClaimNumberGenerator
{
    Task<ClaimNumber> NextAsync(Guid organisationId, int year, CancellationToken cancellationToken = default);
}

/// <summary>Bridges domain events from the persistence layer to application handlers.</summary>
public interface IDomainEventDispatcher
{
    /// <summary>Before commit, inside the transaction: handlers must only change state through the unit of work.</summary>
    Task DispatchAsync(IReadOnlyCollection<IDomainEvent> domainEvents, CancellationToken cancellationToken = default);

    /// <summary>After commit: handlers trigger side effects outside the database (integration).</summary>
    Task DispatchCommittedAsync(IReadOnlyCollection<IDomainEvent> domainEvents, CancellationToken cancellationToken = default);
}

/// <summary>Data for one audit log entry. OldValue/NewValue are serialised to JSON by the service.</summary>
public sealed record AuditRecord(
    Guid OrganisationId,
    Guid ClaimId,
    string EventType,
    string Description,
    object? OldValue = null,
    object? NewValue = null,
    Guid? RelatedEntityId = null,
    string? RelatedEntityType = null,
    Guid? ActorUserId = null,
    DateTimeOffset? OccurredAt = null);

/// <summary>
/// The only write path to the append-only ClaimAuditLog (§14.2). Entries join the current unit of work, so they
/// commit atomically with the change they describe. Adds CorrelationId, timestamp and acting user.
/// </summary>
public interface IAuditLogService
{
    void Append(AuditRecord record);
}

public sealed record GlPostingRequest(Guid ReserveTransactionId, Guid ClaimId, string IdempotencyKey);

/// <summary>Schedules the simulated General Ledger posting (§12.1). Called only after the transaction has committed.</summary>
public interface IGlPostingScheduler
{
    void SchedulePosting(GlPostingRequest request);
}

public sealed record StoredFile(string Path, long SizeBytes);

/// <summary>Binary document storage (BR-D-01..03): Azure Blob Storage or the local file system fallback.</summary>
public interface IStorageService
{
    Task<StoredFile> UploadAsync(string path, Stream content, string contentType, CancellationToken cancellationToken = default);

    /// <summary>Short-lived read URL (SAS for Azure Blob); bytes are never proxied through the API.</summary>
    Task<Uri> GetReadUrlAsync(string path, TimeSpan timeToLive, CancellationToken cancellationToken = default);

    Task DeleteAsync(string path, CancellationToken cancellationToken = default);
}
