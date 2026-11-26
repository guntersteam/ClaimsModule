using AutoMapper;
using AutoMapper.QueryableExtensions;
using ClaimsModule.Application.Claims;
using ClaimsModule.Application.ReferenceData;
using ClaimsModule.Domain.ReferenceData;
using ClaimsModule.Persistence.Conventions;
using Microsoft.EntityFrameworkCore;

namespace ClaimsModule.Persistence.Queries;

internal sealed class ReferenceDataQueries(ClaimsDbContext context, IMapper mapper) : IReferenceDataQueries
{
    public async Task<IReadOnlyList<CauseOfLossCodeDto>> ListActiveCauseOfLossCodesAsync(PerilCategory? perilCategory, CancellationToken cancellationToken = default) =>
        await context.CauseOfLossCodes
            .AsNoTracking()
            .Where(c => c.IsActive && (perilCategory == null || c.PerilCategory == perilCategory))
            .OrderBy(c => c.SortOrder)
            .ProjectTo<CauseOfLossCodeDto>(mapper.ConfigurationProvider)
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<PolicyDto>> SearchPoliciesAsync(string term, int maxResults, CancellationToken cancellationToken = default) =>
        await context.Policies
            .AsNoTracking()
            .Where(p => p.PolicyNumber.Contains(term) || p.ClientName.Contains(term))
            .OrderBy(p => p.PolicyNumber)
            .Take(maxResults)
            .ProjectTo<PolicyDto>(mapper.ConfigurationProvider)
            .ToListAsync(cancellationToken);
}

// The single cross-tenant read allowed by decision P3-1: organisation ids only, for background-job fan-out.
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
