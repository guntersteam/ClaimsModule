using ClaimsModule.Domain.Claims;
using ClaimsModule.Domain.Documents;
using ClaimsModule.Domain.Policies;
using ClaimsModule.Domain.ReferenceData;
using ClaimsModule.Domain.Reserves;
using Microsoft.EntityFrameworkCore;

namespace ClaimsModule.Persistence.Repositories;

internal sealed class ClaimRepository(ClaimsDbContext context) : IClaimRepository
{
    public Task<Claim?> GetByIdAsync(Guid claimId, CancellationToken cancellationToken = default) =>
        context.Claims
            .Include(c => c.LossEvent)
            .Include(c => c.Parties)
            .Include(c => c.RiskObjects)
            .AsSplitQuery()
            .FirstOrDefaultAsync(c => c.Id == claimId, cancellationToken);

    public void Add(Claim claim) => context.Claims.Add(claim);
}

internal sealed class ReserveComponentRepository(ClaimsDbContext context) : IReserveComponentRepository
{
    public async Task<IReadOnlyList<ReserveComponent>> ListByClaimAsync(Guid claimId, CancellationToken cancellationToken = default) =>
        await context.ReserveComponents
            .Include(c => c.Transactions)
            .Where(c => c.ClaimId == claimId)
            .ToListAsync(cancellationToken);

    public Task<ReserveComponent?> GetByTransactionIdAsync(Guid transactionId, CancellationToken cancellationToken = default) =>
        context.ReserveComponents
            .Include(c => c.Transactions)
            .FirstOrDefaultAsync(c => c.Transactions.Any(t => t.Id == transactionId), cancellationToken);

    public void Add(ReserveComponent component) => context.ReserveComponents.Add(component);
}

internal sealed class ClaimDocumentRepository(ClaimsDbContext context) : IClaimDocumentRepository
{
    public Task<ClaimDocument?> GetByIdAsync(Guid documentId, CancellationToken cancellationToken = default) =>
        context.ClaimDocuments.FirstOrDefaultAsync(d => d.Id == documentId, cancellationToken);

    public void Add(ClaimDocument document) => context.ClaimDocuments.Add(document);
}

internal sealed class PolicyRepository(ClaimsDbContext context) : IPolicyRepository
{
    public Task<Policy?> GetByIdAsync(Guid policyId, CancellationToken cancellationToken = default) =>
        context.Policies.FirstOrDefaultAsync(p => p.Id == policyId, cancellationToken);
}

internal sealed class CauseOfLossCodeRepository(ClaimsDbContext context) : ICauseOfLossCodeRepository
{
    public Task<CauseOfLossCode?> GetByCodeAsync(string code, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(code);
        var normalized = code.Trim().ToUpperInvariant();
        return context.CauseOfLossCodes.FirstOrDefaultAsync(c => c.Code == normalized, cancellationToken);
    }
}
