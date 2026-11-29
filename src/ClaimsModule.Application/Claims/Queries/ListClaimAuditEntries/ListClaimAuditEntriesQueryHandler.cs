using ClaimsModule.Application.Abstractions.Messaging;
using ClaimsModule.Application.Claims.Abstractions;
using ClaimsModule.Application.Claims.Dtos;
using ClaimsModule.Application.Common;
using ClaimsModule.Domain.Claims;

namespace ClaimsModule.Application.Claims.Queries.ListClaimAuditEntries;

public sealed class ListClaimAuditEntriesQueryHandler(IClaimQueries queries) : IQueryHandler<ListClaimAuditEntriesQuery, PagedResult<AuditEntryDto>>
{
    public async Task<PagedResult<AuditEntryDto>> Handle(ListClaimAuditEntriesQuery query, CancellationToken cancellationToken)
    {
        if (!await queries.ExistsAsync(query.ClaimId, cancellationToken))
        {
            throw new NotFoundException(nameof(Claim), query.ClaimId);
        }

        var (page, pageSize) = Paging.Normalize(query.Page, query.PageSize);
        return await queries.ListAuditAsync(query.ClaimId, page, pageSize, cancellationToken);
    }
}
