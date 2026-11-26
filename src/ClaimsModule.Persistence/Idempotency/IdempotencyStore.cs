using System.Globalization;
using ClaimsModule.Application.Abstractions;
using ClaimsModule.Application.Claims;
using Microsoft.EntityFrameworkCore;

namespace ClaimsModule.Persistence.Idempotency;

internal sealed class IdempotencyStore(ClaimsDbContext context, TimeProvider timeProvider) : IIdempotencyStore, IIdempotencyMaintenance
{
    public Task<bool> TryLockAsync(Guid organisationId, string key, CancellationToken cancellationToken = default) =>
        context.TryAcquireTransactionLockAsync(
            string.Create(CultureInfo.InvariantCulture, $"idempotency:{organisationId:N}:{key}"),
            TimeSpan.Zero,
            cancellationToken);

    public async Task<StoredResponse?> FindAsync(Guid organisationId, string key, CancellationToken cancellationToken = default) =>
        await context.IdempotencyRecords
            .AsNoTracking()
            .Where(r => r.OrganisationId == organisationId && r.Key == key)
            .Select(r => new StoredResponse(r.RequestHash, r.StatusCode, r.ContentType, r.ResponseBody))
            .FirstOrDefaultAsync(cancellationToken);

    public void Add(Guid organisationId, string key, StoredResponse response) =>
        context.IdempotencyRecords.Add(new IdempotencyRecord(
            organisationId, key, response.RequestHash, response.StatusCode, response.ContentType, response.Body, timeProvider.GetUtcNow()));

    // Used for 4xx outcomes after the request transaction rolled back; bypasses the change tracker, which may still
    // hold the entities of the failed command.
    public async Task SaveOutsideTransactionAsync(Guid organisationId, string key, StoredResponse response, CancellationToken cancellationToken = default)
    {
        var now = timeProvider.GetUtcNow();
        await context.Database.ExecuteSqlInterpolatedAsync(
            $"""
            INSERT INTO [IdempotencyRecords] ([OrganisationId], [Key], [RequestHash], [StatusCode], [ContentType], [ResponseBody], [CreatedAt])
            SELECT {organisationId}, {key}, {response.RequestHash}, {response.StatusCode}, {response.ContentType}, {response.Body}, {now}
            WHERE NOT EXISTS (SELECT 1 FROM [IdempotencyRecords] WITH (UPDLOCK, HOLDLOCK) WHERE [OrganisationId] = {organisationId} AND [Key] = {key})
            """,
            cancellationToken);
    }

    public Task<int> PurgeAsync(Guid organisationId, DateTimeOffset olderThan, CancellationToken cancellationToken = default) =>
        context.IdempotencyRecords
            .Where(r => r.OrganisationId == organisationId && r.CreatedAt < olderThan)
            .ExecuteDeleteAsync(cancellationToken);
}
