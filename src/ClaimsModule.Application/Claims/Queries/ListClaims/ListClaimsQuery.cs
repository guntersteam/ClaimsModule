using ClaimsModule.Application.Abstractions.Messaging;
using ClaimsModule.Application.Claims.Dtos;
using ClaimsModule.Application.Common;
using ClaimsModule.Domain.Claims;

namespace ClaimsModule.Application.Claims.Queries.ListClaims;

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
