using ClaimsModule.Application.Abstractions.Messaging;
using ClaimsModule.Application.Common;
using ClaimsModule.Domain.Claims;
using FluentValidation;

namespace ClaimsModule.Application.Claims;

// [S] §10.1 GET /api/claims, §11.1 dashboard.
public sealed record ListClaimsQuery(
    IReadOnlyList<ClaimStatus>? Statuses,
    DateTimeOffset? LossDateFrom,
    DateTimeOffset? LossDateTo,
    Guid? AssignedHandlerId,
    string? CauseOfLossCode,
    Guid? PolicyId,
    string? Search,
    int? Page,
    int? PageSize) : IQuery<PagedResult<ClaimSummaryDto>>;

public sealed class ListClaimsQueryValidator : AbstractValidator<ListClaimsQuery>
{
    public ListClaimsQueryValidator()
    {
        RuleForEach(q => q.Statuses).IsInEnum();
        RuleFor(q => q.LossDateTo).GreaterThanOrEqualTo(q => q.LossDateFrom).When(q => q.LossDateFrom.HasValue && q.LossDateTo.HasValue);
        RuleFor(q => q.Search).MaximumLength(100);
        RuleFor(q => q.CauseOfLossCode).MaximumLength(50);
        RuleFor(q => q.Page).GreaterThan(0).When(q => q.Page.HasValue);
        RuleFor(q => q.PageSize).InclusiveBetween(1, Paging.MaxPageSize).When(q => q.PageSize.HasValue);
    }
}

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

// [S] §10.1 GET /api/claims/{id}.
public sealed record GetClaimDetailQuery(Guid ClaimId) : IQuery<ClaimDetailDto>;

public sealed class GetClaimDetailQueryHandler(IClaimQueries queries, TimeProvider timeProvider)
    : IQueryHandler<GetClaimDetailQuery, ClaimDetailDto>
{
    public const int RecentAuditEntries = 10;

    public async Task<ClaimDetailDto> Handle(GetClaimDetailQuery query, CancellationToken cancellationToken) =>
        await queries.GetDetailAsync(query.ClaimId, timeProvider.GetUtcNow(), RecentAuditEntries, cancellationToken)
        ?? throw new NotFoundException(nameof(Claim), query.ClaimId);
}

// [S] §10.1 GET /api/claims/{id}/audit: paginated, reverse-chronological.
public sealed record ListClaimAuditEntriesQuery(Guid ClaimId, int? Page, int? PageSize) : IQuery<PagedResult<AuditEntryDto>>;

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
