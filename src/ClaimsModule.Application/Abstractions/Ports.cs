using ClaimsModule.Domain.Claims;
using ClaimsModule.Domain.Common;
using ClaimsModule.Domain.Shared;

namespace ClaimsModule.Application.Abstractions;

public interface IUnitOfWork
{
    Task SaveChangesAsync(CancellationToken cancellationToken = default);

    Task<TResult> ExecuteInTransactionAsync<TResult>(Func<CancellationToken, Task<TResult>> operation, CancellationToken cancellationToken = default);

    // Transaction-scoped exclusive lock on a named resource (SQL Server application lock). Released at commit/rollback.
    Task<bool> TryAcquireTransactionLockAsync(string resource, TimeSpan timeout, CancellationToken cancellationToken = default);
}

public interface ICurrentUser
{
    bool IsAuthenticated { get; }

    bool IsSystem { get; }

    Guid? UserId { get; }

    string? DisplayName { get; }

    UserRole? Role { get; }

    Guid? OrganisationId { get; }
}

public interface ICorrelationContext
{
    Guid CorrelationId { get; }
}

public interface IClaimNumberGenerator
{
    Task<ClaimNumber> NextAsync(Guid organisationId, int year, CancellationToken cancellationToken = default);
}

public interface IDomainEventDispatcher
{
    Task DispatchAsync(IReadOnlyCollection<IDomainEvent> domainEvents, CancellationToken cancellationToken = default);

    Task DispatchCommittedAsync(IReadOnlyCollection<IDomainEvent> domainEvents, CancellationToken cancellationToken = default);
}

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

public interface IAuditLogService
{
    void Append(AuditRecord record);
}

public sealed record GlPostingRequest(Guid OrganisationId, Guid ReserveTransactionId, Guid ClaimId, string IdempotencyKey);

public interface IGlPostingScheduler
{
    void SchedulePosting(GlPostingRequest request);
}

public sealed record GlJournalEntry(
    Guid OrganisationId,
    Guid ClaimId,
    Guid ReserveTransactionId,
    string IdempotencyKey,
    string DebitAccount,
    string CreditAccount,
    decimal Amount);

// Stand-in for the external General Ledger ([S] §6.5 "simulates what in production would be a real double-entry
// accounting transaction"). Implementations must treat the idempotency key as the de-duplication key.
public interface IGeneralLedger
{
    Task PostAsync(GlJournalEntry entry, CancellationToken cancellationToken = default);
}

public sealed record StoredFile(string Path, long SizeBytes);

public interface IStorageService
{
    Task<StoredFile> UploadAsync(string path, Stream content, string contentType, CancellationToken cancellationToken = default);

    Task<Uri> GetReadUrlAsync(string path, TimeSpan timeToLive, CancellationToken cancellationToken = default);

    Task DeleteAsync(string path, CancellationToken cancellationToken = default);
}

public sealed record DirectoryUser(Guid UserId, string DisplayName, UserRole Role, Guid OrganisationId);

// Stand-in for a real user directory: backed by the configured mock users (decision P3-7).
public interface IUserDirectory
{
    Task<DirectoryUser?> FindAsync(Guid userId, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<DirectoryUser>> ListAsync(Guid organisationId, CancellationToken cancellationToken = default);
}

public sealed record StoredResponse(string RequestHash, int StatusCode, string? ContentType, string? Body);

// Idempotency-Key storage ([S] §10, decision P3-3). Lock + lookup + save run inside the request's transaction.
public interface IIdempotencyStore
{
    Task<bool> TryLockAsync(Guid organisationId, string key, CancellationToken cancellationToken = default);

    Task<StoredResponse?> FindAsync(Guid organisationId, string key, CancellationToken cancellationToken = default);

    void Add(Guid organisationId, string key, StoredResponse response);

    Task SaveOutsideTransactionAsync(Guid organisationId, string key, StoredResponse response, CancellationToken cancellationToken = default);
}
