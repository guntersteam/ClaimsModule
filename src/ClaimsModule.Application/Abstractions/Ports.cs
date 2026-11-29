using ClaimsModule.Domain.Claims;
using ClaimsModule.Domain.Common;
using ClaimsModule.Domain.Shared;

namespace ClaimsModule.Application.Abstractions;

public interface IUnitOfWork
{
    Task SaveChangesAsync(CancellationToken cancellationToken = default);

    Task<TResult> ExecuteInTransactionAsync<TResult>(Func<CancellationToken, Task<TResult>> operation, CancellationToken cancellationToken = default);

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
    // Name stored with each document (ClaimDocuments.StorageProvider) so later reads go to the same storage.
    string Provider { get; }

    Task<StoredFile> UploadAsync(string path, Stream content, string contentType, CancellationToken cancellationToken = default);

    Task<Uri> GetReadUrlAsync(string path, TimeSpan timeToLive, CancellationToken cancellationToken = default);

    Task DeleteAsync(string path, CancellationToken cancellationToken = default);
}

// Writes go to the configured provider; reads go to the provider a document was written to, so switching
// Storage:Provider does not orphan documents stored earlier.
public interface IStorageServiceResolver
{
    // The provider new files are written to (Storage:Provider). Throws if it is not configured.
    IStorageService Current { get; }

    // The storage a document was written to, or null when that provider is unknown or not configured here.
    IStorageService? For(string provider);
}

public sealed record DirectoryUser(Guid UserId, string DisplayName, UserRole Role, Guid OrganisationId);

public interface IUserDirectory
{
    Task<DirectoryUser?> FindAsync(Guid userId, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<DirectoryUser>> ListAsync(Guid organisationId, CancellationToken cancellationToken = default);
}

public sealed record StoredResponse(string RequestHash, int StatusCode, string? ContentType, string? Body);

// Lock + lookup + save run inside the request's transaction.
public interface IIdempotencyStore
{
    Task<bool> TryLockAsync(Guid organisationId, string key, CancellationToken cancellationToken = default);

    Task<StoredResponse?> FindAsync(Guid organisationId, string key, CancellationToken cancellationToken = default);

    void Add(Guid organisationId, string key, StoredResponse response);

    Task SaveOutsideTransactionAsync(Guid organisationId, string key, StoredResponse response, CancellationToken cancellationToken = default);
}
