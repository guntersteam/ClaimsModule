using ClaimsModule.Application.Abstractions.Messaging;
using ClaimsModule.Application.Claims.Abstractions;
using ClaimsModule.Application.Claims.Dtos;
using ClaimsModule.Application.Common;

namespace ClaimsModule.Application.Claims.Queries.ListClaims;

public sealed class ListClaimsQueryHandler(IClaimQueries queries, TimeProvider timeProvider)
    : IQueryHandler<ListClaimsQuery, PagedResult<ClaimSummaryDto>>
{
    public Task<PagedResult<ClaimSummaryDto>> Handle(ListClaimsQuery query, CancellationToken cancellationToken)
    {
        var (page, pageSize) = Paging.Normalize(query.Page, query.PageSize);
        var filter = new ClaimListFilter(
            query.Statuses ?? [],
            query.LossDateFrom,
            query.LossDateTo,
            query.AssignedHandlerId,
            string.IsNullOrWhiteSpace(query.CauseOfLossCode) ? null : query.CauseOfLossCode.Trim().ToUpperInvariant(),
            query.PolicyId,
            string.IsNullOrWhiteSpace(query.Search) ? null : query.Search.Trim(),
            page,
            pageSize);

        return queries.ListAsync(filter, timeProvider.GetUtcNow(), cancellationToken);
    }
}
