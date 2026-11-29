using ClaimsModule.Application.Abstractions;
using ClaimsModule.Persistence.Conventions;
using Microsoft.EntityFrameworkCore;

namespace ClaimsModule.Persistence.Queries;

internal sealed class OrganisationQueries(ClaimsDbContext context) : IOrganisationQueries
{
    public async Task<IReadOnlyList<Guid>> ListOrganisationIdsAsync(CancellationToken cancellationToken = default) =>
        await context.Claims
            .IgnoreQueryFilters()
            .Where(c => !EF.Property<bool>(c, ShadowProperties.IsDeleted))
            .Select(c => c.OrganisationId)
            .Union(context.IdempotencyRecords.Select(r => r.OrganisationId))
            .Distinct()
            .ToListAsync(cancellationToken);
}
