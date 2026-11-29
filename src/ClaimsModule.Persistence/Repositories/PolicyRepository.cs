using ClaimsModule.Domain.Policies;
using Microsoft.EntityFrameworkCore;

namespace ClaimsModule.Persistence.Repositories;

internal sealed class PolicyRepository(ClaimsDbContext context) : IPolicyRepository
{
    public Task<Policy?> GetByIdAsync(Guid policyId, CancellationToken cancellationToken = default) =>
        context.Policies.FirstOrDefaultAsync(p => p.Id == policyId, cancellationToken);
}
