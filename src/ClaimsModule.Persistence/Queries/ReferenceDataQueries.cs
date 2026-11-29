using AutoMapper;
using AutoMapper.QueryableExtensions;
using ClaimsModule.Application.ReferenceData.Abstractions;
using ClaimsModule.Application.ReferenceData.Dtos;
using ClaimsModule.Domain.ReferenceData;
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
