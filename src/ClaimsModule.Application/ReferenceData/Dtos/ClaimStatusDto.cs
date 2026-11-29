using ClaimsModule.Domain.Claims;

namespace ClaimsModule.Application.ReferenceData.Dtos;

public sealed record ClaimStatusDto(ClaimStatus Status, IReadOnlyList<ClaimStatus> ValidNextStatuses);
