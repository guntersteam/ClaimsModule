namespace ClaimsModule.Application.Abstractions;

// Lock + lookup + save run inside the request's transaction.
public interface IIdempotencyStore
{
    Task<bool> TryLockAsync(Guid organisationId, string key, CancellationToken cancellationToken = default);

    Task<StoredResponse?> FindAsync(Guid organisationId, string key, CancellationToken cancellationToken = default);

    void Add(Guid organisationId, string key, StoredResponse response);

    Task SaveOutsideTransactionAsync(Guid organisationId, string key, StoredResponse response, CancellationToken cancellationToken = default);
}
