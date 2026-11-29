using ClaimsModule.Domain.Claims;

namespace ClaimsModule.Application.Claims.Abstractions;

public sealed record ClaimListFilter(
    IReadOnlyList<ClaimStatus> Statuses,
    DateTimeOffset? LossDateFrom,
    DateTimeOffset? LossDateTo,
    Guid? AssignedHandlerId,
    string? CauseOfLossCode,
    Guid? PolicyId,
    string? Search,
    int Page,
    int PageSize);
