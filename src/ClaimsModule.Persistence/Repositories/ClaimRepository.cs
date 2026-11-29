using ClaimsModule.Domain.Claims;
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
