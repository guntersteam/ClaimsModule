namespace ClaimsModule.Application.Abstractions;

public interface IIdempotencyMaintenance
{
    Task<int> PurgeAsync(Guid organisationId, DateTimeOffset olderThan, CancellationToken cancellationToken = default);
}
