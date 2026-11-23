using ClaimsModule.Domain.Claims;
using ClaimsModule.Domain.Common;
using ClaimsModule.Domain.Shared;

namespace ClaimsModule.Application.Abstractions;

public interface IUnitOfWork
{
    Task SaveChangesAsync(CancellationToken cancellationToken = default);

    Task<TResult> ExecuteInTransactionAsync<TResult>(Func<CancellationToken, Task<TResult>> operation, CancellationToken cancellationToken = default);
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
    Guid? CorrelationId { get; }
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

public sealed record GlPostingRequest(Guid ReserveTransactionId, Guid ClaimId, string IdempotencyKey);

public interface IGlPostingScheduler
{
    void SchedulePosting(GlPostingRequest request);
}

public sealed record StoredFile(string Path, long SizeBytes);

public interface IStorageService
{
    Task<StoredFile> UploadAsync(string path, Stream content, string contentType, CancellationToken cancellationToken = default);

    Task<Uri> GetReadUrlAsync(string path, TimeSpan timeToLive, CancellationToken cancellationToken = default);

    Task DeleteAsync(string path, CancellationToken cancellationToken = default);
}
