using ClaimsModule.Domain.Claims;
using Microsoft.AspNetCore.Mvc;

namespace ClaimsModule.API.Contracts.Claims;

public sealed record ListClaimsRequest(
    [property: FromQuery(Name = "status")] ClaimStatus[]? Status,
    DateTimeOffset? DateFrom,
    DateTimeOffset? DateTo,
    Guid? AssignedHandlerId,
    string? CauseOfLossCode,
    Guid? PolicyId,
    string? Search,
    int? Page,
    int? PageSize);
