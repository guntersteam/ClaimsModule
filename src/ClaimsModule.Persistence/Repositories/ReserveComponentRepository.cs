using ClaimsModule.Domain.Reserves;
using Microsoft.EntityFrameworkCore;

namespace ClaimsModule.Persistence.Repositories;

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
